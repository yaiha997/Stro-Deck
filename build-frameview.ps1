# Optional local build; NVIDIA SDK files are never redistributed.
$ErrorActionPreference='Stop'
$sdk=Join-Path $env:ProgramFiles 'NVIDIA Corporation\FrameViewSDK\SDK\Public_Release'
if(!(Test-Path (Join-Path $sdk 'FvSDK.h')) -or !(Test-Path (Join-Path $sdk 'FvSDK_x64.lib'))){throw 'Install the official NVIDIA FrameView SDK first.'}
if(!(Get-Command cl.exe -ErrorAction SilentlyContinue)){throw 'Run from an x64 Visual Studio Developer PowerShell with C++ Build Tools installed.'}
Push-Location $PSScriptRoot
try{
 & cl.exe /nologo /EHsc /O2 /MT "/I$sdk" FrameViewSensor.cpp /link "$sdk\FvSDK_x64.lib" /out:FrameViewSensor.exe
 if($LASTEXITCODE -ne 0){throw 'FrameView helper build failed'}
}finally{Pop-Location}
