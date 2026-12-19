using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Runtime.InteropServices;

namespace Ponte
{
    // Somente leitura. Os jogadores 1 a 4 correspondem aos índices XInput 0 a 3.
    internal static class NativePad
    {
        [StructLayout(LayoutKind.Sequential)]
        internal struct State
        {
            internal uint Packet;
            internal ushort Buttons;
            internal byte LT, RT;
            internal short LX, LY, RX, RY;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct Battery
        {
            internal byte Type, Level;
        }

        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        [DllImport("xinput1_4.dll", ExactSpelling = true)]
        private static extern uint XInputGetState(uint index, out State state);

        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        [DllImport("xinput1_4.dll", ExactSpelling = true)]
        private static extern uint XInputGetBatteryInformation(uint index, byte deviceType, out Battery battery);

        private static readonly ushort[] ButtonMasks =
        {
            0x1000, 0x2000, 0x4000, 0x8000, // A, B, X, Y
            0x0100, 0x0200, 0x0020, 0x0010, // LB, RB, Back, Start
            0x0040, 0x0080                  // LS, RS
        };

        internal static List<PadDevice> List(int excludeSlot)
        {
            List<PadDevice> pads = new List<PadDevice>();
            try
            {
                for (int slot = 1; slot <= 4; slot++)
                {
                    State state;
                    if (slot == excludeSlot || XInputGetState((uint)(slot - 1), out state) != 0) continue;
                    pads.Add(new PadDevice
                    {
                        Name = "XInput · Jogador " + slot,
                        Id = "xinput:" + slot,
                        Vid = 0, Pid = slot, IsXbox = true
                    });
                }
            }
            // A ausência do XInput não deve impedir a seleção de controles HID.
            catch (DllNotFoundException) { }
            catch (EntryPointNotFoundException) { }
            return pads;
        }

        private static bool Valid(PadDevice d)
        {
            return d != null && d.IsXbox && d.Vid == 0 && d.Pid >= 1 && d.Pid <= 4;
        }

        internal static PadState Poll(PadDevice d)
        {
            if (!Valid(d)) throw new ArgumentException("Jogador XInput inválido.", "d");
            State state;
            uint result = XInputGetState((uint)(d.Pid - 1), out state);
            if (result == 1167) throw new IOException("Controle XInput desconectado.");
            if (result != 0) throw new Win32Exception(unchecked((int)result));
            return Decode(state);
        }

        // Preserva centro e extremos exatos, sem aplicar zona morta ou curva.
        private static double Stick(short value)
        {
            return value / (value < 0 ? 32768.0 : 32767.0);
        }

        private static int Hat(ushort buttons)
        {
            // Direções opostas se anulam. Zero corresponde a cima, em sentido horário.
            int horizontal = ((buttons >> 3) & 1) - ((buttons >> 2) & 1);
            int vertical = ((buttons >> 1) & 1) - (buttons & 1);
            if (vertical < 0) return horizontal < 0 ? 7 : horizontal;
            if (vertical > 0) return 4 - horizontal;
            return horizontal == 0 ? -1 : horizontal > 0 ? 2 : 6;
        }

        internal static PadState Decode(State state)
        {
            // XInput positivo aponta para cima. A entrada bruta do Ponte usa Y para baixo.
            PadState pad = new PadState
            {
                Ready = true,
                AxisNames = new[] { "X", "Y", "Z", "Rz", "Brake", "Accelerator" },
                Axes = new[] { Stick(state.LX), -Stick(state.LY), Stick(state.RX), -Stick(state.RY),
                               state.LT / 127.5 - 1, state.RT / 127.5 - 1 },
                Buttons = new bool[13],
                Hat = Hat(state.Buttons)
            };
            // B11..13 ficam soltos. O XInputGetState não expõe o botão Guia.
            for (int i = 0; i < ButtonMasks.Length; i++)
                pad.Buttons[i] = (state.Buttons & ButtonMasks[i]) != 0;
            return pad;
        }

        internal static string Charge(PadDevice d)
        {
            if (!Valid(d)) return null;
            try
            {
                Battery battery;
                const byte gamepad = 0;
                if (XInputGetBatteryInformation((uint)(d.Pid - 1), gamepad, out battery) != 0) return null;
                return ChargeLabel(battery.Type, battery.Level);
            }
            catch (DllNotFoundException) { return null; }
            catch (EntryPointNotFoundException) { return null; }
        }

        internal static string ChargeLabel(byte type, byte level)
        {
            if (type == 1) return "Com fio";
            // O nível só é válido para pilhas alcalinas ou de NiMH reconhecidas.
            if (type != 2 && type != 3) return null;
            switch (level)
            {
                case 0: return "Sem carga";
                case 1: return "Baixa";
                case 2: return "Média";
                case 3: return "Cheia";
                default: return null;
            }
        }
    }
}
