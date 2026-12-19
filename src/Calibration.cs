using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace Ponte
{
    internal sealed partial class Shell
    {
        Calibration cal;
        Slider[] rails=new Slider[5];
        TextBlock[] values=new TextBlock[5], xy=new TextBlock[2];
        AxisView[] plots=new AxisView[2];
        Button[] reverse=new Button[6];
        TextBlock[] triggerText=new TextBlock[2];
        Border[] triggerBar=new Border[2];
        void Rail(Canvas c,int i,string name,int x,int y,int width)
        {
            Txt(c,name,x,y,width-58,14,Soft);
            values[i]=Txt(c,"",x+width-55,y,55,14,White,true);values[i].TextAlignment=TextAlignment.Right;
            var slider=rails[i]=At(c,new Slider{Minimum=i<3?0:40,Maximum=i<3?60:200,
                IsMoveToPointEnabled=true,IsSnapToTickEnabled=true,TickFrequency=1,SmallChange=1,LargeChange=5},x,y+22,width,28);
            slider.ValueChanged+=delegate{
                int value=(int)Math.Round(slider.Value);
                values[i].Text=value+"%";
                if(updating)return;
                if(i<3)P.Dead[i]=value;else P.Sens[i-3]=value;
                Change();
            };
        }
        void Reverse(Canvas c,int i,int x,int y,int w)
        {
            var b=reverse[i]=Btn(c,"",x,y,w,34,()=>{P.Flip[i]=!P.Flip[i];SyncReverse(i);Change();});
            b.ToolTip="Alternar o sentido do eixo";
        }
        void SyncReverse(int i)
        {
            string axis=i==4?"LT":i==5?"RT":i%2==0?"X":"Y";
            bool inverted=P.Flip[i]^(i==1||i==3);
            reverse[i].Content=axis+(inverted?" invertido":" normal");
            ColorButton(reverse[i],inverted?2:0);
        }
        void BuildCal()
        {
            var h=pages[1];
            var c=Card(h,30,24,1020,114);
            Txt(c,"Ajustes finos",24,14,400,21,White,true);
            Para(c,"A zona morta ignora movimentos pequenos. Aumente a sensibilidade para responder mais rápido.",24,50,575,59);
            Btn(c,"Calibrar controle",821,36,175,41,()=>ShowPage(5),1);
            Btn(c,"Restaurar ajustes",646,36,160,41,()=>{
                if(MessageBox.Show(this,"Restaurar centro, limites, inversões e sensibilidade deste perfil?","Ponte 360",MessageBoxButton.YesNo,MessageBoxImage.Question)!=MessageBoxResult.Yes)return;
                Profile d=new Profile();P.Dead=d.Dead;P.Sens=d.Sens;P.Low=d.Low;P.High=d.High;P.Flip=d.Flip;P.Zero=d.Zero;
                Change(true);Sync();Notice("Calibração restaurada.");
            });
            for(int i=0;i<2;i++)
            {
                c=Card(h,30+345*i,155,330,369);
                Txt(c,i==0?"Analógico esquerdo":"Analógico direito",22,14,285,18,White,true);
                plots[i]=At(c,new AxisView(),17,53,134,134);
                xy[i]=Txt(c,"X  0   Y  0",166,69,150,14,White,true);
                Txt(c,"○   Entrada",166,104,140,13,Amber);
                Txt(c,"●   Saída",166,128,140,13,Mint);
                Rail(c,i,"Zona morta",22,198,286);
                Rail(c,i+3,"Sensibilidade",22,253,286);
                Reverse(c,i*2,22,315,136);Reverse(c,i*2+1,172,315,136);
            }
            c=Card(h,720,155,330,369);
            Txt(c,"Gatilhos",22,14,285,18,White,true);
            for(int i=0;i<2;i++)
            {
                Txt(c,i==0?"LT   ·   Esquerdo":"RT   ·   Direito",22,62+i*67,179,14,Soft);
                triggerText[i]=Txt(c,"0%",230,62+i*67,78,14,White,true);triggerText[i].TextAlignment=TextAlignment.Right;
                Box(c,22,93+i*67,286,9,"#354451",5);
                triggerBar[i]=Box(c,22,93+i*67,0,9,Mint,5);
            }
            Rail(c,2,"Zona morta",22,198,286);
            Para(c,"Se o gatilho só liga ou desliga, escolha um botão em Mapeamento.",22,256,286,53,13);
            Reverse(c,4,22,315,136);Reverse(c,5,172,315,136);
        }
        void SyncCal()
        {
            for(int i=0;i<5;i++)
            {
                int v=i<3?P.Dead[i]:P.Sens[i-3];rails[i].Value=v;values[i].Text=v+"%";
            }
            for(int i=0;i<6;i++)SyncReverse(i);
            EnableChannels(last.Pad);
        }
        // A digital trigger can be tested in the wizard, but has no axis to invert.
        bool AnalogPresent(PadState pad,int i)
        {
            return pad!=null && P.Axis[i]<64 && P.Axis[i]<pad.Axes.Length &&
                (i<4 || P.TriggerButton[i-4]==0);
        }
        bool TriggerPresent(PadState pad,int i)
        {
            int b=P.TriggerButton[i];
            return b>0 ? pad!=null && b<=pad.Buttons.Length : AnalogPresent(pad,i+4);
        }
        void EnableChannels(PadState pad)
        {
            for(int i=0;i<6;i++)reverse[i].IsEnabled=cal==null && AnalogPresent(pad,i);
            for(int i=0;i<2;i++)
                rails[i].IsEnabled=rails[i+3].IsEnabled=AnalogPresent(pad,2*i)||AnalogPresent(pad,2*i+1);
            rails[2].IsEnabled=AnalogPresent(pad,4)||AnalogPresent(pad,5);
        }
        void Pause(bool state)
        {
            if(engine!=null)engine.Paused=state;
            profiles.IsEnabled=editProfile.IsEnabled=!state && last.Device!=null && !last.Device.IsXbox;
        }
        void UpdateCal(Snapshot s)
        {
            bool ready=s.Pad!=null&&s.Pad.Ready;
            EnableChannels(s.Pad);
            for(int i=0;i<2;i++)
            {
                Frame f=s.Data;
                short a=i==0?f.LX:f.RX,b=i==0?f.LY:f.RY;
                byte t=i==0?f.LT:f.RT;
                plots[i].Set(a/32768.0,b/32768.0,ready?P.Raw(s.Pad,i*2):0,ready?-P.Raw(s.Pad,i*2+1):0,P.Dead[i]/100.0);
                bool x=AnalogPresent(s.Pad,i*2),y=AnalogPresent(s.Pad,i*2+1);
                SetText(xy[i],!x&&!y?"Sem eixo":x&&y?Pair(a,b):x?"X  "+Num(a):"Y  "+Num(b));
                triggerBar[i].Width=t*286.0/255;
                SetText(triggerText[i],TriggerPresent(s.Pad,i)?Percent(t):"Ausente");
            }
        }
    }
}
