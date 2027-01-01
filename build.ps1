# Builds orchard.exe with the C# compiler that is part of Windows. Nothing is downloaded.
param([string]$Out = "$PSScriptRoot\build", [string]$Extra = '', [string]$Name = 'orchard', [string]$Main = 'Check')
$ErrorActionPreference = 'Stop'
$fw = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319"; $wpf = "$fw\WPF"
New-Item -ItemType Directory -Force "$Out\fonts" | Out-Null
Copy-Item "$PSScriptRoot\fonts\*.ttf", "$PSScriptRoot\fonts\OFL*.txt" "$Out\fonts"
Copy-Item "$PSScriptRoot\lib\onnxruntime.dll" $Out
New-Item -ItemType Directory -Force "$Out\model" | Out-Null
$m = "$PSScriptRoot\model\subject.onnx"; if ((Test-Path $m) -and -not (Test-Path "$Out\model\subject.onnx")) { Copy-Item $m "$Out\model" }
$a = @('/nologo', '/o+', '/platform:x64', $(if ($Main -eq 'Times') { '/target:exe' } else { '/target:winexe' }), $(if ($Extra) { "/main:Orchard.$Main" } else { '/main:Orchard.App' }), "/out:$Out\$Name.exe", "/win32manifest:$PSScriptRoot\app.manifest",
  "/r:$wpf\PresentationCore.dll", "/r:$wpf\PresentationFramework.dll", "/r:$wpf\WindowsBase.dll", "/r:$wpf\UIAutomationProvider.dll", "/r:$fw\System.Xaml.dll", '/r:System.Drawing.dll', '/r:System.Windows.Forms.dll', '/r:System.Web.Extensions.dll', '/r:System.Management.dll', '/r:Microsoft.CSharp.dll', '/r:System.Core.dll', '/r:System.Data.dll', '/r:System.Xml.dll', "/r:$fw\System.Runtime.dll")
foreach ($w in 'Devices', 'Media', 'Foundation', 'Storage') { $a += "/r:$env:WINDIR\System32\WinMetadata\Windows.$w.winmd" }
if (Test-Path "$PSScriptRoot\orchard.ico") { $a += "/win32icon:$PSScriptRoot\orchard.ico" }
$a += Get-ChildItem "$PSScriptRoot\src\*.cs" | ForEach-Object FullName
if ($Extra) { $a += $Extra }
& "$fw\csc.exe" $a
if ($LASTEXITCODE) { throw 'Build failed' }
