$ErrorActionPreference = 'Stop'
$csc = @('Framework64','Framework') | ForEach-Object { Join-Path $env:WINDIR "Microsoft.NET\$_\v4.0.30319\csc.exe" } | Where-Object { Test-Path $_ } | Select-Object -First 1
$out = Join-Path $env:TEMP ('stro-features-test-' + [Guid]::NewGuid().ToString('N') + '.exe')
try {
    & $csc /nologo /target:exe "/out:$out" /r:System.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll /r:System.Web.Extensions.dll /r:System.Management.dll "$PSScriptRoot\Deck.cs" "$PSScriptRoot\NowPlaying.cs" "$PSScriptRoot\Features.cs" "$PSScriptRoot\tests\FeatureTests.cs"
    if ($LASTEXITCODE -ne 0) { throw 'Feature test compilation failed' }
    & $out
    if ($LASTEXITCODE -ne 0) { throw 'Feature tests failed' }
} finally { Remove-Item -LiteralPath $out -Force -ErrorAction SilentlyContinue }
