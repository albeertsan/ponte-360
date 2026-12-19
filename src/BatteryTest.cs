using System;
using System.Diagnostics;
using Ponte;

static class BatteryTest
{
    static void Assert(bool ok,string reason)
    {
        if(!ok)throw new Exception(reason);
    }
    static int Main()
    {
        for(int value=0;value<=255;value++)
        {
            byte[] data={(byte)value};
            int? expected=value<=100?(int?)value:null;
            Assert(BatteryReader.Parse(3,data,1)==expected,"Faixa "+value);
            Assert(BatteryReader.Parse(7,data,1)==null,"Tipo incorreto");
            Assert(BatteryReader.Parse(3,data,0)==null,"Tamanho zero");
            Assert(BatteryReader.Parse(3,data,2)==null,"Truncado");
        }
        Assert(BatteryReader.Parse(3,null,1)==null,"Nulo");
        Assert(BatteryReader.Parse(3,new byte[0],1)==null,"Vazio");
        Assert(!BatteryReader.Physical(Guid.Empty),"Contêiner vazio");
        Assert(!BatteryReader.Physical(new Guid("00000000-0000-0000-ffff-ffffffffffff")),"Contêiner do computador");
        Assert(BatteryReader.Read(null)==null && BatteryReader.Read("inexistente")==null,"Caminho inválido");
        Assert(BatteryReader.Read(@"\\?\HID#VID_FFFE&PID_A001&IG_00#x")==null,"XInput ignorado");
        Console.WriteLine("PASS: escala, tipo, tamanho, nulos, sistema e XInput.");
        int count=0;
        foreach(var device in InputReader.ListDevices())
        {
            if(device.IsXbox)continue;
            count++;
            var sw=Stopwatch.StartNew();
            Guid container; int matched;
            int? value=BatteryReader.Probe(device.Id,out container,out matched);
            Console.WriteLine("HID {0:X4}:{1:X4}, contêiner {2}, nós correspondentes {3}, nível {4}, {5} ms",
                device.Vid,device.Pid,container,matched,value.HasValue?value+"%":"indisponível",sw.ElapsedMilliseconds);
            if(!BatteryReader.Physical(container))
            {
                Assert(!value.HasValue && matched==0,"Leitura de um contêiner ausente ou compartilhado com o sistema.");
                Console.WriteLine("SKIP: o Windows não forneceu um contêiner físico exclusivo.");
                continue;
            }
            Assert(matched>=1,"Não foi possível confirmar o contêiner.");
            Assert(!value.HasValue || (value>=0 && value<=100),"Nível fora da faixa.");
            Guid again; int nodes;
            BatteryReader.Probe(device.Id,out again,out nodes);
            Assert(again==container && nodes>=1,"Contêiner instável.");
        }
        if(count==0)Console.WriteLine("SKIP: nenhum controle HID sem XInput conectado.");
        return 0;
    }
}
