using System;
using System.IO;
using Ponte;

static class ProfileTest
{
    static int checks;
    static void Check(bool value,string title)
    {
        if (!value) throw new Exception("FAILED: "+title);
        checks++;
    }

    static void Invalid(Action action,string title)
    {
        bool invalid = false;
        try { action(); } catch (InvalidOperationException) { invalid = true; }
        Check(invalid, title);
    }

    static PadState Pad()
    {
        return new PadState { Ready=true, Hat=-1, Buttons=new bool[16], Axes=new double[] {0,0,0,0,-1,-1} };
    }

    static void Digital()
    {
        var p = new Profile();
        var pad = Pad();
        Check(p.Valid(),"default profile");
        Check(p.Map(pad).Same(new Frame()),"neutral");
        Check(p.Map(null).Same(new Frame()),"detached");
        pad.Buttons[0]=true;
        pad.Axes[3]=1;
        pad.Ready=false;
        Check(p.Map(pad).Same(new Frame()),"pending");
        pad=Pad();
        var sources = new[] {1,2,4,5,7,8,14,15,11,12,13};
        var expected = new[] {4096,8192,16384,32768,256,512,64,128,32,16,1024};
        for(int i=0;i<sources.Length;i++)
        {
            int source=sources[i]-1;
            pad.Buttons[source]=true;
            Check(p.Map(pad).Keys==expected[i],"digital "+i);
            pad.Buttons[source]=false;
        }
        var hats = new[] {1,9,8,10,2,6,4,5};
        for(int i=0;i<hats.Length;i++)
        {
            pad.Hat=i;
            Check(p.Map(pad).Keys==hats[i],"direction "+i);
        }
        pad.Hat=-1;
        p.Bind[0]=0;
        p.Bind[1]=1;
        pad.Buttons[0]=true;
        Check(p.Map(pad).Keys==8192,"remap digital");
        p.Bind[11]=1; p.Bind[12]=1; p.Bind[13]=1; p.Bind[14]=1;
        Check(p.Map(pad).Keys==8192,"cancel opposites");
        p.TriggerButton[0]=1;
        p.TriggerButton[1]=16;
        Check(p.Map(pad).LT==255 && p.Map(pad).RT==0,"digital triggers");
        pad.Buttons[15]=true;
        Check(p.Map(pad).RT==255,"digital trigger 16");
        pad.Buttons=new bool[0]; pad.Axes=new double[0];
        Check(p.Map(pad).Same(new Frame()),"missing controls");
        Console.WriteLine("Digital: {0} checks passed",checks);
    }

    static void Analog()
    {
        int start=checks;
        var p = new Profile();
        var pad = Pad();
        pad.Axes=new double[]{.06,.06,0,-.09,-.94,-1};
        Check(p.Map(pad).Same(new Frame()),"radial and trigger dead zones");
        pad.Axes=new double[]{1,0,0,1,-1,1};
        var f=p.Map(pad);
        Check(f.LX==32767 && f.LY==0 && f.RX==0 && f.RY==-32768 && f.LT==0 && f.RT==255,"extremes");
        pad.Axes=new double[]{0,-1,-1,0,1,-1};
        f=p.Map(pad);
        Check(f.LX==0 && f.LY==32767 && f.RX==-32768 && f.RY==0 && f.LT==255 && f.RT==0,"extremes 2");
        pad.Axes=new double[]{.55,0,0,.55,.04,.04};
        f=p.Map(pad);
        Check(Math.Abs(f.LX-16384)<=1 && Math.Abs(f.RY+16384)<=1,"middle sticks");
        Check(Math.Abs(f.LT-128)<=1 && f.LT==f.RT,"middle triggers");
        p.Sens[0]=200; p.Sens[1]=50;
        Check(p.Map(pad).LX>f.LX && p.Map(pad).RY>f.RY,"sensitivity");
        p.Axis[0]=3; p.Axis[3]=0;
        p.Flip[0]=true; p.Flip[3]=false; p.Flip[4]=true;
        pad.Axes=new double[]{-1,0,0,-1,1,1};
        f=p.Map(pad);
        Check(f.LX==32767 && f.RY==-32768 && f.LT==0 && f.RT==255,"axis swap/invert");
        p=new Profile();
        pad.Axes=new double[]{1,1,0,0,-1,-1};
        f=p.Map(pad);
        Check(Math.Abs(f.LX-23170)<=1 && Math.Abs(f.LY+23170)<=1,"diagonal normalization");
        pad=Pad();
        int lastX=-32768,lastT=0;
        bool monotonic=true;
        for(int i=0;i<256;i++)
        {
            pad.Axes[0]=pad.Axes[4]=2.0*i/255-1;
            f=p.Map(pad);
            if(f.LX<lastX || f.LT<lastT) monotonic=false;
            lastX=f.LX; lastT=f.LT;
        }
        Check(monotonic && lastX==32767 && lastT==255,"8-bit monotonic range");
        Console.WriteLine("Analog: {0} checks passed",checks-start);
    }

    static void Calibrate()
    {
        int start=checks;
        var p = new Profile();
        var pad=Pad();
        Invalid(delegate {new Calibration(p,null);},"calibration disconnected");
        pad.Ready=false;
        Invalid(delegate {new Calibration(p,pad);},"calibration pending");
        pad.Ready=true;
        pad.Axes[1]=.65;
        Invalid(delegate {new Calibration(p,pad);},"off center");
        double[] center=new double[]{.08,-.08,.04,-.12,-.95,.95};
        pad.Axes=center;
        var c = new Calibration(p,pad);
        Check(c.Count==0,"starting count");
        pad.Axes=new double[]{-.65,-.9,-.85,-.75,.85,-.8};
        c.Sample(pad);
        Invalid(delegate {c.Result();},"incomplete");
        pad.Axes=new double[]{.85,.78,.8,.82,.85,-.8};
        c.Sample(pad);
        Check(c.Count==4 && c.Full(4) && c.Full(5),"complete");
        Profile tuned=c.Result();
        Check(tuned.Valid() && !tuned.Flip[4] && tuned.Flip[5],"trigger orientation");
        Check(p.Zero[0]==0 && !p.Flip[5],"unchanged base");
        pad.Axes=center;
        Check(tuned.Map(pad).Same(new Frame()),"calibrated neutral");
        pad.Axes=(double[])center.Clone();
        pad.Axes[0]=.85; pad.Axes[3]=-.75; pad.Axes[4]=.85; pad.Axes[5]=-.8;
        var f=tuned.Map(pad);
        Check(f.LX==32767 && f.RY==32767 && f.LT==255 && f.RT==255,"calibrated full range");
        Console.WriteLine("Calibration: {0} checks passed",checks-start);
    }

    static void Files()
    {
        int start=checks;
        string root=Path.GetDirectoryName(typeof(ProfileTest).Assembly.Location);
        Profiles.FilePath=Path.Combine(root,"inputtest-"+Guid.NewGuid().ToString("N")+".xml");
        string path=Profiles.FilePath;
        try
        {
            string warning;
            var store=Profiles.Load(out warning);
            Check(store.Items.Count==1 && store.Active.Valid() && warning=="","new store");
            var copy=store.Active.Copy();
            copy.Name="Jogo Á <&>";
            copy.Axis[3]=1; copy.Bind[0]=8; copy.Low[0]=-.85; copy.Zero[0]=.08;
            copy.High[0]=.9; copy.Flip[2]=true; copy.Sens[1]=150; copy.Dead[2]=10; copy.TriggerButton[0]=9;
            store.Items.Add(copy);store.Current=1;
            store.Save();
            store=Profiles.Load(out warning);
            Check(warning=="" && store.Items.Count==2 && store.Current==1 && store.Active.Name==copy.Name,"XML profiles");
            var q=store.Active;
            Check(q.Axis[3]==1 && q.Bind[0]==8 && q.Low[0]==-.85 && q.Zero[0]==.08 && q.High[0]==.9 &&
                q.Flip[2] && q.Sens[1]==150 && q.Dead[2]==10 && q.TriggerButton[0]==9,"XML values");
            Check(store.Items[0].Bind[0]==1 && store.Items[0].Low[0]==-1 && store.Items[0].Dead[2]==4,"copy isolation");
            store.Current=0; store.Save();
            store.Active.Name="Último"; store.Save();
            Check(Profiles.Load(out warning).Active.Name=="Último" && File.Exists(path+".bak"),"replace twice");
            var bad=store.Active.Copy();bad.Low[0]=double.NaN;Check(!bad.Valid(),"NaN");
            bad=store.Active.Copy(); bad.Bind[0]=200; Check(!bad.Valid(),"bad button");
            bad=store.Active.Copy(); bad.Dead=new int[2]; Check(!bad.Valid(),"bad length");
            bad=store.Active.Copy(); bad.Zero[0]=.99; Check(!bad.Valid(),"bad center");
            store.Active.Sens[0]=300;
            store.Save();
            Check(Profiles.Load(out warning).Active.Valid() && warning!="","invalid settings fallback");
            store.Active.Sens[0]=100;store.Current=8;store.Save();
            Check(Profiles.Load(out warning).Active.Valid() && warning!="","invalid index fallback");
            File.WriteAllText(path,"<Profiles>");
            Check(Profiles.Load(out warning).Active.Valid() && warning!="","truncated XML fallback");
            File.WriteAllText(path,"<!DOCTYPE Profiles [<!ENTITY test 'text'>]><Profiles/>");
            Check(Profiles.Load(out warning).Active.Valid() && warning!="","DTD rejected");
        }
        finally
        {
            if(File.Exists(path)) File.Delete(path);
            if(File.Exists(path+".bak")) File.Delete(path+".bak");
        }
        Console.WriteLine("Persistence/validation: {0} checks passed",checks-start);
    }

    static void Main()
    {
        Digital(); Analog(); Calibrate(); Files();
        Console.WriteLine("PASS {0} checks",checks);
    }
}
