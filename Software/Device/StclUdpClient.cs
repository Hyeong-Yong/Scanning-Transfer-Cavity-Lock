using System;
using System.Collections.Concurrent;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Tasks;
using StclMonitor.Protocol;

namespace StclMonitor.Device
{
    /// <summary>
    /// Transport for the STCL board: one UDP socket, one background receive loop, and
    /// strictly one request in flight (the firmware queues exactly one datagram and
    /// silently drops anything that arrives while a frame is still unconsumed).
    /// </summary>
    public sealed class StclUdpClient : IDisposable
    {
        private readonly object _sync = new object();

        /// <summary>Serialises requests — see the one-in-flight rule above.</summary>
        private readonly SemaphoreSlim _requestGate = new SemaphoreSlim(1, 1);

        /// <summary>Pending request keyed by command id; a reply is matched by that id.</summary>
        private readonly ConcurrentDictionary<ushort, TaskCompletionSource<CmdFrame>> _pending =
            new ConcurrentDictionary<ushort, TaskCompletionSource<CmdFrame>>();

        private UdpClient? _udp;
        private CancellationTokenSource? _rxCts;
        private Task? _rxTask;
        private IPEndPoint? _remote;
        private string _host = string.Empty;
        private int _port;
        private bool _disposed;

        private long _rxPackets;
        private long _txPackets;
        private long _timeoutCount;

        public bool IsOpen
        {
            get { lock (_sync) { return _udp != null; } }
        }

        public string Host
        {
            get { lock (_sync) { return _host; } }
        }

        public int Port
        {
            get { lock (_sync) { return _port; } }
        }

        public long RxPackets => Interlocked.Read(ref _rxPackets);
        public long TxPackets => Interlocked.Read(ref _txPackets);
        public long TimeoutCount => Interlocked.Read(ref _timeoutCount);

        /// <summary>Frames with Type == Event. Raised on the receive-loop thread.</summary>
        public event Action<CmdFrame>? EventReceived;

        /// <summary>Human-readable diagnostics for the UI log box.</summary>
        public event Action<string>? Log;

        /// <summary>
        /// Binds an ephemeral local port and targets <paramref name="host"/>.
        /// Broadcast is enabled so "255.255.255.255" works for discovery.
        /// </summary>
        public void Open(string host, int port)
        {
            if (_disposed)
            {
                throw new ObjectDisposedException(nameof(StclUdpClient));
            }

            if (string.IsNullOrWhiteSpace(host))
            {
                throw new ArgumentException("Host must not be empty.", nameof(host));
            }

            if (port <= 0 || port > 65535)
            {
                throw new ArgumentOutOfRangeException(nameof(port));
            }

            // Re-opening on top of an existing socket would leave an orphan receive loop.
            Close();

            IPAddress address = ResolveHost(host);

            // A target that is one of this PC's own addresses never reaches the wire:
            // the stack short-circuits the datagram to the loopback path, the board
            // sees nothing, and every request dies on its timeout with no other clue.
            // That is what happens when the PC is configured with the board's static
            // fallback address by mistake, so name it instead of letting it time out.
            string? selfAddress = DescribeSelfAddress(address);
            if (selfAddress != null)
            {
                throw new InvalidOperationException(selfAddress);
            }

            IPEndPoint remote = new IPEndPoint(address, port);

            // Bind explicitly to an ephemeral port: an unbound socket cannot receive,
            // and the receive loop starts before the first datagram is sent.
            UdpClient udp = new UdpClient(0, AddressFamily.InterNetwork);
            udp.EnableBroadcast = true;

            CancellationTokenSource cts = new CancellationTokenSource();

            lock (_sync)
            {
                _udp = udp;
                _remote = remote;
                _host = host;
                _port = port;
                _rxCts = cts;
            }

            _rxTask = Task.Run(() => ReceiveLoopAsync(udp, cts.Token));

            RaiseLog("UDP open -> " + address + ":" + port);
        }

        /// <summary>
        /// Stops the receive loop and closes the socket. Must never throw: the UI calls
        /// this from Disconnect, from Dispose and from form-close paths.
        /// </summary>
        public void Close()
        {
            UdpClient? udp;
            CancellationTokenSource? cts;
            Task? rxTask;

            lock (_sync)
            {
                udp = _udp;
                cts = _rxCts;
                rxTask = _rxTask;
                _udp = null;
                _rxCts = null;
                _rxTask = null;
            }

            if (cts != null)
            {
                try { cts.Cancel(); } catch (ObjectDisposedException) { }
            }

            if (udp != null)
            {
                // Closing the socket is what actually unblocks a pending ReceiveAsync on
                // some stacks; both of these throw on an already-disposed socket.
                try { udp.Close(); } catch (ObjectDisposedException) { } catch (SocketException) { }
                try { udp.Dispose(); } catch (ObjectDisposedException) { } catch (SocketException) { }
            }

            if (rxTask != null)
            {
                // Bounded wait only: the loop uses ConfigureAwait(false) throughout, so a
                // UI-thread caller cannot deadlock, but we still refuse to block forever.
                try { rxTask.Wait(250); } catch (Exception) { }
            }

            if (cts != null)
            {
                try { cts.Dispose(); } catch (ObjectDisposedException) { }
            }

            // Anything still awaiting a reply would otherwise hang until its timeout.
            FailPending(new InvalidOperationException("STCL client closed."));
        }

        /// <summary>
        /// Sends one command and waits for the matching reply, retrying on timeout.
        /// <paramref name="retries"/> is the total number of attempts; after the last
        /// timeout a <see cref="TimeoutException"/> is thrown.
        /// </summary>
        public async Task<CmdFrame> RequestAsync(ushort command, byte[]? payload = null,
                                                 int timeoutMs = 300, int retries = 3,
                                                 CancellationToken ct = default)
        {
            UdpClient udp;
            IPEndPoint remote;

            lock (_sync)
            {
                if (_udp == null || _remote == null)
                {
                    throw new InvalidOperationException("STCL client is not open.");
                }
                udp = _udp;
                remote = _remote;
            }

            byte[] datagram = payload == null
                ? CmdFrame.Encode(PacketType.Cmd, command, 0, ReadOnlySpan<byte>.Empty)
                : CmdFrame.Encode(PacketType.Cmd, command, 0, payload);

            int attempts = retries < 1 ? 1 : retries;
            int waitMs = timeoutMs < 1 ? 1 : timeoutMs;

            // One request in flight at a time, protocol rule 1.
            await _requestGate.WaitAsync(ct).ConfigureAwait(false);
            try
            {
                for (int attempt = 1; attempt <= attempts; attempt++)
                {
                    ct.ThrowIfCancellationRequested();

                    TaskCompletionSource<CmdFrame> tcs =
                        new TaskCompletionSource<CmdFrame>(TaskCreationOptions.RunContinuationsAsynchronously);

                    // Registering before the send closes the race where the reply arrives
                    // before this thread gets back from SendAsync.
                    _pending[command] = tcs;

                    bool sendFailed = false;
                    CancellationTokenRegistration reg = ct.Register(() => tcs.TrySetCanceled());
                    try
                    {
                        await udp.SendAsync(datagram, remote, ct).ConfigureAwait(false);
                        Interlocked.Increment(ref _txPackets);

                        // Plain Task.Delay: never cancelled, so it can never fault and
                        // leave an unobserved exception behind.
                        Task timeout = Task.Delay(waitMs);
                        Task winner = await Task.WhenAny(tcs.Task, timeout).ConfigureAwait(false);

                        if (ReferenceEquals(winner, tcs.Task))
                        {
                            return await tcs.Task.ConfigureAwait(false);
                        }
                    }
                    catch (ObjectDisposedException)
                    {
                        throw new InvalidOperationException("STCL client was closed while sending.");
                    }
                    catch (SocketException ex)
                    {
                        // A send error is worth one more attempt: on Windows a stale ICMP
                        // port-unreachable can surface here even though the link is fine.
                        sendFailed = true;
                        RaiseLog("send error for " + StclCommand.DescribeCommand(command) + ": " + ex.SocketErrorCode);
                    }
                    finally
                    {
                        reg.Dispose();
                        _pending.TryRemove(command, out _);

                        // Close() may fault this TCS a hair after it left the dictionary;
                        // observing it keeps that fault off the unobserved-exception path.
                        Observe(tcs.Task);
                    }

                    ct.ThrowIfCancellationRequested();

                    if (!sendFailed)
                    {
                        Interlocked.Increment(ref _timeoutCount);
                        RaiseLog("timeout " + attempt + "/" + attempts + " on "
                                 + StclCommand.DescribeCommand(command) + " (" + waitMs + " ms)");
                    }
                }

                throw new TimeoutException("No reply to " + StclCommand.DescribeCommand(command)
                                           + " after " + attempts + " attempt(s) of " + waitMs + " ms.");
            }
            finally
            {
                _requestGate.Release();
            }
        }

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }
            _disposed = true;

            Close();

            try { _requestGate.Dispose(); } catch (ObjectDisposedException) { }
        }

        private static IPAddress ResolveHost(string host)
        {
            IPAddress? parsed;
            if (IPAddress.TryParse(host, out parsed))
            {
                return parsed;
            }

            // Only IPv4 is used by the board's LwIP stack.
            IPAddress[] resolved = Dns.GetHostAddresses(host);
            for (int i = 0; i < resolved.Length; i++)
            {
                if (resolved[i].AddressFamily == AddressFamily.InterNetwork)
                {
                    return resolved[i];
                }
            }

            throw new SocketException((int)SocketError.HostNotFound);
        }

        /// <summary>
        /// Returns an operator-facing explanation when <paramref name="address"/> belongs
        /// to this PC, or null when it is a legitimate target.
        /// </summary>
        private static string? DescribeSelfAddress(IPAddress address)
        {
            // 127.0.0.0/8 is the documented way to reach tools/stcl_sim.py, and a
            // broadcast target is meant to leave the machine.
            if (IPAddress.IsLoopback(address) || address.Equals(IPAddress.Broadcast))
            {
                return null;
            }

            string? nic = FindLocalInterface(address);
            if (nic == null)
            {
                return null;
            }

            return address + " is this PC's own address (interface \"" + nic
                   + "\"), so nothing sent to it can reach the board. Give the PC a "
                   + "different address on the board's subnet - e.g. 192.168.50.10/24 "
                   + "for a board on 192.168.50.200 - or use 127.0.0.1 for the simulator.";
        }

        /// <summary>
        /// Name of the local interface that owns <paramref name="address"/>, or null.
        /// Enumeration is a diagnostic nicety, so any failure means "not local".
        /// </summary>
        private static string? FindLocalInterface(IPAddress address)
        {
            NetworkInterface[] interfaces;

            try
            {
                interfaces = NetworkInterface.GetAllNetworkInterfaces();
            }
            catch (NetworkInformationException)
            {
                return null;
            }
            catch (PlatformNotSupportedException)
            {
                return null;
            }

            for (int i = 0; i < interfaces.Length; i++)
            {
                UnicastIPAddressInformationCollection unicast;

                try
                {
                    // A single adapter in a bad state must not hide the one we are after.
                    unicast = interfaces[i].GetIPProperties().UnicastAddresses;
                }
                catch (NetworkInformationException)
                {
                    continue;
                }
                catch (NotSupportedException)
                {
                    continue;
                }

                foreach (UnicastIPAddressInformation info in unicast)
                {
                    if (info.Address.Equals(address))
                    {
                        return interfaces[i].Name;
                    }
                }
            }

            return null;
        }

        private async Task ReceiveLoopAsync(UdpClient udp, CancellationToken ct)
        {
            // ICMP port-unreachable is reported once per socket: it repeats for every
            // retry and would otherwise bury the timeout lines it is meant to explain.
            bool reportedUnreachable = false;

            while (!ct.IsCancellationRequested)
            {
                UdpReceiveResult result;

                try
                {
                    result = await udp.ReceiveAsync(ct).ConfigureAwait(false);
                }
                catch (OperationCanceledException)
                {
                    return;                     // normal shutdown
                }
                catch (ObjectDisposedException)
                {
                    return;                     // socket closed under us — also normal
                }
                catch (SocketException ex)
                {
                    if (ct.IsCancellationRequested)
                    {
                        return;
                    }

                    // ConnectionReset on a UDP socket means the previous datagram drew an
                    // ICMP port-unreachable: a host at that address is alive but has
                    // nothing bound to that port. Saying so separates "wrong address or
                    // wrong port" from "nothing there at all" -- both look like plain
                    // timeouts otherwise.
                    if (ex.SocketErrorCode == SocketError.ConnectionReset && !reportedUnreachable)
                    {
                        reportedUnreachable = true;
                        RaiseLog("ICMP port unreachable from " + Host + ":" + Port
                                 + " - a host answered, but nothing is listening on that UDP port.");
                    }

                    // Transient (e.g. ICMP port unreachable). Back off a little so a
                    // permanently broken socket cannot spin this thread hot.
                    try
                    {
                        await Task.Delay(20, ct).ConfigureAwait(false);
                    }
                    catch (OperationCanceledException)
                    {
                        return;
                    }
                    continue;
                }

                Interlocked.Increment(ref _rxPackets);

                CmdFrame frame;
                if (!CmdFrame.TryDecode(result.Buffer, out frame))
                {
                    // Bad STX/length/CRC: drop it silently, it is not ours.
                    continue;
                }

                if (frame.Type == PacketType.Event)
                {
                    // Events never satisfy a pending request: they are fire-and-forget and
                    // their ids live in a different space (0x8001..0x8003).
                    // User handlers must not be able to kill the receive loop.
                    try
                    {
                        EventReceived?.Invoke(frame);
                    }
                    catch (Exception ex)
                    {
                        RaiseLog("event handler threw: " + ex.Message);
                    }
                    continue;
                }

                if (frame.Error == StclCommand.ErrCrc)
                {
                    // The board answers a frame that failed CRC with 0x0021 and whatever
                    // command id it managed to parse — that id is not trustworthy, so this
                    // must never complete a pending request. Log it and stay waiting; the
                    // retry logic re-sends and gets a real answer.
                    RaiseLog("device reported CRC error (id "
                             + StclCommand.DescribeCommand(frame.Command)
                             + " is not reliable); ignoring, retry will re-send");
                    continue;
                }

                TaskCompletionSource<CmdFrame>? waiter;
                if (_pending.TryGetValue(frame.Command, out waiter) && waiter != null)
                {
                    waiter.TrySetResult(frame);
                    continue;
                }

                if (frame.Type == PacketType.Log)
                {
                    try
                    {
                        EventReceived?.Invoke(frame);
                    }
                    catch (Exception ex)
                    {
                        RaiseLog("log handler threw: " + ex.Message);
                    }
                    continue;
                }

                // Late reply to a request that already timed out, or a reply we never asked
                // for. Nothing to do but note it.
                RaiseLog("unmatched " + frame.Type + " frame for "
                         + StclCommand.DescribeCommand(frame.Command));
            }
        }

        /// <summary>
        /// Marks a task's fault as seen. Used for TCS instances nobody awaits any more.
        /// </summary>
        private static void Observe(Task task)
        {
            if (task.IsCompleted)
            {
                _ = task.Exception;
                return;
            }

            task.ContinueWith(
                static t => { _ = t.Exception; },
                CancellationToken.None,
                TaskContinuationOptions.OnlyOnFaulted | TaskContinuationOptions.ExecuteSynchronously,
                TaskScheduler.Default);
        }

        private void FailPending(Exception ex)
        {
            foreach (var kv in _pending)
            {
                kv.Value.TrySetException(ex);
            }
            _pending.Clear();
        }

        private void RaiseLog(string message)
        {
            // Same rule as events: a throwing logger must not break the transport.
            try
            {
                Log?.Invoke(message);
            }
            catch (Exception)
            {
            }
        }
    }
}
