using System;
using System.Linq;
using Ponte;

// Exercita a seleção automática e o resultado de cada conversão sem consultar
// dispositivos, escrever perfis, instalar drivers ou criar um controle virtual.
internal static class LayoutTest
{
    static int checks, failures;

    static void Check(bool condition,string message)
    {
        if(!condition)throw new Exception(message);
        checks++;
    }

    static void Run(string name,Action test)
    {
        try { test(); Console.WriteLine("OK   "+name); }
        catch(Exception ex) { failures++; Console.Error.WriteLine("ERRO "+name+" — "+ex.Message); }
    }

    static PadDevice Device(int vid=0xf00d,int pid=0x1234)
    {
        return new PadDevice { Name="Controle HID", Vid=vid, Pid=pid,
            Id=@"\\?\HID#VIRTUAL_DEV_CAFEDEADBEEF&Col02#7&123#TEST" };
    }

    static PadState Pad(int buttons,params string[] axes)
    {
        return new PadState { Ready=true, Hat=-1, AxisNames=axes,
            Axes=new double[axes.Length], Buttons=new bool[buttons] };
    }

    static void CheckButtons(Profile p,PadState s,params int[] buttons)
    {
        Check(p.Valid(),"Perfil inválido");
        Check(p.Map(s).Same(new Frame()),"Saída fora do centro em repouso");
        for(int i=0;i<buttons.Length;i++)
        {
            int b=buttons[i];
            s.Buttons[b-1]=true;
            Frame f=p.Map(s);
            s.Buttons[b-1]=false;
            Check(f.Same(new Frame{Keys=Profile.Masks[i]}),"B"+b+" deveria acionar apenas "+Profile.Names[i]);
        }
        s.Hat=7;
        Check(p.Map(s).Keys==5,"Direcional diagonal");
        s.Hat=-1;
    }

    static void Android()
    {
        foreach(int count in new[]{15,16})
        {
            var d=Device();
            var s=Pad(count,"X","Y","Z","Rz","Brake","Accelerator");
            s.Axes[4]=s.Axes[5]=-1;
            foreach(int preset in new[]{0,3})
            {
                var p=Layouts.Default(d,s,preset);
                CheckButtons(p,s,1,2,4,5,7,8,14,15,11,12,13);
                Check(p.Axis.SequenceEqual(new[]{0,1,2,3,4,5}),"Eixos Android");
                s.Axes[4]=1;
                Check(p.Map(s).Same(new Frame{LT=255}),"Brake deve acionar apenas LT");
                s.Axes[4]=-1;s.Axes[5]=1;
                Check(p.Map(s).Same(new Frame{RT=255}),"Accelerator deve acionar apenas RT");
                s.Axes[5]=-1;
            }
            var forced=Layouts.Default(d,s,2);
            CheckButtons(forced,s,1,2,3,4);
            Check(Layouts.Default(d,s).Bind[2]==4,"A troca de predefinição afetou outro perfil");
        }
    }

    static void PlayStation()
    {
        foreach(int pid in new[]{0x05c4,0x09cc,0x0ce6,0x0df2,0})
        {
            var d=pid==0?Device():Device(0x054c,pid);
            var s=Pad(pid==0x05c4 || pid==0x09cc?14:15,"X","Y","Z","Rx","Ry","Rz");
            s.Axes[3]=s.Axes[4]=-1;
            var p=Layouts.Default(d,s,pid==0?1:0);
            CheckButtons(p,s,2,3,1,4,5,6,11,12,9,10,13);
            Check(p.Axis.SequenceEqual(new[]{0,1,2,5,3,4}),"Eixos PlayStation");
            s.Axes[5]=-1;s.Axes[4]=1;
            Check(p.Map(s).Same(new Frame{RY=32767,RT=255}),"Rz e Ry independentes");
            s.Axes[5]=0;s.Axes[4]=-1;s.Axes[3]=1;s.Axes[2]=-1;
            Check(p.Map(s).Same(new Frame{RX=-32768,LT=255}),"Z e Rx independentes");
        }
    }

    static void FourAxes()
    {
        var s=Pad(12,"X","Y","Z","Rz");
        foreach(int preset in new[]{0,1,2})
        {
            var p=Layouts.Default(Device(),s,preset);
            if(preset==2)CheckButtons(p,s,1,2,3,4);
            else CheckButtons(p,s,2,3,1,4);
            Check(p.TriggerButton.SequenceEqual(new[]{7,8}),"Gatilhos digitais B7/B8");
            s.Buttons[6]=true;
            Check(p.Map(s).Same(new Frame{LT=255}),"B7 acionou comandos extras");
            s.Buttons[7]=true;
            Check(p.Map(s).Same(new Frame{LT=255,RT=255}),"Dois gatilhos independentes");
            s.Buttons[6]=false;
            Check(p.Map(s).Same(new Frame{RT=255}),"B8 acionou comandos extras");
            s.Buttons[7]=false;
            s.Axes[3]=1;
            Check(p.Map(s).Same(new Frame{RY=-32768}),"Segundo analógico invertido ou ausente");
            s.Axes[3]=0;
        }
    }

    static void Native()
    {
        var d=new PadDevice { IsXbox=true, Vid=0, Pid=2, Id="xinput:2", Name="XInput" };
        var rest=NativePad.Decode(new NativePad.State());
        var p=Layouts.Default(d,rest);
        Check(p.Valid() && p.Map(rest).Same(new Frame()),"Centro XInput");
        foreach(ushort mask in new ushort[]{1,2,4,8,9,0x10,0x20,0x40,0x80,0x100,0x200,
            0x1000,0x2000,0x4000,0x8000,0xf3f5})
        {
            var s=NativePad.Decode(new NativePad.State{Buttons=mask});
            Check(p.Map(s).Same(new Frame{Keys=mask}),"XInput alterou a máscara "+mask.ToString("X4"));
        }
        var a=NativePad.Decode(new NativePad.State{LX=-32768,RY=32767,LT=255});
        var b=NativePad.Decode(new NativePad.State{LY=-32768,RX=32767,RT=255});
        Check(p.Map(a).Same(new Frame{LX=-32768,RY=32767,LT=255}),"XInput LX, RY, LT");
        Check(p.Map(b).Same(new Frame{LY=-32768,RX=32767,RT=255}),"XInput LY, RX, RT");
    }

    static void Paths()
    {
        var d=Device();
        var s=Pad(12,"X","Y","Z","Rz");
        string target=Layouts.PathFor(d,s);
        Check(!String.IsNullOrWhiteSpace(target) && target.IndexOf("CAFEDEADBEEF",StringComparison.OrdinalIgnoreCase)<0,
            "Caminho ausente ou com endereço Bluetooth");
        d.Id=@"\\?\HID#OTHERNODE_DEV_0123456789AB#7&346#TEST";d.Name="Outro nome";
        s.Axes[0]=.88;s.Buttons[2]=true;s.Hat=6;s.Ready=false;
        Check(Layouts.PathFor(d,s)==target,"Nome, endereço, sinal ou estado mudaram o caminho");
        Check(Layouts.PathFor(Device(0xf00e),s)!=target,"VIDs distintos colidiram");
        Check(Layouts.PathFor(Device(0xf00d,0x1235),s)!=target,"PIDs distintos colidiram");
        Check(Layouts.PathFor(d,Pad(13,"X","Y","Z","Rz"))!=target,"Quantidades de botões distintas colidiram");
        Check(Layouts.PathFor(d,Pad(12,"X","Y","Rx","Ry"))!=target,"Nomes de eixos distintos colidiram");
        Check(Layouts.PathFor(d,Pad(12,"X","Y","Rz","Z"))!=target,"Ordens de eixos distintas colidiram");
    }

    static void OneStick()
    {
        var s=Pad(10,"X","Y");
        var p=Layouts.Default(Device(),s);
        Check(p.Valid(),"Perfil de um analógico inválido");
        s.Axes=new[]{.11,-.13};
        var cal=new Calibration(p,s);
        s.Axes=new[]{-.80,-.90};cal.Sample(s);
        s.Axes=new[]{.92,-.13};cal.Sample(s);
        bool incomplete=false;
        try { cal.Result(); } catch(InvalidOperationException){incomplete=true;}
        Check(incomplete,"Calibração incompleta aceita");
        s.Axes=new[]{.11,.76};cal.Sample(s);
        var tuned=cal.Result();
        Check(tuned.Valid() && cal.Count==2,"Apenas X/Y devem exigir calibração");
        s.Axes=new[]{.11,-.13};
        Check(tuned.Map(s).Same(new Frame()),"Centro calibrado de um analógico");
        s.Axes[0]=.92;
        Check(tuned.Map(s).Same(new Frame{LX=32767}),"Curso X");
        s.Axes=new[]{.11,-.90};
        Check(tuned.Map(s).Same(new Frame{LY=32767}),"Curso Y");
    }

    static void ButtonsOnly()
    {
        var s=Pad(12);
        var p=Layouts.Default(Device(),s);
        var cal=new Calibration(p,s);
        cal.Sample(s);
        var q=cal.Result();
        Check(q.Valid() && cal.Count==0 && p.Bind.SequenceEqual(q.Bind),"Calibração sem eixos");
        Check(q.Axis.All(a=>a==64),"Ativou um eixo inexistente");
        CheckButtons(q,s,p.Bind[0],p.Bind[1],p.Bind[2],p.Bind[3]);
        q.Axis=new[]{64,64,64,64,64,64};
        q.TriggerButton=new[]{0,0};
        Check(q.Valid(),"O eixo 64 deve poder ser desligado");
        s.Axes=new double[65];s.Axes[64]=1;
        Check(q.Map(s).Same(new Frame()),"O índice reservado 64 virou um eixo ativo");
        q.Axis[0]=65;
        Check(!q.Valid(),"Eixo 65 aceito");
    }

    public static int Main()
    {
        Run("Android genérico",Android);
        Run("PlayStation e seleção manual",PlayStation);
        Run("Quatro eixos com gatilhos digitais",FourAxes);
        Run("XInput local simulado",Native);
        Run("Isolamento dos caminhos de perfil",Paths);
        Run("Calibração de um analógico",OneStick);
        Run("Calibração sem analógicos e eixos desligados",ButtonsOnly);
        Console.WriteLine("{0} verificações aprovadas. {1} grupo(s) com falha.",checks,failures);
        return failures==0?0:1;
    }
}
