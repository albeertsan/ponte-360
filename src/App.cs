using System;
using System.Text;
using System.IO;
using System.Linq;
using System.Threading;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Media;
using System.Windows.Markup;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Threading;
using System.Windows.Media.Imaging;
using System.Globalization;
using System.Collections.Generic;
using Microsoft.Win32;

[assembly:AssemblyTitle("Ponte 360")]
[assembly:AssemblyProduct("Ponte 360")]
[assembly:AssemblyDescription("Calibração HID e controle Xbox virtual")]
[assembly:AssemblyVersion("1.5.0.0")]
[assembly:DefaultDllImportSearchPaths(DllImportSearchPath.System32)]

namespace Ponte
{
    internal static class Program
    {
        static Assembly client;
        public static Stream FileIn(string name){return Assembly.GetExecutingAssembly().GetManifestResourceStream(name);}
        static Assembly Load(object o, ResolveEventArgs a)
        {
            if(new AssemblyName(a.Name).Name!="Nefarius.ViGEm.Client") return null;
            if(client==null) using(var file=FileIn("client")) using(var buffer=new MemoryStream())
            {
                file.CopyTo(buffer); client=Assembly.Load(buffer.ToArray());
            }
            return client;
        }
        [STAThread] public static int Main(string[] args)
        {
            AppDomain.CurrentDomain.AssemblyResolve+=Load;
            CultureInfo.CurrentCulture=CultureInfo.GetCultureInfo("pt-BR");
            CultureInfo.CurrentUICulture=CultureInfo.CurrentCulture;
            try
            {
                bool first;
                using(var mutex=new Mutex(true,@"Local\Ponte360-4B6BA88F",out first))
                {
                    if(!first){Shell.WakeExisting();return 0;}
                    var app=new Application();
                    using(Stream data=FileIn("theme")) app.Resources=(ResourceDictionary)XamlReader.Load(data);
                    var w=new Shell(false,Array.IndexOf(args,"--xbox")>=0&&XboxOutput.DriverPresent);
                    return app.Run(w);
                }
            }
            catch(Exception ex)
            {
                MessageBox.Show("Não foi possível executar o Ponte 360.\n"+ex.GetBaseException().Message,"Ponte 360",MessageBoxButton.OK,MessageBoxImage.Error);
                return 1;
            }
        }
        internal static void InitTests(){AppDomain.CurrentDomain.AssemblyResolve+=Load;}
    }

    internal sealed partial class Shell : Window
    {
        const string Mint="#63E6BD", White="#F0F5FA", Soft="#A5B6C6", Faint="#869AAE", Coal="#10161E", Amber="#F5C581", Green="#173C38", Surface="#19232D", Edge="#2A3845";
        static SolidColorBrush B(string s){return Paint.B(s);}
        static T At<T>(Canvas host,T el,double x,double y,double w,double h) where T:FrameworkElement
        {
            el.Width=w;el.Height=h;Canvas.SetLeft(el,x);Canvas.SetTop(el,y);host.Children.Add(el);return el;
        }
        static TextBlock Txt(Canvas host,string value,double x,double y,double w,double size=14,string color=White,bool bold=false)
        {
            return At(host,new TextBlock{Text=value,FontSize=size,Foreground=B(color),FontWeight=bold?FontWeights.SemiBold:FontWeights.Normal,TextTrimming=TextTrimming.CharacterEllipsis},x,y,w,Math.Ceiling(size*1.55));
        }
        static TextBlock Para(Canvas host,string value,double x,double y,double w,double h,double size=14,string color=Soft)
        {
            TextBlock t=Txt(host,value,x,y,w,size,color);
            t.TextWrapping=TextWrapping.Wrap;t.Height=h;t.LineHeight=size*1.48;t.TextTrimming=TextTrimming.None;return t;
        }
        static Border Box(Canvas c,double x,double y,double w,double h,string fill,double r=10,string border=null)
        {
            return At(c,new Border{Background=B(fill),CornerRadius=new CornerRadius(r),BorderBrush=border==null?null:B(border),BorderThickness=new Thickness(border==null?0:1)},x,y,w,h);
        }
        static Canvas Card(Canvas c,double x,double y,double w,double h)
        {
            Box(c,x,y,w,h,Surface,16,Edge); return At(c,new Canvas(),x,y,w,h);
        }
        static Button Btn(Canvas c,string name,double x,double y,double w,double h,Action run,int type=0)
        {
            var b=At(c,new Button{Content=name,Padding=new Thickness(5,0,5,0)},x,y,w,h);
            ColorButton(b,type); b.Click+=delegate{run();};return b;
        }
        static void ColorButton(Button b,int type)
        {
            b.Background=B(type==1?Mint:type==2?Green:type==3?"Transparent":"#2B3946");
            b.Foreground=B(type==1?"#0B2C27":type==2?Mint:type==3?Soft:White);
        }
        static ComboBox Combo(Canvas c,double x,double y,double w){return At(c,new ComboBox(),x,y,w,36);}
        static void SetText(TextBlock t,string s){if(t.Text!=s)t.Text=s;}
        static string Percent(byte x){return Math.Round(x*100/255.0)+"%";}
        static string Num(short x){return Math.Round(x*100/32768.0).ToString("0");}
        static string Pair(short x,short y){return "X  "+Num(x)+"     Y  "+Num(y);}
        static void Glyph(TextBlock t){t.FontFamily=new FontFamily("Segoe MDL2 Assets");}
        static void Badge(Canvas c,string glyph,double x,double y)
        {
            Box(c,x,y,38,38,"#203B3B",10);
            var t=Txt(c,glyph,x,y+8,38,17,Mint);t.TextAlignment=TextAlignment.Center;Glyph(t);
        }
        [DllImport("dwmapi.dll")]static extern int DwmSetWindowAttribute(IntPtr hwnd,int key,ref int value,int size);
        static void Dark(Window w)
        {
            w.SourceInitialized+=delegate{
                int v=1; DwmSetWindowAttribute(new WindowInteropHelper(w).Handle,20,ref v,4);
            };
        }
        readonly Canvas screen=new Canvas{Width=1080,Height=682,Background=B(Coal)};
        readonly Canvas[] pages=new Canvas[6];
        readonly Button[] tabs=new Button[5];
        readonly ComboBox profiles;
        readonly Button editProfile;
        readonly TextBlock footer;
        Profiles book;
        PadDevice attached;
        Profile P{get{return book.Active;}}
        public readonly Bridge engine;
        readonly DispatcherTimer paint=new DispatcherTimer();
        readonly DispatcherTimer save=new DispatcherTimer();
        int currentPage;
        bool updating,dirty;
        string note="";
        DateTime noticeUntil;
        Snapshot last=new Snapshot();
        public Shell(bool test=false,bool startXbox=false)
        {
            Title="Ponte 360"; FontFamily=new FontFamily("Segoe UI"); FontSize=14;
            Foreground=B(White);Background=B(Coal);
            WindowStartupLocation=WindowStartupLocation.CenterScreen;
            Width=Math.Min(1100,SystemParameters.WorkArea.Width-16);Height=Math.Min(728,SystemParameters.WorkArea.Height-10);
            MinWidth=Math.Min(820,Width);MinHeight=Math.Min(544,Height);
            Dark(this);
            TextOptions.SetTextFormattingMode(this,TextFormattingMode.Ideal);
            Content=new Viewbox{Child=screen,Stretch=Stretch.Uniform};
            string warning="";
            book=new Profiles();book.Items.Add(new Profile());
            if(test)book=Profiles.Load(out warning);
            else engine=new Bridge(startXbox);
            Box(screen,0,0,1080,82,"#131C25",0);
            Box(screen,0,81,1080,1,Edge,0);
            Box(screen,30,22,38,38,Mint,11);
            var logo=Txt(screen,"\uE7FC",30,27,38,23,"#10312C");Glyph(logo);logo.TextAlignment=TextAlignment.Center;
            Txt(screen,"Ponte 360",78,22,208,25,White,true);
            for(int i=0;i<pages.Length;i++)pages[i]=At(screen,new Canvas(),0,82,1080,547);
            tabs[0]=Btn(screen,"Controle",794,21,105,40,()=>ShowPage(0),2);
            tabs[4]=Btn(screen,"Mais opções",909,21,141,40,()=>ShowPage(4),3);
            BuildOptions();
            profiles=Combo(pages[4],59,125,379);
            editProfile=Btn(pages[4],"•••",449,125,52,36,EditProfile);
            editProfile.ToolTip="Criar, renomear ou excluir um perfil";
            profiles.SelectionChanged+=delegate{
                if(updating||profiles.SelectedIndex<0||profiles.SelectedIndex==book.Current)return;
                book.Current=profiles.SelectedIndex;Change(true);Sync();Notice("Perfil ativo  ·  "+P.Name);
            };
            Box(screen,30,630,1020,1,Edge,0);
            footer=Txt(screen,"",31,646,833,13,Soft);
            Txt(screen,"Ponte 360   /   1.5",887,646,160,13,Faint,true).TextAlignment=TextAlignment.Right;
            BuildMonitor(); BuildCal(); BuildMapping(); BuildHelp(); BuildWizard(); Sync();ShowPage(0);
            if(warning!="")Notice(warning);
            save.Interval=TimeSpan.FromMilliseconds(550);
            save.Tick+=delegate{Flush();};
            paint.Interval=TimeSpan.FromMilliseconds(22);
            paint.Tick+=delegate{
                if(engine==null)return;
                string err=engine.Error;
                if(err!=null){engine.Error=null;Notice(err);}
                Snapshot update=engine.Latest;
                SelectProfile(update);
                if(IsVisible&&WindowState!=WindowState.Minimized)Refresh(update);
            };
            if(!test){InitTray();paint.Start();}
            Closed+=delegate{paint.Stop();Flush();if(engine!=null)engine.Dispose();};
            PreviewKeyDown+=delegate(object sender,KeyEventArgs e){
                if(e.Key==Key.Escape){if(learning>=0)StopLearn();else if(currentPage==5)StopCal();else if(currentPage!=0)ShowPage(currentPage==4?0:4);}
            };
        }
        public void ShowPage(int page)
        {
            if(currentPage!=page){StopLearn();if(currentPage==5)EndWizard();}
            currentPage=page;
            for(int i=0;i<pages.Length;i++)
            {
                pages[i].Visibility=i==page?Visibility.Visible:Visibility.Collapsed;
            }
            ColorButton(tabs[0],page==0||page==5?2:3);
            ColorButton(tabs[4],page!=0&&page!=5?2:3);
            if(page==5)StartWizard();
        }
        void CancelAdjustments()
        {
            StopLearn();
            if(currentPage==5)StopCal();
            Flush();
        }
        void SelectProfile(Snapshot s)
        {
            if(s.Device==attached || (s.Device!=null && s.Pad==null))return;
            CancelAdjustments();
            if(dirty)return;
            if(currentPage==1||currentPage==2)ShowPage(4);
            foreach(Window child in OwnedWindows.Cast<Window>().ToArray())child.Close();
            attached=s.Device;
            last=s;
            string warning="";
            if(attached!=null)book=Layouts.Load(attached,s.Pad,out warning);
            else {book=new Profiles();book.Items.Add(new Profile());}
            preset.SelectedIndex=0;
            Sync();
            engine.Use(attached,P);
            if(warning!="")Notice(warning);
        }
        void Change(bool now=false)
        {
            if(updating)return;
            if(engine!=null){if(attached==null||attached.IsXbox)return;engine.Use(attached,P);}
            dirty=true;save.Stop();
            if(now)Flush();else save.Start();
        }
        void Flush()
        {
            save.Stop();if(!dirty)return;
            try {book.Save();dirty=false;}
            catch(Exception e){Notice("Não foi possível salvar o perfil. "+e.Message);}
        }
        void Notice(string n){note=n;noticeUntil=DateTime.UtcNow.AddSeconds(7);}
        void Sync()
        {
            updating=true;
            profiles.ItemsSource=book.Items.Select(p=>p.Name).ToList();profiles.SelectedIndex=book.Current;
            SyncCal();SyncMapping();updating=false;
        }
        void EditProfile()
        {
            var c=new Canvas{Background=B(Coal)};
            var d=new Window{Owner=this,Title="Perfis do Ponte 360",Content=c,Width=455,Height=302,WindowStartupLocation=WindowStartupLocation.CenterOwner,
                ResizeMode=ResizeMode.NoResize,Background=B(Coal),Foreground=B(White),FontFamily=FontFamily,FontSize=14};
            Dark(d);
            Txt(c,"Perfis de controle",23,14,376,22,White,true);
            Para(c,"Crie um perfil para cada jogo. A cópia mantém os ajustes atuais.",23,57,386,49);
            var name=At(c,new TextBox{Text=P.Name,MaxLength=32,FontSize=15,Foreground=B(White),Background=B(Edge),BorderBrush=B(Faint),Padding=new Thickness(8,5,8,5)},23,115,388,38);
            var msg=Txt(c,"",23,160,392,13,Amber);
            Action<bool> update=copy=>{
                string s=name.Text.Trim();
                if(s==""||book.Items.Any(p=>(copy||p!=P)&&p.Name.Equals(s,StringComparison.OrdinalIgnoreCase)))
                {msg.Text="Digite um nome novo para o perfil.";return;}
                if(copy){book.Items.Add(P.Copy());book.Current=book.Items.Count-1;}
                P.Name=s;Change(true);Sync();d.Close();
            };
            Btn(c,"Criar cópia",285,198,126,38,()=>update(true),1).IsEnabled=book.Items.Count<64;
            Btn(c,"Renomear",160,198,115,38,()=>update(false));
            var del=Btn(c,"Excluir atual",18,198,114,38,()=>{
                if(MessageBox.Show(d,"Excluir o perfil “"+P.Name+"”?","Ponte 360",MessageBoxButton.YesNo,MessageBoxImage.Question)!=MessageBoxResult.Yes)return;
                book.Items.RemoveAt(book.Current);book.Current=0;Change(true);Sync();d.Close();
            },3);del.IsEnabled=book.Items.Count>1;del.Foreground=B("#FF9D96");
            d.Loaded+=delegate{name.Focus();name.SelectAll();};
            d.ShowDialog();
        }
        public void Refresh(Snapshot s)
        {
            if(s.Device!=last.Device||s.Pad!=null && (last.Pad==null||last.Pad.AxisNames.Length!=s.Pad.AxisNames.Length))
            {
                if(currentPage==5&&last.Device!=null&&last.Device!=s.Device)StopCal();StopLearn();
                last=s;
                updating=true;SyncMapping();SyncCal();updating=false;
            }
            UpdateMonitor(s);
            if(currentPage==1)UpdateCal(s);
            if(currentPage==2)UpdateMapping(s);
            if(currentPage==5)UpdateWizard(s);
            SetText(footer,DateTime.UtcNow<noticeUntil?note:currentPage==5||learning>=0?"Comandos em pausa durante o ajuste. Use Esc para cancelar.":
                dirty?"Salvando ajustes…":currentPage==0?"Ao fechar a janela, o Ponte 360 continua na bandeja, ao lado do relógio.":
                "Perfil ativo   ·   "+P.Name);
            last=s;
        }
    }
}
