using System;
using System.Collections.Generic;
using System.IO;
using GpuRescue;

// Проверки логики SSD-монитора и очистки (запуск: sh tests/run.sh). Windows-вызовы здесь не используются.
static class SsdTests
{
    static int fails;
    static void Check(bool ok, string name) { Console.WriteLine((ok ? "PASS " : "FAIL ") + name); if (!ok) fails++; }

    static int Main()
    {
        // --- разбор журнала NVMe ---
        byte[] b = new byte[600]; int o = 48;
        b[o] = 0; BitConverter.GetBytes((ushort)(273 + 41)).CopyTo(b, o + 1); b[o + 3] = 100; b[o + 5] = 3;
        BitConverter.GetBytes(54321UL).CopyTo(b, o + 48); BitConverter.GetBytes(5112UL).CopyTo(b, o + 128);
        NvmeHealth h = SsdMonitor.ParseNvme(b, o);
        Check(h != null && h.TempC == 41 && h.Used == 3 && h.Spare == 100 && h.UnitsWritten == 54321UL && h.PowerOnHours == 5112UL, "NVMe health parsing");
        Check(h.UnitsWritten * 512000UL == 27812352000UL, "data units -> bytes");
        Check(SsdMonitor.ParseNvme(new byte[50], 48) == null, "short buffer rejected");

        // --- история: сколько записано за окно ---
        long T = DateTime.UtcNow.Ticks; long H = TimeSpan.TicksPerHour;
        List<HistPoint> pts = new List<HistPoint>();
        for (int i = 0; i < 30; i++) pts.Add(new HistPoint(T - (30 - i) * H, (ulong)(1000 + i * 10)));   // 10 за час, 30 часов
        HistPoint live = new HistPoint(T, 1300); long by; TimeSpan sp;
        Check(SsdMonitor.Delta(pts, live, TimeSpan.FromHours(24), out by, out sp) && by == 240 && sp.TotalHours == 24, "24h delta covers full window");
        Check(SsdMonitor.Delta(pts, live, TimeSpan.FromDays(7), out by, out sp) && by == 300 && sp.TotalHours == 30, "7d delta uses all history, reports real span");
        Check(!SsdMonitor.Delta(new List<HistPoint>(), live, TimeSpan.FromHours(24), out by, out sp), "no history -> false");
        List<HistPoint> fresh = new List<HistPoint>(); fresh.Add(new HistPoint(T - TimeSpan.TicksPerMinute * 10, 1290));
        Check(!SsdMonitor.Delta(fresh, live, TimeSpan.FromHours(24), out by, out sp), "span under 30 min -> false");
        List<HistPoint> reset = new List<HistPoint>(); reset.Add(new HistPoint(T - 5 * H, 999999));
        Check(!SsdMonitor.Delta(reset, live, TimeSpan.FromHours(24), out by, out sp), "counter reset (new drive) -> false");

        // --- процессы NVIDIA ---
        Check(SsdMonitor.IsNvidia("NVDisplay.Container.exe") && SsdMonitor.IsNvidia("nvcontainer.exe") && !SsdMonitor.IsNvidia("chrome.exe") && !SsdMonitor.IsNvidia("nvme.exe"), "NVIDIA name detection");

        // --- маски ---
        Check(SsdCleaner.Wild("nvlog.nvlgstg", "*.nvlgstg") && SsdCleaner.Wild("NVLOG.nvlg", "nvlog*") && !SsdCleaner.Wild("nvidia.dll", "nvlog*") && !SsdCleaner.Wild("a.nvlgstg.exe", "*.nvlgstg"), "wildcards");

        // --- очистка: белый список ---
        string root = Path.Combine(Path.GetTempPath(), "gr_test_" + Guid.NewGuid().ToString("N"));
        string nvt = Path.Combine(root, "nvtopps"), nct = Path.Combine(nvt, "nct"), other = Path.Combine(root, "Drs"), outside = Path.Combine(root, "outside");
        Directory.CreateDirectory(nct); Directory.CreateDirectory(other); Directory.CreateDirectory(outside);
        File.WriteAllText(Path.Combine(nct, "nvlog.nvlgstg"), new string('x', 5000));
        File.WriteAllText(Path.Combine(nct, "keep.db3"), "keep");
        File.WriteAllText(Path.Combine(nvt, "nvlog.old"), "old");
        File.WriteAllText(Path.Combine(other, "nvdrsdb0.bin"), "profile");
        File.WriteAllText(Path.Combine(outside, "nvlog.nvlgstg"), "must survive");
        List<CleanTarget> tg = new List<CleanTarget>(); tg.Add(new CleanTarget(nvt, new string[] { "*.nvlgstg", "nvlog*" }, true, false));
        List<CleanItem> items = SsdCleaner.Scan(tg);
        Check(items.Count == 2, "scan finds only the 2 log files (found " + items.Count + ")");
        Check(SsdCleaner.Under(nvt, Path.Combine(nvt, "a.txt")) && !SsdCleaner.Under(nvt, nvt) && !SsdCleaner.Under(nvt, Path.Combine(nvt, "..", "outside", "x")) && !SsdCleaner.Under(nvt, nvt + "_evil" + Path.DirectorySeparatorChar + "x"), "Under(): blocks .. and sibling-prefix paths");

        // симлинк внутри цели, указывающий наружу: не идём по нему
        bool linked = false;
        try { Directory.CreateDirectory(Path.Combine(root, "linkroot")); System.Diagnostics.Process.Start("ln", "-s \"" + outside + "\" \"" + Path.Combine(nvt, "evil") + "\"").WaitForExit(); linked = Directory.Exists(Path.Combine(nvt, "evil")); } catch { }
        if (linked) { Check(SsdCleaner.Scan(tg).Count == 2, "symlinked directory is not followed"); } else Console.WriteLine("SKIP symlink test (mono did not report reparse)");

        CleanResult r = SsdCleaner.Clean(tg, null);
        Check(r.Deleted == 2 && r.Skipped == 0 && r.Freed == 5003, "clean deletes 2 files, frees " + r.Freed);
        Check(File.Exists(Path.Combine(nct, "keep.db3")) && File.Exists(Path.Combine(other, "nvdrsdb0.bin")) && File.Exists(Path.Combine(outside, "nvlog.nvlgstg")) && Directory.Exists(nct), "other files, settings and folders untouched");
        Check(SsdCleaner.Clean(tg, null).Deleted == 0, "second run: nothing to do");

        // --- форматирование ---
        Check(SsdFmt.Bytes(1536) == "1" + System.Globalization.CultureInfo.CurrentCulture.NumberFormat.NumberDecimalSeparator + "5 KB", "bytes format: " + SsdFmt.Bytes(1536));
        Check(SsdFmt.Span(TimeSpan.FromHours(76)) == "3 d 4 h", "span format: " + SsdFmt.Span(TimeSpan.FromHours(76)));

        Console.WriteLine(fails == 0 ? "ALL PASSED" : fails + " FAILED");
        return fails;
    }
}
