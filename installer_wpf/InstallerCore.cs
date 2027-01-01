using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace JiaHaoToolBox.Setup
{
    public sealed record ExistingInstall(string Path, string Version);

    public sealed record InstallOutcome(bool Success, int ExitCode, string LogPath, string Error);

    /// <summary>
    /// 安装核心的包装：本 exe 末尾追加了 Inno Setup 静默核心。
    /// 尾部布局：[核心字节][8 字节长度 LE][8 字节 "JTBINNER"]。
    /// </summary>
    public static class InstallerCore
    {
        public const string AppExeName = "JiaHaoToolBox.exe";
        public const string AppDisplayName = "嘉豪工具箱";
        public const string AppVersion = "1.9.3";
        public const string UninstallKey =
            @"Software\Microsoft\Windows\CurrentVersion\Uninstall\{7F3D1C94-2B6E-4A58-9C07-D5E8A1F4B620}_is1";

        private const string PayloadMagic = "JTBINNER";
        private static string _tempDir;
        private static string _corePath;
        private static string _logPath;

        public static string DefaultInstallDir => Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "Programs", "JiaHaoToolBox");

        public static string LogPath => _logPath ?? string.Empty;

        // ---------- 已安装检测（Inno 卸载注册表项，其次默认目录） ----------
        public static ExistingInstall DetectExisting()
        {
            // Inno 卸载项：管理员上下文安装时在 HKLM\Software（或 WOW6432Node），普通用户安装在 HKCU。
            string[] subKeys =
            {
                @"Software\Microsoft\Windows\CurrentVersion\Uninstall\{7F3D1C94-2B6E-4A58-9C07-D5E8A1F4B620}_is1",
                @"Software\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall\{7F3D1C94-2B6E-4A58-9C07-D5E8A1F4B620}_is1",
            };
            foreach (RegistryKey root in new[] { Registry.CurrentUser, Registry.LocalMachine })
            {
                foreach (string sub in subKeys)
                {
                    try
                    {
                        using var key = root.OpenSubKey(sub);
                        string dir = key?.GetValue("InstallLocation") as string;
                        string version = key?.GetValue("DisplayVersion") as string;
                        if (string.IsNullOrWhiteSpace(dir)) continue;
                        dir = dir.Trim().Trim('"').TrimEnd('\\');
                        if (!File.Exists(Path.Combine(dir, AppExeName))) continue;
                        version = NormalizeVersion(version);
                        if (string.IsNullOrEmpty(version)) version = ReadVersionFromDir(dir);
                        return new ExistingInstall(dir, version ?? string.Empty);
                    }
                    catch { }
                }
            }
            try
            {
                string dir = DefaultInstallDir;
                if (File.Exists(Path.Combine(dir, AppExeName)))
                {
                    return new ExistingInstall(dir, ReadVersionFromDir(dir) ?? string.Empty);
                }
            }
            catch { }
            return null;
        }
        private static string NormalizeVersion(string raw)
        {
            if (string.IsNullOrWhiteSpace(raw)) return null;
            string v = raw.Trim();
            int plus = v.IndexOf('+');
            if (plus >= 0) v = v.Substring(0, plus);
            return v;
        }

        private static string ReadVersionFromDir(string dir)
        {
            try
            {
                var info = FileVersionInfo.GetVersionInfo(Path.Combine(dir, AppExeName));
                return NormalizeVersion(info.ProductVersion) ?? NormalizeVersion(info.FileVersion);
            }
            catch { return null; }
        }

        // ---------- 参数 ----------
        public static bool IsSilent(string[] args) =>
            args.Any(a => a.Equals("/SILENT", StringComparison.OrdinalIgnoreCase) ||
                          a.Equals("/VERYSILENT", StringComparison.OrdinalIgnoreCase));

        private static string ArgValue(string[] args, string name)
        {
            string prefix = "/" + name + "=";
            foreach (var a in args)
            {
                if (a.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)) return a.Substring(prefix.Length).Trim('"');
            }
            return null;
        }

        // ---------- 核心解包 ----------
        private static bool EnsureCore(out string error)
        {
            error = null;
            if (!string.IsNullOrEmpty(_corePath) && File.Exists(_corePath)) return true;
            try
            {
                string self = Environment.ProcessPath;
                if (string.IsNullOrEmpty(self)) self = Process.GetCurrentProcess().MainModule?.FileName;
                using var fs = new FileStream(self, FileMode.Open, FileAccess.Read, FileShare.Read);
                if (fs.Length < 64) { error = "安装程序文件不完整，请重新下载。"; return false; }
                byte[] tail = new byte[16];
                fs.Seek(-16, SeekOrigin.End);
                fs.ReadExactly(tail, 0, 16);
                ulong len = BitConverter.ToUInt64(tail, 0);
                string magic = Encoding.ASCII.GetString(tail, 8, 8);
                if (magic != PayloadMagic || len == 0 || len > (ulong)fs.Length - 64)
                {
                    error = "未找到内嵌安装核心，请重新下载完整的安装程序。";
                    return false;
                }
                if (string.IsNullOrEmpty(_tempDir))
                {
                    _tempDir = Path.Combine(Path.GetTempPath(), "JiaHaoToolBox-Setup-" + Environment.ProcessId);
                    Directory.CreateDirectory(_tempDir);
                }
                _corePath = Path.Combine(_tempDir, "JiaHaoToolBox-Core.exe");
                _logPath = Path.Combine(_tempDir, "jtb-setup.log");
                fs.Seek(-16 - (long)len, SeekOrigin.End);
                using var output = new FileStream(_corePath, FileMode.Create, FileAccess.Write, FileShare.None);
                byte[] buffer = new byte[1 << 20];
                ulong left = len;
                while (left > 0)
                {
                    int want = (int)Math.Min((ulong)buffer.Length, left);
                    int got = fs.Read(buffer, 0, want);
                    if (got <= 0) break;
                    output.Write(buffer, 0, got);
                    left -= (ulong)got;
                }
                if (left != 0) { error = "解压安装核心失败。"; return false; }
                return true;
            }
            catch (Exception ex)
            {
                error = "解压安装核心失败：" + ex.Message;
                return false;
            }
        }

        // ---------- 执行安装 ----------
        public static InstallOutcome RunInstall(string dir, bool desktopShortcut, int waitPid, Action<string> progress = null)
        {
            if (!EnsureCore(out string error))
            {
                return new InstallOutcome(false, -1, _logPath ?? string.Empty, error);
            }

            progress?.Invoke("正在准备安装程序…");
            try
            {
                Directory.CreateDirectory(dir);
            }
            catch (Exception ex)
            {
                return new InstallOutcome(false, -1, _logPath, "无法创建安装目录：" + ex.Message);
            }

            progress?.Invoke("正在写入程序文件…");
            var psi = new ProcessStartInfo
            {
                FileName = _corePath,
                UseShellExecute = false,
                CreateNoWindow = true,
                WorkingDirectory = Path.GetDirectoryName(_corePath),
            };
            psi.ArgumentList.Add("/VERYSILENT");
            psi.ArgumentList.Add("/SUPPRESSMSGBOXES");
            psi.ArgumentList.Add("/NORESTART");
            psi.ArgumentList.Add("/SP-");
            psi.ArgumentList.Add("/LOG=" + _logPath);
            psi.ArgumentList.Add("/DIR=" + dir);
            if (desktopShortcut) psi.ArgumentList.Add("/TASKS=desktopicon");
            if (waitPid > 0) psi.ArgumentList.Add("/updatefrom=" + waitPid);

            int exitCode = -1;
            try
            {
                using var proc = Process.Start(psi);
                if (proc == null) return new InstallOutcome(false, -1, _logPath, "无法启动安装核心。");
                progress?.Invoke("正在写入程序文件…");
                proc.WaitForExit();
                exitCode = proc.ExitCode;
            }
            catch (Exception ex)
            {
                return new InstallOutcome(false, exitCode, _logPath, "安装失败：" + ex.Message);
            }

            bool exeExists = File.Exists(Path.Combine(dir, AppExeName));
            bool codeOk = exitCode == 0 || exitCode == 3010;
            if (codeOk && exeExists)
            {
                progress?.Invoke("安装完成");
                return new InstallOutcome(true, exitCode, _logPath, null);
            }

            string message = exitCode switch
            {
                1 => "安装被取消。",
                2 => "安装程序遇到致命错误，已中止。",
                _ => "安装未完成。"
            };
            if (codeOk && !exeExists) message = "安装程序已结束，但安装目录里没有找到主程序，请查看日志。";
            return new InstallOutcome(false, exitCode, _logPath, message);
        }

        // ---------- 静默模式（应用内更新调用） ----------
        public static int RunSilent(string[] args)
        {
            try
            {
                ExistingInstall existing = DetectExisting();
                string dir = ArgValue(args, "DIR") ?? ArgValue(args, "DIR") ?? existing?.Path ?? DefaultInstallDir;
                int waitPid = int.TryParse(ArgValue(args, "updatefrom"), out int p) ? p : 0;
                var outcome = RunInstall(dir, desktopShortcut: true, waitPid: waitPid);
                return outcome.Success ? 0 : 1;
            }
            catch
            {
                return 1;
            }
            finally
            {
                Cleanup();
            }
        }

        public static void Cleanup()
        {
            try
            {
                if (!string.IsNullOrEmpty(_tempDir) && Directory.Exists(_tempDir))
                {
                    Directory.Delete(_tempDir, recursive: true);
                }
            }
            catch { }
            _corePath = null;
        }
    }
}
