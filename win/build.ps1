# Builds the Windows app into dist\windows: a folder, a zip and (if Inno Setup is installed) an installer.
# Needs Node.js, Python 3 and the .NET SDK. Run from anywhere:  powershell -ExecutionPolicy Bypass -File win\build.ps1
$ErrorActionPreference = 'Stop'
Set-Location (Split-Path $PSScriptRoot)

function Run($cmd, [string[]]$a) { & $cmd @a; if ($LASTEXITCODE) { throw "$cmd failed" } }

if (!(Test-Path node_modules)) { Run npm @('install', '--no-audit', '--no-fund') }

$dist = 'dist\windows'
$app = "$dist\Markdown Reader"
if (Test-Path $dist) { Remove-Item -Recurse -Force $dist }

Run dotnet @('build', 'win\MarkdownReader.csproj', '-c', 'Release', '-o', $app, '--nologo')
Get-ChildItem $app -Include *.pdb, *.xml -Recurse | Remove-Item
Run python @('-I', 'tools\bundle-web.py', '.', "$app\web")

Compress-Archive -Path $app -DestinationPath "$dist\MarkdownReader-windows.zip"

$iscc = @("${env:ProgramFiles(x86)}\Inno Setup 6\ISCC.exe", "$env:ProgramFiles\Inno Setup 6\ISCC.exe", "$env:LOCALAPPDATA\Programs\Inno Setup 6\ISCC.exe") |
        Where-Object { Test-Path $_ } | Select-Object -First 1
if ($iscc) {
  Run $iscc @('/Q', "/DAppDir=$((Resolve-Path $app).Path)", "/DOutDir=$((Resolve-Path $dist).Path)", 'win\installer.iss')
} else {
  Write-Host 'Inno Setup not found, so no installer was made (the zip still works).'
}
Write-Host "Built $app"
