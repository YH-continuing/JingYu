param([switch]$BuildOnly,[switch]$Replay)
$ErrorActionPreference='Stop'
Push-Location -LiteralPath $PSScriptRoot
try{
 $fx="$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319"
 $refs=@("WindowsBase","PresentationCore","PresentationFramework") | ForEach-Object {"/r:$fx\WPF\$_.dll"}
 & "$fx\csc.exe" /nologo /platform:x64 /codepage:65001 @refs /r:System.Xaml.dll Recover.cs
 if($LASTEXITCODE -ne 0){throw 'Compile error'}
 if(-not $BuildOnly){
  if($Replay){python runner.py --replay}else{python runner.py}
  if($LASTEXITCODE -ne 0){throw 'Recovery test failed'}
 }
}finally{Pop-Location}
