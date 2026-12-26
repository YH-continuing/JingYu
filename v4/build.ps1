param([switch]$Test)
$ErrorActionPreference="Stop"
Set-Location $PSScriptRoot
$fx = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319"
$refs = @("WindowsBase","PresentationCore","PresentationFramework") | ForEach-Object { "/r:$fx\WPF\$_.dll" }
$options = if ($Test){"/target:exe","/define:TEST","/out:test.exe"}else{"/target:winexe","/out:静屿.exe"}
& "$fx\csc.exe" /nologo /optimize+ /platform:x64 /codepage:65001 /win32icon:app.ico /resource:app.ico /resource:ui.xaml /resource:logo.png /resource:night.jpg /resource:dawn.jpg /resource:day.jpg /r:System.Web.Extensions.dll /r:Microsoft.CSharp.dll /r:System.Drawing.dll /r:System.Xaml.dll @refs @options Focus.cs Studio.cs Ambient.cs Study.cs Planner.cs Insights.cs Workspace.cs Goals.cs Calm.cs Memories.cs Journal.cs Archive.cs NewTask.cs Fields.cs Modes.cs
if($LASTEXITCODE -ne 0){throw "compile failed"}
