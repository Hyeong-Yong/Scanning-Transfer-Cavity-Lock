namespace OCTOVT_ETHERNET_IEC61850.Model
{
    /// <summary>
    /// CM7 펌웨어가 보내는 SV 프레임의 채널 배치를 한 곳에 정의한다.
    ///
    /// 프레임 하나 = ASDU 8개 = 시점 8개.
    /// 시점 하나 = 값 8개가 아래 순서로 붙어서 온다(각 값 뒤에 quality 4바이트가 따라오지만
    /// 파서가 이미 걷어내고 값만 넘겨준다).
    ///
    ///     슬롯:  0    1    2    3    4    5    6    7
    ///           IA   IB   IC   IN   VA   VB   VC   VN
    ///           └──── OCT 4채널 ────┘└──── OVT 4채널 ────┘
    ///
    /// 화면별 역할:
    ///   OCT - IA,IB,IC,IN 을 버퍼에 담고 그래프는 IA,IB,IC 만 그린다.
    ///   OVT - VA,VB,VC,VN 을 버퍼에 담고 그래프와 계산은 VA 만 쓴다.
    ///
    /// IN,VB,VC,VN 은 지금은 쓰지 않지만 나중을 위해 버퍼에는 보관한다.
    /// </summary>
    public static class SvFrameLayout
    {
        /// <summary>한 시점에 실려 오는 값의 개수. 디인터리브 보폭이며 표시 채널 수가 아니다.</summary>
        public const int ValuesPerSample = 8;

        public const int SlotIA = 0;
        public const int SlotIB = 1;
        public const int SlotIC = 2;
        public const int SlotIN = 3;
        public const int SlotVA = 4;
        public const int SlotVB = 5;
        public const int SlotVC = 6;
        public const int SlotVN = 7;

        // ---------- OCT ----------

        /// <summary>OCT 화면이 버퍼에 담는 슬롯(프레임 기준 번호).</summary>
        public static readonly int[] OctSlots = { SlotIA, SlotIB, SlotIC, SlotIN };

        /// <summary>OctSlots 와 같은 순서의 이름.</summary>
        public static readonly string[] OctNames = { "IA", "IB", "IC", "IN" };

        /// <summary>OCT 버퍼에서 그래프로 그릴 채널 수(앞에서부터 IA,IB,IC).</summary>
        public const int OctDisplayCount = 3;

        // ---------- OVT ----------

        /// <summary>OVT 화면이 버퍼에 담는 슬롯.</summary>
        public static readonly int[] OvtSlots = { SlotVA, SlotVB, SlotVC, SlotVN };

        public static readonly string[] OvtNames = { "VA", "VB", "VC", "VN" };

        /// <summary>OvtSlots 안에서 그래프·사인피팅·교정에 쓰는 채널의 위치(= VA).</summary>
        public const int OvtPrimaryIndex = 0;
    }
}
