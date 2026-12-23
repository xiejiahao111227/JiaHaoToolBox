using System;
using System.Collections.Generic;
using System.IO;

namespace WpfApp1
{
    /// <summary>
    /// 在 PATH 环境变量与随程序分发的目录中查找外部工具（adb / fastboot 等）。
    /// 旧 GetToolPath 把裸文件名交给 File.Exists，等价于只在当前工作目录里找，
    /// 于是 README 承诺的“系统 PATH 中的 adb/fastboot”实际永远不会被识别。
    /// 注：本文件与 tools/OptimizationTests 共用，保持 C# 5 兼容语法，便于用 Add-Type 直接回归。
    /// </summary>
    public static class ExecutableLocator
    {
        /// <summary>
        /// 按顺序在随程序目录（每个目录下直接找 fileName）与 PATH 中查找，返回第一个命中的完整路径。
        /// 找不到时返回原始工具名，保持原有“交给系统按 PATH 解析”的兜底约定。
        /// </summary>
        public static string ResolveToolPath(string toolName, IEnumerable<string> bundledDirectories, string pathEnv)
        {
            return ResolveToolPath(toolName, bundledDirectories, pathEnv, File.Exists);
        }

        public static string ResolveToolPath(string toolName, IEnumerable<string> bundledDirectories, string pathEnv, Func<string, bool> fileExists)
        {
            if (string.IsNullOrWhiteSpace(toolName))
            {
                return toolName ?? string.Empty;
            }

            if (bundledDirectories != null)
            {
                foreach (string directory in bundledDirectories)
                {
                    if (string.IsNullOrWhiteSpace(directory))
                    {
                        continue;
                    }

                    string candidate = CombineSafely(directory, toolName);
                    if (candidate.Length > 0 && fileExists(candidate))
                    {
                        return candidate;
                    }
                }
            }

            string onPath = FindOnPath(toolName, pathEnv, fileExists);
            return string.IsNullOrEmpty(onPath) ? toolName : onPath;
        }

        /// <summary>在 PATH 的各目录中查找 fileName；找到返回完整路径，否则返回空串。</summary>
        public static string FindOnPath(string fileName, string pathEnv)
        {
            return FindOnPath(fileName, pathEnv, File.Exists);
        }

        public static string FindOnPath(string fileName, string pathEnv, Func<string, bool> fileExists)
        {
            if (string.IsNullOrWhiteSpace(fileName))
            {
                return string.Empty;
            }

            // 调用方给的是带目录的路径时，不再把它当命令名去拼 PATH（也不依赖 PATH 是否为空）。
            if (fileName.IndexOf(Path.DirectorySeparatorChar) >= 0 ||
                fileName.IndexOf(Path.AltDirectorySeparatorChar) >= 0)
            {
                return fileExists(fileName) ? fileName : string.Empty;
            }

            if (string.IsNullOrWhiteSpace(pathEnv))
            {
                return string.Empty;
            }

            string[] directories = pathEnv.Split(new[] { Path.PathSeparator }, StringSplitOptions.RemoveEmptyEntries);
            foreach (string rawDirectory in directories)
            {
                // PATH 项可能带引号（常见于含空格的目录），要成对去掉首尾引号。
                string directory = rawDirectory.Trim().Trim('"').Trim();
                if (directory.Length == 0)
                {
                    continue;
                }

                string candidate = CombineSafely(directory, fileName);
                if (candidate.Length > 0 && fileExists(candidate))
                {
                    return candidate;
                }
            }

            return string.Empty;
        }

        private static string CombineSafely(string directory, string fileName)
        {
            try
            {
                return Path.Combine(directory, fileName);
            }
            catch (ArgumentException)
            {
                return string.Empty;
            }
            catch (NotSupportedException)
            {
                return string.Empty;
            }
        }
    }
}
