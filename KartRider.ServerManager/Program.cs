using System;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace KartRider.ServerManager
{
    internal static class Program
    {
        [STAThread]
        private static void Main(string[] args)
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);

            // 无 GUI 的构建/CI 自检：只构造窗体，不进入消息循环
            if (args != null && args.Any(a => string.Equals(a, "--selftest", StringComparison.OrdinalIgnoreCase)))
            {
                using var form = new ManagerForm();
                form.CreateControl();
                File.WriteAllText(Path.Combine(AppContext.BaseDirectory, "ServerManager.selftest.ok"), "ok");
                return;
            }

            Application.Run(new ManagerForm());
        }
    }
}
