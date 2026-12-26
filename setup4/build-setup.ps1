param(
    [string]$AppDir = (Join-Path $PSScriptRoot '..\v4'),
    [string]$Compiler = (Join-Path $PSScriptRoot 'tools\nsis-3.13\makensis.exe'),
    [switch]$TestBuild
)
$ErrorActionPreference = 'Stop'
$AppDir = (Resolve-Path -LiteralPath $AppDir).Path
foreach ($file in '静屿.exe', 'app.ico') {
    if (-not (Test-Path -LiteralPath (Join-Path $AppDir $file) -PathType Leaf)) {
        throw "Missing $file in $AppDir"
    }
}
if (-not (Test-Path -LiteralPath $Compiler -PathType Leaf) -and -not $PSBoundParameters.ContainsKey('Compiler')) {
    $Compiler = Join-Path $PSScriptRoot '..\..\setup\tools\nsis-3.13\makensis.exe'
    if (-not (Test-Path -LiteralPath $Compiler -PathType Leaf)) {
        $Compiler = (Get-Command 'makensis.exe' -ErrorAction Stop).Source
    }
}
$Compiler = (Resolve-Path -LiteralPath $Compiler).Path
$options = @('/V3','/INPUTCHARSET','UTF8',"/DAppDir=$AppDir")
if ($TestBuild) {
    $options += '/DTestRoot=' + (Join-Path $PSScriptRoot 'sandbox')
}
& $Compiler @options (Join-Path $PSScriptRoot 'JingYu.nsi')
if($LASTEXITCODE -ne 0){throw 'NSIS build failed.'}
