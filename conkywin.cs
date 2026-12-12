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
using System.Drawing.Drawing2D;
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
using System.Xml;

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

    public delegate bool WinEnum(IntPtr h, IntPtr l);
    [DllImport(U)] public static extern bool EnumWindows(WinEnum cb, IntPtr l);
    [DllImport(U)] public static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
    [DllImport(U, CharSet = CharSet.Unicode)] public static extern int GetWindowText(IntPtr h, StringBuilder sb, int max);
    [DllImport(U)] public static extern bool IsWindowVisible(IntPtr h);
    [DllImport(U, CharSet = CharSet.Unicode)] public static extern IntPtr FindWindow(string cls, string title);
    [DllImport(U)] public static extern IntPtr SendMessageTimeout(IntPtr h, uint msg, IntPtr w, IntPtr l, uint flags, uint timeout, out IntPtr result);
    [DllImport(K)] public static extern IntPtr OpenProcess(uint access, bool inherit, uint pid);
    [DllImport(K)] public static extern bool ReadProcessMemory(IntPtr p, IntPtr addr, byte[] buf, int size, out IntPtr read);
    [DllImport(K)] public static extern bool CloseHandle(IntPtr h);
    [DllImport(G, CharSet = CharSet.Unicode)] public static extern IntPtr CreateFont(int h, int w, int esc, int orient, int weight, uint italic, uint underline, uint strike, uint charset, uint outPrec, uint clipPrec, uint quality, uint pitchFamily, string face);
    [DllImport(G, CharSet = CharSet.Unicode)] public static extern uint GetGlyphIndices(IntPtr dc, string s, int count, ushort[] idx, uint flags);
    [DllImport(G, CharSet = CharSet.Unicode)] public static extern int GetTextFace(IntPtr dc, int count, StringBuilder face);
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
        Widget.DisposeAll();
        Res.DisposeAll();
        Fnt.DisposeAll();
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

class Tok { public string Lit; public string Name; public string Arg = ""; public int BarW = 100; public int VizH = 32, VizN = 24; public string Cmd; public int ImgW, ImgH; public string Full = ""; }

class FInfo { public Font F; public float Asc, H, Size; public int Id; public string Family = ""; public FontFile File; public FontStyle St; }

class Run { public string T; public FInfo Fi; public float W; }

class Item
{
    public string Text = "";
    public Color Col;
    public FInfo Fi;
    public bool Bar, AlignR, Hr, Viz, Goto, Image;
    public Bitmap Img;
    public List<Run> Runs;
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
        Res.Sweep();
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
                    if (ni.State == "Stopped") return "Nothing playing";
                    return Trunc(ni.Title.Length > 0 ? ni.Title : "(no title)", a);
                }
            case "now_artist": return Trunc(Audio.Now().Artist, a);
            case "now_track": return Trunc(Audio.Now().Track, a);
            case "now_album": return Trunc(Audio.Now().Album, a);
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

    // ================= Now playing: логика в классе Media; здесь - перечисление аудио-сессий =================
    public static NowInfo Now() { return Media.Now(); }

    // Сессии устройства вывода по умолчанию (системные звуки исключены): процесс и состояние.
    public static List<ASess> Sessions()
    {
        List<ASess> res = new List<ASess>();
        IMMDevice dev = DefaultRender();
        if (dev == null) return res;
        IAudioSessionManager2 mgr = null;
        IAudioSessionEnumerator se = null;
        try
        {
            object o;
            Guid iid = new Guid("77AA99A0-1BD6-484F-8BC7-2C654C9A9B6F");
            if (dev.Activate(ref iid, 23, IntPtr.Zero, out o) != 0 || o == null) return res; // CLSCTX_ALL
            mgr = (IAudioSessionManager2)o;
            if (mgr.GetSessionEnumerator(out se) != 0 || se == null) return res;
            int count;
            se.GetCount(out count);
            for (int i = 0; i < count; i++)
            {
                IAudioSessionControl2 sc = null;
                try
                {
                    if (se.GetSession(i, out sc) != 0 || sc == null) continue;
                    int st;
                    sc.GetState(out st);
                    if (st != 0 && st != 1) continue;              // 2 = истекла
                    if (sc.IsSystemSoundsSession() == 0) continue; // S_OK = системные звуки
                    uint pid;
                    sc.GetProcessId(out pid);
                    if (pid == 0) continue;
                    ASess a = new ASess();
                    a.Pid = pid; a.State = st;
                    res.Add(a);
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
        return res;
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

// ---------------- Загрузчик ресурсов: изображения, иконки, SVG (общий кэш для всех виджетов) ----------------
static class Res
{
    class Entry { public Bitmap Bmp; public int Last; public long Bytes; }
    static Dictionary<string, Entry> cache = new Dictionary<string, Entry>(StringComparer.Ordinal);
    static Dictionary<string, long[]> stamps = new Dictionary<string, long[]>(StringComparer.OrdinalIgnoreCase);
    static Dictionary<string, bool> reported = new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase);
    static long total;
    const long MaxBytes = 48L * 1024 * 1024;   // потолок кэша картинок
    const int MaxFile = 64 * 1024 * 1024;
    const int MaxPixels = 4000000;             // большие картинки уменьшаются при загрузке

    // Относительный путь: сначала от папки конфига, потом от папки программы.
    public static string Resolve(string p, string baseDir)
    {
        if (string.IsNullOrEmpty(p)) return "";
        try
        {
            p = Environment.ExpandEnvironmentVariables(p.Trim().Trim('"'));
            if (p.Length == 0) return "";
            if (Path.IsPathRooted(p)) return Path.GetFullPath(p);
            string a = Path.GetFullPath(Path.Combine(baseDir, p));
            if (File.Exists(a)) return a;
            string b = Path.GetFullPath(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, p));
            if (File.Exists(b)) return b;
            return a;
        }
        catch { return p; }
    }

    static void Report(string what, string why)
    {
        if (reported.ContainsKey(what)) return;
        reported[what] = true;
        Log.Write("image '" + what + "': " + why);
    }

    // Отметка времени файла (проверка не чаще раза в 2 с). 0 = файла нет.
    public static long Stamp(string full)
    {
        long[] s;
        int now = Environment.TickCount;
        if (stamps.TryGetValue(full, out s) && unchecked(now - (int)s[0]) < 2000) return s[1];
        long t = 0;
        try { FileInfo fi = new FileInfo(full); if (fi.Exists) t = fi.LastWriteTimeUtc.Ticks ^ fi.Length ^ 1L; } catch { }
        if (s != null && s[1] != t) { Drop(full); reported.Remove(full); }
        if (s == null) { s = new long[2]; stamps[full] = s; }
        s[0] = now; s[1] = t;
        return t;
    }

    static void Drop(string full)
    {
        string pre = full.ToLowerInvariant() + "|";
        List<string> dead = new List<string>();
        foreach (string k in cache.Keys) if (k.StartsWith(pre, StringComparison.Ordinal)) dead.Add(k);
        foreach (string k in dead) Remove(k);
    }

    static void Remove(string key)
    {
        Entry e;
        if (!cache.TryGetValue(key, out e)) return;
        cache.Remove(key);
        total -= e.Bytes;
        try { e.Bmp.Dispose(); } catch { }
    }

    static Bitmap Add(string key, Bitmap b)
    {
        Entry e = new Entry();
        e.Bmp = b; e.Last = Environment.TickCount; e.Bytes = (long)b.Width * b.Height * 4;
        cache[key] = e;
        total += e.Bytes;
        Evict();
        return b;
    }

    // Выбрасываем давно не использованное; то, что рисовалось последние 5 с, не трогаем.
    static void Evict()
    {
        if (total <= MaxBytes) return;
        int now = Environment.TickCount;
        while (total > MaxBytes)
        {
            string oldest = null; int age = 0;
            foreach (KeyValuePair<string, Entry> kv in cache)
            {
                int a = unchecked(now - kv.Value.Last);
                if (a > 5000 && a > age) { age = a; oldest = kv.Key; }
            }
            if (oldest == null) break;
            Remove(oldest);
        }
    }

    // Вызывается периодически: удаляет записи, не использованные более 3 минут.
    public static void Sweep()
    {
        int now = Environment.TickCount;
        List<string> dead = new List<string>();
        foreach (KeyValuePair<string, Entry> kv in cache)
            if (unchecked(now - kv.Value.Last) > 180000) dead.Add(kv.Key);
        foreach (string k in dead) Remove(k);
        if (stamps.Count > 256) stamps.Clear();
        if (reported.Count > 256) reported.Clear();
    }

    public static void DisposeAll()
    {
        foreach (Entry e in cache.Values) { try { e.Bmp.Dispose(); } catch { } }
        cache.Clear();
        total = 0;
    }

    static bool IsSvg(string full) { return full.EndsWith(".svg", StringComparison.OrdinalIgnoreCase); }

    static byte[] ReadFile(string full)
    {
        try
        {
            using (FileStream fs = new FileStream(full, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
            {
                if (fs.Length > MaxFile) throw new IOException("file too large");
                byte[] b = new byte[(int)fs.Length];
                int off = 0;
                while (off < b.Length)
                {
                    int n = fs.Read(b, off, b.Length - off);
                    if (n <= 0) break;
                    off += n;
                }
                return b;
            }
        }
        catch (Exception ex) { Report(full, ex.Message); return null; }
    }

    static int IcoBucket(int hint)
    {
        int[] sizes = { 16, 24, 32, 48, 64, 128, 256 };
        foreach (int s in sizes) if (s >= hint) return s;
        return 256;
    }

    // Декодируем в 32bpp PArgb: файл не остаётся занят, GDI+ не держит поток.
    public static Bitmap Decode(byte[] data, int icoSize)
    {
        if (data == null || data.Length < 8) return null;
        try
        {
            using (MemoryStream ms = new MemoryStream(data))
            {
                if (icoSize > 0 && data[0] == 0 && data[1] == 0 && data[2] == 1 && data[3] == 0)
                {
                    using (Icon ic = new Icon(ms, new Size(icoSize, icoSize)))
                    using (Bitmap t = ic.ToBitmap())
                        return ToPArgb(t);
                }
                using (Image img = Image.FromStream(ms, false, true))
                    return ToPArgb(img);
            }
        }
        catch (Exception ex) { Log.Write("image decode: " + ex.Message); return null; }
    }

    static Bitmap ToPArgb(Image img)
    {
        int w = img.Width, h = img.Height;
        if (w < 1 || h < 1) return null;
        int nw = w, nh = h;
        if ((long)w * h > MaxPixels)
        {
            double sc = Math.Sqrt((double)MaxPixels / ((double)w * h));
            nw = Math.Max(1, (int)(w * sc)); nh = Math.Max(1, (int)(h * sc));
        }
        Bitmap b = new Bitmap(nw, nh, PixelFormat.Format32bppPArgb);
        b.SetResolution(96f, 96f);
        using (Graphics g = Graphics.FromImage(b))
        using (ImageAttributes ia = new ImageAttributes())
        {
            ia.SetWrapMode(WrapMode.TileFlipXY);
            g.Clear(Color.Transparent);
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            g.DrawImage(img, new Rectangle(0, 0, nw, nh), 0, 0, w, h, GraphicsUnit.Pixel, ia);
        }
        return b;
    }

    // Холст w x h, картинка вписана с сохранением пропорций и отцентрована.
    static Bitmap FitTo(Bitmap o, int w, int h)
    {
        Bitmap r = new Bitmap(w, h, PixelFormat.Format32bppPArgb);
        r.SetResolution(96f, 96f);
        double s = Math.Min((double)w / o.Width, (double)h / o.Height);
        int dw = Math.Max(1, (int)Math.Round(o.Width * s)), dh = Math.Max(1, (int)Math.Round(o.Height * s));
        using (Graphics g = Graphics.FromImage(r))
        using (ImageAttributes ia = new ImageAttributes())
        {
            ia.SetWrapMode(WrapMode.TileFlipXY);
            g.Clear(Color.Transparent);
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            g.DrawImage(o, new Rectangle((w - dw) / 2, (h - dh) / 2, dw, dh), 0, 0, o.Width, o.Height, GraphicsUnit.Pixel, ia);
        }
        return r;
    }

    static Bitmap Original(string full, int hint)
    {
        bool ico = full.EndsWith(".ico", StringComparison.OrdinalIgnoreCase);
        int bucket = ico ? IcoBucket(hint) : 0;
        string key = full.ToLowerInvariant() + "|o" + bucket;
        Entry e;
        if (cache.TryGetValue(key, out e)) { e.Last = Environment.TickCount; return e.Bmp; }
        Bitmap b = Decode(ReadFile(full), bucket);
        if (b == null) { Report(full, "cannot be decoded"); return null; }
        return Add(key, b);
    }

    // Оригинал без масштабирования (для фонов). Кэш владеет битмапом - не освобождать.
    public static Bitmap GetOriginal(string full)
    {
        if (full.Length == 0 || Stamp(full) == 0) { if (full.Length > 0) Report(full, "file not found"); return null; }
        if (IsSvg(full)) return Get(full, 0, 0, Color.White);
        return Original(full, 256);
    }

    // Картинка, вписанная в w x h. w/h <= 0: естественный размер (или по второй стороне).
    // tint - цвет для currentColor в SVG. Кэш владеет битмапом - вызывающий его не освобождает.
    public static Bitmap Get(string full, int w, int h, Color tint)
    {
        if (full.Length == 0) return null;
        if (Stamp(full) == 0) { Report(full, "file not found"); return null; }
        bool svg = IsSvg(full);
        string key = full.ToLowerInvariant() + "|" + w + "x" + h + (svg ? "|" + tint.ToArgb() : "");
        Entry e;
        if (cache.TryGetValue(key, out e)) { e.Last = Environment.TickCount; return e.Bmp; }
        Bitmap res = null;
        try
        {
            if (svg)
            {
                byte[] data = ReadFile(full);
                if (data != null)
                {
                    string txt = Encoding.UTF8.GetString(data);
                    if (txt.Length > 0 && txt[0] == '\uFEFF') txt = txt.Substring(1);
                    res = Svg.Render(txt, w, h, tint);
                    if (res == null) Report(full, "invalid SVG");
                }
            }
            else
            {
                Bitmap o = Original(full, Math.Max(w, h));
                res = Scaled(o, w, h);
                if (res == o) return o;
            }
        }
        catch (Exception ex) { Report(full, ex.Message); res = null; }
        if (res == null) return null;
        return Add(key, res);
    }

    static Bitmap Scaled(Bitmap o, int w, int h)
    {
        if (o == null) return null;
        if (w <= 0 && h <= 0) return o;
        if (w <= 0) w = Math.Max(1, (int)Math.Round((double)h * o.Width / o.Height));
        if (h <= 0) h = Math.Max(1, (int)Math.Round((double)w * o.Height / o.Width));
        if (w > 4096) w = 4096;
        if (h > 4096) h = 4096;
        if (w == o.Width && h == o.Height) return o;
        return FitTo(o, w, h);
    }

    // Картинка из памяти (обложка альбома): id - уникальный ключ содержимого.
    public static Bitmap GetMem(string id, byte[] data, int w, int h)
    {
        if (data == null || id.Length == 0) return null;
        string key = "mem|" + id + "|" + w + "x" + h;
        Entry e;
        if (cache.TryGetValue(key, out e)) { e.Last = Environment.TickCount; return e.Bmp; }
        string ok = "mem|" + id + "|o";
        Bitmap o;
        if (cache.TryGetValue(ok, out e)) { e.Last = Environment.TickCount; o = e.Bmp; }
        else
        {
            o = Decode(data, 0);
            if (o == null) { Report(id, "cover cannot be decoded"); return null; }
            Add(ok, o);
        }
        Bitmap r = Scaled(o, w, h);
        if (r == o) return o;
        return Add(key, r);
    }
}

// Минимальный рендерер SVG на GDI+: path/rect/circle/ellipse/line/polyline/polygon, g, transform,
// fill/stroke/opacity, viewBox, currentColor. Градиенты заменяются первым цветом градиента.
// Не поддерживаются: CSS <style>, <use>, <text>, фильтры, маски, clip-path, dasharray.
static class Svg
{
    class N
    {
        public string Name;
        public Dictionary<string, string> A = new Dictionary<string, string>();
        public List<N> C = new List<N>();
    }

    class St
    {
        public string Fill = "#000000", Stroke = "none", Cap = "butt", Join = "miter", Rule = "nonzero";
        public float SW = 1f, FO = 1f, SO = 1f, OP = 1f;
        public Color Cur = Color.Black;
        public St Clone() { return (St)MemberwiseClone(); }
    }

    class Ctx { public Dictionary<string, Color> Grad = new Dictionary<string, Color>(StringComparer.OrdinalIgnoreCase); }

    static N Parse(string xml)
    {
        XmlReaderSettings rs = new XmlReaderSettings();
        rs.DtdProcessing = DtdProcessing.Ignore;
        rs.XmlResolver = null;
        N root = null;
        Stack<N> stack = new Stack<N>();
        using (XmlReader r = XmlReader.Create(new StringReader(xml), rs))
        {
            while (r.Read())
            {
                if (r.NodeType == XmlNodeType.Element)
                {
                    N n = new N();
                    n.Name = r.LocalName.ToLowerInvariant();
                    bool empty = r.IsEmptyElement;
                    if (r.HasAttributes)
                        while (r.MoveToNextAttribute()) n.A[r.LocalName.ToLowerInvariant()] = r.Value;
                    if (stack.Count > 0) stack.Peek().C.Add(n);
                    else if (root == null) root = n;
                    if (!empty) stack.Push(n);
                }
                else if (r.NodeType == XmlNodeType.EndElement)
                {
                    if (stack.Count > 0) stack.Pop();
                }
            }
        }
        return root;
    }

    static bool IsSep(char c) { return c == ' ' || c == ',' || c == '\t' || c == '\n' || c == '\r'; }
    static void SkipSep(string s, ref int i) { while (i < s.Length && IsSep(s[i])) i++; }

    static bool ReadNum(string s, ref int i, out float v)
    {
        SkipSep(s, ref i);
        v = 0;
        int st = i, n = s.Length;
        if (i < n && (s[i] == '+' || s[i] == '-')) i++;
        bool dig = false, dot = false;
        while (i < n)
        {
            char ch = s[i];
            if (ch >= '0' && ch <= '9') { dig = true; i++; }
            else if (ch == '.' && !dot) { dot = true; i++; }
            else break;
        }
        if (!dig) { i = st; return false; }
        if (i < n && (s[i] == 'e' || s[i] == 'E'))
        {
            int sv = i;
            i++;
            if (i < n && (s[i] == '+' || s[i] == '-')) i++;
            int ds = i;
            while (i < n && s[i] >= '0' && s[i] <= '9') i++;
            if (i == ds) i = sv;
        }
        return float.TryParse(s.Substring(st, i - st), NumberStyles.Float, CultureInfo.InvariantCulture, out v);
    }

    static bool ReadFlag(string s, ref int i, out bool f)
    {
        SkipSep(s, ref i);
        f = false;
        if (i < s.Length && (s[i] == '0' || s[i] == '1')) { f = s[i] == '1'; i++; return true; }
        return false;
    }

    static float[] Nums(string s)
    {
        List<float> l = new List<float>();
        int i = 0; float v;
        while (ReadNum(s, ref i, out v)) l.Add(v);
        return l.ToArray();
    }

    // Длина с единицами; 0, если нет или в процентах.
    static float Len(Dictionary<string, string> a, string key)
    {
        string s;
        if (!a.TryGetValue(key, out s)) return 0;
        s = s.Trim();
        if (s.EndsWith("%")) return 0;
        float mul = 1f;
        if (s.EndsWith("pt")) { mul = 4f / 3f; s = s.Substring(0, s.Length - 2); }
        else if (s.EndsWith("px")) s = s.Substring(0, s.Length - 2);
        else if (s.EndsWith("mm")) { mul = 3.7795f; s = s.Substring(0, s.Length - 2); }
        else if (s.EndsWith("cm")) { mul = 37.795f; s = s.Substring(0, s.Length - 2); }
        else if (s.EndsWith("in")) { mul = 96f; s = s.Substring(0, s.Length - 2); }
        float v; int i = 0;
        return ReadNum(s, ref i, out v) ? v * mul : 0;
    }

    static float F(string s, float d)
    {
        float v; int i = 0;
        if (!ReadNum(s, ref i, out v)) return d;
        if (s.Trim().EndsWith("%")) v /= 100f;
        return v;
    }

    static float Clamp01(float v) { return v < 0 ? 0 : (v > 1 ? 1 : v); }

    static Matrix ParseTransform(string t)
    {
        Matrix m = new Matrix();
        int i = 0;
        while (i < t.Length)
        {
            while (i < t.Length && (IsSep(t[i]))) i++;
            int s = i;
            while (i < t.Length && char.IsLetter(t[i])) i++;
            if (i == s) break;
            string fn = t.Substring(s, i - s).ToLowerInvariant();
            while (i < t.Length && t[i] != '(') i++;
            int e = t.IndexOf(')', i);
            if (e < 0) break;
            float[] a = Nums(t.Substring(i + 1, e - i - 1));
            i = e + 1;
            using (Matrix x = new Matrix())
            {
                bool ok = true;
                switch (fn)
                {
                    case "matrix":
                        if (a.Length >= 6) { x.Dispose(); using (Matrix mm = new Matrix(a[0], a[1], a[2], a[3], a[4], a[5])) m.Multiply(mm, MatrixOrder.Prepend); ok = false; }
                        break;
                    case "translate": if (a.Length >= 1) x.Translate(a[0], a.Length > 1 ? a[1] : 0f); break;
                    case "scale": if (a.Length >= 1) x.Scale(a[0], a.Length > 1 ? a[1] : a[0]); break;
                    case "rotate":
                        if (a.Length >= 3) { x.Translate(a[1], a[2]); x.Rotate(a[0]); x.Translate(-a[1], -a[2]); }
                        else if (a.Length >= 1) x.Rotate(a[0]);
                        break;
                    case "skewx":
                        if (a.Length >= 1) { x.Dispose(); using (Matrix mm = new Matrix(1f, 0f, (float)Math.Tan(a[0] * Math.PI / 180.0), 1f, 0f, 0f)) m.Multiply(mm, MatrixOrder.Prepend); ok = false; }
                        break;
                    case "skewy":
                        if (a.Length >= 1) { x.Dispose(); using (Matrix mm = new Matrix(1f, (float)Math.Tan(a[0] * Math.PI / 180.0), 0f, 1f, 0f, 0f)) m.Multiply(mm, MatrixOrder.Prepend); ok = false; }
                        break;
                }
                if (ok) m.Multiply(x, MatrixOrder.Prepend);
            }
        }
        return m;
    }

    static bool ParseColor(string v, St s, out Color c)
    {
        c = Color.Black;
        v = v.Trim();
        if (v.Length == 0) return false;
        string lv = v.ToLowerInvariant();
        if (lv == "none" || lv == "transparent") return false;
        if (lv == "currentcolor") { c = s.Cur; return true; }
        try
        {
            if (lv[0] == '#')
            {
                string h = lv.Substring(1);
                if (h.Length == 3 || h.Length == 4) h = "" + h[0] + h[0] + h[1] + h[1] + h[2] + h[2];
                if (h.Length >= 6)
                {
                    c = Color.FromArgb(Convert.ToInt32(h.Substring(0, 2), 16), Convert.ToInt32(h.Substring(2, 2), 16), Convert.ToInt32(h.Substring(4, 2), 16));
                    return true;
                }
                return false;
            }
            if (lv.StartsWith("rgb"))
            {
                int p = lv.IndexOf('('), q = lv.IndexOf(')');
                if (p < 0 || q < p) return false;
                string[] parts = lv.Substring(p + 1, q - p - 1).Split(new[] { ',', ' ' }, StringSplitOptions.RemoveEmptyEntries);
                if (parts.Length < 3) return false;
                int[] rgb = new int[3];
                for (int k = 0; k < 3; k++)
                {
                    float f = F(parts[k], 0f);
                    rgb[k] = parts[k].EndsWith("%") ? (int)Math.Round(f * 255f) : (int)Math.Round(f);
                    rgb[k] = Math.Max(0, Math.Min(255, rgb[k]));
                }
                c = Color.FromArgb(rgb[0], rgb[1], rgb[2]);
                return true;
            }
            c = ColorTranslator.FromHtml(v);
            return true;
        }
        catch { return false; }
    }

    static bool Paint(string v, St s, Ctx cx, float alpha, out Color c)
    {
        c = Color.Black;
        string t = v.Trim();
        bool ok;
        if (t.StartsWith("url(", StringComparison.OrdinalIgnoreCase))
        {
            int h = t.IndexOf('#'), e = t.IndexOf(')');
            ok = false;
            if (h >= 0 && e > h) ok = cx.Grad.TryGetValue(t.Substring(h + 1, e - h - 1).Trim('\'', '"', ' '), out c);
        }
        else ok = ParseColor(t, s, out c);
        if (!ok) return false;
        int a = (int)Math.Round(255f * Clamp01(alpha));
        c = Color.FromArgb(a, c.R, c.G, c.B);
        return a > 0;
    }

    static St Style(N n, St p)
    {
        St s = p.Clone();
        Dictionary<string, string> d = new Dictionary<string, string>(n.A);
        string sty;
        if (n.A.TryGetValue("style", out sty))
        {
            foreach (string part in sty.Split(';'))
            {
                int c = part.IndexOf(':');
                if (c > 0) d[part.Substring(0, c).Trim().ToLowerInvariant()] = part.Substring(c + 1).Trim();
            }
        }
        string v;
        if (d.TryGetValue("color", out v)) { Color cc; if (ParseColor(v, s, out cc)) s.Cur = cc; }
        if (d.TryGetValue("fill", out v)) s.Fill = v;
        if (d.TryGetValue("stroke", out v)) s.Stroke = v;
        if (d.TryGetValue("stroke-width", out v)) s.SW = F(v, s.SW);
        if (d.TryGetValue("fill-opacity", out v)) s.FO = Clamp01(F(v, s.FO));
        if (d.TryGetValue("stroke-opacity", out v)) s.SO = Clamp01(F(v, s.SO));
        if (d.TryGetValue("opacity", out v)) s.OP *= Clamp01(F(v, 1f));
        if (d.TryGetValue("stroke-linecap", out v)) s.Cap = v.Trim().ToLowerInvariant();
        if (d.TryGetValue("stroke-linejoin", out v)) s.Join = v.Trim().ToLowerInvariant();
        if (d.TryGetValue("fill-rule", out v)) s.Rule = v.Trim().ToLowerInvariant();
        return s;
    }

    static void Grads(N n, Ctx cx)
    {
        if ((n.Name == "lineargradient" || n.Name == "radialgradient") && n.A.ContainsKey("id"))
        {
            foreach (N c in n.C)
            {
                if (c.Name != "stop") continue;
                string v;
                if (!c.A.TryGetValue("stop-color", out v))
                {
                    string sty;
                    if (c.A.TryGetValue("style", out sty))
                        foreach (string part in sty.Split(';'))
                            if (part.Trim().ToLowerInvariant().StartsWith("stop-color:")) v = part.Substring(part.IndexOf(':') + 1).Trim();
                }
                Color col;
                if (v != null && ParseColor(v, new St(), out col)) { cx.Grad[n.A["id"]] = col; break; }
            }
        }
        foreach (N c in n.C) Grads(c, cx);
    }

    static void Arc(GraphicsPath gp, float fx0, float fy0, float frx, float fry, float rot, bool large, bool sweep, float fx, float fy)
    {
        double x0 = fx0, y0 = fy0, x = fx, y = fy;
        if (x0 == x && y0 == y) return;
        double rx = Math.Abs(frx), ry = Math.Abs(fry);
        if (rx == 0 || ry == 0) { gp.AddLine(fx0, fy0, fx, fy); return; }
        double phi = rot * Math.PI / 180.0, cp = Math.Cos(phi), sp = Math.Sin(phi);
        double dx = (x0 - x) / 2.0, dy = (y0 - y) / 2.0;
        double x1 = cp * dx + sp * dy, y1 = -sp * dx + cp * dy;
        double lam = (x1 * x1) / (rx * rx) + (y1 * y1) / (ry * ry);
        if (lam > 1) { double sl = Math.Sqrt(lam); rx *= sl; ry *= sl; }
        double num = rx * rx * ry * ry - rx * rx * y1 * y1 - ry * ry * x1 * x1;
        double den = rx * rx * y1 * y1 + ry * ry * x1 * x1;
        double co = den == 0 ? 0 : Math.Sqrt(Math.Max(0, num / den));
        if (large == sweep) co = -co;
        double cx1 = co * rx * y1 / ry, cy1 = -co * ry * x1 / rx;
        double ccx = cp * cx1 - sp * cy1 + (x0 + x) / 2.0, ccy = sp * cx1 + cp * cy1 + (y0 + y) / 2.0;
        double th1 = Math.Atan2((y1 - cy1) / ry, (x1 - cx1) / rx);
        double th2 = Math.Atan2((-y1 - cy1) / ry, (-x1 - cx1) / rx);
        double dth = th2 - th1;
        if (sweep && dth < 0) dth += 2 * Math.PI;
        else if (!sweep && dth > 0) dth -= 2 * Math.PI;
        int segs = (int)Math.Ceiling(Math.Abs(dth) / (Math.PI / 2) - 1e-9);
        if (segs < 1) segs = 1;
        double delta = dth / segs, t = 4.0 / 3.0 * Math.Tan(delta / 4.0), a = th1;
        double px = x0, py = y0;
        for (int k = 0; k < segs; k++)
        {
            double a2 = a + delta;
            double c1 = Math.Cos(a), s1 = Math.Sin(a), c2 = Math.Cos(a2), s2 = Math.Sin(a2);
            double u1 = c1 - t * s1, v1 = s1 + t * c1, u2 = c2 + t * s2, v2 = s2 - t * c2;
            double ex = k == segs - 1 ? x : cp * rx * c2 - sp * ry * s2 + ccx;
            double ey = k == segs - 1 ? y : sp * rx * c2 + cp * ry * s2 + ccy;
            gp.AddBezier((float)px, (float)py,
                (float)(cp * rx * u1 - sp * ry * v1 + ccx), (float)(sp * rx * u1 + cp * ry * v1 + ccy),
                (float)(cp * rx * u2 - sp * ry * v2 + ccx), (float)(sp * rx * u2 + cp * ry * v2 + ccy),
                (float)ex, (float)ey);
            px = ex; py = ey; a = a2;
        }
    }

    static GraphicsPath PathOf(string d)
    {
        GraphicsPath gp = new GraphicsPath();
        int i = 0, n = d.Length;
        char cmd = ' ', prev = ' ';
        float cx = 0, cy = 0, sx = 0, sy = 0, lcx = 0, lcy = 0;
        const string cmds = "MmLlHhVvCcSsQqTtAaZz";
        while (true)
        {
            SkipSep(d, ref i);
            if (i >= n) break;
            char ch = d[i];
            if (cmds.IndexOf(ch) >= 0)
            {
                cmd = ch; i++;
                if (cmd == 'Z' || cmd == 'z')
                {
                    gp.CloseFigure();
                    cx = sx; cy = sy; prev = cmd;
                    continue;
                }
            }
            else if (cmd == ' ' || cmd == 'Z' || cmd == 'z') break;
            bool rel = char.IsLower(cmd);
            char uc = char.ToUpperInvariant(cmd);
            float x = 0, y = 0, x1 = 0, y1 = 0, x2 = 0, y2 = 0;
            bool ok = true;
            switch (uc)
            {
                case 'M':
                    ok = ReadNum(d, ref i, out x) && ReadNum(d, ref i, out y);
                    if (!ok) break;
                    if (rel) { x += cx; y += cy; }
                    gp.StartFigure();
                    cx = sx = x; cy = sy = y;
                    cmd = rel ? 'l' : 'L';
                    break;
                case 'L':
                    ok = ReadNum(d, ref i, out x) && ReadNum(d, ref i, out y);
                    if (!ok) break;
                    if (rel) { x += cx; y += cy; }
                    gp.AddLine(cx, cy, x, y); cx = x; cy = y;
                    break;
                case 'H':
                    ok = ReadNum(d, ref i, out x);
                    if (!ok) break;
                    if (rel) x += cx;
                    gp.AddLine(cx, cy, x, cy); cx = x;
                    break;
                case 'V':
                    ok = ReadNum(d, ref i, out y);
                    if (!ok) break;
                    if (rel) y += cy;
                    gp.AddLine(cx, cy, cx, y); cy = y;
                    break;
                case 'C':
                    ok = ReadNum(d, ref i, out x1) && ReadNum(d, ref i, out y1) && ReadNum(d, ref i, out x2) && ReadNum(d, ref i, out y2) && ReadNum(d, ref i, out x) && ReadNum(d, ref i, out y);
                    if (!ok) break;
                    if (rel) { x1 += cx; y1 += cy; x2 += cx; y2 += cy; x += cx; y += cy; }
                    gp.AddBezier(cx, cy, x1, y1, x2, y2, x, y);
                    lcx = x2; lcy = y2; cx = x; cy = y;
                    break;
                case 'S':
                    ok = ReadNum(d, ref i, out x2) && ReadNum(d, ref i, out y2) && ReadNum(d, ref i, out x) && ReadNum(d, ref i, out y);
                    if (!ok) break;
                    if (rel) { x2 += cx; y2 += cy; x += cx; y += cy; }
                    if (prev == 'C' || prev == 'c' || prev == 'S' || prev == 's') { x1 = 2 * cx - lcx; y1 = 2 * cy - lcy; } else { x1 = cx; y1 = cy; }
                    gp.AddBezier(cx, cy, x1, y1, x2, y2, x, y);
                    lcx = x2; lcy = y2; cx = x; cy = y;
                    break;
                case 'Q':
                    ok = ReadNum(d, ref i, out x1) && ReadNum(d, ref i, out y1) && ReadNum(d, ref i, out x) && ReadNum(d, ref i, out y);
                    if (!ok) break;
                    if (rel) { x1 += cx; y1 += cy; x += cx; y += cy; }
                    gp.AddBezier(cx, cy, cx + 2f / 3f * (x1 - cx), cy + 2f / 3f * (y1 - cy), x + 2f / 3f * (x1 - x), y + 2f / 3f * (y1 - y), x, y);
                    lcx = x1; lcy = y1; cx = x; cy = y;
                    break;
                case 'T':
                    ok = ReadNum(d, ref i, out x) && ReadNum(d, ref i, out y);
                    if (!ok) break;
                    if (rel) { x += cx; y += cy; }
                    if (prev == 'Q' || prev == 'q' || prev == 'T' || prev == 't') { x1 = 2 * cx - lcx; y1 = 2 * cy - lcy; } else { x1 = cx; y1 = cy; }
                    gp.AddBezier(cx, cy, cx + 2f / 3f * (x1 - cx), cy + 2f / 3f * (y1 - cy), x + 2f / 3f * (x1 - x), y + 2f / 3f * (y1 - y), x, y);
                    lcx = x1; lcy = y1; cx = x; cy = y;
                    break;
                case 'A':
                    {
                        float rx = 0, ry = 0, rot = 0; bool fl = false, fs = false;
                        ok = ReadNum(d, ref i, out rx) && ReadNum(d, ref i, out ry) && ReadNum(d, ref i, out rot) && ReadFlag(d, ref i, out fl) && ReadFlag(d, ref i, out fs) && ReadNum(d, ref i, out x) && ReadNum(d, ref i, out y);
                        if (!ok) break;
                        if (rel) { x += cx; y += cy; }
                        Arc(gp, cx, cy, rx, ry, rot, fl, fs, x, y);
                        cx = x; cy = y;
                        break;
                    }
                default: ok = false; break;
            }
            if (!ok) break;
            prev = cmd;
        }
        return gp;
    }

    static GraphicsPath RoundRect(float x, float y, float w, float h, float rx, float ry)
    {
        GraphicsPath gp = new GraphicsPath();
        if (rx <= 0 || ry <= 0) { gp.AddRectangle(new RectangleF(x, y, w, h)); return gp; }
        rx = Math.Min(rx, w / 2f); ry = Math.Min(ry, h / 2f);
        float dx = rx * 2f, dy = ry * 2f;
        gp.AddArc(x, y, dx, dy, 180, 90);
        gp.AddArc(x + w - dx, y, dx, dy, 270, 90);
        gp.AddArc(x + w - dx, y + h - dy, dx, dy, 0, 90);
        gp.AddArc(x, y + h - dy, dx, dy, 90, 90);
        gp.CloseFigure();
        return gp;
    }

    static float A(N n, string k, float d)
    {
        string v;
        if (!n.A.TryGetValue(k, out v)) return d;
        float r = Len(n.A, k);
        return r == 0 && v.Trim().Length > 0 && v.Trim()[0] != '0' && v.Trim()[0] != '.' && v.Trim()[0] != '-' ? d : r;
    }

    static void Draw(Graphics g, N n, St parent, Ctx cx, Matrix pm)
    {
        switch (n.Name)
        {
            case "defs": case "clippath": case "mask": case "symbol": case "pattern": case "lineargradient": case "radialgradient":
            case "style": case "title": case "desc": case "metadata": case "filter": case "marker": case "text": case "use": case "image":
                return;
        }
        St st = Style(n, parent);
        string disp;
        if (n.A.TryGetValue("display", out disp) && disp.Trim() == "none") return;
        using (Matrix m = pm.Clone())
        {
            string tr;
            if (n.A.TryGetValue("transform", out tr)) using (Matrix t = ParseTransform(tr)) m.Multiply(t, MatrixOrder.Prepend);
            GraphicsPath gp = null;
            switch (n.Name)
            {
                case "svg": case "g": case "a": case "switch":
                    foreach (N c in n.C) Draw(g, c, st, cx, m);
                    return;
                case "path":
                    { string dd; if (n.A.TryGetValue("d", out dd)) gp = PathOf(dd); break; }
                case "rect":
                    {
                        float rx = A(n, "rx", -1f), ry = A(n, "ry", -1f);
                        if (rx < 0 && ry >= 0) rx = ry;
                        if (ry < 0 && rx >= 0) ry = rx;
                        float w = A(n, "width", 0f), h = A(n, "height", 0f);
                        if (w > 0 && h > 0) gp = RoundRect(A(n, "x", 0f), A(n, "y", 0f), w, h, Math.Max(0f, rx), Math.Max(0f, ry));
                        break;
                    }
                case "circle":
                    {
                        float r = A(n, "r", 0f);
                        if (r > 0) { gp = new GraphicsPath(); gp.AddEllipse(A(n, "cx", 0f) - r, A(n, "cy", 0f) - r, 2 * r, 2 * r); }
                        break;
                    }
                case "ellipse":
                    {
                        float rx = A(n, "rx", 0f), ry = A(n, "ry", 0f);
                        if (rx > 0 && ry > 0) { gp = new GraphicsPath(); gp.AddEllipse(A(n, "cx", 0f) - rx, A(n, "cy", 0f) - ry, 2 * rx, 2 * ry); }
                        break;
                    }
                case "line":
                    gp = new GraphicsPath();
                    gp.AddLine(A(n, "x1", 0f), A(n, "y1", 0f), A(n, "x2", 0f), A(n, "y2", 0f));
                    break;
                case "polyline": case "polygon":
                    {
                        string ps;
                        if (n.A.TryGetValue("points", out ps))
                        {
                            float[] v = Nums(ps);
                            int cnt = v.Length / 2;
                            if (cnt >= 2)
                            {
                                PointF[] pts = new PointF[cnt];
                                for (int k = 0; k < cnt; k++) pts[k] = new PointF(v[2 * k], v[2 * k + 1]);
                                gp = new GraphicsPath();
                                gp.AddLines(pts);
                                if (n.Name == "polygon") gp.CloseFigure();
                            }
                        }
                        break;
                    }
                default:
                    foreach (N c in n.C) Draw(g, c, st, cx, m);
                    return;
            }
            if (gp == null) return;
            try
            {
                gp.FillMode = st.Rule == "evenodd" ? FillMode.Alternate : FillMode.Winding;
                g.Transform = m;
                Color col;
                if (Paint(st.Fill, st, cx, st.FO * st.OP, out col))
                    using (SolidBrush b = new SolidBrush(col)) g.FillPath(b, gp);
                if (st.SW > 0 && Paint(st.Stroke, st, cx, st.SO * st.OP, out col))
                {
                    using (Pen pen = new Pen(col, st.SW))
                    {
                        LineCap lc = st.Cap == "round" ? LineCap.Round : (st.Cap == "square" ? LineCap.Square : LineCap.Flat);
                        pen.StartCap = lc;
                        pen.EndCap = lc;
                        pen.LineJoin = st.Join == "round" ? LineJoin.Round : (st.Join == "bevel" ? LineJoin.Bevel : LineJoin.Miter);
                        g.DrawPath(pen, gp);
                    }
                }
            }
            finally { gp.Dispose(); }
        }
    }

    // Возвращает холст w x h с вписанным рисунком; w/h <= 0 - естественный размер.
    public static Bitmap Render(string xml, int w, int h, Color cur)
    {
        N root = Parse(xml);
        if (root == null || root.Name != "svg") return null;
        float vx = 0, vy = 0, vw = 0, vh = 0;
        bool hasVb = false;
        string vb;
        if (root.A.TryGetValue("viewbox", out vb))
        {
            float[] nm = Nums(vb);
            if (nm.Length >= 4 && nm[2] > 0 && nm[3] > 0) { vx = nm[0]; vy = nm[1]; vw = nm[2]; vh = nm[3]; hasVb = true; }
        }
        float aw = Len(root.A, "width"), ah = Len(root.A, "height");
        if (!hasVb) { vw = aw > 0 ? aw : 100f; vh = ah > 0 ? ah : 100f; }
        float nw, nh;
        if (aw > 0 && ah > 0) { nw = aw; nh = ah; }
        else if (aw > 0) { nw = aw; nh = aw * vh / vw; }
        else if (ah > 0) { nh = ah; nw = ah * vw / vh; }
        else { nw = vw; nh = vh; }
        int cw, ch;
        if (w <= 0 && h <= 0)
        {
            float k = Math.Max(nw, nh) > 512f ? 512f / Math.Max(nw, nh) : 1f;
            cw = Math.Max(1, (int)Math.Round(nw * k)); ch = Math.Max(1, (int)Math.Round(nh * k));
        }
        else if (w <= 0) { ch = h; cw = Math.Max(1, (int)Math.Round(h * nw / nh)); }
        else if (h <= 0) { cw = w; ch = Math.Max(1, (int)Math.Round(w * nh / nw)); }
        else { cw = w; ch = h; }
        if (cw > 2048) cw = 2048;
        if (ch > 2048) ch = 2048;
        double sc = Math.Min(cw / (double)vw, ch / (double)vh);
        double ox = (cw - vw * sc) / 2.0, oy = (ch - vh * sc) / 2.0;

        Ctx cx = new Ctx();
        Grads(root, cx);
        St st = new St();
        st.Cur = cur;
        Bitmap bmp = new Bitmap(cw, ch, PixelFormat.Format32bppPArgb);
        bmp.SetResolution(96f, 96f);
        try
        {
            using (Graphics g = Graphics.FromImage(bmp))
            using (Matrix m = new Matrix())
            {
                g.Clear(Color.Transparent);
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.PixelOffsetMode = PixelOffsetMode.Half;
                m.Translate((float)ox, (float)oy);
                m.Scale((float)sc, (float)sc);
                m.Translate(-vx, -vy);
                Draw(g, root, st, cx, m);
            }
        }
        catch { bmp.Dispose(); throw; }
        return bmp;
    }
}

// ---------------- Шрифты: пользовательские файлы (без установки в систему), покрытие глифов, иконки ----------------
class FontFile
{
    public string Path = "", Family = "";
    public string[] Keys = new string[0];      // нормализованные имена семейства (нижний регистр, без пробелов)
    public FontStyle Style = FontStyle.Regular;
    public bool Failed;
    PrivateFontCollection pfc;
    FontFamily fam;
    byte[] cm;
    int o12 = -1, o4 = -1;
    bool cmapRead;

    public bool HasName(string key)
    {
        foreach (string k in Keys) if (k == key) return true;
        return false;
    }

    // GDI+ загружает файл только при первом реальном использовании.
    public FontFamily GetFamily()
    {
        if (fam != null) return fam;
        if (Failed) return null;
        try
        {
            pfc = new PrivateFontCollection();
            pfc.AddFontFile(Path);
            if (pfc.Families.Length == 0) throw new InvalidOperationException("no font family in file");
            fam = pfc.Families[0];
        }
        catch (Exception ex)
        {
            Failed = true;
            Log.Write("font '" + Path + "': " + ex.Message);
            if (pfc != null) { pfc.Dispose(); pfc = null; }
        }
        return fam;
    }

    public void Dispose()
    {
        if (pfc != null) { pfc.Dispose(); pfc = null; }
        fam = null; cm = null; cmapRead = false;
    }

    static int U16(byte[] b, int o) { return (b[o] << 8) | b[o + 1]; }
    static long U32(byte[] b, int o) { return ((long)b[o] << 24) | ((long)b[o + 1] << 16) | ((long)b[o + 2] << 8) | b[o + 3]; }

    static byte[] ReadTable(FileStream fs, byte[] dir, int numTables, string tag, int maxLen)
    {
        for (int i = 0; i < numTables; i++)
        {
            int o = 12 + 16 * i;
            if (dir[o] == tag[0] && dir[o + 1] == tag[1] && dir[o + 2] == tag[2] && dir[o + 3] == tag[3])
            {
                long off = U32(dir, o + 8), len = U32(dir, o + 12);
                if (len <= 0 || len > maxLen || off + len > fs.Length) return null;
                fs.Seek(off, SeekOrigin.Begin);
                byte[] b = new byte[len];
                int got = 0;
                while (got < b.Length)
                {
                    int n = fs.Read(b, got, b.Length - got);
                    if (n <= 0) return null;
                    got += n;
                }
                return b;
            }
        }
        return null;
    }

    static byte[] ReadDir(FileStream fs, out int numTables)
    {
        numTables = 0;
        byte[] h = new byte[12];
        fs.Seek(0, SeekOrigin.Begin);
        if (fs.Read(h, 0, 12) != 12) return null;
        long ver = U32(h, 0);
        // 0x00010000 TrueType, 'OTTO' CFF, 'true' Apple. 'ttcf' (коллекции) не поддерживаем.
        if (ver != 0x00010000L && ver != 0x4F54544FL && ver != 0x74727565L) return null;
        numTables = U16(h, 4);
        if (numTables < 1 || numTables > 200) return null;
        byte[] dir = new byte[12 + 16 * numTables];
        fs.Seek(0, SeekOrigin.Begin);
        if (fs.Read(dir, 0, dir.Length) != dir.Length) return null;
        return dir;
    }

    static string Str(byte[] nm, int strOff, int off, int len, int platform)
    {
        int s = strOff + off;
        if (s < 0 || len <= 0 || s + len > nm.Length) return "";
        if (platform == 1) return Encoding.GetEncoding(28591).GetString(nm, s, len);
        return Encoding.BigEndianUnicode.GetString(nm, s, len);
    }

    // Читает имена и начертание из таблиц name/head. null - файл не поддерживается.
    public static FontFile Probe(string path)
    {
        try
        {
            using (FileStream fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
            {
                int nt;
                byte[] dir = ReadDir(fs, out nt);
                if (dir == null) return null;
                byte[] nm = ReadTable(fs, dir, nt, "name", 1 << 20);
                if (nm == null || nm.Length < 6) return null;
                FontFile f = new FontFile();
                f.Path = path;
                int count = U16(nm, 2), strOff = U16(nm, 4);
                List<string> keys = new List<string>();
                for (int i = 0; i < count; i++)
                {
                    int o = 6 + 12 * i;
                    if (o + 12 > nm.Length) break;
                    int plat = U16(nm, o), id = U16(nm, o + 6), len = U16(nm, o + 8), off = U16(nm, o + 10);
                    if (plat != 3 && plat != 1 && plat != 0) continue;
                    if (id != 1 && id != 16 && id != 4) continue;
                    string v = Str(nm, strOff, off, len, plat).Trim();
                    if (v.Length == 0) continue;
                    string k = Fnt.Norm(v);
                    if (!keys.Contains(k)) keys.Add(k);
                    if (id == 1 && plat != 1) f.Family = v;
                    else if (f.Family.Length == 0 && id == 1) f.Family = v;
                }
                if (keys.Count == 0) return null;
                if (f.Family.Length == 0) f.Family = Path2Name(path);
                f.Keys = keys.ToArray();
                byte[] head = ReadTable(fs, dir, nt, "head", 4096);
                if (head != null && head.Length >= 46)
                {
                    int mac = U16(head, 44);
                    if ((mac & 1) != 0) f.Style |= FontStyle.Bold;
                    if ((mac & 2) != 0) f.Style |= FontStyle.Italic;
                }
                return f;
            }
        }
        catch (Exception ex) { Log.Write("font probe '" + path + "': " + ex.Message); return null; }
    }

    static string Path2Name(string p) { return System.IO.Path.GetFileNameWithoutExtension(p); }

    void ReadCmap()
    {
        cmapRead = true;
        try
        {
            using (FileStream fs = new FileStream(Path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
            {
                int nt;
                byte[] dir = ReadDir(fs, out nt);
                if (dir == null) return;
                cm = ReadTable(fs, dir, nt, "cmap", 8 << 20);
            }
            if (cm == null || cm.Length < 4) { cm = null; return; }
            int n = U16(cm, 2);
            int best12 = -1, best4 = -1, prio12 = -1, prio4 = -1;
            for (int i = 0; i < n; i++)
            {
                int o = 4 + 8 * i;
                if (o + 8 > cm.Length) break;
                int plat = U16(cm, o), enc = U16(cm, o + 2);
                long sub = U32(cm, o + 4);
                if (sub + 4 > cm.Length) continue;
                int fmt = U16(cm, (int)sub);
                if (fmt == 12)
                {
                    int pr = (plat == 3 && enc == 10) ? 2 : (plat == 0 ? 1 : 0);
                    if (pr > prio12) { prio12 = pr; best12 = (int)sub; }
                }
                else if (fmt == 4)
                {
                    int pr = (plat == 3 && enc == 1) ? 2 : (plat == 0 ? 1 : 0);
                    if (pr > prio4) { prio4 = pr; best4 = (int)sub; }
                }
            }
            o12 = best12; o4 = best4;
        }
        catch (Exception ex) { cm = null; Log.Write("font cmap '" + Path + "': " + ex.Message); }
    }

    // Есть ли в файле глиф для кодовой точки (по таблице cmap, без загрузки в GDI+).
    public bool Has(int cp)
    {
        if (!cmapRead) ReadCmap();
        if (cm == null) return false;
        try
        {
            if (o12 >= 0) { if (Look12(cp)) return true; }
            if (o4 >= 0 && cp <= 0xFFFF) return Look4(cp);
        }
        catch { }
        return false;
    }

    bool Look12(int cp)
    {
        long n = U32(cm, o12 + 12);
        long lo = 0, hi = n - 1;
        while (lo <= hi)
        {
            long mid = (lo + hi) / 2;
            int g = o12 + 16 + (int)mid * 12;
            if (g + 12 > cm.Length) return false;
            long s = U32(cm, g), e = U32(cm, g + 4);
            if (cp < s) hi = mid - 1;
            else if (cp > e) lo = mid + 1;
            else return U32(cm, g + 8) + (cp - s) != 0;
        }
        return false;
    }

    bool Look4(int cp)
    {
        int o = o4;
        int segX2 = U16(cm, o + 6), seg = segX2 / 2;
        int endO = o + 14, startO = endO + segX2 + 2, deltaO = startO + segX2, rangeO = deltaO + segX2;
        int lo = 0, hi = seg - 1, idx = -1;
        while (lo <= hi)
        {
            int mid = (lo + hi) / 2;
            if (U16(cm, endO + 2 * mid) >= cp) { idx = mid; hi = mid - 1; } else lo = mid + 1;
        }
        if (idx < 0) return false;
        int start = U16(cm, startO + 2 * idx);
        if (start > cp) return false;
        int delta = (short)U16(cm, deltaO + 2 * idx);
        int ro = U16(cm, rangeO + 2 * idx);
        if (ro == 0) return ((cp + delta) & 0xFFFF) != 0;
        int gi = rangeO + 2 * idx + ro + (cp - start) * 2;
        if (gi + 2 > cm.Length) return false;
        int gl = U16(cm, gi);
        return gl != 0 && ((gl + delta) & 0xFFFF) != 0;
    }
}

// Проверка глифов системных шрифтов через GDI (шрифт должен быть реально установлен).
static class Gdi
{
    static IntPtr dc;
    static Dictionary<string, IntPtr> hfonts = new Dictionary<string, IntPtr>(StringComparer.OrdinalIgnoreCase);
    static Dictionary<string, bool> cov = new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase);

    public static bool Has(string face, int cp)
    {
        if (cp > 0xFFFF || face.Length == 0) return false;
        string key = face + "|" + cp;
        bool r;
        if (cov.TryGetValue(key, out r)) return r;
        r = Check(face, cp);
        if (cov.Count > 8192) cov.Clear();
        cov[key] = r;
        return r;
    }

    static bool Check(string face, int cp)
    {
        try
        {
            if (dc == IntPtr.Zero) dc = W32.CreateCompatibleDC(IntPtr.Zero);
            if (dc == IntPtr.Zero) return false;
            IntPtr hf;
            if (!hfonts.TryGetValue(face, out hf))
            {
                hf = W32.CreateFont(-16, 0, 0, 0, 400, 0, 0, 0, 1, 0, 0, 4, 0, face);
                hfonts[face] = hf;
            }
            if (hf == IntPtr.Zero) return false;
            IntPtr old = W32.SelectObject(dc, hf);
            try
            {
                StringBuilder sb = new StringBuilder(64);
                W32.GetTextFace(dc, 64, sb);
                if (!string.Equals(sb.ToString(), face, StringComparison.OrdinalIgnoreCase)) return false; // шрифта нет - GDI подставил другой
                ushort[] idx = new ushort[1];
                uint n = W32.GetGlyphIndices(dc, ((char)cp).ToString(), 1, idx, 1); // GGI_MARK_NONEXISTING_GLYPHS
                return n != 0xFFFFFFFFu && idx[0] != 0xFFFF;
            }
            finally { W32.SelectObject(dc, old); }
        }
        catch { return false; }
    }

    public static void DisposeAll()
    {
        foreach (IntPtr h in hfonts.Values) if (h != IntPtr.Zero) W32.DeleteObject(h);
        hfonts.Clear();
        cov.Clear();
        if (dc != IntPtr.Zero) { W32.DeleteDC(dc); dc = IntPtr.Zero; }
    }
}

static class Fnt
{
    static Dictionary<string, FontFile> files = new Dictionary<string, FontFile>(StringComparer.OrdinalIgnoreCase);
    static Dictionary<string, FontFile[]> dirs = new Dictionary<string, FontFile[]>(StringComparer.OrdinalIgnoreCase);
    static Dictionary<string, long> dirStamp = new Dictionary<string, long>(StringComparer.OrdinalIgnoreCase);

    public static readonly string[] NerdNames = {
        "Symbols Nerd Font Mono", "Symbols Nerd Font", "JetBrainsMono Nerd Font", "JetBrainsMono NF", "FiraCode Nerd Font",
        "FiraCode NF", "Hack Nerd Font", "Hack NF", "MesloLGS NF", "MesloLGS Nerd Font", "CaskaydiaCove Nerd Font", "UbuntuMono Nerd Font" };

    public static string Norm(string s)
    {
        StringBuilder sb = new StringBuilder(s.Length);
        foreach (char c in s) if (!char.IsWhiteSpace(c) && c != '-' && c != '_') sb.Append(char.ToLowerInvariant(c));
        return sb.ToString();
    }

    public static bool IsPua(int cp) { return (cp >= 0xE000 && cp <= 0xF8FF) || cp >= 0xF0000; }

    public static FontFile File(string path)
    {
        string key;
        try { key = System.IO.Path.GetFullPath(path); } catch { return null; }
        FontFile f;
        if (files.TryGetValue(key, out f)) return f;
        if (!System.IO.File.Exists(key)) return null;
        string ext = System.IO.Path.GetExtension(key).ToLowerInvariant();
        if (ext != ".ttf" && ext != ".otf") return null;
        f = FontFile.Probe(key);
        files[key] = f;     // null тоже запоминаем: не пробуем файл повторно
        return f;
    }

    // Файлы .ttf/.otf в папке (результат кэшируется до изменения папки).
    public static FontFile[] Dir(string dir)
    {
        try
        {
            string full = System.IO.Path.GetFullPath(dir);
            if (!Directory.Exists(full)) return new FontFile[0];
            long st = Directory.GetLastWriteTimeUtc(full).Ticks;
            FontFile[] r; long old;
            if (dirs.TryGetValue(full, out r) && dirStamp.TryGetValue(full, out old) && old == st) return r;
            List<FontFile> l = new List<FontFile>();
            string[] names = Directory.GetFiles(full);
            Array.Sort(names, StringComparer.OrdinalIgnoreCase);
            foreach (string n in names)
            {
                if (l.Count >= 300) break;
                FontFile f = File(n);
                if (f != null) l.Add(f);
            }
            r = l.ToArray();
            dirs[full] = r; dirStamp[full] = st;
            return r;
        }
        catch (Exception ex) { Log.Write("font dir '" + dir + "': " + ex.Message); return new FontFile[0]; }
    }

    // Файл с нужным семейством; при отсутствии нужного начертания - ближайший (обычно Regular).
    public static FontFile Pick(List<FontFile> avail, string name, FontStyle st)
    {
        string key = Norm(name);
        FontStyle want = st & (FontStyle.Bold | FontStyle.Italic);
        FontFile best = null;
        foreach (FontFile f in avail)
        {
            if (f.Failed || !f.HasName(key)) continue;
            if (f.Style == want) return f;
            if (best == null || f.Style == FontStyle.Regular) best = f;
        }
        return best;
    }

    public static Font Make(FontFile f, float size, FontStyle st)
    {
        FontFamily fam = f.GetFamily();
        if (fam == null) return null;
        FontStyle[] tries = { st, f.Style, FontStyle.Regular, FontStyle.Bold, FontStyle.Italic };
        foreach (FontStyle s in tries)
        {
            try { if (fam.IsStyleAvailable(s)) return new Font(fam, size, s, GraphicsUnit.Point); }
            catch { }
        }
        return null;
    }

    public static bool Has(FInfo fi, int cp)
    {
        if (fi.File != null) return fi.File.Has(cp);
        return Gdi.Has(fi.Family, cp);
    }

    public static void DisposeAll()
    {
        foreach (FontFile f in files.Values) if (f != null) f.Dispose();
        files.Clear(); dirs.Clear(); dirStamp.Clear();
        Gdi.DisposeAll();
    }
}

// Имена иконок для ${icon NAME}: глиф Nerd Font (набор Font Awesome 4, одинаковый в Nerd Fonts v2 и v3),
// запасной символ Unicode (Segoe UI Symbol есть в Windows 7) и последний запас - короткий текст.
static class Icons
{
    public class Ic { public int Nerd, Sym; public string Alt = ""; }
    static Dictionary<string, Ic> map = Build();

    static void A(Dictionary<string, Ic> m, string names, int nerd, int sym, string alt)
    {
        Ic i = new Ic(); i.Nerd = nerd; i.Sym = sym; i.Alt = alt;
        foreach (string n in names.Split(',')) m[n] = i;
    }

    static Dictionary<string, Ic> Build()
    {
        Dictionary<string, Ic> m = new Dictionary<string, Ic>(StringComparer.OrdinalIgnoreCase);
        A(m, "cpu,processor", 0xF2DB, 0x2699, "");
        A(m, "gpu,gfx", 0xF0E4, 0x25A3, "");
        A(m, "ram,memory,mem", 0xF1C0, 0x25A4, "");
        A(m, "disk,hdd,ssd,storage,drive", 0xF0A0, 0x25C9, "");
        A(m, "network,net,wifi,ethernet", 0xF1EB, 0x21C5, "");
        A(m, "globe,web,ip", 0xF0AC, 0x25CE, "");
        A(m, "download,down", 0xF019, 0x2193, "");
        A(m, "upload,up", 0xF093, 0x2191, "");
        A(m, "battery", 0xF240, 0x25AE, "");
        A(m, "temp,temperature", 0xF2C9, 0x00B0, "");
        A(m, "clock,time", 0xF017, 0x25D4, "");
        A(m, "calendar,date", 0xF073, 0x25A6, "");
        A(m, "weather,cloud", 0xF0C2, 0x2601, "");
        A(m, "sun", 0xF185, 0x2600, "");
        A(m, "bolt,power", 0xF0E7, 0x26A1, "");
        A(m, "music,media,player,note", 0xF001, 0x266B, "");
        A(m, "play", 0xF04B, 0x25B6, "");
        A(m, "pause", 0xF04C, 0x2016, "");
        A(m, "stop", 0xF04D, 0x25A0, "");
        A(m, "volume,sound,speaker", 0xF028, 0x266A, "");
        A(m, "system,pc,computer,desktop", 0xF108, 0x25AD, "");
        A(m, "host,server", 0xF233, 0x25A4, "");
        A(m, "user", 0xF007, 0x263A, "");
        A(m, "uptime,history", 0xF1DA, 0x21BB, "");
        A(m, "processes,process,tasks", 0xF0AE, 0x2630, "");
        A(m, "settings,cog", 0xF013, 0x2699, "");
        return m;
    }

    public static Ic Get(string name)
    {
        Ic i;
        return map.TryGetValue(name, out i) ? i : null;
    }
}

// ---------------- Now playing: подсистема с несколькими бэкендами ----------------
class ASess { public uint Pid; public int State; }   // State: 0 - неактивна (пауза), 1 - звук идёт

class NowInfo
{
    public string App = "", Title = "", Artist = "", Track = "", Album = "", State = "Stopped", Source = "", CoverId = "";
    public byte[] Cover;
}

static class Media
{
    static readonly object L = new object();
    static NowInfo now = new NowInfo();
    static DateTime nowT = DateTime.MinValue;
    static string lastProc = "";
    static NowInfo lastInfo;

    class Win { public IntPtr H; public uint Pid; public string Title = ""; }

    public static NowInfo Now()
    {
        lock (L)
        {
            if ((DateTime.UtcNow - nowT).TotalMilliseconds < 900) return now;
            nowT = DateTime.UtcNow;
            NowInfo ni = null;
            try { ni = Probe(); } catch (Exception ex) { Log.Write("now playing: " + ex.Message); }
            now = ni ?? new NowInfo();
            return now;
        }
    }

    // Бэкенды опрашиваются все; побеждает Playing, затем Paused; при равенстве - тот, что раньше в списке.
    //  1) Winamp-совместимый IPC (Winamp и плееры с эмуляцией его API): точное состояние, файл, теги, обложка.
    //  2) Аудио-сессии Windows (Core Audio, Vista/Win7+) + заголовки окон: Spotify, браузеры, VLC, foobar2000, AIMP и др.
    static NowInfo Probe()
    {
        NowInfo best = null;
        NowInfo w = Winamp();
        if (w != null) best = w;
        NowInfo s = FromSessions();
        if (s != null && (best == null || Rank(s) > Rank(best))) best = s;
        return best;
    }

    static int Rank(NowInfo n) { return n.State == "Playing" ? 2 : (n.State == "Paused" ? 1 : 0); }

    // ---------- процессы ----------
    static Dictionary<uint, string> pn = new Dictionary<uint, string>();
    static int pnT;

    static string ProcName(uint pid)
    {
        int t = Environment.TickCount;
        if (unchecked(t - pnT) > 30000) { pn.Clear(); pnT = t; }
        string n;
        if (pn.TryGetValue(pid, out n)) return n;
        n = "";
        try { using (Process p = Process.GetProcessById((int)pid)) n = p.ProcessName; } catch { }
        pn[pid] = n;
        return n;
    }

    static List<Win> Windows()
    {
        List<Win> l = new List<Win>();
        W32.WinEnum cb = delegate(IntPtr h, IntPtr p)
        {
            if (!W32.IsWindowVisible(h)) return true;
            StringBuilder sb = new StringBuilder(256);
            if (W32.GetWindowText(h, sb, 256) <= 0) return true;
            Win w = new Win();
            w.H = h; w.Title = sb.ToString();
            uint pid;
            W32.GetWindowThreadProcessId(h, out pid);
            w.Pid = pid;
            l.Add(w);
            return true;
        };
        W32.EnumWindows(cb, IntPtr.Zero);
        GC.KeepAlive(cb);
        return l;
    }

    // ---------- заголовки ----------
    static readonly string[] suffixes = {
        " - YouTube Music", " - YouTube", " - Google Chrome", " - Mozilla Firefox", " - Microsoft Edge", " - Opera", " - Brave",
        " - Chromium", " - Yandex Browser", " - Yandex", " - Яндекс Браузер", " - VLC media player", " [foobar2000]", " - foobar2000",
        " - Winamp", " - AIMP", " - MusicBee", " - Windows Media Player", " - MPC-HC", " - Audacious" };

    static readonly string[] generic = {
        "spotify", "spotify free", "spotify premium", "windows media player", "vlc media player", "winamp", "foobar2000", "aimp",
        "musicbee", "youtube", "youtube music", "new tab", "google chrome", "mozilla firefox", "яндекс музыка", "yandex music", "advertisement" };

    static readonly string[] siteHints = {
        "youtube", "soundcloud", "spotify", "bandcamp", "deezer", "яндекс музыка", "yandex music", "vk музыка", "vk music", "last.fm",
        "apple music", "tidal", "pandora", "mixcloud", "audiomack", "zvuk", "звук" };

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
        foreach (string gt in generic)
            if (t.Equals(gt, StringComparison.OrdinalIgnoreCase)) return "";
        return t;
    }

    static bool IsBrowser(string proc)
    {
        switch (proc.ToLowerInvariant())
        {
            case "chrome": case "firefox": case "msedge": case "opera": case "brave": case "vivaldi": case "browser": case "iexplore": case "chromium": case "yandex": return true;
        }
        return false;
    }

    static bool LooksMusic(string raw)
    {
        foreach (string h in siteHints) if (raw.IndexOf(h, StringComparison.OrdinalIgnoreCase) >= 0) return true;
        return false;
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
            case "vivaldi": return "Vivaldi";
            case "browser": return "Yandex Browser";
            case "vlc": return "VLC";
            case "foobar2000": return "foobar2000";
            case "wmplayer": return "Windows Media Player";
            case "winamp": return "Winamp";
            case "aimp": return "AIMP";
            case "musicbee": return "MusicBee";
            case "itunes": return "iTunes";
            case "mpc-hc": case "mpc-hc64": return "MPC-HC";
        }
        return char.ToUpperInvariant(name[0]) + name.Substring(1);
    }

    static void SplitTitle(string title, NowInfo t)
    {
        t.Title = title;
        string[] seps = { " - ", " \u2013 ", " \u2014 " };
        int d = -1, sl = 3;
        foreach (string sp in seps)
        {
            int i = title.IndexOf(sp, StringComparison.Ordinal);
            if (i > 0 && (d < 0 || i < d)) { d = i; sl = sp.Length; }
        }
        if (d > 0) { t.Artist = title.Substring(0, d).Trim(); t.Track = title.Substring(d + sl).Trim(); }
        else { t.Artist = ""; t.Track = title; }
    }

    static string BestTitle(uint pid, string proc, List<Win> wins)
    {
        bool browser = IsBrowser(proc);
        foreach (Win w in wins)
        {
            if (w.Pid != pid) continue;
            string c = Clean(w.Title);
            if (c.Length > 0 && (!browser || LooksMusic(w.Title))) return c;
        }
        // звук у Spotify/браузеров идёт в дочернем процессе без окна: ищем окна одноимённых процессов
        foreach (Win w in wins)
        {
            if (w.Pid == pid) continue;
            if (!string.Equals(ProcName(w.Pid), proc, StringComparison.OrdinalIgnoreCase)) continue;
            string c = Clean(w.Title);
            if (c.Length > 0 && (!browser || LooksMusic(w.Title))) return c;
        }
        return "";
    }

    static NowInfo Describe(uint pid, string proc, List<Win> wins, string state)
    {
        NowInfo t = new NowInfo();
        t.State = state;
        t.App = Friendly(proc);
        t.Source = "audio-session";
        SplitTitle(BestTitle(pid, proc, wins), t);
        return t;
    }

    static NowInfo FromSessions()
    {
        List<ASess> sess = Audio.Sessions();
        if (sess.Count == 0) { lastInfo = null; lastProc = ""; return null; }
        List<Win> wins = null;

        NowInfo best = null; int bestScore = -1; string bestProc = "";
        foreach (ASess s in sess)
        {
            if (s.State != 1) continue;
            if (wins == null) wins = Windows();
            string proc = ProcName(s.Pid);
            NowInfo ni = Describe(s.Pid, proc, wins, "Playing");
            int score = (ni.Title.Length > 0 ? 2 : 0) + (string.Equals(proc, lastProc, StringComparison.OrdinalIgnoreCase) ? 1 : 0);
            if (score > bestScore) { bestScore = score; best = ni; bestProc = proc; }
        }
        if (best != null)
        {
            lastInfo = best; lastProc = bestProc;
            return best;
        }

        // Звука нет. Если сессия приложения, игравшего последним, ещё жива (неактивна) - это пауза.
        if (lastInfo != null)
        {
            foreach (ASess s in sess)
            {
                if (s.State != 0) continue;
                string proc = ProcName(s.Pid);
                if (!string.Equals(proc, lastProc, StringComparison.OrdinalIgnoreCase)) continue;
                if (wins == null) wins = Windows();
                NowInfo p = Describe(s.Pid, proc, wins, "Paused");
                if (p.Title.Length == 0)
                {
                    // окно показывает только имя приложения (Spotify на паузе) - оставляем последний известный трек
                    p.Title = lastInfo.Title; p.Artist = lastInfo.Artist; p.Track = lastInfo.Track;
                    p.Album = lastInfo.Album; p.Cover = lastInfo.Cover; p.CoverId = lastInfo.CoverId;
                }
                else lastInfo = p;
                return p;
            }
            lastInfo = null; lastProc = "";   // приложение закрыто или сессия истекла: не показываем устаревшее
        }
        return null;
    }

    // ---------- Winamp-совместимый IPC ----------
    static string WinText(IntPtr h)
    {
        StringBuilder sb = new StringBuilder(512);
        W32.GetWindowText(h, sb, 512);
        return sb.ToString();
    }

    static bool Ipc(IntPtr h, int wParam, int cmd, out IntPtr res)
    {
        return W32.SendMessageTimeout(h, 0x400, (IntPtr)wParam, (IntPtr)cmd, 2, 300, out res) != IntPtr.Zero;
    }

    static NowInfo Winamp()
    {
        IntPtr h = W32.FindWindow("Winamp v1.x", null);
        if (h == IntPtr.Zero) return null;
        IntPtr r;
        if (!Ipc(h, 0, 104, out r)) return null;      // IPC_ISPLAYING: 1 играет, 3 пауза, 0 стоп
        int st = r.ToInt32();
        if (st != 1 && st != 3) return null;
        uint pid;
        W32.GetWindowThreadProcessId(h, out pid);
        NowInfo ni = new NowInfo();
        ni.State = st == 1 ? "Playing" : "Paused";
        ni.Source = "winamp-ipc";
        string proc = ProcName(pid);
        ni.App = proc.Length == 0 ? "Winamp" : Friendly(proc);
        string t = WinText(h).Trim();
        string[] tails = { " - Winamp", " [Paused]", " [Stopped]", " - AIMP" };
        bool ch = true;
        while (ch)
        {
            ch = false;
            foreach (string tl in tails)
                if (t.EndsWith(tl, StringComparison.OrdinalIgnoreCase)) { t = t.Substring(0, t.Length - tl.Length).TrimEnd(); ch = true; }
        }
        int dot = t.IndexOf(". ", StringComparison.Ordinal);
        if (dot > 0 && dot <= 5)
        {
            bool digits = true;
            for (int i = 0; i < dot; i++) if (t[i] < '0' || t[i] > '9') digits = false;
            if (digits) t = t.Substring(dot + 2);
        }
        if (t.Equals("Winamp", StringComparison.OrdinalIgnoreCase)) t = "";
        SplitTitle(t, ni);
        string file = WinampFile(h, pid);
        if (file.Length > 0) Tags.Fill(file, ni);
        return ni;
    }

    static string WinampFile(IntPtr h, uint pid)
    {
        IntPtr pos, ptr;
        if (!Ipc(h, 0, 125, out pos)) return "";                       // IPC_GETLISTPOS
        bool wide = true;
        if (!Ipc(h, pos.ToInt32(), 214, out ptr) || ptr == IntPtr.Zero)   // IPC_GETPLAYLISTFILEW
        {
            wide = false;
            if (!Ipc(h, pos.ToInt32(), 211, out ptr) || ptr == IntPtr.Zero) return "";   // IPC_GETPLAYLISTFILE
        }
        IntPtr hp = W32.OpenProcess(0x0010 | 0x0400, false, pid);       // VM_READ | QUERY_INFORMATION
        if (hp == IntPtr.Zero) return "";
        try
        {
            int[] sizes = { 1040, 520, 260 };
            foreach (int sz in sizes)
            {
                byte[] buf = new byte[sz];
                IntPtr got;
                if (!W32.ReadProcessMemory(hp, ptr, buf, sz, out got)) continue;
                int n = got.ToInt32();
                string s;
                if (wide)
                {
                    int e = 0;
                    while (e + 1 < n && (buf[e] != 0 || buf[e + 1] != 0)) e += 2;
                    s = Encoding.Unicode.GetString(buf, 0, e);
                }
                else
                {
                    int e = 0;
                    while (e < n && buf[e] != 0) e++;
                    s = Encoding.Default.GetString(buf, 0, e);
                }
                return s;
            }
        }
        catch { }
        finally { W32.CloseHandle(hp); }
        return "";
    }
}

// Теги файла: ID3v2.3/2.4 (название, исполнитель, альбом, встроенная обложка), ID3v1, обложка из папки.
static class Tags
{
    static string lastKey = "";
    static NowInfo lastTag;

    public static void Fill(string file, NowInfo ni)
    {
        NowInfo t = Read(file);
        if (t == null) return;
        if (t.Track.Length > 0) ni.Track = t.Track;
        if (t.Artist.Length > 0) ni.Artist = t.Artist;
        ni.Album = t.Album;
        ni.Cover = t.Cover;
        ni.CoverId = t.CoverId;
        if (t.Track.Length > 0) ni.Title = ni.Artist.Length > 0 ? ni.Artist + " - " + ni.Track : ni.Track;
    }

    static NowInfo Read(string file)
    {
        try
        {
            FileInfo fi = new FileInfo(file);
            if (!fi.Exists) return null;
            string key = file + "|" + fi.LastWriteTimeUtc.Ticks + "|" + fi.Length;
            if (key == lastKey) return lastTag;
            NowInfo t = new NowInfo();
            using (FileStream fs = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
            {
                byte[] h = new byte[10];
                if (fs.Read(h, 0, 10) == 10 && h[0] == 'I' && h[1] == 'D' && h[2] == '3') ReadV2(fs, h, t);
                if (t.Track.Length == 0) ReadV1(fs, t);
            }
            if (t.Cover == null) FolderCover(file, t);
            lastKey = key; lastTag = t;
            return t;
        }
        catch (Exception ex) { Log.Write("tags '" + file + "': " + ex.Message); return null; }
    }

    static int Sync(byte[] b, int o) { return (b[o] << 21) | (b[o + 1] << 14) | (b[o + 2] << 7) | b[o + 3]; }
    static int Be32(byte[] b, int o) { return (b[o] << 24) | (b[o + 1] << 16) | (b[o + 2] << 8) | b[o + 3]; }

    static string Dec(byte[] b, int off, int len)
    {
        if (len < 1) return "";
        int enc = b[off]; off++; len--;
        if (len < 1) return "";
        string s;
        if (enc == 1)
        {
            if (len >= 2 && b[off] == 0xFE && b[off + 1] == 0xFF) s = Encoding.BigEndianUnicode.GetString(b, off + 2, len - 2);
            else if (len >= 2 && b[off] == 0xFF && b[off + 1] == 0xFE) s = Encoding.Unicode.GetString(b, off + 2, len - 2);
            else s = Encoding.Unicode.GetString(b, off, len);
        }
        else if (enc == 2) s = Encoding.BigEndianUnicode.GetString(b, off, len);
        else if (enc == 3) s = Encoding.UTF8.GetString(b, off, len);
        else s = Encoding.Default.GetString(b, off, len);
        int z = s.IndexOf('\0');
        if (z >= 0) s = s.Substring(0, z);
        return s.Trim();
    }

    static void ReadV2(FileStream fs, byte[] h, NowInfo t)
    {
        int ver = h[3], flags = h[5];
        if (ver != 3 && ver != 4) return;
        int size = Sync(h, 6);
        if (size <= 0 || size > 16 * 1024 * 1024) return;
        byte[] tag = new byte[size];
        int got = 0;
        while (got < size) { int n = fs.Read(tag, got, size - got); if (n <= 0) break; got += n; }
        if (got < size) return;
        if (ver == 3 && (flags & 0x80) != 0)   // unsynchronisation: FF 00 -> FF
        {
            List<byte> u = new List<byte>(tag.Length);
            for (int i = 0; i < tag.Length; i++) { u.Add(tag[i]); if (tag[i] == 0xFF && i + 1 < tag.Length && tag[i + 1] == 0) i++; }
            tag = u.ToArray();
        }
        int pos = 0;
        if ((flags & 0x40) != 0 && tag.Length > 6) pos = ver == 4 ? Sync(tag, 0) : Be32(tag, 0) + 4;   // расширенный заголовок
        int coverType = -1;
        while (pos >= 0 && pos + 10 <= tag.Length)
        {
            if (tag[pos] == 0) break;
            string id = Encoding.ASCII.GetString(tag, pos, 4);
            int fsz = ver == 4 ? Sync(tag, pos + 4) : Be32(tag, pos + 4);
            int fl = (tag[pos + 8] << 8) | tag[pos + 9];
            pos += 10;
            if (fsz <= 0 || pos + fsz > tag.Length) break;
            bool special = ver == 3 ? (fl & 0x00C0) != 0 : (fl & 0x000C) != 0;   // сжатие/шифрование - пропускаем
            if (!special)
            {
                if (id == "TIT2") t.Track = Dec(tag, pos, fsz);
                else if (id == "TPE1") t.Artist = Dec(tag, pos, fsz);
                else if (id == "TALB") t.Album = Dec(tag, pos, fsz);
                else if (id == "APIC") Apic(tag, pos, fsz, t, ref coverType);
            }
            pos += fsz;
        }
    }

    static void Apic(byte[] b, int pos, int len, NowInfo t, ref int coverType)
    {
        int end = pos + len, enc = b[pos], p = pos + 1;
        while (p < end && b[p] != 0) p++;
        p++;                                   // MIME
        if (p >= end) return;
        int type = b[p]; p++;
        if (enc == 1 || enc == 2) { while (p + 1 < end && !(b[p] == 0 && b[p + 1] == 0)) p += 2; p += 2; }
        else { while (p < end && b[p] != 0) p++; p++; }
        if (p >= end || end - p > 4 * 1024 * 1024) return;
        if (t.Cover != null && !(type == 3 && coverType != 3)) return;   // оставляем первую, но "Front cover" важнее
        byte[] img = new byte[end - p];
        Array.Copy(b, p, img, 0, img.Length);
        t.Cover = img; coverType = type;
        uint hv = 2166136261u;
        for (int i = 0; i < img.Length; i++) hv = unchecked((hv ^ img[i]) * 16777619u);
        t.CoverId = "id3:" + img.Length + ":" + hv.ToString("x");
    }

    static string V1(byte[] b, int o, int n)
    {
        int e = n;
        while (e > 0 && (b[o + e - 1] == 0 || b[o + e - 1] == 32)) e--;
        return Encoding.Default.GetString(b, o, e).Trim();
    }

    static void ReadV1(FileStream fs, NowInfo t)
    {
        if (fs.Length < 128) return;
        byte[] b = new byte[128];
        fs.Seek(-128, SeekOrigin.End);
        if (fs.Read(b, 0, 128) != 128 || b[0] != 'T' || b[1] != 'A' || b[2] != 'G') return;
        t.Track = V1(b, 3, 30); t.Artist = V1(b, 33, 30); t.Album = V1(b, 63, 30);
    }

    static void FolderCover(string file, NowInfo t)
    {
        try
        {
            string dir = Path.GetDirectoryName(file);
            if (dir == null) return;
            string[] names = { "cover", "folder", "front", "album", "albumart", "artwork" };
            string[] exts = { ".jpg", ".jpeg", ".png", ".bmp" };
            string found = null;
            foreach (string n in names)
            {
                foreach (string e in exts)
                {
                    string p = Path.Combine(dir, n + e);
                    if (File.Exists(p)) { found = p; break; }
                }
                if (found != null) break;
            }
            if (found == null)
            {
                string[] wmp = Directory.GetFiles(dir, "AlbumArt_*_Large.jpg");
                if (wmp.Length > 0) found = wmp[0];
            }
            if (found == null) return;
            FileInfo fi = new FileInfo(found);
            if (fi.Length > 4 * 1024 * 1024) return;
            t.Cover = File.ReadAllBytes(found);
            t.CoverId = "file:" + found + ":" + fi.LastWriteTimeUtc.Ticks;
        }
        catch { }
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

    static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
    static List<Widget> all = new List<Widget>();
    string cfgDir = "";
    List<FontFile> fontFiles = new List<FontFile>();
    List<string> fbNames = new List<string>();
    Dictionary<long, FInfo> fbCache = new Dictionary<long, FInfo>();
    Dictionary<string, KeyValuePair<string, FInfo>> iconCache = new Dictionary<string, KeyValuePair<string, FInfo>>();
    string iconFontName = "";
    float iconSize;
    bool hasIconColor;
    Color iconColor;
    // фон: изображение, скругление, рамка
    string bgImagePath = "", bgMode = "fill";
    float bgImgOpacity = 1f;
    int radius, borderW, borderAlpha = 255;
    Color borderCol = Color.White;
    Bitmap bgCache;
    long bgCacheStamp;
    bool bgDirty = true;

    public Widget(string configPath)
    {
        path = configPath;
        cfgDir = Path.GetDirectoryName(configPath) ?? "";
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
        all.Add(this);

        Reload(true);
        W32.ShowWindow(hwnd, 8); // SW_SHOWNA
        Tick();
    }

    public void Invalidate() { dirty = true; }

    // ---------- шрифты ----------
    static void ParseFont(string spec, out string name, out float size, out FontStyle st)
    {
        string[] p = spec.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
        size = 10; st = FontStyle.Regular;
        int n = p.Length;
        while (n > 1)
        {
            string last = p[n - 1].ToLowerInvariant();
            float v;
            if (last == "bold") { st |= FontStyle.Bold; n--; }
            else if (last == "italic") { st |= FontStyle.Italic; n--; }
            else if (float.TryParse(p[n - 1], NumberStyles.Float, CultureInfo.InvariantCulture, out v)) { size = v; n--; }
            else break;
        }
        name = n == 0 ? "Consolas" : string.Join(" ", p, 0, n);
    }

    static Font SysFont(string name, float size, FontStyle st)
    {
        try { return new Font(name, size, st, GraphicsUnit.Point); } catch { }
        try { return new Font(name, size, FontStyle.Regular, GraphicsUnit.Point); } catch { }
        return new Font("Consolas", size, FontStyle.Regular, GraphicsUnit.Point);
    }

    FInfo GetFont(string spec)
    {
        FInfo fi;
        if (fonts.TryGetValue(spec, out fi)) return fi;
        string name; float size; FontStyle st;
        ParseFont(spec, out name, out size, out st);
        Font f = null;
        FontFile ff = null;
        FontFile pf = Fnt.Pick(fontFiles, name, st);     // сначала шрифты из папок виджета
        if (pf != null) { f = Fnt.Make(pf, size, st); if (f != null) ff = pf; }
        if (f == null) f = SysFont(name, size, st);      // затем установленные в системе
        fi = new FInfo();
        fi.F = f; fi.File = ff; fi.Family = name; fi.Size = size; fi.St = f.Style;
        fi.Id = fonts.Count + 1;
        fi.H = f.GetHeight(mg);
        using (FontFamily fam = f.FontFamily)
        {
            float sizePx = f.SizeInPoints * mg.DpiY / 72f;
            fi.Asc = fam.GetCellAscent(f.Style) * sizePx / fam.GetEmHeight(f.Style);
        }
        if (fi.Asc > fi.H) fi.Asc = fi.H;
        fonts[spec] = fi;
        return fi;
    }

    static string FontSuffix(FInfo prim)
    {
        return " " + prim.Size.ToString("0.##", CultureInfo.InvariantCulture)
            + ((prim.St & FontStyle.Bold) != 0 ? " bold" : "") + ((prim.St & FontStyle.Italic) != 0 ? " italic" : "");
    }

    // Шрифт, в котором есть глиф: сначала файлы виджета, затем font_fallback, затем Segoe UI Symbol;
    // для символов Private Use (Nerd Fonts) - ещё и установленные в системе Nerd Fonts.
    FInfo FindFallback(FInfo prim, int cp)
    {
        long key = ((long)prim.Id << 32) | (long)(uint)cp;
        FInfo r;
        if (fbCache.TryGetValue(key, out r)) return r;
        r = null;
        string sfx = FontSuffix(prim);
        foreach (FontFile f in fontFiles)
        {
            if (f.Failed || f == prim.File || !f.Has(cp)) continue;
            FInfo c = GetFont(f.Family + sfx);
            if (c != null && Fnt.Has(c, cp)) { r = c; break; }
        }
        if (r == null)
        {
            foreach (string n in fbNames)
            {
                if (!Gdi.Has(n, cp)) continue;
                r = GetFont(n + sfx);
                break;
            }
        }
        if (r == null && Fnt.IsPua(cp))
        {
            foreach (string n in Fnt.NerdNames)
            {
                if (!Gdi.Has(n, cp)) continue;
                r = GetFont(n + sfx);
                break;
            }
        }
        fbCache[key] = r;
        return r;
    }

    FInfo FontFor(FInfo prim, int cp)
    {
        if (Fnt.Has(prim, cp)) return prim;
        return FindFallback(prim, cp);
    }

    // Разбивает строку на отрезки по шрифтам (глифы, которых нет в основном шрифте, берутся из запасных).
    // null - весь текст рисуется основным шрифтом.
    List<Run> Split(string s, FInfo prim)
    {
        bool special = false;
        for (int i = 0; i < s.Length; i++) if (s[i] >= '\u2000') { special = true; break; }
        if (!special) return null;
        List<Run> runs = new List<Run>();
        StringBuilder sb = new StringBuilder();
        FInfo cur = null;
        for (int i = 0; i < s.Length; i++)
        {
            int cp = s[i], len = 1;
            if (char.IsHighSurrogate(s[i]) && i + 1 < s.Length && char.IsLowSurrogate(s[i + 1])) { cp = char.ConvertToUtf32(s[i], s[i + 1]); len = 2; }
            FInfo f = prim;
            bool joiner = (cp >= 0x200B && cp <= 0x200F) || (cp >= 0xFE00 && cp <= 0xFE0F);
            if (joiner && cur != null) f = cur;
            else if (cp >= 0x2000 && !Fnt.Has(prim, cp))
            {
                FInfo fb = FindFallback(prim, cp);
                if (fb != null) f = fb;
            }
            if (cur != null && f != cur)
            {
                Run r = new Run(); r.T = sb.ToString(); r.Fi = cur;
                runs.Add(r);
                sb.Length = 0;
            }
            cur = f;
            sb.Append(s, i, len);
            i += len - 1;
        }
        if (sb.Length > 0) { Run r2 = new Run(); r2.T = sb.ToString(); r2.Fi = cur; runs.Add(r2); }
        if (runs.Count == 1 && runs[0].Fi == prim) return null;
        return runs;
    }

    // ${icon NAME [size]}: глиф Nerd Font -> символ Unicode -> короткий текст (может быть пустым).
    void ResolveIcon(Icons.Ic ic, string name, float sizeOverride, FInfo cur, out string text, out FInfo fi)
    {
        string ck = name + "|" + sizeOverride.ToString("0.##", Inv) + "|" + cur.Id;
        KeyValuePair<string, FInfo> kv;
        if (iconCache.TryGetValue(ck, out kv)) { text = kv.Key; fi = kv.Value; return; }
        float sz = sizeOverride > 0 ? sizeOverride : (iconSize > 0 ? iconSize : cur.Size);
        string sfx = " " + sz.ToString("0.##", Inv);
        FInfo bf = GetFont((iconFontName.Length > 0 ? iconFontName : cur.Family) + sfx);
        string tx = null; FInfo rf = null;
        FInfo hit = FontFor(bf, ic.Nerd);
        if (hit != null) { tx = char.ConvertFromUtf32(ic.Nerd); rf = hit; }
        else
        {
            hit = FontFor(bf, ic.Sym);
            if (hit != null) { tx = char.ConvertFromUtf32(ic.Sym); rf = hit; }
        }
        if (tx == null) { tx = ic.Alt; rf = cur; }
        iconCache[ck] = new KeyValuePair<string, FInfo>(tx, rf);
        text = tx; fi = rf;
    }

    // Папки шрифтов: <папка конфига>\fonts, <папка программы>\fonts, font_dir, а также font_file.
    void LoadFontFiles(Config c)
    {
        fontFiles = new List<FontFile>();
        fbNames = new List<string>();
        List<string> dirs = new List<string>();
        dirs.Add(Path.Combine(cfgDir, "fonts"));
        dirs.Add(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "fonts"));
        foreach (string d in c.Str("font_dir", "").Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries))
        {
            string dd = Environment.ExpandEnvironmentVariables(d.Trim().Trim('"'));
            if (dd.Length == 0) continue;
            if (Path.IsPathRooted(dd)) dirs.Add(dd);
            else
            {
                string a = Path.Combine(cfgDir, dd);
                dirs.Add(Directory.Exists(a) ? a : Path.Combine(AppDomain.CurrentDomain.BaseDirectory, dd));
            }
        }
        foreach (string d in dirs)
            foreach (FontFile f in Fnt.Dir(d))
                if (!fontFiles.Contains(f)) fontFiles.Add(f);
        foreach (string p in c.Str("font_file", "").Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries))
        {
            FontFile f = Fnt.File(Res.Resolve(p, cfgDir));
            if (f != null && !fontFiles.Contains(f)) fontFiles.Add(f);
            else if (f == null) Log.Write("font_file '" + p.Trim() + "' not found or unsupported (need .ttf/.otf)");
        }
        foreach (string n in c.Str("font_fallback", "").Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries))
            if (n.Trim().Length > 0) fbNames.Add(n.Trim());
        fbNames.Add("Segoe UI Symbol");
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
            else if (t.Name == "image" || t.Name == "icon" || t.Name == "now_cover") ParseImgArgs(t);
            toks.Add(t);
            pos = b + 1;
        }
        return toks;
    }

    // ${image путь [ширина [высота]]}, ${icon имя [размер_pt]}, ${now_cover [ширина [высота]]}
    static void ParseImgArgs(Tok t)
    {
        string a = t.Arg.Trim();
        List<int> nums = new List<int>();
        if (t.Name == "image" && a.StartsWith("\""))
        {
            int q = a.IndexOf('"', 1);
            if (q > 0)
            {
                string tail = a.Substring(q + 1);
                a = a.Substring(1, q - 1);
                foreach (string s in tail.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries))
                {
                    int v;
                    if (int.TryParse(s, out v) && nums.Count < 2) nums.Add(v);
                }
                t.Arg = a;
                t.ImgW = nums.Count > 0 ? nums[0] : 0;
                t.ImgH = nums.Count > 1 ? nums[1] : 0;
                return;
            }
        }
        List<string> parts = new List<string>(a.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries));
        if (t.Name == "icon")
        {
            t.Arg = parts.Count > 0 ? parts[0] : "";
            int v1;
            if (parts.Count > 1 && int.TryParse(parts[1], out v1)) t.ImgW = v1;
            return;
        }
        int minParts = t.Name == "now_cover" ? 0 : 1;
        while (parts.Count > minParts && nums.Count < 2)
        {
            int v;
            if (!int.TryParse(parts[parts.Count - 1], out v)) break;
            nums.Insert(0, v);
            parts.RemoveAt(parts.Count - 1);
        }
        t.Arg = string.Join(" ", parts.ToArray());
        t.ImgW = nums.Count > 0 ? nums[0] : 0;
        t.ImgH = nums.Count > 1 ? nums[1] : 0;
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
        fbCache.Clear();
        iconCache.Clear();

        LoadFontFiles(c);
        iconFontName = c.Str("icon_font", "");
        iconSize = (float)Math.Max(0, c.Dbl("icon_size", 0));
        hasIconColor = c.Str("icon_color", "").Length > 0;
        iconColor = c.Col("icon_color", Color.White);

        defFont = GetFont(c.Str("font", "Consolas 10"));
        defCol = c.Col("default_color", Color.FromArgb(0xDD, 0xDD, 0xDD));
        bgCol = c.Col("background", Color.Black);
        bgAlpha = Math.Max(0, Math.Min(255, c.Int("background_alpha", 0)));
        bgImagePath = Res.Resolve(c.Str("background_image", ""), cfgDir);
        bgMode = c.Str("background_mode", "fill").ToLowerInvariant();
        if (bgMode == "cover") bgMode = "fill";
        else if (bgMode == "contain") bgMode = "fit";
        else if (bgMode == "repeat") bgMode = "tile";
        bgImgOpacity = (float)Math.Max(0.0, Math.Min(1.0, c.Dbl("background_image_opacity", 1.0)));
        radius = Math.Max(0, c.Int("background_radius", 0));
        borderW = Math.Max(0, c.Int("border_width", 0));
        borderCol = c.Col("border_color", Color.White);
        borderAlpha = Math.Max(0, Math.Min(255, c.Int("border_alpha", 255)));
        bgDirty = true;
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
            {
                if (tk.Name == "link" && tk.Cmd != null) hasLinks = true;
                if (tk.Name == "image") tk.Full = Res.Resolve(tk.Arg, cfgDir);
            }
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
                if (t.Name == "image")
                {
                    int iw = t.ImgW, ih = t.ImgH, lhp = (int)Math.Ceiling(fi.H);
                    if (iw <= 0 && ih <= 0) { iw = lhp; ih = lhp; }
                    else if (ih <= 0) ih = iw;
                    else if (iw <= 0) iw = ih;
                    it.Image = true; it.W = iw; it.VH = ih;
                    it.Img = Res.Get(t.Full, iw, ih, col);
                    line.Add(it);
                    continue;
                }
                if (t.Name == "now_cover")
                {
                    int cw = t.ImgW, ch = t.ImgH;
                    if (cw <= 0 && ch <= 0) { cw = 64; ch = 64; }
                    else if (ch <= 0) ch = cw;
                    else if (cw <= 0) cw = ch;
                    NowInfo np = Audio.Now();
                    it.Image = true; it.W = cw; it.VH = ch;
                    it.Img = np.Cover != null ? Res.GetMem(np.CoverId, np.Cover, cw, ch) : null;
                    if (it.Img == null) { it.W = 0; it.VH = 0; }   // обложки нет - место не занимаем
                    line.Add(it);
                    continue;
                }
                if (t.Name == "u")
                {
                    int cp;
                    it.Text = "?";
                    if (int.TryParse(t.Arg.Trim(), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out cp) && cp > 0 && cp <= 0x10FFFF && (cp < 0xD800 || cp > 0xDFFF))
                        it.Text = char.ConvertFromUtf32(cp);
                    line.Add(it);
                    continue;
                }
                if (t.Name == "icon")
                {
                    Icons.Ic ic = Icons.Get(t.Arg);
                    if (ic != null)
                    {
                        string itx; FInfo ifi;
                        ResolveIcon(ic, t.Arg.ToLowerInvariant(), t.ImgW, fi, out itx, out ifi);
                        it.Text = itx; it.Fi = ifi;
                        if (hasIconColor) it.Col = iconColor;
                        line.Add(it);
                        continue;
                    }
                }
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

    // ---------- фон: цвет, изображение, скругление, рамка (кэшируется, пересобирается при смене размера/файла) ----------
    static GraphicsPath RoundPath(float x, float y, float w, float h, float r)
    {
        GraphicsPath gp = new GraphicsPath();
        r = Math.Min(r, Math.Min(w, h) / 2f);
        if (r <= 0.5f) { gp.AddRectangle(new RectangleF(x, y, w, h)); return gp; }
        float d = r * 2f;
        gp.AddArc(x, y, d, d, 180, 90);
        gp.AddArc(x + w - d, y, d, d, 270, 90);
        gp.AddArc(x + w - d, y + h - d, d, d, 0, 90);
        gp.AddArc(x, y + h - d, d, d, 90, 90);
        gp.CloseFigure();
        return gp;
    }

    Bitmap GetBg(int W, int H)
    {
        long st = bgImagePath.Length > 0 ? Res.Stamp(bgImagePath) : 0;
        if (bgCache != null && !bgDirty && bgCache.Width == W && bgCache.Height == H && bgCacheStamp == st) return bgCache;
        if (bgCache != null) { bgCache.Dispose(); bgCache = null; }
        try { bgCache = BuildBg(W, H); }
        catch (Exception ex) { Log.Write("background (" + path + "): " + ex.Message); bgCache = null; }
        bgCacheStamp = st;
        bgDirty = false;
        return bgCache;
    }

    Bitmap BuildBg(int W, int H)
    {
        Bitmap b = new Bitmap(W, H, PixelFormat.Format32bppPArgb);
        b.SetResolution(96f, 96f);
        try
        {
            using (Graphics gg = Graphics.FromImage(b))
            {
                gg.Clear(Color.Transparent);
                gg.SmoothingMode = SmoothingMode.AntiAlias;
                gg.PixelOffsetMode = PixelOffsetMode.Half;
                float rx = margin, ry = margin, rw = W - 2 * margin, rh = H - 2 * margin;
                if (rw < 1 || rh < 1) return b;
                using (GraphicsPath gp = RoundPath(rx, ry, rw, rh, radius))
                {
                    if (bgAlpha > 0)
                        using (SolidBrush sb = new SolidBrush(Color.FromArgb(bgAlpha, bgCol))) gg.FillPath(sb, gp);
                    if (bgImagePath.Length > 0)
                    {
                        Bitmap src = Res.GetOriginal(bgImagePath);
                        if (src != null)
                        {
                            using (Bitmap layer = ImageLayer(src, W, H, rx, ry, rw, rh))
                            using (TextureBrush tb = new TextureBrush(layer))
                                gg.FillPath(tb, gp);
                        }
                    }
                    if (borderW > 0 && borderAlpha > 0)
                    {
                        float bw = Math.Min((float)borderW, Math.Min(rw, rh) / 2f);
                        using (GraphicsPath ip = RoundPath(rx + bw / 2f, ry + bw / 2f, rw - bw, rh - bw, Math.Max(0f, radius - bw / 2f)))
                        using (Pen pen = new Pen(Color.FromArgb(borderAlpha, borderCol), bw))
                        {
                            pen.LineJoin = LineJoin.Round;
                            gg.DrawPath(pen, ip);
                        }
                    }
                }
            }
            return b;
        }
        catch { b.Dispose(); throw; }
    }

    // Слой размером с окно: изображение, размещённое по режиму stretch/fit/fill/center/tile и обрезанное по прямоугольнику фона.
    Bitmap ImageLayer(Bitmap src, int W, int H, float rx, float ry, float rw, float rh)
    {
        Bitmap layer = new Bitmap(W, H, PixelFormat.Format32bppPArgb);
        layer.SetResolution(96f, 96f);
        try
        {
            using (Graphics lg = Graphics.FromImage(layer))
            using (ImageAttributes ia = new ImageAttributes())
            {
                lg.Clear(Color.Transparent);
                lg.InterpolationMode = InterpolationMode.HighQualityBicubic;
                lg.PixelOffsetMode = PixelOffsetMode.HighQuality;
                if (bgImgOpacity < 0.999f)
                {
                    ColorMatrix cm = new ColorMatrix();
                    cm.Matrix33 = bgImgOpacity;
                    ia.SetColorMatrix(cm, ColorMatrixFlag.Default, ColorAdjustType.Bitmap);
                }
                ia.SetWrapMode(WrapMode.TileFlipXY);
                lg.SetClip(new RectangleF(rx, ry, rw, rh));
                float sw = src.Width, sh = src.Height;
                RectangleF dst;
                if (bgMode == "tile")
                {
                    using (TextureBrush tb = new TextureBrush(src, new Rectangle(0, 0, src.Width, src.Height), ia))
                    {
                        tb.WrapMode = WrapMode.Tile;
                        tb.TranslateTransform(rx, ry);
                        lg.FillRectangle(tb, rx, ry, rw, rh);
                    }
                    return layer;
                }
                if (bgMode == "stretch") dst = new RectangleF(rx, ry, rw, rh);
                else if (bgMode == "center") dst = new RectangleF(rx + (rw - sw) / 2f, ry + (rh - sh) / 2f, sw, sh);
                else
                {
                    float k = bgMode == "fit" ? Math.Min(rw / sw, rh / sh) : Math.Max(rw / sw, rh / sh);   // fit / fill
                    float dw = sw * k, dh = sh * k;
                    dst = new RectangleF(rx + (rw - dw) / 2f, ry + (rh - dh) / 2f, dw, dh);
                }
                PointF[] dp = { new PointF(dst.Left, dst.Top), new PointF(dst.Right, dst.Top), new PointF(dst.Left, dst.Bottom) };
                lg.DrawImage(src, dp, new RectangleF(0f, 0f, sw, sh), GraphicsUnit.Pixel, ia);
            }
            return layer;
        }
        catch { layer.Dispose(); throw; }
    }

    // ---------- освобождение ресурсов ----------
    public static void DisposeAll()
    {
        foreach (Widget w in new List<Widget>(all)) { try { w.Dispose(); } catch { } }
        all.Clear();
    }

    void Dispose()
    {
        map.Remove(hwnd);
        FreeSurface();
        if (memDc != IntPtr.Zero) { W32.DeleteDC(memDc); memDc = IntPtr.Zero; }
        if (bgCache != null) { bgCache.Dispose(); bgCache = null; }
        foreach (FInfo f in fonts.Values) f.F.Dispose();
        fonts.Clear();
        foreach (SolidBrush b in brushes.Values) b.Dispose();
        brushes.Clear();
        if (mg != null) { mg.Dispose(); mg = null; }
        if (mb != null) { mb.Dispose(); mb = null; }
        if (sf != null) { sf.Dispose(); sf = null; }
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
                else if (it.Image) sig.Append('\u0008').Append(it.W).Append(',').Append(it.VH).Append(',').Append(it.Img == null ? 0 : System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(it.Img));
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
                if (it.Image)
                {
                    it.Wd = it.W;
                    if (isRight) r += it.Wd; else l += it.Wd;
                    any = true;
                    if (it.VH * 0.8f > maxAsc) maxAsc = it.VH * 0.8f;
                    if (it.VH * 0.2f > maxBelow) maxBelow = it.VH * 0.2f;
                    continue;
                }
                it.Runs = null;
                if (it.Bar || it.Viz) it.Wd = it.W;
                else if (it.Text.Length == 0) it.Wd = 0;
                else
                {
                    it.Runs = Split(it.Text, it.Fi);
                    if (it.Runs == null) it.Wd = mg.MeasureString(it.Text, it.Fi.F, 100000, sf).Width;
                    else
                    {
                        float tw = 0;
                        foreach (Run rn in it.Runs) { rn.W = mg.MeasureString(rn.T, rn.Fi.F, 100000, sf).Width; tw += rn.W; }
                        it.Wd = tw;
                    }
                }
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
                    if (it.Runs != null)
                        foreach (Run rn2 in it.Runs)
                        {
                            if (rn2.Fi.Asc > maxAsc) maxAsc = rn2.Fi.Asc;
                            if (rn2.Fi.H - rn2.Fi.Asc > maxBelow) maxBelow = rn2.Fi.H - rn2.Fi.Asc;
                        }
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
        bool fancy = bgImagePath.Length > 0 || radius > 0 || (borderW > 0 && borderAlpha > 0);
        Bitmap bgc = fancy ? GetBg(W, H) : null;
        if (bgc != null) g.DrawImageUnscaled(bgc, 0, 0);
        else if (bgAlpha > 0)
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
                else if (it.Image)
                {
                    if (it.Img != null) g.DrawImage(it.Img, (int)Math.Round(x), (int)Math.Round(y + asc[i] - it.VH * 0.8f), it.W, it.VH);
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
                    if (it.Runs == null) g.DrawString(it.Text, it.Fi.F, GetBrush(it.Col), x, iy, sf);
                    else
                    {
                        float rx2 = x;
                        foreach (Run rn in it.Runs)
                        {
                            g.DrawString(rn.T, rn.Fi.F, GetBrush(it.Col), rx2, y + asc[i] - rn.Fi.Asc, sf);
                            rx2 += rn.W;
                        }
                    }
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
