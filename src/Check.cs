using System;
using System.IO;
using System.Threading;
using System.Reflection;
using System.Windows;
using System.Windows.Media;
using System.Windows.Markup;
using System.Windows.Media.Imaging;
using System.Windows.Controls;
using System.Windows.Threading;
using Path=System.IO.Path;

namespace Ponte
{
    internal sealed partial class Shell
    {
        static void AssertOK(bool value,string name){if(!value)throw new Exception(name);}
        static void Click(Button b){AssertOK(b.IsEnabled,"Botão desabilitado "+b.Content);b.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));}
        public void TestMotion(Snapshot s)
        {
            ShowPage(0);Refresh(s);
            var seq=new[]{new Frame(),new Frame{Keys=0x100},new Frame{Keys=0x200},new Frame{LT=255},new Frame{RT=128},new Frame{LT=255,RT=255},new Frame{Keys=0x300,LT=255,RT=255},new Frame()};
            for(int i=0;i<seq.Length;i++)
            {
                padView.Set(seq[i]);
                for(int j=0;j<32;j++)padView.AdvanceForPreview(1.0/60);
                Check.StoreScreen(this,"pose"+i+".png");
            }
            padView.Set(s.Data);
            padView.AdvanceForPreview(1);
        }
        public void TestControls(Snapshot s)
        {
            ShowPage(0);Refresh(s);
            AssertOK(xboxBtn.IsEnabled && (string)xboxBtn.Content==DriverSetup.Caption,"Driver ausente");
            AssertOK(chargeText.Text.Contains("76%"),"Nível de bateria");
            s.Battery=null;Refresh(s);
            AssertOK(chargeText.Text.Contains("—")&&chargeFill.Visibility==Visibility.Hidden,"Bateria indisponível");
            s.Battery="0%";Refresh(s);
            AssertOK(chargeText.Text.Contains("0%"),"Bateria vazia");
            var native=new PadDevice{Id="xinput:2",Name="XInput · Jogador 2",IsXbox=true,Pid=2};
            Refresh(new Snapshot{Device=native,Options=new[]{native},Pad=s.Pad,HasDriver=true,Battery="Média"});
            AssertOK(!xboxBtn.IsEnabled&&!calButton.IsEnabled&&!tabs[2].IsEnabled&&chargeText.Text.Contains("Média"),"XInput sem duplicação");
            Check.StoreScreen(this,"xinput.png");
            Refresh(s);
            installing=true;Refresh(s);AssertOK(!xboxBtn.IsEnabled,"Bloquear instalação repetida");
            installing=false;
            Refresh(new Snapshot{HasDriver=true});
            AssertOK(xboxBtn.IsEnabled&&(string)xboxBtn.Content=="Ativar Xbox","Ativação com o controle desligado");
            Refresh(new Snapshot{HasDriver=true,Xbox=true,Slot=1});
            AssertOK(xboxState.Text.Contains("Jogador 1")&&(string)xboxBtn.Content=="Desativar Xbox","Xbox disponível");
            Refresh(s);
            Click(tabs[4]);Refresh(s);Click(tabs[3]);Refresh(s);
            AssertOK(currentPage==3,"Guia");Click(tabs[4]);Click(tabs[2]);Refresh(s);
            var p=s.Pad;p.Hat=-1;p.Buttons=new bool[16];
            p.Axes=new[]{.04,-.02,.03,.05,-1.0,-1.0};Refresh(s);
            Click(learn[0]);
            AssertOK(!profiles.IsEnabled&&learning==0,"Aprender");
            p.Buttons[1]=true;Refresh(s);
            AssertOK(learning==-1&&P.Bind[0]==2&&P.Bind[1]==1&&profiles.IsEnabled,"Troca ao aprender");
            mappings[5].SelectedIndex=4;
            AssertOK(P.Bind[5]==4,"Selecionar entrada");
            mappings[20].SelectedIndex=15;AssertOK(P.TriggerButton[1]==10,"Gatilho digital");
            mappings[20].SelectedIndex=5;AssertOK(P.TriggerButton[1]==0,"Gatilho analógico");
            Click(learn[1]);Click(tabs[0]);Refresh(s);
            AssertOK(profiles.IsEnabled && learning<0,"Sair da detecção");
            p.Buttons[1]=false;
            Click(calButton);Refresh(s);AssertOK(currentPage==5&&!profiles.IsEnabled,"Calibração iniciada");
            Click(guideCancel);Refresh(s);AssertOK(currentPage==0&&P.Zero[0]==0,"Cancelar sem gravar");
            Click(calButton);Refresh(s);Thread.Sleep(1600);Refresh(s);
            AssertOK(cal!=null&&wizardStep==1,"Capturar centro");
            Check.StoreScreen(this,"passo1.png");
            double[] center=p.Axes;
            p.Axes=new[]{-.8,-.7,-.9,-.7,-1.0,-1.0};Refresh(s);
            p.Axes=new[]{.9,.92,.96,.84,-1.0,-1.0};Refresh(s);
            p.Axes=center;Refresh(s);Refresh(s);
            AssertOK(wizardStep==2,"Analógico esquerdo");
            p.Axes=new[]{.04,-.02,-.9,-.7,-1.0,-1.0};Refresh(s);
            Check.StoreScreen(this,"passo2.png");
            p.Axes=new[]{.04,-.02,.96,.84,-1.0,-1.0};Refresh(s);
            p.Axes=center;Refresh(s);Refresh(s);
            AssertOK(wizardStep==3,"Analógico direito");
            p.Axes=new[]{.04,-.02,.03,.05,1.0,-1.0};Refresh(s);
            Check.StoreScreen(this,"passo3.png");
            p.Axes=new[]{.04,-.02,.03,.05,-1.0,.8};Refresh(s);
            p.Axes=center;Refresh(s);
            AssertOK(wizardStep==4&&preview!=null&&P.Zero[0]==0,"Revisão");
            Check.StoreScreen(this,"passo4.png");
            Click(guideSave);Click(tabs[4]);Click(tabs[1]);
            AssertOK(P.Zero[0]==.04&&P.High[5]==.8&&cal==null&&P.Valid(),"Gravar calibração");
            rails[0].Value=17;rails[4].Value=112;Click(reverse[0]);Flush();
            string warning;
            var copy=Profiles.Load(out warning);
            AssertOK(warning==""&&copy.Active.Flip[0]&&copy.Active.Dead[0]==17&&copy.Active.Sens[1]==112&&copy.Active.Bind[0]==2,"Salvar e recarregar");
            book.Items.Add(new Profile{Name="Outro"});Sync();profiles.SelectedIndex=1;
            AssertOK(book.Current==1&&rails[0].Value==10&&mappings[0].SelectedIndex==1,"Troca de perfil");
            profiles.SelectedIndex=0;AssertOK(P.Flip[0]&&rails[0].Value==17,"Restaurar perfil");
            ShowPage(5);Refresh(new Snapshot());AssertOK(currentPage==0&&!profiles.IsEnabled,"Perda de sinal");
            Console.WriteLine("Interface, alteração de perfil, remapeamento e calibração OK");
        }
    }
    static class Check
    {
        static void Store(string name,RenderTargetBitmap bmp)
        {
            var enc=new PngBitmapEncoder();enc.Frames.Add(BitmapFrame.Create(bmp));
            using(var f=File.Create(name))enc.Save(f);
        }
        static void Icon()
        {
            int[] sizes={16,24,32,48,64,128,256};
            using(var w=new BinaryWriter(File.Create("Ponte.ico")))
            {
                w.Write((ushort)0);w.Write((ushort)1);w.Write((ushort)sizes.Length);
                int pos=6+16*sizes.Length;
                var bytes=new MemoryStream();
                foreach(int n in sizes)
                {
                    var v=new DrawingVisual();
                    using(var c=v.RenderOpen())
                    {
                        c.PushTransform(new ScaleTransform(n/64.0,n/64.0));
                        var b=Paint.B("#0C2324");
                        c.DrawRoundedRectangle(Paint.B("#63E6BD"),null,new Rect(1,1,62,62),18,18);
                        c.DrawGeometry(b,null,Geometry.Parse("M 21,17 L43,17 C52,17 56,33 56,44 Q56,54 48,49 L40,41 L24,41 L16,49 Q8,54 8,44 C8,33 12,17 21,17 Z"));
                        c.DrawRoundedRectangle(Paint.B("#63E6BD"),null,new Rect(15.5,27,13,4),1,1);
                        c.DrawRoundedRectangle(Paint.B("#63E6BD"),null,new Rect(20,22.5,4,13),1,1);
                        c.DrawEllipse(Paint.B("#63E6BD"),null,new Point(39,32),3.1,3.1);
                        c.DrawEllipse(Paint.B("#63E6BD"),null,new Point(46,26),3.1,3.1);
                        c.Pop();
                    }
                    var bmp=new RenderTargetBitmap(n,n,96,96,PixelFormats.Pbgra32);bmp.Render(v);
                    var enc=new PngBitmapEncoder();enc.Frames.Add(BitmapFrame.Create(bmp));
                    int start=(int)bytes.Length;
                    using(var buf=new MemoryStream()){enc.Save(buf);var a=buf.ToArray();bytes.Write(a,0,a.Length);}
                    w.Write(unchecked((byte)n));w.Write(unchecked((byte)n));w.Write((ushort)0);
                    w.Write((ushort)1);w.Write((ushort)32);w.Write((int)bytes.Length-start);w.Write(pos+start);
                }
                w.Write(bytes.ToArray());
            }
        }
        static void Render(Shell w,Snapshot state,string suffix)
        {
            for(int i=0;i<5;i++)
            {
                w.ShowPage(i);w.Refresh(state);
                StoreScreen(w,"page"+i+suffix+".png");
            }
        }
        internal static void StoreScreen(Shell w,string name)
        {
            var host=(Viewbox)w.Content;
            var view=(Canvas)host.Child;
            view.Measure(new Size(1080,682));view.Arrange(new Rect(0,0,1080,682));view.UpdateLayout();
            var bmp=new RenderTargetBitmap(1080,682,96,96,PixelFormats.Pbgra32);
            bmp.Render(view);
            Store(name,bmp);
        }
        [STAThread] public static int Main(string[] args)
        {
            try
            {
                Program.InitTests();
                if(args.Length>0 && args[0]=="probe")
                {
                    using(var bridge=new Bridge())
                    {
                        Thread.Sleep(1100);
                        var s=bridge.Latest;
                        Console.WriteLine("Controles disponíveis: "+s.Options.Length+"   "+s.Info);
                        if(s.Device==null)return 5;
                        string warning;
                        var bank=Layouts.Load(s.Device,s.Pad,out warning);
                        bridge.Use(s.Device,bank.Active);
                        Thread.Sleep(600);
                        var next=bridge.Latest;
                        if(next.Device!=s.Device || next.Xbox || warning!="" || !bank.Active.Valid())return 6;
                        Console.WriteLine("Entrada: "+s.Device.Name+"   Eixos: "+s.Pad.Axes.Length+"   Botões: "+s.Pad.Buttons.Length+"   Bateria: "+(next.Battery??"indisponível"));
                        return 0;
                    }
                }
                string testPath="";
                int result=DriverSetup.WithSetup(path=>{
                    testPath=path;
                    using(var f=File.OpenRead(path))return DriverSetup.Valid(f)?0:1;
                });
                if(result!=0||File.Exists(testPath)||DriverSetup.Valid(new MemoryStream(new byte[]{1,2,3})))
                    throw new Exception("Falha na validação do instalador");
                if(DriverSetup.Failure(1223)!=DriverSetup.Failure(1602)||!DriverSetup.Failure(3010).Contains("reinicie"))
                    throw new Exception("Falha na indicação de cancelamento ou reinício");
                Console.WriteLine("Instalador incorporado, hash, limpeza, cancelamento e reinício OK");
                Console.WriteLine("Driver available: "+XboxOutput.DriverPresent);
                try{if(!XboxOutput.DriverPresent)using(var x=new XboxOutput()){return 3;}}
                catch(InvalidOperationException ex){Console.WriteLine("Expected: "+ex.Message);}
                Profiles.FilePath=Path.GetFullPath("ui-test-"+Guid.NewGuid().ToString("N")+".xml");
                Icon();
                var app=new Application();
                using(Stream data=Program.FileIn("theme"))app.Resources=(ResourceDictionary)XamlReader.Load(data);
                if(args.Length>0&&args[0]=="hid")
                {
                    using(var bridge=new Bridge())
                    {
                        Thread.Sleep(900);
                        long deadline=Environment.TickCount+125000L;
                        while(bridge.Latest.Device==null && Environment.TickCount<deadline)Thread.Sleep(200);
                        Snapshot q=bridge.Latest;
                        Console.WriteLine("HID: "+q.Info+" "+q.Device+" "+bridge.Error);
                        if(q.Device==null) return 5;
                        bridge.Use(q.Device,Layouts.Default(q.Device,q.Pad));
                        Console.WriteLine("Axes = "+String.Join(" / ",q.Pad.AxisNames)+" Buttons = "+q.Pad.Buttons.Length+" Ready = "+q.Pad.Ready);
                        double[] lo=new double[]{1,1,1,1,1,1},hi=new double[]{-1,-1,-1,-1,-1,-1}; int samples=0,mask=0;
                        long until=Environment.TickCount+45000L;
                        while(Environment.TickCount<until){
                            var data=bridge.Latest.Pad;
                            if(data!=null&&data.Ready){
                                if(samples==0)until=Environment.TickCount+12500L;
                                for(int i=0;i<Math.Min(6,data.Axes.Length);i++){lo[i]=Math.Min(lo[i],data.Axes[i]);hi[i]=Math.Max(hi[i],data.Axes[i]);}
                                for(int i=0;i<Math.Min(16,data.Buttons.Length);i++)if(data.Buttons[i])mask|=1<<i;
                                samples++;
                            }
                            Thread.Sleep(12);
                        }
                        Console.WriteLine("Active samples: "+samples+" Buttons seen "+mask.ToString("X4")+" min "+String.Join(",",lo)+" max "+String.Join(",",hi));
                        var gui=new Shell(true);
                        Render(gui,q,"-hid");
                    }
                    Console.WriteLine("Real HID ok");return 0;
                }
                var w=new Shell(true);
                var pad=new PadState{Ready=true,Axes=new double[]{-.5,.25,.1,-.95,.3,-.7},AxisNames=new[]{"X","Y","Z","Rz","Brake","Accelerator"},Buttons=new bool[16],Hat=3};
                pad.Buttons[0]=true;pad.Buttons[7]=true;
                var d=new PadDevice{Name="Controle sem fio",Id="preview",Vid=0xabcd,Pid=0x0001};
                var state=new Snapshot{Pad=pad,Device=d,Battery="76%",Options=new[]{d},Data=new Profile().Map(pad)};
                w.TestMotion(state);
                Render(w,state,"");
                state.HasDriver=true;state.Xbox=true;state.Slot=1;
                Render(w,state,"-xbox");
                state.HasDriver=false;state.Xbox=false;state.Slot=0;
                Render(w,new Snapshot{Info="Conecte um controle por USB ou Bluetooth."},"-off");
                w.TestControls(state);
                File.Delete(Profiles.FilePath);File.Delete(Profiles.FilePath+".bak");
                Console.WriteLine("Render OK");return 0;
            }
            catch(Exception e){Console.WriteLine(e);return 1;}
        }
    }
}
