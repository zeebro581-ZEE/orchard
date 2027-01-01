# Fetches the two parts that are too large for the repository, and checks that they are exactly the ones Scenery was tried with.
$ErrorActionPreference = 'Stop'; $ProgressPreference = 'SilentlyContinue'; [Net.ServicePointManager]::SecurityProtocol = 'Tls12'
function Test-Part($file, $sha) { (Test-Path $file) -and (Get-FileHash $file -Algorithm SHA256).Hash -eq $sha }
$model = "$PSScriptRoot\model\subject.onnx"; $dll = "$PSScriptRoot\lib\onnxruntime.dll"
$modelSha = '60920E99C45464F2BA57BEE2AD08C919A52BBF852739E96947FBB4358C0D964A'; $dllSha = 'F529520505E46BA357E8042BB690F30135B2DF01F5FF674B8D069F8201E091E9'
New-Item -ItemType Directory -Force "$PSScriptRoot\model", "$PSScriptRoot\lib" | Out-Null
if (-not (Test-Part $model $modelSha)) { Invoke-WebRequest 'https://github.com/danielgatis/rembg/releases/download/v0.0.0/isnet-general-use.onnx' -OutFile $model -UseBasicParsing }
if (-not (Test-Part $dll $dllSha)) {
  $zip = Join-Path ([IO.Path]::GetTempPath()) 'scenery-onnxruntime.zip'; Invoke-WebRequest 'https://files.pythonhosted.org/packages/da/50/bcc038601b4c044f07925ac11dc04e8ad4bbea87db9b4b3a2ac0823c6ddb/onnxruntime-1.32.0-cp314-cp314-win_amd64.whl' -OutFile $zip -UseBasicParsing
  Add-Type -AssemblyName System.IO.Compression.FileSystem; $z = [IO.Compression.ZipFile]::OpenRead($zip)
  try { [IO.Compression.ZipFileExtensions]::ExtractToFile($z.GetEntry('onnxruntime/capi/onnxruntime.dll'), $dll, $true) } finally { $z.Dispose() }; Remove-Item $zip
}
if (-not (Test-Part $model $modelSha)) { throw 'subject.onnx is not the expected file' }; if (-not (Test-Part $dll $dllSha)) { throw 'onnxruntime.dll is not the expected file' }
'Parts are here and checked.'
