@echo off
rem Build GpuRescue.exe and the installer (needs .NET Framework 4 csc, Python+Pillow, NSIS in PATH)
if not exist build mkdir build
python make_icon.py || goto :err
set CSC=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe
"%CSC%" /nologo /target:winexe /out:build\GpuRescue.exe /win32manifest:src\app.manifest /resource:build\app.ico,app.ico /r:System.Windows.Forms.dll /r:System.Drawing.dll /r:System.ServiceProcess.dll src\*.cs || goto :err
makensis /V2 setup.nsi || goto :err
echo Done: build\GPU_Rescue_Setup.exe
exit /b 0
:err
echo Build failed
exit /b 1
