# 构建与验证静屿 4.1

## 编译主程序

在 Windows 11 x64 上安装或启用 .NET Framework 4.8 或更高的 4.x 版本。用 Windows PowerShell 从仓库根目录运行下面的命令。

```powershell
Push-Location .\v4
.\build.ps1
Pop-Location
```

生成的 `v4\静屿.exe` 可独立运行。脚本使用系统自带的 C# 编译器和 WPF，直接嵌入仓库中的图标和插画。编译主程序无需联网、NuGet 或 Python。

## 制作安装包

下载 [NSIS 3.13 Unicode 便携版](https://downloads.sourceforge.net/project/nsis/NSIS%203/3.13/nsis-3.13.zip)，按 [安装包说明](setup4/README-setup.txt) 核对 SHA-256。解压后确认 `setup4\tools\nsis-3.13\makensis.exe` 存在，或将 `makensis.exe` 所在目录加入 `PATH`。

```powershell
.\setup4\build-setup.ps1
```

输出为 `setup4\静屿安装包.exe`。构建不会安装软件或签名。编译器会写入时间戳和模块标识，因此本地重编译的文件哈希可能与发行版不同。

静屿项目采用 [MIT 许可](LICENSE)。安装工具及其压缩模块适用各自的许可，详见 [NSIS 许可原文](third-party/NSIS-COPYING.txt) 和 [NSIS 3.13 上游源码](https://sourceforge.net/projects/nsis/files/NSIS%203/3.13/nsis-3.13-src.tar.bz2/download)。

## 可选验证

先编译主程序。以下每组命令都从仓库根目录开始。测试使用独立数据，涉及窗口操作的测试在隔离桌面中运行，不会切换或操控当前桌面，也不会执行关机或重启。

**界面和业务逻辑**。测试会生成界面快照，并读取本机可用应用的图标。请确保可识别计算器、Word 或 Excel 中的至少一项。

```powershell
Push-Location .\v4
.\build.ps1 -Test
.\test.exe
Pop-Location
```

**计时、窗口和异常恢复**。这组测试需要 `python` 命令指向 Python 3，仅使用标准库。依次验证约一分钟的完整专注流程、四个模拟窗口的排列与还原、进程中断后的记录恢复与去重，以及数据损坏保护。

```powershell
Push-Location .\v4
.\run-integration.ps1
Pop-Location
.\windowtest\run.ps1
Push-Location .\recovery4
.\run.ps1 -BuildOnly
python runner.py --replay --corrupt
Pop-Location
```

**安装与升级**。准备好 NSIS 后运行 `.\setup4\test-setup.ps1`。测试版使用 `setup4\sandbox` 和独立的当前用户注册表测试项，检查快捷方式、图标、模拟升级和卸载，不会安装到正式位置。

仅在需要重新绘制素材时才需安装 Pillow 和 NumPy。图标和背景的生成脚本位于 `v4`，安装侧栏的生成脚本位于 `setup4`。
