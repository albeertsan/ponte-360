using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32.SafeHandles;

namespace Ponte
{
    public sealed class PadDevice
    {
        public string Name, Id;
        public int Vid, Pid;
        public bool IsXbox;
        internal IntPtr RawHandle;
        public override string ToString() { return Name; }
    }

    public sealed class PadState
    {
        public double[] Axes = new double[0];
        public string[] AxisNames = new string[0];
        public bool[] Buttons = new bool[0];
        public int Hat = -1;
        public bool Ready;
        public int? BatteryPercent;
    }

    // Shared, read-only HID access. No keyboard/mouse hook or foreground window needed.
    public sealed class InputReader : IDisposable
    {
        [StructLayout(LayoutKind.Sequential)]
        struct RawDevice { public IntPtr Handle; public uint Type; }

        [StructLayout(LayoutKind.Explicit, Size = 32)]
        struct RawInfo
        {
            [FieldOffset(0)] public uint Size;
            [FieldOffset(8)] public uint Vendor;
            [FieldOffset(12)] public uint Product;
            [FieldOffset(20)] public ushort Page;
            [FieldOffset(22)] public ushort Usage;
        }

        // HIDP_CAPS, and the fields common to HIDP_BUTTON_CAPS/HIDP_VALUE_CAPS.
        [StructLayout(LayoutKind.Explicit, Size = 64)]
        struct Caps
        {
            [FieldOffset(0)] public ushort Usage;
            [FieldOffset(2)] public ushort Page;
            [FieldOffset(4)] public ushort Length;
            [FieldOffset(46)] public ushort Buttons;
            [FieldOffset(48)] public ushort Values;
            [FieldOffset(50)] public ushort Items;
        }

        [StructLayout(LayoutKind.Explicit, Size = 72)]
        struct Field
        {
            [FieldOffset(0)] public ushort Page;
            [FieldOffset(2)] public byte Report;
            [FieldOffset(3)] public byte Alias;
            [FieldOffset(12)] public byte Range;
            [FieldOffset(18)] public ushort Bits;
            [FieldOffset(40)] public int Min;
            [FieldOffset(44)] public int Max;
            [FieldOffset(56)] public ushort Usage;
            [FieldOffset(58)] public ushort Last;
            [FieldOffset(68)] public ushort Index;
            [FieldOffset(70)] public ushort LastIndex;
        }

        [StructLayout(LayoutKind.Sequential)]
        struct Datum { public ushort Index, Reserved; public uint Value; }

        [DllImport("user32.dll", SetLastError = true)]
        static extern uint GetRawInputDeviceList([Out] RawDevice[] list, ref uint length, uint size);
        [DllImport("user32.dll", EntryPoint = "GetRawInputDeviceInfoW", SetLastError = true)]
        static extern uint ReadInfo(IntPtr handle, uint command, ref RawInfo info, ref uint length);
        [DllImport("user32.dll", EntryPoint = "GetRawInputDeviceInfoW", CharSet = CharSet.Unicode, SetLastError = true)]
        static extern uint ReadPath(IntPtr handle, uint command, StringBuilder name, ref uint length);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        static extern SafeFileHandle CreateFile(string path, uint access, uint share, IntPtr security, uint create, uint flags, IntPtr template);
        [DllImport("kernel32.dll", SetLastError = true)]
        static extern bool ReadFile(SafeFileHandle file, IntPtr buffer, uint size, IntPtr received, IntPtr overlapped);
        [DllImport("kernel32.dll", SetLastError = true)]
        static extern bool GetOverlappedResult(SafeFileHandle file, IntPtr overlapped, out uint length, bool wait);
        [DllImport("kernel32.dll")]
        static extern bool CancelIoEx(SafeFileHandle file, IntPtr overlapped);
        [DllImport("hid.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
        static extern byte HidD_GetProductString(SafeFileHandle file, StringBuilder name, uint bytes);
        [DllImport("hid.dll")]
        static extern byte HidD_GetPreparsedData(SafeFileHandle file, out IntPtr data);
        [DllImport("hid.dll")]
        static extern byte HidD_FreePreparsedData(IntPtr data);
        [DllImport("hid.dll")]
        static extern int HidP_GetCaps(IntPtr data, out Caps caps);
        [DllImport("hid.dll")]
        static extern int HidP_GetButtonCaps(int kind, [Out] Field[] fields, ref ushort length, IntPtr data);
        [DllImport("hid.dll")]
        static extern int HidP_GetValueCaps(int kind, [Out] Field[] fields, ref ushort length, IntPtr data);
        [DllImport("hid.dll")]
        static extern int HidP_GetData(int kind, [Out] Datum[] items, ref uint length, IntPtr data, byte[] report, uint size);

        static bool Gamepad(ushort page, ushort usage)
        {
            return page == 1 && (usage == 4 || usage == 5 || usage == 8);
        }

        static bool GetInfo(IntPtr handle, out RawInfo info)
        {
            uint size = 32;
            info = new RawInfo { Size = size };
            return ReadInfo(handle, 0x2000000b, ref info, ref size) != uint.MaxValue && Gamepad(info.Page, info.Usage);
        }

        public static List<PadDevice> ListDevices()
        {
            List<PadDevice> result = new List<PadDevice>();
            uint size = (uint)Marshal.SizeOf(typeof(RawDevice));
            for (int attempt = 0; attempt < 3; attempt++)
            {
                uint count = 0;
                if (GetRawInputDeviceList(null, ref count, size) == uint.MaxValue)
                    throw new Win32Exception();
                if (count == 0) return result;
                RawDevice[] list = new RawDevice[count];
                uint total = GetRawInputDeviceList(list, ref count, size);
                if (total == uint.MaxValue) continue; // Device inserted between calls.
                for (int i = 0; i < total; i++)
                {
                    RawInfo info;
                    IntPtr handle = list[i].Handle;
                    if (list[i].Type != 2 || !GetInfo(handle, out info)) continue;
                    uint length = 0;
                    if (ReadPath(handle, 0x20000007, null, ref length) == uint.MaxValue || length < 2) continue;
                    StringBuilder path = new StringBuilder((int)length);
                    if (ReadPath(handle, 0x20000007, path, ref length) == uint.MaxValue) continue;
                    string id = path.ToString();
                    int vid = (int)info.Vendor, pid = (int)info.Product;
                    string name = "";
                    using (SafeFileHandle f = CreateFile(id, 0, 3, IntPtr.Zero, 3, 0, IntPtr.Zero))
                    {
                        StringBuilder label = new StringBuilder(128);
                        if (!f.IsInvalid && HidD_GetProductString(f, label, 256) != 0) name = label.ToString().Trim();
                    }
                    string generic = name.ToLowerInvariant();
                    if (name.Length == 0 || generic == "gamepad" || generic == "wireless controller" ||
                        generic == "hid-compliant game controller" || generic == "game controller" ||
                        generic == "usb gamepad" || generic == "bluetooth gamepad")
                    {
                        if (vid == 0x1949 && pid == 0x0402) name = "KAP-G7";
                        else name = SonyReports.Model(vid, pid) ?? name;
                    }
                    if (name.Length == 0) name = String.Format("HID {0:X4}:{1:X4}", vid, pid);
                    bool xbox = id.IndexOf("IG_", StringComparison.OrdinalIgnoreCase) >= 0 ||
                        name.IndexOf("Xbox", StringComparison.OrdinalIgnoreCase) >= 0 ||
                        name.IndexOf("XInput", StringComparison.OrdinalIgnoreCase) >= 0 ||
                        (vid == 0x045e && (pid == 0x028e || pid == 0x02d1 || pid == 0x02ff)) ||
                        (vid == 0x28de && pid == 0x11ff);
                    result.Add(new PadDevice { Id = id, Name = name, IsXbox = xbox, Vid = vid, Pid = pid, RawHandle = handle });
                }
                break;
            }
            result.Sort(delegate(PadDevice a, PadDevice b) {
                if (a.IsXbox != b.IsXbox) return a.IsXbox ? 1 : -1;
                int order = String.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase);
                return order == 0 ? String.CompareOrdinal(a.Id, b.Id) : order;
            });
            return result;
        }

        sealed class Control
        {
            public Field Field;
            public int Index, Order, Axis = -1, Button = -1;
            public string Name;
            public bool Battery;
        }

        readonly object gate = new object();
        readonly PadState state = new PadState();
        readonly PadDevice device;
        readonly bool[] reportIds = new bool[256];
        readonly bool[] batteryIds = new bool[256];
        SafeFileHandle file;
        IntPtr data, buffer, overlapped;
        bool pending, disposed;
        int checkedAt;
        Control[] controls;
        Datum[] items;
        byte[] report;

        public InputReader(PadDevice device)
        {
            if (device == null) throw new ArgumentNullException("device");
            this.device = device;
            try
            {
                file = CreateFile(device.Id, 0x80000000, 3, IntPtr.Zero, 3, 0x40000000, IntPtr.Zero);
                if (file.IsInvalid) throw new Win32Exception();
                Caps caps;
                if (HidD_GetPreparsedData(file, out data) == 0 || HidP_GetCaps(data, out caps) < 0 ||
                    !Gamepad(caps.Page, caps.Usage) || caps.Length == 0 || caps.Items == 0)
                    throw new IOException("Não foi possível ler o descritor HID do controle.");
                Describe(caps);
                report = new byte[caps.Length];
                buffer = Marshal.AllocHGlobal(caps.Length);
                // OVERLAPPED, with hEvent = NULL. Exactly one outstanding I/O per handle.
                int size = 3 * IntPtr.Size + 8;
                overlapped = Marshal.AllocHGlobal(size);
                Marshal.Copy(new byte[size], 0, overlapped, size);
                checkedAt = Environment.TickCount;
                BeginRead();
            }
            catch { Dispose(); throw; }
        }

        void Describe(Caps caps)
        {
            Field[] buttons = new Field[caps.Buttons], values = new Field[caps.Values];
            if ((caps.Buttons > 0 && HidP_GetButtonCaps(0, buttons, ref caps.Buttons, data) < 0) ||
                (caps.Values > 0 && HidP_GetValueCaps(0, values, ref caps.Values, data) < 0))
                throw new IOException("Não foi possível identificar os botões ou eixos.");
            controls = new Control[caps.Items];
            items = new Datum[caps.Items];
            int maxButton = 0;
            List<Control> axes = new List<Control>();
            string[] standard = { "X", "Y", "Z", "Rx", "Ry", "Rz", "Slider", "Dial", "Wheel" };
            foreach (Field f in buttons)
            {
                if (f.Page != 9 || f.Alias != 0) continue;
                for (int j = 0; j < Count(f); j++)
                {
                    int usage = f.Usage + j, index = f.Index + j;
                    if (index >= controls.Length || usage < 1 || usage > 256) continue;
                    controls[index] = new Control { Field = f, Index = index, Button = usage - 1 };
                    maxButton = Math.Max(maxButton, usage);
                    reportIds[f.Report] = true;
                }
            }
            foreach (Field f in values)
            {
                if (f.Alias != 0 || f.Max <= f.Min || f.Bits == 0 || f.Bits > 32) continue;
                for (int j = 0; j < Count(f); j++)
                {
                    int usage = f.Usage + j, index = f.Index + j;
                    if (index >= controls.Length) continue;
                    Control c = new Control { Field = f, Index = index, Order = usage };
                    // USB HID Usage Tables 1.5, section 9.2, Battery Strength.
                    // A separate status report must not arm a gamepad waiting for input.
                    if (f.Page == 6 && usage == 0x20)
                    {
                        c.Battery = true;
                        controls[index] = c;
                        batteryIds[f.Report] = true;
                        continue;
                    }
                    if (f.Page == 1 && usage >= 0x30 && usage <= 0x38) c.Name = standard[usage - 0x30];
                    else if (f.Page == 2 && usage == 0xc5) { c.Name = "Brake"; c.Order = 100; }
                    else if (f.Page == 2 && usage == 0xc4) { c.Name = "Accelerator"; c.Order = 101; }
                    else if (f.Page == 2 && usage == 0xbb) { c.Name = "Throttle"; c.Order = 102; }
                    else if (f.Page == 2 && usage == 0xba) { c.Name = "Rudder"; c.Order = 103; }
                    else if (f.Page != 1 || usage != 0x39) continue;
                    if (c.Name != null) axes.Add(c); // The hat is stored separately.
                    controls[index] = c;
                    reportIds[f.Report] = true;
                }
            }
            if (Array.IndexOf(reportIds, true) < 0)
                throw new IOException("Este dispositivo não expõe botões ou eixos de jogo compatíveis.");
            axes.Sort(delegate(Control a, Control b) { return a.Order == b.Order ? a.Index - b.Index : a.Order - b.Order; });
            state.Buttons = new bool[maxButton];
            state.Axes = new double[axes.Count];
            state.AxisNames = new string[axes.Count];
            for (int i = 0; i < axes.Count; i++)
            {
                axes[i].Axis = i;
                state.AxisNames[i] = axes[i].Name;
                if (axes[i].Name == "Brake" || axes[i].Name == "Accelerator") state.Axes[i] = -1;
            }
        }

        static int Count(Field f)
        {
            return f.Range == 0 ? 1 : Math.Min(f.Last - f.Usage, f.LastIndex - f.Index) + 1;
        }

        void Decode(byte[] bytes)
        {
            if (SonyReports.TryDecode(device, bytes, state)) return;
            byte id = bytes[0];
            if (!reportIds[id] && !batteryIds[id]) return;
            uint count = (uint)items.Length;
            if (HidP_GetData(0, items, ref count, data, bytes, (uint)bytes.Length) < 0)
                throw new IOException("Falha na leitura do relatório HID.");
            // HidP_GetData only returns pressed buttons. Preserve controls in other report IDs.
            if (batteryIds[id]) state.BatteryPercent = null;
            foreach (Control c in controls)
                if (c != null && c.Button >= 0 && c.Field.Report == id) state.Buttons[c.Button] = false;
            for (int i = 0; i < count; i++)
            {
                Datum entry = items[i];
                if (entry.Index >= controls.Length) continue;
                Control c = controls[entry.Index];
                if (c == null || c.Field.Report != id) continue;
                if (c.Button >= 0) { state.Buttons[c.Button] = true; continue; }
                Field f = c.Field;
                long raw = entry.Value;
                if (f.Min < 0 && (raw & (1L << (f.Bits - 1))) != 0) raw -= 1L << f.Bits;
                if (c.Battery)
                {
                    state.BatteryPercent = BatteryLevel(raw, f.Min, f.Max);
                }
                else if (c.Axis < 0)
                {
                    int positions = f.Max - f.Min + 1;
                    state.Hat = raw < f.Min || raw > f.Max || positions <= 0 ? -1 :
                        (int)Math.Round((raw - f.Min) * 8.0 / positions) % 8;
                }
                else
                {
                    double normalized = (raw - f.Min) * 2.0 / ((double)f.Max - f.Min) - 1;
                    state.Axes[c.Axis] = Math.Max(-1, Math.Min(1, normalized));
                }
            }
            if (reportIds[id]) state.Ready = true;
        }

        internal static int? BatteryLevel(long raw, int min, int max)
        {
            if (max <= min || raw < min || raw > max) return null;
            return (int)Math.Round((raw - min) * 100.0 / ((double)max - min));
        }

        void BeginRead()
        {
            if (!ReadFile(file, buffer, (uint)report.Length, IntPtr.Zero, overlapped))
            {
                int error = Marshal.GetLastWin32Error();
                if (error != 997) throw new Win32Exception(error); // ERROR_IO_PENDING
            }
            pending = true;
        }

        public PadState Poll()
        {
            lock (gate)
            {
                if (disposed) throw new ObjectDisposedException("InputReader");
                if (device.RawHandle != IntPtr.Zero && unchecked(Environment.TickCount - checkedAt) >= 750)
                {
                    RawInfo info;
                    checkedAt = Environment.TickCount;
                    if (!GetInfo(device.RawHandle, out info) || info.Vendor != device.Vid || info.Product != device.Pid)
                        throw new IOException("Controle desconectado.");
                }
                // Drain queued samples without blocking the UI or waiting for an idle pad.
                for (int i = 0; i < 64; i++)
                {
                    uint length;
                    if (!GetOverlappedResult(file, overlapped, out length, false))
                    {
                        int error = Marshal.GetLastWin32Error();
                        if (error == 996) break; // ERROR_IO_INCOMPLETE
                        throw new Win32Exception(error);
                    }
                    pending = false;
                    if (length != report.Length) throw new IOException("Relatório HID incompleto ou controle desconectado.");
                    Marshal.Copy(buffer, report, 0, report.Length);
                    BeginRead();
                    Decode(report);
                }
                return new PadState {
                    Ready = state.Ready, Hat = state.Hat, BatteryPercent = state.BatteryPercent,
                    AxisNames = (string[])state.AxisNames.Clone(),
                    Buttons = (bool[])state.Buttons.Clone(), Axes = (double[])state.Axes.Clone()
                };
            }
        }

        public void Dispose()
        {
            lock (gate)
            {
                if (disposed) return;
                disposed = true;
                if (pending)
                {
                    uint ignored;
                    CancelIoEx(file, overlapped);
                    GetOverlappedResult(file, overlapped, out ignored, true);
                }
                if (file != null) file.Dispose();
                if (data != IntPtr.Zero) HidD_FreePreparsedData(data);
                if (overlapped != IntPtr.Zero) Marshal.FreeHGlobal(overlapped);
                if (buffer != IntPtr.Zero) Marshal.FreeHGlobal(buffer);
            }
        }
    }
}
