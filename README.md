# GPU_Rescue
Tray utility for Windows 10/11 that recovers NVIDIA GPUs from black screens / "monitor power saving" states: restarts the graphics driver via hotkey (no Win key needed) and forces a high-performance, no-sleep power plan.

# GPU Rescue

**A tiny Windows tray utility that brings your NVIDIA GPU back to life when the screen goes black, without touching the Win key.**

Some recent NVIDIA drivers (reported widely on the NVIDIA forums, e.g. with RTX 40-series cards) can leave the monitor in a "power saving / no signal" state while the PC keeps running, or silently switch Windows from a high-performance plan back to *Balanced*. The usual advice is to press `Win + Ctrl + Shift + B` to reset the graphics driver, but that is impossible if your Win key is disabled or blocked. **GPU Rescue gives you your own hotkeys that do the same thing and more.**

## Features

- **Restart the graphics driver by hotkey** via the SetupAPI (same mechanism as `pnputil /restart-device`). It needs no Win key and works with both Game Ready and Studio drivers.
  - Falls back to disable/enable of the device, then to an emulated `Win+Ctrl+Shift+B`.
  - NVIDIA adapters are targeted first (`VEN_10DE`); if none are found, other PCI display adapters are used.
- **Restart NVIDIA App / GeForce Experience** (and optionally the *NVIDIA Display Container* service) if they are running, and relaunch them afterwards.
- **Force a high-performance power plan** (*Ultimate Performance* by default, or *High performance*), and optionally:
  - disable sleep, hibernation, display and disk turn-off,
  - disable PCI Express link-state power saving (ASPM), a common cause of black screens,
  - keep the PC and display awake while the app is running.
- **Plan watchdog**: if the driver or Windows switches the plan back to *Balanced*, GPU Rescue switches it back.
- **"Fix everything" hotkey**: power mode + driver restart in one press, designed to be used blind while the screen is black.
- **Sound and tray notifications** confirm that the action ran even when you can't see anything.
- **Live GPU stats** (power, temperature, utilization, clock) in the tray tooltip via NVML. Polling runs on a separate thread, so a hung driver never blocks the UI or hotkeys.
- **Win key diagnostics**: detects common reasons why the Win key is dead at the OS level (`Scancode Map`, `NoWinKeys`, `DisabledHotkeys`) and can remove them.
- **Starts with Windows as administrator without a UAC prompt** (Task Scheduler), with a clean installer and a full uninstaller.
- **English / Russian UI.**

## Default hotkeys

| Action | Hotkey |
|---|---|
| Restart graphics driver | `Ctrl + Alt + F10` |
| Power mode (performance, no sleep) | `Ctrl + Alt + F11` |
| Fix everything | `Ctrl + Alt + F12` |

All hotkeys can be changed in **Settings** (a combination must include Ctrl, Alt or Shift). If a combination is already taken by another program, GPU Rescue tells you.

## Requirements

- Windows 10 or Windows 11 (x64)
- .NET Framework 4.x (included in Windows 10/11)
- Administrator rights (needed to restart the driver and change power settings)
- NVIDIA GPU for GPU stats and NVIDIA App handling (driver restart also works with other PCI display adapters)

## Installation

1. Download `GPU_Rescue_Setup.exe` from the [Releases](../../releases) page.
2. Run it and follow the wizard. Choose English or Russian.
3. GPU Rescue starts in the system tray. On Windows 11 the icon may be hidden behind the **^** arrow; drag it onto the taskbar to keep it visible.

Silent uninstall: `"%ProgramFiles%\GPU Rescue\Uninstall.exe" /S`.

**Uninstall:** *Settings → Apps → GPU Rescue*, or the Start menu shortcut. It removes the program, the autostart task, registry settings and the log.

> The installer and executable are not code-signed, so Windows SmartScreen may show a warning. You can inspect and build everything from source.

## Usage

- Right-click the tray icon for the menu: *Fix everything*, *Restart graphics driver*, *Power mode*, *Settings…*, *Open log*, *Exit*. Double-click the icon to open Settings.
- When the screen goes black or the monitor shows "power saving", press **Ctrl+Alt+F12**. You'll hear a confirmation sound; give the driver a few seconds to reinitialize.
- Settings are stored in `HKLM\SOFTWARE\GPU Rescue`. The log is in `C:\ProgramData\GPU Rescue\log.txt`.

## When the screen stays black

GPU Rescue is a *recovery* tool: it works only while Windows is running and the driver can still be reset. Try, in this order:

1. Press **Ctrl+Alt+F12** (*Fix everything*) and wait 5-10 seconds.
2. If nothing happens, press **Ctrl+Alt+F10** (*Restart graphics driver*) alone.
3. If the monitor never comes back, you need to see *something* before you can change drivers. The driver cannot be uninstalled or rolled back while the display is dark, so use one of these:

| Method | How |
|---|---|
| **Safe Mode** (no NVIDIA driver loaded, so the display works) | Interrupt Windows boot with the power button 3 times in a row to open the recovery environment, then *Troubleshoot → Advanced options → Startup Settings → Safe Mode*. |
| **Remote access** | Connect from another PC or phone (RDP, AnyDesk, Parsec, etc.). The remote session has its own virtual display, so you can run the uninstaller/installer even if the physical monitor is black. |
| **Second GPU** | Any spare graphics card in another slot gives you a picture while you work. |

### Rolling back to a good driver

1. Boot into Safe Mode (or connect remotely).
2. Uninstall the faulty driver, e.g. with [Display Driver Uninstaller (DDU)](https://www.guru3d.com/files-details/display-driver-uninstaller-download.html).
3. Install the last driver version that worked for you.
4. Stop it from updating again:
   - disable automatic driver updates in the NVIDIA App;
   - block drivers in Windows Update: *Group Policy (Pro/Enterprise):* `gpedit.msc → Computer Configuration → Administrative Templates → Windows Components → Windows Update → Manage updates offered from Windows Update → Do not include drivers with Windows Updates`. *Windows Home:* create the DWORD `ExcludeWUDriversInQualityUpdate = 1` under `HKLM\SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate`.

## Build from source

Requirements: .NET Framework C# compiler (`csc.exe`, included with Windows), [NSIS](https://nsis.sourceforge.io/) 3.x, Python 3 with Pillow (for the icon).

```text
python make_icon.py                 # generates build/app.ico
csc /target:winexe /platform:anycpu /win32icon:build\app.ico /win32manifest:src\app.manifest ^
    /out:build\GpuRescue.exe /r:System.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll ^
    /r:System.ServiceProcess.dll src\*.cs
makensis setup.nsi                  # produces build/GPU_Rescue_Setup.exe
```

Command-line switches of `GpuRescue.exe`: `--autostart`, `--enable-autostart`, `--disable-autostart`.

## How it works

| Component | Purpose |
|---|---|
| `GpuDriver.cs` | Restarts display adapters via SetupAPI (`DIF_PROPERTYCHANGE`) with fallbacks |
| `PowerManager.cs` | Selects or creates the power plan, tunes timers/ASPM, and watches for plan changes |
| `NvidiaApp.cs` | Closes and relaunches NVIDIA App / GeForce Experience and helpers |
| `GpuMonitor.cs` | GPU telemetry through `nvml.dll` |
| `Diagnostics.cs` | Win key block detection |
| `AutoStart.cs` | Elevated logon task, no UAC prompt |
| `TrayApp.cs`, `SettingsForm.cs` | Tray icon, hotkeys, settings UI |

## Limitations & notes

- Restarting the driver briefly interrupts GPU output. Full-screen games or GPU compute jobs may crash or reset.
- GPU Rescue does not modify, replace or roll back your NVIDIA driver (see *When the screen stays black*).
- If the black screen is caused by hardware (cable, port, PSU, motherboard/PCIe), software can't fix it. GPU Rescue only helps with driver/power-state problems.
- Disabling hibernation also disables Windows *Fast Startup*.

## Contributing

Issues and pull requests are welcome. When reporting a bug, please attach `log.txt` and describe your GPU, driver version, monitor connection (DP/HDMI) and Windows version.

## License

Add your license here (e.g. MIT).
