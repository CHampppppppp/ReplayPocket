@echo off
setlocal
cd /d "%~dp0"
if exist bin\ffmpeg.exe (
    echo bin\ffmpeg.exe already exists. No changes made.
    exit /b 0
)
set "url=https://files.pythonhosted.org/packages/d9/07/73b19acba7237928a8199c5526d9370b842bf51db457c4cbe835d7d2b9cd/imageio_ffmpeg-0.8.2-py3-none-win_amd64.whl"
set "sha=c5d528e1daa9c17c71d7a600c31e1a0983ca739a20dd014159b2b7431b0b1ea7"
set "wheel=%TEMP%\ReplayPocket-%RANDOM%-%RANDOM%.whl"
echo Downloading FFmpeg 9.0.2 from the imageio-ffmpeg Windows package on PyPI...
curl.exe -fSL --retry 2 --connect-timeout 15 "%url%" -o "%wheel%" || goto fail
powershell.exe -NoProfile -Command "$ErrorActionPreference='Stop'; $hash=[Security.Cryptography.SHA256]::Create().ComputeHash([IO.File]::ReadAllBytes($env:wheel)); if ([BitConverter]::ToString($hash).Replace('-','') -ne $env:sha) {throw 'Checksum mismatch'}; $null=[Reflection.Assembly]::LoadWithPartialName('System.IO.Compression.FileSystem'); $z=[IO.Compression.ZipFile]::OpenRead($env:wheel); try { $null=[IO.Directory]::CreateDirectory('bin'); $entry=$z.GetEntry('imageio_ffmpeg/binaries/ffmpeg-win-x86_64-v9.0.2.exe'); [IO.Compression.ZipFileExtensions]::ExtractToFile($entry,'bin\ffmpeg.exe',$false) } finally { $z.Dispose() }"
if errorlevel 1 goto fail
del "%wheel%"
echo Ready. Start ReplayPocket.exe to begin buffering.
exit /b 0
:fail
if exist "%wheel%" del "%wheel%"
echo Download or verification failed. See README.md for manual setup.
pause
exit /b 1
