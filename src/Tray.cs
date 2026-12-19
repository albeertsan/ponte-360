using System;
using System.ComponentModel;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Threading;
using Forms = System.Windows.Forms;
using Drawing = System.Drawing;

namespace Ponte
{
    internal sealed partial class Shell
    {
        const string WakeName = "Ponte360.4B6BA88F.Restore";
        [DllImport("user32.dll", CharSet=CharSet.Unicode)]
        static extern int RegisterWindowMessage(string name);
        [DllImport("user32.dll", CharSet=CharSet.Unicode)]
        static extern bool PostMessage(IntPtr target, int message, IntPtr wParam, IntPtr lParam);

        // A janela WPF continua recebendo mensagens mesmo oculta. O único
        // comando entre processos é mostrar a janela, sem argumentos externos.
        internal static void WakeExisting()
        {
            int message=RegisterWindowMessage(WakeName);
            if(message!=0)PostMessage(new IntPtr(0xffff),message,IntPtr.Zero,IntPtr.Zero);
        }

        int wakeMessage;
        HwndSource traySource;
        Forms.NotifyIcon tray;
        Forms.ContextMenu trayMenu;
        Drawing.Icon trayIcon;
        bool exiting, endingSession, trayExplained;
        WindowState restoreState=WindowState.Normal;
        readonly DispatcherTimer trayDelay=new DispatcherTimer();
        Canvas trayNotice;

        IntPtr TrayHook(IntPtr hwnd,int message,IntPtr wp,IntPtr lp,ref bool handled)
        {
            if(message==0x0219 && engine!=null)engine.Scan=true; // WM_DEVICECHANGE
            if(message==wakeMessage && wakeMessage!=0)
            {
                handled=true;
                Dispatcher.BeginInvoke(new Action(RestorePonte));
            }
            // Se o Windows cancelar o desligamento, voltar ao comportamento normal.
            if(message==0x0016 && wp==IntPtr.Zero)endingSession=false; // WM_ENDSESSION
            return IntPtr.Zero;
        }

        void InitTray()
        {
            wakeMessage=RegisterWindowMessage(WakeName);
            SourceInitialized+=delegate{
                traySource=HwndSource.FromHwnd(new WindowInteropHelper(this).Handle);
                traySource.AddHook(TrayHook);
            };
            Application.Current.SessionEnding+=TraySessionEnding;
            Closed+=delegate{
                exiting=true;
                trayDelay.Stop();
                Application.Current.SessionEnding-=TraySessionEnding;
                if(traySource!=null && !traySource.IsDisposed)traySource.RemoveHook(TrayHook);
                tray.Visible=false;
                tray.Dispose();
                trayMenu.Dispose();
                trayIcon.Dispose();
            };
            trayIcon=Drawing.Icon.ExtractAssociatedIcon(Assembly.GetExecutingAssembly().Location)
                     ?? (Drawing.Icon)Drawing.SystemIcons.Application.Clone();
            trayMenu=new Forms.ContextMenu();
            trayMenu.MenuItems.Add("Abrir Ponte 360",delegate{Dispatcher.BeginInvoke(new Action(RestorePonte));});
            var xbox=trayMenu.MenuItems.Add("Ativar Xbox",delegate{
                if(!installing && engine!=null && XboxOutput.DriverPresent)XboxAction();
            });
            trayMenu.Popup+=delegate{
                xbox.Text=engine!=null && engine.WantXbox?"Desativar Xbox":"Ativar Xbox";
                xbox.Enabled=engine!=null && !engine.Latest.Native && !installing && XboxOutput.DriverPresent;
            };
            trayMenu.MenuItems.Add("-");
            trayMenu.MenuItems.Add("Sair do Ponte 360",delegate{Dispatcher.BeginInvoke(new Action(ExitPonte));});
            tray=new Forms.NotifyIcon{
                Icon=trayIcon, Text="Ponte 360  •  Clique para abrir", ContextMenu=trayMenu, Visible=true
            };
            tray.MouseClick+=delegate(object sender,Forms.MouseEventArgs e){
                if(e.Button==Forms.MouseButtons.Left)Dispatcher.BeginInvoke(new Action(RestorePonte));
            };
            tray.BalloonTipClicked+=delegate{Dispatcher.BeginInvoke(new Action(RestorePonte));};

            trayDelay.Interval=TimeSpan.FromMilliseconds(2000);
            trayDelay.Tick+=delegate{HideToTray();};
            PreviewMouseDown+=delegate{CancelTrayDelay();};
            StateChanged+=delegate{
                if(WindowState==WindowState.Minimized)CancelAdjustments();
                else restoreState=WindowState;
            };
            Closing+=TrayClosing;
        }

        void TraySessionEnding(object sender,SessionEndingCancelEventArgs e)
        {
            endingSession=true;
            CancelTrayDelay();
        }

        void TrayClosing(object sender,CancelEventArgs e)
        {
            if(exiting || endingSession || Dispatcher.HasShutdownStarted)return;
            e.Cancel=true;
            CancelAdjustments();
            if(trayExplained || !IsVisible || WindowState==WindowState.Minimized)
            {
                // Não alterar a visibilidade durante o evento Closing do WPF.
                Dispatcher.BeginInvoke(new Action(HideToTray));
                return;
            }
            trayExplained=true;
            trayNotice=At(screen,new Canvas{IsHitTestVisible=false},0,0,1080,682);
            Panel.SetZIndex(trayNotice,1000);
            Box(trayNotice,0,0,1080,682,"#A0091017",0);
            var c=Card(trayNotice,255,266,570,150);
            Badge(c,"\uE7FC",24,25);
            Txt(c,"O Ponte 360 continua em segundo plano",78,24,474,22,White,true);
            Para(c,"Abra pelo ícone perto do relógio. Para encerrar, clique com o botão direito no ícone e escolha “Sair do Ponte 360”.",79,68,464,70,15);
            trayDelay.Start();
        }

        void CancelTrayDelay()
        {
            if(trayNotice==null)return;
            trayDelay.Stop();
            screen.Children.Remove(trayNotice);
            trayNotice=null;
        }

        void HideToTray()
        {
            CancelTrayDelay();
            if(exiting || endingSession || !IsVisible)return;
            CancelAdjustments();
            paint.Interval=TimeSpan.FromMilliseconds(220);
            Hide();
            tray.ShowBalloonTip(4500,"Ponte 360 em segundo plano",
                "Clique no ícone perto do relógio para abrir. Para encerrar, use o botão direito e escolha “Sair do Ponte 360”.",
                Forms.ToolTipIcon.Info);
        }

        void RestorePonte()
        {
            if(exiting || endingSession)return;
            CancelTrayDelay();
            if(!IsVisible)Show();
            if(WindowState==WindowState.Minimized)WindowState=restoreState;
            paint.Interval=TimeSpan.FromMilliseconds(22);paint.Start();
            foreach(Window child in OwnedWindows)
                if(child.IsVisible){child.Activate();return;}
            Activate();
        }

        void ExitPonte()
        {
            if(exiting)return;
            exiting=true;
            CancelTrayDelay();
            Close();
        }
    }
}
