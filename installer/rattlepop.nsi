Unicode true

!include "LogicLib.nsh"
!include "MUI2.nsh"

!ifndef APP_VERSION
  !error "APP_VERSION must be supplied by build.ps1."
!endif

!define APP_NAME "rattlepop"
!define APP_PUBLISHER "Jamir-boop"
!define APP_WEBSITE "https://rattlepop.click"
!define APP_UNINSTALL_KEY "Software\Microsoft\Windows\CurrentVersion\Uninstall\{B26D41E8-024D-42A1-8387-E6FDD9F27A8D}"
!define LEGACY_UNINSTALL_KEY "Software\Microsoft\Windows\CurrentVersion\Uninstall\083d395670c91532"
!define LEGACY_EXECUTABLE_PREFIX "rundll32.exe "
!define LEGACY_UNINSTALL_PREFIX "rundll32.exe dfshim.dll,ShArpMaintain "
!define LEGACY_UNINSTALL_SUFFIX ", Culture=neutral, PublicKeyToken=bb28a89d41244a68, processorArchitecture=msil"

!cd "${__FILEDIR__}"

Name "${APP_NAME} ${APP_VERSION}"
OutFile "..\dist\rattlepop-setup-${APP_VERSION}.exe"
InstallDir "$LOCALAPPDATA\Programs\rattlepop"
InstallDirRegKey HKCU "Software\Jamir-boop\rattlepop" "InstallDir"
RequestExecutionLevel user
SetCompressor /SOLID lzma
BrandingText "rattlepop"
Icon "..\rattlepop\Resources\icon.ico"
UninstallIcon "..\rattlepop\Resources\icon.ico"

VIProductVersion "${APP_VERSION}.0"
VIAddVersionKey /LANG=1033 "ProductName" "rattlepop"
VIAddVersionKey /LANG=1033 "ProductVersion" "${APP_VERSION}"
VIAddVersionKey /LANG=1033 "FileVersion" "${APP_VERSION}"
VIAddVersionKey /LANG=1033 "CompanyName" "${APP_PUBLISHER}"
VIAddVersionKey /LANG=1033 "FileDescription" "rattlepop installer"
VIAddVersionKey /LANG=1033 "LegalCopyright" "Copyright (c) 2026 ${APP_PUBLISHER}"

!define MUI_ICON "..\rattlepop\Resources\icon.ico"
!define MUI_UNICON "..\rattlepop\Resources\icon.ico"
!define MUI_ABORTWARNING
!define MUI_FINISHPAGE_RUN "$INSTDIR\rattlepop.exe"
!define MUI_FINISHPAGE_RUN_PARAMETERS "--show-settings"
!define MUI_FINISHPAGE_RUN_TEXT "Start rattlepop"

!define MUI_PAGE_CUSTOMFUNCTION_PRE SkipPageOnUpgrade
!insertmacro MUI_PAGE_LICENSE "..\LICENSE.txt"
!define MUI_PAGE_CUSTOMFUNCTION_PRE SkipPageOnUpgrade
!insertmacro MUI_PAGE_COMPONENTS
!insertmacro MUI_PAGE_INSTFILES
!insertmacro MUI_PAGE_FINISH

!insertmacro MUI_UNPAGE_CONFIRM
!insertmacro MUI_UNPAGE_INSTFILES

!insertmacro MUI_LANGUAGE "English"

Var IsUpgrade

Function .onInit
  StrCpy $IsUpgrade 0
  ReadRegStr $0 HKCU "${APP_UNINSTALL_KEY}" "UninstallString"
  ${If} $0 != ""
    StrCpy $IsUpgrade 1
  ${EndIf}

  StrCpy $0 0
  SetRegView 64
  ReadRegDWORD $0 HKLM "SOFTWARE\Microsoft\NET Framework Setup\NDP\v4\Full" "Release"
  SetRegView 32
  ${If} $0 < 461808
    IfSilent dotnet_silent dotnet_prompt

dotnet_silent:
    DetailPrint "rattlepop requires Microsoft .NET Framework 4.7.2 or later."
    Abort

dotnet_prompt:
    MessageBox MB_OK|MB_ICONSTOP "rattlepop requires Microsoft .NET Framework 4.7.2 or later. The official download page will open now."
    ExecShell "open" "https://dotnet.microsoft.com/en-us/download/dotnet-framework/net472"
    Abort
  ${EndIf}
FunctionEnd

Function SkipPageOnUpgrade
  ${If} $IsUpgrade == 1
    Abort
  ${EndIf}
FunctionEnd

Function MigrateLegacyClickOnce
  ReadRegStr $2 HKCU "${LEGACY_UNINSTALL_KEY}" "UninstallString"
  StrLen $3 "${LEGACY_UNINSTALL_PREFIX}"
  StrCpy $0 $2 $3
  StrLen $4 "${LEGACY_UNINSTALL_SUFFIX}"
  IntOp $5 0 - $4
  StrCpy $1 $2 $4 $5
  ${If} $0 != "${LEGACY_UNINSTALL_PREFIX}"
  ${OrIf} $1 != "${LEGACY_UNINSTALL_SUFFIX}"
    Return
  ${EndIf}

  IfSilent legacy_silent legacy_prompt

legacy_silent:
  DetailPrint "Remove the previous ClickOnce installation before a silent rattlepop install."
  Abort

legacy_prompt:
  MessageBox MB_YESNO|MB_ICONQUESTION "A previous version must be removed before rattlepop is installed. Remove it now?" IDYES legacy_remove IDNO legacy_cancel

legacy_remove:
  DetailPrint "Removing the previous ClickOnce version..."
  StrLen $3 "${LEGACY_EXECUTABLE_PREFIX}"
  StrCpy $2 $2 "" $3
  SetDetailsPrint none
  ExecWait '"$SYSDIR\rundll32.exe" $2' $5
  SetDetailsPrint lastused
  ReadRegStr $0 HKCU "${LEGACY_UNINSTALL_KEY}" "UninstallString"
  ${If} $0 != ""
    MessageBox MB_OK|MB_ICONSTOP "The previous version was not removed. Remove it from Windows Apps & features, then run this installer again."
    Abort
  ${EndIf}
  Return

legacy_cancel:
  Abort
FunctionEnd

Function WaitForAppFileUnlock
  Push $0
  Push $1
  StrCpy $0 40

app_unlock_retry:
  ClearErrors
  FileOpen $1 "$INSTDIR\rattlepop.exe" a
  IfErrors app_unlock_locked app_unlock_ready

app_unlock_locked:
  IntOp $0 $0 - 1
  IntCmp $0 0 app_unlock_timeout app_unlock_timeout app_unlock_wait

app_unlock_wait:
  Sleep 250
  Goto app_unlock_retry

app_unlock_ready:
  FileClose $1
  Pop $1
  Pop $0
  Return

app_unlock_timeout:
  Pop $1
  Pop $0
  MessageBox MB_OK|MB_ICONSTOP "rattlepop could not close. Exit it from the notification area, then run the installer again."
  Abort
FunctionEnd

Section "rattlepop (required)" SEC_APP
  SectionIn RO

  Call MigrateLegacyClickOnce

  ${If} $IsUpgrade == 1
  ${AndIf} ${FileExists} "$INSTDIR\rattlepop.exe"
    DetailPrint "Closing rattlepop..."
    ExecWait '"$INSTDIR\rattlepop.exe" --shutdown'
    Call WaitForAppFileUnlock
  ${EndIf}

  SetOutPath "$INSTDIR"
  File "..\rattlepop\bin\Release\rattlepop.exe"
  File "..\rattlepop\bin\Release\rattlepop.exe.config"
  File "..\rattlepop\bin\Release\Gma.System.MouseKeyHook.dll"
  File "..\LICENSE.txt"
  File "..\THIRD-PARTY-NOTICES.txt"

  RMDir /r "$INSTDIR\Resources\CursorCollections"
  SetOutPath "$INSTDIR\Resources\CursorCollections"
  File /r "..\rattlepop\bin\Release\Resources\CursorCollections\*.*"

  SetOutPath "$INSTDIR"
  WriteUninstaller "$INSTDIR\uninstall.exe"
  WriteRegStr HKCU "Software\Jamir-boop\rattlepop" "InstallDir" "$INSTDIR"
  WriteRegStr HKCU "${APP_UNINSTALL_KEY}" "DisplayName" "rattlepop"
  WriteRegStr HKCU "${APP_UNINSTALL_KEY}" "DisplayVersion" "${APP_VERSION}"
  WriteRegStr HKCU "${APP_UNINSTALL_KEY}" "Publisher" "${APP_PUBLISHER}"
  WriteRegStr HKCU "${APP_UNINSTALL_KEY}" "URLInfoAbout" "${APP_WEBSITE}"
  WriteRegStr HKCU "${APP_UNINSTALL_KEY}" "HelpLink" "${APP_WEBSITE}/support"
  WriteRegStr HKCU "${APP_UNINSTALL_KEY}" "DisplayIcon" "$INSTDIR\rattlepop.exe"
  WriteRegStr HKCU "${APP_UNINSTALL_KEY}" "InstallLocation" "$INSTDIR"
  WriteRegStr HKCU "${APP_UNINSTALL_KEY}" "UninstallString" "$\"$INSTDIR\uninstall.exe$\""
  WriteRegDWORD HKCU "${APP_UNINSTALL_KEY}" "NoModify" 1
  WriteRegDWORD HKCU "${APP_UNINSTALL_KEY}" "NoRepair" 1

  CreateShortcut "$SMPROGRAMS\rattlepop.lnk" "$INSTDIR\rattlepop.exe"
SectionEnd

Section /o "Desktop shortcut" SEC_DESKTOP
  CreateShortcut "$DESKTOP\rattlepop.lnk" "$INSTDIR\rattlepop.exe"
SectionEnd

Section /o "Run rattlepop when I sign in" SEC_STARTUP
  WriteRegStr HKCU "Software\Microsoft\Windows\CurrentVersion\Run" "rattlepop" "$\"$INSTDIR\rattlepop.exe$\" --autostart"
SectionEnd

Section "Uninstall"
  IfFileExists "$INSTDIR\rattlepop.exe" 0 uninstall_app_closed
  ExecWait '"$INSTDIR\rattlepop.exe" --shutdown'
  ClearErrors
  ExecWait '"$INSTDIR\rattlepop.exe" --deactivate-and-exit' $0
  ${If} ${Errors}
    DetailPrint "License deactivation could not be started; local activation was retained."
  ${ElseIf} $0 != 0
    DetailPrint "License deactivation failed with exit code $0; local activation was retained."
  ${EndIf}

uninstall_app_closed:
  Delete "$SMPROGRAMS\rattlepop.lnk"
  Delete "$DESKTOP\rattlepop.lnk"
  DeleteRegValue HKCU "Software\Microsoft\Windows\CurrentVersion\Run" "rattlepop"

  Delete "$INSTDIR\rattlepop.exe"
  Delete "$INSTDIR\rattlepop.exe.config"
  Delete "$INSTDIR\Gma.System.MouseKeyHook.dll"
  Delete "$INSTDIR\LICENSE.txt"
  Delete "$INSTDIR\THIRD-PARTY-NOTICES.txt"
  Delete "$INSTDIR\uninstall.exe"
  RMDir /r "$INSTDIR\Resources"
  RMDir "$INSTDIR"

  DeleteRegKey HKCU "${APP_UNINSTALL_KEY}"
  DeleteRegKey HKCU "Software\Jamir-boop\rattlepop"
SectionEnd
