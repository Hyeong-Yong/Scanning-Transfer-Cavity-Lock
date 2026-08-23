using System.Diagnostics;

namespace OCTOVT_ETHERNET_IEC61850.Model
{
    public static class DataMessenger
    {
        // 실시간 진폭 업데이트를 알리는 방송 채널
        public static event Action<double>? OnAmplitudeUpdated;

        // 값을 쏘아 보내는(Broadcast) 헬퍼 메서드.
        // 백그라운드 스레드에서 호출되므로 구독자 하나가 던진 예외로
        // 분석 타이머 전체가 무너지지 않도록 막아 둔다.
        public static void BroadcastAmplitude(double amplitude)
        {
            Action<double>? handlers = OnAmplitudeUpdated;
            if (handlers == null) return;

            // 구독자별로 따로 감싼다. 통째로 try 로 묶으면 첫 구독자가 던졌을 때
            // 뒤쪽 구독자들이 아예 호출되지 않는다.
            foreach (Delegate d in handlers.GetInvocationList())
            {
                try { ((Action<double>)d)(amplitude); }
                catch (Exception ex) { Debug.WriteLine($"[DataMessenger] {ex}"); }
            }
        }
    }
}