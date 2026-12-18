Unicode true
!define APP "GPU Rescue"
!define VER "1.1.8"
!define UNKEY "Software\Microsoft\Windows\CurrentVersion\Uninstall\${APP}"

!include "MUI2.nsh"
!include "LogicLib.nsh"
Name "${APP}"
OutFile "build/GPU_Rescue_Setup.exe"
InstallDir "$PROGRAMFILES64\${APP}"
RequestExecutionLevel admin
SetCompressor /SOLID lzma
BrandingText "${APP} ${VER}"

VIProductVersion "1.1.8.0"
VIAddVersionKey "ProductName" "${APP}"
VIAddVersionKey "FileDescription" "${APP} Setup"
VIAddVersionKey "FileVersion" "${VER}"
VIAddVersionKey "LegalCopyright" "${APP}"

!define MUI_ICON "build/app.ico"
!define MUI_UNICON "build/app.ico"
!define MUI_ABORTWARNING
!define MUI_FINISHPAGE_RUN "$INSTDIR\GpuRescue.exe"

!insertmacro MUI_PAGE_WELCOME
!insertmacro MUI_PAGE_DIRECTORY
!insertmacro MUI_PAGE_INSTFILES
!insertmacro MUI_PAGE_FINISH
!insertmacro MUI_UNPAGE_CONFIRM
!insertmacro MUI_UNPAGE_INSTFILES
!insertmacro MUI_LANGUAGE "English"
!insertmacro MUI_LANGUAGE "Russian"

Function .onInit
  SetRegView 64
  ; upgrade: reuse the folder of the existing installation
  ReadRegStr $0 HKLM "${UNKEY}" "InstallLocation"
  ${If} $0 != ""
    StrCpy $INSTDIR $0
  ${EndIf}
  ; English is preselected; Russian can be chosen in the dialog
  IfSilent +3
  StrCpy $LANGUAGE ${LANG_ENGLISH}
  !insertmacro MUI_LANGDLL_DISPLAY
FunctionEnd

Function un.onInit
  SetRegView 64
  ReadRegStr $0 HKLM "${UNKEY}" "NSIS:Language"
  ${If} $0 != ""
    StrCpy $LANGUAGE $0
  ${EndIf}
FunctionEnd

Section "Install"
  SetRegView 64
  SetShellVarContext all
  ; close the running copy (and the autostart task) and make sure the old file is really gone before copying
  nsExec::Exec 'schtasks /End /TN "GPU Rescue"'
  nsExec::Exec 'taskkill /F /T /IM GpuRescue.exe'
  Sleep 1500
  Delete "$INSTDIR\GpuRescue.exe"
  ${If} ${FileExists} "$INSTDIR\GpuRescue.exe"
    nsExec::Exec 'taskkill /F /T /IM GpuRescue.exe'
    Sleep 3000
    Delete "$INSTDIR\GpuRescue.exe"
  ${EndIf}
  ${If} ${FileExists} "$INSTDIR\GpuRescue.exe"
    MessageBox MB_OK|MB_ICONSTOP "Cannot replace GpuRescue.exe (the old version is still running). Exit GPU Rescue from the tray menu and run setup again."
    Abort
  ${EndIf}
  SetOutPath "$INSTDIR"
  File "build/GpuRescue.exe"
  WriteUninstaller "$INSTDIR\Uninstall.exe"

  CreateDirectory "$SMPROGRAMS\${APP}"
  CreateShortcut "$SMPROGRAMS\${APP}\${APP}.lnk" "$INSTDIR\GpuRescue.exe"
  CreateShortcut "$SMPROGRAMS\${APP}\Uninstall ${APP}.lnk" "$INSTDIR\Uninstall.exe"

  WriteRegStr HKLM "${UNKEY}" "DisplayName" "${APP}"
  WriteRegStr HKLM "${UNKEY}" "DisplayVersion" "${VER}"
  WriteRegStr HKLM "${UNKEY}" "Publisher" "${APP}"
  WriteRegStr HKLM "${UNKEY}" "DisplayIcon" "$INSTDIR\GpuRescue.exe"
  WriteRegStr HKLM "${UNKEY}" "InstallLocation" "$INSTDIR"
  WriteRegStr HKLM "${UNKEY}" "UninstallString" '"$INSTDIR\Uninstall.exe"'
  WriteRegStr HKLM "${UNKEY}" "QuietUninstallString" '"$INSTDIR\Uninstall.exe" /S'
  WriteRegDWORD HKLM "${UNKEY}" "NoModify" 1
  WriteRegDWORD HKLM "${UNKEY}" "NoRepair" 1
  WriteRegDWORD HKLM "${UNKEY}" "EstimatedSize" 400

  ; remember the UI language for the app (only on first install; settings of an existing install are kept)
  ReadRegStr $1 HKLM "SOFTWARE\${APP}" "Language"
  ${If} $1 == ""
    ${If} $LANGUAGE == ${LANG_RUSSIAN}
      WriteRegStr HKLM "SOFTWARE\${APP}" "Language" "ru"
    ${Else}
      WriteRegStr HKLM "SOFTWARE\${APP}" "Language" "en"
    ${EndIf}
  ${EndIf}
  WriteRegStr HKLM "${UNKEY}" "NSIS:Language" "$LANGUAGE"

  nsExec::Exec '"$INSTDIR\GpuRescue.exe" --enable-autostart'
SectionEnd

Section "Uninstall"
  SetRegView 64
  SetShellVarContext all
  nsExec::Exec '"$INSTDIR\GpuRescue.exe" --disable-autostart'
  nsExec::Exec '"$INSTDIR\GpuRescue.exe" --restore-wu'
  nsExec::Exec '"$INSTDIR\GpuRescue.exe" --disable-resume'
  nsExec::Exec 'taskkill /F /IM GpuRescue.exe'
  Sleep 600
  Delete "$INSTDIR\GpuRescue.exe"
  Delete "$INSTDIR\Uninstall.exe"
  RMDir "$INSTDIR"
  Delete "$SMPROGRAMS\${APP}\*.lnk"
  RMDir "$SMPROGRAMS\${APP}"
  DeleteRegKey HKLM "${UNKEY}"
  DeleteRegKey HKLM "SOFTWARE\${APP}"
  RMDir /r "$APPDATA\${APP}"
SectionEnd
