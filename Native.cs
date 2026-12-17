using System;
using System.Runtime.InteropServices;

namespace GpuRescue
{
    static class Native
    {
        public const uint MOD_NOREPEAT = 0x4000;
        public const int WM_HOTKEY = 0x0312;
        public const uint ES_CONTINUOUS = 0x80000000, ES_SYSTEM_REQUIRED = 0x1, ES_DISPLAY_REQUIRED = 0x2;

        [DllImport("user32.dll", SetLastError = true)] public static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);
        [DllImport("user32.dll", SetLastError = true)] public static extern bool UnregisterHotKey(IntPtr hWnd, int id);
        [DllImport("kernel32.dll")] public static extern uint SetThreadExecutionState(uint esFlags);
        [DllImport("kernel32.dll")] public static extern bool Beep(uint freq, uint dur);
        [DllImport("kernel32.dll")] public static extern IntPtr LocalFree(IntPtr h);
        [DllImport("powrprof.dll")] public static extern uint PowerGetActiveScheme(IntPtr userRootKey, out IntPtr activeGuid);

        [StructLayout(LayoutKind.Sequential)] public struct MOUSEINPUT { public int dx, dy; public uint mouseData, dwFlags, time; public IntPtr dwExtraInfo; }
        [StructLayout(LayoutKind.Sequential)] public struct KEYBDINPUT { public ushort wVk, wScan; public uint dwFlags, time; public IntPtr dwExtraInfo; }
        [StructLayout(LayoutKind.Explicit)] public struct INPUTUNION { [FieldOffset(0)] public MOUSEINPUT mi; [FieldOffset(0)] public KEYBDINPUT ki; }
        [StructLayout(LayoutKind.Sequential)] public struct INPUT { public uint type; public INPUTUNION u; }
        [DllImport("user32.dll", SetLastError = true)] static extern uint SendInput(uint n, INPUT[] inputs, int size);

        /// <summary>Эмуляция Win+Ctrl+Shift+B (запасной вариант).</summary>
        public static bool SendWinCtrlShiftB()
        {
            ushort[] keys = { 0x5B, 0x11, 0x10, 0x42 };
            INPUT[] arr = new INPUT[8];
            for (int i = 0; i < 4; i++) arr[i] = Key(keys[i], false);
            for (int i = 0; i < 4; i++) arr[4 + i] = Key(keys[3 - i], true);
            return SendInput(8, arr, Marshal.SizeOf(typeof(INPUT))) == 8;
        }
        static INPUT Key(ushort vk, bool up)
        {
            INPUT i = new INPUT(); i.type = 1; i.u.ki.wVk = vk; i.u.ki.dwFlags = up ? 2u : 0u; return i;
        }
    }
}
