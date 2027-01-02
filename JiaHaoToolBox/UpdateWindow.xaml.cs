using System;
using System.Diagnostics;
using System.Globalization;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using WpfApp1;

namespace WpfApp1
{
    // Prism 风格更新弹窗：玻璃卡片 + 标题 + 说明区 + 进度条 + 胶囊按钮。
    // 对照嘉豪Clash 的「发现新版本 → 下载 → 安装」流程，全部在一个窗口里完成。
    public partial class UpdateWindow : Window
    {
        private enum Stage { Checking, Available, UpToDate, Error, Downloading, Ready }

        private readonly bool _askedByUser;
        private UpdateCheckResult? _result;
        private string? _installerPath;
        private CancellationTokenSource? _cts;

        // 最近一次检查到的新版本（页头药丸与设置页提示读取它）；没有新版本时为 null。
        public static UpdateCheckResult? PendingUpdate { get; set; }

        public UpdateWindow(bool askedByUser)
        {
            InitializeComponent();
            _askedByUser = askedByUser;
            Owner = System.Windows.Application.Current?.MainWindow;
            Loaded += (_, _) => RunCheck();
            UpdateService.DownloadProgressChanged += OnDownloadProgress;
        }

        private void OnDownloadProgress(int percent, long received, long total)
        {
            Dispatcher.BeginInvoke(() =>
            {
                ProgressBar.Value = percent;
                ProgressPercentText.Text = percent + "%";
                ProgressText.Text = FormatBytes(received) + " / " + FormatBytes(total);
            });
        }

        protected override void OnClosed(EventArgs e)
        {
            UpdateService.DownloadProgressChanged -= OnDownloadProgress;
            _cts?.Cancel();
            base.OnClosed(e);
        }

        private static string FormatBytes(long bytes)
        {
            if (bytes <= 0) return "0.0 MB";
            double mb = bytes / 1048576.0;
            if (mb >= 1024) return (mb / 1024.0).ToString("0.00", CultureInfo.InvariantCulture) + " GB";
            if (mb < 1) return (bytes / 1024.0).ToString("0.0", CultureInfo.InvariantCulture) + " KB";
            return mb.ToString("0.0", CultureInfo.InvariantCulture) + " MB";
        }

        // 复用主窗口的译文表：英文/日文界面下弹窗文案跟着换。
        private string Localize(string zh) => System.Windows.Application.Current?.MainWindow is MainWindow mw ? mw.LocalizeUiText(zh) : zh;

        private void SetStage(Stage stage, string title, string message, bool showBar = false)
        {
            TitleText.Text = title;
            MessageText.Text = message;
            ProgressPanel.Visibility = showBar ? Visibility.Visible : Visibility.Collapsed;
            PrimaryButton.Visibility = stage is Stage.Available or Stage.Ready or Stage.Error ? Visibility.Visible : Visibility.Collapsed;
            SecondaryButton.Visibility = stage is Stage.Downloading ? Visibility.Visible : Visibility.Collapsed;
            PrimaryButton.Content = stage switch
            {
                Stage.Available => Localize("立即更新"),
                Stage.Ready => Localize("立即安装"),
                Stage.Error => Localize("打开发布页"),
                _ => Localize("确定"),
            };
        }

        private async void RunCheck()
        {
            SetStage(Stage.Checking, Localize("检查更新"), Localize("正在连接 GitHub…"));
            try
            {
                var result = await Task.Run(() => UpdateService.CheckAsync());
                _result = result;
                if (result.HasUpdate)
                {
                    PendingUpdate = result;
                    (System.Windows.Application.Current?.MainWindow as MainWindow)?.RefreshUpdateHint();
                    string notes = string.IsNullOrWhiteSpace(result.Notes) ? "" : result.Notes!;
                    if (notes.Length > 800) notes = notes.Substring(0, 800) + "…";
                    SetStage(Stage.Available,
                        string.Format(Localize("发现新版本 V{0}"), result.LatestVersion),
                        notes.Length > 0 ? notes : Localize("查看 Release 页了解本次更新内容。"));
                }
                else if (_askedByUser)
                {
                    SetStage(Stage.UpToDate, Localize("检查更新"), Localize("当前已是最新版本。"));
                    PendingUpdate = null;
                    (System.Windows.Application.Current?.MainWindow as MainWindow)?.RefreshUpdateHint();
                    AutoCloseIfNotUser();
                }
                else
                {
                    Close();
                }
            }
            catch (Exception ex)
            {
                if (!_askedByUser) { Close(); return; }
                SetStage(Stage.Error, Localize("检查更新失败"), ex.Message);
            }
        }

        private void AutoCloseIfNotUser()
        {
            var timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(3) };
            timer.Tick += (_, _) => { timer.Stop(); Close(); };
            timer.Start();
        }

        private async void PrimaryButton_Click(object sender, RoutedEventArgs e)
        {
            if (_result == null) return;
            if (_installerPath != null)
            {
                UpdateService.LaunchInstaller(_installerPath);
                return;
            }
            if (PrimaryButton.Content is string s && s == Localize("打开发布页"))
            {
                OpenUrl(_result.ReleaseUrl!);
                Close();
                return;
            }

            SetStage(Stage.Downloading, Localize("正在下载更新"), Localize("准备下载…"), showBar: true);
            ProgressBar.Value = 0;
            ProgressPercentText.Text = "0%";
            ProgressText.Text = _result.DownloadSize is > 0
                ? "0.0 MB / " + FormatBytes(_result.DownloadSize.Value)
                : "0.0 MB";
            PrimaryButton.Visibility = Visibility.Collapsed;
            _cts = new CancellationTokenSource();
            try
            {
                var result = _result;
                _installerPath = await Task.Run(() => UpdateService.DownloadInstallerAsync(result!, _cts!.Token));
                SetStage(Stage.Ready,
                    Localize("更新已就绪"),
                    string.Format(Localize("安装包已下载完成。点击“立即安装”将关闭本程序并启动安装。"), result!.LatestVersion));
            }
            catch (OperationCanceledException)
            {
                Close();
            }
            catch (Exception ex)
            {
                SetStage(Stage.Error, Localize("下载失败"), ex.Message);
            }
        }

        private void SecondaryButton_Click(object sender, RoutedEventArgs e)
        {
            _cts?.Cancel();
        }

        private static void OpenUrl(string url)
        {
            try { Process.Start(new ProcessStartInfo(url) { UseShellExecute = true }); } catch { }
        }
    }
}
