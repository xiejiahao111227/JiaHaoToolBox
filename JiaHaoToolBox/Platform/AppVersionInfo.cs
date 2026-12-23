using System;
using System.Reflection;

namespace WpfApp1
{
    /// <summary>
    /// 应用版本信息的唯一来源。
    ///
    /// 以前版本号被写死在 XAML、安装脚本、许可页等 6 个地方，运行期还不会随语言变化：
    /// 中文界面显示“正式版 V1.8.0”，切到英文后同一块文字还是中文，而且下面那行
    /// OS1.0.6.1.UMNMIXM 是上游旧徽章里的 ColorOS 固件串，跟本程序版本毫无关系、
    /// 永远不会更新。现在：
    ///   · 程序版本从程序集的 InformationalVersion 读取（csproj 里只改一处）；
    ///   · 上游基线写在本类常量里，同步上游时改这一处，徽章/关于页/工具提示一起变；
    ///   · 三种界面语言各有一套完整文案，切换语言后由 ApplyVersionTexts 重新套用。
    /// </summary>
    public static class AppVersionInfo
    {
        /// <summary>
        /// 同步到的上游 VioletToolBox 基线标签。
        /// 优先取 csproj 里 InformationalVersion 的 “+” 后缀（1.8.0+V3.7-260814-R56），
        /// 这样同步上游时只改项目文件一处；读不到时才用下面的兜底常量。
        /// </summary>
        public static string UpstreamBaseline { get; } = ResolveUpstreamBaseline("V3.7-260814-R56");

        /// <summary>本次同步上游的日期，显示在关于页。</summary>
        public const string UpstreamSyncedOn = "2026-11-11";

        /// <summary>程序版本号，如 1.8.0；读不到时退回 FileVersion。</summary>
        public static string AppVersion { get; } = ResolveAppVersion();

        /// <summary>徽章主标题，如“正式版 V1.8.0”。</summary>
        public static string BadgeTitle(string cultureName) =>
            IsEnglish(cultureName) ? $"Release V{AppVersion}" : $"正式版 V{AppVersion}";

        /// <summary>徽章副行：上游基线标签（语言无关）。</summary>
        public static string BadgeSubtitle => UpstreamBaseline;

        /// <summary>关于页的版本说明整句。</summary>
        public static string AboutLine(string cultureName)
        {
            if (IsJapanese(cultureName))
            {
                return $"本ブランチ：正式版 V{AppVersion}、上流ベース {UpstreamBaseline}" +
                       $"（{UpstreamSyncedOn} の上流更新を反映）。";
            }

            if (IsEnglish(cultureName))
            {
                return $"This branch: Release V{AppVersion}, based on upstream {UpstreamBaseline}" +
                       $" (synced with upstream on {UpstreamSyncedOn}).";
            }

            return $"本分支版本 正式版 V{AppVersion}，代码基线为上游 {UpstreamBaseline}" +
                   $"（已同步上游 {UpstreamSyncedOn} 修订）。";
        }

        /// <summary>版本徽章的工具提示。</summary>
        public static string BadgeTooltip(string cultureName)
        {
            if (IsJapanese(cultureName))
            {
                return $"正式版 V{AppVersion} ／ 上流ベース {UpstreamBaseline}。クリックで「このツールについて」を開きます";
            }

            if (IsEnglish(cultureName))
            {
                return $"Release V{AppVersion} / upstream baseline {UpstreamBaseline}. Click to open About";
            }

            return $"本分支版本 正式版 V{AppVersion}，代码基线为上游 {UpstreamBaseline}" +
                   $"（已同步上游 {UpstreamSyncedOn} 修订）。点击查看关于本工具箱";
        }

        /// <summary>无线调试窗口标题里的版本串（中/日一致，英文用 Release）。</summary>
        public static string WindowTitleSuffix(string cultureName) =>
            $"{(IsEnglish(cultureName) ? "Release" : "正式版")} V{AppVersion}  {UpstreamBaseline}";

        private static bool IsEnglish(string cultureName) =>
            !string.IsNullOrWhiteSpace(cultureName) &&
            cultureName.StartsWith("en", StringComparison.OrdinalIgnoreCase);

        private static bool IsJapanese(string cultureName) =>
            !string.IsNullOrWhiteSpace(cultureName) &&
            cultureName.StartsWith("ja", StringComparison.OrdinalIgnoreCase);

        private static string ResolveAppVersion()
        {
            try
            {
                Assembly assembly = typeof(AppVersionInfo).Assembly;

                // InformationalVersion 形如 “1.8.0+V3.7-260814-R56”，取第一个 “+” 之前的部分。
                string? informational = assembly
                    .GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion;
                if (!string.IsNullOrWhiteSpace(informational))
                {
                    int plus = informational.IndexOf('+');
                    string version = (plus >= 0 ? informational.Substring(0, plus) : informational).Trim();
                    if (version.Length > 0)
                    {
                        return version;
                    }
                }

                Version? fileVersion = assembly.GetName().Version;
                if (fileVersion != null)
                {
                    // 1.8.0.0 → 1.8.0
                    return fileVersion.Revision > 0
                        ? fileVersion.ToString(4)
                        : fileVersion.Build >= 0
                            ? $"{fileVersion.Major}.{fileVersion.Minor}.{fileVersion.Build}"
                            : $"{fileVersion.Major}.{fileVersion.Minor}";
                }
            }
            catch
            {
                // 版本读取失败不应影响启动
            }

            return "1.8.0";
        }

        private static string ResolveUpstreamBaseline(string fallback)
        {
            try
            {
                string? informational = typeof(AppVersionInfo).Assembly
                    .GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion;
                if (!string.IsNullOrWhiteSpace(informational))
                {
                    int plus = informational.IndexOf('+');
                    if (plus >= 0)
                    {
                        string baseline = informational.Substring(plus + 1).Trim();
                        if (baseline.Length > 0)
                        {
                            return baseline;
                        }
                    }
                }
            }
            catch
            {
                // 读不到就用兜底常量
            }

            return fallback;
        }
    }
}
