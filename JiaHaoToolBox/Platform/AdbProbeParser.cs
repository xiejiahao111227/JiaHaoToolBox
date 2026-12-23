using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace WpfApp1
{
    /// <summary>
    /// adb 设备探测输出的解析器（纯函数，便于回归测试）。
    ///
    /// 设备探测的批量查询把多条信息塞进一次 shell 调用的输出里，用分隔标记切开；
    /// 解析逻辑放在这里而不是窗口类里，是为了能被 tools/OptimizationTests 直接覆盖，
    /// 避免“组合命令在某台设备上格式不同”这类问题只能靠插真机才发现。
    ///
    /// 约定：解析失败不返回 null，而是返回 IsValid=false 的结果对象 —— 本文件要求
    /// C# 5 语法（测试项目用 Add-Type 编译），不能用可空引用类型注解。
    /// </summary>
    public static class AdbProbeParser
    {
        private static readonly Regex PropLineRegex = new Regex(
            @"^\[(?<key>[^\]]+)\]:\s*\[(?<value>.*)\]$",
            RegexOptions.CultureInvariant);

        public sealed class PropProbeResult
        {
            public Dictionary<string, string> Properties { get; private set; }
            public string BootId { get; set; }
            public bool IsValid { get; set; }

            public PropProbeResult()
            {
                Properties = new Dictionary<string, string>(StringComparer.Ordinal);
                BootId = string.Empty;
                IsValid = false;
            }

            public string Get(string key)
            {
                if (key == null || !Properties.ContainsKey(key))
                {
                    return string.Empty;
                }

                string value = Properties[key];
                return value == null ? string.Empty : value.Trim();
            }
        }

        public sealed class StaticInfoResult
        {
            public string SelinuxStatus { get; set; }
            public string KernelRelease { get; set; }
            public string ProcVersion { get; set; }
            public string CpuInfo { get; set; }
            public bool IsValid { get; set; }

            public StaticInfoResult()
            {
                SelinuxStatus = string.Empty;
                KernelRelease = string.Empty;
                ProcVersion = string.Empty;
                CpuInfo = string.Empty;
                IsValid = false;
            }
        }

        /// <summary>
        /// 解析 “getprop 全量输出 + 标记 + boot_id”。
        /// 属性解析不到（例如输出是 adb 报错）时 IsValid=false，调用方回退到逐条查询；
        /// 标记缺失但属性本身可用时 IsValid=true 且 BootId 为空，此时调用方不做静态信息缓存。
        /// </summary>
        public static PropProbeResult ParsePropProbe(string output, string bootIdMarker)
        {
            var result = new PropProbeResult();
            if (string.IsNullOrEmpty(output) || string.IsNullOrEmpty(bootIdMarker))
            {
                return result;
            }

            bool inBootIdSection = false;
            string[] lines = output.Split('\n');
            for (int i = 0; i < lines.Length; i++)
            {
                string line = lines[i].TrimEnd('\r');
                if (!inBootIdSection && line.Trim() == bootIdMarker)
                {
                    inBootIdSection = true;
                    continue;
                }

                if (inBootIdSection)
                {
                    string bootId = line.Trim();
                    if (bootId.Length > 0 && result.BootId.Length == 0)
                    {
                        result.BootId = bootId;
                    }

                    continue;
                }

                Match match = PropLineRegex.Match(line.Trim());
                if (match.Success)
                {
                    result.Properties[match.Groups["key"].Value] = match.Groups["value"].Value;
                }
            }

            // 属性太少说明输出并不是 getprop 的结果（例如 adb 报错），交由调用方回退
            result.IsValid = result.Properties.ContainsKey("ro.product.model") || result.Properties.Count > 20;
            return result;
        }

        /// <summary>
        /// 解析 “getenforce / 标记 / uname -r / 标记 / cat /proc/version / 标记 / cat /proc/cpuinfo”。
        /// 任一标记缺失时 IsValid=false（调用方回退到逐条查询）。
        /// </summary>
        public static StaticInfoResult ParseStaticInfo(
            string output,
            string kernelMarker,
            string procVersionMarker,
            string cpuInfoMarker)
        {
            var result = new StaticInfoResult();
            if (string.IsNullOrEmpty(output) ||
                string.IsNullOrEmpty(kernelMarker) ||
                string.IsNullOrEmpty(procVersionMarker) ||
                string.IsNullOrEmpty(cpuInfoMarker))
            {
                return result;
            }

            if (output.IndexOf(kernelMarker, StringComparison.Ordinal) < 0 ||
                output.IndexOf(procVersionMarker, StringComparison.Ordinal) < 0 ||
                output.IndexOf(cpuInfoMarker, StringComparison.Ordinal) < 0)
            {
                return result;
            }

            var selinux = new List<string>();
            var kernel = new List<string>();
            var procVersion = new List<string>();
            var cpuInfo = new List<string>();
            List<string> target = selinux;

            string[] lines = output.Split('\n');
            for (int i = 0; i < lines.Length; i++)
            {
                string line = lines[i].TrimEnd('\r');
                string trimmed = line.Trim();
                if (trimmed == kernelMarker) { target = kernel; continue; }
                if (trimmed == procVersionMarker) { target = procVersion; continue; }
                if (trimmed == cpuInfoMarker) { target = cpuInfo; continue; }
                target.Add(line);
            }

            result.SelinuxStatus = string.Join("\n", selinux.ToArray()).Trim();
            result.KernelRelease = string.Join("\n", kernel.ToArray()).Trim();
            result.ProcVersion = string.Join("\n", procVersion.ToArray()).Trim();
            result.CpuInfo = string.Join("\n", cpuInfo.ToArray());
            result.IsValid = true;
            return result;
        }

        /// <summary>
        /// 拆分 “cat /proc/meminfo + 标记 + df -h”。标记缺失或两段内容不像预期时返回 false。
        /// </summary>
        public static bool TrySplitStorageOutput(
            string output,
            string dfMarker,
            out string memInfo,
            out string diskFree)
        {
            memInfo = string.Empty;
            diskFree = string.Empty;
            if (string.IsNullOrEmpty(output) || string.IsNullOrEmpty(dfMarker))
            {
                return false;
            }

            int markerIndex = output.IndexOf(dfMarker, StringComparison.Ordinal);
            if (markerIndex < 0)
            {
                return false;
            }

            string mem = output.Substring(0, markerIndex);
            string df = output.Substring(markerIndex + dfMarker.Length);
            if (mem.IndexOf("MemTotal", StringComparison.Ordinal) < 0 ||
                df.IndexOf("/data", StringComparison.Ordinal) < 0)
            {
                return false;
            }

            memInfo = mem;
            diskFree = df;
            return true;
        }
    }
}
