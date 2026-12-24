Unicode true
RequestExecutionLevel user
ManifestDPIAware true
ManifestSupportedOS all
!include "nsDialogs.nsh"
!include "LogicLib.nsh"
!include "x64.nsh"
!include "WinVer.nsh"

!define VERSION "1.0.6"
!define APP "ReplayPocket"
!define RUN "Software\Microsoft\Windows\CurrentVersion\Run"
!define ARP "Software\Microsoft\Windows\CurrentVersion\Uninstall\ReplayPocket"
!define WEBSITE "https://github.com/CHampppppppp/ReplayPocket"

LoadLanguageFile "${NSISDIR}\Contrib\Language files\English.nlf"
LoadLanguageFile "${NSISDIR}\Contrib\Language files\SimpChinese.nlf"

LangString SetupTitle ${LANG_ENGLISH} "Install ReplayPocket"
LangString SetupTitle ${LANG_SIMPCHINESE} "安装 ReplayPocket"
LangString RemoveTitle ${LANG_ENGLISH} "Uninstall ReplayPocket"
LangString RemoveTitle ${LANG_SIMPCHINESE} "卸载 ReplayPocket"
LangString InstallButton ${LANG_ENGLISH} "Install and launch"
LangString InstallButton ${LANG_SIMPCHINESE} "安装并启动"
LangString RemoveText ${LANG_ENGLISH} "Save any replays you want to keep, then exit ReplayPocket from the system tray before uninstalling.$\r$\n$\r$\nYour saved videos and settings will be kept."
LangString RemoveText ${LANG_SIMPCHINESE} "卸载前请先保存需要的回放，并从托盘退出 ReplayPocket。$\r$\n$\r$\n已保存的视频和个人设置会保留。"
LangString Busy ${LANG_ENGLISH} "Another installer or uninstaller is already running."
LangString Busy ${LANG_SIMPCHINESE} "已有安装或卸载程序正在运行。"
LangString Unsupported ${LANG_ENGLISH} "ReplayPocket requires 64-bit Windows 10 or later."
LangString Unsupported ${LANG_SIMPCHINESE} "需要 64 位 Windows 10 或更高版本。"
LangString Hotkey ${LANG_ENGLISH} "Press Alt + F10 to save up to 5 minutes of new footage."
LangString Hotkey ${LANG_SIMPCHINESE} "按 Alt + F10 保存新增画面，默认最长 5 分钟。"
LangString Privacy ${LANG_ENGLISH} "ReplayPocket runs in the system tray and continuously records your screen and system audio. The microphone is off by default. You can turn it on in the tray menu."
LangString Privacy ${LANG_SIMPCHINESE} "启动后在托盘运行，持续录制屏幕和系统声音。$\r$\n默认关闭麦克风，可在托盘菜单中调整。"
LangString Startup ${LANG_ENGLISH} "Start ReplayPocket when I sign in to Windows"
LangString Startup ${LANG_SIMPCHINESE} "登录 Windows 时自动启动"
LangString QuitFirst ${LANG_ENGLISH} "Save any replays you want to keep, exit ReplayPocket from the system tray, then try again."
LangString QuitFirst ${LANG_SIMPCHINESE} "请先保存需要的回放，从托盘退出 ReplayPocket，然后重试。"
LangString UpdateFailed ${LANG_ENGLISH} "Could not update the app. Check free disk space and close any apps using these files.$\r$\n$1"
LangString UpdateFailed ${LANG_SIMPCHINESE} "无法更新程序文件。请检查磁盘空间及文件占用情况。$\r$\n$1"
LangString InstallFailed ${LANG_ENGLISH} "Installation did not finish. Please try again."
LangString InstallFailed ${LANG_SIMPCHINESE} "安装未完成，请重试。"
LangString Locked ${LANG_ENGLISH} "Some files are still in use. Exit ReplayPocket and try again."
LangString Locked ${LANG_SIMPCHINESE} "程序文件仍被占用，请退出后重试。"

Name "${APP}"
OutFile "..\dist\ReplayPocket-Setup.exe"
Icon "..\src\Replay.ico"
UninstallIcon "..\src\Replay.ico"
SetCompressor /SOLID lzma
SetCompressorDictSize 16
CRCCheck force
XPStyle on
Caption "$(SetupTitle)"
UninstallCaption "$(RemoveTitle)"
BrandingText " "
SetFont "Segoe UI" 9
InstallButtonText "$(InstallButton)"
AutoCloseWindow true
ShowInstDetails nevershow
ShowUninstDetails nevershow
VIProductVersion "${VERSION}.0"
VIAddVersionKey ProductName "ReplayPocket"
VIAddVersionKey CompanyName "ReplayPocket"
VIAddVersionKey FileDescription "ReplayPocket Setup"
VIAddVersionKey FileVersion "${VERSION}"
VIAddVersionKey ProductVersion "${VERSION}"
VIAddVersionKey LegalCopyright "ReplayPocket contributors"

Var Toggle
Var Auto
Var Img
Var Mutex
Page custom Ready ReadOptions
Page instfiles
UninstallText "$(RemoveText)"
UninstPage uninstConfirm
UninstPage instfiles


!macro SelectLanguage
    ; Keep in sync with Ui.cs. NSIS otherwise matches other Chinese locales by primary language.
    System::Call 'kernel32::GetUserDefaultUILanguage() i .r0'
    ${If} $0 = ${LANG_SIMPCHINESE}
        StrCpy $LANGUAGE ${LANG_SIMPCHINESE}
    ${Else}
        StrCpy $LANGUAGE ${LANG_ENGLISH}
    ${EndIf}
!macroend

!macro Init
    SetShellVarContext current
    SetRegView 64
    StrCpy $INSTDIR "$LOCALAPPDATA\ReplayPocket\app"
    System::Call 'kernel32::CreateMutexW(p 0, i 0, w "Local\ReplayPocket-Setup") p .r0 ?e'
    Pop $1
    StrCpy $Mutex $0
    ${If} $1 = 183
        MessageBox MB_OK|MB_ICONINFORMATION "$(Busy)" /SD IDOK
        SetErrorLevel 2
        Abort
    ${EndIf}
!macroend

Function .onInit
    !insertmacro SelectLanguage
    ${IfNot} ${RunningX64}
    ${OrIfNot} ${AtLeastWin10}
        MessageBox MB_OK|MB_ICONSTOP "$(Unsupported)" /SD IDOK
        Abort
    ${EndIf}
    !insertmacro Init
    StrCpy $Auto ${BST_UNCHECKED}
    ReadRegStr $0 HKCU "${RUN}" "${APP}"
    ${If} $0 != ""
        StrCpy $Auto ${BST_CHECKED}
    ${EndIf}
FunctionEnd

Function un.onInit
    !insertmacro SelectLanguage
    !insertmacro Init
FunctionEnd

Function Ready
    nsDialogs::Create 1018
    Pop $0
    ${If} $0 == error
        Abort
    ${EndIf}
    ${NSD_CreateIcon} 5u 9u 30u 28u ""
    Pop $0
    ${NSD_SetIconFromInstaller} $0 $Img
    ${NSD_CreateLabel} 40u 9u 75% 20u "ReplayPocket"
    Pop $0
    CreateFont $1 "Segoe UI" 15 600
    SendMessage $0 ${WM_SETFONT} $1 1
    ${NSD_CreateLabel} 6u 42u 95% 15u "$(Hotkey)"
    Pop $0
    ${NSD_CreateLabel} 6u 60u 95% 42u "$(Privacy)"
    Pop $0
    ${NSD_CreateCheckbox} 6u 109u 94% 14u "$(Startup)"
    Pop $Toggle
    ${NSD_SetState} $Toggle $Auto
    nsDialogs::Show
    ${NSD_FreeIcon} $Img
FunctionEnd

Function ReadOptions
    ${NSD_GetState} $Toggle $Auto
FunctionEnd

!macro Deploy Mode
    retry:
    nsExec::ExecToStack '"$PLUGINSDIR\Deploy.exe" ${Mode} "$INSTDIR"'
    Pop $0
    Pop $1
    ${If} $0 == 2
        MessageBox MB_RETRYCANCEL|MB_ICONINFORMATION "$(QuitFirst)" /SD IDCANCEL IDRETRY retry
        SetErrorLevel 2
        Quit
    ${ElseIf} $0 != 0
        MessageBox MB_RETRYCANCEL|MB_ICONSTOP "$(UpdateFailed)" /SD IDCANCEL IDRETRY retry
        SetErrorLevel 1
        Quit
    ${EndIf}
!macroend

Section
    InitPluginsDir
    SetOutPath "$PLUGINSDIR"
    File "..\dist\Deploy.exe"
    File "..\ReplayPocket.exe"
    File "..\LICENSE"
    File "..\README.md"
    File "..\README.en.md"
    SetOutPath "$PLUGINSDIR\docs"
    File "..\docs\banner.webp"
    File "..\docs\features-zh.webp"
    File "..\docs\features-en.webp"
    SetOutPath "$PLUGINSDIR\bin"
    File "COPYING.GPLv3"
    File "FFmpeg.txt"
    File "..\bin\ffmpeg.exe"
    SetOutPath "$PLUGINSDIR"
    ClearErrors
    WriteUninstaller "$PLUGINSDIR\Uninstall.exe"
    IfErrors failed
    !insertmacro Deploy install

    SetOutPath "$INSTDIR"
    Delete "$INSTDIR\使用说明.md" ; old name used through v1.0.3
    ClearErrors
    CreateShortcut "$SMPROGRAMS\ReplayPocket.lnk" "$INSTDIR\ReplayPocket.exe"
    WriteRegStr HKCU "${ARP}" "DisplayName" "ReplayPocket"
    WriteRegStr HKCU "${ARP}" "DisplayVersion" "${VERSION}"
    WriteRegStr HKCU "${ARP}" "DisplayIcon" "$INSTDIR\ReplayPocket.exe"
    WriteRegStr HKCU "${ARP}" "Publisher" "ReplayPocket"
    WriteRegStr HKCU "${ARP}" "InstallLocation" "$INSTDIR"
    WriteRegStr HKCU "${ARP}" "URLInfoAbout" "${WEBSITE}"
    WriteRegStr HKCU "${ARP}" "UninstallString" '"$INSTDIR\Uninstall.exe"'
    WriteRegStr HKCU "${ARP}" "QuietUninstallString" '"$INSTDIR\Uninstall.exe" /S'
    WriteRegDWORD HKCU "${ARP}" "NoModify" 1
    WriteRegDWORD HKCU "${ARP}" "NoRepair" 1
    SectionGetSize 0 $0
    WriteRegDWORD HKCU "${ARP}" "EstimatedSize" $0
    IfErrors failed

    ${If} $Auto == ${BST_CHECKED}
        WriteRegStr HKCU "${RUN}" "${APP}" '"$INSTDIR\ReplayPocket.exe"'
        IfErrors failed
    ${Else}
        DeleteRegValue HKCU "${RUN}" "${APP}"
    ${EndIf}
    IfSilent done
    ClearErrors
    Exec '"$INSTDIR\ReplayPocket.exe"'
    IfErrors failed done
    failed:
    MessageBox MB_OK|MB_ICONSTOP "$(InstallFailed)" /SD IDOK
    SetErrorLevel 1
    Quit
    done:
SectionEnd

Section "Uninstall"
    InitPluginsDir
    SetOutPath "$PLUGINSDIR"
    File "..\dist\Deploy.exe"
    !insertmacro Deploy remove
    ClearErrors
    Delete "$INSTDIR\ReplayPocket.exe"
    Delete "$INSTDIR\bin\ffmpeg.exe"
    IfErrors failed
    Delete "$INSTDIR\bin\COPYING.GPLv3"
    Delete "$INSTDIR\bin\FFmpeg.txt"
    Delete "$INSTDIR\README.md"
    Delete "$INSTDIR\README.en.md"
    Delete "$INSTDIR\docs\banner.webp"
    Delete "$INSTDIR\docs\features-zh.webp"
    Delete "$INSTDIR\docs\features-en.webp"
    RMDir "$INSTDIR\docs"
    Delete "$INSTDIR\LICENSE"
    Delete "$SMPROGRAMS\ReplayPocket.lnk"
    ReadRegStr $0 HKCU "${RUN}" "${APP}"
    ${If} $0 == '"$INSTDIR\ReplayPocket.exe"'
        DeleteRegValue HKCU "${RUN}" "${APP}"
    ${EndIf}
    DeleteRegKey HKCU "${ARP}"
    Delete "$INSTDIR\Uninstall.exe"
    RMDir "$INSTDIR\bin"
    RMDir "$INSTDIR"
    Goto done
    failed:
    MessageBox MB_OK|MB_ICONSTOP "$(Locked)" /SD IDOK
    SetErrorLevel 1
    done:
SectionEnd
