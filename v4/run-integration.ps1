$fx="$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319"; $refs=@("WindowsBase","PresentationCore","PresentationFramework") | ForEach-Object {"/r:$fx\WPF\$_.dll"}
& "$fx\csc.exe" /nologo /platform:x64 /codepage:65001 @refs /r:System.Xaml.dll integration.cs
if($LASTEXITCODE -eq 0){python isolated.py}

