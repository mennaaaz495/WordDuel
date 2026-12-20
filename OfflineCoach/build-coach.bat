@echo off
cd /d "%~dp0"
call "C:\Program Files\Microsoft Visual Studio\2022\Community\VC\Auxiliary\Build\vcvars64.bat"
cl /nologo /EHsc /std:c++17 /MT /O2 /Iort\build\native\include coach.cpp /Fe:win\Coach.exe /link ort\runtimes\win-x64\native\onnxruntime.lib
