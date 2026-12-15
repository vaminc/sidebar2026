# Sidebar 2026 — instala (ou reinstala) o app e os gadgets para o usuário atual.
param(
  [string]$InstallDir = (Join-Path $env:LOCALAPPDATA 'Programs\Sidebar2026'),
  [switch]$SkipBuild,
  [switch]$NoStart,
  [switch]$NoStartup
)
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $MyInvocation.MyCommand.Path
$dist = Join-Path $root 'dist'

# 1) fecha instância em execução
Get-Process sidebar2026 -ErrorAction SilentlyContinue | Stop-Process -Force
Start-Sleep -Milliseconds 1000

# 2) compila (dist/)
if (-not $SkipBuild) {
  & (Join-Path $root 'build.ps1')
}
if (-not (Test-Path (Join-Path $dist 'sidebar2026.exe'))) {
  throw "Compilacao ausente em $dist"
}

# 3) copia para a pasta de instalação
if (Test-Path $InstallDir) { Remove-Item $InstallDir -Recurse -Force }
New-Item -ItemType Directory -Path $InstallDir -Force | Out-Null
Copy-Item (Join-Path $dist '*') $InstallDir -Recurse -Force

$exe = Join-Path $InstallDir 'sidebar2026.exe'
if (-not (Test-Path $exe)) { throw "Executavel nao encontrado em $exe" }

# 4) atalhos: Menu Iniciar e (opcional) Inicializacao do Windows
$wsh = New-Object -ComObject WScript.Shell
$startMenu = Join-Path $env:APPDATA 'Microsoft\Windows\Start Menu\Programs\Sidebar 2026.lnk'
$lnk = $wsh.CreateShortcut($startMenu)
$lnk.TargetPath = $exe
$lnk.WorkingDirectory = $InstallDir
$lnk.IconLocation = (Join-Path $InstallDir 'app.ico') + ',0'
$lnk.Description = 'Sidebar 2026 - gadgets modernos'
$lnk.Save()

$startup = Join-Path $env:APPDATA 'Microsoft\Windows\Start Menu\Programs\Startup\Sidebar 2026.lnk'
if ($NoStartup) {
  if (Test-Path $startup) { Remove-Item $startup -Force }
} else {
  $lnk2 = $wsh.CreateShortcut($startup)
  $lnk2.TargetPath = $exe
  $lnk2.WorkingDirectory = $InstallDir
  $lnk2.IconLocation = (Join-Path $InstallDir 'app.ico') + ',0'
  $lnk2.Description = 'Sidebar 2026 - iniciar com o Windows'
  $lnk2.Save()
}

# 5) inicia
if (-not $NoStart) {
  Start-Process $exe
  Start-Sleep -Seconds 5
}

Write-Host "Instalado em:  $InstallDir"
Write-Host "Executavel:    $exe"
Write-Host "Atalho:        $startMenu"
if (-not $NoStartup) { Write-Host "Inicializacao: $startup" }
Get-ChildItem (Join-Path $InstallDir 'gadgets') -Directory | ForEach-Object {
  Write-Host ("Gadget:        " + $_.Name)
}
