Unicode true
!include "MUI2.nsh"
Name "Rust Server"
OutFile "dist/RustServer.exe"
InstallDir "$LOCALAPPDATA\Programs\Rust Server"
RequestExecutionLevel user
SetCompressor /SOLID lzma
!define MUI_ICON "icon.ico"
!define MUI_UNICON "icon.ico"
!define MUI_INSTFILESPAGE_COLORS "DEDBD6 1A1A1A"
!define MUI_FINISHPAGE_NOAUTOCLOSE
!define MUI_PAGE_HEADER_TEXT "Installing Rust Server"
!define MUI_PAGE_HEADER_SUBTEXT "by BottleOfLean. Rust Server opens when this finishes and walks you through the rest."
!insertmacro MUI_PAGE_INSTFILES
!insertmacro MUI_UNPAGE_CONFIRM
!insertmacro MUI_UNPAGE_INSTFILES
!insertmacro MUI_LANGUAGE "English"
VIProductVersion "0.2.0.0"
VIAddVersionKey "ProductName" "Rust Server"
VIAddVersionKey "FileDescription" "Rust Server installer"
VIAddVersionKey "CompanyName" "BottleOfLean"
VIAddVersionKey "FileVersion" "0.2.0"
VIAddVersionKey "ProductVersion" "0.2.0"
VIAddVersionKey "LegalCopyright" "BottleOfLean"

Section "Install"
  nsExec::Exec 'taskkill /IM "Rust Server.exe" /F'
  Sleep 800
  SetOutPath "$INSTDIR"
  File /r "dist/win-unpacked/*.*"
  WriteUninstaller "$INSTDIR\Uninstall Rust Server.exe"
  CreateShortCut "$DESKTOP\Rust Server.lnk" "$INSTDIR\Rust Server.exe"
  CreateShortCut "$SMPROGRAMS\Rust Server.lnk" "$INSTDIR\Rust Server.exe"
  WriteRegStr HKCU "Software\Microsoft\Windows\CurrentVersion\Uninstall\RustServer" "DisplayName" "Rust Server"
  WriteRegStr HKCU "Software\Microsoft\Windows\CurrentVersion\Uninstall\RustServer" "DisplayIcon" "$INSTDIR\Rust Server.exe"
  WriteRegStr HKCU "Software\Microsoft\Windows\CurrentVersion\Uninstall\RustServer" "Publisher" "BottleOfLean"
  WriteRegStr HKCU "Software\Microsoft\Windows\CurrentVersion\Uninstall\RustServer" "DisplayVersion" "0.2.0"
  WriteRegStr HKCU "Software\Microsoft\Windows\CurrentVersion\Uninstall\RustServer" "UninstallString" '"$INSTDIR\Uninstall Rust Server.exe"'
  WriteRegDWORD HKCU "Software\Microsoft\Windows\CurrentVersion\Uninstall\RustServer" "NoModify" 1
  WriteRegDWORD HKCU "Software\Microsoft\Windows\CurrentVersion\Uninstall\RustServer" "NoRepair" 1
  Exec '"$INSTDIR\Rust Server.exe"'
  SetAutoClose true
SectionEnd

Section "Uninstall"
  nsExec::Exec 'taskkill /IM "Rust Server.exe" /F'
  Sleep 800
  Delete "$DESKTOP\Rust Server.lnk"
  Delete "$SMPROGRAMS\Rust Server.lnk"
  RMDir /r "$INSTDIR"
  DeleteRegKey HKCU "Software\Microsoft\Windows\CurrentVersion\Uninstall\RustServer"
  DeleteRegValue HKCU "Software\Microsoft\Windows\CurrentVersion\Run" "com.bottleoflean.rustserver"
SectionEnd
