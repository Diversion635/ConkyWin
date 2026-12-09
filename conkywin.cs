/*
 * conkywin - Conky-like desktop widgets for Windows 7+
 * Copyright (C) 2026 conkywin contributors
 *
 * This program is free software: you can redistribute it and/or modify
 * it under the terms of the GNU General Public License as published by
 * the Free Software Foundation, either version 3 of the License, or
 * (at your option) any later version.
 *
 * This program is distributed in the hope that it will be useful,
 * but WITHOUT ANY WARRANTY; without even the implied warranty of
 * MERCHANTABILITY or FITNESS FOR A PARTICULAR PURPOSE.  See the
 * GNU General Public License for more details.
 *
 * You should have received a copy of the GNU General Public License
 * along with this program.  If not, see <https://www.gnu.org/licenses/>.
 */

// Без WinForms и без Regex: меньше загруженных сборок = меньше памяти.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Globalization;
using System.IO;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using Microsoft.Win32;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;

static class W32
{
    const string U = "user32.dll";
    const string G = "gdi32.dll";
    const string K = "kernel32.dll";

    public delegate IntPtr WndProc(IntPtr h, uint msg, IntPtr w, IntPtr l);
    public delegate bool MonEnum(IntPtr hm, IntPtr hdc, ref RECT r, IntPtr data);

    [StructLayout(LayoutKind.Sequential)] public struct RECT { public int L, T, R, B; }
    [StructLayout(LayoutKind.Sequential)] public struct POINT { public int x, y; }
    [StructLayout(LayoutKind.Sequential)] public struct SIZE { public int cx, cy; }
    [StructLayout(LayoutKind.Sequential, Pack = 1)] public struct BLEND { public byte Op, Flags, Alpha, Format; }
    [StructLayout(LayoutKind.Sequential)]
    public struct MSG { public IntPtr hwnd; public uint message; public IntPtr wParam, lParam; public uint time; public POINT pt; }
    [StructLayout(LayoutKind.Sequential)]
    public struct BMIH { public uint size; public int w, h; public ushort planes, bpp; public uint comp, imgSize; public int xppm, yppm; public uint used, important; }
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    public struct WNDCLASSEX
    {
        public uint cbSize, style;
        public WndProc lpfnWndProc;
        public int cbClsExtra, cbWndExtra;
        public IntPtr hInstance, hIcon, hCursor, hbrBackground;
        public string lpszMenuName, lpszClassName;
        public IntPtr hIconSm;
    }

    [DllImport(U, CharSet = CharSet.Unicode)] public static extern ushort RegisterClassEx(ref WNDCLASSEX c);
    [DllImport(U, CharSet = CharSet.Unicode)] public static extern IntPtr CreateWindowEx(uint ex, string cls, string name, uint style, int x, int y, int w, int h, IntPtr parent, IntPtr menu, IntPtr inst, IntPtr param);
    [DllImport(U, CharSet = CharSet.Unicode)] public static extern IntPtr DefWindowProc(IntPtr h, uint msg, IntPtr w, IntPtr l);
    [DllImport(U, CharSet = CharSet.Unicode)] public static extern int GetMessage(out MSG m, IntPtr h, uint min, uint max);
    [DllImport(U, CharSet = CharSet.Unicode)] public static extern IntPtr DispatchMessage(ref MSG m);
    [DllImport(U)] public static extern UIntPtr SetTimer(IntPtr h, UIntPtr id, uint ms, IntPtr proc);
    [DllImport(U)] public static extern bool ShowWindow(IntPtr h, int cmd);
    [DllImport(U)] public static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int cx, int cy, uint flags);
    [DllImport(U)] public static extern bool UpdateLayeredWindow(IntPtr h, IntPtr hdcDst, ref POINT pDst, ref SIZE pSize, IntPtr hdcSrc, ref POINT pSrc, int key, ref BLEND bf, int flags);
    [DllImport(U, EntryPoint = "GetWindowLongW")] public static extern int GetWindowLong(IntPtr h, int idx);
    [DllImport(U, EntryPoint = "SetWindowLongW")] public static extern int SetWindowLong(IntPtr h, int idx, int val);
    [DllImport(U)] public static extern int GetSystemMetrics(int i);
    [DllImport(U)] public static extern bool EnumDisplayMonitors(IntPtr hdc, IntPtr clip, MonEnum cb, IntPtr data);
    [DllImport(U)] public static extern IntPtr LoadCursor(IntPtr inst, IntPtr name);
    [DllImport(U)] public static extern bool SetProcessDPIAware();
    [StructLayout(LayoutKind.Sequential)] public struct TME { public uint cbSize, dwFlags; public IntPtr hwndTrack; public uint dwHoverTime; }
    [DllImport(U)] public static extern bool TrackMouseEvent(ref TME t);
    [DllImport(U)] public static extern IntPtr SetCursor(IntPtr c);

    [DllImport(G)] public static extern IntPtr CreateCompatibleDC(IntPtr dc);
    [DllImport(G)] public static extern bool DeleteDC(IntPtr dc);
    [DllImport(G)] public static extern IntPtr SelectObject(IntPtr dc, IntPtr o);
    [DllImport(G)] public static extern bool DeleteObject(IntPtr o);
    [DllImport(G)] public static extern IntPtr CreateDIBSection(IntPtr dc, ref BMIH bi, uint usage, out IntPtr bits, IntPtr section, uint offset);

    [DllImport(K, CharSet = CharSet.Unicode)] public static extern IntPtr GetModuleHandle(string name);
    [DllImport(K)] public static extern IntPtr GetCurrentProcess();
    [DllImport(K)] public static extern bool SetPriorityClass(IntPtr p, uint cls);
    [DllImport(K)] public static extern bool SetProcessWorkingSetSize(IntPtr p, IntPtr min, IntPtr max);
}

static class Program
{
    static W32.WndProc proc = WndProcImpl;   // держим делегат живым
    static List<Mutex> locks = new List<Mutex>();

    static IntPtr WndProcImpl(IntPtr h, uint msg, IntPtr w, IntPtr l)
    {
        if (msg == 0x0113) // WM_TIMER
        {
            Widget a = Widget.Find(h);
            if (a != null) a.Tick();
            return IntPtr.Zero;
        }
        if (msg == 0x0021) return (IntPtr)3; // WM_MOUSEACTIVATE -> MA_NOACTIVATE
        if (msg == 0x007E) // WM_DISPLAYCHANGE
        {
            Widget b = Widget.Find(h);
            if (b != null) b.Invalidate();
            return IntPtr.Zero;
        }
        if (msg == 0x0200 || msg == 0x0202) // WM_MOUSEMOVE / WM_LBUTTONUP
        {
            Widget m = Widget.Find(h);
            if (m != null)
            {
                long lv = l.ToInt64();
                int mx = (short)(lv & 0xFFFF), my = (short)((lv >> 16) & 0xFFFF);
                if (msg == 0x0200) m.MouseMove(mx, my); else m.Click(mx, my);
            }
            return IntPtr.Zero;
        }
        if (msg == 0x02A3) // WM_MOUSELEAVE
        {
            Widget m2 = Widget.Find(h);
            if (m2 != null) m2.MouseLeave();
            return IntPtr.Zero;
        }
        if (msg == 0x0020) // WM_SETCURSOR
        {
            Widget m3 = Widget.Find(h);
            if (m3 != null && m3.HandCursor)
            {
                W32.SetCursor(W32.LoadCursor(IntPtr.Zero, (IntPtr)32649)); // IDC_HAND
                return (IntPtr)1;
            }
        }
        return W32.DefWindowProc(h, msg, w, l);
    }

    static void Main(string[] args)
    {
        try { W32.SetProcessDPIAware(); } catch { }
        try { W32.SetPriorityClass(W32.GetCurrentProcess(), 0x4000); } catch { } // BELOW_NORMAL

        string exeDir = AppDomain.CurrentDomain.BaseDirectory;
        List<string> files = new List<string>();
        if (args.Length > 0)
        {
            foreach (string a in args)
                files.Add(File.Exists(a) ? Path.GetFullPath(a) : Path.Combine(exeDir, a));
        }
        else files.AddRange(Directory.GetFiles(exeDir, "*.conf"));

        W32.WNDCLASSEX wc = new W32.WNDCLASSEX();
        wc.cbSize = (uint)Marshal.SizeOf(typeof(W32.WNDCLASSEX));
        wc.lpfnWndProc = proc;
        wc.hInstance = W32.GetModuleHandle(null);
        wc.hCursor = W32.LoadCursor(IntPtr.Zero, (IntPtr)32512);
        wc.lpszClassName = "conkywin";
        if (W32.RegisterClassEx(ref wc) == 0) return;

        int count = 0;
        foreach (string f in files)
        {
            if (!File.Exists(f)) continue;
            string full = Path.GetFullPath(f);
            // Один мьютекс на один конфиг: тот же виджет дважды не откроется,
            // разные виджеты уживаются (в одном или в разных процессах).
            string name = "Local\\conkywin_" + full.ToLowerInvariant().Replace('\\', '_').Replace('/', '_').Replace(':', '_');
            bool first;
            Mutex m = new Mutex(true, name, out first);
            if (!first) { m.Close(); continue; }
            locks.Add(m);
            new Widget(full);
            count++;
        }
        if (count == 0) return;

        W32.MSG msg;
        while (W32.GetMessage(out msg, IntPtr.Zero, 0, 0) > 0) W32.DispatchMessage(ref msg);
    }
}

class Config
{
    public Dictionary<string, string> S = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
    public List<string> Text = new List<string>();

    public static Config Load(string path)
    {
        Config c = new Config();
        string content;
        using (FileStream fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
        using (StreamReader sr = new StreamReader(fs, Encoding.UTF8))
            content = sr.ReadToEnd();
        bool inText = false;
        foreach (string raw in content.Replace("\r\n", "\n").Split('\n'))
        {
            if (inText) { c.Text.Add(raw); continue; }
            string l = raw.Trim();
            if (l.Length == 0 || l.StartsWith("#")) continue;
            if (l.Equals("TEXT", StringComparison.OrdinalIgnoreCase)) { inText = true; continue; }
            int i = l.IndexOf('=');
            if (i > 0) c.S[l.Substring(0, i).Trim()] = l.Substring(i + 1).Trim();
        }
        while (c.Text.Count > 0 && c.Text[c.Text.Count - 1].Trim().Length == 0) c.Text.RemoveAt(c.Text.Count - 1);
        return c;
    }

    public string Str(string k, string d) { string v; return S.TryGetValue(k, out v) && v.Length > 0 ? v : d; }
    public int Int(string k, int d) { int v; return int.TryParse(Str(k, ""), out v) ? v : d; }
    public double Dbl(string k, double d)
    {
        double v;
        return double.TryParse(Str(k, "").Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out v) ? v : d;
    }
    public bool Bool(string k, bool d)
    {
        string v = Str(k, "").ToLowerInvariant();
        if (v == "yes" || v == "true" || v == "1" || v == "on") return true;
        if (v == "no" || v == "false" || v == "0" || v == "off") return false;
        return d;
    }
    public Color Col(string k, Color d)
    {
        string v = Str(k, "");
        return v.Length == 0 ? d : Widget.ParseColor(v, d);
    }
}

class Tok { public string Lit; public string Name; public string Arg = ""; public int BarW = 100; public int VizH = 32, VizN = 24; public string Cmd; }

class FInfo { public Font F; public float Asc, H; public int Id; }

class Item
{
    public string Text = "";
    public Color Col;
    public FInfo Fi;
    public bool Bar, AlignR, Hr, Viz, Goto;
    public int VH;
    public float[] Vals;
    public string Cmd;
    public double Pct;
    public int W;
    public float Wd;
}

static class Slim
{
    static int last, n;
    // Сбрасываем рабочий набор процесса (раз в ~1.5 с) и изредка собираем мусор.
    public static void Maybe()
    {
        int now = Environment.TickCount;
        if (unchecked(now - last) < 1500) return;
        last = now;
        if (++n % 20 == 0) GC.Collect();
        W32.SetProcessWorkingSetSize(W32.GetCurrentProcess(), (IntPtr)(-1), (IntPtr)(-1));
    }
}

static class Sys
{
    static readonly object L = new object();
    public static CultureInfo Culture = CultureInfo.CurrentCulture;

    [DllImport("kernel32.dll")] static extern bool GetSystemTimes(out long idle, out long kernel, out long user);
    [DllImport("kernel32.dll")] static extern ulong GetTickCount64();
    [DllImport("kernel32.dll")] static extern bool GlobalMemoryStatusEx(ref MEM m);

    [StructLayout(LayoutKind.Sequential)]
    struct MEM
    {
        public uint len, load;
        public ulong totPhys, availPhys, totPage, availPage, totVirt, availVirt, availExt;
    }

    // ---- CPU (общий кэш: несколько виджетов не сбивают друг другу замеры) ----
    static long pIdle, pKern, pUser;
    static double cpu;
    static DateTime cpuT = DateTime.MinValue;

    public static double Cpu()
    {
        lock (L)
        {
            if ((DateTime.UtcNow - cpuT).TotalMilliseconds < 400) return cpu;
            long i, k, u;
            GetSystemTimes(out i, out k, out u);
            if (cpuT != DateTime.MinValue)
            {
                long tot = (k - pKern) + (u - pUser), idle = i - pIdle;
                cpu = tot > 0 ? 100.0 * (tot - idle) / tot : 0;
            }
            pIdle = i; pKern = k; pUser = u; cpuT = DateTime.UtcNow;
            return cpu;
        }
    }

    // ---- Память ----
    public static void Mem(out ulong total, out ulong avail)
    {
        MEM m = new MEM();
        m.len = (uint)Marshal.SizeOf(typeof(MEM));
        GlobalMemoryStatusEx(ref m);
        total = m.totPhys; avail = m.availPhys;
    }

    // ---- Сеть ----
    class NetState { public long Rx, Tx; public DateTime T = DateTime.MinValue; public double Down, Up; }
    static Dictionary<string, NetState> nets = new Dictionary<string, NetState>();

    static double Delta(long cur, long prev)
    {
        long d = cur - prev;
        if (d < 0) d = prev > (1L << 31) ? d + (1L << 32) : 0; // переполнение 32-бит счётчика
        return d;
    }

    public static void Net(string filter, out double down, out double up)
    {
        lock (L)
        {
            NetState s;
            if (!nets.TryGetValue(filter, out s)) { s = new NetState(); nets[filter] = s; }
            double dt = (DateTime.UtcNow - s.T).TotalSeconds;
            if (dt >= 0.4)
            {
                long rx = 0, tx = 0;
                foreach (NetworkInterface ni in NetworkInterface.GetAllNetworkInterfaces())
                {
                    if (ni.OperationalStatus != OperationalStatus.Up) continue;
                    if (ni.NetworkInterfaceType == NetworkInterfaceType.Loopback || ni.NetworkInterfaceType == NetworkInterfaceType.Tunnel) continue;
                    if (filter.Length > 0 && ni.Name.IndexOf(filter, StringComparison.OrdinalIgnoreCase) < 0) continue;
                    IPv4InterfaceStatistics st = ni.GetIPv4Statistics();
                    rx += st.BytesReceived; tx += st.BytesSent;
                }
                if (s.T != DateTime.MinValue) { s.Down = Delta(rx, s.Rx) / dt; s.Up = Delta(tx, s.Tx) / dt; }
                s.Rx = rx; s.Tx = tx; s.T = DateTime.UtcNow;
            }
            down = s.Down; up = s.Up;
        }
    }

    // ---- Диски ----
    public static bool Disk(string a, out long total, out long free)
    {
        total = free = 0;
        try
        {
            if (a.Length == 0) a = Path.GetPathRoot(Environment.SystemDirectory);
            DriveInfo d = new DriveInfo(a);
            if (!d.IsReady) return false;
            total = d.TotalSize; free = d.TotalFreeSpace;
            return true;
        }
        catch { return false; }
    }

    // ---- exec / execi (асинхронно, результат кэшируется) ----
    class ExecEntry { public string Out = ""; public DateTime Last = DateTime.MinValue; public bool Running; }
    static Dictionary<string, ExecEntry> execs = new Dictionary<string, ExecEntry>();

    static string Exec(string cmd, double sec)
    {
        lock (L)
        {
            ExecEntry e;
            if (!execs.TryGetValue(cmd, out e)) { e = new ExecEntry(); execs[cmd] = e; }
            if (!e.Running && (DateTime.UtcNow - e.Last).TotalSeconds >= sec)
            {
                e.Running = true;
                ThreadPool.QueueUserWorkItem(delegate(object o) { RunCmd(cmd, e); });
            }
            return e.Out;
        }
    }

    static void RunCmd(string cmd, ExecEntry e)
    {
        string o = "";
        try
        {
            ProcessStartInfo psi = new ProcessStartInfo("cmd.exe", "/c " + cmd);
            psi.UseShellExecute = false;
            psi.RedirectStandardOutput = true;
            psi.CreateNoWindow = true;
            psi.StandardOutputEncoding = Encoding.GetEncoding(CultureInfo.CurrentCulture.TextInfo.OEMCodePage);
            using (Process p = Process.Start(psi)) { o = p.StandardOutput.ReadToEnd(); p.WaitForExit(); }
        }
        catch (Exception) { o = "error"; }
        o = o.Trim();
        int nl = o.IndexOf('\n');
        if (nl >= 0) o = o.Substring(0, nl).TrimEnd();
        lock (L) { e.Out = o; e.Last = DateTime.UtcNow; e.Running = false; }
    }

    // ---- Частота и имя процессора (powrprof: дёшево, без счётчиков производительности) ----
    [DllImport("powrprof.dll")] static extern uint CallNtPowerInformation(int level, IntPtr inBuf, int inLen, IntPtr outBuf, int outLen);

    static string cpuName = "CPU";
    static int baseMhz = -1;

    static void CpuInfo()
    {
        if (baseMhz >= 0) return;
        baseMhz = 0;
        try
        {
            using (RegistryKey k = Registry.LocalMachine.OpenSubKey(@"HARDWARE\DESCRIPTION\System\CentralProcessor\0"))
            {
                if (k != null)
                {
                    object m = k.GetValue("~MHz");
                    if (m != null) baseMhz = Convert.ToInt32(m);
                    object nm = k.GetValue("ProcessorNameString");
                    if (nm != null) cpuName = nm.ToString().Trim();
                }
            }
        }
        catch { }
    }

    public static string CpuName() { lock (L) { CpuInfo(); return cpuName; } }

    public static string CpuFreq()
    {
        lock (L)
        {
            CpuInfo();
            int mhz = 0;
            try
            {
                int cores = Environment.ProcessorCount;
                IntPtr buf = Marshal.AllocHGlobal(24 * cores);
                try
                {
                    // PROCESSOR_POWER_INFORMATION: 6 x ULONG, CurrentMhz по смещению 8
                    if (CallNtPowerInformation(11, IntPtr.Zero, 0, buf, 24 * cores) == 0)
                    {
                        long sum = 0;
                        for (int i = 0; i < cores; i++) sum += (uint)Marshal.ReadInt32(buf, i * 24 + 8);
                        mhz = (int)(sum / cores);
                    }
                }
                finally { Marshal.FreeHGlobal(buf); }
            }
            catch { }
            if (mhz <= 0) mhz = baseMhz;
            if (mhz <= 0) return "n/a";
            return mhz >= 1000 ? (mhz / 1000.0).ToString("0.00", Culture) + " GHz" : mhz + " MHz";
        }
    }

    // ---- Топ процессов (по имени, суммируем однотипные: chrome, svchost...) ----
    class PInfo { public string Name; public long Mem; public double CpuMs, Cpu; public int Count; }
    static List<PInfo> topCpu, topMem;
    static DateTime topT = DateTime.MinValue, prevT = DateTime.MinValue;
    static Dictionary<string, double> prevCpu = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);
    static bool wantCpu;

    static void RefreshTop()
    {
        DateTime now = DateTime.UtcNow;
        if ((now - topT).TotalMilliseconds < 1500) return;
        Dictionary<string, PInfo> d = new Dictionary<string, PInfo>(StringComparer.OrdinalIgnoreCase);
        foreach (Process p in Process.GetProcesses())
        {
            try
            {
                string n = p.ProcessName;
                if (n == "Idle") continue;
                PInfo i;
                if (!d.TryGetValue(n, out i)) { i = new PInfo(); i.Name = n; d[n] = i; }
                i.Count++;
                i.Mem += p.WorkingSet64;
                if (wantCpu)
                {
                    try { i.CpuMs += p.TotalProcessorTime.TotalMilliseconds; } catch { }
                }
            }
            catch { }
            finally { p.Dispose(); }
        }
        if (wantCpu)
        {
            double dt = (now - prevT).TotalMilliseconds * Environment.ProcessorCount;
            Dictionary<string, double> cur = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);
            foreach (PInfo i in d.Values)
            {
                double prev;
                if (prevT != DateTime.MinValue && dt > 0 && prevCpu.TryGetValue(i.Name, out prev))
                    i.Cpu = Math.Max(0, (i.CpuMs - prev) / dt * 100.0);
                cur[i.Name] = i.CpuMs;
            }
            prevCpu = cur;
            prevT = now;
        }
        topMem = new List<PInfo>(d.Values);
        topMem.Sort(delegate(PInfo a, PInfo b) { return b.Mem.CompareTo(a.Mem); });
        topCpu = new List<PInfo>(d.Values);
        topCpu.Sort(delegate(PInfo a, PInfo b) { return b.Cpu.CompareTo(a.Cpu); });
        topT = now;
    }

    // ${top_cpu name 1} ${top_cpu cpu 1} ${top_cpu mem 1} ${top_mem name 2} ...
    static string Top(bool byCpu, string a)
    {
        string[] p = a.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
        int idx;
        if (p.Length < 2 || !int.TryParse(p[1], out idx) || idx < 1) return "top?";
        lock (L)
        {
            if (byCpu) wantCpu = true;
            RefreshTop();
            List<PInfo> l = byCpu ? topCpu : topMem;
            if (l == null || idx > l.Count) return "-";
            PInfo i = l[idx - 1];
            switch (p[0].ToLowerInvariant())
            {
                case "name": return i.Name;
                case "cpu": return i.Cpu.ToString("0.0", Culture);
                case "mem": return Human(i.Mem);
                case "count": return i.Count.ToString();
            }
        }
        return "top?";
    }

    // ---- ping (асинхронно, раз в 5 секунд) ----
    static Dictionary<string, ExecEntry> pings = new Dictionary<string, ExecEntry>();

    static string PingStr(string host)
    {
        lock (L)
        {
            ExecEntry e;
            if (!pings.TryGetValue(host, out e)) { e = new ExecEntry(); pings[host] = e; }
            if (!e.Running && (DateTime.UtcNow - e.Last).TotalSeconds >= 5)
            {
                e.Running = true;
                ThreadPool.QueueUserWorkItem(delegate(object o) { DoPing(host, e); });
            }
            return e.Out.Length == 0 ? "..." : e.Out;
        }
    }

    static void DoPing(string host, ExecEntry e)
    {
        string r;
        try
        {
            using (Ping p = new Ping())
            {
                PingReply rep = p.Send(host, 1500);
                r = rep.Status == IPStatus.Success ? rep.RoundtripTime + " ms" : "timeout";
            }
        }
        catch (Exception) { r = "error"; }
        lock (L) { e.Out = r; e.Last = DateTime.UtcNow; e.Running = false; }
    }

    // ---- локальный IPv4 ----
    static Dictionary<string, string> ips = new Dictionary<string, string>();
    static DateTime ipT = DateTime.MinValue;

    static string Ip(string filter)
    {
        lock (L)
        {
            if ((DateTime.UtcNow - ipT).TotalSeconds >= 5) { ips.Clear(); ipT = DateTime.UtcNow; }
            string r;
            if (ips.TryGetValue(filter, out r)) return r;
            r = "n/a";
            try
            {
                foreach (NetworkInterface ni in NetworkInterface.GetAllNetworkInterfaces())
                {
                    if (ni.OperationalStatus != OperationalStatus.Up) continue;
                    if (ni.NetworkInterfaceType == NetworkInterfaceType.Loopback || ni.NetworkInterfaceType == NetworkInterfaceType.Tunnel) continue;
                    if (filter.Length > 0 && ni.Name.IndexOf(filter, StringComparison.OrdinalIgnoreCase) < 0) continue;
                    foreach (UnicastIPAddressInformation ua in ni.GetIPProperties().UnicastAddresses)
                    {
                        if (ua.Address.AddressFamily == AddressFamily.InterNetwork) { r = ua.Address.ToString(); break; }
                    }
                    if (r != "n/a") break;
                }
            }
            catch { }
            ips[filter] = r;
            return r;
        }
    }

    // ---- обрезка длинных строк: ${now_title 36} ----
    public static string Trunc(string s, string a)
    {
        int m;
        if (a.Length > 0 && int.TryParse(a, out m) && m > 3 && s.Length > m) return s.Substring(0, m - 3) + "...";
        return s;
    }

    // ---- погода (Open-Meteo, без ключей API) ----
    public static string WeatherCity = "London", WeatherUnits = "metric";

    class WData
    {
        public string City = "", Resolved = "";
        public bool Imperial, Ok, Failed, Running;
        public double Temp, Feels, Wind;
        public int Hum, Code;
        public DateTime[] Dates = new DateTime[0];
        public int[] Codes = new int[0];
        public double[] Hi = new double[0], Lo = new double[0];
        public DateTime Next = DateTime.MinValue;
    }
    static Dictionary<string, WData> weather = new Dictionary<string, WData>();

    static string HttpGet(string url)
    {
        try { ServicePointManager.SecurityProtocol = (SecurityProtocolType)(3072 | 768 | 192); } catch { } // TLS 1.2/1.1/1.0
        HttpWebRequest rq = (HttpWebRequest)WebRequest.Create(url);
        rq.Timeout = 10000;
        rq.ReadWriteTimeout = 10000;
        rq.UserAgent = "conkywin/1.0";
        using (WebResponse rs = rq.GetResponse())
        using (StreamReader sr = new StreamReader(rs.GetResponseStream(), Encoding.UTF8))
            return sr.ReadToEnd();
    }

    // минимальный разбор JSON: значение по ключу и массив по ключу
    static string JVal(string j, string key, int from)
    {
        int i = j.IndexOf("\"" + key + "\":", from, StringComparison.Ordinal);
        if (i < 0) return null;
        i += key.Length + 3;
        while (i < j.Length && j[i] == ' ') i++;
        if (i < j.Length && j[i] == '"')
        {
            int q = j.IndexOf('"', i + 1);
            return q < 0 ? null : j.Substring(i + 1, q - i - 1);
        }
        int e = i;
        while (e < j.Length && j[e] != ',' && j[e] != '}' && j[e] != ']') e++;
        return j.Substring(i, e - i);
    }

    static string[] JArr(string j, string key, int from)
    {
        int i = j.IndexOf("\"" + key + "\":", from, StringComparison.Ordinal);
        if (i < 0) return new string[0];
        int a = j.IndexOf('[', i);
        int e = a < 0 ? -1 : j.IndexOf(']', a);
        if (a < 0 || e < 0) return new string[0];
        string[] p = j.Substring(a + 1, e - a - 1).Split(',');
        for (int k = 0; k < p.Length; k++) p[k] = p[k].Trim().Trim('"');
        return p;
    }

    static double Num(string s)
    {
        double v;
        return s != null && double.TryParse(s.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out v) ? v : double.NaN;
    }

    static string WDesc(int c)
    {
        switch (c)
        {
            case 0: return "Clear sky";
            case 1: return "Mostly clear";
            case 2: return "Partly cloudy";
            case 3: return "Overcast";
            case 45: case 48: return "Fog";
            case 51: case 53: case 55: return "Drizzle";
            case 56: case 57: return "Freezing drizzle";
            case 61: return "Light rain";
            case 63: return "Rain";
            case 65: return "Heavy rain";
            case 66: case 67: return "Freezing rain";
            case 71: return "Light snow";
            case 73: return "Snow";
            case 75: return "Heavy snow";
            case 77: return "Snow grains";
            case 80: case 81: case 82: return "Rain showers";
            case 85: case 86: return "Snow showers";
            case 95: return "Thunderstorm";
            case 96: case 99: return "Thunderstorm, hail";
        }
        return "Unknown";
    }

    static string WIcon(int c)
    {
        if (c == 0 || c == 1) return "\u2600";
        if (c == 2) return "\u26C5";
        if (c == 3 || c == 45 || c == 48) return "\u2601";
        if ((c >= 51 && c <= 67) || (c >= 80 && c <= 82)) return "\u2614";
        if ((c >= 71 && c <= 77) || c == 85 || c == 86) return "\u2744";
        if (c >= 95) return "\u26A1";
        return "?";
    }

    static string Deg(double v, bool imp)
    {
        if (double.IsNaN(v)) return "n/a";
        return ((int)Math.Round(v)).ToString() + "\u00B0" + (imp ? "F" : "C");
    }

    static void FetchWeather(WData w)
    {
        bool ok = false;
        try
        {
            string g = HttpGet("https://geocoding-api.open-meteo.com/v1/search?name=" + Uri.EscapeDataString(w.City) + "&count=1&language=en&format=json");
            int ri = g.IndexOf("\"results\"", StringComparison.Ordinal);
            if (ri < 0) throw new InvalidOperationException("city not found: " + w.City);
            string lat = JVal(g, "latitude", ri), lon = JVal(g, "longitude", ri);
            string nm = JVal(g, "name", ri), co = JVal(g, "country", ri);
            string url = "https://api.open-meteo.com/v1/forecast?latitude=" + lat + "&longitude=" + lon
                + "&current=temperature_2m,apparent_temperature,relative_humidity_2m,weather_code,wind_speed_10m"
                + "&daily=weather_code,temperature_2m_max,temperature_2m_min&timezone=auto&forecast_days=4"
                + (w.Imperial ? "&temperature_unit=fahrenheit&wind_speed_unit=mph" : "");
            string j = HttpGet(url);
            int ci = j.IndexOf("\"current\":{", StringComparison.Ordinal);
            int di = j.IndexOf("\"daily\":{", StringComparison.Ordinal);
            if (ci < 0 || di < 0) throw new InvalidOperationException("bad weather response");
            double t = Num(JVal(j, "temperature_2m", ci)), f = Num(JVal(j, "apparent_temperature", ci));
            double wd = Num(JVal(j, "wind_speed_10m", ci)), hm = Num(JVal(j, "relative_humidity_2m", ci));
            double cd = Num(JVal(j, "weather_code", ci));
            string[] dt = JArr(j, "time", di), dc = JArr(j, "weather_code", di);
            string[] dh = JArr(j, "temperature_2m_max", di), dl = JArr(j, "temperature_2m_min", di);
            int cnt = Math.Min(Math.Min(dt.Length, dc.Length), Math.Min(dh.Length, dl.Length));
            DateTime[] dates = new DateTime[cnt];
            int[] codes = new int[cnt];
            double[] hi = new double[cnt], lo = new double[cnt];
            for (int i = 0; i < cnt; i++)
            {
                DateTime d;
                if (!DateTime.TryParseExact(dt[i], "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out d)) d = DateTime.Today.AddDays(i);
                dates[i] = d;
                codes[i] = (int)Num(dc[i]);
                hi[i] = Num(dh[i]);
                lo[i] = Num(dl[i]);
            }
            lock (L)
            {
                w.Resolved = (nm ?? w.City) + (string.IsNullOrEmpty(co) ? "" : ", " + co);
                w.Temp = t; w.Feels = f; w.Wind = wd;
                w.Hum = double.IsNaN(hm) ? 0 : (int)Math.Round(hm);
                w.Code = double.IsNaN(cd) ? -1 : (int)cd;
                w.Dates = dates; w.Codes = codes; w.Hi = hi; w.Lo = lo;
                w.Ok = true; w.Failed = false;
                w.Next = DateTime.UtcNow.AddMinutes(15);
            }
            ok = true;
        }
        catch (Exception ex) { Log.Write("weather (" + w.City + "): " + ex.Message); }
        lock (L)
        {
            if (!ok) { w.Failed = true; w.Next = DateTime.UtcNow.AddMinutes(2); }
            w.Running = false;
        }
    }

    // ${weather_temp} ${weather_feels} ${weather_desc} ${weather_icon} ${weather_humidity}
    // ${weather_wind} ${weather_city} ${weather_day N name|desc|icon|hi|lo}
    static string Weather(string n, string a)
    {
        lock (L)
        {
            string key = WeatherCity + "|" + WeatherUnits;
            WData w;
            if (!weather.TryGetValue(key, out w))
            {
                w = new WData();
                w.City = WeatherCity;
                w.Imperial = WeatherUnits == "imperial";
                weather[key] = w;
            }
            if (!w.Running && DateTime.UtcNow >= w.Next)
            {
                w.Running = true;
                ThreadPool.QueueUserWorkItem(delegate(object o) { FetchWeather(w); });
            }
            if (n == "weather_city") return w.Resolved.Length > 0 ? w.Resolved : w.City;
            if (!w.Ok) return w.Failed ? "n/a" : "...";
            switch (n)
            {
                case "weather_temp": return Deg(w.Temp, w.Imperial);
                case "weather_feels": return Deg(w.Feels, w.Imperial);
                case "weather_desc": return WDesc(w.Code);
                case "weather_icon": return WIcon(w.Code);
                case "weather_humidity": return w.Hum + "%";
                case "weather_wind": return ((int)Math.Round(w.Wind)).ToString() + (w.Imperial ? " mph" : " km/h");
                case "weather_day":
                    {
                        string[] p = a.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
                        int idx;
                        if (p.Length < 2 || !int.TryParse(p[0], out idx) || idx < 0 || idx >= w.Dates.Length) return "-";
                        switch (p[1].ToLowerInvariant())
                        {
                            case "name": return idx == 0 ? "Today" : w.Dates[idx].ToString("ddd", Culture);
                            case "desc": return WDesc(w.Codes[idx]);
                            case "icon": return WIcon(w.Codes[idx]);
                            case "hi": return Deg(w.Hi[idx], w.Imperial);
                            case "lo": return Deg(w.Lo[idx], w.Imperial);
                        }
                        return "-";
                    }
            }
            return "weather?";
        }
    }

    // ---- Форматирование ----
    public static string Human(double b)
    {
        string[] u = { "B", "KiB", "MiB", "GiB", "TiB" };
        int i = 0;
        while (b >= 1024 && i < 4) { b /= 1024; i++; }
        return (i == 0 ? ((long)b).ToString() : b.ToString("0.#", Culture)) + " " + u[i];
    }

    static string Time(string fmt)
    {
        StringBuilder sb = new StringBuilder();
        for (int i = 0; i < fmt.Length; i++)
        {
            char c = fmt[i];
            if (c == '%' && i + 1 < fmt.Length)
            {
                char f = fmt[++i];
                string m;
                switch (f)
                {
                    case 'H': m = "HH"; break;
                    case 'I': m = "hh"; break;
                    case 'M': m = "mm"; break;
                    case 'S': m = "ss"; break;
                    case 'd': m = "dd"; break;
                    case 'e': m = "%d"; break;
                    case 'm': m = "MM"; break;
                    case 'Y': m = "yyyy"; break;
                    case 'y': m = "yy"; break;
                    case 'A': m = "dddd"; break;
                    case 'a': m = "ddd"; break;
                    case 'B': m = "MMMM"; break;
                    case 'b': m = "MMM"; break;
                    case 'p': m = "tt"; break;
                    default: m = "\\" + f; break;
                }
                sb.Append(m);
            }
            else sb.Append('\\').Append(c);
        }
        return DateTime.Now.ToString(sb.ToString(), Culture);
    }

    // ---- Значение для баров (0..100) ----
    public static double Pct(string kind, string arg)
    {
        switch (kind)
        {
            case "cpu": return Cpu();
            case "mem":
                {
                    ulong t, a; Mem(out t, out a);
                    return t == 0 ? 0 : 100.0 * (t - a) / t;
                }
            case "fs":
                {
                    long t, f;
                    return Disk(arg, out t, out f) && t > 0 ? 100.0 * (t - f) / t : 0;
                }
        }
        return 0;
    }

    // ---- ${переменные} (имя уже в нижнем регистре) ----
    public static string Eval(string n, string a)
    {
        switch (n)
        {
            case "cpu": return ((int)Math.Round(Cpu())).ToString();
            case "mem": return ((int)Math.Round(Pct("mem", ""))).ToString();
            case "memused":
            case "memfree":
            case "memtotal":
                {
                    ulong t, av; Mem(out t, out av);
                    return Human(n == "memused" ? t - av : n == "memfree" ? av : t);
                }
            case "fs_used":
            case "fs_free":
            case "fs_size":
                {
                    long t, f;
                    if (!Disk(a, out t, out f)) return "n/a";
                    return Human(n == "fs_used" ? t - f : n == "fs_free" ? f : t);
                }
            case "fs_perc": return ((int)Math.Round(Pct("fs", a))).ToString();
            case "net_down":
            case "net_up":
                {
                    double d, u; Net(a, out d, out u);
                    return Human(n == "net_down" ? d : u) + "/s";
                }
            case "uptime":
                {
                    TimeSpan ts = TimeSpan.FromMilliseconds(GetTickCount64());
                    string hms = string.Format("{0:00}:{1:00}:{2:00}", ts.Hours, ts.Minutes, ts.Seconds);
                    return ts.Days > 0 ? ts.Days + "d " + hms : hms;
                }
            case "weather_city":
            case "weather_temp":
            case "weather_feels":
            case "weather_desc":
            case "weather_icon":
            case "weather_humidity":
            case "weather_wind":
            case "weather_day":
                return Weather(n, a);
            case "now_state": return Audio.Now().State;
            case "now_app": return Trunc(Audio.Now().App, a);
            case "now_title":
                {
                    NowInfo ni = Audio.Now();
                    if (ni.State != "Playing") return "Nothing playing";
                    return Trunc(ni.Title.Length > 0 ? ni.Title : "(no title)", a);
                }
            case "now_artist": return Trunc(Audio.Now().Artist, a);
            case "now_track": return Trunc(Audio.Now().Track, a);
            case "cpu_freq": return CpuFreq();
            case "cpu_name": return CpuName();
            case "ping": return PingStr(a.Length == 0 ? "8.8.8.8" : a);
            case "ip": return Ip(a);
            case "top_cpu": return Top(true, a);
            case "top_mem": return Top(false, a);
            case "time": return Time(a.Length == 0 ? "%H:%M:%S" : a);
            case "hostname": return Environment.MachineName;
            case "user": return Environment.UserName;
            case "exec": return Exec(a, 0);
            case "execi":
                {
                    int sp = a.IndexOf(' ');
                    double sec;
                    if (sp > 0 && double.TryParse(a.Substring(0, sp), NumberStyles.Float, CultureInfo.InvariantCulture, out sec))
                        return Exec(a.Substring(sp + 1).Trim(), sec);
                    return "execi?";
                }
        }
        return "${" + n + "}?";
    }
}

static class Log
{
    static string last = "";
    public static void Write(string msg)
    {
        if (msg == last) return;
        last = msg;
        try { File.AppendAllText(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "conkywin.log"), DateTime.Now + " " + msg + "\r\n"); } catch { }
    }
}

class Hit { public int X, Y, W, H; public string Cmd; }

class NowInfo { public string App = "", Title = "", Artist = "", Track = "", State = "Idle"; }

// ---------------- Core Audio (Vista/Win7+): COM-интерфейсы ----------------
[ComImport, Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")]
class MMDeviceEnumeratorCom { }

[ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IMMDeviceEnumerator
{
    [PreserveSig] int EnumAudioEndpoints(int dataFlow, int stateMask, out IntPtr devices);
    [PreserveSig] int GetDefaultAudioEndpoint(int dataFlow, int role, out IMMDevice device);
}

[ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IMMDevice
{
    [PreserveSig] int Activate(ref Guid iid, int clsCtx, IntPtr activationParams, [MarshalAs(UnmanagedType.IUnknown)] out object iface);
}

[ComImport, Guid("77AA99A0-1BD6-484F-8BC7-2C654C9A9B6F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IAudioSessionManager2
{
    [PreserveSig] int GetAudioSessionControl(IntPtr sessionGuid, int streamFlags, out IntPtr sessionControl);
    [PreserveSig] int GetSimpleAudioVolume(IntPtr sessionGuid, int streamFlags, out IntPtr volume);
    [PreserveSig] int GetSessionEnumerator(out IAudioSessionEnumerator sessionEnum);
}

[ComImport, Guid("E2F5BB11-0570-40CA-ACDD-3AA01277DEE8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IAudioSessionEnumerator
{
    [PreserveSig] int GetCount(out int count);
    [PreserveSig] int GetSession(int index, out IAudioSessionControl2 session);
}

[ComImport, Guid("BFB7FF88-7239-4FC9-8FA2-07C950BE9C6D"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IAudioSessionControl2
{
    [PreserveSig] int GetState(out int state);
    [PreserveSig] int GetDisplayName(out IntPtr name);
    [PreserveSig] int SetDisplayName(IntPtr value, IntPtr ctx);
    [PreserveSig] int GetIconPath(out IntPtr path);
    [PreserveSig] int SetIconPath(IntPtr value, IntPtr ctx);
    [PreserveSig] int GetGroupingParam(out Guid g);
    [PreserveSig] int SetGroupingParam(ref Guid g, ref Guid ctx);
    [PreserveSig] int RegisterAudioSessionNotification(IntPtr n);
    [PreserveSig] int UnregisterAudioSessionNotification(IntPtr n);
    [PreserveSig] int GetSessionIdentifier(out IntPtr id);
    [PreserveSig] int GetSessionInstanceIdentifier(out IntPtr id);
    [PreserveSig] int GetProcessId(out uint pid);
    [PreserveSig] int IsSystemSoundsSession();
    [PreserveSig] int SetDuckingPreference(int optOut);
}

[ComImport, Guid("1CB9AD4C-DBFA-4C32-B178-C2F568A703B2"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IAudioClient
{
    [PreserveSig] int Initialize(int shareMode, int streamFlags, long hnsBufferDuration, long hnsPeriodicity, IntPtr pFormat, IntPtr audioSessionGuid);
    [PreserveSig] int GetBufferSize(out uint bufferFrameCount);
    [PreserveSig] int GetStreamLatency(out long latency);
    [PreserveSig] int GetCurrentPadding(out uint padding);
    [PreserveSig] int IsFormatSupported(int shareMode, IntPtr pFormat, out IntPtr closestMatch);
    [PreserveSig] int GetMixFormat(out IntPtr deviceFormat);
    [PreserveSig] int GetDevicePeriod(out long defaultPeriod, out long minimumPeriod);
    [PreserveSig] int Start();
    [PreserveSig] int Stop();
    [PreserveSig] int Reset();
    [PreserveSig] int SetEventHandle(IntPtr eventHandle);
    [PreserveSig] int GetService(ref Guid riid, [MarshalAs(UnmanagedType.IUnknown)] out object service);
}

[ComImport, Guid("C8ADBD64-E71E-48A0-A4DE-185C395CD317"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IAudioCaptureClient
{
    [PreserveSig] int GetBuffer(out IntPtr data, out uint numFrames, out uint flags, out ulong devicePosition, out ulong qpcPosition);
    [PreserveSig] int ReleaseBuffer(uint numFramesRead);
    [PreserveSig] int GetNextPacketSize(out uint numFramesInNextPacket);
}

static class Audio
{
    static readonly object L = new object();
    static readonly object ringLock = new object();

    static IMMDevice DefaultRender()
    {
        IMMDeviceEnumerator en = (IMMDeviceEnumerator)new MMDeviceEnumeratorCom();
        try
        {
            IMMDevice dev;
            return en.GetDefaultAudioEndpoint(0, 0, out dev) == 0 ? dev : null; // eRender, eConsole
        }
        finally { Marshal.ReleaseComObject(en); }
    }

    // ================= Now playing: активные аудио-сессии -> процесс -> заголовок окна =================
    static NowInfo now = new NowInfo();
    static DateTime nowT = DateTime.MinValue;

    public static NowInfo Now()
    {
        lock (L)
        {
            if ((DateTime.UtcNow - nowT).TotalMilliseconds < 900) return now;
            nowT = DateTime.UtcNow;
            NowInfo ni = new NowInfo();
            try { Probe(ni); } catch (Exception ex) { Log.Write("now playing: " + ex.Message); }
            now = ni;
            return ni;
        }
    }

    static void Copy(NowInfo f, NowInfo t)
    {
        t.App = f.App; t.Title = f.Title; t.Artist = f.Artist; t.Track = f.Track; t.State = f.State;
    }

    static void Probe(NowInfo ni)
    {
        IMMDevice dev = DefaultRender();
        if (dev == null) return;
        IAudioSessionManager2 mgr = null;
        IAudioSessionEnumerator se = null;
        try
        {
            object o;
            Guid iid = new Guid("77AA99A0-1BD6-484F-8BC7-2C654C9A9B6F");
            if (dev.Activate(ref iid, 23, IntPtr.Zero, out o) != 0 || o == null) return; // CLSCTX_ALL
            mgr = (IAudioSessionManager2)o;
            if (mgr.GetSessionEnumerator(out se) != 0 || se == null) return;
            int count;
            se.GetCount(out count);
            bool any = false;
            for (int i = 0; i < count; i++)
            {
                IAudioSessionControl2 sc = null;
                try
                {
                    if (se.GetSession(i, out sc) != 0 || sc == null) continue;
                    int st;
                    sc.GetState(out st);
                    if (st != 1) continue;                       // только активные (звук идёт)
                    if (sc.IsSystemSoundsSession() == 0) continue; // S_OK = системные звуки
                    uint pid;
                    sc.GetProcessId(out pid);
                    if (pid == 0) continue;
                    NowInfo t = new NowInfo();
                    bool hasTitle = Describe((int)pid, t);
                    if (!any) { Copy(t, ni); any = true; }
                    if (hasTitle) { Copy(t, ni); return; }
                }
                finally { if (sc != null) Marshal.ReleaseComObject(sc); }
            }
        }
        finally
        {
            if (se != null) Marshal.ReleaseComObject(se);
            if (mgr != null) Marshal.ReleaseComObject(mgr);
            Marshal.ReleaseComObject(dev);
        }
    }

    static readonly string[] suffixes = {
        " - YouTube Music", " - YouTube", " - Google Chrome", " - Mozilla Firefox", " - Microsoft Edge",
        " - Opera", " - Brave", " - Chromium", " - Yandex Browser", " - Yandex", " - VLC media player",
        " [foobar2000]", " - foobar2000", " - Winamp", " - AIMP" };

    static readonly string[] genericTitles = {
        "spotify", "spotify free", "spotify premium", "windows media player", "vlc media player",
        "winamp", "foobar2000", "aimp", "youtube", "new tab", "google chrome", "mozilla firefox" };

    static string Clean(string t)
    {
        t = t.Trim();
        bool changed = true;
        while (changed)
        {
            changed = false;
            foreach (string suf in suffixes)
            {
                if (t.EndsWith(suf, StringComparison.OrdinalIgnoreCase))
                {
                    t = t.Substring(0, t.Length - suf.Length).TrimEnd();
                    changed = true;
                }
            }
        }
        foreach (string gt in genericTitles)
            if (t.Equals(gt, StringComparison.OrdinalIgnoreCase)) return "";
        return t;
    }

    static string Friendly(string name)
    {
        if (name == null || name.Length == 0) return "Unknown";
        switch (name.ToLowerInvariant())
        {
            case "spotify": return "Spotify";
            case "chrome": return "Chrome";
            case "firefox": return "Firefox";
            case "msedge": return "Edge";
            case "opera": return "Opera";
            case "brave": return "Brave";
            case "vlc": return "VLC";
            case "foobar2000": return "foobar2000";
            case "wmplayer": return "Windows Media Player";
            case "winamp": return "Winamp";
            case "aimp": return "AIMP";
            case "itunes": return "iTunes";
            case "browser": return "Browser";
        }
        return char.ToUpperInvariant(name[0]) + name.Substring(1);
    }

    // true, если удалось найти осмысленный заголовок
    static bool Describe(int pid, NowInfo t)
    {
        t.State = "Playing";
        string name = "", title = "";
        try
        {
            using (Process p = Process.GetProcessById(pid))
            {
                name = p.ProcessName;
                title = p.MainWindowTitle;
            }
            if (title.Length == 0)
            {
                // у браузеров/Spotify звук идёт в дочернем процессе без окна - ищем окно среди одноимённых
                foreach (Process q in Process.GetProcessesByName(name))
                {
                    try { if (title.Length == 0 && q.MainWindowTitle.Length > 0) title = q.MainWindowTitle; }
                    catch { }
                    finally { q.Dispose(); }
                }
            }
        }
        catch { }
        t.App = Friendly(name);
        title = Clean(title);
        t.Title = title;
        int d = title.IndexOf(" - ", StringComparison.Ordinal);
        if (d > 0) { t.Artist = title.Substring(0, d).Trim(); t.Track = title.Substring(d + 3).Trim(); }
        else { t.Artist = ""; t.Track = title; }
        return title.Length > 0;
    }

    // ================= Визуализатор: WASAPI loopback + FFT =================
    const int RING = 8192, FFT = 2048;
    static float[] ring = new float[RING];
    static int ringPos;
    static long written;
    static int sampleRate = 48000;
    static bool capStarted;
    static float[] fbuf = new float[0];
    static short[] sbuf = new short[0];
    static float[] win = MakeWin();
    static float[] re = new float[FFT], im = new float[FFT];
    static float[] smooth = new float[0];
    static float[] lastOut;
    static int lastN, lastTick;
    static long lastWritten;

    static float[] MakeWin()
    {
        float[] w = new float[FFT];
        for (int i = 0; i < FFT; i++) w[i] = (float)(0.5 - 0.5 * Math.Cos(2.0 * Math.PI * i / (FFT - 1)));
        return w;
    }

    static void StartCapture()
    {
        if (capStarted) return;
        capStarted = true;
        Thread t = new Thread(CaptureLoop);
        t.IsBackground = true;
        t.Priority = ThreadPriority.BelowNormal;
        t.Start();
    }

    static void CaptureLoop()
    {
        while (true)
        {
            try { RunCapture(); }
            catch (Exception ex) { Log.Write("capture: " + ex.Message); }
            Thread.Sleep(2000);
        }
    }

    static void RunCapture()
    {
        IMMDevice dev = DefaultRender();
        if (dev == null) return;
        IAudioClient ac = null;
        IAudioCaptureClient cc = null;
        IntPtr fmt = IntPtr.Zero;
        try
        {
            object o;
            Guid iid = new Guid("1CB9AD4C-DBFA-4C32-B178-C2F568A703B2");
            if (dev.Activate(ref iid, 23, IntPtr.Zero, out o) != 0 || o == null) return;
            ac = (IAudioClient)o;
            if (ac.GetMixFormat(out fmt) != 0) return;
            int tag = Marshal.ReadInt16(fmt, 0) & 0xFFFF;
            int ch = Marshal.ReadInt16(fmt, 2);
            int rate = Marshal.ReadInt32(fmt, 4);
            int bits = Marshal.ReadInt16(fmt, 14);
            bool isFloat = tag == 3;
            if (tag == 0xFFFE) isFloat = Marshal.ReadInt32(fmt, 24) == 3; // SubFormat = IEEE float?
            if (ch < 1) return;
            sampleRate = rate;
            // SHARED, LOOPBACK (0x00020000), буфер 1 с
            if (ac.Initialize(0, 0x00020000, 10000000L, 0L, fmt, IntPtr.Zero) != 0) return;
            Guid ccIid = new Guid("C8ADBD64-E71E-48A0-A4DE-185C395CD317");
            object so;
            if (ac.GetService(ref ccIid, out so) != 0 || so == null) return;
            cc = (IAudioCaptureClient)so;
            if (ac.Start() != 0) return;

            int idle = 0;
            while (true)
            {
                uint packet;
                if (cc.GetNextPacketSize(out packet) != 0) break;
                if (packet == 0) { idle++; Thread.Sleep(idle > 50 ? 100 : 15); continue; }
                idle = 0;
                while (packet > 0)
                {
                    IntPtr data; uint frames, flags; ulong dpos, qpos;
                    if (cc.GetBuffer(out data, out frames, out flags, out dpos, out qpos) != 0) return;
                    PushFrames(data, (int)frames, ch, bits, isFloat, (flags & 2) != 0); // 2 = SILENT
                    cc.ReleaseBuffer(frames);
                    if (cc.GetNextPacketSize(out packet) != 0) break;
                }
            }
        }
        finally
        {
            if (ac != null) { try { ac.Stop(); } catch { } Marshal.ReleaseComObject(ac); }
            if (cc != null) Marshal.ReleaseComObject(cc);
            if (fmt != IntPtr.Zero) Marshal.FreeCoTaskMem(fmt);
            Marshal.ReleaseComObject(dev);
        }
    }

    static void PushFrames(IntPtr data, int frames, int ch, int bits, bool isFloat, bool silent)
    {
        int n = frames * ch;
        if (!silent)
        {
            if (isFloat && bits == 32) { if (fbuf.Length < n) fbuf = new float[n]; Marshal.Copy(data, fbuf, 0, n); }
            else if (bits == 16) { if (sbuf.Length < n) sbuf = new short[n]; Marshal.Copy(data, sbuf, 0, n); }
            else silent = true; // 24/32-bit PCM не поддерживаем - считаем тишиной
        }
        lock (ringLock)
        {
            for (int f = 0; f < frames; f++)
            {
                float sum = 0;
                if (!silent)
                {
                    int o = f * ch;
                    if (isFloat) { for (int c = 0; c < ch; c++) sum += fbuf[o + c]; }
                    else { for (int c = 0; c < ch; c++) sum += sbuf[o + c] / 32768f; }
                    sum /= ch;
                }
                ring[ringPos] = sum;
                ringPos = (ringPos + 1) & (RING - 1);
            }
            written += frames;
        }
    }

    static void Fft(float[] xr, float[] xi)
    {
        int n = xr.Length;
        for (int i = 1, j = 0; i < n; i++)
        {
            int bit = n >> 1;
            for (; (j & bit) != 0; bit >>= 1) j ^= bit;
            j ^= bit;
            if (i < j)
            {
                float t = xr[i]; xr[i] = xr[j]; xr[j] = t;
                t = xi[i]; xi[i] = xi[j]; xi[j] = t;
            }
        }
        for (int len = 2; len <= n; len <<= 1)
        {
            double ang = -2.0 * Math.PI / len;
            float wlr = (float)Math.Cos(ang), wli = (float)Math.Sin(ang);
            int half = len >> 1;
            for (int i = 0; i < n; i += len)
            {
                float wr = 1f, wi = 0f;
                for (int k = 0; k < half; k++)
                {
                    int a = i + k, b = a + half;
                    float ur = xr[a], ui = xi[a];
                    float vr = xr[b] * wr - xi[b] * wi, vi = xr[b] * wi + xi[b] * wr;
                    xr[a] = ur + vr; xi[a] = ui + vi;
                    xr[b] = ur - vr; xi[b] = ui - vi;
                    float nwr = wr * wlr - wi * wli;
                    wi = wr * wli + wi * wlr;
                    wr = nwr;
                }
            }
        }
    }

    // n полос (логарифмическая шкала 40 Гц .. 16 кГц), значения 0..1, с "гравитацией" как у cava
    public static float[] Bands(int n)
    {
        if (n < 1) n = 1;
        if (n > 128) n = 128;
        StartCapture();
        int nowTick = Environment.TickCount;
        if (lastOut != null && lastN == n && unchecked(nowTick - lastTick) < 10) return (float[])lastOut.Clone();
        float dt = lastN == n ? Math.Min(0.25f, unchecked(nowTick - lastTick) / 1000f) : 0.04f;

        long w;
        lock (ringLock)
        {
            w = written;
            for (int i = 0; i < FFT; i++)
            {
                re[i] = ring[(ringPos - FFT + i) & (RING - 1)] * win[i];
                im[i] = 0f;
            }
        }
        bool fresh = w != lastWritten;   // нет новых сэмплов = звук остановлен
        lastWritten = w;

        float[] v = new float[n];
        if (fresh)
        {
            Fft(re, im);
            double fMax = Math.Min(16000.0, sampleRate / 2.0 - 100.0), fMin = 40.0;
            double binHz = (double)sampleRate / FFT;
            for (int b = 0; b < n; b++)
            {
                double f0 = fMin * Math.Pow(fMax / fMin, (double)b / n);
                double f1 = fMin * Math.Pow(fMax / fMin, (double)(b + 1) / n);
                int k0 = (int)Math.Floor(f0 / binHz), k1 = (int)Math.Ceiling(f1 / binHz);
                if (k0 < 1) k0 = 1;
                if (k1 <= k0) k1 = k0 + 1;
                if (k1 > FFT / 2) k1 = FFT / 2;
                float mx = 0f;
                for (int k = k0; k < k1; k++)
                {
                    float m2 = re[k] * re[k] + im[k] * im[k];
                    if (m2 > mx) mx = m2;
                }
                double mag = Math.Sqrt(mx) / (FFT / 4.0);
                double db = 20.0 * Math.Log10(mag + 1e-9) + 10.0 * b / Math.Max(1, n - 1); // лёгкий подъём высоких
                double lv = (db + 70.0) / 55.0;
                v[b] = (float)Math.Max(0.0, Math.Min(1.0, lv));
            }
        }

        if (smooth.Length != n) smooth = new float[n];
        for (int b = 0; b < n; b++)
        {
            float sv = smooth[b];
            if (v[b] > sv) sv += (v[b] - sv) * 0.75f;
            else sv = Math.Max(v[b], sv - dt * 2.0f);
            smooth[b] = sv;
            v[b] = sv;
        }
        lastOut = v; lastN = n; lastTick = nowTick;
        return (float[])v.Clone();
    }
}

class Widget
{
    static Dictionary<IntPtr, Widget> map = new Dictionary<IntPtr, Widget>();
    static Dictionary<string, Color> colorCache = new Dictionary<string, Color>(StringComparer.OrdinalIgnoreCase);

    public static Widget Find(IntPtr h) { Widget w; return map.TryGetValue(h, out w) ? w : null; }

    public static Color ParseColor(string s, Color d)
    {
        Color c;
        if (colorCache.TryGetValue(s, out c)) return c;
        try { c = ColorTranslator.FromHtml(s.Trim()); } catch { return d; }
        colorCache[s] = c;
        return c;
    }

    string path;
    DateTime stamp;
    int lastCheck;
    IntPtr hwnd, memDc, dib, oldObj;
    Bitmap mb, bmp;
    Graphics mg, g;
    int bw, bh;
    StringFormat sf;
    StringBuilder sig = new StringBuilder();
    string lastSig = "", lastErr = "";
    bool dirty = true;
    int ticks;

    List<List<Tok>> tpl = new List<List<Tok>>();
    Dictionary<string, FInfo> fonts = new Dictionary<string, FInfo>(StringComparer.OrdinalIgnoreCase);
    Dictionary<int, SolidBrush> brushes = new Dictionary<int, SolidBrush>();
    FInfo defFont;
    Color defCol, bgCol;
    int bgAlpha, pad, margin, gapX, gapY, minW, minH, monitor;
    bool block;
    string align = "top_left", layer = "bottom";
    CultureInfo culture = CultureInfo.CurrentCulture;
    string weatherCity = "London", weatherUnits = "metric";
    List<Hit> hits = new List<Hit>();
    int hover = -1;
    bool tracking;

    public Widget(string configPath)
    {
        path = configPath;
        mb = new Bitmap(1, 1);
        mb.SetResolution(96f, 96f);
        mg = Graphics.FromImage(mb);
        mg.TextRenderingHint = TextRenderingHint.AntiAlias;
        sf = new StringFormat(StringFormat.GenericTypographic);
        sf.FormatFlags |= StringFormatFlags.MeasureTrailingSpaces | StringFormatFlags.NoWrap;

        // LAYERED | TOOLWINDOW | NOACTIVATE, WS_POPUP
        hwnd = W32.CreateWindowEx(0x80000 | 0x80 | 0x08000000, "conkywin", "conkywin: " + Path.GetFileName(path),
            0x80000000u, 0, 0, 1, 1, IntPtr.Zero, IntPtr.Zero, W32.GetModuleHandle(null), IntPtr.Zero);
        if (hwnd == IntPtr.Zero) throw new InvalidOperationException("CreateWindowEx failed");
        map[hwnd] = this;

        Reload(true);
        W32.ShowWindow(hwnd, 8); // SW_SHOWNA
        Tick();
    }

    public void Invalidate() { dirty = true; }

    // ---------- шрифты ----------
    static Font MakeFont(string spec)
    {
        string[] p = spec.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
        float size = 10; FontStyle st = FontStyle.Regular; int n = p.Length;
        while (n > 1)
        {
            string last = p[n - 1].ToLowerInvariant();
            float v;
            if (last == "bold") { st |= FontStyle.Bold; n--; }
            else if (last == "italic") { st |= FontStyle.Italic; n--; }
            else if (float.TryParse(p[n - 1], NumberStyles.Float, CultureInfo.InvariantCulture, out v)) { size = v; n--; }
            else break;
        }
        string name = n == 0 ? "Consolas" : string.Join(" ", p, 0, n);
        return new Font(name, size, st, GraphicsUnit.Point);
    }

    FInfo GetFont(string spec)
    {
        FInfo fi;
        if (fonts.TryGetValue(spec, out fi)) return fi;
        Font f = MakeFont(spec);
        fi = new FInfo();
        fi.F = f;
        fi.Id = fonts.Count + 1;
        fi.H = f.GetHeight(mg);
        using (FontFamily ff = f.FontFamily)
        {
            float sizePx = f.SizeInPoints * mg.DpiY / 72f;
            fi.Asc = ff.GetCellAscent(f.Style) * sizePx / ff.GetEmHeight(f.Style);
        }
        if (fi.Asc > fi.H) fi.Asc = fi.H;
        fonts[spec] = fi;
        return fi;
    }

    SolidBrush GetBrush(Color c)
    {
        SolidBrush b;
        int k = c.ToArgb();
        if (!brushes.TryGetValue(k, out b)) { b = new SolidBrush(c); brushes[k] = b; }
        return b;
    }

    // ---------- шаблон ----------
    static List<Tok> ParseLine(string s)
    {
        List<Tok> toks = new List<Tok>();
        int pos = 0;
        while (pos < s.Length)
        {
            int a = s.IndexOf("${", pos, StringComparison.Ordinal);
            int b = a < 0 ? -1 : s.IndexOf('}', a + 2);
            if (a < 0 || b < 0)
            {
                Tok lt = new Tok(); lt.Lit = s.Substring(pos); toks.Add(lt);
                break;
            }
            if (a > pos) { Tok lt2 = new Tok(); lt2.Lit = s.Substring(pos, a - pos); toks.Add(lt2); }
            string inner = s.Substring(a + 2, b - a - 2).Trim();
            int sp = inner.IndexOf(' ');
            Tok t = new Tok();
            t.Name = (sp < 0 ? inner : inner.Substring(0, sp)).ToLowerInvariant();
            t.Arg = sp < 0 ? "" : inner.Substring(sp + 1).Trim();
            if (t.Name.Length > 3 && t.Name.EndsWith("bar"))
            {
                string arg = t.Arg;
                int ls = arg.LastIndexOf(' '), wv;
                string last = ls >= 0 ? arg.Substring(ls + 1) : arg;
                if (int.TryParse(last, out wv)) { t.BarW = wv; t.Arg = ls >= 0 ? arg.Substring(0, ls).Trim() : ""; }
            }
            if (t.Name == "viz")
            {
                string[] vp = t.Arg.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
                int vv;
                if (vp.Length > 0 && int.TryParse(vp[0], out vv)) t.BarW = vv;
                if (vp.Length > 1 && int.TryParse(vp[1], out vv)) t.VizH = vv;
                if (vp.Length > 2 && int.TryParse(vp[2], out vv)) t.VizN = vv;
            }
            else if (t.Name == "goto")
            {
                int gv;
                if (int.TryParse(t.Arg, out gv)) t.BarW = gv;
            }
            else if (t.Name == "link")
            {
                int pipe = t.Arg.IndexOf('|');
                if (pipe >= 0) { t.Cmd = t.Arg.Substring(pipe + 1).Trim(); t.Arg = t.Arg.Substring(0, pipe).Trim(); }
            }
            toks.Add(t);
            pos = b + 1;
        }
        return toks;
    }

    // ---------- загрузка конфига ----------
    void Reload(bool first)
    {
        Config c;
        try
        {
            DateTime st = File.GetLastWriteTimeUtc(path);
            c = Config.Load(path);
            stamp = st;
        }
        catch
        {
            if (!first) return; // файл занят редактором - попробуем позже
            c = new Config();
            c.Text.Add("Cannot read config: " + path);
        }

        foreach (FInfo f in fonts.Values) f.F.Dispose();
        fonts.Clear();
        foreach (SolidBrush b in brushes.Values) b.Dispose();
        brushes.Clear();

        defFont = GetFont(c.Str("font", "Consolas 10"));
        defCol = c.Col("default_color", Color.FromArgb(0xDD, 0xDD, 0xDD));
        bgCol = c.Col("background", Color.Black);
        bgAlpha = Math.Max(0, Math.Min(255, c.Int("background_alpha", 0)));
        pad = c.Int("padding", 10);
        margin = Math.Max(0, c.Int("margin", 0));
        gapX = c.Int("gap_x", 20);
        gapY = c.Int("gap_y", 20);
        minW = c.Int("minimum_width", 0);
        minH = c.Int("minimum_height", 0);
        monitor = c.Int("monitor", -1);
        align = c.Str("alignment", "top_left").ToLowerInvariant();
        layer = c.Str("layer", "bottom").ToLowerInvariant();
        block = c.Bool("block_icons", false);
        weatherCity = c.Str("weather_city", "London");
        weatherUnits = c.Str("weather_units", "metric").ToLowerInvariant();
        string loc = c.Str("locale", "");
        try { culture = loc.Length == 0 ? CultureInfo.CurrentCulture : new CultureInfo(loc); }
        catch { culture = CultureInfo.CurrentCulture; }

        tpl = new List<List<Tok>>();
        foreach (string line in c.Text) tpl.Add(ParseLine(line.Replace("\t", "    ")));

        bool hasLinks = false;
        foreach (List<Tok> tl in tpl)
            foreach (Tok tk in tl)
                if (tk.Name == "link" && tk.Cmd != null) hasLinks = true;
        bool clickThrough = !block && !hasLinks && c.Bool("click_through", true);
        int ex = W32.GetWindowLong(hwnd, -20);
        ex = clickThrough ? (ex | 0x20) : (ex & ~0x20); // WS_EX_TRANSPARENT
        W32.SetWindowLong(hwnd, -20, ex);

        double iv = c.Dbl("update_interval", 1.0);
        W32.SetTimer(hwnd, (UIntPtr)1, (uint)Math.Max(30, iv * 1000), IntPtr.Zero);
        dirty = true;
    }

    public void Tick()
    {
        try
        {
            int now = Environment.TickCount;
            if (unchecked(now - lastCheck) >= 2000)
            {
                lastCheck = now;
                if (File.GetLastWriteTimeUtc(path) != stamp) Reload(false);
            }
            Render();
            Slim.Maybe();
        }
        catch (Exception ex)
        {
            string msg = ex.ToString();
            if (msg == lastErr) return;
            lastErr = msg;
            try { File.AppendAllText(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "conkywin.log"), DateTime.Now + " " + path + "\r\n" + msg + "\r\n"); } catch { }
        }
    }

    // ---------- мышь: кнопки ${link Label|command} ----------
    public bool HandCursor { get { return hover >= 0; } }

    int HitTest(int x, int y)
    {
        for (int i = 0; i < hits.Count; i++)
        {
            Hit h = hits[i];
            if (x >= h.X && x < h.X + h.W && y >= h.Y && y < h.Y + h.H) return i;
        }
        return -1;
    }

    public void MouseMove(int x, int y)
    {
        if (!tracking)
        {
            W32.TME t = new W32.TME();
            t.cbSize = (uint)Marshal.SizeOf(typeof(W32.TME));
            t.dwFlags = 2; // TME_LEAVE
            t.hwndTrack = hwnd;
            W32.TrackMouseEvent(ref t);
            tracking = true;
        }
        int i = HitTest(x, y);
        if (i != hover) { hover = i; Tick(); }
    }

    public void MouseLeave()
    {
        tracking = false;
        if (hover != -1) { hover = -1; Tick(); }
    }

    public void Click(int x, int y)
    {
        int i = HitTest(x, y);
        if (i >= 0) Launch(hits[i].Cmd);
    }

    static void Launch(string cmd)
    {
        try
        {
            cmd = Environment.ExpandEnvironmentVariables(cmd.Trim());
            string file = cmd, args = "";
            if (cmd.StartsWith("\""))
            {
                int q = cmd.IndexOf('"', 1);
                if (q > 0) { file = cmd.Substring(1, q - 1); args = cmd.Substring(q + 1).Trim(); }
            }
            else if (cmd.IndexOf("://", StringComparison.Ordinal) < 0)
            {
                int sp = cmd.IndexOf(' ');
                if (sp > 0) { file = cmd.Substring(0, sp); args = cmd.Substring(sp + 1).Trim(); }
            }
            ProcessStartInfo psi = new ProcessStartInfo(file, args);
            psi.UseShellExecute = true;
            Process p = Process.Start(psi);
            // наш процесс работает с приоритетом "ниже среднего" - запущенные программы его наследуют
            if (p != null) { try { p.PriorityClass = ProcessPriorityClass.Normal; } catch { } p.Dispose(); }
        }
        catch (Exception ex) { Log.Write("launch '" + cmd + "': " + ex.Message); }
    }

    // ---------- вычисление значений ----------
    List<List<Item>> Build()
    {
        Sys.Culture = culture;
        Sys.WeatherCity = weatherCity;
        Sys.WeatherUnits = weatherUnits;
        List<List<Item>> res = new List<List<Item>>(tpl.Count);
        Color col = defCol;   // цвет и шрифт сохраняются между строками, как в Conky
        FInfo fi = defFont;
        foreach (List<Tok> toks in tpl)
        {
            List<Item> line = new List<Item>(toks.Count);
            foreach (Tok t in toks)
            {
                Item it = new Item();
                if (t.Name == null) { it.Text = t.Lit; it.Col = col; it.Fi = fi; line.Add(it); continue; }
                if (t.Name == "color") { col = t.Arg.Length == 0 ? defCol : ParseColor(t.Arg, defCol); continue; }
                if (t.Name == "font") { fi = t.Arg.Length == 0 ? defFont : GetFont(t.Arg); continue; }
                it.Col = col; it.Fi = fi;
                if (t.Name == "hr") { it.Hr = true; line.Add(it); continue; }
                if (t.Name == "goto") { it.Goto = true; it.W = t.BarW; line.Add(it); continue; }
                if (t.Name == "link" && t.Cmd != null) { it.Text = t.Arg; it.Cmd = t.Cmd; line.Add(it); continue; }
                if (t.Name == "viz")
                {
                    it.Viz = true; it.W = t.BarW; it.VH = t.VizH;
                    it.Vals = Audio.Bands(t.VizN);
                    line.Add(it);
                    continue;
                }
                if (t.Name == "alignr") { it.AlignR = true; line.Add(it); continue; }
                if (t.Name.Length > 3 && t.Name.EndsWith("bar"))
                {
                    it.Bar = true; it.W = t.BarW;
                    it.Pct = Sys.Pct(t.Name.Substring(0, t.Name.Length - 3), t.Arg);
                    line.Add(it);
                    continue;
                }
                it.Text = Sys.Eval(t.Name, t.Arg);
                line.Add(it);
            }
            res.Add(line);
        }
        return res;
    }

    // ---------- поверхность (DIB, рисуем прямо в память окна) ----------
    void EnsureSurface(int W, int H)
    {
        if (bmp != null && bw == W && bh == H) return;
        FreeSurface();
        if (memDc == IntPtr.Zero) memDc = W32.CreateCompatibleDC(IntPtr.Zero);
        W32.BMIH bi = new W32.BMIH();
        bi.size = 40; bi.w = W; bi.h = -H; bi.planes = 1; bi.bpp = 32;
        IntPtr bits;
        dib = W32.CreateDIBSection(memDc, ref bi, 0, out bits, IntPtr.Zero, 0);
        if (dib == IntPtr.Zero) throw new InvalidOperationException("CreateDIBSection failed");
        oldObj = W32.SelectObject(memDc, dib);
        bmp = new Bitmap(W, H, W * 4, PixelFormat.Format32bppPArgb, bits);
        bmp.SetResolution(96f, 96f);
        g = Graphics.FromImage(bmp);
        g.TextRenderingHint = TextRenderingHint.AntiAlias;
        bw = W; bh = H;
    }

    void FreeSurface()
    {
        if (g != null) { g.Dispose(); g = null; }
        if (bmp != null) { bmp.Dispose(); bmp = null; }
        if (dib != IntPtr.Zero)
        {
            W32.SelectObject(memDc, oldObj);
            W32.DeleteObject(dib);
            dib = IntPtr.Zero;
        }
    }

    static W32.RECT GetMon(int idx)
    {
        W32.RECT primary = new W32.RECT();
        primary.R = W32.GetSystemMetrics(0);
        primary.B = W32.GetSystemMetrics(1);
        if (idx < 0) return primary;
        List<W32.RECT> list = new List<W32.RECT>();
        W32.MonEnum cb = delegate(IntPtr hm, IntPtr hdc, ref W32.RECT r, IntPtr d) { list.Add(r); return true; };
        W32.EnumDisplayMonitors(IntPtr.Zero, IntPtr.Zero, cb, IntPtr.Zero);
        return idx < list.Count ? list[idx] : primary;
    }

    // ---------- отрисовка ----------
    void Render()
    {
        List<List<Item>> lines = Build();

        // Если ничего не изменилось - ничего не рисуем и не трогаем окно.
        sig.Length = 0;
        foreach (List<Item> line in lines)
        {
            foreach (Item it in line)
            {
                if (it.AlignR) sig.Append('\u0002');
                else if (it.Hr) sig.Append('\u0004').Append(it.Col.ToArgb());
                else if (it.Goto) sig.Append('\u0006').Append(it.W);
                else if (it.Viz)
                {
                    sig.Append('\u0005').Append(it.W).Append(',').Append(it.VH).Append(',').Append(it.Col.ToArgb()).Append(':');
                    for (int vi = 0; vi < it.Vals.Length; vi++) sig.Append((int)(it.Vals[vi] * it.VH)).Append(',');
                }
                else if (it.Bar) sig.Append('\u0003').Append((int)it.Pct).Append(',').Append(it.W).Append(',').Append(it.Col.ToArgb()).Append(',').Append(it.Fi.Id);
                else sig.Append(it.Text).Append('\u0001').Append(it.Col.ToArgb()).Append(',').Append(it.Fi.Id);
            }
            sig.Append('\n');
        }
        sig.Append('\u0007').Append(hover);
        string s = sig.ToString();
        ticks++;
        if (!dirty && s == lastSig && ticks % 30 != 0) return;
        lastSig = s; dirty = false;

        // 1) размеры
        int n = lines.Count;
        float[] asc = new float[n], lh = new float[n], right = new float[n];
        float contentW = 0, totalH = 0;
        float hrH = (float)Math.Ceiling(defFont.H * 0.55f) + 2;
        for (int i = 0; i < n; i++)
        {
            float l = 0, r = 0, maxAsc = 0, maxBelow = 0;
            bool isRight = false, any = false, hrLine = false;
            foreach (Item it in lines[i])
            {
                if (it.Hr) { hrLine = true; continue; }
                if (it.AlignR) { isRight = true; continue; }
                if (it.Goto) { it.Wd = 0; l = it.W; continue; }
                it.Wd = (it.Bar || it.Viz) ? it.W : (it.Text.Length == 0 ? 0 : mg.MeasureString(it.Text, it.Fi.F, 100000, sf).Width);
                if (isRight) r += it.Wd; else l += it.Wd;
                if (it.Viz)
                {
                    any = true;
                    if (it.VH > maxAsc) maxAsc = it.VH;
                }
                else if (it.Bar || it.Text.Length > 0)
                {
                    any = true;
                    if (it.Fi.Asc > maxAsc) maxAsc = it.Fi.Asc;
                    if (it.Fi.H - it.Fi.Asc > maxBelow) maxBelow = it.Fi.H - it.Fi.Asc;
                }
            }
            if (hrLine) { asc[i] = 0; lh[i] = hrH; totalH += hrH; continue; }
            if (!any) { maxAsc = defFont.Asc; maxBelow = defFont.H - defFont.Asc; }
            asc[i] = maxAsc;
            lh[i] = (float)Math.Ceiling(maxAsc + maxBelow) + 1;
            right[i] = r;
            totalH += lh[i];
            float tot = isRight ? l + r + 8 : l;
            if (tot > contentW) contentW = tot;
        }
        int W = (int)Math.Ceiling(Math.Max(minW, contentW + 2 * pad)) + 2 * margin;
        int H = (int)Math.Ceiling(Math.Max(minH, totalH + 2 * pad)) + 2 * margin;
        if (W < 1) W = 1;
        if (H < 1) H = 1;

        // 2) рисование
        EnsureSurface(W, H);
        // block_icons: почти невидимая заливка (alpha=1) делает всю область "твёрдой"
        // для мыши - ярлыки на рабочем столе нельзя перетащить под виджет.
        g.Clear(block ? Color.FromArgb(1, 0, 0, 0) : Color.Transparent);
        if (bgAlpha > 0)
            g.FillRectangle(GetBrush(Color.FromArgb(bgAlpha, bgCol)), margin, margin, W - 2 * margin, H - 2 * margin);

        List<Hit> newHits = new List<Hit>();
        int li = 0;
        float y = margin + pad;
        for (int i = 0; i < n; i++)
        {
            float x = margin + pad;
            foreach (Item it in lines[i])
            {
                if (it.Hr)
                {
                    g.FillRectangle(GetBrush(Color.FromArgb(140, it.Col)), margin + pad, (float)Math.Floor(y + lh[i] / 2f), W - 2 * (margin + pad), 1f);
                    continue;
                }
                if (it.Goto) { x = margin + pad + it.W; continue; }
                if (it.AlignR) { x = W - margin - pad - right[i]; continue; }
                float iy = y + asc[i] - it.Fi.Asc;
                if (it.Viz)
                {
                    int vn = it.Vals.Length;
                    float vgap = vn > 1 ? 2f : 0f;
                    float vbw = Math.Max(1f, (it.W - vgap * (vn - 1)) / vn);
                    float baseY = y + asc[i];
                    for (int vi = 0; vi < vn; vi++)
                    {
                        float vbh = Math.Max(1f, it.Vals[vi] * it.VH);
                        g.FillRectangle(GetBrush(it.Col), x + vi * (vbw + vgap), baseY - vbh, vbw, vbh);
                    }
                }
                else if (it.Bar)
                {
                    float barH = Math.Max(4f, it.Fi.H * 0.55f);
                    float by = iy + (it.Fi.H - barH) / 2f;
                    float fw = (float)(it.W * Math.Max(0, Math.Min(100, it.Pct)) / 100.0);
                    g.FillRectangle(GetBrush(Color.FromArgb(70, it.Col)), x, by, it.W, barH);
                    g.FillRectangle(GetBrush(it.Col), x, by, fw, barH);
                }
                else if (it.Text.Length > 0)
                {
                    if (it.Cmd != null)
                    {
                        if (li == hover) g.FillRectangle(GetBrush(Color.FromArgb(60, 255, 255, 255)), x - 3, y, it.Wd + 6, lh[i]);
                        Hit hit = new Hit();
                        hit.X = (int)(x - 3); hit.Y = (int)y; hit.W = (int)(it.Wd + 6); hit.H = (int)lh[i];
                        hit.Cmd = it.Cmd;
                        newHits.Add(hit);
                        li++;
                    }
                    g.DrawString(it.Text, it.Fi.F, GetBrush(it.Col), x, iy, sf);
                }
                x += it.Wd;
            }
            y += lh[i];
        }

        hits = newHits;

        // 3) позиция
        W32.RECT b = GetMon(monitor);
        int bwid = b.R - b.L, bhei = b.B - b.T, px, py;
        if (align.Contains("left")) px = b.L + gapX;
        else if (align.Contains("right")) px = b.R - W - gapX;
        else px = b.L + (bwid - W) / 2;
        if (align.Contains("top")) py = b.T + gapY;
        else if (align.Contains("bottom")) py = b.B - H - gapY;
        else py = b.T + (bhei - H) / 2;

        W32.POINT dst = new W32.POINT(); dst.x = px; dst.y = py;
        W32.POINT src = new W32.POINT();
        W32.SIZE size = new W32.SIZE(); size.cx = W; size.cy = H;
        W32.BLEND bf = new W32.BLEND(); bf.Op = 0; bf.Flags = 0; bf.Alpha = 255; bf.Format = 1; // AC_SRC_OVER, AC_SRC_ALPHA
        W32.UpdateLayeredWindow(hwnd, IntPtr.Zero, ref dst, ref size, memDc, ref src, 0, ref bf, 2); // ULW_ALPHA

        if (layer == "bottom") W32.SetWindowPos(hwnd, (IntPtr)1, 0, 0, 0, 0, 0x13);        // HWND_BOTTOM
        else if (layer == "top") W32.SetWindowPos(hwnd, (IntPtr)(-1), 0, 0, 0, 0, 0x13);   // HWND_TOPMOST
    }
}
