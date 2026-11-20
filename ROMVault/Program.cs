using Extensions;
using RomVaultCore;
using RomVaultCore.FixFile.FixAZipCore;
using RomVaultCore.RvDB;
using RomVaultCore.Utils;
using System;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Threading;
using System.Windows.Forms;
using TrrntZipUICore;

namespace ROMVault
{
    internal static class Program
    {
        private static readonly Version Version = Assembly.GetEntryAssembly().GetName().Version;
        public static string strVersion;

        public static FrmMain frmMain;

        private static Mutex mutex = null;

        [STAThread]
        private static void Main(string[] args)
        {
            strVersion = $"{Version.Major}.{Version.Minor}.{Version.Build}";
            if (Version.Revision > 0)
                strVersion += $" WIP{Version.Revision}";

            Application.SetCompatibleTextRenderingDefault(false);
#if NET10_0 || NET11_0
            Application.SetHighDpiMode(HighDpiMode.DpiUnaware);
            Application.SetDefaultFont(new Font(new FontFamily("Microsoft Sans Serif"), 8.25f));
#endif

            Settings.readSettings += ExtHelper.readSettings;
            Settings.writeSettings += ExtHelper.writeSettings;

            Settings.checkdirs();
            Settings.rvSettings = new Settings();
            Settings.rvSettings = Settings.SetDefaults(out string errorReadingSettings);



            if (!string.IsNullOrWhiteSpace(errorReadingSettings))
                MessageBox.Show(errorReadingSettings, "Error Reading Settings", MessageBoxButtons.OK, MessageBoxIcon.Error);


            if (args.Length == 1 && args[0] == "sam")
            {
                TzipSettings.outDir = "config";
                FrmTrrntzip frmTrrntzip = new FrmTrrntzip();
                frmTrrntzip.Text = $"SAM-UI ({strVersion})";
                if (Settings.rvSettings.Darkness)
                    Dark.dark.SetColors(frmTrrntzip);
                Application.Run(frmTrrntzip);
                return;
            }

            ReportError.ErrorForm += ShowErrorForm;
            ReportError.Dialog += ShowDialog;
            ReportError.SendErrorMessageExternalLink += ExtHelper.SendErrorMessage;
            RvFile.sendMIA += MIA.SendMIAFound;
            RomVaultCore.ReadDat.DatUpdate.UpdateMIAExternal += MIA.UpdateMIA;
#if NET10_0 || NET11_0
            string appName = Environment.ProcessPath;
#else
            string appName = Assembly.GetEntryAssembly().Location;
#endif
            appName = Path.GetDirectoryName(appName);
            appName = appName.Replace("\\", "_");
            appName = appName.Replace("/", "_");
            appName = appName.Replace(":", "_");
            appName = appName.Replace(".", "_");

            mutex = new Mutex(true, appName, out bool createdNew);
            if (!createdNew)
            {
                DialogResult res = MessageBox.Show($"You cannot run two copies of the same instance of RomVault.", $"You are already running RomVault", MessageBoxButtons.OK, MessageBoxIcon.Exclamation);
                return;
            }

            ExtHelper.StartUpChecks(Version);


            Dark.dark.darkEnabled = Settings.rvSettings.Darkness;

            if (!Settings.rvSettings.Darkness)
            {
                Application.EnableVisualStyles();
            }
#if !DEBUG
            Application.ThreadException += ReportError.UnhandledExceptionHandler;
#endif

            FrmSplashScreen progress = new FrmSplashScreen();
            progress.ShowDialog();
            progress.Dispose();


            FindSourceFile.SetFixOrderSettings();

            RootDirsCreate.CheckDatRoot();
            RootDirsCreate.CheckRomRoot();
            RootDirsCreate.CheckToSort();

            frmMain = new FrmMain();
            Application.Run(frmMain);

            RomVaultCore.ReportError.Close();
        }

        public static void ShowErrorForm(string message)
        {
            FrmShowError fshow = new FrmShowError();
            fshow.settype(message);
            fshow.ShowDialog();
        }

        public static void ShowDialog(string text, string caption)
        {
            MessageBox.Show(text, caption, MessageBoxButtons.OK, MessageBoxIcon.Exclamation);
        }
    }
}