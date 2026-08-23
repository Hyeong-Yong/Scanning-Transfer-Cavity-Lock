namespace OCTOVT_ETHERNET_IEC61850
{
    internal static class Program
    {

        /// <summary>
        ///  The main entry point for the application.
        /// </summary>
        [STAThread]
        static void Main()
        {
            // To customize application configuration such as set high DPI settings or default font,
            // see https://aka.ms/applicationconfiguration.
            ApplicationConfiguration.Initialize();

            // 저장해 둔 OVT 교정 계수를 화면이 만들어지기 전에 복원한다.
            OCTOVT_ETHERNET_IEC61850.Parameters.OvtCalibParameters.LoadFromConfig();

            Application.Run(new MainForm());
        }

    }
}