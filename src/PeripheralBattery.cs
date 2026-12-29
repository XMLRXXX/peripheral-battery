using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

static class NativeMethods
{
    // ---------- SetupAPI / HID ----------
    [StructLayout(LayoutKind.Sequential)]
    public struct SP_DEVICE_INTERFACE_DATA
    {
        public int cbSize;
        public Guid InterfaceClassGuid;
        public int Flags;
        public IntPtr Reserved;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct HIDD_ATTRIBUTES
    {
        public int Size;
        public ushort VendorID;
        public ushort ProductID;
        public ushort VersionNumber;
    }

    [DllImport("hid.dll")]
    public static extern void HidD_GetHidGuid(out Guid guid);
    [DllImport("hid.dll", SetLastError = true)]
    public static extern bool HidD_GetAttributes(IntPtr handle, ref HIDD_ATTRIBUTES attrs);
    [DllImport("hid.dll", SetLastError = true)]
    public static extern bool HidD_GetPreparsedData(IntPtr handle, out IntPtr preparsedData);
    [DllImport("hid.dll", SetLastError = true)]
    public static extern bool HidD_FreePreparsedData(IntPtr preparsedData);
    [DllImport("hid.dll", SetLastError = true)]
    public static extern int HidP_GetCaps(IntPtr preparsedData, IntPtr capsBuffer);

    [DllImport("setupapi.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    public static extern IntPtr SetupDiGetClassDevs(ref Guid classGuid, IntPtr enumerator, IntPtr hwndParent, int flags);
    [DllImport("setupapi.dll", SetLastError = true)]
    public static extern bool SetupDiEnumDeviceInterfaces(IntPtr deviceInfoSet, IntPtr deviceInfoData, ref Guid interfaceClassGuid, int memberIndex, ref SP_DEVICE_INTERFACE_DATA deviceInterfaceData);
    [DllImport("setupapi.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    public static extern bool SetupDiGetDeviceInterfaceDetail(IntPtr deviceInfoSet, ref SP_DEVICE_INTERFACE_DATA deviceInterfaceData, IntPtr deviceInterfaceDetailData, int deviceInterfaceDetailDataSize, out int requiredSize, IntPtr deviceInfoData);
    [DllImport("setupapi.dll", SetLastError = true)]
    public static extern bool SetupDiDestroyDeviceInfoList(IntPtr deviceInfoSet);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    public static extern IntPtr CreateFile(string fileName, uint desiredAccess, uint shareMode, IntPtr securityAttributes, uint creationDisposition, uint flagsAndAttributes, IntPtr templateFile);
    [DllImport("kernel32.dll", SetLastError = true)]
    public static extern bool CloseHandle(IntPtr handle);
    [DllImport("kernel32.dll", SetLastError = true)]
    public static extern bool WriteFile(IntPtr handle, byte[] buffer, int bytesToWrite, out int bytesWritten, ref NativeOverlapped overlapped);
    [DllImport("kernel32.dll", SetLastError = true)]
    public static extern bool ReadFile(IntPtr handle, byte[] buffer, int bytesToRead, out int bytesRead, ref NativeOverlapped overlapped);
    [DllImport("kernel32.dll", SetLastError = true)]
    public static extern bool CancelIo(IntPtr handle);
    [DllImport("kernel32.dll", SetLastError = true)]
    public static extern IntPtr CreateEvent(IntPtr eventAttributes, bool manualReset, bool initialState, string name);
    [DllImport("kernel32.dll", SetLastError = true)]
    public static extern bool ResetEvent(IntPtr handle);
    [DllImport("kernel32.dll", SetLastError = true)]
    public static extern uint WaitForSingleObject(IntPtr handle, uint milliseconds);
    [DllImport("kernel32.dll", SetLastError = true)]
    public static extern bool GetOverlappedResult(IntPtr handle, ref NativeOverlapped overlapped, out int bytesTransferred, bool wait);
    [DllImport("kernel32.dll")]
    public static extern bool SetProcessDPIAware();
    [DllImport("user32.dll")]
    public static extern bool SetProcessDpiAwarenessContext(IntPtr value);
    [DllImport("user32.dll")]
    public static extern bool DestroyIcon(IntPtr hIcon);

    // ---------- Winsock RFCOMM ----------
    [StructLayout(LayoutKind.Sequential)]
    public struct SOCKADDR_BTH
    {
        public ushort addressFamily;
        public ulong btAddr;
        public Guid serviceClassId;
        public uint port;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Ansi)]
    public struct WSADATA
    {
        public ushort wVersion;
        public ushort wHighVersion;
        public ushort iMaxSockets;
        public ushort iMaxUdpDg;
        public IntPtr lpVendorInfo;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 257)]
        public string szDescription;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 129)]
        public string szSystemStatus;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct FD_SET
    {
        public int fd_count;
        [MarshalAs(UnmanagedType.ByValArray, SizeConst = 64)]
        public IntPtr[] fd_array;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct TIMEVAL
    {
        public int tv_sec;
        public int tv_usec;
    }

    [DllImport("ws2_32.dll")]
    public static extern int WSAStartup(ushort version, out WSADATA data);
    [DllImport("ws2_32.dll")]
    public static extern IntPtr socket(int af, int type, int protocol);
    [DllImport("ws2_32.dll")]
    public static extern int ioctlsocket(IntPtr s, int cmd, ref uint value);
    [DllImport("ws2_32.dll")]
    public static extern int connect(IntPtr s, ref SOCKADDR_BTH name, int namelen);
    [DllImport("ws2_32.dll")]
    public static extern int select(int nfds, ref FD_SET readfds, ref FD_SET writefds, ref FD_SET exceptfds, ref TIMEVAL timeout);
    [DllImport("ws2_32.dll")]
    public static extern int send(IntPtr s, byte[] buf, int len, int flags);
    [DllImport("ws2_32.dll")]
    public static extern int recv(IntPtr s, byte[] buf, int len, int flags);
    [DllImport("ws2_32.dll")]
    public static extern int closesocket(IntPtr s);
    [DllImport("ws2_32.dll")]
    public static extern int WSAGetLastError();
}

class Reading
{
    public bool Present;
    public bool Ok;
    public int Percent = -1;
    public bool Charging;
    public bool Full;
    public int VoltageMv;
    public bool Wired;
    public string Error = "";
}

class HidInfo
{
    public string Path;
    public ushort Vid, Pid, UsagePage, Usage, InLen, OutLen, FeatLen;
}

static class HidBatteryReader
{
    const uint GENERIC_READ = 0x80000000;
    const uint GENERIC_WRITE = 0x40000000;
    const uint FILE_SHARE_READ = 1;
    const uint FILE_SHARE_WRITE = 2;
    const uint OPEN_EXISTING = 3;
    const uint FILE_FLAG_OVERLAPPED = 0x40000000;
    static readonly IntPtr INVALID_HANDLE_VALUE = new IntPtr(-1);

    public static List<HidInfo> Enumerate()
    {
        List<HidInfo> list = new List<HidInfo>();
        Guid hidGuid;
        NativeMethods.HidD_GetHidGuid(out hidGuid);
        IntPtr set = NativeMethods.SetupDiGetClassDevs(ref hidGuid, IntPtr.Zero, IntPtr.Zero, 2 | 16);
        if (set == INVALID_HANDLE_VALUE) return list;
        try
        {
            int idx = 0;
            while (true)
            {
                NativeMethods.SP_DEVICE_INTERFACE_DATA did = new NativeMethods.SP_DEVICE_INTERFACE_DATA();
                did.cbSize = Marshal.SizeOf(typeof(NativeMethods.SP_DEVICE_INTERFACE_DATA));
                if (!NativeMethods.SetupDiEnumDeviceInterfaces(set, IntPtr.Zero, ref hidGuid, idx, ref did)) break;
                idx++;
                int req = 0;
                NativeMethods.SetupDiGetDeviceInterfaceDetail(set, ref did, IntPtr.Zero, 0, out req, IntPtr.Zero);
                if (req <= 0) continue;
                IntPtr detail = Marshal.AllocHGlobal(req);
                try
                {
                    Marshal.WriteInt32(detail, IntPtr.Size == 8 ? 8 : 6);
                    int got = 0;
                    if (!NativeMethods.SetupDiGetDeviceInterfaceDetail(set, ref did, detail, req, out got, IntPtr.Zero)) continue;
                    string path = Marshal.PtrToStringUni(IntPtr.Add(detail, 4));
                    IntPtr h = NativeMethods.CreateFile(path, 0, FILE_SHARE_READ | FILE_SHARE_WRITE, IntPtr.Zero, OPEN_EXISTING, 0, IntPtr.Zero);
                    if (h == INVALID_HANDLE_VALUE) continue;
                    try
                    {
                        NativeMethods.HIDD_ATTRIBUTES a = new NativeMethods.HIDD_ATTRIBUTES();
                        a.Size = Marshal.SizeOf(typeof(NativeMethods.HIDD_ATTRIBUTES));
                        if (!NativeMethods.HidD_GetAttributes(h, ref a)) continue;
                        IntPtr preparsed;
                        if (!NativeMethods.HidD_GetPreparsedData(h, out preparsed)) continue;
                        try
                        {
                            IntPtr caps = Marshal.AllocHGlobal(256);
                            try
                            {
                                for (int i = 0; i < 256; i++) Marshal.WriteByte(caps, i, 0);
                                if (NativeMethods.HidP_GetCaps(preparsed, caps) != 0x00110000) continue;
                                HidInfo info = new HidInfo();
                                info.Path = path;
                                info.Vid = a.VendorID;
                                info.Pid = a.ProductID;
                                info.Usage = (ushort)Marshal.ReadInt16(caps, 0);
                                info.UsagePage = (ushort)Marshal.ReadInt16(caps, 2);
                                info.InLen = (ushort)Marshal.ReadInt16(caps, 4);
                                info.OutLen = (ushort)Marshal.ReadInt16(caps, 6);
                                info.FeatLen = (ushort)Marshal.ReadInt16(caps, 8);
                                list.Add(info);
                            }
                            finally { Marshal.FreeHGlobal(caps); }
                        }
                        finally { NativeMethods.HidD_FreePreparsedData(preparsed); }
                    }
                    finally { NativeMethods.CloseHandle(h); }
                }
                finally { Marshal.FreeHGlobal(detail); }
            }
        }
        finally { NativeMethods.SetupDiDestroyDeviceInfoList(set); }
        return list;
    }

    static HidInfo Find(List<HidInfo> all, ushort vid, ushort pid, ushort page, ushort usage)
    {
        foreach (HidInfo d in all)
            if (d.Vid == vid && d.Pid == pid && d.UsagePage == page && d.Usage == usage) return d;
        return null;
    }

    static bool Query(HidInfo d, byte[] output, int readLen, int timeoutMs, out byte[] response, out int responseLen, out string error)
    {
        response = null; responseLen = 0; error = "";
        IntPtr h = NativeMethods.CreateFile(d.Path, GENERIC_READ | GENERIC_WRITE, FILE_SHARE_READ | FILE_SHARE_WRITE, IntPtr.Zero, OPEN_EXISTING, FILE_FLAG_OVERLAPPED, IntPtr.Zero);
        if (h == INVALID_HANDLE_VALUE)
        {
            error = "open err " + Marshal.GetLastWin32Error();
            return false;
        }
        IntPtr ev = NativeMethods.CreateEvent(IntPtr.Zero, true, false, null);
        try
        {
            NativeOverlapped ov = new NativeOverlapped();
            ov.EventHandle = ev;
            NativeMethods.ResetEvent(ev);
            int wr = 0;
            bool wok = NativeMethods.WriteFile(h, output, output.Length, out wr, ref ov);
            if (!wok)
            {
                int werr = Marshal.GetLastWin32Error();
                if (werr != 997)
                {
                    error = "write err " + werr;
                    return false;
                }
                if (NativeMethods.WaitForSingleObject(ev, (uint)timeoutMs) != 0)
                {
                    NativeMethods.CancelIo(h);
                    error = "write timeout";
                    return false;
                }
                int got = 0;
                NativeMethods.GetOverlappedResult(h, ref ov, out got, false);
            }

            response = new byte[Math.Max(readLen, 64)];
            NativeOverlapped rov = new NativeOverlapped();
            rov.EventHandle = ev;
            NativeMethods.ResetEvent(ev);
            int rd = 0;
            bool rok = NativeMethods.ReadFile(h, response, response.Length, out rd, ref rov);
            if (!rok)
            {
                int rerr = Marshal.GetLastWin32Error();
                if (rerr != 997)
                {
                    error = "read err " + rerr;
                    return false;
                }
                if (NativeMethods.WaitForSingleObject(ev, (uint)timeoutMs) != 0)
                {
                    NativeMethods.CancelIo(h);
                    error = "read timeout";
                    return false;
                }
                int got = 0;
                NativeMethods.GetOverlappedResult(h, ref rov, out got, false);
                rd = got;
            }
            responseLen = rd;
            return rd > 0;
        }
        finally
        {
            if (ev != IntPtr.Zero) NativeMethods.CloseHandle(ev);
            NativeMethods.CloseHandle(h);
        }
    }

    public static Reading QueryKeyboard(List<HidInfo> all)
    {
        Reading r = new Reading();
        HidInfo d = Find(all, 0x320F, 0x5088, 0xFF1C, 0x0092);
        if (d == null) d = Find(all, 0x320F, 0x5055, 0xFF1C, 0x0092);
        if (d == null) return r;
        r.Present = true;
        r.Wired = d.Pid != 0x5088;
        int outLen = Math.Max((int)d.OutLen, 5);
        byte[] req = new byte[outLen];
        req[0] = 0x04; req[1] = 0x00; req[2] = 0x00; req[3] = 0x1A; req[4] = 0x00;
        byte[] resp; int rlen; string err;
        if (!Query(d, req, d.InLen, 900, out resp, out rlen, out err))
        {
            r.Error = err;
            return r;
        }
        if (rlen >= 10 && resp[0] == 0x04)
        {
            int pct = resp[8];
            if (pct <= 100)
            {
                r.Ok = true;
                r.Percent = pct;
                r.Charging = resp[9] == 1;
                r.Full = resp[9] == 2;
                return r;
            }
            r.Error = "invalid percent " + pct;
            return r;
        }
        r.Error = "unexpected reply";
        return r;
    }

    public static Reading QueryMouse(List<HidInfo> all)
    {
        Reading r = new Reading();
        HidInfo d = Find(all, 0x373B, 0x1040, 0xFF02, 0x0002);
        if (d == null) d = Find(all, 0x373B, 0x103F, 0xFF02, 0x0002);
        if (d == null) return r;
        r.Present = true;
        r.Wired = d.Pid != 0x1040;
        int outLen = Math.Max((int)d.OutLen, 17);
        byte[] req = new byte[outLen];
        req[0] = 0x08; req[1] = 0x04; req[16] = 0x49;
        byte[] resp; int rlen; string err;
        if (!Query(d, req, d.InLen, 900, out resp, out rlen, out err))
        {
            r.Error = err;
            return r;
        }
        if (rlen >= 10 && resp[0] == 0x08 && resp[1] == 0x04)
        {
            int pct = resp[6];
            if (pct <= 100)
            {
                r.Ok = true;
                r.Percent = pct;
                r.Charging = resp[7] == 1;
                r.VoltageMv = (resp[8] << 8) | resp[9];
                return r;
            }
            r.Error = "invalid percent " + pct;
            return r;
        }
        r.Error = "unexpected reply";
        return r;
    }
}

static class HeadsetBatteryReader
{
    static readonly Guid BatteryFmtid = new Guid(0x104ea319, 0x6ee2, 0x4701, 0xbd, 0x47, 0x8d, 0xdb, 0xf4, 0x25, 0xbb, 0xe5);
    static readonly Guid FriendlyNameFmtid = new Guid(0xb725f130, 0x47ef, 0x101a, 0xa5, 0xf1, 0x02, 0x60, 0x8c, 0x9e, 0xeb, 0xac);

    [StructLayout(LayoutKind.Sequential)]
    struct DEVPROPKEY { public Guid fmtid; public uint pid; }

    [StructLayout(LayoutKind.Sequential)]
    struct SP_DEVINFO_DATA
    {
        public uint cbSize;
        public Guid ClassGuid;
        public uint DevInst;
        public IntPtr Reserved;
    }

    [DllImport("setupapi.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    static extern IntPtr SetupDiGetClassDevsW(IntPtr classGuid, string enumerator, IntPtr hwndParent, uint flags);
    [DllImport("setupapi.dll", SetLastError = true)]
    static extern bool SetupDiEnumDeviceInfo(IntPtr deviceInfoSet, uint memberIndex, ref SP_DEVINFO_DATA deviceInfoData);
    [DllImport("setupapi.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    static extern bool SetupDiGetDeviceInstanceIdW(IntPtr deviceInfoSet, ref SP_DEVINFO_DATA deviceInfoData, StringBuilder deviceInstanceId, int deviceInstanceIdSize, out uint requiredSize);
    [DllImport("setupapi.dll", SetLastError = true)]
    static extern bool SetupDiGetDevicePropertyW(IntPtr deviceInfoSet, ref SP_DEVINFO_DATA deviceInfoData, ref DEVPROPKEY propertyKey, out uint propertyType, byte[] propertyBuffer, uint propertyBufferSize, out uint requiredSize, uint flags);
    [DllImport("setupapi.dll", SetLastError = true)]
    static extern bool SetupDiDestroyDeviceInfoList(IntPtr deviceInfoSet);

    static int ReadNodeBattery(IntPtr set, SP_DEVINFO_DATA info)
    {
        DEVPROPKEY key = new DEVPROPKEY();
        key.fmtid = BatteryFmtid;
        key.pid = 2; // Windows HFP battery level property
        byte[] buf = new byte[16];
        uint type, required;
        if (!SetupDiGetDevicePropertyW(set, ref info, ref key, out type, buf, (uint)buf.Length, out required, 0)) return -1;
        if (type == 7 && required >= 4) return BitConverter.ToInt32(buf, 0);
        if (type == 5 && required >= 2) return BitConverter.ToUInt16(buf, 0);
        if (type == 3 && required >= 1) return buf[0];
        return -1;
    }

    static string ReadConfiguredAddress()
    {
        try
        {
            using (RegistryKey key = Registry.CurrentUser.OpenSubKey("Software\\PeripheralBattery"))
            {
                if (key == null) return "";
                object value = key.GetValue("HeadsetAddress");
                if (value == null) return "";
                return value.ToString().Trim().Replace(":", "").Replace("-", "");
            }
        }
        catch { return ""; }
    }

    static string ReadFriendlyName(IntPtr set, SP_DEVINFO_DATA info)
    {
        DEVPROPKEY key = new DEVPROPKEY();
        key.fmtid = FriendlyNameFmtid;
        key.pid = 14; // DEVPKEY_Device_FriendlyName
        byte[] buf = new byte[512];
        uint type, required;
        if (!SetupDiGetDevicePropertyW(set, ref info, ref key, out type, buf, (uint)buf.Length, out required, 0)) return "";
        if (type != 18 || required < 2) return "";
        int len = (int)Math.Min((uint)buf.Length, required);
        return Encoding.Unicode.GetString(buf, 0, len).TrimEnd('\0');
    }

    public static Reading Query()
    {
        Reading result = new Reading();
        string configuredAddress = ReadConfiguredAddress();
        IntPtr set = SetupDiGetClassDevsW(IntPtr.Zero, "BTHENUM", IntPtr.Zero, 0x6); // PRESENT | ALLCLASSES
        if (set == new IntPtr(-1)) { result.Error = "setupapi " + Marshal.GetLastWin32Error(); return result; }
        bool nodeFound = false;
        try
        {
            SP_DEVINFO_DATA info = new SP_DEVINFO_DATA();
            info.cbSize = (uint)Marshal.SizeOf(typeof(SP_DEVINFO_DATA));
            for (uint i = 0; SetupDiEnumDeviceInfo(set, i, ref info); i++)
            {
                StringBuilder id = new StringBuilder(1024);
                uint need;
                if (!SetupDiGetDeviceInstanceIdW(set, ref info, id, id.Capacity, out need)) continue;
                string instanceId = id.ToString();
                bool hfpNode = instanceId.IndexOf("0000111e", StringComparison.OrdinalIgnoreCase) >= 0;
                string friendlyName = ReadFriendlyName(set, info);
                bool edifier = friendlyName.IndexOf("EDIFIER", StringComparison.OrdinalIgnoreCase) >= 0
                    || friendlyName.IndexOf("W860NB", StringComparison.OrdinalIgnoreCase) >= 0;
                bool match = configuredAddress.Length > 0
                    ? instanceId.IndexOf(configuredAddress, StringComparison.OrdinalIgnoreCase) >= 0
                    : (hfpNode || edifier);
                if (!match) continue;
                int pct = ReadNodeBattery(set, info);
                if (pct >= 0 && pct <= 100)
                {
                    result.Present = true;
                    result.Ok = true;
                    result.Percent = pct;
                    return result;
                }
                if (configuredAddress.Length > 0 || edifier) nodeFound = true;
            }
            if (nodeFound)
            {
                result.Present = true;
                result.Error = "no battery property";
            }
            else
            {
                result.Present = false;
                result.Error = "not connected";
            }
            return result;
        }
        finally
        {
            SetupDiDestroyDeviceInfoList(set);
        }
    }
}

class DeviceState
{
    public string Name;
    public string Link;
    public int Battery = -1;
    public bool Present;
    public bool Online;
    public bool Charging;
    public bool Full;
    public bool Stale;
    public string Status = "";
    public int VoltageMv;
    public DateTime Updated;
    public int Failures;
}

class UiSnapshot
{
    public DeviceState Keyboard = new DeviceState();
    public DeviceState Mouse = new DeviceState();
    public DeviceState Headset = new DeviceState();
    public DateTime LastRefresh;
    public int IntervalSeconds = 15;
    public bool AutoStart;
}

class StatusForm : Form
{
    const float PanelZoom = 0.65f;
    readonly Func<UiSnapshot> getSnapshot;
    readonly float dpiScale;
    readonly float scale;
    readonly Font fontTitle, fontName, fontSub, fontPct, fontSmall, fontRefresh, fontLabel, fontSegBold, fontSeg;
    RectangleF refreshRect;
    RectangleF autoStartRect;
    readonly RectangleF[] intervalRects = new RectangleF[4];
    internal static readonly int[] IntervalValues = new int[] { 15, 60, 180, 300 };
    internal static readonly string[] IntervalLabels = new string[] { "15秒", "1分", "3分", "5分" };
    static readonly Color BgColor = Color.FromArgb(245, 245, 247);
    static readonly Color CardColor = Color.White;
    static readonly Color CardBorder = Color.FromArgb(226, 226, 231);
    static readonly Color TextPrimary = Color.FromArgb(29, 29, 31);
    static readonly Color TextSecondary = Color.FromArgb(110, 110, 115);
    static readonly Color TextTertiary = Color.FromArgb(142, 142, 147);
    static readonly Color Accent = Color.FromArgb(10, 132, 255);
    static readonly Color Success = Color.FromArgb(36, 138, 61);
    static readonly Color Warning = Color.FromArgb(178, 80, 0);
    static readonly Color Danger = Color.FromArgb(215, 0, 21);

    public StatusForm(Func<UiSnapshot> getSnapshot)
    {
        this.getSnapshot = getSnapshot;
        Text = "外设电量";
        try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }
        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        TopMost = true;
        StartPosition = FormStartPosition.Manual;
        AutoScaleMode = AutoScaleMode.None;
        DoubleBuffered = true;
        KeyPreview = true;
        BackColor = BgColor;

        using (Graphics g = Graphics.FromHwnd(IntPtr.Zero)) dpiScale = Math.Max(1f, g.DpiX / 96f);
        scale = dpiScale * PanelZoom;
        fontTitle = new Font("Microsoft YaHei UI", 8.4f, FontStyle.Bold);
        fontName = new Font("Microsoft YaHei UI", 7.2f, FontStyle.Bold);
        fontSub = new Font("Microsoft YaHei UI", 5.4f, FontStyle.Regular);
        fontPct = new Font("Segoe UI", 12f, FontStyle.Bold);
        fontSmall = new Font("Microsoft YaHei UI", 5.2f, FontStyle.Regular);
        fontRefresh = new Font("Microsoft YaHei UI", 5.8f, FontStyle.Regular);
        fontLabel = new Font("Microsoft YaHei UI", 6.6f, FontStyle.Regular);
        fontSegBold = new Font("Microsoft YaHei UI", 5.6f, FontStyle.Bold);
        fontSeg = new Font("Microsoft YaHei UI", 5.6f, FontStyle.Regular);

        int w = (int)Math.Ceiling(340 * scale);
        int h = (int)Math.Ceiling(314 * scale);
        ClientSize = new Size(w, h);
        UpdateRoundedRegion();
        Deactivate += delegate { Hide(); };
        KeyDown += delegate(object sender, KeyEventArgs e) { if (e.KeyCode == Keys.Escape) Hide(); };
        MouseClick += delegate(object sender, MouseEventArgs e)
        {
            if (e.Button != MouseButtons.Left) return;
            if (refreshRect.Contains(e.Location)) { OnRefreshClicked(); return; }
            for (int i = 0; i < intervalRects.Length; i++)
            {
                if (intervalRects[i].Contains(e.Location)) { OnIntervalClicked(IntervalValues[i]); return; }
            }
            if (autoStartRect.Contains(e.Location)) OnAutoStartClicked();
        };
        MouseMove += delegate(object sender, MouseEventArgs e)
        {
            bool hand = refreshRect.Contains(e.Location) || autoStartRect.Contains(e.Location);
            if (!hand)
            {
                for (int i = 0; i < intervalRects.Length; i++)
                {
                    if (intervalRects[i].Contains(e.Location)) { hand = true; break; }
                }
            }
            Cursor = hand ? Cursors.Hand : Cursors.Default;
        };
        Paint += OnPaintPanel;
    }

    public event Action RefreshClicked;
    public event Action<int> IntervalClicked;
    public event Action AutoStartClicked;

    void OnRefreshClicked()
    {
        Action h = RefreshClicked;
        if (h != null) h();
    }

    void OnIntervalClicked(int seconds)
    {
        Action<int> h = IntervalClicked;
        if (h != null) h(seconds);
    }

    void OnAutoStartClicked()
    {
        Action h = AutoStartClicked;
        if (h != null) h();
    }

    void UpdateRoundedRegion()
    {
        using (GraphicsPath p = RoundedRect(new RectangleF(0, 0, ClientSize.Width, ClientSize.Height), 12 * scale))
        {
            Region old = Region;
            Region = new Region(p);
            if (old != null) old.Dispose();
        }
    }

    protected override void OnResize(EventArgs e)
    {
        base.OnResize(e);
        UpdateRoundedRegion();
    }

    public void ShowPanel()
    {
        Screen scr = Screen.FromPoint(Cursor.Position);
        Rectangle wa = scr.WorkingArea;
        int x = wa.Right - Width - (int)(12 * scale);
        int y = wa.Bottom - Height - (int)(12 * scale);
        if (x < wa.Left) x = wa.Left;
        if (y < wa.Top) y = wa.Top;
        Location = new Point(x, y);
        Show();
        Activate();
        Invalidate();
    }

    internal static GraphicsPath RoundedRect(RectangleF r, float radius)
    {
        GraphicsPath path = new GraphicsPath();
        float d = radius * 2;
        path.AddArc(r.X, r.Y, d, d, 180, 90);
        path.AddArc(r.Right - d, r.Y, d, d, 270, 90);
        path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
        path.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
        path.CloseFigure();
        return path;
    }

    void OnPaintPanel(object sender, PaintEventArgs e)
    {
        Graphics g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
        UiSnapshot snap = getSnapshot();
        float s = scale;
        float w = ClientSize.Width;
        float h = ClientSize.Height;

        using (SolidBrush bg = new SolidBrush(BgColor))
            g.FillRectangle(bg, 0, 0, w, h);

        using (SolidBrush titleBrush = new SolidBrush(TextPrimary))
            g.DrawString("外设电量", fontTitle, titleBrush, 18 * s, 9 * s);

        string refreshText = "⟳ 刷新";
        SizeF refreshSize = g.MeasureString(refreshText, fontRefresh);
        refreshRect = new RectangleF(w - refreshSize.Width - 26 * s, 9 * s, refreshSize.Width + 8 * s, 20 * s);
        using (StringFormat sf = new StringFormat())
        {
            sf.Alignment = StringAlignment.Center;
            sf.LineAlignment = StringAlignment.Center;
            using (SolidBrush refreshBrush = new SolidBrush(Accent))
                g.DrawString(refreshText, fontRefresh, refreshBrush, refreshRect, sf);
        }

        DrawDeviceRow(g, 18 * s, 38 * s, w - 36 * s, 48 * s, snap.Keyboard);
        DrawDeviceRow(g, 18 * s, 92 * s, w - 36 * s, 48 * s, snap.Mouse);
        DrawDeviceRow(g, 18 * s, 146 * s, w - 36 * s, 48 * s, snap.Headset);

        DrawSettings(g, snap);

        string footer = "右键托盘可退出";
        if (snap.LastRefresh > DateTime.MinValue)
            footer = "更新于 " + snap.LastRefresh.ToLocalTime().ToString("HH:mm:ss") + " · " + footer;
        using (SolidBrush foot = new SolidBrush(TextTertiary))
            g.DrawString(footer, fontSmall, foot, 18 * s, 294 * s);

        using (GraphicsPath border = RoundedRect(new RectangleF(0.5f, 0.5f, w - 1f, h - 1f), 12 * s))
        using (Pen pen = new Pen(Color.FromArgb(214, 214, 220), 1f))
            g.DrawPath(pen, border);
    }

    void DrawCard(Graphics g, RectangleF r, float radius)
    {
        float s = scale;
        using (GraphicsPath shadowPath = RoundedRect(new RectangleF(r.X, r.Y + 1.2f * s, r.Width, r.Height), radius))
        using (SolidBrush shadow = new SolidBrush(Color.FromArgb(10, 0, 0, 0)))
            g.FillPath(shadow, shadowPath);
        using (GraphicsPath path = RoundedRect(r, radius))
        using (SolidBrush fill = new SolidBrush(CardColor))
            g.FillPath(fill, path);
        using (GraphicsPath edge = RoundedRect(r, radius))
        using (Pen pen = new Pen(CardBorder, 1f))
            g.DrawPath(pen, edge);
    }

    void DrawSettings(Graphics g, UiSnapshot snap)
    {
        float s = scale;
        float w = ClientSize.Width;
        RectangleF card = new RectangleF(18 * s, 202 * s, w - 36 * s, 84 * s);
        DrawCard(g, card, 12 * s);

        float padX = 32 * s;
        float trackY = 210 * s;
        float trackH = 26 * s;
        float segW = 40 * s;
        float gap = 2 * s;
        float segPad = 2 * s;
        float totalW = segW * 4 + gap * 3 + segPad * 2;
        float trackX = w - padX - totalW;
        RectangleF segTrack = new RectangleF(trackX, trackY, totalW, trackH);
        using (GraphicsPath path = RoundedRect(segTrack, 8 * s))
        using (SolidBrush fill = new SolidBrush(Color.FromArgb(231, 231, 236)))
            g.FillPath(fill, path);

        using (StringFormat sfCenter = new StringFormat())
        {
            sfCenter.Alignment = StringAlignment.Near;
            sfCenter.LineAlignment = StringAlignment.Center;
            using (SolidBrush labelBrush = new SolidBrush(TextPrimary))
                g.DrawString("自动刷新", fontLabel, labelBrush, new RectangleF(padX, trackY, trackX - padX - 6 * s, trackH), sfCenter);

            sfCenter.Alignment = StringAlignment.Center;
            for (int i = 0; i < 4; i++)
            {
                RectangleF r = new RectangleF(trackX + segPad + i * (segW + gap), trackY + segPad, segW, trackH - segPad * 2);
                intervalRects[i] = r;
                bool selected = snap.IntervalSeconds == IntervalValues[i];
                if (selected)
                {
                    using (GraphicsPath shadowPath = RoundedRect(new RectangleF(r.X, r.Y + 1f * s, r.Width, r.Height), 6.5f * s))
                    using (SolidBrush shadow = new SolidBrush(Color.FromArgb(18, 0, 0, 0)))
                        g.FillPath(shadow, shadowPath);
                    using (GraphicsPath pill = RoundedRect(r, 6.5f * s))
                    using (SolidBrush fill = new SolidBrush(CardColor))
                        g.FillPath(fill, pill);
                    using (GraphicsPath edge = RoundedRect(r, 6.5f * s))
                    using (Pen pen = new Pen(Color.FromArgb(216, 216, 222), 1f))
                        g.DrawPath(pen, edge);
                }
                using (SolidBrush text = new SolidBrush(selected ? TextPrimary : TextSecondary))
                    g.DrawString(IntervalLabels[i], selected ? fontSegBold : fontSeg, text, r, sfCenter);
            }
        }

        float switchH = 22 * s;
        float switchW = 38 * s;
        float switchX = w - padX - switchW;
        float switchY = 246 * s;
        autoStartRect = new RectangleF(switchX - 62 * s, switchY - 4 * s, switchW + 62 * s, switchH + 8 * s);

        using (StringFormat sfLeft = new StringFormat())
        {
            sfLeft.Alignment = StringAlignment.Near;
            sfLeft.LineAlignment = StringAlignment.Center;
            using (SolidBrush labelBrush = new SolidBrush(TextPrimary))
                g.DrawString("开机自启动", fontLabel, labelBrush, new RectangleF(padX, switchY, switchX - padX - 6 * s, switchH), sfLeft);
        }
        using (StringFormat sfRight = new StringFormat())
        {
            sfRight.Alignment = StringAlignment.Far;
            sfRight.LineAlignment = StringAlignment.Center;
            using (SolidBrush stateBrush = new SolidBrush(snap.AutoStart ? Accent : TextTertiary))
                g.DrawString(snap.AutoStart ? "已开启" : "已关闭", fontSeg, stateBrush, new RectangleF(switchX - 60 * s, switchY, 54 * s, switchH), sfRight);
        }
        using (GraphicsPath path = RoundedRect(new RectangleF(switchX, switchY, switchW, switchH), switchH / 2f))
        using (SolidBrush fill = new SolidBrush(snap.AutoStart ? Accent : Color.FromArgb(229, 229, 234)))
            g.FillPath(fill, path);
        float knobSize = switchH - 4 * s;
        float knobX = snap.AutoStart ? switchX + switchW - 2 * s - knobSize : switchX + 2 * s;
        using (SolidBrush knob = new SolidBrush(Color.White))
            g.FillEllipse(knob, knobX, switchY + 2 * s, knobSize, knobSize);
        using (Pen knobEdge = new Pen(Color.FromArgb(210, 210, 216), 1f))
            g.DrawEllipse(knobEdge, knobX, switchY + 2 * s, knobSize, knobSize);
    }

    void DrawDeviceRow(Graphics g, float x, float y, float w, float h, DeviceState d)
    {
        float s = scale;
        DrawCard(g, new RectangleF(x, y, w, h), 12 * s);

        using (SolidBrush nameBrush = new SolidBrush(TextPrimary))
            g.DrawString(d.Name, fontName, nameBrush, x + 14 * s, y + 6 * s);

        string sub;
        if (!d.Present)
        {
            if (d.Name.StartsWith("EDIFIER")) sub = "蓝牙未连接 · 有线不读电量";
            else sub = d.Link + " · 未连接";
        }
        else if (d.Online) sub = d.Link + " · 已连接" + (d.Full ? " · 已充满" : (d.Charging ? " · 充电中" : ""));
        else if (d.Stale) sub = d.Link + " · 上次读数";
        else sub = d.Link + " · 读取失败";

        using (SolidBrush subBrush = new SolidBrush(TextSecondary))
            g.DrawString(sub, fontSub, subBrush, x + 14 * s, y + 26 * s);

        string pctText = d.Battery >= 0 ? d.Battery + "%" : "--";
        Color pctColor = d.Battery < 0 ? TextTertiary
            : (d.Battery >= 50 ? Success
            : (d.Battery >= 20 ? Warning : Danger));
        if (d.Stale) pctColor = TextTertiary;
        using (SolidBrush pctBrush = new SolidBrush(pctColor))
        {
            SizeF size = g.MeasureString(pctText, fontPct);
            g.DrawString(pctText, fontPct, pctBrush, x + w - size.Width - 13 * s, y + (h - size.Height) / 2f - 1 * s);
        }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            fontTitle.Dispose(); fontName.Dispose(); fontSub.Dispose();
            fontPct.Dispose(); fontSmall.Dispose(); fontRefresh.Dispose();
            fontLabel.Dispose(); fontSegBold.Dispose(); fontSeg.Dispose();
        }
        base.Dispose(disposing);
    }
}

class BatteryContext : ApplicationContext
{
    readonly object gate = new object();
    UiSnapshot snapshot = new UiSnapshot();
    readonly NotifyIcon notifyIcon;
    readonly StatusForm panel;
    readonly ContextMenuStrip menu;
    readonly ToolStripMenuItem autoStartItem;
    readonly ToolStripMenuItem[] intervalMenuItems = new ToolStripMenuItem[4];
    readonly AutoResetEvent wakeEvent = new AutoResetEvent(false);
    readonly ManualResetEvent stopEvent = new ManualResetEvent(false);
    readonly Thread worker;
    bool exiting;

    public BatteryContext()
    {
        snapshot.Keyboard.Name = "ATK V75X 键盘";
        snapshot.Keyboard.Link = "2.4G 接收器";
        snapshot.Mouse.Name = "MAD 8K 鼠标";
        snapshot.Mouse.Link = "2.4G 接收器";
        snapshot.Headset.Name = "EDIFIER W860NB Pro";
        snapshot.Headset.Link = "蓝牙";
        snapshot.LastRefresh = DateTime.MinValue;
        snapshot.IntervalSeconds = LoadRefreshSeconds();

        panel = new StatusForm(GetSnapshot);
        panel.RefreshClicked += delegate { wakeEvent.Set(); };
        panel.IntervalClicked += delegate(int seconds) { SetRefreshInterval(seconds); };
        panel.AutoStartClicked += delegate { ToggleAutoStart(); };

        menu = new ContextMenuStrip();
        ToolStripMenuItem showItem = new ToolStripMenuItem("显示面板");
        showItem.Click += delegate { panel.ShowPanel(); };
        ToolStripMenuItem refreshItem = new ToolStripMenuItem("立即刷新");
        refreshItem.Click += delegate { wakeEvent.Set(); };
        ToolStripMenuItem intervalMenu = new ToolStripMenuItem("自动刷新");
        for (int i = 0; i < StatusForm.IntervalValues.Length; i++)
        {
            int seconds = StatusForm.IntervalValues[i];
            ToolStripMenuItem item = new ToolStripMenuItem(StatusForm.IntervalLabels[i]);
            item.Click += delegate { SetRefreshInterval(seconds); };
            intervalMenuItems[i] = item;
            intervalMenu.DropDownItems.Add(item);
        }
        autoStartItem = new ToolStripMenuItem("开机自启动");
        autoStartItem.Click += delegate { ToggleAutoStart(); };
        ToolStripMenuItem exitItem = new ToolStripMenuItem("退出");
        exitItem.Click += delegate { ExitApp(); };
        menu.Items.Add(showItem);
        menu.Items.Add(refreshItem);
        menu.Items.Add(intervalMenu);
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add(autoStartItem);
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add(exitItem);
        menu.Opening += delegate
        {
            autoStartItem.Checked = IsAutoStartEnabled();
            for (int i = 0; i < intervalMenuItems.Length; i++)
                intervalMenuItems[i].Checked = snapshot.IntervalSeconds == StatusForm.IntervalValues[i];
        };

        notifyIcon = new NotifyIcon();
        notifyIcon.ContextMenuStrip = menu;
        notifyIcon.MouseClick += delegate(object sender, MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left)
            {
                if (panel.Visible) panel.Hide();
                else panel.ShowPanel();
            }
        };
        notifyIcon.Icon = MakeTrayIcon(null);
        notifyIcon.Text = "外设电量";
        notifyIcon.Visible = true;

        worker = new Thread(PollLoop);
        worker.IsBackground = true;
        worker.Start();

        // 启动后只驻留系统托盘，不显示任何窗口；左键点击托盘图标才展开面板。
    }

    UiSnapshot GetSnapshot()
    {
        lock (gate)
        {
            UiSnapshot copy = new UiSnapshot();
            copy.Keyboard = Clone(snapshot.Keyboard);
            copy.Mouse = Clone(snapshot.Mouse);
            copy.Headset = Clone(snapshot.Headset);
            copy.LastRefresh = snapshot.LastRefresh;
            copy.IntervalSeconds = snapshot.IntervalSeconds;
            copy.AutoStart = IsAutoStartEnabled();
            return copy;
        }
    }

    static DeviceState Clone(DeviceState s)
    {
        DeviceState c = new DeviceState();
        c.Name = s.Name; c.Link = s.Link; c.Battery = s.Battery; c.Present = s.Present;
        c.Online = s.Online; c.Charging = s.Charging; c.Full = s.Full; c.Stale = s.Stale;
        c.Status = s.Status; c.VoltageMv = s.VoltageMv; c.Updated = s.Updated; c.Failures = s.Failures;
        return c;
    }

    void PollLoop()
    {
        DateTime lastHeadsetAttempt = DateTime.MinValue;
        while (!stopEvent.WaitOne(0))
        {
            List<HidInfo> all = null;
            try { all = HidBatteryReader.Enumerate(); } catch { }

            Reading kb = all != null ? HidBatteryReader.QueryKeyboard(all) : new Reading();
            Reading mouse = all != null ? HidBatteryReader.QueryMouse(all) : new Reading();

            Reading headset = null;
            bool headsetWasOnline;
            lock (gate) headsetWasOnline = snapshot.Headset.Online;
            bool tryHeadset = headsetWasOnline || (DateTime.UtcNow - lastHeadsetAttempt).TotalSeconds >= 20;
            if (tryHeadset)
            {
                lastHeadsetAttempt = DateTime.UtcNow;
                try { headset = HeadsetBatteryReader.Query(); }
                catch (Exception ex) { headset = new Reading(); headset.Error = ex.Message; }
            }

            DateTime now = DateTime.UtcNow;
            lock (gate)
            {
                if (kb.Present) snapshot.Keyboard.Link = kb.Wired ? "USB 有线" : "2.4G 接收器";
                if (mouse.Present) snapshot.Mouse.Link = mouse.Wired ? "USB 有线" : "2.4G 接收器";
                Apply(snapshot.Keyboard, kb, now);
                Apply(snapshot.Mouse, mouse, now);
                if (headset != null) ApplyHeadset(snapshot.Headset, headset, now);
                snapshot.LastRefresh = now;
            }

            try
            {
                if (!panel.IsDisposed && panel.IsHandleCreated)
                {
                    panel.BeginInvoke(new Action(UpdateUi));
                }
                else
                {
                    UpdateUi();
                }
            }
            catch { }

            int waitMs;
            lock (gate) waitMs = snapshot.IntervalSeconds * 1000;
            WaitHandle.WaitAny(new WaitHandle[] { wakeEvent, stopEvent }, waitMs);
        }
    }

    static void Apply(DeviceState d, Reading r, DateTime now)
    {
        if (r.Ok)
        {
            d.Present = true;
            d.Online = true;
            d.Battery = r.Percent;
            d.Charging = r.Charging;
            d.Full = r.Full;
            d.Stale = false;
            d.Status = "";
            d.Updated = now;
            d.Failures = 0;
            d.VoltageMv = r.VoltageMv;
            return;
        }
        if (!r.Present)
        {
            d.Present = false;
            d.Online = false;
            d.Stale = false;
            d.Battery = -1;
            d.Charging = false;
            d.Full = false;
            d.Status = "未连接";
            d.Failures = 0;
            return;
        }
        d.Failures++;
        if (d.Failures == 1 && d.Battery >= 0)
        {
            d.Stale = true;
            d.Online = false;
            d.Status = "上次读数";
        }
        else
        {
            d.Online = false;
            d.Stale = false;
            d.Battery = -1;
            d.Charging = false;
            d.Full = false;
            d.Status = "读取失败";
        }
    }

    void ApplyHeadset(DeviceState d, Reading r, DateTime now)
    {
        if (r.Ok)
        {
            d.Present = true;
            d.Online = true;
            d.Battery = r.Percent;
            d.Charging = r.Charging;
            d.Full = r.Full;
            d.Stale = false;
            d.Status = "";
            d.Updated = now;
            d.Failures = 0;
            return;
        }
        // RFCOMM 连不上时多为耳机未开机/未连接蓝牙；保留已显示的上次读数一次，避免闪烁
        if (d.Battery >= 0 && d.Failures == 0 && r.Present)
        {
            d.Failures = 1;
            d.Stale = true;
            d.Online = false;
            d.Status = "上次读数";
            return;
        }
        d.Present = false;
        d.Online = false;
        d.Stale = false;
        d.Battery = -1;
        d.Charging = false;
        d.Full = false;
        d.Status = "未连接";
        d.Failures = 0;
    }

    void UpdateUi()
    {
        UiSnapshot s = GetSnapshot();
        List<int> values = new List<int>();
        if (s.Keyboard.Battery >= 0) values.Add(s.Keyboard.Battery);
        if (s.Mouse.Battery >= 0) values.Add(s.Mouse.Battery);
        if (s.Headset.Battery >= 0) values.Add(s.Headset.Battery);
        int? min = null;
        if (values.Count > 0) { min = values[0]; for (int i = 1; i < values.Count; i++) if (values[i] < min.Value) min = values[i]; }

        Icon oldIcon = notifyIcon.Icon;
        notifyIcon.Icon = MakeTrayIcon(min);
        if (oldIcon != null) oldIcon.Dispose();

        string text = string.Format("键盘 {0}  鼠标 {1}  耳机 {2}",
            Fmt(s.Keyboard), Fmt(s.Mouse), Fmt(s.Headset));
        if (text.Length > 63) text = text.Substring(0, 63);
        notifyIcon.Text = text;
        if (panel.Visible) panel.Invalidate();
    }

    static string Fmt(DeviceState d)
    {
        if (d.Battery >= 0) return d.Battery + "%";
        return "--";
    }

    static Icon MakeTrayIcon(int? percent)
    {
        int size = 32;
        using (Bitmap bmp = new Bitmap(size, size))
        {
            using (Graphics g = Graphics.FromImage(bmp))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
                g.Clear(Color.Transparent);
                Color bg;
                if (!percent.HasValue) bg = Color.FromArgb(100, 116, 139);
                else if (percent.Value >= 50) bg = Color.FromArgb(22, 163, 74);
                else if (percent.Value >= 20) bg = Color.FromArgb(217, 119, 6);
                else bg = Color.FromArgb(220, 38, 38);
                using (GraphicsPath path = StatusForm.RoundedRect(new RectangleF(1, 1, size - 2, size - 2), 7))
                using (SolidBrush b = new SolidBrush(bg))
                    g.FillPath(b, path);
                string txt = percent.HasValue ? percent.Value.ToString() : "--";
                using (Font f = new Font("Segoe UI", txt.Length > 2 ? 11f : 13f, FontStyle.Bold, GraphicsUnit.Pixel))
                using (SolidBrush tb = new SolidBrush(Color.White))
                using (StringFormat sf = new StringFormat())
                {
                    sf.Alignment = StringAlignment.Center;
                    sf.LineAlignment = StringAlignment.Center;
                    g.DrawString(txt, f, tb, new RectangleF(0, -1, size, size), sf);
                }
            }
            IntPtr hIcon = bmp.GetHicon();
            try
            {
                using (Icon tmp = Icon.FromHandle(hIcon))
                    return (Icon)tmp.Clone();
            }
            finally
            {
                NativeMethods.DestroyIcon(hIcon);
            }
        }
    }

    static string RunKeyPath = "Software\\Microsoft\\Windows\\CurrentVersion\\Run";
    static string RunValueName = "PeripheralBattery";
    static string SettingsKeyPath = "Software\\PeripheralBattery";

    static bool IsValidInterval(int seconds)
    {
        for (int i = 0; i < StatusForm.IntervalValues.Length; i++)
            if (StatusForm.IntervalValues[i] == seconds) return true;
        return false;
    }

    static int LoadRefreshSeconds()
    {
        try
        {
            using (RegistryKey k = Registry.CurrentUser.OpenSubKey(SettingsKeyPath, false))
            {
                if (k != null)
                {
                    object v = k.GetValue("RefreshSeconds");
                    if (v is int && IsValidInterval((int)v)) return (int)v;
                }
            }
        }
        catch { }
        return 15;
    }

    void SetRefreshInterval(int seconds)
    {
        if (!IsValidInterval(seconds)) return;
        lock (gate) snapshot.IntervalSeconds = seconds;
        try
        {
            using (RegistryKey k = Registry.CurrentUser.CreateSubKey(SettingsKeyPath))
            {
                if (k != null) k.SetValue("RefreshSeconds", seconds, RegistryValueKind.DWord);
            }
        }
        catch { }
        wakeEvent.Set();
    }

    static bool IsAutoStartEnabled()
    {
        try
        {
            using (RegistryKey k = Registry.CurrentUser.OpenSubKey(RunKeyPath, false))
            {
                if (k == null) return false;
                return k.GetValue(RunValueName) != null;
            }
        }
        catch { return false; }
    }

    void ToggleAutoStart()
    {
        try
        {
            using (RegistryKey k = Registry.CurrentUser.CreateSubKey(RunKeyPath))
            {
                if (IsAutoStartEnabled())
                {
                    k.DeleteValue(RunValueName, false);
                    autoStartItem.Checked = false;
                }
                else
                {
                    k.SetValue(RunValueName, "\"" + Application.ExecutablePath + "\"");
                    autoStartItem.Checked = true;
                }
            }
            if (!panel.IsDisposed) panel.Invalidate();
        }
        catch { }
    }

    void ExitApp()
    {
        if (exiting) return;
        exiting = true;
        stopEvent.Set();
        wakeEvent.Set();
        notifyIcon.Visible = false;
        notifyIcon.Dispose();
        panel.Dispose();
        menu.Dispose();
        ExitThread();
    }
}

static class Program
{
    [STAThread]
    static void Main()
    {
        string[] args = Environment.GetCommandLineArgs();
        if (args.Length >= 2 && args[1] == "--dump")
        {
            string outPath = args.Length >= 3 ? args[2] : Path.Combine(Path.GetTempPath(), "PeripheralBattery.dump.txt");
            StringBuilder sb = new StringBuilder();
            List<HidInfo> all = HidBatteryReader.Enumerate();
            Reading kb = HidBatteryReader.QueryKeyboard(all);
            Reading mouse = HidBatteryReader.QueryMouse(all);
            Reading hs = HeadsetBatteryReader.Query();
            sb.AppendLine("Keyboard present=" + kb.Present + " ok=" + kb.Ok + " pct=" + kb.Percent + " charging=" + kb.Charging + " err=" + kb.Error);
            sb.AppendLine("Mouse present=" + mouse.Present + " ok=" + mouse.Ok + " pct=" + mouse.Percent + " charging=" + mouse.Charging + " mv=" + mouse.VoltageMv + " err=" + mouse.Error);
            sb.AppendLine("Headset present=" + hs.Present + " ok=" + hs.Ok + " pct=" + hs.Percent + " err=" + hs.Error);
            File.WriteAllText(outPath, sb.ToString(), Encoding.UTF8);
            return;
        }

        bool created;
        using (Mutex mutex = new Mutex(true, "Local\\PeripheralBattery.Tray", out created))
        {
            if (!created) return;
            try { NativeMethods.SetProcessDpiAwarenessContext(new IntPtr(-4)); }
            catch { try { NativeMethods.SetProcessDPIAware(); } catch { } }
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new BatteryContext());
        }
    }
}