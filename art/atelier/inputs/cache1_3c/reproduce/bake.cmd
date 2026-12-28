@echo off
setlocal
cd /d "%~dp0.."
if not exist work mkdir work
if not exist "..\cache1_3cc\art" mkdir "..\cache1_3cc\art"
if not exist "..\cache1_3ccc\art" mkdir "..\cache1_3ccc\art"
if not defined VSCMD_VER call "C:\Program Files\Microsoft Visual Studio\18\Community\VC\Auxiliary\Build\vcvars64.bat"
cl /O2 /fp:precise /EHsc /openmp /nologo /Fowork\roll.obj /Fework\roll.exe reproduce\roll.cpp || exit /b 1
if /i "%~1"=="--only-3c" (
  work\roll.exe 0 || exit /b 1
  exit /b 0
)
for %%i in (0 1 2) do (
  work\roll.exe %%i || exit /b 1
)
