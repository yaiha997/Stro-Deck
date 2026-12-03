$ErrorActionPreference = 'Stop'
$root = $PSScriptRoot
$exe = Join-Path $root 'Stro-Deck.exe'
$version = [Diagnostics.FileVersionInfo]::GetVersionInfo($exe).FileVersion
if ($version -ne '1.0.4.0') { throw "Expected 1.0.4.0, found $version" }
$files = @('Stro-Deck.exe','System.Runtime.WindowsRuntime.dll','video_relay.py','cast_discovery.py','hls.light.min.js','hls.LICENSE.txt','setup-video.ps1','app.ico','app-256.png','README.md','FrameViewSensor.cpp','build-frameview.ps1')
foreach($name in $files){if(!(Test-Path -LiteralPath (Join-Path $root $name) -PathType Leaf)){throw "Missing $name"}}
$out=Join-Path $root 'release'
New-Item -ItemType Directory -Path $out -Force|Out-Null
$stage=Join-Path ([IO.Path]::GetTempPath()) ('stro-package-'+[guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $stage|Out-Null
try {
  foreach($name in $files){Copy-Item -LiteralPath (Join-Path $root $name) -Destination $stage}
  $zip=Join-Path $out 'Stro-Deck-v1.0.4.zip'
  Compress-Archive -Path (Join-Path $stage '*') -DestinationPath $zip -CompressionLevel Optimal -Force
  $hash=(Get-FileHash -LiteralPath $zip -Algorithm SHA256).Hash.ToLowerInvariant()
  "$hash  Stro-Deck-v1.0.4.zip" | Set-Content -LiteralPath (Join-Path $out 'SHA256SUMS.txt') -Encoding Ascii
  Write-Host "Release ZIP created: $zip"
}finally{Remove-Item -LiteralPath $stage -Recurse -Force}
