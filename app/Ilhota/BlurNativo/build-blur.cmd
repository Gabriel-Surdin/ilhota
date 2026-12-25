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
cl.exe /nologo /std:c++17 /EHsc /O2 /LD /MT /DWIN32_LEAN_AND_MEAN /DNOMINMAX /I"%WindowsSdkDir%Include\%WindowsSDKVersion%cppwinrt" BlurNativo.cpp /link /OUT:IlhotaBlur.dll windowsapp.lib CoreMessaging.lib dwmapi.lib d2d1.lib dxguid.lib user32.lib
if errorlevel 1 (popd & exit /b 1)
popd
