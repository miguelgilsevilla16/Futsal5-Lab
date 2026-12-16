; Instalador de AnalizadorMatch (NSIS 3). Se genera con installer/build.sh.
; Instala la app publicada (self-contained) y, si falta, el runtime oficial de GStreamer.
Unicode true
!ifndef VERSION
  !define VERSION "0.1.0"
!endif
!ifndef SRC
  !define SRC "/tmp/pub/AnalizadorMatch"
!endif
; shortcut: versión fija de GStreamer; actualizarla al publicar una versión nueva de la app
!define GST_VER "1.28.9"
!define GST_EXE "gstreamer-1.0-msvc-x86_64-${GST_VER}.exe"
!define GST_URL "https://gstreamer.freedesktop.org/data/pkg/windows/${GST_VER}/msvc/${GST_EXE}"
!define UNINST "Software\Microsoft\Windows\CurrentVersion\Uninstall\AnalizadorMatch"

!include "MUI2.nsh"
!include "x64.nsh"

Name "AnalizadorMatch"
OutFile "AnalizadorMatch-${VERSION}-setup-win64.exe"
InstallDir "$PROGRAMFILES64\AnalizadorMatch"
RequestExecutionLevel admin
SetCompressor /SOLID lzma

!insertmacro MUI_PAGE_WELCOME
!insertmacro MUI_PAGE_LICENSE "${SRC}/LICENSE.txt"
!insertmacro MUI_PAGE_DIRECTORY
!insertmacro MUI_PAGE_INSTFILES
!define MUI_FINISHPAGE_RUN "$INSTDIR\AnalizadorMatch.exe"
!insertmacro MUI_PAGE_FINISH
!insertmacro MUI_UNPAGE_CONFIRM
!insertmacro MUI_UNPAGE_INSTFILES
!insertmacro MUI_LANGUAGE "Spanish"

Function .onInit
  ${IfNot} ${RunningX64}
    MessageBox MB_ICONSTOP "AnalizadorMatch necesita Windows de 64 bits."
    Abort
  ${EndIf}
  SetRegView 64
FunctionEnd

; Mismas rutas que busca la app (Interop/Native.cs)
Function HasGStreamer
  ReadEnvStr $0 GSTREAMER_1_0_ROOT_MSVC_X86_64
  StrCmp $0 "" +2
  IfFileExists "$0\bin\gstreamer-1.0-0.dll" yes
  IfFileExists "$PROGRAMFILES64\gstreamer\1.0\msvc_x86_64\bin\gstreamer-1.0-0.dll" yes
  IfFileExists "C:\gstreamer\1.0\msvc_x86_64\bin\gstreamer-1.0-0.dll" yes
  StrCpy $0 "0"
  Return
  yes:
  StrCpy $0 "1"
FunctionEnd

Section "AnalizadorMatch" SecApp
  SectionIn RO
  SetOutPath "$INSTDIR"
  File /r "${SRC}/*"
  WriteUninstaller "$INSTDIR\Desinstalar.exe"
  CreateDirectory "$SMPROGRAMS\AnalizadorMatch"
  CreateShortcut "$SMPROGRAMS\AnalizadorMatch\AnalizadorMatch.lnk" "$INSTDIR\AnalizadorMatch.exe"
  CreateShortcut "$SMPROGRAMS\AnalizadorMatch\Desinstalar.lnk" "$INSTDIR\Desinstalar.exe"
  CreateShortcut "$DESKTOP\AnalizadorMatch.lnk" "$INSTDIR\AnalizadorMatch.exe"
  WriteRegStr HKLM "${UNINST}" "DisplayName" "AnalizadorMatch"
  WriteRegStr HKLM "${UNINST}" "DisplayVersion" "${VERSION}"
  WriteRegStr HKLM "${UNINST}" "Publisher" "AnalizadorMatch"
  WriteRegStr HKLM "${UNINST}" "DisplayIcon" "$INSTDIR\AnalizadorMatch.exe"
  WriteRegStr HKLM "${UNINST}" "UninstallString" '"$INSTDIR\Desinstalar.exe"'
  WriteRegDWORD HKLM "${UNINST}" "NoModify" 1
  WriteRegDWORD HKLM "${UNINST}" "NoRepair" 1
SectionEnd

Section "GStreamer (vídeo)" SecGst
  Call HasGStreamer
  StrCmp $0 "1" done
  MessageBox MB_YESNO|MB_ICONQUESTION "Falta GStreamer ${GST_VER}, necesario para reproducir vídeo.$\n$\n¿Descargarlo de gstreamer.freedesktop.org e instalarlo ahora?" IDNO manual
  DetailPrint "Descargando GStreamer ${GST_VER}..."
  nsExec::ExecToLog 'powershell -NoProfile -ExecutionPolicy Bypass -Command "$$ProgressPreference=$\'SilentlyContinue$\'; Invoke-WebRequest -UseBasicParsing -Uri $\'${GST_URL}$\' -OutFile $\'$TEMP\${GST_EXE}$\'"'
  Pop $1
  IfFileExists "$TEMP\${GST_EXE}" 0 manual
  DetailPrint "Instalando GStreamer..."
  ExecWait '"$TEMP\${GST_EXE}" /SILENT /NORESTART /TYPE=runtime /ALLUSERS' $1
  Delete "$TEMP\${GST_EXE}"
  Call HasGStreamer
  StrCmp $0 "1" done
  manual:
  MessageBox MB_ICONEXCLAMATION "GStreamer no está instalado. La app se abrirá, pero sin vídeo.$\n$\nInstálalo desde:$\n${GST_URL}"
  done:
SectionEnd

Section "Uninstall"
  SetRegView 64
  Delete "$DESKTOP\AnalizadorMatch.lnk"
  RMDir /r "$SMPROGRAMS\AnalizadorMatch"
  RMDir /r "$INSTDIR"
  DeleteRegKey HKLM "${UNINST}"
  ; Los proyectos y plantillas del usuario (%LOCALAPPDATA%\AnalizadorMatch) no se borran, ni GStreamer.
SectionEnd
