using System;
using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

namespace JiaHaoToolBox.Setup
{
    public partial class MainWindow : Window
    {
        private enum Stage { Setup, Installing, Done, Error }

        private static readonly string[] InstallSteps =
        {
            "正在准备安装程序…",
            "正在写入程序文件…",
            "正在创建开始菜单和快捷方式…",
            "正在注册卸载信息…",
            "即将完成…"
        };

        private Stage _stage = Stage.Setup;
        private ExistingInstall _existing;
        private string _installedDir = "";
        private string _lastLogPath = "";
        private string _defaultDir = InstallerCore.DefaultInstallDir;
        private int _waitPid;
        private bool _closingForFinish;
        private int _statusIndex;
        private double _marqueePos = -160;

        private readonly DispatcherTimer _statusTimer = new() { Interval = TimeSpan.FromMilliseconds(1500) };
        private readonly DispatcherTimer _marqueeTimer = new() { Interval = TimeSpan.FromMilliseconds(16) };

        public MainWindow()
        {
            InitializeComponent();
            Loaded += OnLoaded;
            Closing += OnClosing;
            Closed += (_, _) => { InstallerCore.Cleanup(); Application.Current?.Shutdown(); };
            _statusTimer.Tick += (_, _) =>
            {
                if (_stage != Stage.Installing) return;
                _statusIndex = Math.Min(_statusIndex + 1, InstallSteps.Length - 1);
                InstallStatusText.Text = InstallSteps[_statusIndex];
            };
            _marqueeTimer.Tick += (_, _) => UpdateMarquee();

            foreach (string a in Environment.GetCommandLineArgs())
            {
                if (a.StartsWith("/updatefrom=", StringComparison.OrdinalIgnoreCase) &&
                    int.TryParse(a.Substring("/updatefrom=".Length), out int pid))
                {
                    _waitPid = pid;
                }
            }
        }

        // ---------- 初始化 ----------
        private void OnLoaded(object sender, RoutedEventArgs e)
        {
            _existing = InstallerCore.DetectExisting();
            _defaultDir = _existing?.Path ?? InstallerCore.DefaultInstallDir;
            PathTextBox.Text = _defaultDir;
            PathTextBox.CaretIndex = PathTextBox.Text.Length;
            RefreshUpgradeState();
        }

        private void Window_SizeChanged(object sender, SizeChangedEventArgs e)
        {
            if (RootGrid != null && e.NewSize.Width > 0 && e.NewSize.Height > 0)
            {
                RootGrid.Clip = new RectangleGeometry(new Rect(0, 0, e.NewSize.Width, e.NewSize.Height), 16, 16);
            }
        }

        private void OnClosing(object? sender, System.ComponentModel.CancelEventArgs e)
        {
            if (_stage == Stage.Installing && !_closingForFinish)
            {
                e.Cancel = true;
                return;
            }
            _statusTimer.Stop();
            _marqueeTimer.Stop();
        }

        // ---------- 标题栏 ----------
        private void TitleBar_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            if (_stage == Stage.Installing) return;
            if (e.ButtonState == MouseButtonState.Pressed)
            {
                try { DragMove(); } catch { }
            }
        }

        private void MinimizeButton_Click(object sender, RoutedEventArgs e)
        {
            if (_stage == Stage.Installing) return;
            WindowState = WindowState.Minimized;
        }

        private void CloseButton_Click(object sender, RoutedEventArgs e)
        {
            if (_stage == Stage.Installing) return;
            Close();
        }

        private void CancelButton_Click(object sender, RoutedEventArgs e)
        {
            if (_stage == Stage.Installing) return;
            Close();
        }

        // ---------- 路径 ----------
        private static string NormalizePath(string raw)
        {
            if (string.IsNullOrWhiteSpace(raw)) return "";
            string s = raw.Trim().Trim('"').Trim();
            try { s = Environment.ExpandEnvironmentVariables(s); } catch { }
            s = s.Replace('/', '\\');
            while (s.Length > 3 && s.EndsWith("\\")) s = s.Substring(0, s.Length - 1);
            return s;
        }

        private static string ValidatePath(string path)
        {
            if (string.IsNullOrWhiteSpace(path) || !Path.IsPathRooted(path) || path.Length < 3 || path[1] != ':')
            {
                return "请输入完整的安装路径，例如 D:\\Programs\\JiaHaoToolBox";
            }
            string full;
            try { full = Path.GetFullPath(path); }
            catch { return "安装路径包含无效字符，请重新输入。"; }

            string winDir = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
            string programFiles = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
            string programFilesX86 = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86);
            bool IsUnder(string root)
            {
                if (string.IsNullOrEmpty(root)) return false;
                string r = root.TrimEnd('\\') + "\\";
                return full.StartsWith(r, StringComparison.OrdinalIgnoreCase);
            }
            if (full.TrimEnd('\\').Length <= 3 || IsUnder(winDir) || IsUnder(programFiles) || IsUnder(programFilesX86))
            {
                return "不能安装到系统目录或磁盘根目录。请选择当前用户可写的文件夹，例如 D:\\Programs\\JiaHaoToolBox。";
            }
            if (full.Length > 160) return "安装路径过长，请选择更短的位置。";
            return null;
        }

        private void ShowPathError(string message)
        {
            if (string.IsNullOrEmpty(message))
            {
                PathErrorText.Visibility = Visibility.Collapsed;
                PathErrorText.Text = "";
            }
            else
            {
                PathErrorText.Text = message;
                PathErrorText.Visibility = Visibility.Visible;
            }
        }

        private void RefreshUpgradeState()
        {
            if (UpgradeTag == null || InstallButtonText == null) return;
            string current = NormalizePath(PathTextBox.Text);
            bool upgrading = _existing != null &&
                             string.Equals(NormalizePath(_existing.Path), current, StringComparison.OrdinalIgnoreCase);
            bool sameVersion = upgrading &&
                               string.Equals(_existing.Version, InstallerCore.AppVersion, StringComparison.OrdinalIgnoreCase);

            InstallButtonText.Text = upgrading ? (sameVersion ? "重新安装" : "升级安装") : "开始安装";
            if (upgrading)
            {
                LocationSubtitle.Text = string.IsNullOrEmpty(_existing.Version)
                    ? "检测到已安装的嘉豪工具箱，继续安装将覆盖原文件并保留配置。"
                    : $"检测到已安装版本 v{_existing.Version}，继续安装将覆盖原文件并保留配置。";
                UpgradeTag.Visibility = Visibility.Visible;
                UpgradeTagText.Text = sameVersion ? "重新安装" : "覆盖升级";
            }
            else
            {
                LocationSubtitle.Text = "默认安装到当前用户目录，无需管理员权限。";
                UpgradeTag.Visibility = Visibility.Collapsed;
            }
        }

        private void PathTextBox_TextChanged(object sender, System.Windows.Controls.TextChangedEventArgs e)
        {
            ShowPathError(null);
            RefreshUpgradeState();
        }

        private void PathTextBox_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Enter)
            {
                e.Handled = true;
                InstallButton_Click(this, new RoutedEventArgs());
            }
        }

        private void BrowseButton_Click(object sender, RoutedEventArgs e)
        {
            if (_stage == Stage.Installing) return;
            try
            {
                var dlg = new Microsoft.Win32.OpenFolderDialog
                {
                    Title = "选择嘉豪工具箱的安装位置",
                    Multiselect = false,
                };
                string current = NormalizePath(PathTextBox.Text);
                if (Directory.Exists(current)) dlg.InitialDirectory = current;
                else
                {
                    try
                    {
                        string parent = Path.GetDirectoryName(current);
                        if (!string.IsNullOrEmpty(parent) && Directory.Exists(parent)) dlg.InitialDirectory = parent;
                    }
                    catch { }
                }
                if (dlg.ShowDialog(this) == true)
                {
                    PathTextBox.Text = NormalizePath(dlg.FolderName);
                    PathTextBox.CaretIndex = PathTextBox.Text.Length;
                }
            }
            catch (Exception ex)
            {
                ShowPathError("无法打开文件夹选择窗口，请直接输入安装路径。（" + ex.Message + "）");
            }
        }

        private void ResetPath_Click(object sender, MouseButtonEventArgs e)
        {
            if (_stage == Stage.Installing) return;
            PathTextBox.Text = _defaultDir;
            PathTextBox.CaretIndex = PathTextBox.Text.Length;
        }

        private void DesktopShortcutRow_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
        {
            if (_stage != Stage.Setup) return;
            DesktopShortcutCheck.IsChecked = DesktopShortcutCheck.IsChecked != true;
        }

        // ---------- 安装流程 ----------
        private async void InstallButton_Click(object sender, RoutedEventArgs e)
        {
            if (_stage == Stage.Installing) return;

            string dir = NormalizePath(PathTextBox.Text);
            string error = ValidatePath(dir);
            if (error != null)
            {
                ShowPathError(error);
                return;
            }
            PathTextBox.Text = dir;
            try
            {
                Directory.CreateDirectory(dir);
            }
            catch
            {
                ShowPathError("无法创建安装目录，请检查路径是否可写。");
                return;
            }
            ShowPathError(null);
            _installedDir = dir;
            bool desktop = DesktopShortcutCheck.IsChecked == true;
            int waitPid = _waitPid;

            GoInstalling();

            Action<string> progress = msg => Dispatcher.BeginInvoke(new Action(() =>
            {
                if (_stage == Stage.Installing && !string.IsNullOrEmpty(msg)) InstallStatusText.Text = msg;
            }));

            InstallOutcome outcome = await System.Threading.Tasks.Task.Run(() =>
                InstallerCore.RunInstall(dir, desktop, waitPid, progress));
            _lastLogPath = outcome.LogPath;
            if (outcome.Success)
            {
                GoDone();
            }
            else
            {
                GoError(outcome.Error);
            }
        }

        private void GoInstalling()
        {
            _stage = Stage.Installing;
            SetupView.Visibility = Visibility.Collapsed;
            DoneView.Visibility = Visibility.Collapsed;
            ErrorView.Visibility = Visibility.Collapsed;
            InstallingView.Visibility = Visibility.Visible;
            InstallButton.IsEnabled = false;
            BrowseButton.IsEnabled = false;
            CancelButton.IsEnabled = false;
            MinimizeButton.IsEnabled = false;
            CloseButton.IsEnabled = false;
            _statusIndex = 0;
            InstallStatusText.Text = InstallSteps[0];
            _statusTimer.Start();
            _marqueePos = -160;
            _marqueeTimer.Start();
        }

        private void UpdateMarquee()
        {
            double width = ProgressTrack.ActualWidth;
            if (width <= 0) return;
            _marqueePos += 4.2;
            if (_marqueePos > width) _marqueePos = -160;
            ProgressThumbTransform.X = _marqueePos;
        }

        private void GoDone()
        {
            StopTimers();
            _stage = Stage.Done;
            InstallingView.Visibility = Visibility.Collapsed;
            DoneView.Visibility = Visibility.Visible;
            DonePathText.Text = _installedDir;
            DoneSubtitle.Text = $"嘉豪工具箱 {InstallerCore.AppVersion} 已成功安装到你的电脑。";
            LaunchCheck.IsChecked = true;
        }

        private void GoError(string message)
        {
            StopTimers();
            _stage = Stage.Error;
            InstallingView.Visibility = Visibility.Collapsed;
            ErrorView.Visibility = Visibility.Visible;
            ErrorMessageText.Text = string.IsNullOrWhiteSpace(message) ? "安装过程中出现未知错误。" : message;
        }

        private void StopTimers()
        {
            _statusTimer.Stop();
            _marqueeTimer.Stop();
        }

        private void RetryButton_Click(object sender, RoutedEventArgs e)
        {
            _stage = Stage.Setup;
            ErrorView.Visibility = Visibility.Collapsed;
            SetupView.Visibility = Visibility.Visible;
            InstallButton.IsEnabled = true;
            BrowseButton.IsEnabled = true;
            CancelButton.IsEnabled = true;
            MinimizeButton.IsEnabled = true;
            CloseButton.IsEnabled = true;
            _existing = InstallerCore.DetectExisting();
            RefreshUpgradeState();
        }

        // ---------- 完成页 ----------
        private void LaunchRow_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
        {
            if (_stage != Stage.Done) return;
            LaunchCheck.IsChecked = LaunchCheck.IsChecked != true;
        }

        private void OpenInstallDir_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                if (Directory.Exists(_installedDir))
                {
                    Process.Start(new ProcessStartInfo("explorer.exe", "\"" + _installedDir + "\"") { UseShellExecute = true });
                }
            }
            catch { }
        }

        private void FinishButton_Click(object sender, RoutedEventArgs e)
        {
            if (LaunchCheck.IsChecked == true)
            {
                try
                {
                    string exe = Path.Combine(_installedDir, InstallerCore.AppExeName);
                    if (File.Exists(exe))
                    {
                        Process.Start(new ProcessStartInfo(exe) { UseShellExecute = true, WorkingDirectory = _installedDir });
                    }
                }
                catch { }
            }
            _closingForFinish = true;
            Close();
        }

        // ---------- 失败页 ----------
        private void OpenLog_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                if (!string.IsNullOrEmpty(_lastLogPath) && File.Exists(_lastLogPath))
                {
                    Process.Start(new ProcessStartInfo(_lastLogPath) { UseShellExecute = true });
                }
                else
                {
                    string dir = Path.Combine(Path.GetTempPath());
                    Process.Start(new ProcessStartInfo("explorer.exe", "\"" + dir + "\"") { UseShellExecute = true });
                }
            }
            catch { }
        }
    }
}
