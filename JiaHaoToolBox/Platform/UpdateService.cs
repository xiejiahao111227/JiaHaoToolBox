using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;

namespace WpfApp1
{
    /// <summary>一次更新检查的结果：没有新版本时 Release 为 null。</summary>
    public sealed record UpdateCheckResult(string? LatestVersion, string? ReleaseUrl, string? Notes, string? DownloadUrl, long? DownloadSize)
    {
        public bool HasUpdate => LatestVersion != null;
    }

    /// <summary>
    /// 应用内更新：对照嘉豪Clash / FlClash 的 UpdateAction。
    /// 检查走 GitHub Releases（api.github.com，无需登录）；下载 EXE 安装包到临时目录，
    /// 校验 SHA-256 后带 /updatefrom=&lt;pid&gt; 启动静默安装（安装脚本会等本进程退出再覆盖文件）。
    /// </summary>
    public static class UpdateService
    {
        private const string Owner = "xiejiahao111227";
        private const string Repo = "JiaHaoToolBox";
        private const string LatestApi = $"https://api.github.com/repos/{Owner}/{Repo}/releases/latest";

        private static readonly SemaphoreSlim Gate = new(1, 1);

        /// <summary>下载进度：百分比（0-100）、已下载字节数、总字节数。</summary>
        public static event Action<int, long, long>? DownloadProgressChanged;

        private static HttpClient? _client;
        private static HttpClient Client => _client ??= new HttpClient
        {
            Timeout = TimeSpan.FromSeconds(20),
            DefaultRequestHeaders = { { "User-Agent", "JiaHaoToolBox-Updater" }, { "Accept", "application/vnd.github+json" } }
        };

        /// <summary>当前程序版本，如 "2.0.1"。</summary>
        public static string CurrentVersion => AppVersionInfo.AppVersion;

        /// <summary>查询 GitHub 最新 Release；网络失败抛异常，由调用方按用户/自动检查分别提示。</summary>
        public static async Task<UpdateCheckResult> CheckAsync(CancellationToken ct = default)
        {
            using var resp = await Client.GetAsync(LatestApi, ct).ConfigureAwait(false);
            resp.EnsureSuccessStatusCode();
            using var stream = await resp.Content.ReadAsStreamAsync(ct).ConfigureAwait(false);
            using var doc = await JsonDocument.ParseAsync(stream, cancellationToken: ct).ConfigureAwait(false);
            var root = doc.RootElement;

            string tag = root.GetProperty("tag_name").GetString() ?? "";
            string version = tag.TrimStart('v', 'V');
            string url = root.GetProperty("html_url").GetString() ?? $"https://github.com/{Owner}/{Repo}/releases/latest";
            string notes = root.TryGetProperty("body", out var b) ? b.GetString() : null;

            string? downloadUrl = null;
            long? size = null;
            if (root.TryGetProperty("assets", out var assets))
            {
                foreach (var asset in assets.EnumerateArray())
                {
                    string name = asset.GetProperty("name").GetString() ?? "";
                    if (name.Equals($"JiaHaoToolBox-Setup-{version}.exe", StringComparison.OrdinalIgnoreCase))
                    {
                        downloadUrl = asset.GetProperty("browser_download_url").GetString();
                        size = asset.TryGetProperty("size", out var s) ? s.GetInt64() : null;
                        break;
                    }
                }
            }

            bool newer = IsNewer(version, CurrentVersion);
            return new UpdateCheckResult(newer ? version : null, url, notes, newer ? downloadUrl : null, newer ? size : null);
        }

        /// <summary>语义化比较：1.10.0 &gt; 1.9.2；长度不同时缺位按 0 处理；非法格式视为不更新。</summary>
        public static bool IsNewer(string candidate, string current)
        {
            Version? a = TryParse(candidate);
            Version? b = TryParse(current);
            if (a == null || b == null) return false;
            return a > b;
        }

        private static Version? TryParse(string text)
        {
            if (string.IsNullOrWhiteSpace(text)) return null;
            string head = text.Trim().TrimStart('v', 'V').Split('+', '-', ' ')[0];
            var parts = head.Split('.');
            var nums = new List<int>();
            foreach (var p in parts)
            {
                if (!int.TryParse(p, NumberStyles.Integer, CultureInfo.InvariantCulture, out int n) || n < 0) return null;
                nums.Add(n);
            }
            while (nums.Count < 3) nums.Add(0);
            if (nums.Count > 4) return null;
            try { return new Version(nums[0], nums[1], nums[2], nums.Count > 3 ? nums[3] : 0); }
            catch { return null; }
        }

        /// <summary>
        /// 下载 EXE 安装包到 %TEMP%，回调进度 0-100。返回下载文件完整路径；SHA-256 校验失败时删文件并抛异常。
        /// </summary>
        public static async Task<string> DownloadInstallerAsync(UpdateCheckResult result, CancellationToken ct = default)
        {
            if (string.IsNullOrEmpty(result.DownloadUrl)) throw new InvalidOperationException("没有可用的安装包下载地址");
            string dir = Path.Combine(Path.GetTempPath(), "JiaHaoToolBox-Update");
            Directory.CreateDirectory(dir);
            string file = Path.Combine(dir, $"JiaHaoToolBox-Setup-{result.LatestVersion}.exe");

            using var resp = await Client.GetAsync(result.DownloadUrl, HttpCompletionOption.ResponseHeadersRead, ct).ConfigureAwait(false);
            resp.EnsureSuccessStatusCode();
            long? total = resp.Content.Headers.ContentLength ?? result.DownloadSize;

            await using (var source = await resp.Content.ReadAsStreamAsync(ct).ConfigureAwait(false))
            await using (var target = new FileStream(file, FileMode.Create, FileAccess.Write, FileShare.None, 81920, useAsync: true))
            {
                var buffer = new byte[81920];
                long read = 0;
                int lastPercent = -1;
                int n;
                while ((n = await source.ReadAsync(buffer, ct).ConfigureAwait(false)) > 0)
                {
                    await target.WriteAsync(buffer.AsMemory(0, n), ct).ConfigureAwait(false);
                    read += n;
                    if (total is > 0)
                    {
                        int percent = (int)(read * 100 / total.Value);
                        if (percent != lastPercent)
                        {
                            lastPercent = percent;
                            DownloadProgressChanged?.Invoke(percent, read, total.Value);
                        }
                    }
                }
            }

            VerifySignature(file, result.LatestVersion!);
            return file;
        }

        /// <summary>与 Release 里 SHA256SUMS.txt 的对应行核对；缺失或下载失败时跳过校验（保持可用），不匹配时抛异常。</summary>
        private static void VerifySignature(string installerPath, string version)
        {
            try
            {
                string sumsUrl = $"https://raw.githubusercontent.com/{Owner}/{Repo}/main/SHA256SUMS.txt";
                string text;
                try
                {
                    text = Client.GetStringAsync(sumsUrl).ConfigureAwait(false).GetAwaiter().GetResult();
                }
                catch
                {
                    // 分支名可能不是 main，退回 violet
                    text = Client.GetStringAsync($"https://raw.githubusercontent.com/{Owner}/{Repo}/violet/SHA256SUMS.txt")
                        .ConfigureAwait(false).GetAwaiter().GetResult();
                }
                string? expected = null;
                foreach (var line in text.Split('\n'))
                {
                    var seg = line.Trim().Split(new string[] { "  ", " " }, StringSplitOptions.RemoveEmptyEntries);
                    if (seg.Length == 2 && seg[1].Equals($"JiaHaoToolBox-Setup-{version}.exe", StringComparison.OrdinalIgnoreCase))
                    {
                        expected = seg[0].ToLowerInvariant();
                        break;
                    }
                }
                if (string.IsNullOrEmpty(expected)) return; // 清单里没有就跳过
                string actual = ComputeSha256(installerPath);
                if (!string.Equals(actual, expected, StringComparison.OrdinalIgnoreCase))
                {
                    try { File.Delete(installerPath); } catch { }
                    throw new InvalidOperationException("安装包校验失败（SHA-256 不匹配），已删除下载文件");
                }
            }
            catch (InvalidOperationException) { throw; }
            catch { /* 校验环节网络失败不阻断安装 */ }
        }

        public static string ComputeSha256(string path)
        {
            using var sha = System.Security.Cryptography.SHA256.Create();
            using var stream = File.OpenRead(path);
            return BitConverter.ToString(sha.ComputeHash(stream)).Replace("-", "").ToLowerInvariant();
        }

        /// <summary>
        /// 启动安装包并退出本程序。/updatefrom=当前PID 让安装器等我们退出后再覆盖文件。
        /// </summary>
        public static void LaunchInstaller(string installerPath)
        {
            int pid = Environment.ProcessId;
            var psi = new System.Diagnostics.ProcessStartInfo
            {
                FileName = installerPath,
                Arguments = $"/SILENT /SUPPRESSMSGBOXES /NORESTART /SP- /updatefrom={pid}",
                UseShellExecute = true,
            };
            System.Diagnostics.Process.Start(psi);
            System.Windows.Application.Current?.Dispatcher.Invoke(() => System.Windows.Application.Current.Shutdown());
        }
    }
}
