# Installs Scenery beside rustyfiles' add-ons and starts it. -Remove undoes that; your scenes in %APPDATA%\scenery stay.
# -Fonts <zip>: clock fonts of your own. They go to your settings folder and are never part of the add-on.
# -Icons <folder>: pictures of your own for the Dock (finder, apps, downloads, bin-empty, bin-full .png). Yours too, never part of the add-on.
# -Mac: switch the Mac desktop on. It stays as it was without this.
# -Lock <minutes>: the lock view after that time, with Windows' sign-in behind it.
param([switch]$Remove, [string]$Fonts, [int]$Lock = 0, [switch]$Mac, [string]$Icons, [string]$Widget, [switch]$Start, [switch]$OwnColors)
$ErrorActionPreference = 'Stop'
$root = Join-Path $env:LOCALAPPDATA 'rustyfiles-addons\scenery'; $version = '0.1.0'; $dir = Join-Path $root $version
$link = Join-Path ([Environment]::GetFolderPath('Programs')) 'Scenery.lnk'
$old = Join-Path $dir 'scenery.exe'
$run = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Run'; $signin = (Get-ItemProperty $run -ErrorAction SilentlyContinue).Scenery # an update keeps "Start with Windows"
$lf = Join-Path $env:APPDATA 'scenery\lock.json'; if (-not $Lock -and (Test-Path $lf)) { $Lock = (Get-Content $lf -Raw | ConvertFrom-Json).Minutes } # and the lock view
if (Test-Path $old) { Start-Process $old '--uninstall' -Wait; for ($i = 0; $i -lt 40 -and (Get-Process scenery -ErrorAction SilentlyContinue); $i++) { Start-Sleep -Milliseconds 250 } }
if ($Remove) { if (Test-Path $root) { Remove-Item $root -Recurse -Force }; if (Test-Path $link) { Remove-Item $link }; 'Scenery is removed.'; return }
& "$PSScriptRoot\build.ps1"
New-Item -ItemType Directory -Force $dir | Out-Null
Copy-Item "$PSScriptRoot\build\*", "$PSScriptRoot\README.md", "$PSScriptRoot\LICENSE" $dir -Recurse -Force
[IO.File]::WriteAllText("$root\installed.json", "{`n  `"version`": `"$version`",`n  `"exe`": `"scenery.exe`"`n}", (New-Object Text.UTF8Encoding $false))
if ($Fonts) {
  Add-Type -AssemblyName System.IO.Compression.FileSystem
  $to = Join-Path $env:APPDATA 'scenery\fonts'; New-Item -ItemType Directory -Force $to | Out-Null; $z = [IO.Compression.ZipFile]::OpenRead($Fonts)
  try { foreach ($e in $z.Entries) { if ($e.Name -match '\.(ttf|otf)$' -and $e.FullName -notmatch '__MACOSX') { [IO.Compression.ZipFileExtensions]::ExtractToFile($e, (Join-Path $to $e.Name), $true) } } } finally { $z.Dispose() }
}
if ($Icons) { $to = Join-Path $env:APPDATA 'scenery\icons'; New-Item -ItemType Directory -Force $to | Out-Null; Copy-Item (Join-Path $Icons '*.png') $to -Force }
$s = (New-Object -ComObject WScript.Shell).CreateShortcut($link); $s.TargetPath = "$dir\scenery.exe"; $s.WorkingDirectory = $dir; $s.Save()
if ($Lock) { Start-Process "$dir\scenery.exe" "--lock $Lock" -Wait; "Lock view: after $Lock minutes, or Ctrl+Alt+L." }
if ($signin) { Set-ItemProperty $run Scenery $signin }
if ($Mac) { Start-Process "$dir\scenery.exe" '--mac on' -Wait; 'Mac desktop: on.' }
if ($Start) { Start-Process "$dir\scenery.exe" '--signin on' -Wait; 'Starts with Windows: on.' }
if ($OwnColors) { Start-Process "$dir\scenery.exe" '--colors own' -Wait }
if ($Widget) { Start-Process "$dir\scenery.exe" "--widget $Widget" -Wait } # e.g. -Widget "prayer S", unless there is one
Start-Process "$dir\scenery.exe" '--background'
'Scenery is installed and running. Long-press the desktop, or press Ctrl+Alt+W.'
