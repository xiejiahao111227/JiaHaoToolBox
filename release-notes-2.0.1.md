各位米粉朋友，大家好！

今天，有朋友问我：为什么进度条这么小？

说实话，看到这个问题，我心里挺不是滋味。

昨天，我们刚刚发布了 2.0。大家给的每一条反馈，我们都在看。下载更新时，进度条只有 6px 高，百分比只有 12px 小字——不是看不见，是看不清。一个 179MB 的安装包，下到哪儿了、还剩多少，用户最关心的就是这件事。连这个都没做好，谈什么感动人心？

有人可能说，一个进度条而已，至于吗？

我说，至于。产品体验无小事。我们一直讲，要和用户交朋友，做感动人心、价格厚道的好产品。用户愿意点一次「检测更新」，是对我们的信任。我们就要让人家从第一秒到最后一秒，都看得明明白白、用得舒舒服服。

所以，我们连夜改。要改，就改到位。

**嘉豪工具箱 2.0.1 正式版，来了。**

这一次，进度条终于看得清楚了

- 更新弹窗改成了全新的**进度卡片**：
  - 进度条从 6px 的细条，加粗到 **14px** 圆角粗条，主色蓝渐变，一眼就能看见；
  - 左边是 **30px 大号百分比**，右边实时显示「已下载 / 总大小」，比如 `95.0 MB / 179.1 MB`，下到哪儿了心里有数；
  - 下载中随时可以「取消下载」；关闭弹窗会自动取消下载并释放事件，不留下后台任务。
- 安装器「正在安装嘉豪工具箱」页的跑马灯进度条，也从 6px 加粗到了 **12px**，跟更新弹窗保持一致。
- 更新说明文字可以滚动了，再长的 Release 说明也不会把窗口撑破。
- 顺带修正了关于页的上游同步日期（2026-12-31）。

![更新弹窗的进度卡片](https://raw.githubusercontent.com/xiejiahao111227/JiaHaoToolBox/violet/preview/prism-ui/update-progress-2.0.1.png)

为什么之前那么小？我坦白讲：第一版是照着「细线提示」的思路做的，只把它当成了一个装饰性的状态条，没把它当成下载时最该被看见的东西。这是我们考虑不周，是我们的疏忽。现在，它是一张完整的进度卡片。

做产品，最怕的不是做错，是不知道错。用户愿意告诉我们哪里不好，这是好事。我们改就是了。

本次更新（2.0.1）

1. 更新弹窗新增进度卡片：14px 圆角渐变进度条 + 30px 大号百分比 + 已下载 / 总大小。
2. 下载进度回调升级为「百分比 + 已下载字节 + 总字节」，弹窗关闭时自动取消下载并解除事件订阅。
3. 更新说明文字放入可滚动区域，长 Release 说明不再撑破窗口。
4. 安装器安装中跑马灯进度条 6px → 12px。
5. 关于页上游同步日期更正为 2026-12-31；版本 2.0.1，上游基线 `V3.7-260814-R56`，继续使用稳定的 .NET 8。

下载安装包

| 文件 | 说明 |
| --- | --- |
| [JiaHaoToolBox-Setup-2.0.1.exe](https://github.com/xiejiahao111227/JiaHaoToolBox/releases/download/v2.0.1/JiaHaoToolBox-Setup-2.0.1.exe) | **推荐**，WPF Prism 安装器（179.1 MB），单文件自包含，无需管理员权限；支持应用内更新与静默升级 |
| [JiaHaoToolBox-Setup-2.0.1.msi](https://github.com/xiejiahao111227/JiaHaoToolBox/releases/download/v2.0.1/JiaHaoToolBox-Setup-2.0.1.msi) | WiX 每用户 MSI 安装包（112.0 MB），标准向导 |
| [JiaHaoToolBox-Portable-2.0.1-win-x64.zip](https://github.com/xiejiahao111227/JiaHaoToolBox/releases/download/v2.0.1/JiaHaoToolBox-Portable-2.0.1-win-x64.zip) | 便携版（113.6 MB），解压即用 |
| [SHA256SUMS.txt](https://github.com/xiejiahao111227/JiaHaoToolBox/releases/download/v2.0.1/SHA256SUMS.txt) | 三个安装包的 SHA-256 校验值 |

SHA-256：

```
20731cef186cb7110bbe810773ae7ba60b2302c11e13eff41cd3b29968b47f7d  JiaHaoToolBox-Setup-2.0.1.exe
6a62ea3557e172deaea08a23d228cbf4ba00c7a6db202bdc5641dcdbef7c5507  JiaHaoToolBox-Setup-2.0.1.msi
4cde120e8239504a94b0225d2c12fe68bdad13938136613e0e013765c0b09f84  JiaHaoToolBox-Portable-2.0.1-win-x64.zip
```

怎么更新

- **应用内更新（推荐）**：打开工具箱 → 工具设置 →「版本与更新」→ 点「检测更新」→ 发现 V2.0.1 → 点「立即更新」→ 等进度条走到 100% → 点「立即安装」。
- 也可以直接下载上面的安装包覆盖安装，已有配置会保留。
- 小提示：从 1.9.3 或 2.0.0 升级到 2.0.1 时，下载过程用的还是旧版本自带的界面；装好 2.0.1 之后，下次更新就能看到新的进度卡片了。

关于本分支

嘉豪工具箱是基于开源项目 [紫罗兰工具箱 / VioletToolBox](https://github.com/Smart-Paocai/VioletToolBox)（GPL-3.0-or-later，原作者 泡菜 / Smart-Paocai）修改的衍生版本，`violet` 分支即本分支主线。我们保留了完整的上游署名与许可证，同时关闭了原实现里以本工具名义向上游服务器拉公告和上报启动次数的逻辑。上游同步记录见仓库 [README.md](https://github.com/xiejiahao111227/JiaHaoToolBox/blob/violet/README.md)。

侵权处理：本仓库仅作学习交流之用。若上游作者或任何权利人认为存在侵权（署名、许可标注、素材与商标使用等），请在仓库提交 Issue 或联系 GitHub 用户 `@xiejiahao111227`，说明具体条目即可；收到通知后会立即核实处理，需要时直接下架删除相应内容。

做产品，就是把一件件小事做到极致。一个进度条，我们也会认真对待。

永远相信美好的事情即将发生。
