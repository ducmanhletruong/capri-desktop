// Independent entry point: the desktop installer, updater, mods and account are never started.
using System;
using System.IO;
using System.Windows.Forms;
using System.Web.Script.Serialization;

namespace CapriDesktop
{
    internal static class GameEntry
    {
        internal static readonly string Root = AppDomain.CurrentDomain.BaseDirectory;
        internal static readonly string Home = Path.Combine(Root, "GameProfile");
        internal static readonly JavaScriptSerializer Json = new JavaScriptSerializer { MaxJsonLength = 1048576 };
        internal static int Exit = 1;

        [STAThread]
        private static int Main(string[] args)
        {
            Directory.CreateDirectory(Home);
            string mode = args.Length == 0 ? "" : args[0];
            try
            {
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                Application.SetUnhandledExceptionMode(UnhandledExceptionMode.ThrowException);
                using (var form = new ArenaForm(mode == "--bench-game")) Application.Run(form);
                return Exit;
            }
            catch (Exception ex)
            {
                File.WriteAllText(Path.Combine(Home,"error.txt"),ex.ToString());
                if (mode == "") MessageBox.Show(ex.Message,"Capri Game Mode");
                return 1;
            }
        }
    }
}
