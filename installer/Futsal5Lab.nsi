; Instalador de Futsal5 Lab (NSIS 3). Se genera con installer/build.sh.
; Instala la app publicada (self-contained) y, si falta, el runtime oficial de GStreamer.
; Silencioso: Setup.exe /S [/D=carpeta]. En silencio no pregunta ni descarga GStreamer.
; Actualización desde la app: /S /UPDATE /PID=n /D=carpeta. Espera a que se cierre la app, no vuelve a crear
; accesos directos que el usuario haya quitado y abre la versión nueva.
Unicode true
!ifndef VERSION
  !define VERSION "1.0.0"
!endif
!ifndef SRC
  !define SRC "/tmp/pub/Futsal5Lab"
!endif
; shortcut: versión fija de GStreamer; actualizarla al publicar una versión nueva de la app
!define GST_VER "1.28.9"
!define GST_EXE "gstreamer-1.0-msvc-x86_64-${GST_VER}.exe"
!define GST_URL "https://gstreamer.freedesktop.org/data/pkg/windows/${GST_VER}/msvc/${GST_EXE}"
!define UNINST "Software\Microsoft\Windows\CurrentVersion\Uninstall\Futsal5Lab"

; El icono va en la app publicada (así no depende de la carpeta desde la que se llama a makensis)
!define MUI_ICON "${SRC}/icono.ico"
!define MUI_UNICON "${SRC}/icono.ico"
!include "MUI2.nsh"
!include "x64.nsh"
!include "FileFunc.nsh"

Var Update

Name "Futsal5 Lab"
OutFile "Futsal5Lab-${VERSION}-setup-win64.exe"
InstallDir "$PROGRAMFILES64\Futsal5Lab"
RequestExecutionLevel admin
SetCompressor /SOLID lzma

!insertmacro MUI_PAGE_WELCOME
!insertmacro MUI_PAGE_LICENSE "${SRC}/LICENSE.txt"
!define MUI_COMPONENTSPAGE_SMALLDESC
!insertmacro MUI_PAGE_COMPONENTS
!insertmacro MUI_PAGE_DIRECTORY
!insertmacro MUI_PAGE_INSTFILES
; Abrir al terminar sin permisos de administrador (lanzada a través del Explorador, como si se hiciera doble clic)
!define MUI_FINISHPAGE_RUN
!define MUI_FINISHPAGE_RUN_TEXT "Abrir Futsal5 Lab"
!define MUI_FINISHPAGE_RUN_FUNCTION OpenApp
; Windows no deja a los instaladores anclar apps a la barra de tareas: se explica cómo hacerlo
!define MUI_FINISHPAGE_TEXT "Futsal5 Lab está instalado.$\r$\n$\r$\nPara anclarlo a la barra de tareas: abra la app, haga clic derecho en su icono de la barra de tareas y elija «Anclar a la barra de tareas»."
!insertmacro MUI_PAGE_FINISH
!insertmacro MUI_UNPAGE_CONFIRM
!insertmacro MUI_UNPAGE_INSTFILES
!insertmacro MUI_LANGUAGE "Spanish"

Function OpenApp
  Exec '"$WINDIR\explorer.exe" "$INSTDIR\Futsal5Lab.exe"'
FunctionEnd

Function .onInit
  ${IfNot} ${RunningX64}
    MessageBox MB_ICONSTOP "Futsal5 Lab necesita Windows de 64 bits." /SD IDOK
    Abort
  ${EndIf}
  SetRegView 64
  StrCpy $Update "0"
  ${GetParameters} $R0
  ClearErrors
  ${GetOptions} $R0 "/UPDATE" $R1
  IfErrors noupdate
  StrCpy $Update "1"
  ClearErrors
  ${GetOptions} $R0 "/PID=" $R1
  IfErrors noupdate
  ; IntOp deja solo un número: lo que llega en la línea de órdenes no se ejecuta como texto
  IntOp $R1 $R1 + 0
  nsExec::Exec 'powershell.exe -NoProfile -Command "Wait-Process -Id $R1 -Timeout 30 -ErrorAction SilentlyContinue"'
  Pop $R2
  noupdate:
FunctionEnd

Function .onInstSuccess
  StrCmp $Update "1" 0 +2
  Call OpenApp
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

Section "Futsal5 Lab" SecApp
  SectionIn RO
  SetOutPath "$INSTDIR"
  File /r "${SRC}\*"
  WriteUninstaller "$INSTDIR\Desinstalar.exe"
  WriteRegStr HKLM "${UNINST}" "DisplayName" "Futsal5 Lab"
  WriteRegStr HKLM "${UNINST}" "DisplayVersion" "${VERSION}"
  WriteRegStr HKLM "${UNINST}" "Publisher" "Futsal5 Lab"
  WriteRegStr HKLM "${UNINST}" "DisplayIcon" "$INSTDIR\Futsal5Lab.exe"
  WriteRegStr HKLM "${UNINST}" "UninstallString" '"$INSTDIR\Desinstalar.exe"'
  WriteRegDWORD HKLM "${UNINST}" "NoModify" 1
  WriteRegDWORD HKLM "${UNINST}" "NoRepair" 1
SectionEnd

Section "Acceso en el menú Inicio" SecStart
  StrCmp $Update "1" 0 create
  IfFileExists "$SMPROGRAMS\Futsal5 Lab\Futsal5 Lab.lnk" create done
  create:
  CreateDirectory "$SMPROGRAMS\Futsal5 Lab"
  CreateShortcut "$SMPROGRAMS\Futsal5 Lab\Futsal5 Lab.lnk" "$INSTDIR\Futsal5Lab.exe"
  CreateShortcut "$SMPROGRAMS\Futsal5 Lab\Desinstalar.lnk" "$INSTDIR\Desinstalar.exe"
  IfFileExists "$INSTDIR\Guia-rapida.pdf" 0 +2
  CreateShortcut "$SMPROGRAMS\Futsal5 Lab\Guía rápida.lnk" "$INSTDIR\Guia-rapida.pdf"
  done:
SectionEnd

Section "Acceso directo en el escritorio" SecDesktop
  StrCmp $Update "1" 0 create
  IfFileExists "$DESKTOP\Futsal5 Lab.lnk" create done
  create:
  CreateShortcut "$DESKTOP\Futsal5 Lab.lnk" "$INSTDIR\Futsal5Lab.exe"
  done:
SectionEnd

Section "GStreamer (vídeo)" SecGst
  Call HasGStreamer
  StrCmp $0 "1" done
  MessageBox MB_YESNO|MB_ICONQUESTION "Falta GStreamer ${GST_VER}, necesario para reproducir vídeo.$\n$\n¿Descargarlo de gstreamer.freedesktop.org e instalarlo ahora?" /SD IDNO IDNO manual
  ; curl.exe viene con Windows 10 1803+ y es mucho más rápido que Invoke-WebRequest (que tarda minutos con un archivo de cientos de MB).
  ; El progreso sale en el detalle de la instalación.
  DetailPrint "Descargando GStreamer ${GST_VER} (varios cientos de MB, puede tardar)..."
  nsExec::ExecToLog 'curl.exe -L --fail --retry 3 --progress-bar -o "$TEMP\${GST_EXE}" "${GST_URL}"'
  Pop $1
  IfFileExists "$TEMP\${GST_EXE}" 0 manual
  ; Instalador Inno Setup: /SILENT muestra la barra de progreso; /SUPPRESSMSGBOXES evita que se quede esperando un cuadro oculto.
  DetailPrint "Instalando GStreamer (se muestra una barra de progreso; puede tardar unos minutos)..."
  ExecWait '"$TEMP\${GST_EXE}" /SILENT /SUPPRESSMSGBOXES /NORESTART /SP- /TYPE=runtime' $1
  Delete "$TEMP\${GST_EXE}"
  Call HasGStreamer
  StrCmp $0 "1" done
  manual:
  MessageBox MB_ICONEXCLAMATION "GStreamer no está instalado. La app se abrirá, pero sin vídeo.$\n$\nInstálalo desde:$\n${GST_URL}" /SD IDOK
  done:
SectionEnd

!insertmacro MUI_FUNCTION_DESCRIPTION_BEGIN
  !insertmacro MUI_DESCRIPTION_TEXT ${SecApp} "La aplicación (obligatorio)."
  !insertmacro MUI_DESCRIPTION_TEXT ${SecStart} "Futsal5 Lab, la guía rápida y el desinstalador en el menú Inicio."
  !insertmacro MUI_DESCRIPTION_TEXT ${SecDesktop} "Icono de Futsal5 Lab en el escritorio."
  !insertmacro MUI_DESCRIPTION_TEXT ${SecGst} "Motor de vídeo. Si no está instalado, se ofrece descargarlo."
!insertmacro MUI_FUNCTION_DESCRIPTION_END

Section "Uninstall"
  SetRegView 64
  Delete "$DESKTOP\Futsal5 Lab.lnk"
  RMDir /r "$SMPROGRAMS\Futsal5 Lab"
  RMDir /r "$INSTDIR"
  DeleteRegKey HKLM "${UNINST}"
  ; Los proyectos y plantillas del usuario (%LOCALAPPDATA%\Futsal5Lab) no se borran, ni GStreamer.
SectionEnd
