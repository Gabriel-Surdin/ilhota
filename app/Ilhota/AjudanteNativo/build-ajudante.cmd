@echo off
setlocal
for /f "usebackq tokens=*" %%i in (`"%ProgramFiles(x86)%\Microsoft Visual Studio\Installer\vswhere.exe" -latest -products * -requires Microsoft.VisualStudio.Component.VC.Tools.x86.x64 -property installationPath`) do set "VS=%%i"
if not defined VS (
  echo MSVC x64 nao encontrado.
  exit /b 1
)
call "%VS%\Common7\Tools\VsDevCmd.bat" -arch=x64 -host_arch=x64
if errorlevel 1 exit /b 1
pushd "%~dp0"
rc.exe /nologo /fo Ajudante.res Ajudante.rc
if errorlevel 1 (popd & exit /b 1)
cl.exe /nologo /utf-8 /std:c++17 /EHsc /O2 /W3 /guard:cf /MT /DUNICODE /D_UNICODE /DNOMINMAX /D_WIN32_WINNT=0x0A00 Ajudante.cpp Ajudante.res /link /SUBSYSTEM:WINDOWS /DEPENDENTLOADFLAG:0x800 /MANIFEST:EMBED /MANIFESTUAC:"level='asInvoker' uiAccess='false'" /OUT:IlhotaAjudante.exe user32.lib advapi32.lib shell32.lib ole32.lib
if errorlevel 1 (popd & exit /b 1)
popd
