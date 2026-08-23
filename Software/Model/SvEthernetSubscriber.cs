using SharpPcap;
using SharpPcap.LibPcap;
using System.Buffers.Binary;
using System.Diagnostics;

namespace OCTOVT_ETHERNET_IEC61850.Model {
    /// <summary>
    /// IEC 61850-9-2 Sampled Values 프레임 구독기.
    /// 캡처 스레드에서 동작하므로 이 클래스 안에서는 예외가 밖으로 새어 나가지 않도록 한다.
    /// </summary>
    public sealed class SvEthernetSubscriber : IDisposable {
        public const ushort DefaultAppId = 0x4000;

        /// <summary>구독할 SV APPID. 스트림이 여러 개일 때 화면별로 다르게 줄 수 있다.</summary>
        public ushort TargetAppId { get; set; } = DefaultAppId;

        /// <summary>
        /// 데이터셋이 IEC 61850-9-2LE 처럼 (값 4B + quality 4B) 쌍으로 구성되는지 여부.
        /// CM7 펌웨어(SVPublisher_ASDU_addFLOAT + addQuality 반복)가 이 형식이므로 기본값은 true.
        /// false 면 quality 없이 float 만 연속으로 들어 있다고 본다.
        /// </summary>
        public bool DatasetHasQuality { get; set; } = true;

        private int _detectedChannelsPerSample;
        private int _layoutReported;

        /// <summary>마지막으로 해석한 프레임에서 ASDU 하나에 들어 있던 채널 수(=한 시점의 채널 수).</summary>
        public int DetectedChannelsPerSample => Volatile.Read(ref _detectedChannelsPerSample);

        /// <summary>
        /// 채널 구성이 확인되었을 때 Start 당 한 번만 알린다(백그라운드 스레드).
        ///
        /// 매 프레임 올리면 안 된다. 구독자가 파이프라인을 재구성하는 구조라서,
        /// 서로 다른 구성의 퍼블리셔 둘이 같은 APPID 로 쏘면 초당 수천 번
        /// pcap 장치를 닫았다 여는 폭주가 된다. Stop() 에서 래치가 풀린다.
        /// </summary>
        public event Action<int>? OnChannelLayoutDetected;

        private const ushort EtherTypeSv = 0x88BA;
        private const ushort EtherTypeVlan = 0x8100;

        private readonly object _sync = new object();

        /// <summary>SvCaptureHub 가 돌려준 장치 키. 구독 중이 아니면 null.</summary>
        private string? _deviceKey;

        /// <summary>한 프레임에서 수집된 샘플 배열과 프레임 선두 ASDU의 smpCnt를 전달한다.</summary>
        public event Action<float[], ushort>? SamplesReceived;

        /// <summary>캡처 중 발생한 비치명적 오류를 알린다(백그라운드 스레드에서 호출됨).</summary>
        public event Action<string>? CaptureError;

        public bool IsRunning { get; private set; }
        public string? ActiveInterfaceName { get; private set; }

        // ============================================================
        // 어댑터 목록
        // ============================================================

        /// <summary>선택 가능한 네트워크 어댑터 이름 목록을 돌려준다(FriendlyName 우선).</summary>
        public static List<string> GetAvailableInterfaces() {
            var names = new List<string>();
            try {
                var devices = CaptureDeviceList.Instance;
                try { devices.Refresh(); } catch (Exception ex) { Debug.WriteLine($"[SV] device refresh: {ex.Message}"); }

                foreach (var d in devices) {
                    string? friendly = (d as LibPcapLiveDevice)?.Interface?.FriendlyName;
                    string label = !string.IsNullOrWhiteSpace(friendly) ? friendly!
                                 : !string.IsNullOrWhiteSpace(d.Description) ? d.Description!
                                 : d.Name;
                    if (!string.IsNullOrWhiteSpace(label) && !names.Contains(label)) names.Add(label);
                }
            } catch (Exception ex) {
                // Npcap 미설치 등 - 호출부에서 빈 목록으로 처리한다.
                Debug.WriteLine($"[SV] GetAvailableInterfaces: {ex}");
            }
            return names;
        }

        // ============================================================
        // 시작 / 정지
        // ============================================================

        public void Start(string interfaceFriendlyName) {
            lock (_sync) {
                if (IsRunning) return;

                // 래치는 반드시 구독 '전에' 푼다. Attach 직후부터 프레임이 들어오므로
                // 뒤에 두면 첫 프레임의 채널 구성 통지를 놓칠 수 있다.
                Volatile.Write(ref _detectedChannelsPerSample, 0);
                Interlocked.Exchange(ref _layoutReported, 0);

                // 어댑터를 직접 열지 않는다. SvCaptureHub 가 NIC 당 하나만 열고 나눠 준다.
                // 예전에는 화면마다 device.Open()/Close() 를 불렀는데, SharpPcap 의 device 는
                // 같은 어댑터면 같은 객체라서 한 화면의 Stop 이 다른 화면의 캡처까지 닫아 버렸다.
                _deviceKey = SvCaptureHub.Attach(this, interfaceFriendlyName);

                ActiveInterfaceName = interfaceFriendlyName;
                IsRunning = true;
            }
        }

        public void Stop() {
            string? key;
            lock (_sync) {
                key = _deviceKey;
                _deviceKey = null;
                IsRunning = false;
                ActiveInterfaceName = null;
            }
            if (key == null) return;

            // 마지막 구독자일 때만 실제로 닫힌다. 다른 화면이 쓰고 있으면 그대로 살아 있다.
            SvCaptureHub.Detach(this, key);
        }

        /// <summary>지금 같은 어댑터를 함께 쓰고 있는 화면 수(자기 자신 포함).</summary>
        public int SharedSubscriberCount {
            get { lock (_sync) { return SvCaptureHub.SubscriberCount(_deviceKey); } }
        }

        public void Dispose() => Stop();

        // ============================================================
        // 패킷 처리
        // ============================================================

        /// <summary>
        /// SvCaptureHub 가 캡처 스레드에서 프레임 하나를 넘겨준다.
        /// frame 배열은 같은 어댑터의 다른 구독자와 '공유'되므로 절대 수정하면 안 된다(읽기 전용).
        /// </summary>
        internal void HandleFrame(byte[] frame) {
            // 캡처 스레드. 여기서 빠져나간 예외는 잡아 줄 곳이 없으므로 반드시 전부 삼킨다.
            try {
                if (!IsRunning) return;   // Stop 직후 도착한 마지막 프레임 무시

                if (!TryParseSvFrame(frame, out float[]? values, out ushort smpCnt, out int channelsPerSample) || values == null)
                    return;

                if (channelsPerSample > 0)
                {
                    Volatile.Write(ref _detectedChannelsPerSample, channelsPerSample);

                    // Start 당 한 번만 통지한다(Interlocked 로 캡처 스레드 경합도 배제).
                    if (Interlocked.Exchange(ref _layoutReported, 1) == 0)
                    {
                        try { OnChannelLayoutDetected?.Invoke(channelsPerSample); }
                        catch (Exception ex) { Debug.WriteLine($"[SV] layout notify: {ex.Message}"); }
                    }
                }

                SamplesReceived?.Invoke(values, smpCnt);
            } catch (Exception ex) {
                Debug.WriteLine($"[SV] HandleFrame: {ex}");
                try { CaptureError?.Invoke(ex.Message); } catch { /* 알림 실패는 무시 */ }
            }
        }

        /// <summary>
        /// SV 프레임을 파싱한다. 어떤 입력에도 예외를 던지지 않고 false 를 돌려준다.
        ///
        /// 결과 배열은 [ASDU0 ch0..chN-1][ASDU1 ch0..chN-1]... 순서로 채워진다.
        /// ASDU 는 같은 스트림의 연속된 시점이고 ASDU 안의 값들은 같은 시점의 채널이므로,
        /// 이 배열은 그대로 '시간축 우선 인터리브'가 된다.
        /// </summary>
        private bool TryParseSvFrame(byte[] frame, out float[]? values, out ushort smpCnt, out int channelsPerSample) {
            values = null;
            smpCnt = 0;
            channelsPerSample = 0;
            bool smpCntFound = false;

            // 캡처 도중 바뀌어도 한 프레임 안에서는 stride 가 흔들리지 않도록 한 번만 읽는다.
            int channelStride = DatasetHasQuality ? 8 : 4;

            int offset = 12; // Dest(6) + Src(6)

            if (!TryReadUInt16BE(frame, ref offset, out ushort etherType)) return false;
            if (etherType == EtherTypeVlan) {
                // TCI(2) + 내부 EtherType(2)
                offset += 2;
                if (!TryReadUInt16BE(frame, ref offset, out etherType)) return false;
            }
            if (etherType != EtherTypeSv) return false;

            if (!TryReadUInt16BE(frame, ref offset, out ushort appId)) return false;
            if (appId != TargetAppId) return false;

            offset += 6; // Length(2) + Reserved1(2) + Reserved2(2)
            if (offset >= frame.Length) return false;

            if (frame[offset++] != 0x60) return false; // savPdu
            if (!TryReadBerLength(frame, ref offset, out int pduLen)) return false;

            // 길이 검사는 반드시 뺄셈으로 한다.
            // offset + len 형태로 비교하면 조작된 BER 길이(예: 0x84 7FFFFFFF)에서
            // int 가 오버플로해 음수가 되고, 경계 검사를 통과해 버려 음수 인덱싱이 발생한다.
            int pduEnd = pduLen > frame.Length - offset ? frame.Length : offset + pduLen;

            List<float>? samples = null;

            while (offset < pduEnd) {
                byte tag = frame[offset++];
                if (!TryReadBerLength(frame, ref offset, out int len)) return false;
                if (len < 0 || len > pduEnd - offset) return false;

                int contentEnd = offset + len;

                if (tag == 0xA2) { // seqASDU
                    while (offset < contentEnd) {
                        byte asduSeqTag = frame[offset++];
                        if (!TryReadBerLength(frame, ref offset, out int asduSeqLen)) return false;
                        if (asduSeqLen < 0 || asduSeqLen > contentEnd - offset) return false;

                        int asduEnd = offset + asduSeqLen;

                        if (asduSeqTag == 0x30) { // ASDU
                            while (offset < asduEnd) {
                                byte fieldTag = frame[offset++];
                                if (!TryReadBerLength(frame, ref offset, out int fieldLen)) return false;
                                if (fieldLen < 0 || fieldLen > asduEnd - offset) return false;

                                if (fieldTag == 0x82 && fieldLen >= 2 && !smpCntFound) {
                                    // 프레임의 '첫' ASDU 카운터만 채택한다.
                                    // (마지막 값을 쓰면 시간축이 프레임 길이만큼 밀린다)
                                    smpCnt = BinaryPrimitives.ReadUInt16BigEndian(frame.AsSpan(offset, 2));
                                    smpCntFound = true;
                                } else if (fieldTag == 0x87 && fieldLen >= 4) {
                                    // 데이터셋 전체를 채널별로 풀어낸다.
                                    // 예전 코드는 맨 앞 4바이트 하나만 읽어서, 8채널 중 0번(CurrentA)만
                                    // 보이고 나머지 7채널(VoltageA 포함)은 통째로 버려졌다.
                                    int stride = channelStride;
                                    int channels = fieldLen / stride;

                                    // 데이터셋이 stride 보다 짧으면 구성이 다른 스트림이다.
                                    // 억지로 1채널로 해석하면 엉뚱한 구성 변경을 통지하게 되므로 프레임을 버린다.
                                    if (channels <= 0) return false;

                                    samples ??= new List<float>(64);
                                    for (int c = 0; c < channels; c++)
                                        samples.Add(BinaryPrimitives.ReadSingleBigEndian(frame.AsSpan(offset + (c * stride), 4)));

                                    if (channelsPerSample == 0) channelsPerSample = channels;
                                    else if (channelsPerSample != channels) return false; // ASDU 마다 구성이 다르면 신뢰할 수 없다
                                }

                                offset += fieldLen;
                            }
                        }
                        offset = asduEnd;
                    }
                }

                // seqASDU 를 처리한 경우 offset 은 이미 contentEnd 이다.
                // 예전 코드처럼 여기서 다시 len 을 더하면 프레임 밖으로 뛰쳐나간다.
                offset = contentEnd;
            }

            if (samples == null || samples.Count == 0) return false;

            values = samples.ToArray();
            return true;
        }

        // ============================================================
        // 경계 검사가 포함된 원시 리더
        // ============================================================

        private static bool TryReadUInt16BE(byte[] data, ref int offset, out ushort value) {
            if (offset < 0 || offset + 2 > data.Length) { value = 0; return false; }
            value = BinaryPrimitives.ReadUInt16BigEndian(data.AsSpan(offset, 2));
            offset += 2;
            return true;
        }

        private static bool TryReadBerLength(byte[] data, ref int offset, out int length) {
            length = 0;
            if (offset < 0 || offset >= data.Length) return false;

            byte b = data[offset++];
            if ((b & 0x80) == 0) { length = b; return true; }

            int numBytes = b & 0x7F;
            if (numBytes == 0 || numBytes > 4) return false;      // indefinite / 비정상 길이 거부
            if (offset + numBytes > data.Length) return false;

            long value = 0;
            for (int i = 0; i < numBytes; i++) value = (value << 8) | data[offset++];
            if (value > int.MaxValue) return false;

            length = (int)value;
            return true;
        }
    }
}
