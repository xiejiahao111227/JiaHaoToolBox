各位米粉朋友、各位工具箱的老朋友，大家好！

今天，我们终于发布了 2.0 版本。

嘉豪工具箱 **2.0.0 正式版**，来了。这可能是我做过最用心的一版工具箱：界面还是大家喜欢的 Prism 风格，但「检查更新」这件事，从今天开始，在工具设置里点一下就行。

**这一次，更新变得简单了。** 打开「工具设置 → 版本与更新」，点一下主色的「检测更新」按钮，它就会去 GitHub Releases 查询最新版本；有新版时，你可以直接看更新说明、下载安装包并启动安装。启动时的自动检查也保留着，可以在同一张卡片里关掉。已经安装 1.9.3 及以上版本的朋友，可以直接在应用内升级到 2.0.0。

**这一次，我们又一次跟上了上游。** 上游 VioletToolBox 在 2026-12-31 之前的 16 个提交，我们都同步进来了：adb / fastboot 路径探测支持 winget 安装与 PATH 展开，首页能识别 ADB Recovery 设备并显示正确的连接类型，CMD 命令行窗口的语言跟随界面语言、编码问题也修好了，还有数百条英文 / 日文运行时文案。我们继续使用稳定的 .NET 8，没有盲从上游的 .NET 11 迁移——好的体验，应该稳稳地交到大家手里。

**这一次，我们依然坚持感动人心、价格厚道。** 工具箱继续免费开源，安装包内置 platform-tools、CMD.bat 和各运行依赖，不需要大家再东拼西凑。安装界面和主程序是同一套 WPF + Prism、同一套 MiSans 字体；更新下载带进度、带 SHA-256 校验，装完不丢配置。

本次更新（2.0.0）

1. 工具设置页新增「版本与更新」卡片：显示当前版本（V2.0.0），新增主色「**检测更新**」按钮；一键检查 GitHub 最新 Release，并可在卡片内关闭 / 开启「自动检查更新」。
2. 版本号统一升级至 **2.0.0**（程序、安装器、Inno / WiX 脚本、文档），上游基线仍为 `V3.7-260814-R56`。
3. 同步上游 2026-12-31 代码：adb / fastboot 路径探测支持 **winget 安装与 PATH 展开**。
4. 首页设备识别新增 **ADB Recovery**：设备处于 Recovery 时，连接类型显示 "Recovery"；保留本分支「一次 adb shell 合并探测」的低开销实现。
5. CMD 命令行修复：发布包内置 UTF-8 多语言 `CMD.bat`，命令行窗口语言跟随 UI（简体中文 / English / 日本語）；发布包缺少 CMD.bat 时自动降级为系统 cmd，并把 adb 所在目录加入 PATH。
6. 多语言大幅补全：英 / 日字典扩充到约 745 / 885 条，运行时日志、对话框与状态文字支持模板化翻译（如「下载中 {0}%」）。
7. 应用内更新链路完整保留：检查更新 → 下载进度 → SHA-256 校验 → 静默启动安装器 → 等待旧进程退出后覆盖升级；安装器沿用 WPF + Prism 界面。
8. 界面语言：简体中文 / English / 日本語；全部功能仍保持开源免费。

怎么更新

- **应用内更新（推荐）**：打开工具箱 → 工具设置 → 「版本与更新」→ 点「检测更新」→ 有新版时点「立即更新」→ 下载完成后点「立即安装」，程序会自动关闭并启动安装器。
- 也可以直接下载下面的安装包覆盖安装，已有配置会保留。

下载安装包

| 文件 | 说明 |
| --- | --- |
| [JiaHaoToolBox-Setup-2.0.0.exe](https://github.com/xiejiahao111227/JiaHaoToolBox/releases/download/v2.0.0/JiaHaoToolBox-Setup-2.0.0.exe) | **推荐**，WPF Prism 安装器（179.1 MB），单文件自包含，无需管理员权限；支持应用内更新与静默升级 |
| [JiaHaoToolBox-Setup-2.0.0.msi](https://github.com/xiejiahao111227/JiaHaoToolBox/releases/download/v2.0.0/JiaHaoToolBox-Setup-2.0.0.msi) | WiX 每用户 MSI 安装包（112.0 MB），标准向导 |
| [JiaHaoToolBox-Portable-2.0.0-win-x64.zip](https://github.com/xiejiahao111227/JiaHaoToolBox/releases/download/v2.0.0/JiaHaoToolBox-Portable-2.0.0-win-x64.zip) | 便携版（113.6 MB），解压即用 |
| [SHA256SUMS.txt](https://github.com/xiejiahao111227/JiaHaoToolBox/releases/download/v2.0.0/SHA256SUMS.txt) | 三个安装包的 SHA-256 校验值 |

SHA-256：

```
8837f90666f2e6b9007c39631297bf2e96b918c325a175558efa1deecfe33b31  JiaHaoToolBox-Setup-2.0.0.exe
88fe31fdc44bc562cebc3d517eb39bf046d06178f737ce3e4a9165339be79d56  JiaHaoToolBox-Setup-2.0.0.msi
7b8a7e30976dc7af1ac88ca80c14836c6394c7583fb9716cdc2410913f187762  JiaHaoToolBox-Portable-2.0.0-win-x64.zip
```

关于本分支

嘉豪工具箱是基于开源项目 [紫罗兰工具箱 / VioletToolBox](https://github.com/Smart-Paocai/VioletToolBox)（GPL-3.0-or-later，原作者 泡菜 / Smart-Paocai）修改的衍生版本，`violet` 分支即本分支主线。我们保留了完整的上游署名与许可证，同时关闭了原实现里以本工具名义向上游服务器拉公告和上报启动次数的逻辑——分支不该冒名，也不该污染原作者的统计。

上游同步采用三方合并：保留本分支的品牌、Prism 界面、MiSans 字体、设备合并探测与安装器，同时吸收上游的新功能与本地化。安装界面与更新体验参考同作者的嘉豪Clash / FlClash（Prism UI 与安装器布局）；只借鉴设计系统与组件结构，未引入其代理 / 订阅功能。

侵权处理：本仓库仅作学习交流之用。若上游作者或任何权利人认为存在侵权（署名、许可标注、素材与商标使用等），请在仓库提交 Issue 或联系 GitHub 用户 `@xiejiahao111227`，说明具体条目即可；收到通知后会立即核实处理，需要时直接下架删除相应内容。

2.0 只是一个开始。永远相信美好的事情即将发生。
