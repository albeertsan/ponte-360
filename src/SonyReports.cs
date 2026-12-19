using System;

namespace Ponte
{
    // Packet layouts and charging flags cross-checked against the Sony/SIE Linux
    // driver and SDL's Windows-compatible HID readers. No writes or mode switches.
    // https://github.com/torvalds/linux/blob/master/drivers/hid/hid-playstation.c
    // https://github.com/torvalds/linux/blob/master/drivers/hid/hid-ids.h
    // https://github.com/libsdl-org/SDL/blob/main/src/joystick/hidapi/SDL_hidapi_ps4.c
    // https://github.com/libsdl-org/SDL/blob/main/src/joystick/hidapi/SDL_hidapi_ps5.c
    internal static class SonyReports
    {
        internal static string Model(int vid, int pid)
        {
            if (vid != 0x054c) return null;
            switch (pid)
            {
                case 0x05c4:
                case 0x09cc: return "DualShock 4";
                case 0x0ce6: return "DualSense";
                case 0x0df2: return "DualSense Edge";
                default: return null;
            }
        }

        static bool Layout(PadState p)
        {
            // Match InputReader's HID usage ordering. Leave unrelated clones alone.
            string[] a = p.AxisNames;
            return a.Length == 6 && p.Axes.Length == 6 && p.Buttons.Length >= 14 &&
                a[0] == "X" && a[1] == "Y" && a[2] == "Z" && a[3] == "Rx" &&
                a[4] == "Ry" && a[5] == "Rz";
        }

        // Bluetooth transport CRC-32 covers the input transaction type and 74 bytes.
        // Windows may append padding for the longest packet in the collection.
        static bool ValidPacket(byte[] b)
        {
            if (b.Length < 78) return false;
            uint crc = 0xffffffffu;
            for (int i = -1; i < 74; i++)
            {
                crc ^= i < 0 ? 0xa1u : b[i];
                for (int j = 0; j < 8; j++)
                    crc = (crc >> 1) ^ ((crc & 1) != 0 ? 0xedb88320u : 0u);
            }
            uint expected = b[74] | ((uint)b[75] << 8) | ((uint)b[76] << 16) | ((uint)b[77] << 24);
            return ~crc == expected;
        }

        static int? Battery(bool ds4, byte value)
        {
            // Sony controllers report 10% bands. Display their midpoint, as in
            // hid-playstation. Invalid or fault states aren't a reading of 0%.
            int band = value & 15;
            if (ds4)
            {
                if ((value & 0x10) != 0 && band == 11) return 100;
            }
            else
            {
                int charging = value >> 4;
                if (charging == 2) return 100;
                if (charging > 2) return null;
            }
            if (band > 10) return null;
            return Math.Min(100, band * 10 + 5);
        }

        static double Axis(byte value) { return value * 2.0 / 255 - 1; }

        internal static bool TryDecode(PadDevice device, byte[] b, PadState p)
        {
            if (Model(device.Vid, device.Pid) == null || !Layout(p) || b.Length == 0) return false;
            bool ds4 = device.Pid == 0x05c4 || device.Pid == 0x09cc;
            bool extended = ds4 ? b[0] >= 0x11 && b[0] <= 0x19 : b[0] == 0x31;
            bool usb = b[0] == 1 && b.Length == 64;
            bool simple = b[0] == 1 && (b.Length == 10 || b.Length >= 78);
            if (!usb && !simple && !extended) return false; // Other HID reports.
            if (extended && (!ValidPacket(b) || (ds4 && (b[1] & 0x80) == 0)))
            {
                // A malformed packet must never leave a previously pressed key latched.
                p.Ready = false;
                p.BatteryPercent = null;
                p.Hat = -1;
                Array.Clear(p.Buttons, 0, p.Buttons.Length);
                Array.Clear(p.Axes, 0, p.Axes.Length);
                p.Axes[3] = p.Axes[4] = -1;
                return true;
            }
            int start = extended ? (ds4 ? 3 : 2) : 1;
            bool fullSense = !ds4 && !simple;
            int triggers = start + (fullSense ? 4 : 7);
            int keys = start + (fullSense ? 7 : 4);
            p.Axes[0] = Axis(b[start]);
            p.Axes[1] = Axis(b[start + 1]);
            p.Axes[2] = Axis(b[start + 2]);
            p.Axes[5] = Axis(b[start + 3]);
            p.Axes[3] = Axis(b[triggers]);
            p.Axes[4] = Axis(b[triggers + 1]);
            int hat = b[keys] & 15;
            p.Hat = hat < 8 ? hat : -1;
            int mask = (b[keys] >> 4) | (b[keys + 1] << 4) | ((b[keys + 2] & (fullSense ? 7 : 3)) << 12);
            for (int i = 0; i < p.Buttons.Length; i++) p.Buttons[i] = i < 15 && (mask & (1 << i)) != 0;
            p.BatteryPercent = simple ? null : Battery(ds4, b[start + (ds4 ? 29 : 52)]);
            p.Ready = true;
            return true;
        }
    }
}
