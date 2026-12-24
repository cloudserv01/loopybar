# Builds dist\Loopybar.exe with the C# compiler that ships with Windows. No SDK needed.
$ErrorActionPreference = 'Stop'
$root = $PSScriptRoot
$fw = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
$csc = Join-Path $fw 'csc.exe'
if (-not (Test-Path $csc)) { throw '.NET Framework 4.8 is required (it is included with Windows 10 and 11).' }
$dist = Join-Path $root 'dist'
New-Item -ItemType Directory -Force $dist | Out-Null
$refs = 'System.dll', 'System.Core.dll', 'System.Drawing.dll', 'System.Windows.Forms.dll', 'System.Web.Extensions.dll',
        'WPF\UIAutomationClient.dll', 'WPF\UIAutomationTypes.dll', 'WPF\WindowsBase.dll' | ForEach-Object { "/r:$(Join-Path $fw $_)" }
& $csc /nologo /target:winexe /platform:x64 /optimize+ "/win32manifest:$root\src\app.manifest" "/out:$dist\Loopybar.exe" $refs "$root\src\Loopybar.cs"
if ($LASTEXITCODE -ne 0) { throw 'Build failed.' }
Copy-Item "$root\fonts\*" $dist -Force
Write-Host "Built $dist\Loopybar.exe"
