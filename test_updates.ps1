param([switch]$Live)
$ErrorActionPreference='Stop'
$csc=@('Framework64','Framework')|ForEach-Object{Join-Path $env:WINDIR "Microsoft.NET\$_\v4.0.30319\csc.exe"}|Where-Object{Test-Path -LiteralPath $_}|Select-Object -First 1
if(!$csc){throw 'C# compiler not found'}
$out=Join-Path $env:TEMP ('stro-updater-test-'+[guid]::NewGuid().ToString('N')+'.exe')
try{
 & $csc /nologo /target:exe "/out:$out" /r:System.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll /r:System.Web.Extensions.dll /r:System.Management.dll "$PSScriptRoot\Deck.cs" "$PSScriptRoot\Features.cs" "$PSScriptRoot\NowPlaying.cs" "$PSScriptRoot\Version.cs" "$PSScriptRoot\tests\ReleaseCheckTests.cs"
 if($LASTEXITCODE -ne 0){throw 'Updater test compilation failed'}
 if($Live){& $out --live}else{& $out}
 if($LASTEXITCODE -ne 0){throw 'Updater checks failed'}
}finally{if(Test-Path -LiteralPath $out){Remove-Item -LiteralPath $out}}
