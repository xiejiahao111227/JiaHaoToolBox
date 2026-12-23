using System;
using System.Collections.Generic;
using System.IO;
using WpfApp1;

namespace OptimizationTests
{
    /// <summary>
    /// 轻量回归测试：不依赖第三方测试框架，直接断言优化中抽出的纯逻辑。
    /// 保持 C# 5 兼容语法——这样既能 `dotnet run`，也能在 Smart App Control 拦截
    /// 未签名产物的机器上由 tools/verify-optimizations.ps1 用 Add-Type 内存编译执行。
    /// </summary>
    public static class Program
    {
        private static int _passed;
        private static int _failed;

        private static int Main()
        {
            Console.OutputEncoding = System.Text.Encoding.UTF8;

            Run("WindowsVersionInfo", TestWindowsVersionFormatting);
            Run("ExecutableLocator", TestExecutableLocator);
            Run("AdbProbeParser", TestAdbProbeParser);
            Run("CurrentMachine", TestCurrentMachineVersion);

            Console.WriteLine();
            Console.WriteLine("passed=" + _passed + " failed=" + _failed);
            return _failed == 0 ? 0 : 1;
        }

        private static void Run(string suite, Action test)
        {
            try
            {
                test();
                Console.WriteLine("[PASS] " + suite);
            }
            catch (Exception ex)
            {
                _failed++;
                Console.WriteLine("[FAIL] " + suite + ": " + ex.Message);
            }
        }

        private static void Check(bool condition, string message)
        {
            if (!condition)
            {
                throw new Exception(message);
            }
            _passed++;
        }

        private static void Equal(string expected, string actual, string label)
        {
            Check(string.Equals(expected, actual, StringComparison.Ordinal),
                label + ": expected <" + expected + "> but got <" + actual + ">");
        }

        private static void TestWindowsVersionFormatting()
        {
            // Windows 11 注册表 ProductName 仍写 Windows 10，必须按 build 校正为 Windows 11。
            Equal(
                "Windows 11 Pro for Workstations 26H2 (Build 26300.10253)",
                WindowsVersionInfo.Format("Windows 10 Pro for Workstations", "26H2", "26300", 10253, 0),
                "Windows 11 correction");

            // Windows 10 保持原名，不误改。
            Equal(
                "Windows 10 Home 22H2 (Build 19045.3803)",
                WindowsVersionInfo.Format("Windows 10 Home", "22H2", "19045", 3803, 0),
                "Windows 10 kept");

            // build 边界：22000 起才是 Windows 11。
            Equal(
                "Windows 11 Pro (Build 22000)",
                WindowsVersionInfo.Format("Windows 10 Pro", "", "22000", 0, 0),
                "Windows 11 boundary 22000");
            Equal(
                "Windows 10 Pro (Build 21999)",
                WindowsVersionInfo.Format("Windows 10 Pro", "", "21999", 0, 0),
                "Windows 10 boundary 21999");

            // 缺 ProductName 时按 build 推断。
            Equal("Windows 11 (Build 22631)", WindowsVersionInfo.Format("", "", "22631", 0, 0), "empty name win11");
            Equal("Windows 10 (Build 19045)", WindowsVersionInfo.Format("", "", "19045.0", 0, 0), "empty name win10");

            // build 带小数点时取整数部分；UBR=0 不追加。
            Equal("Windows 11 Pro 24H2 (Build 26100)", WindowsVersionInfo.Format("Windows 11 Pro", "24H2", "26100.1742", 0, 0), "dotted build");
            Equal("Windows 11 (Build 22631)", WindowsVersionInfo.Format("", "", "", 0, 22631), "fallback build");

            // 完全拿不到 build/name 时返回空串，由调用方回退到 "--"。
            Equal("", WindowsVersionInfo.Format("", "", "", 0, 0), "nothing known");

            // 空白和异常输入不应抛异常。
            Equal("Windows 11 Pro (Build 22631)", WindowsVersionInfo.Format("  Windows 10 Pro  ", " ", " 22631 ", 0, 0), "trimmed input");
            Equal("", WindowsVersionInfo.Format("", "", "not-a-build", 0, 0), "invalid build");

            // 已有 Windows 11 名称不再重复改写。
            Equal("Windows 11 Pro 24H2 (Build 26100.2894)", WindowsVersionInfo.Format("Windows 11 Pro", "24H2", "26100", 2894, 0), "already Windows 11");
        }

        private static void TestExecutableLocator()
        {
            string root = Path.Combine(Path.GetTempPath(), "dsh-opt-tests-" + Guid.NewGuid().ToString("N"));
            string bundled = Path.Combine(root, "app", "platform-tools");
            string pathDir = Path.Combine(root, "path dir"); // 含空格，并将在 PATH 中带引号给出
            string emptyFirst = Path.Combine(root, "empty");
            Directory.CreateDirectory(bundled);
            Directory.CreateDirectory(pathDir);
            Directory.CreateDirectory(emptyFirst);
            try
            {
                string bundledAdb = Path.Combine(bundled, "adb.exe");
                string pathFastboot = Path.Combine(pathDir, "fastboot.exe");
                string pathAdb = Path.Combine(pathDir, "adb.exe");
                File.WriteAllBytes(bundledAdb, new byte[0]);
                File.WriteAllBytes(pathFastboot, new byte[0]);
                File.WriteAllBytes(pathAdb, new byte[0]);

                string pathEnv = string.Join(Path.PathSeparator.ToString(), new[]
                {
                    emptyFirst, "", "  ", "\"" + pathDir + "\"", Path.Combine(root, "does-not-exist")
                });

                // 旧实现：File.Exists("fastboot.exe") 只查当前目录；现在应真正命中 PATH 目录。
                Equal(pathFastboot, ExecutableLocator.FindOnPath("fastboot.exe", pathEnv), "PATH lookup with spaces + quotes");
                Equal(pathAdb, ExecutableLocator.FindOnPath("adb.exe", pathEnv), "second PATH directory");

                // 随程序目录优先级高于 PATH。
                string resolvedAdb = ExecutableLocator.ResolveToolPath("adb.exe", new[] { bundled }, pathEnv);
                Equal(bundledAdb, resolvedAdb, "bundled dir wins over PATH");
                string resolvedFastboot = ExecutableLocator.ResolveToolPath("fastboot.exe", new[] { bundled }, pathEnv);
                Equal(pathFastboot, resolvedFastboot, "falls through to PATH when not bundled");

                // 都找不到时保留原约定，返回裸工具名。
                Equal("scrcpy.exe", ExecutableLocator.ResolveToolPath("scrcpy.exe", new[] { bundled }, pathEnv), "fallback keeps tool name");
                Check(ExecutableLocator.FindOnPath("scrcpy.exe", pathEnv) == "", "missing tool should return empty string");

                // 空 PATH / 空工具名不崩。
                Check(ExecutableLocator.FindOnPath("adb.exe", "") == "", "empty PATH");
                Check(ExecutableLocator.FindOnPath("adb.exe", null) == "", "null PATH");
                Check(ExecutableLocator.FindOnPath("", pathEnv) == "", "empty tool name");
                Equal("adb.exe", ExecutableLocator.ResolveToolPath("adb.exe", new string[0], ""), "no directories at all");

                // 给的是完整路径时直接按文件存在判断。
                Equal(bundledAdb, ExecutableLocator.FindOnPath(bundledAdb, ""), "explicit existing path");
                Check(ExecutableLocator.FindOnPath(Path.Combine(bundled, "nope.exe"), pathEnv) == "", "explicit missing path");

                // 通过注入 fileExists 验证按 PATH 顺序取第一个命中项，与真实磁盘无关。
                var seen = new List<string>();
                string fake = ExecutableLocator.FindOnPath("adb.exe", "/first;/second", delegate(string p)
                {
                    seen.Add(p);
                    return p.EndsWith("adb.exe", StringComparison.Ordinal);
                });
                Check(fake != null && fake.StartsWith("/first", StringComparison.Ordinal), "first PATH hit should win");
                Check(seen.Count == 1, "should stop at first hit");
            }
            finally
            {
                try { Directory.Delete(root, true); } catch { }
            }
        }

        private static void TestCurrentMachineVersion()
        {
            string display = WindowsVersionInfo.DisplayName;
            Check(!string.IsNullOrWhiteSpace(display), "DisplayName should not be empty");
            Check(display != "--", "DisplayName should not fall back to '--' via the registry path");
            Check(display.StartsWith("Windows ", StringComparison.Ordinal), "unexpected display name: " + display);
            Check(display.IndexOf("(Build ", StringComparison.Ordinal) >= 0, "missing build info: " + display);

            // 只在本机是 Windows 11 内核（build >= 22000）时断言不会被误报成 Windows 10。
            if (Environment.OSVersion.Version.Build >= 22000)
            {
                Check(display.StartsWith("Windows 11", StringComparison.Ordinal),
                    "Win11 build " + Environment.OSVersion.Version.Build + " must be reported as Windows 11, got: " + display);
            }

            // 第二次访问应来自缓存且结果稳定。
            Equal(display, WindowsVersionInfo.DisplayName, "cached value is stable");
            Console.WriteLine("       current machine: " + display);
        }

        /// <summary>
        /// 设备探测批量查询的解析器测试：组合命令的输出格式、标记缺失、异常输出都要能正确处理，
        /// 解析失败必须返回 null/false 以触发主程序的逐条查询回退。
        /// </summary>
        private static void TestAdbProbeParser()
        {
            const string bootMarker = "__JHT_BOOTID__";
            const string kernelMarker = "__JHT_KERNEL__";
            const string procMarker = "__JHT_PROCVER__";
            const string cpuMarker = "__JHT_CPUINFO__";
            const string dfMarker = "__JHT_DF__";

            // 1) 正常 getprop 全量输出 + boot_id
            string propOutput =
                "[ro.product.model]: [Xiaomi 15 Pro]\n" +
                "[ro.product.device]: [haotian]\n" +
                "[ro.build.version.release]: [15]\n" +
                "[ro.boot.unlocked]: [1]\n" +
                "[ro.boot.flash.locked]: [0]\n" +
                "[ro.boot.slot_suffix]: [_a]\n" +
                "[ro.product.manufacturer]: [Xiaomi]\n" +
                bootMarker + "\n" +
                "b3f1c9d0-77aa-4b8c-9f11-2a5f0e6d1234\n";
            AdbProbeParser.PropProbeResult probe = AdbProbeParser.ParsePropProbe(propOutput, bootMarker);
            Check(probe.IsValid, "prop dump should parse");
            Equal("Xiaomi 15 Pro", probe.Get("ro.product.model"), "model");
            Equal("haotian", probe.Get("ro.product.device"), "device");
            Equal("15", probe.Get("ro.build.version.release"), "android release");
            Equal("1", probe.Get("ro.boot.unlocked"), "unlocked");
            Equal("0", probe.Get("ro.boot.flash.locked"), "flash locked");
            Equal("_a", probe.Get("ro.boot.slot_suffix"), "slot suffix");
            Equal("b3f1c9d0-77aa-4b8c-9f11-2a5f0e6d1234", probe.BootId, "boot id");
            Equal("", probe.Get("not.exist.key"), "missing key returns empty");

            // 2) 属性值里带方括号、空格、冒号
            string tricky =
                "[ro.product.model]: [Xiaomi [15] Pro]\n" +
                "[ro.build.version.incremental]: [OS 2.0.1.0: user/release-keys]\n" +
                "[ro.product.manufacturer]: [Xiaomi]\n" +
                bootMarker + "\nboot-1\n";
            AdbProbeParser.PropProbeResult trickyProbe = AdbProbeParser.ParsePropProbe(tricky, bootMarker);
            Check(trickyProbe.IsValid, "tricky prop dump should parse");
            Equal("Xiaomi [15] Pro", trickyProbe.Get("ro.product.model"), "value with brackets");
            Equal("OS 2.0.1.0: user/release-keys", trickyProbe.Get("ro.build.version.incremental"), "value with colon");

            // 3) 失败输出：报错、空、缺标记、属性过少
            Check(!AdbProbeParser.ParsePropProbe("error: no devices/emulators found", bootMarker).IsValid,
                "adb error output must not parse");
            Check(!AdbProbeParser.ParsePropProbe("", bootMarker).IsValid, "empty output must not parse");
            // 标记写错时属性仍然可用（只是拿不到 boot_id，主程序因此不做静态缓存），不能整份丢弃
            AdbProbeParser.PropProbeResult noMarkerProbe = AdbProbeParser.ParsePropProbe(propOutput, "__OTHER__");
            Check(noMarkerProbe.IsValid, "props should still parse without boot marker");
            Equal("Xiaomi 15 Pro", noMarkerProbe.Get("ro.product.model"), "props without marker");
            Equal("", noMarkerProbe.BootId, "boot id empty without marker");
            Check(!AdbProbeParser.ParsePropProbe("[ro.foo]: [1]\n" + bootMarker + "\nb\n", bootMarker).IsValid,
                "too few props must not parse");

            // 4) 静态信息三段解析
            string staticOutput =
                "Enforcing\n" +
                kernelMarker + "\n" +
                "6.6.30-android15-8-g1234567890ab\n" +
                procMarker + "\n" +
                "Linux version 6.6.30 (builder@host) #1 SMP PREEMPT Thu Aug 14 2025\n" +
                cpuMarker + "\n" +
                "processor\t: 0\nHardware\t: Qualcomm Technologies, Inc SM8750\n";
            AdbProbeParser.StaticInfoResult stat = AdbProbeParser.ParseStaticInfo(
                staticOutput, kernelMarker, procMarker, cpuMarker);
            Check(stat.IsValid, "static info should parse");
            Equal("Enforcing", stat.SelinuxStatus, "selinux");
            Equal("6.6.30-android15-8-g1234567890ab", stat.KernelRelease, "kernel release");
            Check(stat.ProcVersion.StartsWith("Linux version 6.6.30", StringComparison.Ordinal), "proc version");
            Check(stat.CpuInfo.IndexOf("SM8750", StringComparison.Ordinal) >= 0, "cpu info");
            Check(!AdbProbeParser.ParseStaticInfo("Enforcing\n", kernelMarker, procMarker, cpuMarker).IsValid,
                "missing markers must be invalid");

            // 5) 存储两段拆分
            string storageOutput =
                "MemTotal:       16384000 kB\nMemAvailable:    8000000 kB\nMemFree:  1000 kB\n" +
                dfMarker + "\n" +
                "Filesystem      Size  Used Avail Use% Mounted on\n" +
                "/dev/block/dm-9  512G  186G  326G  37% /data\n";
            string mem;
            string df;
            Check(AdbProbeParser.TrySplitStorageOutput(storageOutput, dfMarker, out mem, out df), "storage split");
            Check(mem.IndexOf("MemTotal", StringComparison.Ordinal) >= 0, "mem section");
            Check(df.IndexOf("/data", StringComparison.Ordinal) >= 0, "df section");
            Check(!AdbProbeParser.TrySplitStorageOutput("MemTotal: 1 kB", dfMarker, out mem, out df),
                "missing marker must fail");
            Check(!AdbProbeParser.TrySplitStorageOutput(dfMarker + "\nno mount info here", dfMarker, out mem, out df),
                "unexpected df must fail");
        }
    }
}
