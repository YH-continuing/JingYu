<div align="center">
  <a href="https://yh-continuing.github.io/JingYu/"><img src="docs/assets/banner.jpg" width="100%" alt="静屿 JingYu · 给学习留一段安静的时间"></a>
  <br><br>
  <strong>Windows 桌面专注工具</strong>　·　离线使用　·　无需账号　·　MIT 开源
  <br><br>
  <a href="https://github.com/YH-continuing/JingYu/releases/latest/download/JingYu-Setup-x64.exe"><img src="docs/assets/setup.png" width="211" alt="下载 Windows 安装版"></a>
  <a href="https://github.com/YH-continuing/JingYu/releases/latest/download/JingYu-Portable-x64.exe"><img src="docs/assets/portable.png" width="211" alt="下载免安装版"></a>
  <br><br>
  <a href="https://yh-continuing.github.io/JingYu/"><b>访问官网</b></a>　·　<a href="https://github.com/YH-continuing/JingYu/releases">版本与校验值</a>　·　<a href="USER_GUIDE.txt">使用说明</a>　·　<a href="BUILDING.md">从源码构建</a>　·　<a href="https://github.com/YH-continuing/JingYu/issues">反馈问题</a>
</div>

<br>

## 这一小时，只做一件事

看网课时，左边打开视频，右边记笔记。写报告时，留下文档、计算器和参考资料。读纸质书时，清空应用列表，桌上只留一个计时器。

**静屿**把这些选择做成可重复使用的专注方案。开始前选好应用和时长，计时中切到清单外的普通窗口时，静屿会尝试将它最小化，或把你带回专注页。结束后，窗口可以恢复原位，学习记录自动保存在这台电脑上。

[![静屿专注台，选择本轮时长、任务和允许使用的应用](docs/assets/home.png)](https://yh-continuing.github.io/JingYu/#preview)

> [!IMPORTANT]
> **第一次建议先试用 1 分钟。** 请先保存工作，确认需要的程序都已加入清单。正式开始后，软件内没有暂停或提前结束按钮。程序内关机和重启须等待 30 秒，再手动确认。Windows 安全与恢复入口保持可用。

## 从一个任务开始

在学习计划里写下任务名，点选专注方式即可保存。时长与轮数可以改，科目、日期、重复规则和应用方案都放在「更多设置」里。「保存并开始」会先让你确认。

<table>
  <tr>
    <td width="50%"><a href="docs/assets/quick.png"><img src="docs/assets/quick.png" alt="深色界面，刷题任务与六种专注方式"></a></td>
    <td width="50%"><a href="docs/assets/light.png"><img src="docs/assets/light.png" alt="极简浅色界面，阅读任务"></a></td>
  </tr>
</table>

| 这次要做什么 | 推荐起点 | 计时中的变化 |
| :-- | :-- | :-- |
| 番茄学习 | 25 分钟 × 2 轮 | 显示当前轮次，轮间可以休息 5 分钟 |
| 深度专注 | 60 分钟 | 本轮自动进入极简界面 |
| 阅读 | 30 分钟 | 从零正计时，到达目标时长结束 |
| 刷题 | 20 分钟 × 3 轮 | 每轮最后五分之一时间提示检查，最多 3 分钟 |
| 网课笔记 | 45 分钟 | 依次打开两个可调整大小的学习应用，自动左右分屏 |
| 每日打卡 | 10 分钟 | 默认每天重复，完成后可查看连续天数 |

## 学完之后，回头看一眼

<table>
  <tr>
    <td width="50%"><a href="docs/assets/planner.png"><img src="docs/assets/planner.png" alt="学习计划与本周进度"></a><br><b>每周计划</b><br>设一个默认目标，考试周单独调整。</td>
    <td width="50%"><a href="docs/assets/rings.png"><img src="docs/assets/rings.png" alt="专注明细圆环视图"></a><br><b>每轮记录</b><br>按科目着色，试用、补记和中断各有标记。</td>
  </tr>
  <tr>
    <td><a href="docs/assets/timeline.png"><img src="docs/assets/timeline.png" alt="按天查看时间线和复盘"></a><br><b>一句话复盘</b><br>按天回看笔记，接着昨天的进度学。</td>
    <td><a href="docs/assets/stats.png"><img src="docs/assets/stats.png" alt="按时段和科目统计学习时间"></a><br><b>时间分布</b><br>看看一周里哪些时段学得久，哪些科目投入多。</td>
  </tr>
</table>

<sub>截图均来自程序的演示数据。点击图片可看大图。</sub>

## 安装与使用

1. **选择一个版本。** [安装版](https://github.com/YH-continuing/JingYu/releases/latest/download/JingYu-Setup-x64.exe)为当前用户安装，支持开始菜单和卸载。[免安装版](https://github.com/YH-continuing/JingYu/releases/latest/download/JingYu-Portable-x64.exe)双击即可运行。两者使用同一份本机数据。
2. **准备学习应用。** 先打开资料，再从「已打开」里选程序。也可以把程序或快捷方式拖到专注台，保存为常用方案。
3. **确认后开始。** 点击悬浮倒计时返回静屿，右键可选左右、上下、六四分屏、层叠和平铺。到点写一句复盘，或者下次再写。

面向 Windows 11 x64，使用 .NET Framework 4.8。发行版未做商业代码签名，Windows 可能提示未知发行者。升级前请退出旧版。建议从本仓库的 [Releases](https://github.com/YH-continuing/JingYu/releases) 下载并核对校验值。

<details>
<summary><b>如何核对下载的文件？</b></summary>

打开下载目录，在 PowerShell 运行与你的文件对应的一行，将输出与同一版本的 <a href="https://github.com/YH-continuing/JingYu/releases/latest/download/SHA256SUMS.txt">SHA256SUMS.txt</a> 对照。

```powershell
Get-FileHash .\JingYu-Setup-x64.exe -Algorithm SHA256
Get-FileHash .\JingYu-Portable-x64.exe -Algorithm SHA256
```

</details>

<details>
<summary><b>能限制哪些窗口？</b></summary>

静屿检查普通前台窗口。清单外的应用仍可能启动、在后台运行或短暂显示。允许浏览器后，静屿不会筛选网页。高权限窗口、部分商店应用、虚拟桌面和多显示器的行为可能有差异。固定尺寸窗口和弹窗可能无法分屏。软件异常时可使用 Ctrl + Alt + Delete 进入任务管理器。

</details>

<details>
<summary><b>记录存在哪里？换电脑怎么带走？</b></summary>

记录、计划和偏好保存在 <code>%LOCALAPPDATA%\JingYu</code>。计时期间约每 5 秒保存一次进度，异常退出后会尝试恢复，最近几秒可能丢失。本地副本会随删除操作同步更新。

在「偏好设置 → 记录备份」另存一份 <code>.jyr</code>，可在新电脑补回缺少的记录与复盘。备份未加密，请妥善保管。要同时迁移学习计划和设置，请在退出程序后备份整个数据目录。CSV 用于查阅。

</details>

## 开发与许可

核心程序用 C# 和 WPF 编写，安装器使用 NSIS。详见 [构建与验证](BUILDING.md)。官网位于 [docs](docs/)，由 GitHub Pages 托管，纯静态文件，无需前端构建工具。

静屿采用 [MIT License](LICENSE)。[NSIS](third-party/NSIS-COPYING.txt) 和官网使用的 [Noto Serif SC 字体子集](docs/assets/OFL.txt) 遵循各自许可。
