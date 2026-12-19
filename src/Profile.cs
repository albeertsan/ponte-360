using System;
using System.IO;
using System.Xml;
using System.Xml.Serialization;
using System.Collections.Generic;

namespace Ponte
{
    public struct Frame
    {
        public ushort Keys;
        public short LX, LY, RX, RY;
        public byte LT, RT;
        public bool Same(Frame f) { return Keys == f.Keys && LX == f.LX && LY == f.LY && RX == f.RX && RY == f.RY && LT == f.LT && RT == f.RT; }
    }

    public sealed class Profile
    {
        // Digital sources: 0 for unbound, 1..128 physical buttons, 201..204 hat.
        public static readonly string[] Names = { "A","B","X","Y","LB","RB","LS","RS","Back","Start","Guia","Cima","Baixo","Esquerda","Direita" };
        public static readonly ushort[] Masks = { 0x1000,0x2000,0x4000,0x8000,0x100,0x200,0x40,0x80,0x20,0x10,0x400,1,2,4,8 };
        public string Name = "Padrão";
        public int[] Bind = {1,2,4,5,7,8,14,15,11,12,13,201,202,203,204};
        // Analog sources are indexed from 0. Triggers can also use a button.
        public int[] Axis = {0,1,2,3,4,5};
        public bool[] Flip = {false,true,false,true,false,false};
        public int[] TriggerButton = {0,0};
        public double[] Zero = {0,0,0,0,-1,-1};
        public double[] Low = {-1,-1,-1,-1,-1,-1};
        public double[] High = {1,1,1,1,1,1};
        public int[] Dead = {10,10,4};
        public int[] Sens = {100,100};

        public Profile Copy()
        {
            Profile p=(Profile)MemberwiseClone();
            p.Bind=(int[])Bind.Clone(); p.Axis=(int[])Axis.Clone(); p.Flip=(bool[])Flip.Clone();
            p.TriggerButton=(int[])TriggerButton.Clone(); p.Zero=(double[])Zero.Clone(); p.Low=(double[])Low.Clone();
            p.High=(double[])High.Clone(); p.Dead=(int[])Dead.Clone(); p.Sens=(int[])Sens.Clone();
            return p;
        }

        static bool Has(Array x,int n){return x!=null && x.Length==n;}
        public bool Valid()
        {
            if(String.IsNullOrWhiteSpace(Name)||Name.Length>32||!Has(Bind,15)||!Has(Axis,6)||!Has(Flip,6)||
                !Has(TriggerButton,2)||!Has(Zero,6)||!Has(Low,6)||!Has(High,6)||!Has(Dead,3)||!Has(Sens,2)) return false;
            foreach(int b in Bind) if(b<0 || (b>128 && (b<201 || b>204))) return false;
            foreach(int b in TriggerButton) if(b<0||b>128) return false;
            foreach(int a in Axis) if(a<0 || a>64) return false; // 64 = desligado
            foreach(int d in Dead) if(d<0||d>60) return false;
            foreach(int s in Sens) if(s<40||s>200) return false;
            for(int i=0;i<6;i++)
            {
                if(!(Low[i]>=-1 && High[i]<=1 && High[i]-Low[i]>=.1 && Zero[i]>=-1 && Zero[i]<=1))return false;
                if(i<4 && (Zero[i]-Low[i]<.05||High[i]-Zero[i]<.05))return false;
            }
            return true;
        }

        public void ResetChannel(int i)
        {
            Zero[i]=i<4?0:-1; Low[i]=-1; High[i]=1;
        }
        public static bool Button(PadState p,int b)
        {
            if(p==null || !p.Ready) return false;
            if(b>=1 && b<=128 && b<=p.Buttons.Length) return p.Buttons[b-1];
            int h=p.Hat;
            if(h<0||h>7) return false;
            switch(b)
            {
                case 201: return h==7||h<=1;
                case 202: return h>=3&&h<=5;
                case 203: return h>=5;
                case 204: return h>=1&&h<=3;
                default: return false;
            }
        }
        public double Raw(PadState p,int i)
        {
            int a=Axis[i];
            if(p==null||!p.Ready||a>=64||a>=p.Axes.Length) return Zero[i];
            return Math.Max(-1,Math.Min(1,p.Axes[a]));
        }
        double Centered(PadState p,int i)
        {
            double x=Raw(p,i)-Zero[i];
            x/=Math.Max(.05,x>0 ? High[i]-Zero[i] : Zero[i]-Low[i]);
            return Math.Max(-1,Math.Min(1,Flip[i]?-x:x));
        }
        static short Signed(double x)
        {
            return (short)Math.Round(Math.Max(-1,Math.Min(1,x))*(x<0?32768:32767));
        }
        void Stick(PadState p,int pair,out short sx,out short sy)
        {
            double x=Centered(p,pair*2), y=Centered(p,pair*2+1);
            double r=Math.Sqrt(x*x+y*y), d=Dead[pair]/100.0;
            if(r<=d) { sx=sy=0; return; }
            double gain=Math.Pow(Math.Min(1,(r-d)/(1-d)),100.0/Sens[pair])/r;
            sx=Signed(x*gain); sy=Signed(y*gain);
        }
        byte Trigger(PadState p,int t)
        {
            if(TriggerButton[t]!=0) return (byte)(Button(p,TriggerButton[t])?255:0);
            int i=t+4;
            if(Axis[i]>=64||Axis[i]>=p.Axes.Length) return 0;
            double value=(Raw(p,i)-Low[i])/(High[i]-Low[i]);
            double d=Dead[2]/100.0;
            if(Flip[i]) value=1-value;
            return (byte)Math.Round(255*Math.Min(1,Math.Max(0,(value-d)/(1-d))));
        }
        public Frame Map(PadState p)
        {
            Frame f=new Frame();
            if(p==null||!p.Ready) return f;
            for(int i=0;i<Bind.Length;i++)if(Button(p,Bind[i]))f.Keys|=Masks[i];
            if((f.Keys&3)==3)f.Keys&=0xfffc;
            if((f.Keys&12)==12)f.Keys&=0xfff3;
            Stick(p,0,out f.LX,out f.LY); Stick(p,1,out f.RX,out f.RY);
            f.LT=Trigger(p,0); f.RT=Trigger(p,1);
            return f;
        }
    }

    public sealed class Calibration
    {
        readonly Profile baseline;
        readonly bool[] present=new bool[6];
        readonly double[] center=new double[6], min=new double[6], max=new double[6];
        public Calibration(Profile profile,PadState state)
        {
            baseline=profile.Copy();
            if(state==null||!state.Ready) throw new InvalidOperationException("Mova um analógico e solte-o antes de iniciar.");
            for(int i=0;i<6;i++)
            {
                present[i]=baseline.Axis[i]<64 && baseline.Axis[i]<state.Axes.Length;
                min[i]=max[i]=center[i]=baseline.Raw(state,i);
                if(present[i] && i<4 && Math.Abs(center[i])>.45)throw new InvalidOperationException("Solte os analógicos. Se o problema continuar, confira os eixos em Mapeamento.");
            }
        }
        public void Sample(PadState p)
        {
            SampleRange(p,0,6);
        }
        internal void SampleRange(PadState p,int start,int count)
        {
            for(int i=start;i<start+count;i++)
            {
                double a=baseline.Raw(p,i); min[i]=Math.Min(min[i],a); max[i]=Math.Max(max[i],a);
            }
        }
        public bool Full(int i)
        {
            return present[i] && (i<4 ? center[i]-min[i]>.35 && max[i]-center[i]>.35 : max[i]-min[i]>.4);
        }
        public bool Reached(int i,bool positive)
        {
            return (positive ? max[i]-center[i] : center[i]-min[i])>.50;
        }
        public bool TriggerReached(int i)
        {
            return Math.Max(max[i]-center[i],center[i]-min[i])>1.15;
        }
        public bool Released(PadState pad,int i)
        {
            return Math.Abs(baseline.Raw(pad,i)-center[i])<.20;
        }
        public int Count { get {int n=0;for(int i=0;i<4;i++)if(Full(i))n++;return n;} }
        public Profile Result()
        {
            for(int i=0;i<4;i++) if(present[i] && !Full(i))
                throw new InvalidOperationException("Mova cada analógico até atingir os extremos em todas as direções.");
            Profile p=baseline.Copy();
            for(int i=0;i<6;i++)
            {
                if(!Full(i)||(i>=4&&p.TriggerButton[i-4]!=0)) continue;
                p.Zero[i]=center[i]; p.Low[i]=min[i]; p.High[i]=max[i];
                if(i>=4) p.Flip[i]=center[i]>(min[i]+max[i])*.5;
            }
            return p;
        }
    }

    public sealed class Profiles
    {
        public int Current;
        public List<Profile> Items=new List<Profile>();
        [XmlIgnore] public Profile Active {get{return Items[Current];}}
        [XmlIgnore] public static string FilePath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"PonteG7","perfis.xml");
        [XmlIgnore] public string StorePath;
        public static Profiles Load(out string warning,string path=null)
        {
            warning="";
            string source=path??FilePath;
            if(File.Exists(source))
            {
                try
                {
                    XmlReaderSettings settings=new XmlReaderSettings {DtdProcessing=DtdProcessing.Prohibit,XmlResolver=null,MaxCharactersInDocument=1048576};
                    using(XmlReader xr=XmlReader.Create(source,settings))
                    {
                        Profiles list=(Profiles)new XmlSerializer(typeof(Profiles)).Deserialize(xr);
                        if(list.Items.Count==0 ||list.Items.Count>64 ||list.Current<0||list.Current>=list.Items.Count)throw new InvalidDataException();
                        foreach(Profile p in list.Items) if(p==null || !p.Valid())throw new InvalidDataException();
                        list.StorePath=path;return list;
                    }
                }
                catch(Exception) { warning="Não foi possível ler os perfis. Os ajustes padrão estão em uso."; }
            }
            Profiles def=new Profiles(); def.StorePath=path;def.Items.Add(new Profile()); return def;
        }
        public void Save()
        {
            string destination=StorePath??FilePath;
            Directory.CreateDirectory(Path.GetDirectoryName(destination));
            string stage=destination+"."+Guid.NewGuid().ToString("N")+".tmp";
            try
            {
                using(FileStream f=new FileStream(stage,FileMode.CreateNew))new XmlSerializer(typeof(Profiles)).Serialize(f,this);
                if(File.Exists(destination)) File.Replace(stage,destination,destination+".bak");
                else File.Move(stage,destination);
            }
            finally { if(File.Exists(stage)) File.Delete(stage); }
        }
    }
}
