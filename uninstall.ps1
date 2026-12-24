# Removes the app and puts the previous taskbar colours back.
#   irm https://raw.githubusercontent.com/cloudserv01/loopybar/main/uninstall.ps1 | iex
& {
    $app = Join-Path $env:LOCALAPPDATA 'Loopybar'
    $exe = Join-Path $app 'Loopybar.exe'
    if (Test-Path $exe) { Start-Process $exe 'restore' -Wait }
    Remove-ItemProperty 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Run' 'Loopybar' -ErrorAction SilentlyContinue
    Remove-Item $app, (Join-Path $env:APPDATA 'Loopybar') -Recurse -Force -ErrorAction SilentlyContinue
    Write-Host 'Removed. The standard taskbar is back.'
}
