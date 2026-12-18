#!/bin/sh
# Linux/macOS cross-build: mono-mcs, nsis, python3-pil
set -e
mkdir -p build
python3 make_icon.py
A=${A:-/usr/lib/mono/4.8-api}   # compile against the .NET Framework 4.8 reference API (package mono-devel), as on Windows
mcs -nostdlib -noconfig -target:winexe -out:build/GpuRescue.exe -win32manifest:src/app.manifest -resource:build/app.ico,app.ico \
  -r:$A/mscorlib.dll -r:$A/System.dll -r:$A/System.Core.dll -r:$A/System.Windows.Forms.dll -r:$A/System.Drawing.dll -r:$A/System.ServiceProcess.dll src/*.cs
makensis -V2 setup.nsi
echo "Done: build/GPU_Rescue_Setup.exe"
