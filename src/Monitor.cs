using System;
using System.Windows;
using System.Windows.Media;
using System.Windows.Controls;

namespace Ponte
{
    internal sealed partial class Shell
    {
        GamepadView padView;
        TextBlock infoLine,conn,driver,xboxState,inputs,deviceTitle,xboxHeading;
        Border connectionLight,chargeOutline,chargeFill,chargeTip;
        TextBlock chargeText;
        Button xboxBtn,calButton,helpCal;
        ComboBox source;
        bool scanning;
        PadDevice[] shown;
        PadDevice shownActive;
        void BuildMonitor()
        {
            var h=pages[0];
            var c=Card(h,30,26,1020,494);
            for(int x=37;x<603;x+=24) for(int y=93;y<417;y+=24)Box(c,x,y,2,2,"#2C3945",1);
            deviceTitle=Txt(c,"Controle",35,24,260,25,White,true);
            connectionLight=Box(c,305,41,9,9,Mint,5);
            conn=Txt(c,"Conectado",322,34,116,14,Mint,true);
            chargeOutline=Box(c,444,39,24,13,"Transparent",3,Soft);
            chargeTip=Box(c,469,43,2,5,Soft,1);
            chargeFill=Box(c,447,42,18,7,Mint,1);
            chargeText=Txt(c,"Bateria  —",481,34,128,14,Soft,true);
            padView=At(c,new GamepadView(),11,86,600,350);
            infoLine=Txt(c,"Conecte um controle para testar.",25,448,566,15,Soft);
            infoLine.TextAlignment=TextAlignment.Center;
            Box(c,617,40,1,413,Edge,0);
            xboxHeading=Txt(c,"Xbox 360 virtual",657,68,331,27,White,true);
            xboxState=Txt(c,"",658,119,330,15,Mint,true);
            driver=Para(c,"",658,158,324,76,16);
            xboxBtn=Btn(c,"Verificando driver…",658,242,322,52,XboxAction,1);
            xboxBtn.FontSize=16;xboxBtn.IsEnabled=false;
            calButton=Btn(c,"Calibrar controle",658,309,322,50,()=>ShowPage(5));
            calButton.FontSize=16;
            activeLabel=Txt(c,"",657,392,325,14,Soft);
            activeLabel.TextAlignment=TextAlignment.Center;
        }

        TextBlock activeLabel;
        void BuildOptions()
        {
            var h=pages[4];
            var c=Card(h,30,24,500,499);
            Txt(c,"Perfil de jogo",28,24,436,22,White,true);
            Txt(c,"Use ••• para criar uma cópia ou mudar o nome.",29,66,444,15,Soft);
            Box(c,28,170,444,1,Edge,0);
            Txt(c,"Ajustes do controle",28,192,437,22,White,true);
            Txt(c,"As alterações ficam salvas no perfil selecionado.",29,233,444,15,Soft);
            tabs[2]=Btn(c,"Mapeamento",28,281,444,48,()=>ShowPage(2));
            tabs[1]=Btn(c,"Ajustes finos",28,345,444,48,()=>ShowPage(1));
            tabs[3]=Btn(c,"Como usar",28,409,444,48,()=>ShowPage(3),2);
            c=Card(h,550,24,500,235);
            Txt(c,"Controle físico",28,24,438,22,White,true);
            inputs=Txt(c,"",29,66,444,15,Soft);
            source=Combo(c,29,101,381);
            source.SelectionChanged+=delegate{
                if(scanning||source.SelectedIndex<0||engine==null)return;
                var d=source.SelectedItem as PadDevice;
                if(d!=null||source.SelectedIndex==0){engine.Requested=d==null?"":d.Id;engine.Scan=true;}
            };
            var rescan=Btn(c,"\uE72C",420,101,52,36,()=>{if(engine!=null)engine.Scan=true;Notice("Buscando controles conectados…");});
            rescan.FontFamily=new FontFamily("Segoe MDL2 Assets");rescan.ToolTip="Buscar novamente";
            Para(c,"Use a busca automática ou escolha um controle da lista. Cada modelo mantém seus ajustes.",29,157,444,62,15);
            c=Card(h,550,277,500,246);
            Txt(c,"Em segundo plano",28,24,440,22,White,true);
            Para(c,"O X mantém o Ponte 360 funcionando na bandeja do Windows. Para voltar, clique no ícone do controle perto do relógio.",29,69,443,83,15);
            Btn(c,"Sair do Ponte 360",28,156,444,48,ExitPonte);
        }
        static string Physical(PadState p)
        {
            if(p==null||!p.Ready)return "";
            string a="";
            for(int i=0;i<p.Buttons.Length;i++) if(p.Buttons[i])a+=(a.Length==0?"":" + ")+"B"+(i+1);
            if(p.Hat>=0&&p.Hat<8)a+=(a.Length==0?"":" + ")+new[]{"↑","↗","→","↘","↓","↙","←","↖"}[p.Hat];
            return a;
        }
        void ShowBattery(Snapshot s)
        {
            string v=s.Battery;
            bool connected=s.Device!=null;
            bool wired=v=="Com fio",unknown=String.IsNullOrEmpty(v);
            string label=!connected?"":wired?v:unknown?"Bateria  —":"Bateria  "+v;
            if(chargeText.Text==label && chargeText.ToolTip!=null)return;
            SetText(chargeText,label);
            int level=0;
            if(!unknown && !Int32.TryParse(v.TrimEnd('%').TrimStart('≈',' '),out level))
                level=v=="Cheia"?100:v=="Média"?55:v=="Baixa"?20:0;
            string color=unknown||wired?Soft:level<=20?Amber:Mint;
            chargeText.Foreground=chargeOutline.BorderBrush=chargeTip.Background=chargeFill.Background=B(color);
            chargeOutline.Visibility=chargeTip.Visibility=connected&&!wired?Visibility.Visible:Visibility.Hidden;
            chargeFill.Visibility=connected&&!unknown&&!wired&&level>0?Visibility.Visible:Visibility.Hidden;
            chargeFill.Width=Math.Max(1,Math.Min(100,level)*.18);
            chargeText.ToolTip=chargeOutline.ToolTip=unknown?"O controle e o Windows não informaram a carga.":
                wired?"Conexão com fio.":v.StartsWith("≈")?"Carga aproximada, informada por faixas.":"Carga informada pelo controle ou pelo Windows.";
        }
        void UpdateMonitor(Snapshot s)
        {
            if(shown!=s.Options || shownActive!=s.Device || source.SelectedIndex<0 && s.Device!=null)
            {
                scanning=true;
                shownActive=s.Device;
                shown=s.Options;source.ItemsSource=null;source.Items.Clear();
                string requested=engine==null?"":engine.Requested;
                source.Items.Add(s.Device==null?"Automático":"Automático  ·  "+s.Device.Name);
                foreach(PadDevice d in shown)source.Items.Add(d);
                if(requested=="")source.SelectedIndex=0;
                else
                {
                    int pos=Array.FindIndex(shown,d=>d.Id==requested);
                    if(pos<0)source.Items.Add("Aguardando reconexão…");
                    source.SelectedIndex=pos<0?source.Items.Count-1:pos+1;
                }
                scanning=false;
            }
            bool has=s.Device!=null,ready=s.Pad!=null&&s.Pad.Ready;
            string physical=Physical(s.Pad);
            SetText(deviceTitle,has?s.Device.Name:"Controle");
            if(deviceTitle.ToolTip as string!=deviceTitle.Text)deviceTitle.ToolTip=deviceTitle.Text;
            ShowBattery(s);
            SetText(conn,has?"Conectado":"Desconectado");
            conn.Foreground=connectionLight.Background=B(has?Mint:Soft);
            SetText(infoLine,!has?s.Info:!ready?"Aperte um botão para testar.":physical==""?
                "Mova os analógicos ou aperte um botão.":"Entrada     "+physical);
            SetText(inputs,!has?"Aguardando um controle":s.Native?"XInput do Windows  ·  Já compatível com Xbox":s.Pad.Buttons.Length+" botões    ·    "+s.Pad.Axes.Length+" eixos    ·    "+String.Format("{0:X4}:{1:X4}",s.Device.Vid,s.Device.Pid));
            bool editable=has&&!s.Native;
            tabs[1].IsEnabled=tabs[2].IsEnabled=pages[1].IsEnabled=pages[2].IsEnabled=editable;
            profiles.IsEnabled=editProfile.IsEnabled=editable && currentPage!=5 && learning<0;
            calButton.IsEnabled=helpCal.IsEnabled=editable&&!installing;
            SetText(activeLabel,s.Native?"Leitura direta pelo Windows":!has?"":"Perfil   ·   "+P.Name);
            SetText(xboxHeading,s.Native?"Xbox no Windows":"Xbox 360 virtual");
            padView.Set(s.Data);
            if(s.Native)
            {
                SetText(xboxState,"XInput ativo   ·   Jogador "+s.Device.Pid);
                xboxState.Foreground=B(Mint);
                SetText(driver,"O Windows já reconhece este controle como Xbox. Você pode abrir o jogo.");
                xboxBtn.Content="Xbox já ativo";xboxBtn.IsEnabled=false;ColorButton(xboxBtn,2);
                xboxBtn.ToolTip="A emulação é desnecessária para controles XInput.";
                return;
            }
            bool connecting=!installing&&!s.Xbox&&engine!=null&&engine.WantXbox;
            SetText(xboxState,installing?"Instalação em andamento":s.Xbox?(s.Slot>0?"Ativo   ·   Jogador "+s.Slot:"Conectando ao Windows…"):s.HasDriver?"Driver instalado":"Instalação necessária");
            xboxState.Foreground=B(s.Xbox?Mint:s.HasDriver?Soft:Amber);
            SetText(driver,installing?"Confirme o instalador da Nefarius na janela do Windows e aguarde.":
                s.Xbox?(has?"Abra o jogo e deixe o Ponte 360 em segundo plano.":"Conecte um controle para começar. O Xbox virtual já está ativo."):
                s.HasDriver?"Ative o Xbox antes de abrir o jogo na Steam.":"O Xbox precisa do driver ViGEmBus. O instalador já está incluído.");
            string act=installing?"Instalando driver…":connecting?"Conectando Xbox…":s.Xbox?"Desativar Xbox":s.HasDriver?"Ativar Xbox":DriverSetup.Caption;
            if((string)xboxBtn.Content!=act){xboxBtn.Content=act;ColorButton(xboxBtn,s.Xbox?2:1);}
            xboxBtn.IsEnabled=!installing&&!connecting;
            xboxBtn.ToolTip=s.HasDriver?null:"Instala o driver assinado da Nefarius. O Windows pode pedir permissão de administrador.";
        }
        void BuildHelp()
        {
            var c=Card(pages[3],30,24,1020,499);
            Txt(c,"Como jogar com o Ponte 360",38,22,890,25,White,true);
            string[] title={"Conecte o controle","Ative o Xbox","Abra o jogo na Steam"};
            string[] tips={
                "Use USB ou Bluetooth e aperte um botão. Se precisar trocar os botões, abra Mais opções e Mapeamento.",
                "Clique em Ativar Xbox. Se solicitado, confirme a instalação do driver no Windows. Controles XInput já estão prontos.",
                "Quando aparecer o número do jogador, abra o jogo. Se os comandos ficarem duplicados, selecione apenas o Xbox virtual no jogo."
            };
            for(int i=0;i<3;i++)
            {
                int y=90+102*i;
                Box(c,39,y,37,37,Green,19);
                Txt(c,(i+1).ToString(),39,y+5,37,17,Mint,true).TextAlignment=TextAlignment.Center;
                Txt(c,title[i],96,y+1,810,18,White,true);
                Para(c,tips[i],96,y+33,868,60,15);
            }
            Box(c,39,393,942,1,Edge,0);
            Txt(c,"Se o analógico se mover sozinho, refaça a calibração.",39,432,518,15,Soft);
            helpCal=Btn(c,"Calibrar controle",581,420,190,46,()=>ShowPage(5));
            Btn(c,"Voltar ao controle",785,420,196,46,()=>ShowPage(0),1);
        }
    }
}
