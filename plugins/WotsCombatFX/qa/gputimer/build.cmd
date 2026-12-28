@echo off
setlocal
cd /d "%~dp0"
call "C:\Program Files\Microsoft Visual Studio\18\Community\VC\Auxiliary\Build\vcvars64.bat" || exit /b 1
set "OUT=..\..\QAUnity\Assets\Plugins\x86_64\NavalGpuTimer.dll"
cl.exe /nologo /O2 /MT /W4 /EHsc /LD /I"E:\Unity566\Editor\Data\PluginAPI" NavalGpuTimer.cpp /link /IMPLIB:NavalGpuTimer.lib /OUT:"%OUT%" || exit /b 1
dumpbin.exe /exports "%OUT%"
