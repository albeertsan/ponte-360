using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;
using System.Runtime.InteropServices;

namespace Ponte
{
    internal sealed class Snapshot
    {
        public PadState Pad;
        public PadDevice Device;
        public Frame Data;
        public PadDevice[] Options=new PadDevice[0];
        public string Info="Procurando controles…", Battery;
        public bool Native { get { return Device!=null && Device.IsXbox; } }
        public bool HasDriver, Xbox;
        public int Slot;
    }

    internal sealed class Bridge : IDisposable
    {
        [DllImport("winmm.dll")] static extern uint timeBeginPeriod(uint period);
        [DllImport("winmm.dll")] static extern uint timeEndPeriod(uint period);
        public volatile Snapshot Latest=new Snapshot();
        sealed class Binding { public PadDevice Device; public Profile Profile; }
        sealed class Reading { public PadDevice Device; public string Value; }
        volatile Binding binding;
        volatile Reading charge;
        long checkBattery;
        public void Use(PadDevice d,Profile p)
        {
            binding=d==null?null:new Binding{Device=d,Profile=p.Copy()};
        }
        public volatile bool WantXbox, Paused;
        public volatile string Error;
        public volatile string Requested="";
        public volatile bool Scan;
        private readonly Thread worker;
        private readonly ManualResetEvent stop=new ManualResetEvent(false);
        private XboxOutput xbox;
        private InputReader reader;
        private Frame last;
        private PadDevice active;
        private PadDevice[] devices=new PadDevice[0];
        private bool driver;
        private string message="";
        private long checkDevices,checkBus;

        public Bridge(bool startXbox=false)
        {
            WantXbox=startXbox;
            worker=new Thread(Run){Name="Ponte 360 HID",IsBackground=true};
            worker.Start();
        }
        private void ReleaseInput()
        {
            if(reader!=null){reader.Dispose();reader=null;}
            active=null;charge=null;checkBattery=0;
        }
        private void ReleaseXbox()
        {
            if(xbox!=null){xbox.Dispose();xbox=null;Scan=true;}
            last=new Frame();
        }
        private void Find(long time)
        {
            Scan=false;
            checkDevices=time+1800;
            List<PadDevice> found=InputReader.ListDevices();
            found.RemoveAll(d=>d.IsXbox);
            // Não usar o próprio Xbox virtual como entrada, nem enquanto aguarda uma vaga.
            int slot=xbox==null?0:xbox.Slot;
            if(xbox==null||slot>0)found.AddRange(NativePad.List(slot));
            bool changed=found.Count!=devices.Length;
            for(int i=0;!changed&&i<devices.Length;i++)
                changed=found[i].Id!=devices[i].Id || found[i].Name!=devices[i].Name;
            if(changed)devices=found.ToArray();
            string desired=Requested;
            bool automatic=String.IsNullOrEmpty(desired);
            PadDevice choice=found.Find(d=>d.Id==(automatic&&active!=null?active.Id:desired));
            if(automatic && (choice==null || choice.IsXbox && found.Exists(d=>!d.IsXbox)))
                choice=found.Count==0?null:found[0];
            if(choice==null || active==null || choice.Id!=active.Id || choice.RawHandle!=active.RawHandle)
            {
                ReleaseInput();
                if(choice!=null)
                {
                    found.Remove(choice);found.Insert(0,choice);
                    foreach(PadDevice candidate in found)
                    {
                        try
                        {
                            if(!candidate.IsXbox)reader=new InputReader(candidate);
                            active=candidate;
                            break;
                        }
                        catch(Exception ex)
                        {
                            Trace.WriteLine(ex.Message);
                            if(!automatic)throw;
                        }
                    }
                    if(active==null){message="Sem acesso ao controle. Tentando reconectar…";return;}
                }
            }
            message=active!=null?"":automatic?"Conecte um controle por USB ou Bluetooth.":"Reconecte o controle ou escolha outro em Mais opções.";
        }
        string Battery(PadState p,long time)
        {
            if(p==null||active==null)return null;
            if(p.BatteryPercent.HasValue)
                return (SonyReports.Model(active.Vid,active.Pid)==null?"":"≈ ")+p.BatteryPercent.Value+"%";
            if(time>=checkBattery)
            {
                checkBattery=time+45000;
                var sample=new Reading{Device=active};
                ThreadPool.QueueUserWorkItem(delegate{
                    try
                    {
                        if(sample.Device.IsXbox)sample.Value=NativePad.Charge(sample.Device);
                        else
                        {
                            int? level=BatteryReader.Read(sample.Device.Id);
                            if(level.HasValue)sample.Value=level.Value+"%";
                        }
                    }
                    catch(Exception ex){Trace.WriteLine(ex.Message);}
                    if(sample.Device==active)charge=sample;
                });
            }
            var previous=charge;
            return previous!=null && previous.Device==active ? previous.Value : null;
        }
        private void Tick(long time)
        {
            if(time>=checkBus||Scan)
            {
                driver=XboxOutput.DriverPresent;
                checkBus=time+3000;
                if(xbox!=null&&!driver){WantXbox=false;ReleaseXbox();Error="O driver do Xbox ficou indisponível.";}
            }
            PadState p=null;
            try
            {
                if(Scan||((active==null || active.IsXbox && String.IsNullOrEmpty(Requested)) && time>=checkDevices)) Find(time);
                if(active!=null)
                {
                    if(active.IsXbox) { WantXbox=false;p=NativePad.Poll(active); }
                    else p=reader.Poll();
                }
            }
            catch(Exception ex)
            {
                message="Falha de leitura. Tentando reconectar…";
                Trace.WriteLine(ex.Message); ReleaseInput(); checkDevices=time+1400;
            }
            var selected=binding;
            // Saída neutra desde a desconexão até o perfil do novo controle estar pronto.
            Frame preview=selected!=null && selected.Device==active?selected.Profile.Map(p):new Frame();
            Frame output=Paused?new Frame():preview;
            if(!WantXbox || active!=null&&active.IsXbox) ReleaseXbox();
            else
            {
                try
                {
                    if(xbox==null){xbox=new XboxOutput();Scan=true;}
                    if(!last.Same(output))
                    {
                        xbox.Send(output.Keys,output.LX,output.LY,output.RX,output.RY,output.LT,output.RT);
                        last=output;
                    }
                }
                catch(Exception ex){WantXbox=false; ReleaseXbox(); Error=ex.Message;}
            }
            Latest=new Snapshot{Options=devices,Pad=p,Device=active,Data=preview,Info=message,HasDriver=driver,Battery=Battery(p,time),
                Xbox=xbox!=null,Slot=xbox==null?0:xbox.Slot};
        }
        private void Run()
        {
            Stopwatch sw=Stopwatch.StartNew();
            bool high=false;
            try
            {
                do
                {
                    try { Tick(sw.ElapsedMilliseconds); }
                    catch(Exception ex)
                    {
                        WantXbox=false;
                        ReleaseXbox(); ReleaseInput();
                        Error="Falha na comunicação. "+ex.Message; Latest=new Snapshot();
                        if(stop.WaitOne(1200))break;
                    }
                    bool fast=xbox!=null && active!=null;
                    if(fast!=high)
                    {
                        if(fast) high=timeBeginPeriod(1)==0;
                        else { timeEndPeriod(1); high=false; }
                    }
                }while(!stop.WaitOne(high?5:active!=null?10:80));
            }
            finally
            {
                ReleaseXbox(); ReleaseInput();
                if(high)timeEndPeriod(1);
            }
        }
        public void Dispose()
        {
            stop.Set(); if(worker.Join(1800))stop.Dispose();
        }
    }
}
