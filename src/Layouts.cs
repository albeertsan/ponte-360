using System;
using System.IO;
using System.Text;

namespace Ponte
{
    internal static class Layouts
    {
        const int Off=64;
        static int Find(PadState pad,string label)
        {
            int i=Array.IndexOf(pad.AxisNames,label);
            return i<0 || i>=pad.Axes.Length || i>=Off ? Off : i;
        }
        internal static Profile Default(PadDevice d,PadState pad,int preset=0)
        {
            if(d.IsXbox)
                return new Profile{Bind=new[]{1,2,3,4,5,6,9,10,7,8,0,201,202,203,204}, Dead=new[]{0,0,0}};
            int n=pad.Buttons.Length;
            int x=Find(pad,"X"),y=Find(pad,"Y"),z=Find(pad,"Z"),rz=Find(pad,"Rz");
            int rx=Find(pad,"Rx"),ry=Find(pad,"Ry"),lt=Find(pad,"Brake"),rt=Find(pad,"Accelerator");
            bool independent=lt!=Off||rt!=Off;
            bool sony=SonyReports.Model(d.Vid,d.Pid)!=null;
            string name=(d.Name??"").ToLowerInvariant();
            bool ps=sony||name.Contains("playstation")||name.Contains("dualshock")||name.Contains("dualsense")||
                name.Contains("ps3")||name.Contains("ps4")||name.Contains("ps5");
            // O descritor HID não dá um significado fixo aos números dos botões.
            // Os esquemas são pontos de partida e ficam editáveis por modelo.
            if(preset==0)
            {
                if(ps) preset=1;
                else if(independent && n>=15)preset=3;
                else if(!independent && n>=12 && n<=15)preset=1;
                else preset=2;
            }
            var p=new Profile();
            if(preset==1)p.Bind=new[]{2,3,1,4,5,6,11,12,9,10,13,201,202,203,204};
            else if(preset==2)p.Bind=new[]{1,2,3,4,5,6,9,10,7,8,11,201,202,203,204};
            bool all=z!=Off && rz!=Off && rx!=Off && ry!=Off;
            int rightX=z,rightY=rz;
            if(rx!=Off && ry!=Off && (!all || preset==2))
            {
                rightX=rx;rightY=ry;
                if(!independent && all){lt=z;rt=rz;}
            }
            else if(!independent && all){lt=rx;rt=ry;}
            if(x==Off && y==Off && pad.Axes.Length>0 && z==Off && rx==Off && !independent)
            {
                x=0;if(pad.Axes.Length>=2)y=1;
            }
            p.Axis=new[]{x,y,rightX,rightY,lt,rt};
            if(lt==Off && rt==Off && n>=8)
            {
                if(preset==1 || (preset==2 && n>=12))
                {
                    p.TriggerButton=new[]{7,8};
                    if(preset==2){p.Bind[6]=11;p.Bind[7]=12;p.Bind[8]=9;p.Bind[9]=10;p.Bind[10]=13;}
                }
                else if(preset==3 && n>=10)p.TriggerButton=new[]{9,10};
            }
            for(int i=0;i<11;i++) if(p.Bind[i]>n)p.Bind[i]=0;
            return p;
        }

        internal static string PathFor(PadDevice d,PadState pad)
        {
            // Only numeric identifiers and descriptor data. Never include a device path or address.
            var signature=new StringBuilder();
            foreach(string axis in pad.AxisNames)signature.Append('|').Append(axis);
            uint key=2166136261;
            foreach(char c in signature.ToString())key=unchecked((key^c)*16777619);
            string file=String.Format("{0:X4}-{1:X4}-{2}-{3}-{4:X8}.xml",d.Vid,d.Pid,pad.Buttons.Length,pad.Axes.Length,key);
            return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Ponte 360","Perfis",file);
        }
        internal static Profiles Load(PadDevice d,PadState pad,out string warning)
        {
            warning="";
            var book=new Profiles();
            book.Items.Add(Default(d,pad));
            if(d.IsXbox)return book;
            string path=PathFor(d,pad);
            book.StorePath=path;
            bool legacy=!File.Exists(path) && d.Vid==0x1949 && d.Pid==0x0402 &&
                pad.Buttons.Length>=15 && Find(pad,"Brake")==4 && Find(pad,"Accelerator")==5 && File.Exists(Profiles.FilePath);
            if(!legacy && !File.Exists(path))return book;
            var saved=Profiles.Load(out warning,legacy?Profiles.FilePath:path);
            if(warning.Length!=0)return book;
            saved.StorePath=path;
            if(legacy)foreach(Profile p in saved.Items)if(p.Name=="KAP-G7"&&!saved.Items.Exists(a=>a.Name=="Padrão"))p.Name="Padrão";
            return saved;
        }
    }
}
