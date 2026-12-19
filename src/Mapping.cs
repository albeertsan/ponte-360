using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;

namespace Ponte
{
    internal sealed partial class Shell
    {
        readonly ComboBox[] mappings=new ComboBox[21];
        readonly TextBlock[] mapNames=new TextBlock[21];
        readonly Button[] learn=new Button[15];
        Button defaultMap;
        ComboBox preset;
        TextBlock mapInfo;
        int learning=-1,buttons=16,axes=6;
        DateTime timeout;
        bool armed;
        readonly string[] analogNames={"LS X","LS Y","RS X","RS Y","LT","RT"};
        void BuildMapping()
        {
            var h=pages[2];
            Txt(h,"Mapeamento",32,20,381,23,White,true);
            mapInfo=Txt(h,"",32,63,635,14,Soft);
            preset=Combo(h,708,34,208);
            preset.ItemsSource=new[]{"Automático","PlayStation","ABXY","Android"};preset.SelectedIndex=0;
            preset.ToolTip="Escolha um esquema e use Aplicar para ajustar este perfil.";
            defaultMap=Btn(h,"Aplicar",926,33,124,38,()=>{
                if(last.Device==null || last.Native || last.Pad==null)return;
                Profile target=P;
                if(MessageBox.Show(this,"Aplicar “"+preset.SelectedItem+"” ao perfil “"+P.Name+"”? Os botões, eixos e limites serão redefinidos.","Ponte 360",MessageBoxButton.YesNo,MessageBoxImage.Question)!=MessageBoxResult.Yes||target!=P)return;
                var d=Layouts.Default(last.Device,last.Pad,preset.SelectedIndex);P.Bind=d.Bind;P.Axis=d.Axis;P.TriggerButton=d.TriggerButton;
                P.Zero=d.Zero;P.High=d.High;P.Low=d.Low;P.Flip=d.Flip;
                Change(true);Sync();Notice("Esquema aplicado ao perfil "+P.Name+".");
            });
            Canvas card=null;
            for(int j=0;j<21;j++)
            {
                int i=j;
                if(i%7==0)card=Card(h,30+345*(i/7),104,330,420);
                int y=19+i%7*55;
                mapNames[i]=Txt(card,i<15?Profile.Names[i]:analogNames[i-15],19,y+6,77,15,White,true);
                mappings[i]=Combo(card,97,y,i<15?161:213);
                mappings[i].SelectionChanged+=delegate{ApplySelection(i);};
                if(i<15)
                {
                    learn[i]=Btn(card,"\uE71E",267,y,43,36,()=>StartLearn(i));
                    learn[i].FontFamily=new System.Windows.Media.FontFamily("Segoe MDL2 Assets");
                    learn[i].ToolTip="Detectar botão para "+Profile.Names[i];
                }
            }
        }
        void SyncMapping()
        {
            PadState pad=last.Pad;
            buttons=pad==null?0:Math.Min(128,pad.Buttons.Length);
            string[] names=pad==null?new string[0]:pad.AxisNames;
            axes=pad==null?0:Math.Min(64,pad.Axes.Length);
            for(int i=0;i<21;i++)
            {
                var c=mappings[i];c.Items.Clear();
                if(i<15)
                {
                    c.Items.Add("Desligado");
                    for(int j=1;j<=buttons;j++)c.Items.Add("Botão "+j);
                    foreach(var hat in new[]{"Direcional ↑","Direcional ↓","Direcional ←","Direcional →"})c.Items.Add(hat);
                    int b=P.Bind[i]; c.SelectedIndex=b>200?buttons+b-200:b<=buttons?b:0;
                }
                else
                {
                    int a=i-15;
                    for(int j=0;j<axes;j++)c.Items.Add("Eixo "+(j+1)+(j<names.Length?"  ·  "+names[j]:"  ·  ausente"));
                    if(i>=19)for(int j=1;j<=buttons;j++)c.Items.Add("Botão "+j);
                    int off=c.Items.Count;
                    c.Items.Add("Desligado");
                    int k=i>=19&&P.TriggerButton[a-4]>0 ? axes+P.TriggerButton[a-4]-1:P.Axis[a]<axes?P.Axis[a]:off;
                    c.SelectedIndex=Math.Min(off,k);
                }
            }
        }
        void ApplySelection(int i)
        {
            int k=mappings[i].SelectedIndex;
            if(updating||k<0)return;
            if(i<15)
            {
                P.Bind[i]=k>buttons?200+k-buttons:k;
                if(P.Bind[i]!=0 && P.Bind.Count(x=>x==P.Bind[i])>1)Notice("A mesma entrada está ligada a dois comandos. Confira as associações.");
            }
            else
            {
                int a=i-15;
                bool off=k==mappings[i].Items.Count-1;
                if(a>=4)P.TriggerButton[a-4]=!off&&k>=axes?k-axes+1:0;
                if(off){P.Axis[a]=64;P.ResetChannel(a);}
                if(k<axes){P.Axis[a]=k;P.ResetChannel(a);P.Flip[a]=a==1||a==3;}
                SyncReverse(a);EnableChannels(last.Pad);
            }
            Change();
        }
        void StartLearn(int i)
        {
            if(learning==i){StopLearn();return;}
            if(last.Pad==null){Notice("Conecte o controle antes de detectar um botão.");return;}
            learning=i;timeout=DateTime.UtcNow.AddSeconds(15);armed=Physical(last.Pad)=="";
            Pause(true);defaultMap.IsEnabled=preset.IsEnabled=false;
            foreach(var b in mappings)b.IsEnabled=false;
            for(int j=0;j<15;j++) { learn[j].IsEnabled=j==i;ColorButton(learn[j],j==i?1:0); }
            learn[i].Content="\uE711";
        }
        void StopLearn()
        {
            if(learning<0)return;
            learn[learning].Content="\uE71E"; ColorButton(learn[learning],0);
            learning=-1;Pause(false);defaultMap.IsEnabled=preset.IsEnabled=true;
            foreach(var b in mappings)b.IsEnabled=true;
            foreach(var b in learn)b.IsEnabled=true;
        }
        void UpdateMapping(Snapshot s)
        {
            PadState p=s.Pad;
            string hit=Physical(p);
            for(int i=0;i<15;i++)mapNames[i].Foreground=B(Profile.Button(p,P.Bind[i])?Mint:White);
            for(int i=0;i<6;i++)
            {
                int pos=15+i;
                string d="";
                if(p!=null&&p.Ready)
                {
                    double v=P.Raw(p,i);
                    d="  "+Math.Round(i<4?v*100:(i==4?s.Data.LT:s.Data.RT)*100.0/255);
                }
                SetText(mapNames[pos],analogNames[i]+d);
            }
            if(learning<0)
            {
                SetText(mapInfo,hit==""?"Escolha um esquema ou use a lupa para identificar cada botão.":"Entrada física     "+hit);
                return;
            }
            if(p==null||DateTime.UtcNow>timeout){StopLearn();Notice("Detecção cancelada.");return;}
            SetText(mapInfo,(armed?"Pressione o botão físico para “"+Profile.Names[learning]+"”.":"Solte os botões para iniciar.")+"    Use Esc para cancelar.");
            if(hit==""){armed=true;return;}
            if(!armed)return;
            int key=Array.FindIndex(p.Buttons,x=>x)+1;
            if(key==0&&p.Hat>=0&&p.Hat%2==0)key=new[]{201,204,202,203}[p.Hat/2];
            if(key<=0||key>128&&key<=200)return;
            int n=learning;StopLearn();
            int other=Array.IndexOf(P.Bind,key);
            if(other>=0&&other!=n)
            {
                P.Bind[other]=P.Bind[n];
                Notice("Entradas trocadas entre "+Profile.Names[n]+" e "+Profile.Names[other]+".");
            }
            else Notice("Comando "+Profile.Names[n]+" associado a "+hit+".");
            P.Bind[n]=key;Change();updating=true;SyncMapping();updating=false;
        }
    }
}
