# Sidebar 2026 — compila o sidebar2026.exe (csc/.NET Framework) e monta dist/
$ErrorActionPreference = 'Stop'

$root = Split-Path -Parent $MyInvocation.MyCommand.Path
$src = Join-Path $root 'src\Sidebar2026.cs'
$manifest = Join-Path $root 'src\app.manifest'
$lib = Join-Path $root 'lib'
$dist = Join-Path $root 'dist'

$csc = 'C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if (!(Test-Path $csc)) {
  throw "csc.exe nao encontrado em $csc (.NET Framework 4.x necessario)"
}
if (!(Test-Path (Join-Path $lib 'Microsoft.Web.WebView2.Core.dll'))) {
  throw "DLLs do WebView2 ausentes em $lib"
}

if (Test-Path $dist) { Remove-Item $dist -Recurse -Force }
New-Item -ItemType Directory -Path $dist -Force | Out-Null

$exe = Join-Path $dist 'sidebar2026.exe'
$ico = Join-Path $root 'app.ico'
$cscArgs = @(
  '/nologo',
  '/target:winexe',
  ('/out:' + $exe),
  '/platform:x64',
  ('/win32manifest:' + $manifest),
  ('/r:' + (Join-Path $lib 'Microsoft.Web.WebView2.Core.dll')),
  ('/r:' + (Join-Path $lib 'Microsoft.Web.WebView2.WinForms.dll')),
  '/r:System.dll',
  '/r:System.Core.dll',
  '/r:System.Drawing.dll',
  '/r:System.Windows.Forms.dll',
  '/r:System.Web.Extensions.dll'
)
if (Test-Path $ico) { $cscArgs += ('/win32icon:' + $ico) }
$cscArgs += $src

Write-Host "Compilando Sidebar 2026..."
& $csc @cscArgs
if ($LASTEXITCODE -ne 0) { throw "Falha na compilacao (csc exit $LASTEXITCODE)" }

# Runtime WebView2 (wrappers .NET + loader nativo x64)
Copy-Item (Join-Path $lib 'Microsoft.Web.WebView2.Core.dll') $dist -Force
Copy-Item (Join-Path $lib 'Microsoft.Web.WebView2.WinForms.dll') $dist -Force
Copy-Item (Join-Path $lib 'WebView2Loader.dll') $dist -Force
if (Test-Path $ico) { Copy-Item $ico (Join-Path $dist 'app.ico') -Force }

# Interface do host
$uiDst = Join-Path $dist 'ui'
New-Item -ItemType Directory -Path $uiDst -Force | Out-Null
Copy-Item (Join-Path $root 'ui\*') $uiDst -Recurse -Force

# Gadgets
$gDst = Join-Path $dist 'gadgets'
New-Item -ItemType Directory -Path $gDst -Force | Out-Null
Copy-Item (Join-Path $root 'gadgets\*') $gDst -Recurse -Force

$exeItem = Get-Item $exe
Write-Host ("OK: {0} ({1:N0} bytes)" -f $exeItem.FullName, $exeItem.Length)
Write-Host "dist pronto. Execute: $exe"
