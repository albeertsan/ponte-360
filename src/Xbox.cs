using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using Nefarius.ViGEm.Client;
using Nefarius.ViGEm.Client.Exceptions;
using Nefarius.ViGEm.Client.Targets;
using Nefarius.ViGEm.Client.Targets.Xbox360;

namespace Ponte
{
    // Criar, consultar, enviar e descartar na mesma thread de leitura.
    public sealed class XboxOutput : IDisposable
    {
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        [DllImport("cfgmgr32.dll", ExactSpelling = true)]
        private static extern uint CM_Get_Device_Interface_List_SizeW(
            out uint size, ref Guid classGuid, IntPtr deviceId, uint flags);

        public static bool DriverPresent
        {
            get
            {
                // GUID_DEVINTERFACE_BUSENUM_VIGEM. Apenas interfaces ativas.
                Guid bus = new Guid("96E42B22-F5E9-42F8-B043-ED0F932F014F");
                uint size;
                return CM_Get_Device_Interface_List_SizeW(out size, ref bus, IntPtr.Zero, 0) == 0
                    && size > 2;
            }
        }

        [StructLayout(LayoutKind.Sequential)]
        internal struct State
        {
            internal uint Packet;
            internal ushort Buttons;
            internal byte LT, RT;
            internal short LX, LY, RX, RY;
        }

        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        [DllImport("xinput1_4.dll", ExactSpelling = true)]
        internal static extern uint XInputGetState(uint index, out State state);

        internal static int SlotMask()
        {
            State state;
            int mask = 0;
            for (uint i = 0; i < 4; i++)
                if (XInputGetState(i, out state) == 0) mask |= 1 << (int)i;
            return mask;
        }

        private ViGEmClient client;
        private IXbox360Controller pad;
        private bool connected;
        private readonly int initialMask;
        private readonly Stopwatch sincePlug = new Stopwatch();
        private int slot;
        private long nextCheck;

        // XInput pode demorar para enumerar o controle. Consultar não bloqueia
        // aguardando um jogador e nunca injeta um comando para descobrir a vaga.
        public int Slot
        {
            get
            {
                if (!connected) return 0;
                long ms = sincePlug.ElapsedMilliseconds;
                if (slot == 0 && ms >= nextCheck && ms < 15000)
                {
                    nextCheck = ms + 150;
                    int added = SlotMask() & ~initialMask;
                    for (int i = 0; i < 4; i++)
                        if (added == (1 << i)) slot = i + 1;
                }
                return slot;
            }
        }

        public XboxOutput()
        {
            if (!DriverPresent)
                throw new InvalidOperationException("ViGEmBus ausente ou inativo. Instale o driver e tente novamente.");

            initialMask = SlotMask();
            if (initialMask == 15)
                throw new InvalidOperationException("As quatro vagas do XInput estão ocupadas. Desconecte um controle e tente novamente.");
            try
            {
                client = new ViGEmClient();
                pad = client.CreateXbox360Controller();
                pad.AutoSubmitReport = false;
                pad.Connect();
                connected = true;
                sincePlug.Start();
                pad.ResetReport();
                pad.SubmitReport();
            }
            catch (Exception ex)
            {
                Dispose();
                string message = "O Windows não conseguiu iniciar o controle virtual (" + ex.GetType().Name + ").";
                if (ex is VigemBusVersionMismatchException)
                    message = "Versão incompatível do ViGEmBus. Atualize o driver.";
                else if (ex is VigemBusNotFoundException || ex is VigemBusAccessFailedException)
                    message = "Não foi possível acessar o ViGEmBus. Verifique a instalação e reinicie o Windows se necessário.";
                else if (ex is VigemNoFreeSlotException)
                    message = "O ViGEmBus está sem vagas para outro controle.";
                throw new InvalidOperationException(message, ex);
            }
        }

        public void Send(ushort buttons, short lx, short ly, short rx, short ry, byte lt, byte rt)
        {
            if (!connected) throw new ObjectDisposedException("XboxOutput");
            pad.SetButtonsFull(buttons);
            pad.SetAxisValue(Xbox360Axis.LeftThumbX, lx);
            pad.SetAxisValue(Xbox360Axis.LeftThumbY, ly);
            pad.SetAxisValue(Xbox360Axis.RightThumbX, rx);
            pad.SetAxisValue(Xbox360Axis.RightThumbY, ry);
            pad.SetSliderValue(Xbox360Slider.LeftTrigger, lt);
            pad.SetSliderValue(Xbox360Slider.RightTrigger, rt);
            pad.SubmitReport();
        }

        // Se o driver sair durante a sessão, ainda tentamos liberar cada recurso.
        private static void Cleanup(Action action)
        {
            try { action(); }
            catch (Exception ex) { Trace.WriteLine(ex); }
        }

        public void Dispose()
        {
            if (pad != null)
            {
                if (connected)
                {
                    connected = false;
                    Cleanup(delegate { pad.ResetReport(); pad.SubmitReport(); });
                }
                // Connect também pode falhar após criar o dispositivo no barramento.
                Cleanup(pad.Disconnect);
                IDisposable resource = pad as IDisposable;
                if (resource != null) Cleanup(resource.Dispose);
                pad = null;
            }
            if (client != null)
            {
                Cleanup(client.Dispose);
                client = null;
            }
        }
    }
}
