using System;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace LauncherClient
{
    internal static class Program
    {
        [STAThread]
        private static void Main(string[] args)
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);

            if (args != null && args.Any(a => string.Equals(a, "--selftest", StringComparison.OrdinalIgnoreCase)))
            {
                using var form = new ClientForm();
                form.CreateControl();
                File.WriteAllText(Path.Combine(AppContext.BaseDirectory, "LauncherClient.selftest.ok"), "ok");
                return;
            }

            Application.Run(new ClientForm());
        }
    }
}
