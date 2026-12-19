using System;
using System.Windows;
using System.Windows.Controls;
using System.Diagnostics;

namespace Ponte
{
    internal sealed partial class Shell
    {
        int wizardStep,hitTriggers,wizardChannels;
        GamepadView guidePad;
        TextBlock guideTitle,guideTip,guideDetail,guideStep;
        Button guideSave,guideCancel;
        Border[] markers=new Border[5];
        Border guideProgress;
        readonly Stopwatch stable=new Stopwatch();
        PadState anchor;
        Profile preview;
        bool skipped;
        static readonly string[] steps={"Solte os controles","Analógico esquerdo","Analógico direito","Gatilhos LT e RT","Confira o resultado"};
        void BuildWizard()
        {
            var c=Card(pages[5],30,26,1020,494);
            Txt(c,"Calibrar controle",34,25,460,24,White,true);
            guidePad=At(c,new GamepadView(),10,91,600,350);
            Box(c,618,40,1,413,Edge,0);
            guideStep=Txt(c,"",659,48,322,13,Mint,true);
            for(int i=0;i<5;i++)markers[i]=Box(c,659+66*i,83,58,5,Edge,3);
            guideTitle=Txt(c,"",658,117,334,24,White,true);
            guideTip=Para(c,"",659,171,325,97,16);
            guideDetail=Txt(c,"",659,274,333,15,Mint,true);
            Box(c,659,313,322,7,"#364552",4);
            guideProgress=Box(c,659,313,0,7,Mint,4);
            guideSave=Btn(c,"Salvar calibração",659,351,322,44,AdvanceWizard,1);
            guideCancel=Btn(c,"Cancelar",659,406,322,38,StopCal,3);
        }
        void StartWizard()
        {
            Pause(true);anchor=null;stable.Reset();
            wizardStep=0;hitTriggers=0;wizardChannels=63;preview=null;cal=null;skipped=false;
            noticeUntil=DateTime.MinValue;
            UpdateWizard(last);
        }
        void EndWizard()
        {
            Pause(false);anchor=null;cal=null;preview=null;stable.Reset();
        }
        void StopCal()
        {
            if(currentPage==5)ShowPage(0);
            Notice("Calibração cancelada. Os ajustes anteriores foram mantidos.");
        }
        void AdvanceWizard()
        {
            if(wizardStep==4&&wizardChannels==0){ShowPage(2);return;}
            if(wizardStep==3)
            {
                skipped=true;FinishSampling();
                return;
            }
            if(wizardStep!=4||preview==null)return;
            if(!HasCalibration())
            {
                ShowPage(0);
                Notice(skipped?"Os ajustes anteriores foram mantidos.":"Teste concluído. Os gatilhos digitais responderam.");
                return;
            }
            book.Items[book.Current]=preview;Change(true);
            ShowPage(0);Sync();
            if(!dirty)Notice("Calibração salva em "+P.Name+". Pode jogar!");
        }
        void FinishSampling()
        {
            preview=cal.Result();
            if(skipped)for(int i=4;i<6;i++)
            {
                preview.Low[i]=P.Low[i];preview.High[i]=P.High[i];preview.Zero[i]=P.Zero[i];preview.Flip[i]=P.Flip[i];
            }
            wizardStep=4;
        }

        // Bits 0..3 represent the stick axes. Bits 4 and 5 also accept digital triggers.
        int AvailableChannels(PadState pad)
        {
            int mask=0;
            for(int i=0;i<4;i++)if(AnalogPresent(pad,i))mask|=1<<i;
            for(int i=0;i<2;i++)if(TriggerPresent(pad,i))mask|=1<<(i+4);
            return mask;
        }
        bool HasCalibration()
        {
            if((wizardChannels&15)!=0)return true;
            for(int i=0;!skipped&&i<2;i++)
                if((wizardChannels&(16<<i))!=0&&P.TriggerButton[i]==0)return true;
            return false;
        }
        bool IncludeStep(int step)
        {
            if(step==4)return true;
            if(step==0)return wizardChannels!=0;
            return (wizardChannels&(3<<(2*(step-1))))!=0;
        }
        void NextSample()
        {
            do { wizardStep++; } while(!IncludeStep(wizardStep));
            if(wizardStep==4)FinishSampling();
        }
        void Indicate(string title,string instruction,string detail,double fraction,int bits)
        {
            int current=0,total=0;
            for(int i=0;i<5;i++)if(IncludeStep(i)){total++;if(i<=wizardStep)current++;}
            SetText(guideStep,"ETAPA "+current+" DE "+total);
            SetText(guideTitle,title); SetText(guideTip,instruction); SetText(guideDetail,detail);
            double stride=330.0/total;
            for(int i=0;i<5;i++)
            {
                markers[i].Visibility=i<total?Visibility.Visible:Visibility.Collapsed;
                if(i>=total)continue;
                Canvas.SetLeft(markers[i],659+stride*i);
                markers[i].Width=stride-8;
                markers[i].Background=B(i<current?Mint:"#394956");
            }
            guideProgress.Width=Math.Min(1,Math.Max(0,fraction))*322;
            guideSave.Visibility=wizardStep>=3?Visibility.Visible:Visibility.Collapsed;
            guideSave.Content=wizardStep==3?(wizardChannels>>4==3?"Pular gatilhos":"Pular gatilho"):
                wizardChannels==0?"Abrir mapeamento":HasCalibration()?"Salvar calibração":"Concluir";
            ColorButton(guideSave,wizardStep==3?0:1);
            guidePad.FocusStep(wizardStep,bits);
        }
        bool Centered(PadState p)
        {
            bool moved=anchor==null;
            for(int i=0;i<6;i++)
            {
                if((wizardChannels&(1<<i))==0)continue;
                if(i>=4&&P.TriggerButton[i-4]>0)
                {
                    if(Profile.Button(p,P.TriggerButton[i-4])){anchor=null;stable.Reset();return false;}
                    continue;
                }
                double a=P.Raw(p,i);
                if(i<4&&Math.Abs(a)>.45){anchor=null;stable.Reset();return false;}
                if(!moved&&Math.Abs(a-P.Raw(anchor,i))>.065)moved=true;
            }
            if(moved){anchor=p;stable.Restart();}
            return true;
        }
        void UpdateWizard(Snapshot s)
        {
            PadState p=s.Pad;
            guidePad.Set(preview==null?s.Data:preview.Map(p));
            if(p==null||!p.Ready)
            {
                anchor=null;stable.Reset();
                if(wizardStep>0){StopCal();return;}
                Indicate(p==null?"Ligue o controle":"Aperte um botão",p==null?
                    "Conecte o controle por cabo ou Bluetooth. Vamos começar assim que ele responder.":
                    "Aperte e solte um botão do controle. Depois, deixe o controle em repouso.",
                    "Aguardando o controle…",0,0);
                return;
            }
            if(wizardStep==0)
            {
                wizardChannels=AvailableChannels(p);
                if(wizardChannels==0)
                {
                    wizardStep=4;
                    Indicate("Sem eixos mapeados","Confira as entradas em Mapeamento. Se o controle só tiver botões, você pode jogar sem calibrar.",
                        "Nenhum analógico ou gatilho disponível.",0,0);
                    return;
                }
                bool centered=Centered(p);
                double elapsed=stable.Elapsed.TotalSeconds/1.5;
                Indicate(steps[0],"Deixe o controle em repouso por um instante. O assistente só vai pedir os movimentos disponíveis.",
                    centered?"Medindo a posição de repouso…":"Solte o controle ou confira o mapeamento.",elapsed,0);
                if(elapsed<1||!centered)return;
                cal=new Calibration(P,p);NextSample();
            }
            if(wizardChannels==0)return;
            if(wizardStep==1||wizardStep==2)
            {
                int pair=(wizardStep-1)*2;
                bool x=(wizardChannels&(1<<pair))!=0,y=(wizardChannels&(2<<pair))!=0;
                if(x)cal.SampleRange(p,pair,1);
                if(y)cal.SampleRange(p,pair+1,1);
                int bits=0;
                if(y&&cal.Reached(pair+1,false))bits|=1;
                if(x&&cal.Reached(pair,true))bits|=2;
                if(y&&cal.Reached(pair+1,true))bits|=4;
                if(x&&cal.Reached(pair,false))bits|=8;
                int count=0;for(int i=0;i<4;i++)if((bits&(1<<i))!=0)count++;
                int total=x&&y?4:2;
                string movement=x&&y?"Gire o analógico destacado em um círculo grande até preencher os quatro pontos.":
                    x?"Mova o analógico até a esquerda e depois até a direita.":"Mova o analógico até em cima e depois até embaixo.";
                Indicate(steps[wizardStep],count<total?movement:"Agora solte o analógico para avançar.",
                    count+" de "+total+" direções",count/(double)total,bits|(x?0:10)|(y?0:5));
                if(count<total||(x&&!cal.Released(p,pair))||(y&&!cal.Released(p,pair+1)))return;
                NextSample();
                if(wizardStep<3)return;
            }
            if(wizardStep==3)
            {
                int needed=wizardChannels>>4;
                bool released=true;
                for(int i=0;i<2;i++)
                {
                    if((needed&(1<<i))==0)continue;
                    int b=P.TriggerButton[i];
                    if(b==0)cal.SampleRange(p,i+4,1);
                    bool down=b>0?Profile.Button(p,b):cal.TriggerReached(i+4);
                    if(down)hitTriggers|=1<<i;
                    if(b>0?down:!cal.Released(p,i+4))released=false;
                }
                string name=needed==3?"LT e RT":needed==1?"LT":"RT";
                string left=(hitTriggers&1)!=0?"✓ LT":"○ LT",right=(hitTriggers&2)!=0?"✓ RT":"○ RT";
                Indicate(needed==3?steps[3]:"Gatilho "+name,hitTriggers==needed?"Solte "+name+" para avançar.":
                    "Aperte "+name+" até o fim e solte. Se preferir, pule esta etapa para manter os ajustes atuais.",
                    needed==3?left+"        "+right:needed==1?left:right,
                    hitTriggers==needed?1:hitTriggers==0?0:.5,hitTriggers|(3^needed));
                if(hitTriggers==needed&&released)FinishSampling();
                else return;
            }
            Indicate(steps[4],HasCalibration()?"Teste os movimentos no desenho. Se estiver tudo certo, salve a calibração.":
                "O teste terminou. Você pode conferir os comandos no desenho antes de concluir.",
                skipped?"Ajustes de gatilhos mantidos.":HasCalibration()?"Eixos disponíveis calibrados.":"Teste de gatilhos concluído.",1,3);
        }
    }
}
