; Static, per-user installer. Test builds redirect *all* shell paths and the uninstall registration.
Unicode true
RequestExecutionLevel user
ManifestDPIAware true
SetCompressor /SOLID lzma
SetCompressorDictSize 16
!include "MUI2.nsh"
!include "x64.nsh"
!include "LogicLib.nsh"
!include "FileFunc.nsh"

!ifdef TestRoot
  !define Home "${TestRoot}\app"
  !define Programs "${TestRoot}\start"
  !define Desk "${TestRoot}\desktop"
  !define ProductKey "JingYu.SmokeTest.65d447ee"
  !define Mutex "Local\JingYu.SmokeTest.65d447ee"
  OutFile "test-setup.exe"
!else
  !define Home "$LOCALAPPDATA\Programs\JingYu"
  !define Programs "$SMPROGRAMS"
  !define Desk "$DESKTOP"
  !define ProductKey "JingYu.Focus.23dcc88b"
  !define Mutex "Local\JingYuStudyBoard.v1"
  OutFile "静屿安装包.exe"
!endif
!define RegPath "Software\Microsoft\Windows\CurrentVersion\Uninstall\${ProductKey}"
!define Shortcut "静屿 · 专注空间.lnk"
!define Version "4.1.0"
Name "静屿"
Caption "安装静屿"
UninstallCaption "卸载静屿"
InstallDir "${Home}"
BrandingText "静屿    /    ${Version}"
VIProductVersion "4.1.0.0"
VIAddVersionKey /LANG=2052 "ProductName" "静屿"
VIAddVersionKey /LANG=2052 "ProductVersion" "${Version}"
VIAddVersionKey /LANG=2052 "FileDescription" "静屿 · 安装程序"
VIAddVersionKey /LANG=2052 "FileVersion" "${Version}"
VIAddVersionKey /LANG=2052 "LegalCopyright" "静屿"
VIAddVersionKey /LANG=2052 "OriginalFilename" "静屿安装包.exe"

; Keep the native setup icons and both shell links in sync with the WPF executable.
; A fresh versioned filename lets Explorer distinguish the mark from older cached icons.
!define IconSource "${AppDir}\app.ico"
!define IconFile "JingYu-${Version}.ico"
!define MUI_ICON "${IconSource}"
!define MUI_UNICON "${IconSource}"
!define MUI_WELCOMEFINISHPAGE_BITMAP "banner.bmp"
!define MUI_UNWELCOMEFINISHPAGE_BITMAP "banner.bmp"
!define MUI_ABORTWARNING
!define MUI_WELCOMEPAGE_TITLE "欢迎使用静屿 4.1"
!define MUI_WELCOMEPAGE_TEXT "从 6 类学习模式中选择一种，快速创建学习计划。$\r$\n$\r$\n静屿 2.0、3.0 和 4.0 均可直接升级。个人设置和专注记录会保留在本机。$\r$\n$\r$\n静屿仅为当前用户安装，无需管理员权限。"
!insertmacro MUI_PAGE_WELCOME
!define MUI_COMPONENTSPAGE_TEXT_TOP "选择是否创建桌面快捷方式。你也可以从开始菜单打开静屿。"
!insertmacro MUI_PAGE_COMPONENTS
!insertmacro MUI_PAGE_INSTFILES
!define MUI_FINISHPAGE_TITLE "静屿已安装"
!define MUI_FINISHPAGE_TEXT "试试快速创建学习计划，选好学习时要用的应用。首次使用建议先专注 1 分钟。$\r$\n$\r$\n打开静屿后，只有确认开始才会进入专注模式。"
!ifndef TestRoot
  !define MUI_FINISHPAGE_RUN "$INSTDIR\静屿.exe"
  !define MUI_FINISHPAGE_RUN_TEXT "打开静屿"
!endif
!insertmacro MUI_PAGE_FINISH
!define MUI_WELCOMEPAGE_TITLE "卸载静屿"
!define MUI_WELCOMEPAGE_TEXT "将移除静屿程序和安装时创建的快捷方式。你的每周目标、学习计划和专注记录会保留在本机。"
!insertmacro MUI_UNPAGE_WELCOME
!insertmacro MUI_UNPAGE_CONFIRM
!insertmacro MUI_UNPAGE_INSTFILES
!insertmacro MUI_UNPAGE_FINISH
!insertmacro MUI_LANGUAGE "SimpChinese"

!macro Refuse msg
  MessageBox MB_OK|MB_ICONEXCLAMATION "${msg}" /SD IDOK
  SetErrorLevel 2
  Abort
!macroend

; Check the application's own lock, leaving running sessions untouched.
!macro RequireIdle
  System::Call 'kernel32::OpenMutexW(i 0x100000, i 0, w "${Mutex}") p.r8'
  ${If} $8 != 0
    System::Call 'kernel32::CloseHandle(p r8)'
    !insertmacro Refuse "静屿正在运行。请等待专注结束并退出静屿，再重新操作。"
  ${EndIf}
!macroend

!macro Initialize
  SetShellVarContext current
  ${IfNot} ${RunningX64}
    !insertmacro Refuse "此版本需要 64 位 Windows。"
  ${EndIf}
  SetRegView 64
  System::Call 'kernel32::CreateMutexW(p 0,i 0,w "Local\${ProductKey}.Setup") p.r8 ?e'
  Pop $9
  ${If} $9 == 183
    !insertmacro Refuse "另一个安装或卸载窗口正在运行。请先完成该操作。"
  ${EndIf}
  !insertmacro RequireIdle
!macroend

Function .onInit
  !insertmacro Initialize
  StrCpy $INSTDIR "${Home}"
  ReadRegStr $0 HKCU "${RegPath}" "InstallLocation"
  ${If} $0 != "$INSTDIR"
    ${If} ${FileExists} "$INSTDIR\静屿.exe"
    ${OrIf} ${FileExists} "$INSTDIR\Uninstall.exe"
    ${OrIf} ${FileExists} "${Programs}\${Shortcut}"
      !insertmacro Refuse "目标位置已有同名程序或开始菜单快捷方式，请先确认文件归属。"
    ${EndIf}
  ${EndIf}
FunctionEnd

Function un.onInit
  !insertmacro Initialize
  ReadRegStr $0 HKCU "${RegPath}" "InstallLocation"
  ${If} $0 != "$INSTDIR"
  ${OrIf} $0 != "${Home}"
    !insertmacro Refuse "无法确认安装位置，请从当前用户的系统设置中卸载。"
  ${EndIf}
FunctionEnd

Section "静屿和开始菜单快捷方式" Core
  SectionIn RO
  !insertmacro RequireIdle
  SetOutPath "$INSTDIR"
  SetOverwrite on
  File "${AppDir}\静屿.exe"
  File "/oname=${IconFile}" "${IconSource}"
  WriteUninstaller "$INSTDIR\Uninstall.exe"
  CreateDirectory "${Programs}"
  CreateShortcut "${Programs}\${Shortcut}" "$INSTDIR\静屿.exe" "" "$INSTDIR\${IconFile}" 0 SW_SHOWNORMAL "" "打开静屿"
  ; If a previous version owns a shortcut and the user opted out of adding one,
  ; still refresh that existing icon. Never recreate a deleted shortcut here.
  ReadRegDWORD $0 HKCU "${RegPath}" "OwnsDesktopLink"
  ${If} $0 == 1
  ${AndIf} ${FileExists} "${Desk}\${Shortcut}"
    CreateShortcut "${Desk}\${Shortcut}" "$INSTDIR\静屿.exe" "" "$INSTDIR\${IconFile}" 0 SW_SHOWNORMAL "" "打开静屿"
  ${EndIf}
  WriteRegStr HKCU "${RegPath}" "DisplayName" "静屿"
  WriteRegStr HKCU "${RegPath}" "DisplayVersion" "${Version}"
  WriteRegStr HKCU "${RegPath}" "Publisher" "静屿"
  WriteRegStr HKCU "${RegPath}" "InstallLocation" "$INSTDIR"
  WriteRegStr HKCU "${RegPath}" "DisplayIcon" "$INSTDIR\${IconFile},0"
  WriteRegStr HKCU "${RegPath}" "UninstallString" '"$INSTDIR\Uninstall.exe"'
  WriteRegStr HKCU "${RegPath}" "QuietUninstallString" '"$INSTDIR\Uninstall.exe" /S'
  WriteRegDWORD HKCU "${RegPath}" "NoModify" 1
  WriteRegDWORD HKCU "${RegPath}" "NoRepair" 1
  ${GetSize} "$INSTDIR" "/S=0K" $0 $1 $2
  WriteRegDWORD HKCU "${RegPath}" "EstimatedSize" $0
SectionEnd

Section "创建桌面快捷方式" DeskLink
  ReadRegDWORD $0 HKCU "${RegPath}" "OwnsDesktopLink"
  ${IfNot} ${FileExists} "${Desk}\${Shortcut}"
  ${OrIf} $0 == 1
    CreateDirectory "${Desk}"
    ClearErrors
    CreateShortcut "${Desk}\${Shortcut}" "$INSTDIR\静屿.exe" "" "$INSTDIR\${IconFile}" 0 SW_SHOWNORMAL "" "打开静屿"
    ${IfNot} ${Errors}
      WriteRegDWORD HKCU "${RegPath}" "OwnsDesktopLink" 1
    ${EndIf}
  ${Else}
    DetailPrint "已保留现有桌面快捷方式。"
  ${EndIf}
SectionEnd

!insertmacro MUI_FUNCTION_DESCRIPTION_BEGIN
  !insertmacro MUI_DESCRIPTION_TEXT ${Core} "静屿将安装到 $INSTDIR"
  !insertmacro MUI_DESCRIPTION_TEXT ${DeskLink} "在当前用户桌面添加静屿图标。"
!insertmacro MUI_FUNCTION_DESCRIPTION_END

Section "Uninstall"
  !insertmacro RequireIdle
  SetOutPath "$TEMP"
  ClearErrors
  Delete "$INSTDIR\静屿.exe"
  ${If} ${Errors}
    !insertmacro Refuse "程序仍在使用中，请退出静屿后重试。"
  ${EndIf}
  ReadRegDWORD $0 HKCU "${RegPath}" "OwnsDesktopLink"
  ${If} $0 == 1
    Delete "${Desk}\${Shortcut}"
  ${EndIf}
  Delete "${Programs}\${Shortcut}"
  DeleteRegKey HKCU "${RegPath}"
  Delete "$INSTDIR\${IconFile}"
  Delete "$INSTDIR\Uninstall.exe"
  RMDir "$INSTDIR"
SectionEnd
