using System;
using System.Threading.Tasks;

namespace WpfApp1
{
    /// <summary>
    /// 设备探测的批量查询辅助。
    ///
    /// 旧实现每 3 秒的检测周期要起 11 个 adb 子进程（9 个 getprop + uname + cpuinfo +
    /// proc/version + dumpsys battery）。每次进程创建在 Windows 上要几十毫秒，还要经过
    /// adb server 往返，USB 占用和 CPU 都被白白吃掉。现在改为：
    ///   · 一次 shell 命令取回全部 getprop 并顺带读 boot_id（1 个进程）；
    ///   · SELinux / 内核版本 / /proc/version / cpuinfo 按“设备 + boot_id”缓存，
    ///     只在换机或重启后重新查询（正常挂机时 0 个进程）；
    ///   · 电量仍按周期读取（1 个进程）。
    /// 组合命令解析失败时自动回退到逐条查询，行为与旧版完全一致。
    /// 解析细节在 Platform/AdbProbeParser.cs（有回归测试覆盖）。
    /// </summary>
    public partial class MainWindow
    {
        private const string BootIdMarker = "__JHT_BOOTID__";
        private const string KernelMarker = "__JHT_KERNEL__";
        private const string ProcVersionMarker = "__JHT_PROCVER__";
        private const string CpuInfoMarker = "__JHT_CPUINFO__";
        private const string DiskFreeMarker = "__JHT_DF__";

        // 静态信息缓存：同一台设备同一次开机内不重复查询
        private string? _staticInfoSerial;
        private string? _staticInfoBootId;
        private AdbProbeParser.StaticInfoResult? _staticInfo;

        /// <summary>
        /// 一次 adb shell 取回全部 getprop 与 boot_id；失败或解析为空时返回 null，由调用方回退。
        /// </summary>
        private async Task<AdbProbeParser.PropProbeResult> GetDevicePropProbeAsync(string adbPath, string deviceSerial)
        {
            try
            {
                string arguments =
                    $"-s {deviceSerial} shell \"getprop; echo {BootIdMarker}; cat /proc/sys/kernel/random/boot_id\"";
                string output = await GetCommandOutput(adbPath, arguments);
                return AdbProbeParser.ParsePropProbe(output, BootIdMarker);
            }
            catch
            {
                return new AdbProbeParser.PropProbeResult();
            }
        }

        /// <summary>
        /// 取 SELinux / 内核版本 / /proc/version / cpuinfo：同设备同 boot_id 命中缓存时零进程开销。
        /// 组合命令解析失败时退回逐条查询。
        /// </summary>
        private async Task<AdbProbeParser.StaticInfoResult> GetStaticDeviceInfoAsync(
            string adbPath,
            string deviceSerial,
            string? bootId)
        {
            if (_staticInfo != null &&
                string.Equals(_staticInfoSerial, deviceSerial, StringComparison.Ordinal) &&
                !string.IsNullOrEmpty(bootId) &&
                string.Equals(_staticInfoBootId, bootId, StringComparison.Ordinal))
            {
                return _staticInfo;
            }

            AdbProbeParser.StaticInfoResult combined = await TryGetCombinedStaticDeviceInfoAsync(adbPath, deviceSerial);
            if (!combined.IsValid)
            {
                combined = await GetStaticDeviceInfoLegacyAsync(adbPath, deviceSerial);
            }

            _staticInfo = combined;
            _staticInfoSerial = deviceSerial;
            _staticInfoBootId = bootId ?? string.Empty;
            return combined;
        }

        private async Task<AdbProbeParser.StaticInfoResult> TryGetCombinedStaticDeviceInfoAsync(
            string adbPath,
            string deviceSerial)
        {
            try
            {
                string arguments = $"-s {deviceSerial} shell \"getenforce; echo {KernelMarker}; uname -r; " +
                                   $"echo {ProcVersionMarker}; cat /proc/version; " +
                                   $"echo {CpuInfoMarker}; cat /proc/cpuinfo\"";
                string output = await GetCommandOutput(adbPath, arguments);
                return AdbProbeParser.ParseStaticInfo(output, KernelMarker, ProcVersionMarker, CpuInfoMarker);
            }
            catch
            {
                return new AdbProbeParser.StaticInfoResult();
            }
        }

        private async Task<AdbProbeParser.StaticInfoResult> GetStaticDeviceInfoLegacyAsync(
            string adbPath,
            string deviceSerial)
        {
            // 旧路径：每条信息一个 adb 进程，保证老设备/异常环境下结果与历史行为一致
            Task<string> selinuxTask = GetCommandOutput(adbPath, $"-s {deviceSerial} shell getenforce");
            Task<string> kernelTask = GetCommandOutput(adbPath, $"-s {deviceSerial} shell uname -r");
            Task<string> procVersionTask = GetCommandOutput(adbPath, $"-s {deviceSerial} shell cat /proc/version");
            Task<string> cpuInfoTask = GetCommandOutput(adbPath, $"-s {deviceSerial} shell cat /proc/cpuinfo");

            string[] results = await Task.WhenAll(selinuxTask, kernelTask, procVersionTask, cpuInfoTask);
            return new AdbProbeParser.StaticInfoResult
            {
                SelinuxStatus = results[0],
                KernelRelease = results[1],
                ProcVersion = results[2],
                CpuInfo = results[3]
            };
        }

        /// <summary>
        /// 一次 shell 命令同时取 /proc/meminfo 与 df -h（存储卡片每 10 秒刷新一次，
        /// 原来两个进程合并成一个）。解析失败时回退两次独立查询。
        /// </summary>
        private async Task<(string MemInfo, string DiskFree)> GetStorageSnapshotAsync(string adbPath, string serialArg)
        {
            try
            {
                string output = await GetCommandOutput(
                    adbPath,
                    serialArg + $"shell \"cat /proc/meminfo; echo {DiskFreeMarker}; df -h\"");
                string mem;
                string df;
                if (AdbProbeParser.TrySplitStorageOutput(output, DiskFreeMarker, out mem, out df))
                {
                    return (mem, df);
                }
            }
            catch
            {
                // 落到下面的旧路径
            }

            Task<string> memTask = GetCommandOutput(adbPath, serialArg + "shell cat /proc/meminfo");
            Task<string> dfTask = GetCommandOutput(adbPath, serialArg + "shell df -h");
            return (await memTask, await dfTask);
        }
    }
}
