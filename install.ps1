# Installs for the current user only. No administrator rights needed.
# Works from a downloaded copy, or in one line:
#   irm https://raw.githubusercontent.com/cloudserv01/loopybar/main/install.ps1 | iex
& {
    $ErrorActionPreference = 'Stop'
    $src = $PSScriptRoot
    $tmp = $null
    if (-not $src -or -not (Test-Path (Join-Path $src 'src\Loopybar.cs'))) {
        [Net.ServicePointManager]::SecurityProtocol = [Net.ServicePointManager]::SecurityProtocol -bor [Net.SecurityProtocolType]::Tls12
        $tmp = Join-Path $env:TEMP ('loopybar-' + [guid]::NewGuid().ToString('N'))
        New-Item -ItemType Directory $tmp | Out-Null
        Invoke-WebRequest 'https://github.com/cloudserv01/loopybar/archive/refs/heads/main.zip' -OutFile "$tmp\src.zip" -UseBasicParsing
        Expand-Archive "$tmp\src.zip" $tmp
        $src = Join-Path $tmp 'loopybar-main'
    }
    try {
        & powershell.exe -NoProfile -ExecutionPolicy Bypass -File (Join-Path $src 'build.ps1')
        if ($LASTEXITCODE -ne 0) { throw 'Build failed.' }

        $app = Join-Path $env:LOCALAPPDATA 'Loopybar'
        $exe = Join-Path $app 'Loopybar.exe'
        if (Test-Path $exe) { Start-Process $exe 'stop' -Wait }
        New-Item -ItemType Directory -Force $app | Out-Null
        Copy-Item (Join-Path $src 'dist\*') $app -Force
        Copy-Item (Join-Path $src 'uninstall.ps1') $app -Force

        $cfg = Join-Path $env:APPDATA 'Loopybar'
        New-Item -ItemType Directory -Force $cfg | Out-Null
        if (-not (Test-Path "$cfg\config.json")) { Copy-Item (Join-Path $src 'config.example.json') "$cfg\config.json" }

        Set-ItemProperty 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Run' 'Loopybar' "`"$exe`""
        Start-Process $exe
        Write-Host "Installed and running. Settings: $cfg\config.json"
    }
    finally { if ($tmp) { Remove-Item $tmp -Recurse -Force -ErrorAction SilentlyContinue } }
}
