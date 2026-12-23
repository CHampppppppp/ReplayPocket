Unicode true
RequestExecutionLevel user
ManifestDPIAware true
ManifestSupportedOS all
!include "nsDialogs.nsh"
!include "LogicLib.nsh"
!include "x64.nsh"
!include "WinVer.nsh"

!define VERSION "1.0.0"
!define APP "ReplayPocket"
!define RUN "Software\Microsoft\Windows\CurrentVersion\Run"
!define ARP "Software\Microsoft\Windows\CurrentVersion\Uninstall\ReplayPocket"
!define WEBSITE "https://github.com/CHampppppppp/ReplayPocket"

Name "${APP}"
OutFile "..\dist\ReplayPocket-Setup.exe"
Icon "..\src\Replay.ico"
UninstallIcon "..\src\Replay.ico"
SetCompressor /SOLID lzma
SetCompressorDictSize 16
CRCCheck force
XPStyle on
Caption "安装 ReplayPocket"
UninstallCaption "卸载 ReplayPocket"
BrandingText " "
SetFont "Microsoft YaHei UI" 9
InstallButtonText "安装并启动"
AutoCloseWindow true
ShowInstDetails nevershow
ShowUninstDetails nevershow
VIProductVersion "${VERSION}.0"
VIAddVersionKey ProductName "ReplayPocket"
VIAddVersionKey CompanyName "ReplayPocket"
VIAddVersionKey FileDescription "ReplayPocket 安装程序"
VIAddVersionKey FileVersion "${VERSION}"
VIAddVersionKey ProductVersion "${VERSION}"
VIAddVersionKey LegalCopyright "ReplayPocket contributors"

Var Toggle
Var Auto
Var Img
Var Mutex
Page custom Ready ReadOptions
Page instfiles
UninstallText "卸载前请先保存需要的回放，并从托盘退出 ReplayPocket。$\r$\n$\r$\n已保存的视频和个人设置会保留。"
UninstPage uninstConfirm
UninstPage instfiles
LoadLanguageFile "${NSISDIR}\Contrib\Language files\SimpChinese.nlf"

!macro Init
    SetShellVarContext current
    SetRegView 64
    StrCpy $INSTDIR "$LOCALAPPDATA\ReplayPocket\app"
    System::Call 'kernel32::CreateMutexW(p 0, i 0, w "Local\ReplayPocket-Setup") p .r0 ?e'
    Pop $1
    StrCpy $Mutex $0
    ${If} $1 = 183
        MessageBox MB_OK|MB_ICONINFORMATION "已有安装或卸载程序正在运行。" /SD IDOK
        SetErrorLevel 2
        Abort
    ${EndIf}
!macroend

Function .onInit
    ${IfNot} ${RunningX64}
    ${OrIfNot} ${AtLeastWin10}
        MessageBox MB_OK|MB_ICONSTOP "需要 64 位 Windows 10 或更高版本。" /SD IDOK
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
    ${NSD_CreateLabel} 6u 42u 95% 15u "默认按 Alt + F10 保存最近 5 分钟的回放。"
    Pop $0
    ${NSD_CreateLabel} 6u 60u 95% 28u "启动后在托盘运行，持续缓存屏幕和系统声音。$\r$\n默认关闭麦克风，可在托盘菜单中调整。"
    Pop $0
    ${NSD_CreateCheckbox} 6u 104u 94% 14u "登录 Windows 时自动启动"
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
        MessageBox MB_RETRYCANCEL|MB_ICONINFORMATION "请先保存需要的回放，从托盘退出 ReplayPocket，然后重试。" /SD IDCANCEL IDRETRY retry
        SetErrorLevel 2
        Quit
    ${ElseIf} $0 != 0
        MessageBox MB_RETRYCANCEL|MB_ICONSTOP "无法更新程序文件。请检查磁盘空间及文件占用情况。$\r$\n$1" /SD IDCANCEL IDRETRY retry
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
    File /oname=使用说明.md "..\README.md"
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
    MessageBox MB_OK|MB_ICONSTOP "安装未完成，请重试。" /SD IDOK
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
    Delete "$INSTDIR\使用说明.md"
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
    MessageBox MB_OK|MB_ICONSTOP "程序文件仍被占用，请退出后重试。" /SD IDOK
    SetErrorLevel 1
    done:
SectionEnd
