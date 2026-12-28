@echo off
setlocal
cd /d "%~dp0"
call "C:\Program Files\Microsoft Visual Studio\18\Community\VC\Auxiliary\Build\vcvars64.bat" || exit /b 1
cl.exe /nologo /O2 /MT /EHsc /LD LayerMemory.cpp /link /IMPLIB:LayerMemory.lib /OUT:"..\..\Unity\Assets\Plugins\x86_64\LayerMemory.dll" || exit /b 1
