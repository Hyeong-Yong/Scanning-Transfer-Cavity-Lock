namespace StclMonitor
{
    internal static class Program
    {
        [STAThread]
        private static void Main()
        {
            // Set the DPI mode before any window exists; after that it is ignored.
            // ApplicationHighDpiMode in the csproj says the same thing to the SDK, but
            // this call does not depend on the source generator having run.
            Application.SetHighDpiMode(HighDpiMode.SystemAware);
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);

            // A stray exception on the UI thread should name itself, not vanish behind the
            // default "continue / quit" dialog with no context.
            Application.ThreadException += OnThreadException;
            Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);

            Application.Run(new MainForm());
        }

        private static void OnThreadException(object sender, System.Threading.ThreadExceptionEventArgs e)
        {
            try
            {
                MessageBox.Show("Unhandled UI error:" + Environment.NewLine + Environment.NewLine
                                + e.Exception.Message,
                                "Scanning Transfer Cavity Lock Monitor",
                                MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            catch (Exception)
            {
                // Nothing useful left to do if even the message box fails.
            }
        }
    }
}
