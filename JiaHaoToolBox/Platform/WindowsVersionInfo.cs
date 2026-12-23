using System;
using System.Text;
using Microsoft.Win32;

namespace WpfApp1
{
    /// <summary>
    /// 读取并格式化 Windows 版本信息。
    /// 旧实现每次设备探测都会启动一次 wmic；Windows 11 24H2 起 wmic 已从系统移除，
    /// 启动子进程直接失败，界面上的“操作系统”一栏因此长期显示 "--"。
    /// 这里改为直接读注册表并缓存结果，整个进程生命周期内只需读取一次。
    /// 注：本文件与 tools/OptimizationTests 共用，保持 C# 5 兼容语法，便于用 Add-Type 直接回归。
    /// </summary>
    public static class WindowsVersionInfo
    {
        private static readonly Lazy<string> CachedDisplayName = new Lazy<string>(LoadDisplayName, true);

        /// <summary>形如 “Windows 11 Pro for Workstations 26H2 (Build 26300.10253)” 的展示文本。</summary>
        public static string DisplayName
        {
            get { return CachedDisplayName.Value; }
        }

        private static string LoadDisplayName()
        {
            try
            {
                using (var key = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion"))
                {
                    if (key != null)
                    {
                        string productName = (key.GetValue("ProductName") as string) ?? string.Empty;
                        string displayVersion = (key.GetValue("DisplayVersion") as string)
                            ?? (key.GetValue("ReleaseId") as string)
                            ?? string.Empty;
                        string build = (key.GetValue("CurrentBuildNumber") as string)
                            ?? (key.GetValue("CurrentBuild") as string)
                            ?? string.Empty;
                        var ubrValue = key.GetValue("UBR");
                        int ubr = ubrValue is int ? (int)ubrValue : 0;
                        string formatted = Format(productName, displayVersion, build, ubr, Environment.OSVersion.Version.Build);
                        if (!string.IsNullOrWhiteSpace(formatted))
                        {
                            return formatted;
                        }
                    }
                }
            }
            catch
            {
                // 注册表不可读时退回 .NET 提供的版本号，不能因为系统信息读取失败影响设备探测。
            }

            try
            {
                Version version = Environment.OSVersion.Version;
                int revision = version.Revision > 0 ? version.Revision : 0;
                string fallback = Format(string.Empty, string.Empty, version.Build.ToString(), revision, 0);
                return string.IsNullOrWhiteSpace(fallback) ? "--" : fallback;
            }
            catch
            {
                return "--";
            }
        }

        /// <summary>
        /// 纯字符串组装，便于单测。
        /// 注册表里 Windows 11 的 ProductName 仍写作 “Windows 10 ...”，
        /// 必须按 build &gt;= 22000 校正，否则会误报成 Windows 10。
        /// </summary>
        public static string Format(string productName, string displayVersion, string build, int ubr, int fallbackBuild)
        {
            string name = (productName ?? string.Empty).Trim();
            string version = (displayVersion ?? string.Empty).Trim();
            int buildNumber = ParseBuild(build);
            if (buildNumber <= 0)
            {
                buildNumber = fallbackBuild;
            }

            if (string.IsNullOrEmpty(name))
            {
                if (buildNumber <= 0)
                {
                    return string.Empty;
                }

                name = buildNumber >= 22000 ? "Windows 11" : "Windows 10";
            }
            else if (buildNumber >= 22000 &&
                     name.StartsWith("Windows 10", StringComparison.OrdinalIgnoreCase))
            {
                name = "Windows 11" + name.Substring("Windows 10".Length);
            }

            var builder = new StringBuilder(name);
            if (version.Length > 0)
            {
                builder.Append(' ').Append(version);
            }

            if (buildNumber > 0)
            {
                builder.Append(" (Build ").Append(buildNumber);
                if (ubr > 0)
                {
                    builder.Append('.').Append(ubr);
                }

                builder.Append(')');
            }

            return builder.ToString();
        }

        private static int ParseBuild(string value)
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                return 0;
            }

            string trimmed = value.Trim();
            int dot = trimmed.IndexOf('.');
            if (dot >= 0)
            {
                trimmed = trimmed.Substring(0, dot);
            }

            int result;
            return int.TryParse(trimmed, out result) ? result : 0;
        }
    }
}
