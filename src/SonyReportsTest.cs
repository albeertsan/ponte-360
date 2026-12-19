using System;
using Ponte;

// This executable exercises synthetic byte arrays only. It never opens a device.
public static class SonyReportsTest
{
    static int checks;
    static void Verify(bool ok, string name)
    {
        if (!ok) throw new Exception("Failed: " + name);
        checks++;
    }
    static byte[] Packet(int length, params byte[] first)
    {
        byte[] result = new byte[length];
        first.CopyTo(result, 0);
        return result;
    }
    static void CheckLayout(PadState s, bool microphone)
    {
        Verify(s.Ready && s.Hat == 1, "ready and diagonal");
        Verify(s.Axes[0] == -1 && s.Axes[1] == 1 && s.Axes[2] < -.49 && s.Axes[5] > .49, "sticks");
        Verify(s.Axes[3] == -1 && s.Axes[4] == 1, "triggers");
        Verify(!s.Buttons[0] && s.Buttons[1] && s.Buttons[8] && s.Buttons[9] && !s.Buttons[10] &&
            s.Buttons[11] && s.Buttons[12] && s.Buttons[13] && s.Buttons[14] == microphone, "buttons");
    }
    public static void Main()
    {
        var s = new PadState { AxisNames = new[] {"X","Y","Z","Rx","Ry","Rz"}, Axes = new double[6], Buttons = new bool[15] };
        var d = new PadDevice { Vid = 0x054c, Pid = 0x05c4 };
        var usb4 = Packet(64, 1,0,255,64,191,0x21,0xb0,3,0,255);
        usb4[30] = 0x1b;
        Verify(SonyReports.TryDecode(d, usb4, s) && s.BatteryPercent == 100, "DS4 USB");
        CheckLayout(s, false);
        usb4[30] = 0x1e;
        Verify(SonyReports.TryDecode(d, usb4, s) && s.BatteryPercent == null, "DS4 charge error");
        // Known CRC values computed independently using zlib.crc32 on A1 plus bytes 0..73.
        var bt4 = Packet(78, 0x11,0x80,0,0,255,64,191,0x21,0xb0,3,0,255);
        bt4[32] = 6;
        BitConverter.GetBytes(0x51e00f3f).CopyTo(bt4, 74);
        Verify(SonyReports.TryDecode(d, bt4, s) && s.BatteryPercent == 65, "DS4 BT");
        CheckLayout(s, false);
        d.Pid = 0x09cc;
        Array.Resize(ref bt4, 547);
        bt4[0] = 0x19;
        BitConverter.GetBytes(0x065b1ce3).CopyTo(bt4, 74);
        Verify(SonyReports.TryDecode(d, bt4, s) && s.BatteryPercent == 65, "DS4 v2 padded BT");
        CheckLayout(s, false);
        bt4[0] = 0x11;
        bt4[1] = 0;
        BitConverter.GetBytes(0x06e5a6f5).CopyTo(bt4, 74);
        Verify(SonyReports.TryDecode(d, bt4, s) && !s.Ready && s.Hat == -1, "DS4 missing HID flag");
        foreach (int pid in new[] { 0x05c4, 0x09cc, 0x0ce6, 0x0df2 })
        {
            d.Pid = pid;
            foreach (int size in new[] {10, 78})
            {
                var basic = Packet(size, 1,0,255,64,191,0x21,0xb0,0xff,0,255);
                Verify(SonyReports.TryDecode(d, basic, s) && !s.BatteryPercent.HasValue, "simple BT");
                CheckLayout(s, false);
            }
        }
        d.Pid = 0x0ce6;
        var usb5 = Packet(64, 1,0,255,64,191,0,255,0,0x21,0xb0,7);
        usb5[53] = 0x20;
        Verify(SonyReports.TryDecode(d, usb5, s) && s.BatteryPercent == 100, "DualSense USB");
        CheckLayout(s, true);
        usb5[53] = 0xf0;
        Verify(SonyReports.TryDecode(d, usb5, s) && s.BatteryPercent == null, "DualSense fault");
        var bt5 = Packet(78, 0x31,0x21,0,255,64,191,0,255,0,0x21,0xb0,7);
        bt5[54] = 0x17;
        BitConverter.GetBytes(0x495c81e8).CopyTo(bt5, 74);
        Verify(SonyReports.TryDecode(d, bt5, s) && s.BatteryPercent == 75, "DualSense BT");
        CheckLayout(s, true);
        bt5[8] ^= 1;
        Verify(SonyReports.TryDecode(d, bt5, s) && !s.Ready && !s.Buttons[1] && !s.BatteryPercent.HasValue,
            "bad CRC releases previous input");
        Verify(SonyReports.TryDecode(d, new byte[] {0x31}, s) && !s.Ready, "truncated");
        usb5[8] = 8; usb5[9] = usb5[10] = 0;
        Verify(SonyReports.TryDecode(d, usb5, s) && s.Hat == -1 && !s.Buttons[1], "release");
        Verify(!SonyReports.TryDecode(d, new byte[]{0x33}, s), "unrelated report");
        d.Vid = 0x1949;
        Verify(!SonyReports.TryDecode(d, usb5, s), "other vendor");
        d.Vid = 0x054c; d.Pid = 0x0268;
        Verify(!SonyReports.TryDecode(d, usb5, s), "other Sony device");
        d.Pid = 0x0ce6; s.AxisNames[5] = "Accelerator";
        Verify(!SonyReports.TryDecode(d, usb5, s), "other HID layout");
        Verify(InputReader.BatteryLevel(191,0,255)==75 && InputReader.BatteryLevel(4,2,6)==50, "HID proportional");
        Verify(InputReader.BatteryLevel(255,0,100)==null && InputReader.BatteryLevel(-1,0,255)==null, "HID null");
        Verify(InputReader.BatteryLevel(0,0,100)==0 && InputReader.BatteryLevel(100,0,100)==100, "HID endpoints");
        Console.WriteLine("PASS {0} synthetic HID / Sony checks", checks);
    }
}
