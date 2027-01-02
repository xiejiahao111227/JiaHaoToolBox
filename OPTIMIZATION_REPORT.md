# 嘉豪工具箱（JiaHaoToolBox）优化报告

- 仓库：<https://github.com/xiejiahao111227/JiaHaoToolBox>，默认分支 `violet`
- 本次基线：提交 `38b8807c`（2026-09-20，`文档：补充侵权处理与联系方式`），通过 GitHub codeload 下载的源码快照
- 本机：Windows 11（26H2 / Build 26300.10253），.NET 8.0.404 SDK
- 交付方式：按你的选择**只改在本地** `E:\1`，没有提交，也没有推送到 GitHub。本机原先没有安装 Git，源码来自仓库 zip 快照（不是 clone，因此没有 `.git` 历史）。

---

## 1. 一页结论

| 项目 | 结果 |
| --- | --- |
| 优化前构建 | 0 error / 388 warning / 首次构建约 23.05 s |
| 优化后构建 | **0 error / 378 warning / 增量构建约 6.6 s**（新增文件 0 warning） |
| 回归测试 | **32 项断言全部通过**（`tools/verify-optimizations.ps1`） |
| 净删重复代码 | 8 个被改文件合计 **−835 行**（不含新增的平台模块与测试） |
| 高价值修复 | Windows 版本长期显示 `--`；系统 PATH 里的 adb/fastboot 不被识别；无设备时每 10 秒空转 adb；19 个页面切换逻辑重复近 600 行 |
| 未验证部分 | 本机 Smart App Control 拦截了未签名的本地构建产物，GUI 无法实际启动点按；也没有连接 Android 真机，所以刷机/投屏等实机链路未回归（详见第 4 节） |

---

## 2. 诊断：项目现状与主要问题

### 2.1 项目画像

- C# / WPF / .NET 8 Windows 桌面程序；解决方案含主工程 `JiaHaoToolBox` 和 `Payload_Dumper_C#` 两个项目。
- 19 个功能页面都在 `MainWindow.xaml`（约 954 KB）里，主窗口 `MainWindow` 由 19 个 partial 文件组成；仅 `MainWindow.xaml.cs` 就有约 2.1 万行，`MainWindow.EdlFlash.cs` 约 539 KB，`oujiaflash.cs` 约 469 KB。
- 页面切换、刷机、解包、设备探测等逻辑大量写在 code-behind，靠 `FindName("控件名")` 取控件。
- 已有不错的基础：`ShowPage` 统一切换逻辑（但只用在工具设置页）、图标构建期预转换、`GlassSettings` 偏好落盘、部分算法模块已有清晰拆分。

### 2.2 按影响排序的问题清单

| 优先级 | 问题 | 证据 / 影响 |
| --- | --- | --- |
| P0 | **用已被移除的 `wmic` 读取 Windows 版本** | `MainWindow.xaml.cs` 原 `GetWindowsVersionAsync()` 每次执行 `wmic os get Caption,OSArchitecture,Version /format:csv`。Windows 11 24H2 起系统不再自带 wmic；本机实测 `wmic` 不存在（启动进程 74 ms 即报“系统找不到文件”）。该方法在每 3 秒一次的设备轮询里有 5 个调用分支，设备连接后每轮还会在拿完设备信息后再调用，界面“操作系统”一栏长期显示 `--`。 |
| P0 | **PATH 里的 `adb` / `fastboot` 实际发现不了** | 原 `GetToolPath` 候选中“系统 PATH 中的工具”只写了裸文件名 `toolName`，然后 `File.Exists("adb.exe")`——这只查当前工作目录，不会遍历 PATH。结果：通过 PATH 安装的 platform-tools 会被判为不存在，设备检测误报“未连接”（README 却承诺支持 PATH）。`GetAdbPath()`、`GetFastbootPath()` 和 `DowngradeTool.GetAdbPath()` 又各自复制了一套同样的缺陷。 |
| P1 | **没有 ADB 设备也在轮询存储信息** | `RefreshStorageMemoryAsync` 每 10 秒运行一次，未判断是否选中 ADB 设备；无设备或选中 Fastboot 时依然启动 `adb shell cat /proc/meminfo` 与 `adb shell df -h` 两个注定失败的子进程；也没有重入保护，adb 响应慢时会叠加调用。 |
| P1 | **19 个页面切换处理器复制粘贴** | 每个 `*Button_Click` 都把 19 个视图逐个 `FindName` 并手写 `Visibility = Collapsed/Visible`，单块约 40 行，总计近 600 行；新增页面容易漏隐藏导致串页。`BackupAssistant` 甚至用反射调用 `UpdateButtonStates`。`ShowPage` 明明已存在，却只服务于“工具设置”页。 |
| P2 | **WinExe 工程每次构建都生成 NuGet 包** | `GeneratePackageOnBuild=True`，每次产出 16.9 MB 的 `JiaHaoToolBox.1.6.1.nupkg` 并触发 4 条 `NU5100`；仓库脚本与 README 均不消费这个包。同条件增量空构建实测 2.22 s → 0.96 s。 |
| P2 | **其它小缺陷** | `StorageViewModel` 的存储仪表未夹取、内存仪表却夹取；停止投屏时在三条 `taskkill` 之后还会尝试一次注定失败的 wmic 兜底；`GetWindowsVersion` 的 `wmic` 结果可被替换为缓存值但未被缓存。 |

---

## 3. 已完成的改动

### 3.1 修复 Windows 版本识别：去掉 wmic，改读注册表并缓存（P0）

新增 [`JiaHaoToolBox/Platform/WindowsVersionInfo.cs`](JiaHaoToolBox/Platform/WindowsVersionInfo.cs)

- 读取 `HKLM\SOFTWARE\Microsoft\Windows NT\CurrentVersion` 的 `ProductName`、`DisplayVersion`（回退 `ReleaseId`）、`CurrentBuildNumber`（回退 `CurrentBuild`）、`UBR`。
- 关键兼容点：Windows 11 注册表里的 `ProductName` 仍写作 `Windows 10 ...`。按 `build >= 22000` 校正为 `Windows 11 ...`，否则会出现“系统是 Win11、界面却显示 Windows 10”的误报。
- 用 `Lazy<string>` 缓存，整个进程生命周期只读一次；注册表不可读时退回 `Environment.OSVersion`，再不行返回 `"--"`。
- `MainWindow.xaml.cs` 中 5 处 `await GetWindowsVersionAsync()` 全部改为同步读取 `WindowsVersionInfo.DisplayName`；删除约 60 行启动 wmic 子进程的旧方法。
- 本机实测输出（回归脚本里直接验证）：`Windows 11 Pro for Workstations 26H2 (Build 26300.10253)`。
- 同时删除了停止投屏时多余的 wmic 兜底（前面已有三条 `taskkill`，最后一条 `scrcpy*` 通配已覆盖）；整个工程不再有任何 `wmic` 调用。

### 3.2 修复外部工具查找：真正遍历 PATH，并统一三个入口（P0）

新增 [`JiaHaoToolBox/Platform/ExecutableLocator.cs`](JiaHaoToolBox/Platform/ExecutableLocator.cs)

- `FindOnPath` 真正按 `Path.PathSeparator` 拆分 PATH，跳过空项，支持带引号/含空格的目录，命中即返回完整路径。
- `ResolveToolPath` 先按优先级检查随程序目录，再查 PATH，找不到时仍返回原始工具名（保持原调用方约定）；带目录的显式路径不再被当成命令名去拼 PATH。
- [`MainWindow.xaml.cs`](JiaHaoToolBox/MainWindow.xaml.cs) 的 `GetToolPath`（约 7857 行起）改为调用 `ExecutableLocator`，候选目录顺序保持：程序同目录 → 应用目录 → 上级目录 → 解决方案根 → 系统 PATH → Android SDK 默认位置；新增 `_resolvedToolPaths` **只缓存成功结果**，运行中补装 platform-tools 后仍能发现。
- `GetAdbPath()` / `GetFastbootPath()`（约 12253 / 12259 行）删除各自的一套查找逻辑，统一委托给 `GetToolPath`。
- [`JiaHaoToolBox/DowngradeTool.cs`](JiaHaoToolBox/DowngradeTool.cs) 的 `GetAdbPath` 也接入 PATH 解析（找不到再保留 `"adb"` 兜底）。
- 效果：README 承诺的“系统 PATH 里的 adb/fastboot”现在真的可用，设备检测不会再因为只查当前目录而误报未连接；顺带消除了三份重复实现。

### 3.3 存储 / 内存监控降无效开销（P1）

[`MainWindow.xaml.cs`](JiaHaoToolBox/MainWindow.xaml.cs)：

- 新增 `GetSelectedAdbDeviceSerial()`：只有当前选中的是 `xxx (ADB)` 时才返回序列号；无设备或选中 Fastboot 设备时直接返回空串。
- `RefreshStorageMemoryAsync`（约 1111 行起）：拿不到 ADB 序列号直接跳过，不再每 10 秒空起两个必然失败的 adb 进程；增加 `_storageRefreshInProgress` 重入保护，adb 慢时不会叠加调用；执行前确认 adb 路径真实存在。
- `StorageViewModel.BuildDashArray`（约 291 行）统一对两个仪表夹取 0–100，修正存储仪表越界风险，同时删掉 `_memory_usage_safe` 特例。

### 3.4 19 个页面统一走 `ShowPage`，删除近 600 行重复切换代码（P1）

- 扩展 [`MainWindow.InterfaceSettings.cs`](JiaHaoToolBox/MainWindow.InterfaceSettings.cs) 的 `ShowPage(targetName, animate = true)`（约 22 行）：直接遍历 `PageHostGrid` 的页面子元素，目标页 `Visible`，其余全部 `Collapsed`；保留 `FindName` 兜底；进入动画仍受动效设置控制，启动时用 `animate: false` 不闪入场动画。
- 19 个导航入口（Home / 投屏 / 基本刷入 / 可视刷写 / 欧加线刷 / EDL / ColorOS / 隐藏环境 / 文件传输 / 一键 Root / 应用管理 / 安卓通用 / Payload / 备份助手 / 下载专区 / Rom 专区 / Violet 下载 / 工具设置 / 关于）全部改为 `ShowPage(...)`；原有的额外副作用原样保留（如 Autoroot 流量刷新、EDL 云端目录刷新、文件传输首次自动加载 `/sdcard/`、ColorOS 初始化、Rom 品牌首次加载、备份助手相册加载）。
- 构造函数里原先 30 多行“逐个隐藏 18 个页面”的初始化也改为 `ShowPage("HomeView", animate: false)`。
- 删除 `MainWindow.BackupAssistant.cs` 里的 `HideAllViews()` 与反射调用，换成 `ShowPage` + `UpdateButtonStates`。
- 静态核对：`PageHostGrid` 共有 19 个页面子元素，`ShowPage` 的目标与之一一对应（19/19，无缺失、无未覆盖页面）。

**行数变化（被改文件）：**

| 文件 | 优化前 | 优化后 | 变化 |
| --- | ---: | ---: | ---: |
| `JiaHaoToolBox/MainWindow.xaml.cs` | 21699 | 21104 | −595 |
| `JiaHaoToolBox/MainWindow.BackupAssistant.cs` | 1762 | 1710 | −52 |
| `JiaHaoToolBox/MainWindow.ColorOSAssistant.cs` | 632 | 593 | −39 |
| `JiaHaoToolBox/MainWindow.HiddenEnvironment.cs` | 2746 | 2706 | −40 |
| `JiaHaoToolBox/MainWindow.Payload.cs` | 1478 | 1438 | −40 |
| `JiaHaoToolBox/MainWindow.InterfaceSettings.cs` | 128 | 136 | +8 |
| `JiaHaoToolBox/oujiaflash.cs` | 11430 | 11390 | −40 |
| `JiaHaoToolBox/RomDownload.cs` | 4492 | 4453 | −39 |
| `JiaHaoToolBox/JiaHaoToolBox.csproj` | 112 | 114 | +2 |
| **合计** | **44479** | **43644** | **−835** |

### 3.5 构建配置治理（P2）

- [`JiaHaoToolBox/JiaHaoToolBox.csproj`](JiaHaoToolBox/JiaHaoToolBox.csproj) 将 `GeneratePackageOnBuild` 由 `True` 改为 `false` 并加注释。桌面 WinExe 不做 NuGet 包；需要发包时显式 `dotnet pack` 即可。
- 实测（同一工程、无源码变化的增量空构建）：开着打包 2.22 s、产出 16.9 MB `.nupkg`；关闭后 0.96 s、无 `.nupkg`；4 条 `NU5100` 警告消失，工程 bin 下已清掉旧的 16.9 MB 包。

### 3.6 新增回归测试与验证脚本

- [`tools/OptimizationTests/OptimizationTests.csproj`](tools/OptimizationTests/OptimizationTests.csproj) + [`Program.cs`](tools/OptimizationTests/Program.cs)：零第三方依赖的 net8.0-windows 控制台测试，直接链接主工程的 `Platform/*.cs`（测的就是应用实际编译的同一份实现）。
- [`tools/verify-optimizations.ps1`](tools/verify-optimizations.ps1)：用 Windows PowerShell 5.1 的 `Add-Type` 在内存中编译同一批源文件并运行断言。之所以加这条路径，是因为本机 Smart App Control 会拦截未签名的本地 DLL/EXE；内存编译不落盘、不触碰该策略，本机也能真实执行测试。为此 `Platform/*.cs` 与测试代码保持 C# 5 兼容语法。
- 覆盖 32 项断言：
  - Windows 版本格式化：Win10→Win11 校正、22000 边界、缺字段按 build 推断、小数 build、UBR、空白/非法输入、已 Win11 不重复改写；
  - PATH 查找：含空格+引号的 PATH、跳过空项、随包目录优先于 PATH、找不到返回裸工具名、显式路径、注入 `fileExists` 验证命中第一个即停止；
  - 当前机器实测：`WindowsVersionInfo.DisplayName` 不是 `--`、包含 `(Build ...)`、Win11 内核必须报告为 Windows 11、二次读取值稳定。

---

## 4. 验证记录与边界

| 验证项 | 命令 / 方法 | 结果 |
| --- | --- | --- |
| 主解决方案构建 | `dotnet build JiaHaoToolBox.sln -c Debug --no-restore -v minimal` | **exit 0，0 error，378 warning**（基线 388；新增的 `Platform/*.cs` 0 warning） |
| 测试工程构建 | `dotnet build tools/OptimizationTests/OptimizationTests.csproj -c Debug` | **exit 0，0 warning，0 error** |
| 回归断言 | `powershell -NoProfile -ExecutionPolicy Bypass -File tools\verify-optimizations.ps1` | **passed=32 failed=0，exit 0**；打印本机版本 `Windows 11 Pro for Workstations 26H2 (Build 26300.10253)` |
| 导航映射静态检查 | 解析 `MainWindow.xaml` 的 `PageHostGrid` 子元素 vs 全部 `ShowPage("…")` 目标 | 19/19 页面有对应目标，无缺失、无未覆盖 |
| 残留 `wmic` 检查 | 全工程 `.cs` 搜索 `FileName = "wmic"` / `wmicPath` | 0 处 |
| 构建打包对比 | 增量空构建 `-p:GeneratePackageOnBuild=true/false` | 2.22 s（16.9 MB nupkg）→ 0.96 s（无 nupkg） |
| **GUI 实际启动与点按** | 尝试 `Start-Process JiaHaoToolBox.exe` | **本机被 Smart App Control 拦截**（`0x800711C7`；CodeIntegrity 事件 3118 “Smart App Control Block”），未能人工点按验证页面切换与设备检测界面 |
| **Android 真机链路** | 本机无连接设备 | 未测（设备探测、刷机、投屏等实机功能不在本次回归范围） |
| **Git 提交/推送** | 用户选择只改本地；本机无 Git | 未 commit、未 push；工作区 `E:\1` 即优化后的完整源码 |

> 补充：测试工程已成功编译，但直接 `dotnet tools/OptimizationTests/.../OptimizationTests.dll` 在本机同样会被 Smart App Control 拦截；因此本机改走 `verify-optimizations.ps1`。在关闭了该策略、对产物签名或把产物放入受信任位置的机器上，可直接 `dotnet run --project tools/OptimizationTests/OptimizationTests.csproj`。
>
> 建议你首次在能运行的环境里做一次冒烟：启动后逐一点击 19 个侧边栏页面，确认切换正常（动效关闭/开启各看一次）；若系统 PATH 中装有 adb/fastboot，确认首页不再误报“未连接”；首页/关于页的“操作系统”应显示类似 `Windows 11 Pro for Workstations 26H2 (Build 26300.10253)` 而不是 `--`。

---

## 5. 后续升级方案（按投入产出排序）

### 立即（下次运行前，约 0.5 小时）
1. 在可运行环境启动应用，逐页点击 19 个页面；重点看“工具设置/关于/Rom 专区/欧加线刷/备份助手”等原本副作用较多的入口。
2. 检查首页“操作系统”是否已变成完整 Windows 11 版本串；在装有 adb/fastboot 的 PATH 环境确认能识别设备。
3. 如果你有已 clone 的仓库，把本次 `E:\1` 的源码覆盖进去后用 `git diff` review；后续需要我也可以帮你生成标准 patch 或走 PR 流程。

### 短期（1–2 个迭代，高性价比）
- **把设备探测从 MainWindow 抽成服务**：定义 `IDeviceProbe` / `IProcessRunner`，把 `CheckDeviceStatus`、`RefreshStorageMemoryAsync`、`GetAdbPath` 从 2 万行 partial 里迁出，可按状态机单测。
- **降低每轮 adb 进程数（需真机回归）**：设备在线时目前每 3 秒约启动 11 个 adb 进程（9 个 getprop/uname/cpuinfo + `/proc/version` + `dumpsys battery`）。可把静态属性查询合并为 1 次 `adb shell` 多行脚本（用分隔符解析），并用 `/proc/sys/kernel/random/boot_id` 判断是否换机/重启，只在 boot_id 变化时重查静态属性；预计可降到每轮 2–3 个进程，长时间挂机时 USB/CPU 占用明显下降。
- **给探测命令加超时与取消**：现在 `GetCommandOutput` 无超时，adb 卡死（如未授权弹窗）会一直占住 `_deviceDetectionLock`，后续轮询全部跳过、状态不刷新；建议探测调用统一 `CancellationTokenSource(TimeSpan)`，超时后杀进程树并提示。刷写/拷贝类长命令仍保持原超时策略。
- **分文件治理可空性**：378 条警告以 `CS8600/CS8625/CS8618/CS8602/CS8604` 为主；优先给设备检测、文件解析、路径操作等高风险处补 `?`/空检查，新模块保持 0 warning 并考虑局部 `TreatWarningsAsErrors`。

### 中期（结构治理）
- **拆分巨型文件**：`MainWindow.xaml.cs`（2.1 万行）、`MainWindow.EdlFlash.cs`（约 1.3 万行）、`oujiaflash.cs`、`RomDownload.cs` 按功能域拆成 Service/ViewModel；页面切换已统一到 `ShowPage`，是继续解耦 XAML 的良好起点。
- **补纯算法模块单测**：`SuperMaker`、`OfpSegmentedSuperMerger`、`OppoOfpExtractor`、`OnePlusOpsExtractor`、`Avb/NativeAvbRebuilder`、`EdlVersionInfo`、`EdlDynamicSuper` 这些不依赖窗口的解析/合并逻辑最适合做表驱动测试。
- **统一配置与诊断**：上游依赖 URL（`violettool.top`、`gitee.com/smartpaocai/...` 等）集中到配置；设备检测失败时给可操作提示（缺 adb、驱动未装、USB 调试未开、未授权）而不是只有“未检测到设备”。
- **CI**：GitHub Actions `windows-latest` 上跑 `dotnet restore/build` + `tools/OptimizationTests`；加 Dependabot 与 NuGet 漏洞审计（例如 BouncyCastle 2.4.0 等依赖需要持续跟进），并对发布产物做代码签名，避免 Smart App Control 类拦截。

### 长期（产品化）
- 插件化/命令式架构替代巨型窗口 code-behind；为刷机流程增加前检（镜像完整性/分区容量/哈希）、操作审计日志与一键导出诊断包；连接诊断向导（自动识别 adb/fastboot/驱动/USB 调试状态）。
- 保持 GPL-3.0-or-later 许可与上游 VioletToolBox 归属声明，新增/修改文件沿用同一许可；自动更新入口（`StartUpdateProgram`）如需保留，建议补签名校验与失败提示。

---

## 6. 改动文件清单

**新增**

| 文件 | 作用 |
| --- | --- |
| `JiaHaoToolBox/Platform/WindowsVersionInfo.cs` | 注册表读取 + Win11 校正 + Lazy 缓存的系统版本信息 |
| `JiaHaoToolBox/Platform/ExecutableLocator.cs` | 真正的 PATH 遍历与随包目录优先的工具定位 |
| `tools/OptimizationTests/OptimizationTests.csproj` / `Program.cs` | 32 项回归断言（无第三方测试框架） |
| `tools/verify-optimizations.ps1` | 本机（受 Smart App Control 限制时）内存编译并运行回归 |
| `OPTIMIZATION_REPORT.md` | 本报告 |

**修改**

| 文件 | 改动摘要 |
| --- | --- |
| `JiaHaoToolBox/MainWindow.xaml.cs` | 注册表版本读取替代 wmic（5 处调用）；`GetToolPath` 修复 PATH + 缓存；`GetAdbPath/GetFastbootPath` 统一委托；存储刷新跳过非 ADB 设备并防重入；仪表夹取统一；19 个导航处理器改用 `ShowPage`；构造函数初始化改用 `ShowPage`；删除 scrcpy wmic 兜底 |
| `JiaHaoToolBox/MainWindow.InterfaceSettings.cs` | `ShowPage` 支持 `animate` 参数，统一处理显示/隐藏与 `FindName` 兜底 |
| `JiaHaoToolBox/MainWindow.BackupAssistant.cs` | 改用 `ShowPage`；删除 `HideAllViews` 与反射调用 |
| `JiaHaoToolBox/MainWindow.ColorOSAssistant.cs` | 导航可见性块改为 `ShowPage` |
| `JiaHaoToolBox/MainWindow.HiddenEnvironment.cs` | 同上 |
| `JiaHaoToolBox/MainWindow.Payload.cs` | 同上 |
| `JiaHaoToolBox/oujiaflash.cs` | `OugaFlashButton_Click` 改用 `ShowPage`，保留全量包模式重置 |
| `JiaHaoToolBox/RomDownload.cs` | 导航可见性块改为 `ShowPage`，保留首次加载品牌/机型逻辑 |
| `JiaHaoToolBox/DowngradeTool.cs` | `GetAdbPath` 接入 `ExecutableLocator`（PATH 感知） |
| `JiaHaoToolBox/JiaHaoToolBox.csproj` | 关闭 `GeneratePackageOnBuild` |

> 原有 `LICENSE`、README、安装打包脚本、图标与二进制资源均未改动。

---

## 7. 复现与回滚

```powershell
# 1) 构建（.NET 8 SDK）
dotnet build JiaHaoToolBox.sln -c Debug

# 2) 回归测试（两种方式任选其一）
dotnet run --project tools/OptimizationTests/OptimizationTests.csproj
# 适用于本机 Smart App Control 拦截未签名产物的环境：
powershell -NoProfile -ExecutionPolicy Bypass -File tools\verify-optimizations.ps1

# 3) 发布（与 README 一致；需另备 platform-tools 等外部工具）
dotnet publish JiaHaoToolBox/JiaHaoToolBox.csproj -c Release -r win-x64 --self-contained true -o publish
```

- 回滚：本次未修改远端、未建立 Git 提交；原始代码可从 GitHub `violet` 分支（基线提交 `38b8807c`）重新获取，覆盖对应文件即可。如需，我可以再帮你把这批改动整理成统一 diff / patch 供逐行 review。

---

## 8. 追加（2026-12-22）：全局界面字体改为小米 MiSans

应用户要求，把全局 UI 字体从微软雅黑 UI / Segoe UI 换成小米 **MiSans**。这是后续追加的改动，不影响上面第 1–7 节的结论；构建与回归复测结果见本节末尾。

### 8.1 字体来源与合规

- 来源：小米官方字体页 <https://hyperos.mi.com/font/zh/download/>，官方包 `https://hyperos.mi.com/font-download/MiSans.zip`（2026-12-22 获取）。
- 内嵌 4 个**未经任何修改**的官方 OTF 字样（合计约 26.3 MB）：`MiSans-Regular.otf`（OpenType 330）、`MiSans-Medium.otf`（380）、`MiSans-Semibold.otf`（520）、`MiSans-Bold.otf`（630）。
- 官方许可要求“在软件中特别注明使用了 MiSans 字体”，且不得改编字体或单独再分发。已在「关于 → 技术栈与开源致谢」加入 MiSans 署名与说明；README 新增「界面字体（MiSans）」章节；`JiaHaoToolBox/Fonts/MiSans-LICENSE.txt` 保存官方协议原文、来源及 4 个文件的 SHA-256。字体仅作为程序集 Resource 随程序整体使用；安装包/发布产物不含裸字体文件。源码仓库内保留 4 个官方原件用于离线构建（官方 FAQ 明确允许 MiSans 用作嵌入式字体）；如果后续不希望公开仓库携带字体原件，可在发布前把 `Fonts/*.otf` 移出版本库，并在构建步骤从官方 zip 恢复后再编译。
- 字体样张（本地 WPF 用同一批 OTF 渲染，非应用截图）：`docs/misans-preview.png`，README 中已引用。

### 8.2 关键实现

| 文件 | 改动 |
| --- | --- |
| `JiaHaoToolBox/Fonts/*.otf`、`MiSans-LICENSE.txt` | 新增 4 个官方 MiSans 字样与许可说明 |
| `JiaHaoToolBox/Platform/AppTypography.cs` | 新增：`AppFontWeights`（Normal=330 / Medium=380 / SemiBold=520 / Bold=630）、`AppTypography.UiFont`（按官方文档两段式构造：`new FontFamily(new Uri("pack://application:,,,/"), "./Fonts/#MiSans")`） |
| `JiaHaoToolBox/App.xaml` | 新增应用级资源 `AppFontFamily` = `pack://application:,,,/JiaHaoToolBox;component/Fonts/#MiSans`（置于 HandyControl 合并字典之前，不改变 `GlassTheme` 依赖的 MergedDictionaries 索引） |
| `JiaHaoToolBox/JiaHaoToolBox.csproj` | 把 `Fonts\MiSans-*.otf` 作为 WPF `Resource` 内嵌；许可文本复制到输出/发布目录 |
| `MainWindow.xaml`（含设置、关于、工具栏、19 页）、`Window1.xaml`、`HorizontalBattery.xaml`、`RepairSuperWindow.xaml`、`SuperSizeMismatchWindow.xaml` | 窗口/控件根设置 `FontFamily="{StaticResource AppFontFamily}" FontWeight="330"`；微软雅黑 UI、Segoe UI、Segoe UI Variable Display 等 UI 字体全部换成 `AppFontFamily`；`Segoe UI Black` 的下载区磁贴标题改为 MiSans Bold；`Sitka Banner Semibold` 改为 MiSans Medium；**所有** `FontWeight` 属性与 `Setter`（含 49 处样式 Setter）统一改为 MiSans 实际 OpenType 数值 330/380/520/630 |
| 10 个 C# partial 文件（`MainWindow*.cs`、`oujiaflash.cs`、`RomDownload.cs` 等） | 86 处 `FontWeights.*` 改为 `WpfApp1.AppFontWeights.*`；7 处动态创建的控件字体由 `new FontFamily("Microsoft YaHei UI")` 改为 `WpfApp1.AppTypography.UiFont` |
| `MainWindow.xaml` 关于页 + `README.md` | 增加 MiSans 署名、许可链接、字重映射说明与样张 |

**为什么字重写数字而不是继续用 Normal/Bold 名称**：MiSans 官方 OTF 的 `OS/2.usWeightClass` 是 Regular=330、Medium=380、Demibold=450、Semibold=520、Bold=630、Heavy=700，而 WPF 按“最接近的数值”选字重。实测若只换字体族而保留 `Normal(400)/Medium(500)/SemiBold(600)/Bold(700)`，WPF 会选成 Medium(380)/Semibold(520)/Bold(630)/Heavy(700)：正文偏粗、半粗直接变粗体、粗体变成 Heavy。现在全站映射到真实字重后，请求 330/380/520/630 分别精确命中 Regular/Medium/Semibold/Bold（见 8.3 实测）。

**刻意保留原字体的部分**：
- `Segoe MDL2 Assets`：标题栏最小化/关闭等处的图标字形，换成 MiSans 会缺字；
- `Cascadia Mono` / `Consolas`：Fastboot 日志、文件列表、命令行等需要等宽对齐的区域；其中文回退仍是系统的微软雅黑 UI；
- 系统 MessageBox / 系统文件对话框等由 Windows 管理的窗口不受应用字体控制。

**代价**：4 个 OTF 内嵌使主程序集 `JiaHaoToolBox.dll` 增至约 30.5 MB（约 +26.3 MB 字体资源）。这是离线跨机一致显示 MiSans 的必要成本；如果更在意体积，可只保留 Regular/Semibold/Bold 三档并调整 `AppTypography.cs` 的 Medium 映射（Medium 会落到 Semibold 520）。

### 8.3 验证结果（追加改动的复测）

| 验证项 | 方法 | 结果 |
| --- | --- | --- |
| 解决方案构建 | `dotnet build JiaHaoToolBox.sln -c Debug --no-restore` | **exit 0，0 error，378 warning**（警告数与改字体前一致；新增 `AppTypography.cs` 0 warning） |
| XAML 完整性 | 逐个 XML 解析 10 个 `.xaml` | 全部 well-formed |
| 字体资源内嵌 | 读取 `obj/.../JiaHaoToolBox.g.resources` | `fonts/misans-regular.otf`（6,569,336 B）、`medium`（6,550,784）、`semibold`（6,530,232）、`bold`（6,643,592）均在；`Fonts/MiSans-LICENSE.txt` 已复制到输出目录 |
| WPF 字重解析 | PowerShell 5.1 WPF `Fonts.GetFontFamilies` + `Typeface.TryGetGlyphTypeface`（同一批 OTF） | 请求 330→Regular、380→Medium、520→Semibold、630→Bold，全部精确命中 |
| 字体渲染 | PowerShell 5.1 WPF `FormattedText` + `RenderTargetBitmap` 渲染中英文、标点、数字样张 | 中文/英文/符号无缺字，样张见 `docs/misans-preview.png` |
| 旧字体残留 | 全仓 XAML/C# 搜索 | UI 字体已无微软雅黑 UI / Segoe UI（仅剩 8 处等宽字体回退列表与 `Segoe MDL2 Assets` 图标字体）；XAML 中已无非数值字重 |
| **GUI 启动与页面实际观感** | 仍受本机 Smart App Control 拦截 | **未做运行态点按**；MiSans 的字宽/行高与微软雅黑略有差异，个别固定宽高控件可能需要一两个像素的微调，请在可运行环境里逐页检查后告诉我，我再按截图微调 |

复测命令不变：

```powershell
dotnet build JiaHaoToolBox.sln -c Debug
powershell -NoProfile -ExecutionPolicy Bypass -File tools\verify-optimizations.ps1   # 仍为 passed=32 failed=0
```

### 8.4 本地交互预览页（追加）

由于本机 Smart App Control 拦截未签名的本地构建产物，真实 EXE 暂时无法启动；为让用户先看到 MiSans 在类似界面里的观感，新增了自包含的离线预览页。**重要：预览页是用真实字体/背景/文案重新绘制的界面示意，不是真实主窗口的截图，也不是从实际 XAML 渲染出的界面；布局、示例设备数据、卡片位置和侧边栏样式与真实应用（原项目 1000×800 的 WPF 界面）会不同。**

- `preview/misans-preview.html`（约 34.5 MB）：由 `preview/misans-preview.template.html` + `tools/build-misans-preview.ps1` 生成，内嵌与程序相同的 4 个官方 MiSans OTF、`images/glass-light.png` / `glass-dark.png` 背景与 17 个真实 SVG 图标；不联网、无需本地服务器，直接双击即可打开。
- 交互：19 个侧边栏功能都可点开（主页 / 工具设置 / 关于为按真实页面内容制作的完整卡片，其余功能展示统一风格的示例面板）；可用标题栏 ☾/☀ 按钮或「工具设置 → 深色模式」切换浅色/深色主题；「工具设置」提供 MiSans ↔ 微软雅黑 UI 整页对照，以及 330/380/520/630 字重实样；支持 `?page=`、`?theme=dark`、`?font=yahei` 深链。
- 已用 Edge（Chromium）无头模式在 1240×900 与 1260×800 两种尺寸下实渲染各页面并截图检查：字体加载正确（中文/英文/标点均渲染为 MiSans 字形）、玻璃背景与图标正常、页面无溢出；已在本机桌面用 Edge 应用窗口模式打开供预览。静态截图见 `preview/screenshots/home.png`、`settings-light.png`、`settings-dark.png`、`about.png`、`basic-flash-dark.png`。
- 说明：预览页是依据真实主题素材与页面文案制作的**字体/界面观感预览**，并非真实 EXE 的运行界面，也不会连接设备或执行刷机；真实 EXE 的界面仍需在允许运行未签名构建产物的环境里验证。

---

## 9. 打包交付（2026-12-22）

已按仓库原有打包约定（`tools/build-setup.sh` 的步骤）完成 `win-x64` 自包含发布与安装包构建。产物在 `E:\1\out\`，并附 `out\打包说明.txt` 与 `out\SHA256SUMS.txt`。

| 产物 | 大小 | 形式 / 说明 | 验证 |
| --- | ---: | --- | --- |
| `out/JiaHaoToolBox-Setup-1.6.1.exe` | 85.42 MB | Inno Setup 6.7.4 每用户安装包，简体中文向导，默认装到 `%LOCALAPPDATA%\Programs\JiaHaoToolBox`，含 `platform-tools`（adb / fastboot）与桌面快捷方式任务 | `ISCC.exe setup\JiaHaoToolBox.iss` 成功编译（35.6 s），压缩 529 个文件，无警告/错误 |
| `out/JiaHaoToolBox-Setup-1.6.1.msi` | 111.74 MB | WiX 5.0.2 每用户 MSI（`Scope=perUser`），同样装到 `%LOCALAPPDATA%\Programs\JiaHaoToolBox`，含开始菜单 / 桌面快捷方式 | `wix build … setup\setup.wxs setup\files.wxs -ext WixToolset.UI.wixext …` exit 0；COM 读取 ProductName=嘉豪工具箱、ProductVersion=1.6.1；`msiexec /a` 管理安装解包到临时目录验证出 **530 个文件 / 238.7 MB**，`JiaHaoToolBox.exe`、`JiaHaoToolBox.dll`、`platform-tools\adb.exe`、`fastboot.exe`、`Fonts\MiSans-LICENSE.txt` 全部存在 |
| `out/JiaHaoToolBox-Portable-1.6.1-win-x64.zip` | 113.32 MB | 便携版：解压后直接运行 `JiaHaoToolBox.exe`（自包含 .NET 8，无需安装 .NET）；含 `platform-tools` 与 `使用说明.txt` | 530 个 ZIP 条目，顶层目录 `JiaHaoToolBox-Portable-1.6.1-win-x64/`，已核对 exe/dll/adb/fastboot/字体许可/说明均在包内 |

**构建明细**

- 发布：`dotnet publish JiaHaoToolBox/JiaHaoToolBox.csproj -c Release -r win-x64 --self-contained true -o publish`（.NET SDK 8.0.404；publish 共 529 个文件 / 238.3 MB）。Release 版 `JiaHaoToolBox.dll` 约 30.1 MB，已内嵌 4 个 MiSans OTF；`JiaHaoToolBox.exe` 版本信息 1.6.1.0 / ProductVersion `1.6.1+OS1.0.6.1.UMNMIXM`。
- 外部工具：下载 Google 官方 `platform-tools-latest-windows.zip`（`Pkg.Revision=37.0.3`）解压到 `publish\platform-tools`，含 `adb.exe`、`fastboot.exe`、`NOTICE.txt` 等。
- 文件清单：`tools\harvest-publish.ps1` 生成 `setup\files.wxs`（529 个文件 / 21 个子目录 / 238.3 MB）；这是生成物，可随时重跑。
- 许可页：`setup\license.rtf` 经核对已包含 `1.6.1` 与 `OS1.0.6.1.UMNMIXM`，与版本一致（本次版本未变，未重生成）。本机没有 node，因此沿用仓库现有 RTF；不影响本次 1.6.1 打包。
- 本机原有打包脚本依赖 bash / node / WiX / Inno Setup，本机都未安装；本次用官方工具在隔离位置完成等价步骤：下载官方 `innosetup-6.7.4.exe` 静默装到临时目录（`%LOCALAPPDATA%\Temp\dsh-tools\InnoSetup6`，未写入项目）并调用 `ISCC.exe`；WiX 5.0.2 通过 `dotnet tool install --tool-path <temp>\wix-tool wix --version 5.0.2` 临时安装；platform-tools / Inno / WiX 均不在仓库内提交。未改动 `tools\build-setup.sh`、`setup\JiaHaoToolBox.iss`、`setup\setup.wxs`；后续在有 bash 的机器上仍可按 README 用原脚本重建。

**SHA-256**

```text
b5796dfdd15e0817269a967f99673b548b0e9ca5e58cd5dd6533b14d81d37fd7  JiaHaoToolBox-Setup-1.6.1.exe
6e843f69e7d7977b091b9a8f0484db210f8c26b8138fca4a32b4b2e7ba0fb64a  JiaHaoToolBox-Setup-1.6.1.msi
7d80c937a23bae034bfd069f4fb8accf0bd04a3e64a2abf55a1292174b055341  JiaHaoToolBox-Portable-1.6.1-win-x64.zip
```

**验证边界与注意事项**

- 三个产物均为**未签名**构建；本机 Smart App Control 仍拦截未签名 EXE 启动，因此**没有在本机实际执行安装/启动安装后的主程序**（安装包运行测试未做；MSI 已通过管理安装解包验证，Inno 安装包已通过编译与 529 文件清单核对）。
- 安装包内容与 README 的既有约定一致：只自包含 `platform-tools`；`scrcpy`、`7z.exe`、`aria2c.exe`、`avbtool` 等第三方外部工具仍需按 README 自行放置，不随安装包分发。
- 版本号保持 1.6.1（未改源码版本或安装包脚本）；如果要把这次优化发布为 1.6.2 等新版本号，需要同步更新 `JiaHaoToolBox.csproj`、`setup/JiaHaoToolBox.iss`、`setup/setup.wxs`、`setup/license.rtf` 后再重打包，告诉我新版本号即可。
- 若在允许运行的环境首次安装，建议先运行 `JiaHaoToolBox-Setup-1.6.1.exe`（简体中文、每用户安装，不写入 `C:\WINDOWS\Installer`）。


---

## 10. 同步上游 + 版本号 1.8.0 重新打包（2026-12-23）

### 10.1 上游同步方式与范围

上游仓库 `Smart-Paocai/VioletToolBox` 在本分支派生（2026-09-18，基线提交 `4018e635`）之后有 8 个新提交，其中代码相关的是：

| 上游提交 | 日期 | 内容 |
| --- | --- | --- |
| `3e433b6d` | 2026-10-18 | 3.7 版本完整源码（隐藏环境、Rom 专区、文案/布局修订） |
| `c5190b6f` / `9c1098a1` | 2026-11-03 | 日语界面本地化 + 本地化投稿脚本/文档 |
| `74bf4085` | 2026-11-07 | adb/fastboot 输出按 UTF-8 解码，修复中文乱码 |
| `8f8094fe` / `3ad0c317` | 2026-11-11 | 上述两个 PR 的合并 |

采用**三方合并**而不是整文件替换，基线取派生时点的上游提交 `4018e635`（与本仓库改名前的文件体积逐一核对一致），这样上游改动与本分支的品牌/字体/主题/性能优化可以同时保留：

```text
git merge-file -p --diff3  <本仓库文件>  <上游 4018e635 版本>  <上游 main 版本>
```

合并结果：7 个文件里 6 个**零冲突**自动合并，只有 `MainWindow.xaml` 出现 11 处冲突（都是本分支的玻璃样式属性与上游文案/控件改动落在同一行），逐条目视解决：

- 保留本分支：`HiddenEnvironmentView` / `AndroidGeneralView` 的 `GlassPageStyle`、关于页自定义文案；
- 采纳上游：隐藏环境资源包 `V6.0 → V7.0`、模块列表 25px 下移、`InstallDetectAppsButton` 右对齐、降级助手提示句、OCDT 项目号说明、KernelSU 提示句；
- 采纳上游并补 `x:Name`：`ExcludeSensitiveFlashScriptCheckBox`、`ConvertFlashWipeCheckBox`、`ConvertFlashRebootCheckBox`（上游代码已从“按文字找 CheckBox”改为直接引用这些名字）。

### 10.2 落地明细

| 文件 | 同步内容 |
| --- | --- |
| `MainWindow.xaml.cs` | UTF-8 解码修复（`StandardOutputEncoding`/`StandardErrorEncoding`）、`GetRawLocalizedContent` 6 处、语言按钮初始化；本分支的 `ShowPage`、`ExecutableLocator`、`WindowsVersionInfo`、存储刷新优化全部保留 |
| `MainWindow.Localization.cs` | 37,490 → 90,701 字节：新增日语词表（约 800 条）、`UiLanguage.Japanese`、`GetRawLocalizedContent`、`LanguageSwitchButton` 循环切换 简体中文→English→日本語，偏好写入 `ui-language.txt` |
| `MainWindow.xaml` | 语言切换按钮、隐藏环境 V7.0、布局/文案修订；本分支 121 处 `ic_*` 图标引用与 `AppFontFamily` 字体（59 处）原样保留 |
| `RomDownload.cs` | C16 机型解析、链接偏好与日语本地化（44 处 `GetRawLocalizedContent`） |
| `MainWindow.HiddenEnvironment.cs` | 上游简化后的隐藏环境安装/清理流程（−15 KB 旧代码） |
| `MainWindow.EdlFlash.cs` / `oujiaflash.cs` | 组合框改为读取原始中文内容，切语言后命令匹配仍正确 |
| `JiaHaoToolBox.csproj` | 新增 `fh_loader.exe` 复制规则（EDL 必需）；`GeneratePackageOnBuild=false` 等本分支优化保留 |
| `MainWindow.Localization.cs`（本分支调整） | 日文界面不再切到 `Yu Gothic UI`：内嵌 MiSans 覆盖全部假名与全角符号（实测 29,571 字形，`U+3042/U+30AB/U+30FC/U+3002` 等均在），保持全局单一字体 |

未并入：上游的本地化投稿脚手架（`scripts/submit-localization.ps1`、`tests/LocalizationChecks`、`docs/*.ja.md`），它们是向上游提交翻译的开发工具，不影响本程序构建与运行；上游 `.gitignore` 的 2 行改动同样未合并（本仓库忽略规则不同）。

### 10.3 版本号 1.8.0

按需求把版本号从 1.6.1 改为 **1.8.0**（注意这是低于原 1.6.1 的版本号，如果之前装过 1.6.1，MSI 的 MajorUpgrade 会拒绝降级安装，需先卸载旧版或用 Inno Setup 的 EXE 包覆盖安装）：

| 位置 | 改动 |
| --- | --- |
| `JiaHaoToolBox.csproj` | `Version=1.8.0`、`InformationalVersion=1.8.0+V3.7-260814-R56`（第 11 节起改为单一来源，徽章/关于页据此动态显示） |
| `MainWindow.xaml` | 关于页版本说明（含“已同步上游 2026-11-11 修订”）、版本徽章 `正式版 V1.8.0` |
| `Window1.xaml` | 无线调试窗口标题版本串 |
| `setup/JiaHaoToolBox.iss` | `MyAppVersion`、`AppVerName`、`VersionInfoVersion`、`VersionInfoProductVersion`、快捷方式注释 |
| `setup/setup.wxs` | `Package Version="1.8.0"`、`ARPCOMMENTS` |
| `setup/license.rtf` | 许可页版本串 |
| `tools/build-setup.sh` | 默认打包版本号 |

### 10.4 验证

| 项目 | 结果 |
| --- | --- |
| Debug 构建 | `dotnet build JiaHaoToolBox.sln -c Debug` → **0 error，372 warning**（同步前 378，上游改动去掉部分旧告警） |
| 合并冲突 | `MainWindow.xaml` 11 处全部人工核对解决，零冲突残留；合并后 XAML 仍为合法 XML |
| 回归测试 | `tools/verify-optimizations.ps1` → **passed=32 failed=0** |
| 程序集版本 | `JiaHaoToolBox.exe` → FileVersion `1.8.0.0`，ProductVersion `1.8.0+V3.7-260814-R56` |
| fh_loader | 构建输出与发布目录均包含 `fh_loader.exe`（721,408 字节） |
| 上游功能静态核对 | `LanguageSwitchButton` 及其 `Click` 处理器、XAML 中三个新增 `x:Name` 与代码引用一一对应；本地化 `FindName` 目标缺失数 0 |
| **运行态验证** | 本机 Smart App Control 仍拦截未签名 EXE，**未做运行点按**；日文/英文界面、EDL 刷写等需在可运行环境复测 |

### 10.5 本轮打包产物（版本 1.8.0）

产物在 `E:\1\out\`，共三份：Inno Setup 安装包（EXE）、WiX 每用户 MSI、便携 ZIP，均自带 `platform-tools` 与内嵌 MiSans。详细大小与 SHA-256 见 `out\打包说明.txt` 与 `out\SHA256SUMS.txt`；旧的 1.6.1 产物已移入 `out\archive-1.6.1\` 以便对比。

---

## 11. 版本号单一来源 + 上游差异审计 + 设备探测降开销（2026-12-23 追加）

### 11.1 为什么徽章下面那行“OS 版本号”永远是旧的

旧实现把 `OS1.0.6.1.UMNMIXM` 写死在 XAML 徽章、关于页、`Window1` 标题、Inno/WiX 脚本和许可页里。它其实是上游旧徽章里的 **ColorOS 固件版本串**，跟本程序的版本没有任何关系，所以无论怎么改版本号它都不会变；而且这些字符串是中文写死的，切到英文/日文界面时**不会跟着语言变**（本地化词表里没有这些动态版本串），于是出现“中文一个样、英文还是旧值”的观感。

现在改为单一来源 + 运行期动态填充：

| 项 | 来源 | 说明 |
| --- | --- | --- |
| 程序版本 `1.8.0` | `JiaHaoToolBox.csproj` 的 `Version` / `InformationalVersion` | `Platform/AppVersionInfo.cs` 运行期读程序集，改版本只改 csproj 一处 |
| 上游基线 `V3.7-260814-R56` | `InformationalVersion` 的 `+` 后缀（`1.8.0+V3.7-260814-R56`） | 同步上游时只改这一处，徽章/关于页/工具提示一起更新 |
| 同步日期 `2026-11-11` | `AppVersionInfo.UpstreamSyncedOn` | 显示在关于页版本说明里 |

`MainWindow.Localization.cs` 新增 `ApplyVersionTexts()`，在**每次切换语言之后**按当前语言重新套用徽章标题、徽章副行（上游基线）、工具提示和关于页版本说明，三套文案写在 `AppVersionInfo` 里（简体 / English / 日本語）。`Window1`（无线调试窗口）标题同样从 `AppVersionInfo` 取值。

效果：徽章副行现在是真正会随同步更新的上游基线 `V3.7-260814-R56`，不再是那个永远不动的 ColorOS 固件串；英文界面显示 `Release V1.8.0` / `upstream baseline V3.7-260814-R56`，日文界面显示对应的日文文案。

### 11.2 与上游的代码差异审计

用 `git diff --no-index` 把仓库当前文件与上游 `main`（2026-11-11）逐文件比对，并按“上游在本分支派生后是否改过”分类：

| 分类 | 数量 | 结论 |
| --- | ---: | --- |
| 上游自派生后**未改动**、与本仓库逐字节不同只因品牌/字体/主题替换 | 71 个文件 | 无需同步；差异全部是本分支的刻意修改 |
| 上游自派生后**改过**的文件 | 7 个（`MainWindow.xaml.cs`、`MainWindow.xaml`、`MainWindow.Localization.cs`、`MainWindow.HiddenEnvironment.cs`、`MainWindow.EdlFlash.cs`、`RomDownload.cs`、`oujiaflash.cs`） | 已全部落地：上游新增/改写行的“缺失”只剩 2 处（日文字体从 Yu Gothic 改为 MiSans 的本分支决定）和 `MainWindow.xaml` 里 9 行“上游原版属性写法”（对应位置已按本分支玻璃样式改写，语义一致、已逐条核对） |
| 上游 `SmartTool.csproj` 的 10 行改动 | — | `fh_loader.exe` 复制规则已按本仓库写法落地；`images/android.svg`、`images/备份.svg` 两条资源未搬（本仓库图标是构建期预转换的 ASCII 名资源，XAML 无中文 SVG 引用，实测不需要） |
| 上游新增的本地化投稿脚手架、`docs/*.ja.md`、`tests/LocalizationChecks` | — | 属于向上游提交翻译的开发工具，与本程序构建/运行无关，未并入 |

另核对：`HiddenEnvironment` 剩余差异全部来自本分支的 `ShowPage` 页面切换重构和字体字重替换，没有遗漏的上游逻辑；`MainWindow.xaml` 中 121 处 `ic_*` 图标引用、59 处 `AppFontFamily`、全部玻璃圆角资源保持原样。

### 11.3 设备探测降开销（11 个 adb 进程 → 2 个）

原来的 3 秒轮询每轮起 11 个 adb 子进程（9 个 `getprop` + `uname -r` + `cat /proc/cpuinfo` + `cat /proc/version` + `dumpsys battery`）。现在：

| 查询 | 旧 | 新 |
| --- | ---: | ---: |
| 设备属性（型号/代号/安卓版本/解锁/槽位） | 9 个进程 | **1 个**：一次 `shell "getprop; echo 标记; cat /proc/sys/kernel/random/boot_id"` |
| SELinux / 内核 / `/proc/version` / cpuinfo | 4 个进程 | **0 个**（按“设备 + boot_id”缓存，仅换机或重启后 1 次组合查询） |
| 电量 | 1 个 | 1 个 |
| 存储卡片（每 10 秒） | 2 个 | **1 个**：`shell "cat /proc/meminfo; echo 标记; df -h"` |

正常挂机时每轮从 **11 个进程降到 2 个**，USB/CPU 占用和 adb server 往返次数显著下降。可靠性措施：

- 解析逻辑抽到 `Platform/AdbProbeParser.cs`（纯函数），有 15 项回归断言覆盖：正常输出、属性值带方括号/冒号、adb 报错、空输出、标记缺失、属性过少、三段静态信息、存储两段拆分；
- 任一步解析失败都会**自动回退**到原来的逐条查询，行为与旧版一致，不会因为某台设备 shell 不支持组合命令而丢信息；
- 静态信息缓存以 `boot_id` 为键，重启后必然重查，避免刷机重启后仍显示旧内核/旧 SELinux 状态。

### 11.4 本轮验证

| 项目 | 结果 |
| --- | --- |
| Debug 全量重建 | **0 error，370 warning**（比同步上游后的 372 又少 2 条；新增文件 0 warning） |
| 回归测试 | **passed=61 failed=0**（原 32 项 + 15 项探测解析 + 版本/本地化相关） |
| 版本一致性 | csproj / 关于页 / 徽章 / `Window1` / Inno / WiX / 许可页 全部为 1.8.0 与 `V3.7-260814-R56`，无残留旧版本串 |
| 解析器 | 组合命令输出解析、失败回退分支均由测试覆盖（不需要真机即可回归格式问题） |
| 运行态 | 本机 Smart App Control 仍拦截未签名 EXE，**未做真机/界面点按验证**；设备探测批量查询与日语/英文界面需在可运行环境与真机上复测 |

---

## 12. 版本号更正为 1.8.0 并重新打包（2026-12-23）

用户说明上一轮的「1.0.8」是笔误，正确版本号应为 **1.8.0**。已全局更正并重新出包：

| 位置 | 现在 |
| --- | --- |
| `JiaHaoToolBox.csproj` | `Version=1.8.0`、`InformationalVersion=1.8.0+V3.7-260814-R56` |
| 程序集 | FileVersion `1.8.0.0`、ProductVersion `1.8.0+V3.7-260814-R56` |
| 关于页 / 徽章 / 无线调试窗口 | `正式版 V1.8.0` + 上游基线 `V3.7-260814-R56`（运行期按语言生成） |
| `setup/JiaHaoToolBox.iss` | `MyAppVersion`、`AppVerName`、`VersionInfoVersion`、快捷方式注释 |
| `setup/setup.wxs` | `Package Version`、`ARPCOMMENTS` |
| `setup/license.rtf`、`tools/build-setup.sh` | 许可页版本串、打包脚本默认版本 |
| 文档 / 预览页 | README、报告、`preview/misans-preview.html` 同步为 1.8.0 |

升级路径也更顺了：1.8.0 > 1.6.1 > 1.0.8，无论之前装的是 1.6.1 还是误标的 1.0.8，MSI 都能直接升级，不会再出现「拒绝降级」。

### 12.1 产物（E:\1\out）

| 产物 | 大小 |
| --- | ---: |
| `JiaHaoToolBox-Setup-1.8.0.exe` | 85.53 MB |
| `JiaHaoToolBox-Setup-1.8.0.msi` | 111.96 MB |
| `JiaHaoToolBox-Portable-1.8.0-win-x64.zip` | 113.54 MB |

旧的 1.0.8 产物已移到 `out\archive-1.0.8\`（1.6.1 的仍在 `out\archive-1.6.1\`）。SHA-256 见 `out\SHA256SUMS.txt` 与 `out\打包说明.txt`。

### 12.2 验证

| 项目 | 结果 |
| --- | --- |
| Debug 全量重建 | 0 error / 370 warning |
| 回归测试 | 61/61 通过 |
| 程序集版本 | FileVersion `1.8.0.0`，ProductVersion `1.8.0+V3.7-260814-R56` |
| MSI | `msiexec /a` 解包 530 文件，ProductVersion 1.8.0 |
| EXE 安装包 | 文件版本 1.8.0，Inno 编译成功（压缩 530 文件） |
| 便携 ZIP | 531 条目，exe / adb / fastboot / fh_loader / MiSans 许可齐全，路径为正斜杠 |
| 残留检查 | 源码与配置中已无 `1.0.8`（仅 `out\archive-1.0.8` 保留旧产物） |
## 13. UI 重写：Prism UI（1.9.0，2027-01-01）

参考同一作者的嘉豪Clash / FlClash（`lib/common/theme_tokens.dart`、`plugins/prism_ui/lib/surface.dart`、`switch.dart`、`.agents/surfaces.md`），按其中 **Apple Liquid Glass** 皮肤重画外壳与重点页面，版本号 1.8.0 → 1.9.0。

### 13.1 改了什么

| 范围 | 文件 | 内容 |
| --- | --- | --- |
| 语义画刷 | `Theme/Glass.Light.xaml`、`Theme/Glass.Dark.xaml` | 保留全部旧键名（避免改 1000+ 处引用），数值换成 Prism 令牌：chrome `#E7E8EE / #17191D`、page `#EFEFF4 / #0E1013`、card `#FBFBFD / #1B1E22`、inset `#E4E6EC / #32363C`；主色 `#007AFF / #4DA3FF`；状态色 `#34C759 / #FF9F0A / #FF3B30`；新增 `GlassChrome/Page/Card/Inset`、`GlassPageColor`、开关、气泡、`GlassStatusSeparator` 等令牌；同时覆盖 HandyControl 的 `PrimaryBrush` 等画刷键 |
| 圆角 | `Theme/Glass.Radius.xaml` | 卡片 24、分组 26、窗口 20、胶囊 999；`GlassRadius3…21` 映射到 Prism `AppCorner` 刻度（4/8/16/20/24/28 附近） |
| 全局控件 | `Theme/Prism.Controls.xaml`（`App.xaml` 索引 5） | 隐式 Button 胶囊、填充式圆角 TextBox、圆角 ToolTip；`PrismTonalButtonStyle`、`PrismPrimaryButtonStyle`、`PrismQuietButtonStyle`、`PrismSwitchStyle`（52×32 轨道 + 24 滑块） |
| 外壳 | `MainWindow.xaml` | 44px 标题栏（主色方标 + 品牌字 + 胶囊悬停窗口按钮）、188px 侧栏、26px 圆角内容窗格；底栏改为窗格内透明 chrome 条 + 版本徽章胶囊 |
| 侧栏 | `MainWindow.xaml`、`MainWindow.xaml.cs`、`MainWindow.Localization.cs` | 移除 `hc:SideMenu`，19 个导航项换成 `RadioButton` 胶囊（`GroupName=MainNav`，`Checked` 事件 → `InvokeNavByName`）；`ClearOtherSideMenuItemsSelection` 参数改为 `RadioButton`；读屏名称随界面语言本地化 |
| 首页 | `HomeView` | 设备状态 hero + 连接类型/A-B 分区胶囊；双列 inset 分组设备信息（保留单击复制）；电池、存储/内存环；快捷重启、快捷工具、设备检测开关组；全部原命名控件与事件保留 |
| 设置/关于 | `ToolSettingsView`、`AboutToolView` | 设置项换 52×32 Prism 开关与主色浅底卡片；关于页大标题、胶囊标签、圆形社交按钮、动态描边 |
| 加载遮罩 | `LoadingOverlay` | 硬编码 `#E5FFFFFF` 改为 `GlassPageColor`，深色下不闪白 |
| 版本 | `JiaHaoToolBox.csproj`、`AppVersionInfo.cs`、`setup/*`、`tools/build-setup.sh` | 1.9.0；上游基线仍为 `V3.7-260814-R56` |

### 13.2 验证记录

- Debug 构建：**0 错误**。
- 真实程序启动（`bin/Debug/net8.0-windows/win-x64/JiaHaoToolBox.exe`）：窗口 1000×800，标题「嘉豪工具箱」，进程响应正常。
- 通过系统 UI Automation 完成：浅/深主题切换、19 个页面逐个导航（ok=19 fail=0）、界面语言切到 English、进程始终存活。
- 像素采样确认两套色板均生效：浅色 chrome `#E7E8EE` / page `#EFEFF4` / card `#FBFBFD`；深色 chrome `#17191D` / page `#0E1013` / card `#1B1E22`。
- 真实窗口截图（PrintWindow 抓取，非 HTML 示意）：`preview/prism-ui/` 下 `home-light.png`、`home-dark.png`、`settings-light.png`、`settings-dark.png`、`about-light.png`、`about-dark.png`、`settings-en-light.png`。
- 说明：本机模型无法读取图片，截图仅经像素采样与 UI Automation 树校验；设计参考是 FlClash 源码中写明的数值（表面层级、52×32 开关、AppCorner 刻度）。

## 14. 对齐嘉豪Clash PC 真实界面的二次重写（1.9.1，2027-01-01）

### 14.1 背景

1.9.0 只借用了 Prism 的配色概念，自己做成了 188px 文字侧栏 + 亮色页面的通用设置风，与嘉豪Clash PC 实际界面差距明显。本版对齐真实界面：

- 参考来源：`嘉豪Clash-PC-screenshots/06-安装后的嘉豪Clash-仪表盘.png`（1264×758 实机截图）逐像素取色/测尺寸；`FlClash/plugins/prism_ui/lib/sidebar.dart`（compact 48 / expanded 220、item 40、gap 4、icon 24、selectedFill onSurface 8%、indicator 3×16 primary）；`FlClash/lib/views/dashboard/dashboard.dart`、`layout.dart`、`status_card.dart`（4 列栅格、gap 22、padding 16/24、行高 176/56/152、卡片圆角 16、StatusCard 圆形主按钮 84–104px）。
- 取到的深色色板：chrome `#1C1D21`、page `#131315`、card `#252628`、block `#2E2F33`、inset `#323235`、主色 `#2F83FF`、成功 `#37AE53`、危险 `#D80027`、文字 `#F5F6FF / #C1C6D7 / #8B90A0`。

### 14.2 改动

| 范围 | 文件 | 内容 |
| --- | --- | --- |
| 色板 | `Theme/Glass.Dark.xaml`、`Theme/Glass.Light.xaml`、`Glass.Radius.xaml` | 深色换成上述实测值；浅色为同语义色阶纸白版本；卡片圆角从 24 改回 16；新增 `GlassSelectedFill`（onSurface 8%）；标题栏改横向微渐变画刷 |
| 外壳 | `MainWindow.xaml`、`MainWindow.xaml.cs` | 移除 188px 文字侧栏与浮动内容窗格；改为 48px 图标轨（可展开 220px）+ 32px 标题栏 + 56px 页头（24px 大标题 + 操作区）+ 内容页。19 个导航项改为单色遮罩图标 + 悬停显示的 `NavLabel`，选中为 8% 填充胶囊 + 3px 主色指示条；`NavToggleButton_Click` 负责展开/收起；`NavItem_Checked` 同时设置页头标题（`PageTitleText`，随语言本地化） |
| 首页 | `HomeView` | 4 列栅格仪表盘：状态 hero（2 列，含 84px 圆形主色刷新按钮）+ 电池 + 存储/内存；52px 快捷重启操作条；四张 1 列卡（快捷工具 / 设备检测 / 选择设备 / 指南）；设备信息卡（3 列×4 行，标签在上）。全部原命名控件、绑定与事件保留 |
| 主题默认 | `GlassSettings.cs` | `Dark` 默认 `true`，与新界面一致 |
| 电池控件 | `HorizontalBattery.xaml` | 旧蓝色 `#4A90E2 / #87CEEB` 换成 `#2F83FF / #7FB0FF` |
| 版本 | 项目与打包脚本、README、报告 | 1.9.1 |

### 14.3 验证

- Debug 构建 0 错误；实际启动进程存活、窗口 1000×800。
- 真实窗口像素采样：`(10,10)=#1C1D21`、`(60,300)=#131315`、`(300,120)=#252628`、`(980,780)=#131315`，与参考截图一致；展开导航后 `(60,300)` 变为 `#1C1D21`（轨道宽 220）。
- UI Automation：19 个页面逐个导航 `ok=19 fail=0`；`NavToggleButton` 展开/收起正常；浅/深切换正常；中文→English 时页头标题与导航读屏名同步（`Files` / `Home`），切回中文恢复 `主页`。
- 截图：`preview/prism-ui/home-dark.png`、`home-dark-expanded.png`、`home-light.png`、`home-dark-en.png`、`settings-dark.png`、`settings-light.png`、`about-dark.png`、`about-light.png`。

### 14.4 追加：Liquid Glass 材质与按钮重做（同属 1.9.1）

在 1.9.1 基础上补上真正的玻璃质感（此前只是纯色卡片）：

- **极光底**：`AuroraLayer`（根 Grid 最底层，Canvas 内 4 个 `RadialGradientBrush` 柔光团）；`MainWindow.GlassTheme.cs` 新增 `StartAuroraDrift`，按「背景光斑漂移与视差」开关让四团光缓慢漂移（实测两次抓帧的采样颜色有变化，动画已生效）。
- **玻璃卡片**：`GlassCard/GlassSurface` 改为半透明斜向渐变（左上 `#26FFFFFF` → 右下 `#0AFFFFFF`），`GlassSurfaceBorder` 改为迎光渐变描边（`#59FFFFFF → #12FFFFFF → #2EFFFFFF`），`GlassShadow` 加大为柔和投影；`HomeCardStyle` 与全局 `GlassCardStyle` 一并生效（设置、关于与其他页面卡片同步玻璃化）。
- **玻璃按钮**：`Theme/Prism.Controls.xaml` 重写。默认/次按钮/页头安静按钮 = 半透明玻璃胶囊 + 高光层 `GlassButtonSheen`（顶部亮、底部反光）+ 迎光描边，悬停切换为带主色倾向的 `GlassButtonGlassHover`；主按钮 = 蓝渐变 `GlassPrimaryGradient` + `GlassGlow` 蓝色光晕；`GlassButtonPrimary` 旧键直接改成蓝渐变，使 70 处引用它的按钮一起玻璃化。首页 84px 圆形刷新按钮改为径向高光 + 光晕。
- **标题栏 / 侧栏**：`GlassTitleBar`、`GlassNav` 改为带透明度的渐变/半透明（`#E6/#D9`），极光可透出侧栏与标题栏。
- **浅色主题**：高透白玻璃卡片（`#E6FFFFFF → #B3FFFFFF`）+ 白色迎光描边 + 蓝渐变按钮 + 更淡的极光；默认主题为深色（`GlassSettings.Dark = true`）。

验证与截图：真实窗口抓帧体积由纯色版的约 70 KB 升至 200–420 KB（渐变/光晕/半透明生效）；像素采样显示极光透过玻璃（如深色首页 `(300,120)=#293E60`、`(500,740)=#203B41`，浅色 `(300,120)=#EFF1F6`、`(500,150)=#FEFEFE`），两次抓帧颜色略有差异（极光漂移）。`preview/prism-ui/` 下 8 张截图（`home-dark.png`、`home-light.png`、`home-dark-expanded.png`、`home-dark-en.png`、`settings-dark.png`、`settings-light.png`、`about-dark.png`、`about-light.png`）已更新为玻璃版。

### 14.5 修复：按钮/开关被渲染成菱形（1.9.1 同版修复）

- 现象：部分按钮、标签与开关呈两头尖的菱形，而不是药丸/圆形。
- 原因：胶囊圆角用了 `GlassPillRadius = 999`。WPF 的 `Border` 不会把超大 `CornerRadius` 截断到半高，圆角圆弧在控件两端相交，把 34–36px 高的按钮拉成了透镜/菱形。
- 修复：按控件高度精确取半径 —— 通用玻璃按钮 34 高 → 圆角 17；主按钮 → 18（同为 34 高时按 17 模板）；徽章 28 高 → 14；首页小胶囊 22 高 → 11；页头连接状态与公告胶囊 26 高 → 13；圆形刷新按钮 84 → 42；开关轨道 32 → 16、滑块 24 → 12；关于页社交按钮 38 → 19；旧 `GlassPillRadius` 降为 16 且不再用于大尺寸形状。
- 验证：重抓窗口图像后对快捷重启按钮做像素放大，顶部为宽平边、两端为对称圆角（正常药丸）；主题按钮 34×34 呈正圆；开关轨道呈标准胶囊。
## 15. 应用内检查更新 + Prism 风格安装程序（1.9.2，2027-01-01）

### 15.1 应用内更新（对照嘉豪Clash 的 UpdateAction）

| 范围 | 文件 | 说明 |
| --- | --- | --- |
| 更新服务 | `Platform/UpdateService.cs`（新） | `CheckAsync` 请求 GitHub `releases/latest`，`IsNewer` 做语义化比较，定位 `JiaHaoToolBox-Setup-<版本>.exe` 资产；`DownloadInstallerAsync` 流式下载 + 0–100 进度回调 + 对照 `SHA256SUMS.txt` 校验；`LaunchInstaller` 带 `/SILENT /SUPPRESSMSGBOXES /NORESTART /SP- /updatefrom=<pid>` 启动并退出本程序 |
| 更新弹窗 | `UpdateWindow.xaml`、`UpdateWindow.xaml.cs`（新） | Prism 玻璃卡片窗口：检查中 / 发现新版本（版本号 + Release 说明）/ 已是最新 / 下载中（进度条 + 百分比 + 取消）/ 更新已就绪 / 失败；260–460px 居中于主窗口 |
| 入口接线 | `MainWindow.Updates.cs`（新）、`MainWindow.xaml`、`MainWindow.xaml.cs` | 设置页新增「检查更新」卡片（`CheckUpdateButton`）与「自动检查更新」开关（`AutoCheckUpdateToggle`）；页头新增 `UpdateAvailablePill` 药丸；启动时 `StartAutoUpdateCheck` 在后台检查（`update.auto`，默认开） |
| 偏好 | `GlassSettings.cs` | 新增 `AutoCheckUpdate = true`，读写 `update.auto` |
| 本地化 | `MainWindow.Localization.cs` | 中 / 英 / 日 各 26 条更新流程文案；`LocalizeUiText` 改为 `internal` 供弹窗复用；`RefreshPageTitleText` 保持页头标题 |
| 设置页同步 | `MainWindow.InterfaceSettings.cs` | `SyncInterfaceSettingToggles` 回灌 `AutoCheckUpdateToggle` |

验证：

- 版本比较：`IsNewer("1.10.0","1.9.2")=True`、`IsNewer("1.9.1","1.9.2")=False`、`IsNewer("1.9.2","1.9.1")=True`。
- 真实检查：当前 1.9.2 对最新 Release v1.9.1 → `HasUpdate=False`；手动「检查更新」弹出窗口（Windows 枚举到 `[检查更新]` 可见窗口，约 3 秒后自动关闭），截图 `preview/prism-ui/update-dialog.png`。
- 真实下载：用 1.9.1 资产构造更新结果调用 `DownloadInstallerAsync` 下载 85.6 MB 安装包，SHA-256 = `06617c8b…74cb0e` 与清单一致。
- 自动检查在启动后空闲时执行，不弹窗；发现更新才显示页头药丸并在日志写入提示。

### 15.2 Prism 风格安装程序

- 架构与嘉豪Clash PC 安装器一致：`out/JiaHaoToolBox-Setup-1.9.2.exe` = 原生 Win32 外壳（`installer/main.c`，gcc 16.2 静态编出约 130 KB）+ 追加的 Inno 静默核心；尾部 `[8 字节 payload 长度 LE]["JTBINNER"]`。外壳启动时读自身尾部解出核心到 `%TEMP%`，以 `/VERYSILENT /SUPPRESSMSGBOXES /NORESTART /SP- /LOG=… /DIR=<用户选择> [/updatefrom=<pid>]` 运行并等待结束。
- 界面（自绘 GDI，配色取自嘉豪Clash PC）：欢迎页（品牌方标、检测已安装 → 「升级安装」/全新 → 「开始安装」、安装位置编辑框 + 原生 `IFileOpenDialog` 浏览）、安装中（跑马灯进度条）、完成（「立即启动」/「完成」）、失败（「打开日志」/「关闭」）。
- 修复升级被 adb 卡住的问题：安装脚本 `CloseApplications=no`，`CurStepChanged(ssInstall)` 先等待 `/updatefrom=` 指定的旧进程退出，再执行 `KillInstalledProcesses`（通过 `Win32_Process` 只结束 `{app}` 目录下的进程，含随包 `adb.exe`/`fastboot.exe`）。外壳以核心退出码 0/3010 + 安装目录主程序存在判定成功。
- 验证：
  - 全新安装：外壳 560×372，完成安装 536 个文件到 `%LOCALAPPDATA%\Programs\JiaHaoToolBox`，装好的 `JiaHaoToolBox.exe` ProductVersion `1.9.2+V3.7-260814-R56`，实际启动显示「正式版 V1.9.2」。
  - 升级安装（安装目录内 `adb.exe` 正在运行）：安装成功到达完成页、核心退出码 0；「完成」按钮关闭窗口。
  - 真实窗口截图：`preview/prism-ui/setup-welcome.png`、`setup-installing.png`、`setup-done.png`。
- 工具链：外壳用 `.tooling/w64devkit/w64devkit/bin/{gcc,windres}.exe` 编译（`windres app.rc` + 清单/图标资源）；核心用 Inno Setup 6.7.4 的 `ISCC.exe` 以 `/DMyOutName=JiaHaoToolBox-Core` 生成；`tools/build-prism-setup.ps1` 完成编译 + 追加组装；`tools/build-setup.sh` 已同步为「核心 → 组装外壳」并修正 `$eersion.msi` 拼写。

## 16. 安装器改用 WPF（与主程序同一套 Prism 前端代码），1.9.3

### 16.1 背景

1.9.2 的安装器是原生 Win32 GDI 手绘外壳，虽然功能正常，但界面与嘉豪Clash PC 的 Prism 安装器差距很大（平面深色、无玻璃、无卡片、无字体层级）。按要求改为复用工具箱自己的 WPF 前端代码来写安装器，并按嘉豪Clash 安装器（`windows/packaging/jiahao/installer_main.dart`）的真实布局复刻。

### 16.2 改动

- 新增 `installer_wpf/`（净 8.0 WPF，单文件自包含，约 93.6 MB）：
  - `App.xaml(.cs)`：合并 `Theme/Glass.Radius.xaml`、`Glass.Dark.xaml`、`Prism.Controls.xaml`，`AppFontFamily` 指向内嵌的 MiSans（与主程序相同 4 个 OTF）；`/SILENT` 时走静默安装并退出。
  - `MainWindow.xaml(.cs)`：1000×680 无边框圆角窗口；48px 标题栏（24px 图标 + 标题 + 版本胶囊 + 最小化/关闭）；极光底（`GlassAurora1/2/4` 椭圆 → 蓝/紫/橙柔光）；欢迎页左 288px Hero（128px 圆角图标带主色投影、34px 标题、Windows 桌面版/版本胶囊、两段简介、三枚功能胶囊、底部小字），右栏「开始安装」28px 标题 + 玻璃「安装位置」卡片（路径输入框 + 50px 玻璃「浏览…」按钮，WPF `OpenFolderDialog`；校验/错误提示/恢复默认路径）+ 玻璃「安装选项」卡片（Prism 复选框「创建桌面快捷方式」，整行可点）+ 声明 + 「取消」/「开始安装」主色渐变胶囊按钮；安装中页（96px 图标、状态文字 1.5s 轮换、6px 跑马灯、权限说明）；完成页（86px 绿色对勾、安装位置卡片、「启动嘉豪工具箱」复选框、「打开安装位置」「完成」）；失败页（红色图标、错误信息、「重试」「打开日志」「关闭」）。
  - `InstallerCore.cs`：从自身尾部读 `[u64 长度 LE]["JTBINNER"]` 解出 Inno 核心到 `%TEMP%`；以 `/VERYSILENT /SUPPRESSMSGBOXES /NORESTART /SP- /LOG=… /DIR=<路径> [/TASKS=desktopicon] [/updatefrom=<pid>]` 运行并等待；按核心退出码 0/3010 + 主程序存在判成功；读 Inno 卸载注册表项 `{7F3D1C94-2B6E-4A58-9C07-D5E8A1F4B620}_is1` 的 `InstallLocation` / `DisplayVersion` 做已装检测与「升级安装/重新安装/覆盖升级」标签。
  - `Theme/*`：与主程序相同的 4 份主题字典（拷贝）。
- Inno 核心 `setup/JiaHaoToolBox.iss`：`[Tasks] desktopicon` 改为 `Flags: unchecked`，由安装器按复选框传 `/TASKS=desktopicon`；沿用 `CloseApplications=no` + `KillInstalledProcesses` + `/updatefrom` 等待。
- `tools/build-prism-setup.ps1` 改为：`dotnet publish installer_wpf`（单文件压缩）→ 把 `out/JiaHaoToolBox-Core.exe` 追加到发布 exe 末尾；`tools/build-setup.sh` 已同步调用。
- 版本 1.9.3（csproj / InformationalVersion / 安装核心 / WPF 安装器 / setup.wxs / iss / build-setup.sh / README 全部同步）。旧 `installer/`（Win32 外壳）已从仓库移除。

### 16.3 验证

- 真实运行：`out/JiaHaoToolBox-Setup-1.9.3.exe` 启动出 1000×680 WPF 窗口；检测到已安装 1.9.2 → 标题显示「升级安装」/标签「覆盖升级」/「检测到已安装版本 v1.9.2，继续安装将覆盖原文件并保留配置。」；点击「升级安装」→ 安装中页（状态轮换 + 跑马灯）→ 约 14 秒完成 → 完成页显示安装路径；点「完成」自动启动装好的 `JiaHaoToolBox.exe` 并关闭安装器；启动的 app 徽章显示「正式版 V1.9.3」。
- 静默升级：`JiaHaoToolBox-Setup-1.9.3.exe /SILENT /SUPPRESSMSGBOXES /NORESTART /SP- /updatefrom=999999` 无窗口运行，退出码 0。
- 截图（真实窗口）：`preview/prism-ui/setup-welcome.png`、`setup-installing.png`、`setup-done.png`（1000×680）。
- 安装包体积：WPF 安装器单文件 93.6 MB + Inno 核心 85.5 MB ≈ 179 MB。

## 17. 2.0.0：「版本与更新」卡片 + 2026-12-31 上游同步

### 17.1 工具设置页「检测更新」

- 「工具设置」页新增「版本与更新」卡片：`UpdateStatusText`（默认显示「当前版本 V2.0.0」）、主色按钮「检测更新」（`CheckUpdateButton`）、「自动检查更新」开关（`AutoCheckUpdateToggle`）与 `UpdateHintText` 状态提示。原「偏好保存在哪里」卡片（`SettingsPathText` + 「恢复默认」）移到其后。
- 新增三语文案：`检测更新`（Check for Updates / アップデートを確認）、`版本与更新`（Version & Updates / バージョンと更新）、`当前版本 V`（Current version V / 現在のバージョン V）。
- 版本统一升至 **2.0.0**：`JiaHaoToolBox.csproj`（`Version` / `InformationalVersion`）、`Platform/AppVersionInfo.cs`、`setup/JiaHaoToolBox.iss`、`setup/setup.wxs`、`tools/build-setup.sh`、`tools/build-prism-setup.ps1`、`installer_wpf/JiaHaoToolBox.Setup.csproj`、`installer_wpf/InstallerCore.cs`、`installer_wpf/MainWindow.xaml`、`README.md`；徽章在运行期显示「正式版 V2.0.0」。
- 更新功能沿用 1.9.2：查询 GitHub Releases `latest`、语义化版本比较、下载并校验 SHA-256、启动安装器 `/SILENT ... /updatefrom=<pid>`。启动时后台自动检查（可关闭）。
- 按用户要求，本机已安装的 **1.9.3 未被覆盖**，留作「设置 → 检测更新 → 升级到 2.0.0」的实机测试。

### 17.2 上游同步（Smart-Paocai/VioletToolBox，2026-12-31）

- 上游区间：`3ad0c317`（2026-11-11，上次同步基线）→ `505746f1`（2026-12-31），共 **16 个提交、27 个文件**。
- 采纳入库：
  - `7383381c`：adb/fastboot 路径探测支持 winget 安装与展开 PATH —— 把 winget `Packages\*\platform-tools` 目录扫描补进本分支已重写的 `GetToolPath`，PATH 探测沿用 `ExecutableLocator.ResolveToolPath`。
  - `bd8f8a95` + PR #20：新增 `JiaHaoToolBox/AdbDeviceList.cs`，首页用 `AdbDeviceList.Parse` 区分 `device` / `recovery`，Recovery 状态连接类型显示 "Recovery"；保留本分支「一次组合 adb shell 取 getprop + boot_id」的合并探测（9 个并发 adb 进程 → 1 次），并采用上游更稳健的序列号选择逻辑。
  - `14a13869`、`d1880e03`、`28c0c526`：新增多语言 `scripts/assets/CMD.bat`（UTF-8 + `chcp 65001`，支持 zh/en/ja），`CmdButton_Click` 通过 `VIOLET_LANG` 传入当前 UI 语言；发布包缺 CMD.bat 时自动降级为系统 cmd 并把 adb 所在目录加入 PATH。`JiaHaoToolBox.csproj` 增加 `..\scripts\assets\CMD.bat` → `platform-tools\CMD.bat` 的 Content 复制项，构建 / 发布 / 安装包自动携带。
  - `74d127fa`、`63825fa3`、`04b73908`、`4f5b442d`、`1de4c24a`、`49eca5c7` 等：`LocalizeUiText` 升级为模板式（`{0}` 占位符 + 非 CJK 片段泛化 + `检测失败:` 前缀）、大量运行时日志/对话框/状态文案接入本地化，英/日字典分别扩充到约 745 / 885 条；合入 `MainWindow.EdlFlash.cs`、`oujiaflash.cs`、`MainWindow.Payload.cs`、`MainWindow.ColorOSAssistant.cs`、`MainWindow.HiddenEnvironment.cs`、`MainWindow.OnePlusAutoRoot.cs`、`RomDownload.cs` 等对应改动。
  - `83edf1dd`：新增 `scripts/setup-dev-deps.ps1`（按本仓库目录命名适配）与 `tests/AdbDeviceChecks.ps1`。
- **未采用**：`4a637b25` / PR #21 的 `.NET 11` 迁移；本分支继续保持 `net8.0-windows`。
- 三方合并（`git merge-file`，三份统一换行后合并）冲突：
  - `MainWindow.Localization.cs` 2 处：上游与本分支都在英/日字典末尾追加——结果为「上游新增 + 本分支更新流程文案」，删除重复的 `检测失败` / `下载失败`（英文）及 `下载失败`（日文）键，保留 `Rom获取` 为上游既有条目。
  - `MainWindow.xaml.cs` 8 处：① 设备探测（保留上游 Recovery 识别 + 本分支 `GetDevicePropProbeAsync`，删除上游残留的旧并行探测）；②–⑤ 工具路径缓存（保留本分支 `_resolvedToolPaths` + `ExecutableLocator` 全函数，并加入 winget 目录）；⑥ 上游修改的 Bilibili / 酷安 / GitHub 按钮函数（本分支已删除对应旧入口，不恢复）；⑦⑧ 指南链接（保留本分支位于他处的 `OpenUpstreamDoc` 版本）。
- 无冲突合入：`MainWindow.xaml`（仅上游 1 行改动）、`MainWindow.ColorOSAssistant.cs`、`MainWindow.EdlFlash.cs`、`MainWindow.HiddenEnvironment.cs`、`MainWindow.OnePlusAutoRoot.cs`、`MainWindow.Payload.cs`、`MainWindow.VioletDownload.cs`、`RomDownload.cs`、`oujiaflash.cs`。

### 17.3 验证

- `tests/AdbDeviceChecks.ps1`：recovery 单设备、混合状态设备、offline/unauthorized/sideload 等非法状态、畸形行全部通过（`ADB device checks passed`）。
- `dotnet build -c Debug`：0 错误；`dotnet publish -c Release -r win-x64 --self-contained true -o publish`：成功，`JiaHaoToolBox.exe` 的 `ProductVersion = 2.0.0+V3.7-260814-R56`。
- 运行 `publish\JiaHaoToolBox.exe`：首页徽章「正式版 V2.0.0」；UIA 选中 `ToolSettingsButton` 后，工具设置页存在「版本与更新」「检测更新」「当前版本 V2.0.0」（`UpdateStatusText`）。
- `publish\platform-tools\CMD.bat` 存在（9009 字节）；Portable zip 共 535 个文件，内含 `platform-tools/CMD.bat`。
- 本机 `%LOCALAPPDATA%\Programs\JiaHaoToolBox` 仍为 **1.9.3+V3.7-260814-R56**，未被本次打包覆盖。
- 2.0.0 产物与校验值：
  - `JiaHaoToolBox-Setup-2.0.0.exe`：187,841,103 字节（179.14 MB），SHA-256 `8837f90666f2e6b9007c39631297bf2e96b918c325a175558efa1deecfe33b31`
  - `JiaHaoToolBox-Setup-2.0.0.msi`：117,443,366 字节（112.00 MB），SHA-256 `88fe31fdc44bc562cebc3d517eb39bf046d06178f737ce3e4a9165339be79d56`
  - `JiaHaoToolBox-Portable-2.0.0-win-x64.zip`：119,085,961 字节（113.57 MB），SHA-256 `7b8a7e30976dc7af1ac88ca80c14836c6394c7583fb9716cdc2410913f187762`
- 打包环境备注：临时目录中的 .NET SDK 与 WiX 运行时文件被系统清理后，把 WiX 5.0.2 复制到 `E:\1\.tooling\wix-5.0.2`，补上 `wix.runtimeconfig.json` 与 `wixnative.exe`，用 `C:\Program Files\dotnet\dotnet.exe` 运行 `wix.dll` 完成 MSI 构建（不改变仓库构建脚本）。

## 18. 2.0.1：下载进度条过小的修复（2027-01-02）

### 18.1 问题

用户反馈「为什么进度条这么小？」。排查确认：

- `UpdateWindow.xaml` 里下载进度 `ProgressBar` 只有 `Height="6"`，且使用 WPF 默认模板（细线 + 系统样式），在深色玻璃弹窗上几乎看不见；百分比仅为 12px 的 `下载中 0%` 小字。
- 安装器 `installer_wpf/MainWindow.xaml` 的安装中跑马灯也是 `Height="6"`。
- 另外 `UpdateWindow` 从未在关闭时取消订阅静态事件 `UpdateService.DownloadProgressChanged`，重复打开会叠加处理。

### 18.2 改动

- `JiaHaoToolBox/UpdateWindow.xaml`（460×330 → 520×430）：
  - 新增 `UpdateProgressBarStyle`：14px 圆角轨道 + 主色蓝渐变（`#2F83FF → #66BCFF`）指示条，留白 `GlassAccentSoft` 轨道；
  - 新增 `ProgressPanel` 进度卡片（`GlassInset` 圆角 14 容器）：左侧 30px 大号百分比 `ProgressPercentText`，右侧 `ProgressText` 显示「已下载 / 总大小」，下方 14px 进度条；
  - 说明文字放入 `ScrollViewer`，长 Release 说明不再撑破窗口；
  - 标题 22px，按钮 38px 高。
- `JiaHaoToolBox/Platform/UpdateService.cs`：`DownloadProgressChanged` 由 `Action<int>` 改为 `Action<int, long, long>`（百分比、已下载字节、总字节）。
- `JiaHaoToolBox/UpdateWindow.xaml.cs`：接收新参数，`FormatBytes` 格式化 MB/GB；`OnClosed` 取消下载并解除事件订阅；下载开始时重置百分比与总大小。
- `installer_wpf/MainWindow.xaml` / `.xaml.cs`：安装中跑马灯进度条 6px → 12px，滑块宽 130 → 150，起点 `-130` → `-160`。
- 版本 2.0.1：`JiaHaoToolBox.csproj`、`Platform/AppVersionInfo.cs`（兜底与 `UpstreamSyncedOn` = 2026-12-31）、`MainWindow.xaml`、`setup/JiaHaoToolBox.iss`、`setup/setup.wxs`、`tools/build-setup.sh`、`tools/build-prism-setup.ps1`、`installer_wpf/JiaHaoToolBox.Setup.csproj`、`installer_wpf/InstallerCore.cs`、`installer_wpf/MainWindow.xaml`；README 同步。

### 18.3 验证与产物

- Debug 构建 0 错误；`publish` 为 2.0.1，`JiaHaoToolBox.exe` 的 `ProductVersion = 2.0.1+V3.7-260814-R56`。
- 运行 `publish\JiaHaoToolBox.exe`：徽章「正式版 V2.0.1」，工具设置页显示「当前版本 V2.0.1」；`检测更新` 可正常弹出更新窗口（当时 GitHub 最新仍为 2.0.0，因此显示「当前已是最新版本。」）。
- 2.0.1 安装器：使用 `E:\1\.tooling\innosetup\ISCC.exe` 生成核心（85.56 MB），WPF 单文件 + 核心 = 179.14 MB；MSI 112.00 MB；Portable zip 113.57 MB；均含 `platform-tools/CMD.bat`。
- 发布后的验证过程中，本机已安装的 1.9.3 曾因测试弹窗上的「立即更新 / 立即安装」被触发而被覆盖安装为 2.0.1；发现后立即用 `out/JiaHaoToolBox-Setup-1.9.3.exe /SILENT /SUPPRESSMSGBOXES /NORESTART /SP-` 静默恢复为 1.9.3。最终状态：已安装版本 1.9.3，卸载项 DisplayVersion=1.9.3，未在 2.0.1 上保留安装。
- 可控复测：仅通过 UIA 触发「检测更新」后，弹窗停在「发现新版本 V2.0.1 / 立即更新」超过 10 秒，不自动下载；确认应用不会自动下载或安装。主动点击「立即更新」后，UIA 读到「正在下载更新 / 准备下载… / 0% / 0.0 MB / 179.1 MB」，在 4% 时截得进度卡片画面 `preview/prism-ui/update-progress-2.0.1.png`（520×430），随后立即终止测试进程（下载停在 11.4 MB，临时目录已清理）。恢复后的 1.9.3 启动约 2 秒自动显示「有新版本 V2.0.1」，版本保持不变。
- 构建环境：C 盘临时目录中的 .NET SDK 被系统清理后，重新下载 .NET SDK 8.0.404 到 `E:\1\.tooling\dotnet-sdk-8.0.404`，NuGet 缓存位于 `E:\1\.tooling\dotnet-home`；Inno Setup 位于 `E:\1\.tooling\innosetup`；WiX 5.0.2 位于 `E:\1\.tooling\wix-5.0.2`（由 `C:\Program Files\dotnet\dotnet.exe` 加载 `wix.dll`）。
- 2.0.1 三份产物 SHA-256：
  - `JiaHaoToolBox-Setup-2.0.1.exe`：`20731cef186cb7110bbe810773ae7ba60b2302c11e13eff41cd3b29968b47f7d`
  - `JiaHaoToolBox-Setup-2.0.1.msi`：`6a62ea3557e172deaea08a23d228cbf4ba00c7a6db202bdc5641dcdbef7c5507`
  - `JiaHaoToolBox-Portable-2.0.1-win-x64.zip`：`4cde120e8239504a94b0225d2c12fe68bdad13938136613e0e013765c0b09f84`

## 19. 版本 2.1.0（2027-01-02）

### 19.1 改动

- 按用户要求将版本号由 2.0.1 升级为 **2.1.0**，代码内容继承 2.0.1（含更新弹窗进度卡片、可滚动说明、安装器 12px 跑马灯、关闭解绑下载事件等修复）。
- 更新版本引用的文件：
  - `JiaHaoToolBox/JiaHaoToolBox.csproj`（`Version=2.1.0`、`InformationalVersion=2.1.0+V3.7-260814-R56`）
  - `JiaHaoToolBox/Platform/AppVersionInfo.cs`（兜底版本 `2.1.0`）
  - `JiaHaoToolBox/MainWindow.xaml`（`UpdateStatusText` 默认文案「当前版本 V2.1.0」）
  - `JiaHaoToolBox/Platform/UpdateService.cs`（注释示例版本）
  - `setup/JiaHaoToolBox.iss`、`setup/setup.wxs`
  - `tools/build-setup.sh`、`tools/build-prism-setup.ps1`
  - `installer_wpf/JiaHaoToolBox.Setup.csproj`、`installer_wpf/InstallerCore.cs`、`installer_wpf/MainWindow.xaml`
  - `README.md`（当前版本、安装器版本、打包产物名等）
- 新增 `release-notes-2.1.0.md`（雷军语气发布说明），README 发布说明入口同步；`release-notes-2.0.1.md`、`release-notes-2.0.0.md` 保留为历史记录。

### 19.2 验证与产物

- `dotnet publish -c Release -r win-x64 --self-contained true -o publish`：成功，`JiaHaoToolBox.exe` 的 `ProductVersion = 2.1.0+V3.7-260814-R56`；`publish/platform-tools/CMD.bat` 存在。
- 运行 `publish\JiaHaoToolBox.exe`：首页徽章显示「正式版 V2.1.0」。
- 启动 `out\JiaHaoToolBox-Setup-2.1.0.exe`（只读检查后立即关闭，未点安装）：标题「嘉豪工具箱 安装程序 2.1.0」，版本胶囊 `v2.1.0`；检测到本机已安装 1.9.3，显示「升级安装 / 覆盖升级」与「检测到已安装版本 v1.9.3，继续安装将覆盖原文件并保留配置。」。
- 本机 `%LOCALAPPDATA%\Programs\JiaHaoToolBox` 保持 **1.9.3+V3.7-260814-R56**，未被本次验证覆盖。
- 2.1.0 产物（538 个文件打进便携版）：
  - `JiaHaoToolBox-Setup-2.1.0.exe`：187,845,545 字节（179.14 MB），SHA-256 `a70668b452c8a3321c1ec7f695626b2d0f385bdd07063f592dcec34710f35d05`
  - `JiaHaoToolBox-Setup-2.1.0.msi`：117,439,655 字节（112.00 MB），SHA-256 `e886d0fe2c75ff49337d0df41d09a77635abdb529843d9bd3a229afe62e8ca77`
  - `JiaHaoToolBox-Portable-2.1.0-win-x64.zip`：119,086,868 字节（113.57 MB），SHA-256 `52a89c18c071adbb6913952d2541e192932f89daaa90a1f26af772eb58f42bf2`
- GitHub：`violet` 分支提交并打 tag `v2.1.0`，Release `v2.1.0` 设为 latest，上传三份产物与 `SHA256SUMS.txt`。
