using SharpPcap;
using SharpPcap.LibPcap;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading;

namespace OCTOVT_ETHERNET_IEC61850.Model
{
    /// <summary>
    /// 네트워크 어댑터 하나당 pcap 핸들을 딱 하나만 열고, 도착한 프레임을
    /// 그 어댑터를 구독 중인 <see cref="SvEthernetSubscriber"/> 전원에게 나눠 준다.
    ///
    /// 왜 필요한가.
    ///   SharpPcap 의 CaptureDeviceList.Instance 는 정적 싱글턴이고, 거기서 꺼낸 device 는
    ///   같은 어댑터라면 '같은 객체'다. 예전처럼 화면마다 device.Open() / device.Close() 를
    ///   직접 부르면 이런 일이 벌어진다.
    ///
    ///     1. OVT 에서 Run  -> device.Open(), StartCapture()
    ///     2. OCT 에서 Run  -> 같은 device 에 핸들러만 하나 더 붙는다
    ///     3. OVT 에서 Stop -> device.Close()  ← OCT 캡처까지 같이 죽는다
    ///
    ///   3번에서 OCT 는 버튼도 "Stop", 상태도 "Running" 인데 데이터만 안 들어온다.
    ///   오류도 안 뜬다. 사용자가 원인을 알 방법이 없는 종류의 고장이다.
    ///
    /// 그래서 열고 닫는 책임을 여기 한 곳으로 모으고 참조 카운팅을 한다.
    /// 마지막 구독자가 떠날 때만 실제로 닫는다.
    ///
    /// 참고: 커널 캡처와 pcap 핸들은 하나로 합쳐지지만, BER 파싱은 구독자마다 따로 한다.
    /// 화면마다 TargetAppId 같은 설정이 다를 수 있기 때문이다.
    /// </summary>
    internal static class SvCaptureHub
    {
        /// <summary>SV 프레임만 커널 단계에서 걸러내기 위한 BPF 필터.</summary>
        private const string SvCaptureFilter = "ether proto 0x88ba";

        private sealed class Session
        {
            public ICaptureDevice Device = null!;
            public PacketArrivalEventHandler Handler = null!;

            /// <summary>
            /// 구독자 목록. 캡처 스레드가 락 없이 읽을 수 있도록 배열을 통째로 교체한다.
            /// 매 프레임 lock 을 잡으면 초당 수천 번 경합이 생겨 패킷이 유실된다.
            /// </summary>
            public SvEthernetSubscriber[] Subscribers = Array.Empty<SvEthernetSubscriber>();
        }

        private static readonly object Sync = new object();

        /// <summary>키는 pcap 장치 이름. 같은 어댑터를 다른 이름으로 골라도 하나로 합쳐진다.</summary>
        private static readonly Dictionary<string, Session> Sessions =
            new Dictionary<string, Session>(StringComparer.Ordinal);

        /// <summary>
        /// 구독을 시작한다. 어댑터가 아직 안 열려 있으면 여기서 연다.
        /// 반환값은 <see cref="Detach"/> 에 그대로 넘겨야 하는 장치 키다.
        /// </summary>
        public static string Attach(SvEthernetSubscriber subscriber, string interfaceFriendlyName)
        {
            if (subscriber == null) throw new ArgumentNullException(nameof(subscriber));

            lock (Sync)
            {
                ICaptureDevice device = FindDevice(CaptureDeviceList.Instance, interfaceFriendlyName)
                    ?? throw new InvalidOperationException($"네트워크 어댑터를 찾을 수 없습니다: \"{interfaceFriendlyName}\"");

                string key = device.Name;

                if (Sessions.TryGetValue(key, out Session? existing))
                {
                    // 이미 다른 화면이 열어 둔 어댑터다. 목록에만 끼워 넣는다.
                    if (!existing.Subscribers.Contains(subscriber))
                        Volatile.Write(ref existing.Subscribers, existing.Subscribers.Append(subscriber).ToArray());
                    return key;
                }

                var session = new Session { Device = device };
                session.Handler = (_, e) => Dispatch(session, e);

                device.OnPacketArrival += session.Handler;
                try
                {
                    device.Open(DeviceModes.Promiscuous, 10);

                    // SV 이외의 트래픽이 관리 코드까지 올라오지 않도록 커널에서 차단한다.
                    try { device.Filter = SvCaptureFilter; }
                    catch (Exception ex) { Debug.WriteLine($"[SvHub] BPF filter 적용 실패(무시): {ex.Message}"); }

                    device.StartCapture();
                }
                catch
                {
                    device.OnPacketArrival -= session.Handler;
                    TryCloseDevice(device);
                    throw;
                }

                session.Subscribers = new[] { subscriber };
                Sessions[key] = session;
                return key;
            }
        }

        /// <summary>구독을 끝낸다. 마지막 구독자였을 때만 어댑터를 실제로 닫는다.</summary>
        public static void Detach(SvEthernetSubscriber subscriber, string deviceKey)
        {
            if (subscriber == null || string.IsNullOrEmpty(deviceKey)) return;

            lock (Sync)
            {
                if (!Sessions.TryGetValue(deviceKey, out Session? session)) return;

                SvEthernetSubscriber[] remaining = session.Subscribers.Where(s => !ReferenceEquals(s, subscriber)).ToArray();
                Volatile.Write(ref session.Subscribers, remaining);

                // 다른 화면이 아직 이 어댑터를 쓰고 있으면 절대 닫지 않는다.
                if (remaining.Length > 0) return;

                Sessions.Remove(deviceKey);
                session.Device.OnPacketArrival -= session.Handler;
                TryCloseDevice(session.Device);
            }
        }

        /// <summary>지금 이 어댑터를 함께 쓰고 있는 화면 수. 상태 표시에 쓴다.</summary>
        public static int SubscriberCount(string? deviceKey)
        {
            if (string.IsNullOrEmpty(deviceKey)) return 0;
            lock (Sync)
            {
                return Sessions.TryGetValue(deviceKey!, out Session? s) ? s.Subscribers.Length : 0;
            }
        }

        private static void Dispatch(Session session, PacketCapture e)
        {
            // 캡처 스레드. 여기서 빠져나간 예외는 잡아 줄 곳이 없으므로 전부 삼킨다.
            byte[] frame;
            try
            {
                frame = e.GetPacket().Data;
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"[SvHub] GetPacket: {ex.Message}");
                return;
            }

            if (frame == null || frame.Length < 14) return;

            // 락 없이 스냅샷을 읽는다. Detach 는 배열을 통째로 교체하므로 찢어진 상태를 볼 수 없다.
            SvEthernetSubscriber[] subscribers = Volatile.Read(ref session.Subscribers);

            for (int i = 0; i < subscribers.Length; i++)
            {
                // 구독자 하나가 던진 예외로 나머지 화면이 데이터를 못 받으면 안 된다.
                try { subscribers[i].HandleFrame(frame); }
                catch (Exception ex) { Debug.WriteLine($"[SvHub] subscriber: {ex}"); }
            }
        }

        private static void TryCloseDevice(ICaptureDevice device)
        {
            try { if (device.Started) device.StopCapture(); }
            catch (Exception ex) { Debug.WriteLine($"[SvHub] StopCapture: {ex.Message}"); }
            try { device.Close(); }
            catch (Exception ex) { Debug.WriteLine($"[SvHub] Close: {ex.Message}"); }
        }

        private static ICaptureDevice? FindDevice(CaptureDeviceList devices, string name)
        {
            if (devices == null || string.IsNullOrWhiteSpace(name)) return null;

            // 1) FriendlyName 정확 일치
            var exact = devices.FirstOrDefault(d =>
                d is LibPcapLiveDevice ld &&
                string.Equals(ld.Interface?.FriendlyName, name, StringComparison.OrdinalIgnoreCase));
            if (exact != null) return exact;

            // 2) Description 부분 일치 (Description 이 null 인 어댑터가 있어도 안전하도록 null 조건 연산자 사용)
            return devices.FirstOrDefault(d =>
                d.Description != null &&
                d.Description.IndexOf(name, StringComparison.OrdinalIgnoreCase) >= 0);
        }
    }
}
