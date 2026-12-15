# Sidebar 2026 — desinstala (remove instalacao e atalhos; dados so com -PurgeData).
param(
  [string]$InstallDir = (Join-Path $env:LOCALAPPDATA 'Programs\Sidebar2026'),
  [switch]$PurgeData
)
$ErrorActionPreference = 'Stop'

Get-Process sidebar2026 -ErrorAction SilentlyContinue | Stop-Process -Force
Start-Sleep -Milliseconds 1000

if (Test-Path $InstallDir) { Remove-Item $InstallDir -Recurse -Force }

$links = @(
  (Join-Path $env:APPDATA 'Microsoft\Windows\Start Menu\Programs\Sidebar 2026.lnk'),
  (Join-Path $env:APPDATA 'Microsoft\Windows\Start Menu\Programs\Startup\Sidebar 2026.lnk')
)
foreach ($l in $links) {
  if (Test-Path $l) { Remove-Item $l -Force }
}

if ($PurgeData) {
  $data = Join-Path $env:LOCALAPPDATA 'Sidebar2026'
  if (Test-Path $data) { Remove-Item $data -Recurse -Force }
}

Write-Host "Sidebar 2026 desinstalado."
if (-not $PurgeData) {
  Write-Host "Dados do usuario mantidos em: $(Join-Path $env:LOCALAPPDATA 'Sidebar2026')"
}
