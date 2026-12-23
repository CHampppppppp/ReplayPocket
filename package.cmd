@echo off
setlocal
cd /d "%~dp0"
if not defined MAKENSIS set "MAKENSIS=makensis.exe"
if not exist ReplayPocket.exe (
    echo Run build.cmd first.
    exit /b 1
)
if not exist bin\ffmpeg.exe (
    echo Run get-ffmpeg.cmd first.
    exit /b 1
)
powershell.exe -NoProfile -Command "$ErrorActionPreference='Stop'; $inputFile=[IO.File]::OpenRead('bin\ffmpeg.exe'); try{$sha=[BitConverter]::ToString([Security.Cryptography.SHA256]::Create().ComputeHash($inputFile)).Replace('-','')} finally{$inputFile.Dispose()}; if($sha -ne '3256173F3F8BFFD7DF12227C68ADF68025EDB1832273A9530688A7BB1ED8EDEC'){throw 'Use the pinned FFmpeg binary from get-ffmpeg.cmd.'}"
if errorlevel 1 exit /b 1
if not exist dist mkdir dist
"%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /platform:x64 /codepage:65001 /optimize+ /out:dist\Deploy.exe setup\Deploy.cs
if errorlevel 1 exit /b 1
"%MAKENSIS%" /V2 /INPUTCHARSET UTF8 setup\Setup.nsi
if errorlevel 1 exit /b 1
echo Built dist\ReplayPocket-Setup.exe
