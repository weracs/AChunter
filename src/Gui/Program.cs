using System;
using System.IO;
using System.Windows.Forms;

namespace Achunter.Gui
{
    internal static class Program
    {
        [STAThread]
        private static void Main()
        {
            try
            {
                System.Net.ServicePointManager.SecurityProtocol |= System.Net.SecurityProtocolType.Tls12;
            }
            catch { }

            Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
            Application.ThreadException += delegate(object sender, System.Threading.ThreadExceptionEventArgs e)
            {
                ReportCrash(e.Exception);
            };
            AppDomain.CurrentDomain.UnhandledException += delegate(object sender, UnhandledExceptionEventArgs e)
            {
                ReportCrash(e.ExceptionObject as Exception);
            };

            try
            {
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                Application.Run(new MainForm());
            }
            catch (Exception ex)
            {
                ReportCrash(ex);
            }
        }

        private static void ReportCrash(Exception ex)
        {
            try
            {
                string dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "ACHunter");
                Directory.CreateDirectory(dir);
                File.AppendAllText(Path.Combine(dir, "crash.log"),
                    DateTime.Now.ToString("u") + Environment.NewLine +
                    (ex == null ? "(bilinmeyen hata)" : ex.ToString()) + Environment.NewLine +
                    new string('-', 60) + Environment.NewLine);
            }
            catch { }

            try
            {
                MessageBox.Show(
                    "ACHunter beklenmeyen bir hatayla karsilasti:\n\n" +
                    (ex == null ? "bilinmeyen hata" : ex.Message) +
                    "\n\nAyrinti: %APPDATA%\\ACHunter\\crash.log",
                    "ACHunter", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            catch { }
        }
    }
}
