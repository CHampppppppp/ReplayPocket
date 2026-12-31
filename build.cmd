@echo off
setlocal
cd /d "%~dp0"
set "csc=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
set "common=/nologo /platform:x64 /codepage:65001 /optimize+ src\Ui.cs src\Engine.cs src\Cache.cs src\Loopback.cs src\Job.cs src\Displays.cs src\Audio.cs src\Preferences.cs src\Screenshot.cs src\Hotkey.cs"
"%csc%" /target:winexe /win32icon:src\Replay.ico /out:ReplayPocket.exe %common% src\Tray.cs src\Options.cs src\MenuStyle.cs src\Shortcut.cs src\SavedToast.cs
if errorlevel 1 exit /b 1
if /i not "%~1"=="test" exit /b 0
if not exist bin\ffmpeg.exe (
    echo Run get-ffmpeg.cmd first.
    exit /b 1
)
"%csc%" /out:ReplayTest.exe %common% src\Test.cs
if errorlevel 1 exit /b 1
set "dest=test-output\%RANDOM%-%RANDOM%"
ReplayTest.exe "%dest%"
if errorlevel 1 exit /b 1
for %%F in (local\test1.mp4 local\test2.mp4 blocked\test3.mp4) do (
    bin\ffmpeg.exe -v error -xerror -i "%dest%\%%F" -map 0:v -map 0:a -f null - || exit /b 1
)
echo All three synthetic clips decoded successfully.
