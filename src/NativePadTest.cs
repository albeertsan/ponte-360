using System;
using System.Runtime.InteropServices;
using Ponte;

// Compilar com Input.cs, SonyReports.cs e NativePad.cs. Os relatórios são sintéticos.
internal static class NativePadTest
{
    private static int checks;

    private static void Check(bool ok, string what)
    {
        if (!ok) throw new Exception("Falhou: " + what);
        checks++;
    }

    private static void TestAxes()
    {
        Check(Marshal.SizeOf(typeof(NativePad.State)) == 16, "tamanho de XINPUT_STATE");
        Check(Marshal.OffsetOf(typeof(NativePad.State), "Buttons").ToInt32() == 4, "botões");
        Check(Marshal.OffsetOf(typeof(NativePad.State), "RY").ToInt32() == 14, "último eixo");
        PadState rest = NativePad.Decode(new NativePad.State());
        Check(rest.Ready && rest.Hat == -1 && rest.Buttons.Length == 13, "repouso");
        Check(String.Join(",", rest.AxisNames) == "X,Y,Z,Rz,Brake,Accelerator", "nomes");
        Check(rest.Axes.Length == 6, "quantidade de eixos");
        for (int i = 0; i < 6; i++) Check(rest.Axes[i] == (i < 4 ? 0 : -1), "centro " + i);
        for (int n = -32768; n <= 32767; n++)
        {
            short value = (short)n;
            PadState p = NativePad.Decode(new NativePad.State {
                LX = value, LY = value, RX = value, RY = value,
                LT = (byte)(n & 255), RT = (byte)(255 - (n & 255)) });
            Check(Math.Abs(p.Axes[0]) <= 1 && p.Axes[0] == -p.Axes[1] &&
                  p.Axes[0] == p.Axes[2] && p.Axes[2] == -p.Axes[3], "sentido e limites");
            Check(Math.Round(p.Axes[0] * (n < 0 ? 32768 : 32767)) == n, "precisão do analógico");
            Check(Math.Abs(p.Axes[4]) <= 1 && Math.Abs(p.Axes[5]) <= 1 &&
                  Math.Round((p.Axes[4] + 1) * 127.5) == (n & 255) &&
                  Math.Round((p.Axes[5] + 1) * 127.5) == (255 - (n & 255)), "gatilhos");
        }
        PadState mixed = NativePad.Decode(new NativePad.State {
            LX = -32768, LY = -16384, RX = 32767, RY = 32767, LT = 255, RT = 0 });
        Check(mixed.Axes[0] == -1 && mixed.Axes[1] == 0.5 && mixed.Axes[2] == 1 &&
              mixed.Axes[3] == -1 && mixed.Axes[4] == 1 && mixed.Axes[5] == -1, "ordem dos eixos");
    }

    private static void TestButtons()
    {
        // Número do botão no Ponte para cada bit de wButtons, ou zero se reservado/direcional.
        int[] map = { 0,0,0,0,8,7,9,10,5,6,0,0,1,2,3,4 };
        for (int i = 0; i < 16; i++)
        {
            PadState p = NativePad.Decode(new NativePad.State { Buttons = (ushort)(1 << i) });
            for (int j = 0; j < 13; j++)
                Check(p.Buttons[j] == (j + 1 == map[i]), "B" + (j + 1) + ", bit " + i);
        }
        int[] hats = { -1,0,4,-1,6,7,5,6,2,1,3,2,-1,0,4,-1 };
        for (int i = 0; i < hats.Length; i++)
        {
            PadState p = NativePad.Decode(new NativePad.State { Buttons = (ushort)(0xFFF0 | i) });
            Check(p.Hat == hats[i], "direcional " + i);
            for (int j = 0; j < 13; j++) Check(p.Buttons[j] == (j < 10), "botões simultâneos");
        }
    }

    private static void TestBattery()
    {
        string[] labels = { "Sem carga", "Baixa", "Média", "Cheia" };
        for (byte i = 0; i < labels.Length; i++)
        {
            Check(NativePad.ChargeLabel(0, i) == null, "desconectado");
            Check(NativePad.ChargeLabel(1, i) == "Com fio", "cabo");
            Check(NativePad.ChargeLabel(2, i) == labels[i], "alcalina");
            Check(NativePad.ChargeLabel(3, i) == labels[i], "NiMH");
            Check(NativePad.ChargeLabel(255, i) == null, "tipo desconhecido");
        }
        Check(NativePad.ChargeLabel(2, 4) == null, "nível desconhecido");
        Check(NativePad.Charge(null) == null, "sem dispositivo");
        bool rejected = false;
        try { NativePad.Poll(new PadDevice { IsXbox = true, Pid = 5 }); }
        catch (ArgumentException) { rejected = true; }
        Check(rejected, "jogador fora do intervalo");
    }

    public static void Main()
    {
        TestAxes();
        TestButtons();
        TestBattery();
        Console.WriteLine("XInput simulado OK: " + checks + " verificações.");
    }
}
