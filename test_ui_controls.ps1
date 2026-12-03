$ErrorActionPreference = 'Stop'
$csc = @('Framework64','Framework') | ForEach-Object { Join-Path $env:WINDIR "Microsoft.NET\$_\v4.0.30319\csc.exe" } | Where-Object { Test-Path $_ } | Select-Object -First 1
$out = Join-Path $env:TEMP ('stro-ui-test-' + [Guid]::NewGuid().ToString('N') + '.exe')
try {
    & $csc /nologo /target:exe "/out:$out" /r:System.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll "$PSScriptRoot\Ui.cs" "$PSScriptRoot\tests\UiControlTests.cs"
    if ($LASTEXITCODE -ne 0) { throw 'UI test compilation failed' }
    & $out
    if ($LASTEXITCODE -ne 0) { throw 'UI control test failed' }
} finally { Remove-Item -LiteralPath $out -Force -ErrorAction SilentlyContinue }
