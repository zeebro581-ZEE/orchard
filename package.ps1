# The ZIP for rustyfiles' add-on store, and the entry for its list. The release workflow runs this; the ZIP of a release comes from there.
param([string]$Repo = 'OWNER/orchard')
$ErrorActionPreference = 'Stop'; $v = (Get-Content "$PSScriptRoot\VERSION" -Raw).Trim(); $dist = "$PSScriptRoot\dist"; $stage = "$dist\stage"
if (Test-Path $dist) { Remove-Item $dist -Recurse -Force }; New-Item -ItemType Directory $stage | Out-Null
& "$PSScriptRoot\build.ps1" -Out $stage
Copy-Item "$PSScriptRoot\README.md", "$PSScriptRoot\LICENSE", "$PSScriptRoot\THIRD-PARTY.md" $stage
$zip = "$dist\orchard-$v-x64.zip"; Add-Type -AssemblyName System.IO.Compression.FileSystem, System.IO.Compression
$z = [IO.Compression.ZipFile]::Open($zip, 'Create'); try { Get-ChildItem $stage -Recurse -File | ForEach-Object { [void][IO.Compression.ZipFileExtensions]::CreateEntryFromFile($z, $_.FullName, $_.FullName.Substring($stage.Length + 1).Replace('\', '/')) } } finally { $z.Dispose() }
Copy-Item "$PSScriptRoot\orchard.png" "$dist\orchard-256.png"; Remove-Item $stage -Recurse -Force
$e = Get-Content "$PSScriptRoot\docs\entry.json" -Raw -Encoding UTF8 | ConvertFrom-Json; $at = "https://github.com/$Repo/releases/download/v$v"
$e.version = $v; $e.author = $Repo.Split('/')[0]; $e.source = "https://github.com/$Repo"; $e.icon = "$at/orchard-256.png"; $e.files.x64.url = "$at/orchard-$v-x64.zip"; $e.files.x64.sha256 = (Get-FileHash $zip -Algorithm SHA256).Hash.ToLowerInvariant(); $e.files.x64.size = (Get-Item $zip).Length; $e.screenshots = @("https://raw.githubusercontent.com/$Repo/v$v/docs/widgets.png")
[IO.File]::WriteAllText("$dist\addons-entry.json", ($e | ConvertTo-Json -Depth 6), (New-Object Text.UTF8Encoding $false)); Get-ChildItem $dist | ForEach-Object { "$($_.Name)  $([math]::Round($_.Length / 1MB, 1)) MB" }
