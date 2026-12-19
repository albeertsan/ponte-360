using System;
using System.Diagnostics;
using System.Threading;
using Ponte;

// Sem argumentos, apenas diagnóstico. Use --test para testar a saída virtual.
internal static class XboxTest
{
    private static void Require(Func<bool> condition, int timeoutMs, string reason)
    {
        Stopwatch elapsed = Stopwatch.StartNew();
        while (!condition())
        {
            if (elapsed.ElapsedMilliseconds > timeoutMs)
                throw new InvalidOperationException(reason);
            Thread.Sleep(10);
        }
    }

    private static int Main(string[] args)
    {
        try
        {
            bool present = XboxOutput.DriverPresent;
            Console.WriteLine("ViGEmBus ativo = {0}", present);
            int before = XboxOutput.SlotMask();
            Console.WriteLine("Máscara XInput inicial = 0x{0:X}", before);
            if (!present)
            {
                try
                {
                    using (var unexpected = new XboxOutput()) { }
                }
                catch (InvalidOperationException e)
                {
                    Console.WriteLine("Ausência tratada. " + e.Message);
                    return 2;
                }
                throw new InvalidOperationException("O driver apareceu durante o teste. Repita a verificação.");
            }
            if (args.Length != 1 || args[0] != "--test")
            {
                Console.WriteLine("Para testar a saída, feche os jogos e execute de novo com --test.");
                return 0;
            }

            uint index;
            using (var output = new XboxOutput())
            {
                Require(() => output.Slot != 0, 10000, "XInput não confirmou uma nova vaga.");
                index = (uint)(output.Slot - 1);
                int added = 1 << (int)index;
                if ((before & added) != 0 || (XboxOutput.SlotMask() & ~before) != added)
                    throw new InvalidOperationException("Mudança simultânea de controles durante a conexão.");
                Console.WriteLine("Novo jogador XInput = {0}", output.Slot);
                // Valores diferentes abaixo das zonas mortas padrão, sem pressionar botões.
                output.Send(0, 1079, -2081, 3023, -4049, 7, 13);
                Require(delegate
                {
                    XboxOutput.State state;
                    return XboxOutput.XInputGetState(index, out state) == 0
                        && state.Buttons == 0 && state.LX == 1079 && state.LY == -2081
                        && state.RX == 3023 && state.RY == -4049 && state.LT == 7 && state.RT == 13;
                }, 500, "Valores divergentes na leitura de eixos e gatilhos.");
                output.Send(0, 0, 0, 0, 0, 0, 0);
                Require(delegate
                {
                    XboxOutput.State state;
                    return XboxOutput.XInputGetState(index, out state) == 0
                        && state.Buttons == 0 && state.LX == 0 && state.LY == 0
                        && state.RX == 0 && state.RY == 0 && state.LT == 0 && state.RT == 0;
                }, 500, "O controle não voltou à posição neutra.");
            }
            Require(() => XboxOutput.SlotMask() == before, 5000, "Máscara XInput não voltou ao valor inicial.");
            Console.WriteLine("OK. Saída XInput, leitura dos quatro eixos e dois gatilhos, retorno ao centro e remoção.");
            return 0;
        }
        catch (Exception e)
        {
            Console.Error.WriteLine(e);
            return 1;
        }
    }
}
