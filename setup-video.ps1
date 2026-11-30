$ErrorActionPreference = 'Stop'
if (-not (Get-Command py.exe -ErrorAction SilentlyContinue)) {
    winget install --id Python.Python.3.12 -e --accept-package-agreements --accept-source-agreements
    if ($LASTEXITCODE -ne 0) { throw 'Python installation failed. Install Python 3 with its launcher and reopen PowerShell.' }
}
if (-not (Get-Command ffmpeg.exe -ErrorAction SilentlyContinue)) {
    winget install --id Gyan.FFmpeg -e --accept-package-agreements --accept-source-agreements
    if ($LASTEXITCODE -ne 0) { throw 'FFmpeg installation failed.' }
}
if (-not (Get-Command py.exe -ErrorAction SilentlyContinue)) { throw 'Reopen PowerShell to refresh PATH, then rerun this script.' }
py -3 -m pip install --upgrade yt-dlp
if ($LASTEXITCODE -ne 0) { throw 'yt-dlp installation failed.' }
Write-Host 'Restart Stro-Deck after installing the video tools.'
