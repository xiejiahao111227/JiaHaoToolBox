# 嘉豪工具箱（JiaHaoToolBox）

一款面向 Android 设备的 ADB / Fastboot 刷机与设备管理工具箱。

**本项目是基于开源项目 [紫罗兰工具箱 / VioletToolBox](https://github.com/Smart-Paocai/VioletToolBox)（GPL-3.0，原作者 泡菜 / Smart-Paocai）修改而来的衍生版本。**

## 发布说明

- [2.1.0 发布说明（2027-01-02）](release-notes-2.1.0.md)：进度卡片与 2.1.0 正式版
- [2.0.1 发布说明（2027-01-02）](release-notes-2.0.1.md)：更新弹窗下载进度条过小的修复
- [2.0.0 发布说明（2027-01-01）](release-notes-2.0.0.md)：工具设置「检测更新」与上游 2026-12-31 同步

## 与上游的差异

本仓库不是一次简单改名。相对上游的具体修改如下：

| 项目 | 说明 |
| --- | --- |
| 品牌与产物 | 解决方案、工程、`AssemblyName` / `Product` / `Title` 全部改为 `JiaHaoToolBox`，产物为 `JiaHaoToolBox.exe`；子项目 `violet_payload` 改为 `jiahao_payload` |
| 应用数据目录 | 应用数据与日志前缀由 `VioletTool` 改为 `JiaHaoTool`，避免与原版共用同一目录互相覆盖状态 |
| 图标 | 移除上游 logo 美术资源，改为脚本生成的原创图标（`tools/make-icon.ps1` → `JiaHaoToolBox.ico`）。功能图标丢失的根因是 `images/` 下 63 个 SVG 用中文文件名，`SvgViewbox` 的相对 URI 在打包后解析不到：已全部改成 ASCII 名（对照表见 `tools/icon-rename-map.txt`），并补制 8 个上游缺失的图标（android / backup / baseband / cloud-download / douyin / flash-mem / snapdragon / telegram），XAML 引用同步更新 |
| 公告拉取 | 关闭。原实现从上游 `violettool.top/notice.json` 拉取公告并以本工具名义展示，分支不应冒名转发；接口保留，填入自建地址即可恢复（`MainWindow.BroadcastNotice.cs`），本地可用 `notice.json` 提供自己的公告 |
| 启动计数上报 | 移除。原实现每次启动向 `violettool.top/web-api/open-count/increment` POST 一次，会污染原作者的统计数据 |
| 关于页面 | 重写为来源归属 + 许可证说明；上游作者头像、收款码与 B 站 / 抖音 / Telegram 入口全部保留，但逐项标注"属于上游原作者，本修改版与其无隶属或背书关系"，并保留上游代码贡献者鸣谢与开源项目列表 |
| 上游多语 README | 删除 `docs/` 下六份翻译文档，其内容描述上游完整版功能集，与本仓库实际状态不符 |
| 版本号 | 徽章为 `正式版 V2.1.0`，其下是同步到的上游代码基线 `V3.7-260814-R56`；程序集 `Version=2.1.0`、`InformationalVersion=2.1.0+V3.7-260814-R56`。无线调试窗口（`Window1`）的标题版本串同步 |
| 界面风格 | 1.9.1 起按嘉豪Clash / FlClash PC 的真实 Prism UI 重写：48px 图标导航轨（可展开 220px）、32px 标题栏、`#131315` 页面 / `#252628` 卡片 / `#2F83FF` 主色、4 列仪表盘首页，并补齐全局控件样式，详见「界面重写：Prism UI」 |
| 版本号徽章点击 | 原实现点击徽章打开上游 QQ 群分享页（`JoinQQGroupButton_Click`），已改为跳转本工具「关于」页（`VersionBadgeButton_Click`），控件更名为 `VersionBadgeButton`，`oujiaflash.cs` 刷写日志里的版本取值同步改名。本仓库不再有任何指向上游 QQ 群的入口 |
| 侧边栏导航 | 1.9.1 起改为 Prism `NavigationSidebar` 的复刻：48px 图标轨（22px 单色图标遮罩、34px 行高、选中 = onSurface 8% 填充 + 左侧 3×16 主色指示条），顶部按钮展开到 220px 显示文字；19 个 `RadioButton` 项（`GroupName="MainNav"`）的 `Checked` 仍统一走 `InvokeNavByName`，读屏名称与页头大标题随界面语言本地化 |
| 安装包 | 新增 WiX MSI 与 Inno Setup EXE 两套每用户安装包，见「打包」 |
| 启动耗时 | 图标改为构建期预转换的矢量资源，并去掉启动遮罩里的人为等待，冷启动约 4.1 秒降到 1.5 秒，见「图标与启动性能」 |
| 界面字体 | 全局 UI 字体改为小米 **MiSans**（原样内嵌官方 Regular / Medium / Semibold / Bold 四个 OTF 字样）；图标字体与等宽日志字体保留原样，详见「界面字体（MiSans）」 |

## 功能范围

上游约 110 项功能在本仓库中全部保留代码并开放入口，侧边栏共 19 个页面：

- **主页** — 设备状态识别、重启到 Fastboot / Recovery、槽位切换、无线调试
- **投屏** — scrcpy 投屏、电源键 / 息屏 / 亮屏、自定义分辨率
- **基本刷入** — `boot` / `init_boot` 等镜像刷入、解锁与回锁、设备格式化、FRP 擦除
- **可视刷写** — ADB 与 Fastboot 下读取分区表，分区可视化读 / 写 / 擦，GPT 回读与刷写，手敲 Fastboot 命令
- **欧加线刷** — 欧加机型线刷包解包与刷入
- **EDL 刷写** — 9008 分区读写，分区全选、分区搜索、设备管理器入口
- **降级助手** — ColorOS 降级流程辅助
- **模块专区** — 隐藏环境 / 模块管理
- **断点续传** — aria2c 断点续传下载
- **文件传输** — 设备与电脑间文件推拉
- **脱机修补** — Magisk 脱机修补（含保留 AVB2.0/dm-verity、安装到 Recovery、自动识别 KMI、自动刷入并安装 APK 等高级选项）
- **应用管理** — 应用列表、冻结 / 解冻、APK 提取与卸载
- **安卓通用** — 通用安卓工具集
- **Payload** — `payload.bin` 解包
- **备份助手** — 分区与数据备份
- **下载专区** — 磁贴式资源目录，含常用驱动直链（安卓通用 / MTK / 高通 / LibUSB / OPPO）
- **Rom专区** — 镜像下载、Rom 获取（含 C16 动态解析开关）、联想查包
- **关于**

> 这些模块靠 `FindName` 与编译期字段被大量引用，直接从 XAML 删除节点会导致 CS0103 编译错误。1.9.1 重写外壳时保留了全部页面 `x:Name`、事件处理器与命名控件（导航项名称不变，类型由 `SideMenuItem` 换成 `RadioButton`），只改外观与页面切换的接线。

### 界面重写：Prism UI（1.9.1）

参考项目是同一作者的 **嘉豪Clash / FlClash**，取其 `plugins/prism_ui` 皮肤与 `.agents/surfaces.md` 的表面规范。1.9.0 只换了一套自定义配色；1.9.1 按 **嘉豪Clash PC 实机截图**与 `prism_ui/lib/sidebar.dart`、`lib/views/dashboard/*` 的实测尺寸重做了外壳和首页：

| 设计要点 | 落地位置 | 说明（尺寸与色值取自嘉豪Clash PC 实机） |
| --- | --- | --- |
| 真实色板 | `Theme/Glass.Dark.xaml`、`Theme/Glass.Light.xaml` | 深色：chrome `#1C1D21`、page `#131315`、card `#252628`、block `#2E2F33`、inset `#323235`、主色 `#2F83FF`、成功 `#37AE53`、危险 `#D80027`、文字 `#F5F6FF / #C1C6D7 / #8B90A0`（对 `嘉豪Clash-PC-screenshots/06-...仪表盘.png` 逐像素采样）；浅色为同一 Material 语义色阶的纸白版本 |
| 导航轨 | `MainWindow.xaml`、`MainWindow.xaml.cs` | 48px 图标轨，默认收起；顶部按钮展开到 220px 显示文字。导航项 34px 高、4px 间隔；选中 = onSurface 8% 填充（`GlassSelectedFill`）+ 左侧 3×16 主色指示条；图标用 `OpacityMask` 压成单色 22px；19 个 RadioButton 项保留，`Checked → InvokeNavByName` |
| 标题栏与页头 | `MainWindow.xaml` | 32px 标题栏（`#1C1D21` 横向微渐变、品牌方标 + 12.5px 名称、右侧窗口按钮）；内容区 56px 页头：左侧 24px 大标题（随导航与语言变化）、右侧连接状态胶囊 + 版本徽章 + 主题 / 语言 / CMD / 设备管理器 |
| 首页 4 列仪表盘 | `HomeView` | 列宽按 `(宽 − 2×边距 − 3×gap) / 4` 等分、gap 16、卡片 `#252628` 圆角 16 无描边：第一行 176px = 设备状态 hero（2 列，含 84px 圆形主色刷新按钮）+ 电池（1 列）+ 存储与内存（1 列）；第二行 52px 快捷重启操作条；第三行 164px 四张 1 列卡（快捷工具 / 设备检测 52×32 开关 ×3 / 选择设备 / 指南）；第四行设备信息卡（3 列 × 4 行，标签在上、值在下，保留单击复制与全部命名控件） |
| 全局控件 | `Theme/Prism.Controls.xaml` | 胶囊按钮、圆角输入框、52×32 开关、圆角提示气泡；卡片圆角统一 16（`Glass.Radius.xaml`） |
| 设置 / 关于 | `ToolSettingsView`、`AboutToolView` | 沿用卡片布局，随新色板与 16px 卡片圆角换肤；加载遮罩底色跟随 `GlassPageColor` |
| 默认主题 | `GlassSettings.cs` | 默认深色（`Dark = true`），与嘉豪Clash PC 实机一致；仍可在页头右侧切换浅色 |

**液态玻璃材质（1.9.1 追加）**：`AuroraLayer` 极光底（四团 `RadialGradientBrush` 柔光，随「背景光斑漂移与视差」开关缓慢漂移）；玻璃卡片 = 半透明渐变 `GlassCard` + 迎光渐变描边 `GlassSurfaceBorder` + 柔和投影 `GlassShadow`；按钮 = 玻璃胶囊（半透明填充 + 顶部高光层 `GlassButtonSheen` + 迎光描边），主按钮为蓝渐变 `GlassPrimaryGradient` + 蓝色光晕 `GlassGlow`；`MainWindow.GlassTheme.cs` 的 `StartAuroraDrift` 负责极光漂移。

按钮 / 开关的圆角按各自高度精确取值（如 34px 高 → 17px 圆角、28px 徽章 → 14px、84px 圆形按钮 → 42px），不使用超大 `CornerRadius`，否则 WPF 的 `Border` 会把胶囊画成菱形。

> 嘉豪Clash 是 Flutter/Dart 工程（`plugins/prism_ui`），嘉豪工具箱是 WPF/C#，两边的 UI 代码无法直接互换；1.9.1 是按它的真实组件尺寸、色板与页面结构在 WPF 里的等价复刻，业务功能仍走原有 C# 代码。

## 应用内更新与 Prism 安装器（2.1.0）

### 应用内检查更新

参考嘉豪Clash 的 `UpdateAction`（检查 GitHub Release → 展示版本与更新说明 → 下载 → 安装）在 WPF 中实现：

- **数据来源**：`https://api.github.com/repos/xiejiahao111227/JiaHaoToolBox/releases/latest`（无需登录、不请求上游服务器）。`Platform/UpdateService.cs` 负责查询、语义化版本比较（`1.10.0 > 2.1.0`）、按 `JiaHaoToolBox-Setup-<版本>.exe` 定位资产、下载进度回调、SHA-256 校验（对照 Release 的 `SHA256SUMS.txt`）。
- **入口**：
  - 页头：发现新版本时出现主色渐变药丸「有新版本 V…」（`UpdateAvailablePill`），点击打开更新窗口；
  - 工具设置 → 版本与更新：显示当前版本、手动「检测更新」按钮、状态提示与「自动检查更新」开关；
  - 默认开启「启动时自动检查更新」（`update.auto=1`，设置页可关）；启动时只在后台检查，发现新版本才亮药丸，不主动弹窗打扰。
- **更新窗口** `UpdateWindow.xaml`（Prism 玻璃卡片）：检查中 → 发现新版本（版本号 + Release 说明，可滚动）/ 已是最新 → 下载（**进度卡片**：14px 圆角渐变进度条 + 30px 大号百分比 + 已下载 / 总大小，可取消）→ 更新已就绪 → 「立即安装」以 `/SILENT /SUPPRESSMSGBOXES /NORESTART /SP- /updatefrom=<pid>` 启动安装器并退出；失败可打开发布页。2.0.1 修复了此前 6px 细进度条过小的问题。
- **验证记录**：对 1.9.1 Release 实测检查到 `HasUpdate=true`；真实下载 `JiaHaoToolBox-Setup-1.9.1.exe`（85.6 MB），SHA-256 与清单一致（`06617c8b…74cb0e`）；手动检查无更新时弹窗显示「当前已是最新版本」并自动关闭。

### Prism 安装程序（WPF 前端，2.1.0）

1.9.2 的安装器是原生 Win32 手绘外壳，界面简陋；1.9.3 起改用**与工具箱主程序同一套 WPF + Prism 前端代码**：`installer_wpf/` 直接复用 `Theme/Glass.Dark.xaml`、`Theme/Prism.Controls.xaml`、`Theme/Glass.Radius.xaml` 和 MiSans 字体，界面布局按嘉豪Clash PC 安装器（`windows/packaging/jiahao/installer_main.dart`）逐块复刻：

- **窗口 1000×680**，无边框圆角 16，深色 Prism + 极光底（蓝 / 紫 / 橙三团柔光）。
- **48px 标题栏**：24px 应用图标 + 「嘉豪工具箱 安装程序」+ 版本胶囊 `v2.1.0` + 最小化 / 关闭。
- **欢迎页**（左右两栏）：
  - 左 288px Hero：128px 圆角应用图标（带主色投影）→ 34px「嘉豪工具箱」→「Windows 桌面版」+ 版本胶囊 → 两段简介 → 三枚功能胶囊（ADB / Fastboot、19 个功能页面、Prism 界面）→ 「Prism UI 风格 · WPF 前端」小字；
  - 右栏：28px「开始安装」+ 说明；「安装位置」玻璃卡片（路径输入框 + 50px 玻璃「浏览…」按钮，原生 `OpenFolderDialog` 文件夹选择、错误提示、恢复默认路径）；「安装选项」玻璃卡片（Prism 复选框「创建桌面快捷方式」）；底部声明 + 右对齐「取消」（玻璃胶囊）与主色渐变胶囊按钮「开始安装 / 升级安装 / 重新安装」。
- **安装中**：居中 96px 图标 + 「正在安装嘉豪工具箱」+ 玻璃卡片（状态文字每 1.5 秒轮换：正在准备安装程序… → 正在写入程序文件… → 正在创建开始菜单和快捷方式… → 正在注册卸载信息… → 即将完成…）+ 12px 跑马灯进度条 + 权限说明。
- **完成页**：绿色圆形对勾 86px → 「安装完成」→「嘉豪工具箱 2.1.0 已成功安装到你的电脑。」→ 安装位置玻璃卡片 → 「启动嘉豪工具箱」复选框 → 「打开安装位置」（玻璃）与「完成」（主色）。
- **失败页**：红色感叹号 + 「安装失败」+ 错误信息 + 「重试」/「打开日志」/「关闭」。
- **静默模式**：应用内更新以 `/SILENT /SUPPRESSMSGBOXES /NORESTART /SP- /updatefrom=<pid>` 启动时不开窗，直接安装后按退出码返回。
- **核心**：仍为 `setup/JiaHaoToolBox.iss` 的 Inno 核心（`CloseApplications=no` + 安装前等待旧进程、清理安装目录内 adb / fastboot 等进程），以 `JiaHaoToolBox-Core.exe` 追加在 WPF 单文件 exe 末尾，尾部为 `[u64 长度 LE]["JTBINNER"]`；WPF 安装器启动时从自身尾部解出核心到 `%TEMP%` 运行并以 `/DIR=`、`/TASKS=desktopicon`、`/updatefrom=` 控制。
- **已装检测**：读 `HKCU\Software\Microsoft\Windows\CurrentVersion\Uninstall\{7F3D1C94-2B6E-4A58-9C07-D5E8A1F4B620}_is1`（Inno 卸载项）的 `InstallLocation` / `DisplayVersion`，显示「升级安装 / 重新安装 / 覆盖升级」。
- **体积**：WPF 单文件自包含约 93.6 MB + Inno 核心 85.5 MB ≈ **179 MB**（安装时无需系统装 .NET，代价是安装包变大）。

构建：`ISCC.exe /DMyOutName=JiaHaoToolBox-Core setup\JiaHaoToolBox.iss` 生成核心 → `powershell -File tools/build-prism-setup.ps1 -Dotnet <dotnet>` 发布 WPF 单文件并把核心追加到末尾。验证：真实窗口截图 `preview/prism-ui/setup-welcome.png`、`setup-installing.png`、`setup-done.png`、更新弹窗进度卡片 `preview/prism-ui/update-progress-2.0.1.png`（520×430，下载中 4% 时截取）；实测 2.1.0 安装器启动后识别本机已安装的 1.9.3，显示「升级安装 / 覆盖升级」；验证结束后本机保持 1.9.3，供用户自行测试应用内更新。

## 依赖上游服务器的功能

以下代码路径仍指向原作者的基础设施。它们功能可用，但**数据与流量都落在第三方服务器上**，二次分发前建议自建服务并替换常量：

- `MainWindow.xaml.cs` — 下载专区驱动 / Root 管理器 / ROM 资源列表（`gitee.com/smartpaocai/smart-tool`，磁贴需**双击**进入子列表）
- `RomDownload.cs` — Rom 专区后端 `violettool.top/rom-api`
- `MainWindow.EdlFlash.cs` — EDL 云端 Firehose 包与工单上传
- `MainWindow.OnePlusAutoRoot.cs` — 自动 Root 所需 APK 下载

公告接口与启动计数上报已按上表说明关闭，不会请求上游。

## 构建

开发环境：Windows 10 / 11，.NET 8 SDK 或更高版本。

```powershell
# 首次构建前：取回 MiSans 字体（字体原件不入库，理由见「界面字体（MiSans）」）
powershell -NoProfile -ExecutionPolicy Bypass -File tools/get-misans-fonts.ps1

dotnet restore JiaHaoToolBox/JiaHaoToolBox.csproj
dotnet build JiaHaoToolBox/JiaHaoToolBox.csproj -c Debug
```

发布 x64 桌面版本（安装包用的就是这条命令的产物）：

```powershell
dotnet publish JiaHaoToolBox/JiaHaoToolBox.csproj -c Release -r win-x64 --self-contained true -o publish
```

程序运行依赖 `platform-tools`（adb / fastboot）、`scrcpy`、`7z.exe` 等外部工具，需随发布包一并放置到输出目录，不能只分发 EXE。

### platform-tools（检测设备的前提）

工具箱按 `GetToolPath()`（`MainWindow.xaml.cs`）的顺序找 adb：`<程序目录>\platform-tools\adb.exe` → 上级目录 → 解决方案根 → 系统 PATH → `%LOCALAPPDATA%\Android\Sdk\platform-tools`。**一个都找不到时，设备检测会静默返回"未连接"而不报错**（`MainWindow.xaml.cs` 里 adb 与 fastboot 双双缺失即 `return`），看起来就像"检测不到手机"。

执行 `bash tools/get-platform-tools.sh` 从 `dl.google.com` 拉取官方 platform-tools 并解压到 `publish/platform-tools`；`tools/build-setup.sh` 会在 `dotnet publish` 之后检查该目录，缺失则自动执行下载，因此两种安装包都自带 adb / fastboot。platform-tools 是 Google 的 Apache-2.0 二进制，不入库（`publish/` 已在 `.gitignore`），随包保留其 `NOTICE.txt`。

投屏（`platform-tools/scrcpy.exe`）、解包（`7z.exe`）、断点续传（`aria2c.exe`）、EDL（`fh_loader.exe` / `QSaharaServer.exe`）等仍是各自独立项目的产物，需要自行放到上述目录，安装包里不含。

## 图标与启动性能

上游把 121 处图标写成 `<svg:SvgViewbox Source="images/xxx.svg">`。SharpVectors 是**每个实例**各自解析一遍 SVG 再重建绘图对象，而这些实例全部在 `InitializeComponent()` 里构造，于是窗口出现之前要先花约 1.9 秒处理图标——实测冷启动 4.1 秒，其中 `InitializeComponent` 占 2.97 秒。

本仓库改为构建期预转换：

1. `dotnet run --project tools/IconGen/IconGen.csproj -- <工程目录>` 用 SharpVectors 把 `images/*.svg` 转成冻结的 `DrawingImage`，坐标保留 2 位小数，输出 `JiaHaoToolBox/Icons.xaml`（约 128 KB）与 `tools/icon-manifest.tsv`；内嵌 base64 位图的 SVG（`coloros` / `image-file`）单独导出 PNG 并生成 `BitmapImage` 资源。
2. `bash tools/ps-enc.sh tools/xaml-svg-to-image.ps1 '$PSScriptRoot="<仓库绝对路径>/tools"'` 依据清单把 `MainWindow.xaml` / `Window1.xaml` 里的 `SvgViewbox` 换成 `<Image Source="{StaticResource ic_xxx}">`，并同步改写 `<Image.Style>` 与样式 `TargetType`。
3. `App.xaml` 的 `MergedDictionaries` 首位引入 `Icons.xaml`。

新增图标时把 SVG 放进 `images/`，重跑第 1 步，再按同样的 `<Image Source="{StaticResource ic_文件名}">` 写法引用。

SharpVectors 依赖仍保留，因为还有两类图标必须在运行时解析：驱动列表模板里 `Source="{Binding IconSource}"` 绑定的是 SVG 路径字符串，以及 `MainWindow.xaml.cs` / `oujiaflash.cs` 中动态 `new SvgViewbox{...}` 创建的投屏控制条与文件夹按钮。

另外删除了 `MainWindow_Loaded` 里 `Task.Delay(350)` + `Task.Delay(100)` 两段"等 UI 稳定"的假等待，遮罩改为在首次布局完成时即隐藏。优化后 `InitializeComponent` 约 0.64 秒，端到端可用约 1.4–1.7 秒（`tools/startup-timing.ps1 -Exe <产物路径> -MarkerFile tools/overlay-marker.txt` 可复测）。

## 界面外观与动效（工具设置页）

左侧导航「实用功能 → 工具设置」里是**深色模式** + 动效总开关与 5 个分项，改完立刻落盘、当场生效。外观只有液态玻璃一档，切深浅色不换进程。

**两套语义画刷字典**（`Theme/Glass.Light.xaml` / `Glass.Dark.xaml`，同名键）运行时整体替换 `Application.Current.Resources.MergedDictionaries` 的最后一项（索引 4）。之所以整体换而不是逐键覆盖：HandyControl 的画刷是 frozen 的，改不动单个值。

- **液态玻璃** = 构建期预渲染的光斑 PNG 铺底 + 半透明渐变卡面 + `DropShadowEffect`，全程不用运行时 `BlurEffect`（WPF 的软件光栅化会把它拖成个位数帧率）。窗口 `AllowsTransparency=True`，20px 圆角靠透明层镂空四角。

> 1.6 曾做过第二档「简洁（类 Win7）」（平面配色 + 顶部横向标签条 + 系统窗框 + 关透明层，跨档要换进程），**1.6.1 连同 `Theme/Glass.Simple.xaml`、`MainWindow.SimpleTheme.cs`、外观单选与切换确认/横幅一起整档删除**；偏好文件里因此不再有 `appearance` 这一项，老文件里残留的 `appearance=` / `glass=` 行会被直接忽略，下次保存即消失。

**圆角刻度**集中在 `Theme/Glass.Radius.xaml`（App.xaml 索引 3），全站 XAML 里不再有写死的 `CornerRadius="10"`：451 处字面量换成了 `{DynamicResource GlassRadiusN}`（编号即像素值）。它单独一本字典，是因为圆角跟配色是两回事——切深浅色只换语义画刷那本，圆角刻度不动。

**动效**是一个总开关加 5 个分项（按钮弹性与悬停抬升 / 页面切换入场 / 背景光斑漂移与视差 / 进度条流光 / 状态灯呼吸）。总开关关掉时分项仍显示各自的值、只是压住不生效，避免误关一次就把用户偏好抹掉。实现走 `EventManager.RegisterClassHandler` 挂在 `ButtonBase` / `ProgressBar` 类上，不去逐个改 25 处 XAML；流光只在进度条真的在推进（`0<Value<Maximum` 或不确定态）时扫，跑满即停——刷机时闪个不停只会干扰读数。背景漂移和视差用画刷的 `RelativeTransform`，`Transform` 是绝对像素，页面尺寸一变就错位。

偏好写在 `%LOCALAPPDATA%\JiaHaoTool\settings.txt`（`key=value`，7 项：`theme` + `motion` + 5 个 `motion.*`）。`App.OnStartup` 在建窗口之前读回并套字典，所以启动过程中不会先闪一套别的配色。

验证脚本（都要用 `bash tools/ps-enc.sh <脚本> '<前置赋值>' <日志>` 跑：PowerShell 5.1 在本机直跑会随机 AMSI 段错误，`ps-enc.sh` 因此带重试，并在 `-File`（临时文件补 UTF-8 BOM，否则中文按 ANSI 码页解析成乱码）与 `-EncodedCommand`（受 32767 字符命令行上限）之间轮流试，实测两种各有单独翻车的时候）：

| 脚本 | 验的东西 |
| --- | --- |
| `tools/glass-tour.ps1` | 19 个页面逐页截图并打印主题/动效状态 |
| `tools/glass-settings-check.ps1` | 点真实开关 → 读回 `settings.txt` → 重启验证持久化 → 恢复默认 |
| `tools/glass-drift-check.ps1` | 光斑是否真的在漂：动效开=有像素变化，关=两帧完全一致 |
| `tools/glass-lamp-check.ps1` | 底栏状态灯：检测中琥珀色呼吸、连上转绿 |
| `tools/glass-bleed-check.ps1` | 从 Rom专区跳进设置页后有没有上一页残留（像素级比对） |
| `tools/setup-lang-shot.ps1` | 开一页安装向导截图并打印界面上的全部文字，确认没有漏翻成英文 |
| `tools/ShimmerHarness/` | 流光语义离线跑，不需要真刷一台机器 |

> 这些脚本只能靠真实硬件输入驱动：WPF 这里 `SendMessage`/`PostMessage` 投递的 `WM_LBUTTONDOWN` 触发不了 `Click`，必须 `SetCursorPos` + `mouse_event`。`hc:SideMenuItem` 和页面 `Grid` 没有 UIA peer，按标题文字定位；设置页的开关是 `ToggleButton`，有 peer，读状态用 `GetCurrentPattern(TogglePattern)`。**禁用不等于消失**——关掉的开关仍在 UIA 树里，只是 `IsEnabled=False`，所以判据要读 `IsEnabled` 而不是「找不到」。
>
> 还有一个坑会把测试结论整个带偏：Windows 的前台锁会让 `SetForegroundWindow` 静默失败，硬件点击就落到隔壁进程的窗口上，看上去像「点导航没反应」。两个脚本里的 `Force-Foreground`（`AttachThreadInput` + 一次 ALT `keybd_event` + `BringWindowToTop`）和点击前用 `WindowFromPoint`+`GetAncestor(GA_ROOTOWNER)` 校验命中的确实是本进程窗口，就是为这个；日志里出现 `OCCLUDED` 说明抢前台失败过。

## 界面字体（MiSans）

全局界面字体为小米 **MiSans**，来自小米官方字体页 <https://hyperos.mi.com/font/zh/download/>，使用官方压缩包 `MiSans.zip` 中**未作任何修改**的四个 OTF 字样，内嵌为 WPF `Resource`（`JiaHaoToolBox/Fonts/`，不依赖系统安装）：

![MiSans 字重预览（本地 WPF 渲染的字体样张，非应用界面截图）](docs/misans-preview.png)

| 文件 | 官方字样 | OpenType 字重 | 应用内使用 |
| --- | --- | ---: | --- |
| `MiSans-Regular.otf` | Regular | 330 | 正文默认（窗口根 `FontWeight="330"`） |
| `MiSans-Medium.otf` | Medium | 380 | 中等强调 `380` |
| `MiSans-Semibold.otf` | Semibold | 520 | 半粗 `520` |
| `MiSans-Bold.otf` | Bold | 630 | 粗体 `630` |

> **为什么字重写成数字**：MiSans 的字重数值与系统字体不同（Regular=330、Medium=380、Semibold=520、Bold=630），而 WPF 按“最接近数值”选字重。若沿用 `Normal(400)/SemiBold(600)/Bold(700)`，实际会落到 Medium/Bold/Heavy 上，正文偏粗、层级错位。因此全站 XAML/C# 的字重统一映射为 MiSans 的真实字重，定义集中在 `JiaHaoToolBox/Platform/AppTypography.cs`。

- **入口**：`App.xaml` 资源 `AppFontFamily` = `pack://application:,,,/JiaHaoToolBox;component/Fonts/#MiSans`，各窗口根及 `MainWindow.xaml` 的显式 `FontFamily` 均引用它；代码动态创建的控件使用 `AppTypography.UiFont`（按官方文档用 `new FontFamily(new Uri("pack://application:,,,/"), "./Fonts/#MiSans")` 两段式构造）。
- **保留原字体的部分**：`Segoe MDL2 Assets`（标题栏等处的图标字形）、`Cascadia Mono` / `Consolas`（Fastboot 日志、文件列表等需要对齐的等宽区域，中文仍回退微软雅黑 UI）。
- **许可与署名**：MiSans 免费商用，但官方《MiSans 字体知识产权许可协议》要求“在软件中特别注明使用了 MiSans 字体”，且不得改编字体文件或**单独再分发字体软件**。本程序已在「关于 → 技术栈与开源致谢」中注明，并在 `JiaHaoToolBox/Fonts/MiSans-LICENSE.txt` 保存官方协议原文与来源、文件 SHA-256。
- **字体原件不入库**：因为协议禁止单独再分发字体文件，仓库只提交许可文本，不提交 4 个 OTF；首次构建（或克隆后）先运行 `tools/get-misans-fonts.ps1` 从官方地址取回并校验，缺字体时构建会给出 `WARN` 提示，程序会回退到系统字体。安装包中的字体是作为程序集 `Resource` 内嵌的，属于官方 FAQ 明确允许的“嵌入式字体”用法。
- 修改字体时只需替换 `JiaHaoToolBox/Fonts/` 下对应文件并重新构建；若更换字重体系，请同步更新 `AppTypography.cs` 与上述映射。

### 本地交互预览（不必运行 EXE）

`preview/misans-preview.html` 是一个自包含的离线预览页，方便在不编译、或本机 Smart App Control 拦截未签名构建产物时直接看效果。**它使用真实 MiSans 字体、真实主题背景素材和真实页面文案，但页面布局、示例设备数据与卡片是重新绘制的“界面示意”，不是真实主窗口的截图或运行界面**；真实应用布局以 `MainWindow.xaml` 为准：

- 用浏览器直接打开（或运行 `powershell -NoProfile -ExecutionPolicy Bypass -File tools\build-misans-preview.ps1` 重新生成；由 `preview/misans-preview.template.html` 生成，约 34.5 MB）。
- 使用与程序相同的 4 个 MiSans OTF、真实 `images/glass-light.png` / `glass-dark.png` 主题背景与 SVG 图标；可点击 19 个侧边栏功能项、用标题栏的 ☾/☀ 按钮或「工具设置 → 深色模式」切换浅色深色主题，并在「工具设置」整页切换 MiSans ↔ 微软雅黑 UI 做对照。
- 也支持深链参数：`misans-preview.html?page=ToolSettings&theme=dark`、`?page=AboutTool`、`?page=BasicFlash&theme=dark` 等。
- 预览页只展示字体与界面观感，不连接设备、不执行任何刷机操作；字体样张见 `docs/misans-preview.png`。

> 生成出来的 `preview/misans-preview.html`（约 34.5 MB，内嵌字体）不入库，运行上面的脚本随时重建；`preview/misans-preview.template.html`、`preview/app-icon.png` 与生成脚本会随仓库提交。

## 上游同步（2026-11-11 上游修订）

本分支在 2026-12-23 以三方合并（`git merge-file`，基线为派生时点的上游提交 `4018e635`）同步了上游 `Smart-Paocai/VioletToolBox` 在 2026-09-18 之后的所有代码改动，同时保留本分支的品牌、MiSans 字体、玻璃主题与性能优化：

| 上游改动 | 落地文件 | 说明 |
| --- | --- | --- |
| `fix: adb/fastboot 输出按 UTF-8 解码，修复中文乱码`（`74bf4085`） | `MainWindow.xaml.cs` | `GetCommandOutput` 显式设 `StandardOutputEncoding` / `StandardErrorEncoding` 为 UTF-8，设备返回的中文属性不再因系统 GBK 代码页变乱码 |
| `3.7版本完整源码`（`3e433b6d`） | `MainWindow.HiddenEnvironment.cs`、`MainWindow.xaml`、`RomDownload.cs` | 隐藏环境模块安装/清理逻辑简化；隐藏环境资源包升到 V7.0；Rom 专区新增 C16 机型解析与链接偏好逻辑 |
| `feat: add Japanese UI localization`（`c5190b6f`、`9c1098a1`） | `MainWindow.Localization.cs`（37 KB → 91 KB）、`MainWindow.xaml`、`MainWindow.xaml.cs`、`RomDownload.cs`、`MainWindow.EdlFlash.cs`、`oujiaflash.cs` | 新增日语界面（约 800 条译文），标题栏语言按钮可在 简体中文 → English → 日本語 之间循环；ComboBox 等控件改用 `GetRawLocalizedContent` 读取原始中文内容，切语言后命令仍能正确匹配 |
| 构建修订 | `JiaHaoToolBox.csproj` | `fh_loader.exe` 补 `CopyToOutputDirectory/CopyToPublishDirectory`，否则装出来的 EDL 页面缺 sahara 加载器 |
| 文案修订 | `MainWindow.xaml` | 降级助手提示、OCDT 项目号说明、模块列表布局等按上游改写；刷脚本“排除敏感文件”、线刷“清除数据/自动重启”补 `x:Name`（上游代码已改为直接引用） |

与本分支的差异保留：品牌名/图标/关于页、MiSans 全局字体（日文界面同样使用 MiSans，其 29571 个字形覆盖假名与全角符号）、Prism UI 主题（见「界面重写：Prism UI」）、页面切换统一走 `ShowPage`、设备探测与外部工具查找优化等。上游新增的本地化投稿脚本（`scripts/submit-localization.ps1` 等）属于向上游贡献翻译的开发工具，未并入本仓库。
### 2026-12-31 上游修订（v2.0.0 同步）

本分支在 2027-01-01 以三方合并（`git merge-file`，基线 `3ad0c317`，目标 `505746f1`）同步了上游在 2026-11-11 之后到 2026-12-31 的 16 个提交（27 个文件）：

| 上游改动 | 落地文件 | 说明 |
| --- | --- | --- |
| `fix: adb/fastboot 路径探测支持 winget 安装与展开 PATH`（`7383381c`） | `MainWindow.xaml.cs` | 把上游的 winget 包目录扫描加入我们的 `GetToolPath`；PATH 展开沿用本分支已重写的 `ExecutableLocator.ResolveToolPath`（按目录 + PATH 探测） |
| `fix: 首页识别 ADB Recovery 设备并显示正确的连接类型`（`bd8f8a95`） | `AdbDeviceList.cs`（新增）、`MainWindow.xaml.cs` | 首页设备列表用 `AdbDeviceList.Parse` 区分 `device` / `recovery`，Recovery 状态连接类型显示 "Recovery"；保留本分支“一次组合 adb shell 取全部 getprop + boot_id”的合并探测，并合入新的序列号选择逻辑 |
| CMD 命令行修复（`14a13869`、`d1880e03`、`28c0c526`） | `scripts/assets/CMD.bat`（新增）、`MainWindow.xaml.cs`、`JiaHaoToolBox.csproj` | CMD.bat 改为 UTF-8 + `chcp 65001` 的多语言版，`VIOLET_LANG` 跟随界面语言；发布包缺 CMD.bat 时自动降级为系统 cmd 并把 adb 所在目录加入 PATH；csproj 把 `scripts/assets/CMD.bat` 复制到构建/发布的 `platform-tools/CMD.bat` |
| 运行时文案本地化（`74d127fa`、`63825fa3`、`04b73908`、`4f5b442d`、`1de4c24a`、`49eca5c7` 等） | `MainWindow.Localization.cs`、`MainWindow.xaml.cs`、`MainWindow.EdlFlash.cs`、`oujiaflash.cs`、`MainWindow.Payload.cs`、`RomDownload.cs` 等 | 英/日字典新增数百条运行时消息与 `{0}` 模板；`LocalizeUiText` 支持模板匹配与 `检测失败:` 前缀；保留本分支更新流程的文案（检测更新、下载、安装对话框等），并去掉与上游重复的 `检测失败` / `下载失败` |
| 开发辅助（`83edf1dd`） | `scripts/setup-dev-deps.ps1`（新增）、`tests/AdbDeviceChecks.ps1`（新增） | 已按本仓库目录命名适配；ADB 解析测试通过 |
| **未采用**：`.NET 11` 迁移（`4a637b25` 及 PR #21） | — | 本分支保持 `net8.0-windows` 与现有 SDK/运行时依赖；其余上游功能均已合入 |

冲突处理：`MainWindow.Localization.cs` 2 处（字典尾部同时追加）与 `MainWindow.xaml.cs` 8 处（设备探测、4 处工具路径缓存、3 处关于页/指南链接处理函数）。关于页与指南链接保留本分支的 `OpenUpstreamDoc` 实现；已删除的 Bilibili / 酷安 / GitHub 按钮处理函数不恢复。

### 版本号与上游基线（单一来源）

程序版本与上游基线只在两处定义，界面文案全部由 `Platform/AppVersionInfo.cs` 在运行期生成：

| 项 | 定义位置 | 当前值 |
| --- | --- | --- |
| 程序版本 | `JiaHaoToolBox.csproj` 的 `Version` / `InformationalVersion` | `2.1.0` |
| 上游基线 | `InformationalVersion` 的 `+` 后缀 | `V3.7-260814-R56` |

- 徽章标题、徽章副行（上游基线）、关于页版本说明、工具提示、无线调试窗口标题都由 `AppVersionInfo` 生成，**切换界面语言后会自动换成对应语言**（简体 / English / 日本語），不会再出现“中文一套、英文还是旧值”。
- 以前徽章下面那行写死的 `OS1.0.6.1.UMNMIXM` 是上游旧徽章里的 ColorOS 固件串，与本程序版本无关、也永不会更新，现已替换为真正会随同步更新的上游基线标签。
- 升级版本：只改 `csproj` 的 `Version` 与 `InformationalVersion`，再重跑打包脚本即可，其余文件不用再手工同步（安装包脚本仍各自保留版本号，属于打包元数据）。
## 打包

`bash tools/build-setup.sh` 一次产出两种安装包（版本号 2.1.0，均装在 `%LOCALAPPDATA%\Programs\JiaHaoToolBox`，均自带 platform-tools）。脚本会先跑 `node tools/make-license-rtf.mjs` 重生成许可页 RTF（PATH 里没有 node 时只警告不中止），再 `dotnet publish` → harvest → WiX → Inno：

| 产物 | 工具 | 说明 |
| --- | --- | --- |
| `out/JiaHaoToolBox-Setup-2.1.0.msi` | WiX 5.0.2 + `WixToolset.UI.wixext` | `setup/setup.wxs` + 由 `tools/harvest-publish.ps1` 依据 `publish/` 生成的 `setup/files.wxs`；`Scope=perUser`、`Language=2052`、含开始菜单与桌面快捷方式 |
| `out/JiaHaoToolBox-Setup-2.1.0.exe` | WPF 安装器（`installer_wpf/`，单文件自包含）+ Inno Setup 6 静默核心 | 界面复用主程序 Prism 主题（玻璃卡片 / 胶囊按钮 / 极光底 / MiSans），按 VPN 安装器布局复刻；核心由 `setup/JiaHaoToolBox.iss` 以 `/DMyOutName=JiaHaoToolBox-Core` 生成后追加到单文件 exe 末尾。详见「Prism 安装程序（WPF 前端，2.1.0）」 |

> 完整 EXE 构建链：
> 1. `ISCC.exe /DMyOutName=JiaHaoToolBox-Core setup\JiaHaoToolBox.iss` → `out/JiaHaoToolBox-Core.exe`
> 2. `powershell -File tools/build-prism-setup.ps1 -Version 2.1.0` → 发布 WPF 安装器单文件并把核心追加到末尾，生成 `out/JiaHaoToolBox-Setup-2.1.0.exe`
两者的许可证页面都用 `setup/license.rtf`（由 `node tools/make-license-rtf.mjs` 从 `LICENSE` 生成，纯 ASCII 以免 RTF 编码错乱；版本号直接从 `setup/JiaHaoToolBox.iss` 读，不会再出现「改了脚本没重跑、安装包上还挂着 1.2.0」）。

> Inno Setup 只自带英文 `Default.isl`，简体中文是官方翻译（6.5.0+ 消息集），已随仓库放在 `setup/languages/` 下，打包时不需要联网。

> 受限环境下 MSI 可能报 `Error 2502 / 2503`：这是 Windows Installer 写 `C:\WINDOWS\Installer\inprogressinstallinfo.ipi` 需要提权，与安装包本身无关。用管理员命令行安装，或直接用 Inno Setup 的 EXE。


## 许可证

GPL-3.0-or-later。本仓库以 GPL-3.0 分发，`LICENSE` 为原文未改动。

作为 GPL 衍生作品，再分发时必须：

1. 保留本 `LICENSE` 文件与上游版权声明；
2. 保留本 README 中指向 VioletToolBox 项目的来源归属；
3. 以同一许可证公开全部修改后的源代码；
4. 分发二进制时随附对应源码或明确的源码获取方式。

原作者 泡菜（Smart-Paocai）对其原始作品保有的权利不受本修改版影响；"紫罗兰工具箱 / VioletToolBox" 名称与标识归原作者所有，本修改版与之无隶属或背书关系。

**侵权处理**：本仓库是基于上游公开源码的衍生作品，仅作学习交流之用。若上游作者或任何权利人认为本仓库存在侵权（包括但不限于署名、许可标注、素材与商标使用），请通过 [提交 Issue](https://github.com/xiejiahao111227/JiaHaoToolBox/issues) 或 GitHub 用户 `@xiejiahao111227` 联系，说明具体条目即可；收到通知后会立即核实处理，需要时直接下架删除该仓库或相应内容。
