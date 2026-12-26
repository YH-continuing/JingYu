param([string]$AppDir=(Join-Path $PSScriptRoot '..\v4'))
$ErrorActionPreference='Stop'
$Reg='HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\JingYu.SmokeTest.65d447ee'
$Root=Join-Path $PSScriptRoot 'sandbox'
$Exe=Join-Path $Root 'app\静屿.exe'
$Uninstall=Join-Path $Root 'app\Uninstall.exe'
$TestPackage=Join-Path $PSScriptRoot 'test-setup.exe'
$Icon=Join-Path $Root 'app\JingYu-4.1.0.ico'
$SourceIcon=Join-Path $AppDir 'app.ico'
$Shortcut='静屿 · 专注空间.lnk' 
$Start=Join-Path $Root "start\$Shortcut"
$Desk=Join-Path $Root "desktop\$Shortcut"
function Confirm-TestResult([bool]$Pass,[string]$Message){
 if(-not $Pass){ throw $Message }
 Write-Host "OK $Message"
}
function Test-ShortcutIcon([string]$Path){
 $info=$Wsh.CreateShortcut($Path)
 $pattern='^"?' + [regex]::Escape($Icon) + '"?\s*,\s*0$'
 return ($info.TargetPath -eq $Exe -and $info.IconLocation -match $pattern)
}
function Test-EmbeddedIcon([string]$Path){
 # NSIS and csc both embed the ICO's image data as PE resources.
 # Latin-1 gives a one-to-one mapping of bytes to chars, including NUL bytes.
 $bytes=[IO.File]::ReadAllBytes((Resolve-Path -LiteralPath $SourceIcon).Path)
 $raw=[Text.Encoding]::GetEncoding(28591)
 $body=$raw.GetString([IO.File]::ReadAllBytes($Path))
 $frames=[BitConverter]::ToUInt16($bytes,4)
 if($frames -lt 1){ return $false }
 for($i=0;$i -lt $frames;$i++){
  $offset=6+16*$i
  $length=[BitConverter]::ToInt32($bytes,$offset+8)
  $startAt=[BitConverter]::ToInt32($bytes,$offset+12)
  $frame=$raw.GetString($bytes,$startAt,$length)
  if($body.IndexOf($frame,[StringComparison]::Ordinal) -lt 0){return $false}
 }
 return $true
}
function Invoke-PackageCheck([string]$Package,[int]$Expected=0){
 $p=Start-Process -FilePath $Package -ArgumentList '/S' -WindowStyle Hidden -Wait -PassThru
 Confirm-TestResult ($p.ExitCode -eq $Expected) ("Exit code {0} for {1}" -f $p.ExitCode,$Package)
}
Confirm-TestResult (-not (Test-Path -LiteralPath $Reg)) 'No existing test registration'
Confirm-TestResult (-not (Test-Path -LiteralPath $Exe)) 'No existing test binary'
& (Join-Path $PSScriptRoot 'build-setup.ps1') -TestBuild -AppDir $AppDir
$held=[Threading.Mutex]::new($true,'Local\JingYu.SmokeTest.65d447ee')
try {
 Invoke-PackageCheck $TestPackage 2
 Confirm-TestResult (-not (Test-Path -LiteralPath $Exe)) 'Running app blocks installation'
}finally{$held.Dispose()}
Invoke-PackageCheck $TestPackage
Confirm-TestResult ((Get-FileHash $Exe).Hash -eq (Get-FileHash (Join-Path $AppDir '静屿.exe')).Hash) 'Installed bytes match'
$Wsh=New-Object -ComObject WScript.Shell
# Evaluate new icon assertions before removal and report after cleanup.
$iconMatches=((Get-FileHash -LiteralPath $Icon).Hash -eq (Get-FileHash -LiteralPath $SourceIcon).Hash)
$embedded=@{}
foreach($pe in @($TestPackage,$Uninstall,$Exe)){ $embedded[$pe]=Test-EmbeddedIcon $pe }
$linksMatch=(Test-ShortcutIcon $Start) -and (Test-ShortcutIcon $Desk)
foreach($link in @($Start,$Desk)){
 Confirm-TestResult ((Test-Path -LiteralPath $link) -and ($Wsh.CreateShortcut($link).TargetPath -eq $Exe)) "Link target $link"
}
$data=Get-ItemProperty -LiteralPath $Reg
Confirm-TestResult ($data.DisplayVersion -eq '4.1.0' -and $data.UninstallString -eq ('"'+$Uninstall+'"') -and $data.InstallLocation -eq (Split-Path -Parent $Exe)) 'Windows Settings registration'
# Simulate a pre-4.1 shortcut pointing at the exe and the old registration.
foreach($link in @($Start,$Desk)){
 $oldLink=$Wsh.CreateShortcut($link)
 $oldLink.IconLocation="$Exe,0"
 $oldLink.Save()
}
Set-ItemProperty -LiteralPath $Reg -Name DisplayIcon -Value "$Exe,0"
Set-ItemProperty -LiteralPath $Reg -Name DisplayVersion -Value '4.0.0'
$Settings=Join-Path $Root 'JingYu'
New-Item -ItemType Directory -Path $Settings -Force | Out-Null
$DataFiles=@((Join-Path $Settings 'studio-v2.json'), (Join-Path $Settings 'studio-v3.json'), (Join-Path $Settings 'studio-v4.json'), (Join-Path $Settings 'studio-v4.backup.json'), (Join-Path $Settings 'apps-v4.txt'), (Join-Path $Settings 'apps.txt'), (Join-Path $Root 'app\settings-preservation-test.json'))
foreach($file in $DataFiles){
 Confirm-TestResult (-not (Test-Path -LiteralPath $file)) 'No existing test settings'
 '{"plan":"专心阅读","minutes":45,"weekGoal":420}' | Set-Content -LiteralPath $file -Encoding utf8
}
$Before=(Get-FileHash -LiteralPath $DataFiles).Hash -join ','
Invoke-PackageCheck $TestPackage
Confirm-TestResult ((Get-FileHash $Exe).Hash -eq (Get-FileHash (Join-Path $AppDir '静屿.exe')).Hash) 'Reinstall'
Confirm-TestResult ((Get-ItemProperty -LiteralPath $Reg).InstallLocation -eq $data.InstallLocation) 'Upgrade kept program location'
foreach($link in @($Start,$Desk)){
 Confirm-TestResult ((Test-Path -LiteralPath $link) -and ($Wsh.CreateShortcut($link).TargetPath -eq $Exe)) "Upgraded link target $link"
}
$upgradedLinks=(Test-ShortcutIcon $Start) -and (Test-ShortcutIcon $Desk)
$upgradedIcon=(Get-ItemProperty -LiteralPath $Reg).DisplayIcon
Confirm-TestResult ((Get-ItemProperty -LiteralPath $Reg).DisplayVersion -eq '4.1.0') 'Version updated in place'
Confirm-TestResult (((Get-FileHash -LiteralPath $DataFiles).Hash -join ',') -eq $Before) 'Settings retained on upgrade'
$held=[Threading.Mutex]::new($true,'Local\JingYu.SmokeTest.65d447ee')
try {
 Invoke-PackageCheck $Uninstall
 Start-Sleep -Milliseconds 450
 Confirm-TestResult (Test-Path -LiteralPath $Exe) 'Running app blocks removal'
}finally{$held.Dispose()}
$Other=Join-Path $Root 'app\personal-test.txt'
'keep' | Set-Content -LiteralPath $Other
Invoke-PackageCheck $Uninstall
for($i=0;$i -lt 30 -and (Test-Path -LiteralPath $Uninstall);$i++){Start-Sleep -Milliseconds 200}
foreach($Path in @($Exe,$Icon,$Uninstall,$Reg,$Start,$Desk)){
 Confirm-TestResult (-not (Test-Path -LiteralPath $Path)) "Removed $Path"
}
Confirm-TestResult ((Get-Content -LiteralPath $Other) -eq 'keep') 'Unrelated file preserved'
Confirm-TestResult (((Get-FileHash -LiteralPath $DataFiles).Hash -join ',') -eq $Before) 'Settings retained on uninstall'
Remove-Item -LiteralPath $DataFiles
Remove-Item -LiteralPath $Other
Confirm-TestResult $iconMatches 'Versioned icon exactly matches app.ico'
Confirm-TestResult ($data.DisplayIcon -eq "$Icon,0" -and $upgradedIcon -eq "$Icon,0") 'Settings icon on install and upgrade'
Confirm-TestResult ($linksMatch -and $upgradedLinks) 'Desktop and Start menu icons on install and upgrade'
foreach($pe in @($TestPackage,$Uninstall,$Exe)){
 Confirm-TestResult ($embedded[$pe]) "All embedded icon frames match app.ico in $pe"
}
