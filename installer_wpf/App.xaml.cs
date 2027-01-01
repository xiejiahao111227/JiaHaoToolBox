using System;
using System.Windows;

namespace JiaHaoToolBox.Setup
{
    public partial class App : Application
    {
        protected override void OnStartup(StartupEventArgs e)
        {
            base.OnStartup(e);

            // 应用内更新以 /SILENT 启动安装器：不显示界面，直接静默安装后退出。
            if (InstallerCore.IsSilent(e.Args))
            {
                int code = InstallerCore.RunSilent(e.Args);
                Shutdown(code);
                return;
            }

            var window = new MainWindow();
            MainWindow = window;
            window.Show();
        }
    }
}
