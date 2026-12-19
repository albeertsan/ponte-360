using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Ponte
{
    // Gerador separado do aplicativo. O mesmo controle e a mesma mola da
    // interface recebem apenas comandos simulados, sem janela nem dispositivos.
    internal static class AnimationPreview
    {
        const int W=620, H=390, N=135, Fps=25;
        static readonly int[] palette=new int[256];
        static readonly byte[] lookup=new byte[1<<24];

        static double Ease(double x)
        {
            x=Math.Min(1,Math.Max(0,x));
            return x*x*(3-2*x);
        }
        static byte Pressure(double t)
        {
            return (byte)Math.Round(255*(Ease((t-2.75)/.69)-Ease((t-4.04)/.54)));
        }
        static Frame Input(double t)
        {
            return new Frame {
                Keys=(ushort)(t>=.40 && t<1.08?0x100:t>=1.56 && t<2.24?0x200:0),
                LT=Pressure(t), RT=Pressure(t-.17)
            };
        }
        static int[] Capture(Canvas canvas)
        {
            const int stride=W*2;
            // Antialiasing espacial 2x2 em BGR, com fundo opaco.
            var image=new RenderTargetBitmap(stride,H*2,192,192,PixelFormats.Pbgra32);
            image.Render(canvas);
            var src=new int[stride*H*2];
            image.CopyPixels(src,stride*4,0);
            var result=new int[W*H];
            for(int y=0,j=0;y<H;y++)
                for(int x=0,i=2*y*stride;x<W;x++,i+=2)
                {
                    int a=src[i], b=src[i+1], c=src[i+stride], d=src[i+stride+1];
                    int rb=(a&0xff00ff)+(b&0xff00ff)+(c&0xff00ff)+(d&0xff00ff)+0x20002;
                    int g=(a&0xff00)+(b&0xff00)+(c&0xff00)+(d&0xff00)+0x200;
                    result[j++]=((rb>>2)&0xff00ff)|((g>>2)&0xff00);
                }
            return result;
        }
        static int Distance(int a,int b)
        {
            int r=(a>>16)-(b>>16),g=((a>>8)&255)-((b>>8)&255),v=(a&255)-(b&255);
            return 3*r*r+4*g*g+2*v*v;
        }
        static void BuildPalette(List<int[]> frames)
        {
            // Uma paleta ponderada para todo o ciclo evita ruído entre quadros.
            var counts=new Dictionary<int,int>();
            for(int n=0;n<frames.Count;n++)
            {
                int[] src=frames[n];
                for(int i=n%11;i<src.Length;i+=11)
                {
                    int count; counts.TryGetValue(src[i],out count); counts[src[i]]=count+1;
                }
            }
            var colors=new int[counts.Count]; counts.Keys.CopyTo(colors,0);
            var weights=new double[colors.Length];
            var closest=new int[colors.Length];
            for(int i=0;i<colors.Length;i++)
            {
                weights[i]=Math.Sqrt(counts[colors[i]]);
                closest[i]=int.MaxValue;
            }
            int pick=frames[0][0];
            for(int j=1;j<256;j++)
            {
                palette[j]=pick;
                double best=0;
                for(int i=0;i<colors.Length;i++)
                {
                    int d=Distance(colors[i],palette[j]);
                    if(d<closest[i]){closest[i]=d; lookup[colors[i]]=(byte)j;}
                    double score=weights[i]*closest[i];
                    if(score>best){pick=colors[i];best=score;}
                }
            }
        }
        static byte Index(int rgb)
        {
            if(lookup[rgb]!=0)return lookup[rgb];
            int best=int.MaxValue;
            for(int j=1;j<256;j++)
            {
                int d=Distance(rgb,palette[j]);
                if(d<best){lookup[rgb]=(byte)j;best=d;}
            }
            return lookup[rgb];
        }
        static void Lzw(BinaryWriter output,byte[] data)
        {
            var dict=new Dictionary<int,int>(4096);
            var bytes=new List<byte>();
            int bits=9, buffer=0, size=0, next=258;
            Action<int> emit=code=>{
                buffer|=code<<size; size+=bits;
                while(size>=8){bytes.Add((byte)buffer);size-=8;buffer>>=8;}
                if(next==(1<<bits) && bits<12)bits++;
            };
            emit(256);
            int prefix=data[0];
            for(int i=1;i<data.Length;i++)
            {
                int key=(prefix<<8)|data[i], match;
                if(dict.TryGetValue(key,out match)){prefix=match;continue;}
                emit(prefix);
                if(next<4096)dict.Add(key,next++);
                else{emit(256);dict.Clear();next=258;bits=9;}
                prefix=data[i];
            }
            emit(prefix);emit(257);
            if(size>0)bytes.Add((byte)buffer);
            output.Write((byte)8);
            byte[] block=bytes.ToArray();
            for(int i=0;i<block.Length;i+=255)
            {
                int n=Math.Min(255,block.Length-i);
                output.Write((byte)n);output.Write(block,i,n);
            }
            output.Write((byte)0);
        }
        static void Encode(BinaryWriter output,List<int[]> frames)
        {
            output.Write(Encoding.ASCII.GetBytes("GIF89a"));
            output.Write((ushort)W);output.Write((ushort)H);
            output.Write(new byte[]{0xf7,1,0});
            foreach(int rgb in palette)
                output.Write(new byte[]{(byte)(rgb>>16),(byte)(rgb>>8),(byte)rgb});
            output.Write(new byte[]{0x21,0xff,11});
            output.Write(Encoding.ASCII.GetBytes("NETSCAPE2.0"));
            output.Write(new byte[]{3,1,0,0,0});
            var prior=new byte[W*H];
            var delta=new byte[W*H];
            long delayOffset=0;
            int delay=0;
            foreach(int[] pixels in frames)
            {
                int left=W,right=-1,top=H,bottom=-1;
                for(int y=0,i=0;y<H;y++)
                    for(int x=0;x<W;x++,i++)
                    {
                        byte color=Index(pixels[i]); delta[i]=0;
                        if(prior[i]==color)continue;
                        prior[i]=delta[i]=color;
                        left=Math.Min(x,left);right=Math.Max(x,right);
                        top=Math.Min(y,top);bottom=y;
                    }
                // Mantém os quadros estáticos pelo tempo real, sem repeti-los.
                if(right==-1)
                {
                    delay+=100/Fps;
                    long end=output.BaseStream.Position;
                    output.BaseStream.Position=delayOffset;output.Write((ushort)delay);
                    output.BaseStream.Position=end;
                    continue;
                }
                output.Write(new byte[]{0x21,0xf9,4,5});
                delayOffset=output.BaseStream.Position;
                delay=100/Fps;output.Write((ushort)delay);
                output.Write(new byte[]{0,0,0x2c});
                int w=right-left+1,h=bottom-top+1;
                foreach(int n in new[]{left,top,w,h})output.Write((ushort)n);
                output.Write((byte)0);
                byte[] region=new byte[w*h];
                for(int y=0;y<h;y++)Buffer.BlockCopy(delta,(top+y)*W+left,region,y*w,w);
                Lzw(output,region);
            }
            output.Write((byte)0x3b);
        }
        [STAThread]
        public static void Main(string[] args)
        {
            var canvas=new Canvas{Width=W,Height=H,Background=Paint.B("#19232D")};
            var view=new GamepadView{Width=600,Height=350};
            Canvas.SetLeft(view,(W-600)/2); Canvas.SetTop(view,(H-350)/2);
            canvas.Children.Add(view);
            var frames=new List<int[]>();
            for(int i=0;i<N;i++)
            {
                view.Set(Input(i/(double)Fps));
                view.AdvanceForPreview(1.0/Fps);
                view.InvalidateVisual();
                canvas.Measure(new Size(W,H));
                canvas.Arrange(new Rect(0,0,W,H));
                canvas.UpdateLayout();
                frames.Add(Capture(canvas));
            }
            BuildPalette(frames);
            using(var output=new BinaryWriter(File.Create(args[0])))Encode(output,frames);
            using(var stream=File.OpenRead(args[0]))
            {
                var gif=new GifBitmapDecoder(stream,BitmapCreateOptions.PreservePixelFormat,BitmapCacheOption.OnLoad);
                int duration=0;
                foreach(BitmapFrame image in gif.Frames)
                {
                    var meta=(BitmapMetadata)image.Metadata;
                    duration+=Convert.ToInt32(meta.GetQuery("/grctlext/Delay"));
                    image.CopyPixels(new byte[image.PixelWidth*image.PixelHeight*4],image.PixelWidth*4,0);
                }
                if(duration!=N*100/Fps || gif.Frames.Count<5)
                    throw new InvalidDataException("Tempo de animação ou quadros inválidos.");
                Console.WriteLine("GIF {0}x{1}, {2} quadros, {3} ms, {4} bytes",W,H,gif.Frames.Count,duration*10,stream.Length);
            }
        }
    }
}
