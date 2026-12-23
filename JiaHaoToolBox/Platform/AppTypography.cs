using System;
using System.Windows;

namespace WpfApp1
{
    /// <summary>
    /// 全局界面字体：小米 MiSans（内嵌于程序集 Fonts/ 下的官方 OTF，未修改字体文件）。
    ///
    /// 为什么字重不是标准的 Normal / Medium / SemiBold / Bold：
    /// MiSans 官方字重的 OpenType 数值与系统字体不同（Regular=330、Medium=380、
    /// Semibold=520、Bold=630），而 WPF 会挑“数值最接近”的字重。如果继续用
    /// FontWeights.Normal(400)/SemiBold(600)/Bold(700)，实际会落到 Medium(380)/
    /// Bold(630)/Heavy(700) 上，正文偏粗、层级错位。因此这里统一使用 MiSans 的
    /// 真实字重数值；XAML 中的 FontWeight 也同步改为 330 / 380 / 520 / 630。
    /// </summary>
    public static class AppFontWeights
    {
        /// <summary>MiSans Regular（OpenType 330）——正文默认字重。</summary>
        public static readonly FontWeight Normal = FontWeight.FromOpenTypeWeight(330);

        /// <summary>MiSans Medium（OpenType 380）。</summary>
        public static readonly FontWeight Medium = FontWeight.FromOpenTypeWeight(380);

        /// <summary>MiSans Semibold（OpenType 520）。</summary>
        public static readonly FontWeight SemiBold = FontWeight.FromOpenTypeWeight(520);

        /// <summary>MiSans Bold（OpenType 630）。</summary>
        public static readonly FontWeight Bold = FontWeight.FromOpenTypeWeight(630);
    }

    public static class AppTypography
    {
        // 说明：WPF 不允许用单字符串 "pack://application:,,,/..." 直接 new FontFamily（见
        // Microsoft Learn《Packaging Fonts with Applications》），代码里必须用“基 URI + 相对引用”
        // 的两段式构造。XAML 中 AppFontFamily 使用带程序集名的 pack URI 写法。
        private static readonly Uri ApplicationBaseUri = new Uri("pack://application:,,,/");

        /// <summary>供代码动态创建的控件使用的 MiSans 字体族（写全名避免与 System.Drawing.FontFamily 冲突）。</summary>
        public static System.Windows.Media.FontFamily UiFont { get; } =
            new System.Windows.Media.FontFamily(ApplicationBaseUri, "./Fonts/#MiSans");
    }
}
