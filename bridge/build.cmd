@echo off
rem Builds vicehook-bridge.asi and dll-bridge.asi (x64) with the newest Visual Studio C++ tools on this PC.
setlocal
set "VSWHERE=%ProgramFiles(x86)%\Microsoft Visual Studio\Installer\vswhere.exe"
for /f "usebackq tokens=*" %%i in (`"%VSWHERE%" -latest -products * -requires Microsoft.VisualStudio.Component.VC.Tools.x86.x64 -property installationPath`) do set "VS=%%i"
if not defined VS (echo No Visual Studio C++ tools found. & exit /b 1)
call "%VS%\VC\Auxiliary\Build\vcvarsall.bat" x64 >nul || exit /b 1
cd /d "%~dp0"
for %%b in (vicehook-bridge dll-bridge) do (
    cl /nologo /O1 /GS- /MT /W4 /LD %%b.c /Fe:%%b.asi /link /NOLOGO /DLL kernel32.lib || exit /b 1
    del /q %%b.obj %%b.lib %%b.exp 2>nul
    echo built %~dp0%%b.asi
)
