param([string]$AppPath = "$PSScriptRoot\..\v4\静屿.exe")
$ErrorActionPreference="Stop"
Push-Location $PSScriptRoot
try {
    $fx="$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319"
    $refs=@("WindowsBase","PresentationCore","PresentationFramework") | ForEach-Object {"/r:$fx\WPF\$_.dll"}
    & "$fx\csc.exe" /nologo /platform:x64 /codepage:65001 @refs /r:System.Xaml.dll WindowTest.cs
    if($LASTEXITCODE -ne 0){throw "test compile failed"}
    foreach($n in 0..3){Copy-Item -LiteralPath WindowTest.exe -Destination "StudyWindow$n.exe" -Force}
    Copy-Item -LiteralPath $AppPath -Destination FocusUnderTest.exe -Force
    python isolated.py
    if($LASTEXITCODE -ne 0){throw "integration failed (exit code $LASTEXITCODE)"}
} finally { Pop-Location }
