; Instalator programu Zabezpieczator (NSIS 3, Unicode)
Unicode true
SetCompressor /SOLID lzma

!define NAZWA "Zabezpieczator"
!define WERSJA "1.0.0"
!define SZKOLA "Szkoła Podstawowa Nr 6 im. Michała Elwiro Andriollego"
!define KLUCZ_ODINST "Software\Microsoft\Windows\CurrentVersion\Uninstall\Zabezpieczator"
!define EXE_ZRODLO "..\src\bin\Release\net48\Zabezpieczator.exe"

!include "MUI2.nsh"
!include "x64.nsh"

Name "${NAZWA}"
OutFile "..\Zabezpieczator-Setup.exe"
InstallDir "$PROGRAMFILES64\${NAZWA}"
InstallDirRegKey HKLM "Software\${NAZWA}" "Folder"
RequestExecutionLevel admin
BrandingText "${NAZWA} ${WERSJA} – ${SZKOLA}"

VIProductVersion "${WERSJA}.0"
VIAddVersionKey /LANG=1045 "ProductName" "${NAZWA}"
VIAddVersionKey /LANG=1045 "CompanyName" "${SZKOLA}"
VIAddVersionKey /LANG=1045 "FileDescription" "Instalator programu ${NAZWA}"
VIAddVersionKey /LANG=1045 "FileVersion" "${WERSJA}"
VIAddVersionKey /LANG=1045 "ProductVersion" "${WERSJA}"
VIAddVersionKey /LANG=1045 "LegalCopyright" "2026"

!define MUI_ICON "..\src\zabezpieczator.ico"
!define MUI_UNICON "..\src\zabezpieczator.ico"
!define MUI_ABORTWARNING
!define MUI_WELCOMEPAGE_TITLE "Instalator programu Zabezpieczator"
!define MUI_WELCOMEPAGE_TEXT "Zabezpieczator chroni wybrane foldery przed usunięciem. Uczniowie mogą otwierać pliki, ale nie usuną ani folderu, ani niczego w środku. Usunąć je może tylko administrator.$\r$\n$\r$\n${SZKOLA}$\r$\n$\r$\nKliknij Dalej, aby kontynuować."
!define MUI_FINISHPAGE_RUN "$INSTDIR\Zabezpieczator.exe"
!define MUI_FINISHPAGE_RUN_TEXT "Uruchom Zabezpieczator"

!insertmacro MUI_PAGE_WELCOME
!insertmacro MUI_PAGE_DIRECTORY
!insertmacro MUI_PAGE_COMPONENTS
!insertmacro MUI_PAGE_INSTFILES
!insertmacro MUI_PAGE_FINISH
!insertmacro MUI_UNPAGE_CONFIRM
!insertmacro MUI_UNPAGE_INSTFILES
!insertmacro MUI_LANGUAGE "Polish"

Function .onInit
  ${If} ${RunningX64}
    SetRegView 64
  ${EndIf}
FunctionEnd

Function un.onInit
  ${If} ${RunningX64}
    SetRegView 64
  ${EndIf}
FunctionEnd

Section "Zabezpieczator (wymagany)" SecProgram
  SectionIn RO
  SetShellVarContext all
  SetOutPath "$INSTDIR"
  File "${EXE_ZRODLO}"
  File "..\src\zabezpieczator.ico"
  WriteUninstaller "$INSTDIR\Odinstaluj.exe"

  ; Folder programu: uczniowie mogą tylko czytać (nie podmienią exe).
  nsExec::Exec '"$SYSDIR\icacls.exe" "$INSTDIR" /inheritance:r /grant:r *S-1-5-32-544:(OI)(CI)F *S-1-5-18:(OI)(CI)F *S-1-5-32-545:(OI)(CI)RX /T /C /Q'
  Pop $0

  CreateDirectory "$SMPROGRAMS\${NAZWA}"
  CreateShortcut "$SMPROGRAMS\${NAZWA}\Zabezpieczator.lnk" "$INSTDIR\Zabezpieczator.exe" "" "$INSTDIR\zabezpieczator.ico"
  CreateShortcut "$SMPROGRAMS\${NAZWA}\Odinstaluj Zabezpieczator.lnk" "$INSTDIR\Odinstaluj.exe"

  WriteRegStr HKLM "Software\${NAZWA}" "Folder" "$INSTDIR"
  WriteRegStr HKLM "${KLUCZ_ODINST}" "DisplayName" "${NAZWA}"
  WriteRegStr HKLM "${KLUCZ_ODINST}" "DisplayVersion" "${WERSJA}"
  WriteRegStr HKLM "${KLUCZ_ODINST}" "Publisher" "${SZKOLA}"
  WriteRegStr HKLM "${KLUCZ_ODINST}" "DisplayIcon" "$INSTDIR\zabezpieczator.ico"
  WriteRegStr HKLM "${KLUCZ_ODINST}" "InstallLocation" "$INSTDIR"
  WriteRegStr HKLM "${KLUCZ_ODINST}" "UninstallString" '"$INSTDIR\Odinstaluj.exe"'
  WriteRegStr HKLM "${KLUCZ_ODINST}" "URLInfoAbout" "https://techniktomek.github.io/zabezpieczator/"
  WriteRegDWORD HKLM "${KLUCZ_ODINST}" "NoModify" 1
  WriteRegDWORD HKLM "${KLUCZ_ODINST}" "NoRepair" 1
  WriteRegDWORD HKLM "${KLUCZ_ODINST}" "EstimatedSize" 100
SectionEnd

Section "Skrót na Pulpicie (tylko dla administratorów)" SecPulpit
  SetShellVarContext current
  CreateShortcut "$DESKTOP\Zabezpieczator.lnk" "$INSTDIR\Zabezpieczator.exe" "" "$INSTDIR\zabezpieczator.ico"
SectionEnd

!insertmacro MUI_FUNCTION_DESCRIPTION_BEGIN
  !insertmacro MUI_DESCRIPTION_TEXT ${SecProgram} "Program Zabezpieczator i skrót w menu Start."
  !insertmacro MUI_DESCRIPTION_TEXT ${SecPulpit} "Skrót na Pulpicie konta, z którego instalujesz (konto administratora)."
!insertmacro MUI_FUNCTION_DESCRIPTION_END

Section "Uninstall"
  MessageBox MB_YESNO|MB_ICONQUESTION "Czy zdjąć ochronę ze wszystkich zabezpieczonych folderów?$\r$\n$\r$\nTak – foldery odzyskają zwykłe uprawnienia.$\r$\nNie – foldery pozostaną zabezpieczone (zmienić to będzie mógł tylko administrator)." /SD IDNO IDNO pomin
    DetailPrint "Zdejmowanie ochrony z folderów..."
    ExecWait '"$INSTDIR\Zabezpieczator.exe" /odbezpieczwszystkie'
  pomin:

  SetShellVarContext all
  Delete "$SMPROGRAMS\${NAZWA}\Zabezpieczator.lnk"
  Delete "$SMPROGRAMS\${NAZWA}\Odinstaluj Zabezpieczator.lnk"
  RMDir "$SMPROGRAMS\${NAZWA}"
  SetShellVarContext current
  Delete "$DESKTOP\Zabezpieczator.lnk"

  Delete "$INSTDIR\Zabezpieczator.exe"
  Delete "$INSTDIR\zabezpieczator.ico"
  Delete "$INSTDIR\Odinstaluj.exe"
  RMDir "$INSTDIR"

  DeleteRegKey HKLM "${KLUCZ_ODINST}"
  DeleteRegKey HKLM "Software\${NAZWA}"
SectionEnd
