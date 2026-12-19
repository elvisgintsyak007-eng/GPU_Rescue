#!/bin/sh
# Тесты логики (разбор NVMe, история, белый список очистки). Нужен mono-mcs; Windows не нужен.
set -e
A=${A:-/usr/lib/mono/4.8-api}
mkdir -p build
mcs -nostdlib -noconfig -out:build/SsdTests.exe -r:$A/mscorlib.dll -r:$A/System.dll -r:$A/System.Core.dll -r:$A/System.Windows.Forms.dll -r:$A/System.Drawing.dll -r:$A/System.ServiceProcess.dll \
  tests/SsdTests.cs src/SsdMonitor.cs src/SsdCleaner.cs src/Loc.cs src/Util.cs src/Native.cs src/Settings.cs src/ProgramGuard.cs
mono build/SsdTests.exe
