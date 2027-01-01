using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;

namespace WpfApp1
{
    // 应用内更新入口：设置页的「检查更新」按钮、页头的新版本药丸、启动时的自动检查。
    // 检查/下载/安装的实现在 Platform/UpdateService.cs，弹窗是 UpdateWindow。
    public partial class MainWindow
    {
        private bool _updateCheckRunning;

        private void CheckUpdateButton_Click(object sender, RoutedEventArgs e)
        {
            if (_updateCheckRunning) return;
            _updateCheckRunning = true;
            if (CheckUpdateButton != null) CheckUpdateButton.IsEnabled = false;
            if (UpdateHintText != null) UpdateHintText.Text = LocalizeUiText("开始检查更新…");
            ShowUpdateWindow(askedByUser: true);
            Dispatcher.BeginInvoke(new Action(ResetUpdateCheckState), DispatcherPriority.Background);
        }

        private void ResetUpdateCheckState()
        {
            _updateCheckRunning = false;
            if (CheckUpdateButton != null) CheckUpdateButton.IsEnabled = true;
            // UpdateWindow 关闭后把状态写回（它自己会更新药丸）
        }

        private void UpdateAvailablePill_Click(object sender, RoutedEventArgs e)
        {
            ShowUpdateWindow(askedByUser: true);
        }

        private void ShowUpdateWindow(bool askedByUser)
        {
            var window = new UpdateWindow(askedByUser) { Owner = this };
            window.Closed += (_, _) => RefreshUpdateHint();
            window.Show();
        }

        // 设置页状态行 + 药丸的统一刷新：检查结果由 UpdateWindow 写入 PendingUpdate。
        internal void RefreshUpdateHint()
        {
            var pending = UpdateWindow.PendingUpdate;
            if (pending != null)
            {
                if (UpdateAvailablePill != null)
                {
                    UpdateAvailablePill.Visibility = Visibility.Visible;
                    if (UpdateAvailablePillText != null)
                    {
                        UpdateAvailablePillText.Text = LocalizeUiText("有新版本 V{0}").Replace("{0}", pending.LatestVersion);
                    }
                }
                if (UpdateHintText != null)
                {
                    UpdateHintText.Text = LocalizeUiText("有新版本 V{0}").Replace("{0}", pending.LatestVersion);
                }
                if (UpdateStatusText != null)
                {
                    UpdateStatusText.Text = LocalizeUiText("有新版本 V{0}").Replace("{0}", pending.LatestVersion);
                }
            }
            else
            {
                if (UpdateAvailablePill != null) UpdateAvailablePill.Visibility = Visibility.Collapsed;
                if (UpdateHintText != null) UpdateHintText.Text = "";
                if (UpdateStatusText != null)
                {
                    UpdateStatusText.Text = LocalizeUiText("当前版本 V") + AppVersionInfo.AppVersion;
                }
            }
        }

        // 启动后延迟一次自动检查（不开弹窗，只在发现新版本时出现药丸 + 轻提示）。
        private void StartAutoUpdateCheck()
        {
            if (!GlassSettings.Current.AutoCheckUpdate) return;
            Dispatcher.BeginInvoke(new Action(async () =>
            {
                try
                {
                    var result = await System.Threading.Tasks.Task.Run(() => UpdateService.CheckAsync());
                    if (result.HasUpdate)
                    {
                        UpdateWindow.PendingUpdate = result;
                        RefreshUpdateHint();
                        AddLogMessage("系统", LocalizeUiText("有新版本 V{0}").Replace("{0}", result.LatestVersion) + "  " + result.ReleaseUrl);
                    }
                }
                catch
                {
                    AddLogMessage("系统", LocalizeUiText("启动时自动检查更新失败"));
                }
            }), DispatcherPriority.ApplicationIdle);
        }

        private void AutoCheckUpdateToggle_Click(object sender, RoutedEventArgs e)
        {
            var s = GlassSettings.Current;
            s.AutoCheckUpdate = AutoCheckUpdateToggle.IsChecked == true;
            s.Save();
            AddLogMessage("系统", s.AutoCheckUpdate ? "已开启自动检查更新" : "已关闭自动检查更新");
        }
    }
}
