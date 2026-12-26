静屿 4.1.0 安装包构建

新版支持 6 类学习模式和快速创建学习计划。
静屿 2.0、3.0 和 4.0 使用相同产品标识和安装目录。退出旧版后直接安装即可升级。
安装位置为 %LOCALAPPDATA%\Programs\JingYu，仅当前用户可用，无需管理员权限。
安装和卸载时保留 %LOCALAPPDATA%\JingYu 中的学习计划、专注记录和本地设置。不会自动开启开机启动。

构建准备
先在 ..\v4 编译主程序，确保该目录已经包含“静屿.exe”和与之对应的“app.ico”。安装侧栏使用本目录内的 banner.bmp，无需运行 art.py。
使用 NSIS 3.13 Unicode，便携版可从以下官方地址下载。
https://downloads.sourceforge.net/project/nsis/NSIS%203/3.13/nsis-3.13.zip
SHA-256  BA63DFFC4410EE89193E1CB5A41989991BD77C61068DA17E3156D136B7B0B3D8
解压到本目录下的 tools 文件夹，使 tools\nsis-3.13\makensis.exe 可用。
脚本也可复用 ..\..\setup\tools\nsis-3.13\makensis.exe 或系统 PATH 下的 makensis.exe。构建时可用 -Compiler 指定其他路径。

构建与验证
在本目录打开 PowerShell，执行
  .\test-setup.ps1
  .\build-setup.ps1
若主程序位于其他目录，可为上述两条命令分别指定 -AppDir 参数。
生成文件为本目录下的“静屿安装包.exe”。安装包未使用数字证书签名。

图标
程序、安装器和卸载器均使用同一份 app.ico。安装时另将其作为 JingYu-4.1.0.ico 放入程序目录，供开始菜单、桌面快捷方式和 Windows 已安装应用列表显示。采用版本化文件名，减少升级后沿用旧图标缓存的情况。卸载时会删除安装生成的这一份图标。

自动测试只使用 test-setup.exe、sandbox 子目录和独立的 HKCU 测试注册项。测试覆盖程序文件、快捷方式、嵌入图标、模拟 4.0 原位升级、程序使用中保护、配置保留和卸载清理。不会启动静屿或在真实桌面创建快捷方式。测试安装包仅供验证，请勿分发。
