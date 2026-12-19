using System;
using System.Windows;
using System.Windows.Media;
using System.Collections.Generic;
using System.Globalization;
using System.Diagnostics;

namespace Ponte
{
    // Rigid projection of the shell, its side wall, sticks, buttons and triggers.
    // All state is visual. The virtual gamepad reads the original Frame directly.
    sealed class GamepadView : FrameworkElement
    {
        Frame frame;
        readonly PadMotion pose=new PadMotion();
        readonly Stopwatch watch=new Stopwatch();
        DrawingGroup housingLayer;
        int focus=-1,done;
        bool animating;
        double tilt,turn,sa,ca,sb,cb,sr,cr,scale;
        public GamepadView()
        {
            IsVisibleChanged+=delegate{
                if(!IsVisible)StopMotion();
                else {pose.Snap();housingLayer=null;InvalidateVisual();}
            };
            Unloaded+=delegate{StopMotion();};
        }
        public void FocusStep(int step,int captured)
        {
            if(focus==step&&done==captured)return;
            focus=step;done=captured;housingLayer=null;InvalidateVisual();
        }
        public void Set(Frame value)
        {
            if(value.Same(frame))return;
            bool shoulders=(((frame.Keys^value.Keys)&0x300)!=0||frame.LT!=value.LT||frame.RT!=value.RT);
            frame=value;pose.Set(value);
            if(shoulders)housingLayer=null;
            if(shoulders&&IsVisible&&IsLoaded&&!animating)
            {
                watch.Restart();animating=true;
                CompositionTarget.Rendering+=Animate;
            }
            InvalidateVisual();
        }
        void Animate(object sender,EventArgs args)
        {
            double dt=watch.Elapsed.TotalSeconds;
            if(dt<.003)return;
            watch.Restart();
            if(!pose.Step(Math.Min(.06,dt)))StopMotion();
            housingLayer=null;
            InvalidateVisual();
        }
        void StopMotion()
        {
            if(!animating)return;
            CompositionTarget.Rendering-=Animate;
            watch.Stop();animating=false;
        }
        internal void AdvanceForPreview(double seconds)
        {
            pose.Step(seconds);housingLayer=null;InvalidateVisual();
        }
        void SetCamera()
        {
            turn=pose.Turn;
            tilt=(pose.Left+pose.Right-pose.Left*pose.Right)*.80+pose.Lift*.20;
            double pitch=.085+.61*tilt, yaw=.515*turn,roll=.155*turn;
            sa=Math.Sin(pitch);ca=Math.Cos(pitch);
            sb=Math.Sin(yaw);cb=Math.Cos(yaw);
            sr=Math.Sin(roll);cr=Math.Cos(roll);
            scale=.967-.073*tilt;
        }
        Point Project(double x,double y,double z)
        {
            x-=300;y-=178;z+=16;
            double ny=y*ca+z*sa,nz=z*ca-y*sa;
            double nx=x*cb-nz*sb;
            double perspective=scale*1080/(1080-x*sb-nz*cb);
            return new Point(300+turn*8+(nx*cr-ny*sr)*perspective,
                176+tilt*7+(nx*sr+ny*cr)*perspective);
        }
        // Tangent frame at an individual feature, preserving its perspective and depth.
        void Plane(DrawingContext c,double x,double y,double z)
        {
            Point p=Project(x,y,z),dx=Project(x+1,y,z),dy=Project(x,y+1,z);
            c.PushTransform(new MatrixTransform(dx.X-p.X,dx.Y-p.Y,dy.X-p.X,dy.Y-p.Y,p.X,p.Y));
        }
        static Point[] Contour(string svg)
        {
            var path=Geometry.Parse(svg).GetFlattenedPathGeometry(.23,ToleranceType.Absolute);
            var pts=new List<Point>();
            foreach(PathFigure fig in path.Figures)
            {
                pts.Add(fig.StartPoint);
                foreach(PathSegment seg in fig.Segments)
                {
                    if(seg is LineSegment)pts.Add(((LineSegment)seg).Point);
                    else if(seg is PolyLineSegment)pts.AddRange(((PolyLineSegment)seg).Points);
                }
            }
            return pts.ToArray();
        }
        Geometry Surface(Point[] outline,double z,double inset=0,bool mirror=false)
        {
            var g=new StreamGeometry();
            double w=1-inset/236,h=1-inset/135;
            using(var ctx=g.Open())
            {
                for(int i=0;i<outline.Length;i++)
                {
                    Point a=outline[i];
                    Point p=Project(300+(a.X-300)*w*(mirror?-1:1),185+(a.Y-185)*h,z);
                    if(i==0)ctx.BeginFigure(p,true,true);else ctx.LineTo(p,true,false);
                }
            }
            g.Freeze();return g;
        }
        static SolidColorBrush B(string color){return Paint.B(color);}
        static Pen E(string color,double w){return new Pen(B(color),w);}
        static LinearGradientBrush Grad(string a,string b){return Paint.Shade(a,b);}
        static RadialGradientBrush Light(string color,double u=.5,double v=.5,double radius=.5)
        {
            var b=new RadialGradientBrush();
            b.Center=b.GradientOrigin=new Point(u,v);b.RadiusX=b.RadiusY=radius;
            Color start=B(color).Color,end=start;end.A=0;
            b.GradientStops.Add(new GradientStop(start,0));
            b.GradientStops.Add(new GradientStop(end,1));
            b.Freeze();return b;
        }
        static readonly Point[] shell=Contour("M 174,58 C 232,59 255,65 300,65 C 345,65 368,59 426,58 C 476,55 505,86 523,137 C 539,182 560,254 552,301 C 547,330 521,345 498,337 C 473,331 447,285 423,261 C 414,252 402,250 384,250 L 216,250 C 198,250 186,252 177,261 C 153,285 127,331 102,337 C 79,345 53,330 48,301 C 40,254 61,182 77,137 C 95,86 124,55 174,58 Z");
        static readonly Point[] grip=Contour("M 88,112 C 71,171 97,217 163,269 C 134,311 119,334 96,336 C 61,334 49,319 45,291 Q 45,189 88,112 Z");
        static readonly Geometry cross=Geometry.Parse("M -9,-32 Q -9,-35 -6,-35 L6,-35 Q9,-35 9,-32 L9,-12 Q9,-9 12,-9 L32,-9 Q35,-9 35,-6 L35,6 Q35,9 32,9 L12,9 Q9,9 9,12 L9,32 Q9,35 6,35 L-6,35 Q-9,35 -9,32 L-9,12 Q-9,9 -12,9 L-32,9 Q-35,9 -35,6 L-35,-6 Q-35,-9 -32,-9 L-12,-9 Q-9,-9 -9,-12 Z");
        static readonly Geometry arrow=Geometry.Parse("M -4,-23 L 0,-27 L 4,-23 Z");
        static readonly Brush mint=B("#6CF2CD"),dark=B("#0A121B"),cap=Grad("#445569","#192736"),rim=Grad("#8198A9","#162232");
        static readonly Brush softGlow=Light("#9546ECCC"),softShadow=Light("#C9060B13"),keyLight=Light("#56DDFBFF");
        static readonly Brush housing=Grad("#506378","#223243"),bevel=Grad("#748A9F","#152234"),side=Grad("#35495C","#111B28");
        static readonly Brush socket=Grad("#09121E","#1D2D3C"),pad=Grad("#2B3D4E","#111C2A");
        static readonly Typeface font=new Typeface(new FontFamily("Segoe UI"),FontStyles.Normal,FontWeights.Bold,FontStretches.Normal);
        static readonly Dictionary<string,FormattedText> labels=new Dictionary<string,FormattedText>();
        static void Label(DrawingContext c,string t,double x,double y,int size,Brush ink)
        {
            string id=t+size+ink.GetHashCode();
            FormattedText txt;
            if(!labels.TryGetValue(id,out txt))
            {
                txt=new FormattedText(t,CultureInfo.InvariantCulture,FlowDirection.LeftToRight,font,size,ink,1.0);
                labels.Add(id,txt);
            }
            c.DrawText(txt,new Point(x-txt.Width*.5,y-txt.Height*.5-.7));
        }
        static void Disk(DrawingContext c,double x,double y,double r,Brush brush,Pen pen=null)
        {
            c.DrawEllipse(brush,pen,new Point(x,y),r,r);
        }
        static void Round(DrawingContext c,double w,double h,double r,Brush brush,Pen pen=null)
        {
            c.DrawRoundedRectangle(brush,pen,new Rect(-w/2,-h/2,w,h),r,r);
        }
        bool On(int bit){return (frame.Keys&bit)!=0;}

        void Hull(DrawingContext c)
        {
            // Rounded rear and front lips with a narrow seam where the two shells meet.
            c.DrawGeometry(dark,E("#081019",2),Surface(shell,-54,14));
            double depth=Math.Abs(turn)+tilt;
            int layers=5+(int)(depth*9);
            for(int i=0;i<=layers;i++)
            {
                double t=(double)i/layers,z=-53+47*t;
                double inset=11*Math.Pow(1-t,4)+2.8*Math.Pow(t,4);
                c.DrawGeometry(i<layers/3?pad:side,null,Surface(shell,z,inset));
                if(i==layers/2)c.DrawGeometry(null,E("#0A1522",3),Surface(shell,z,0));
            }
            c.DrawGeometry(bevel,E("#587188",1.15),Surface(shell,-5,2.5));
            c.DrawGeometry(bevel,null,Surface(shell,-2,4));
            Geometry top=Surface(shell,0,6);
            c.DrawGeometry(housing,E("#91A5B8",.9),top);
            c.PushClip(top);
            Point shine=Project(180-115*turn,28,0);
            c.DrawEllipse(Light("#314D778F"),null,shine,309,249);
            foreach(int i in new[]{0,1})
            {
                var rubber=Surface(grip,.8,0,i==1);
                c.DrawGeometry(Grad("#25394B","#172636"),E("#152637",2),rubber);
                c.PushClip(rubber);
                var holes=new StreamGeometry();
                using(var ctx=holes.Open())
                {
                    for(int j=0;j<16;j++)for(int k=0;k<15;k++)
                    {
                        double x=56+k*6.5+(j%2)*3.25,y=210+7*j;
                        Point p=Project(i==0?x:600-x,y,1.3);
                        ctx.BeginFigure(p,false,false);ctx.LineTo(new Point(p.X+.8,p.Y+.9),true,false);
                    }
                }
                c.DrawGeometry(null,E("#474A7182",1.65),holes);
                c.Pop();
                double strength=i==0?pose.Left:pose.Right;
                if(strength>.001)
                {
                    c.PushOpacity(.60*strength);
                    c.DrawEllipse(softGlow,null,Project(i==0?169:431,57,1),146,93);
                    c.Pop();
                }
            }
            c.Pop();
        }
        void Shoulder(DrawingContext c,bool right,bool trigger)
        {
            double amt=trigger?(right?pose.RT:pose.LT):(right?pose.RB:pose.LB);
            double x=right?434:166;
            double y=trigger?25+amt*6:52+amt*4;
            double z=trigger?-36-amt*2:-4-amt*3;
            double w=trigger?81:104,h=trigger?31:30;
            string key=(right?"R":"L")+(trigger?"T":"B");
            bool pressed=trigger?(right?frame.RT>0:frame.LT>0):On(right?0x200:0x100);
            if(trigger)
            {
                Plane(c,x,52,-46);
                Round(c,85,55,13,socket,E("#0C1521",1.2));c.Pop();
                Plane(c,x,56,-30);
                Round(c,87,52,11,pad);c.Pop();
            }
            double travel=trigger?20:24;
            for(int n=0;n<=9;n++)
            {
                Plane(c,x,y,z-travel*(1-n/9.0));
                Round(c,w,h,9,n==0?dark:n<4?pad:side,n==0?E("#0D1823",2):null);
                c.Pop();
            }
            Plane(c,x,y,z);
            if(amt>.001)
            {
                c.PushOpacity(amt);c.DrawEllipse(softGlow,null,new Point(0,-4),w*.90,h*1.60);c.Pop();
            }
            Round(c,w,h,9,cap,E("#728CA1",1.3));
            if(amt>.001)
            {
                c.PushOpacity(amt);Round(c,w,h,9,Grad("#A1FFE6","#51E3BA"),E("#B9FFEF",1.5));c.Pop();
            }
            if(pressed)Round(c,w,h,9,null,E("#7FFFE0",1.5));
            Label(c,key,0,trigger?-3:-1,14,amt>.46?dark:B("#E1EAF5"));
            if(trigger)
            {
                c.DrawRoundedRectangle(B("#52030B18"),null,new Rect(-25,6.6,50,2.1),1,1);
                if(amt>.001)c.DrawRoundedRectangle(amt>.5?dark:mint,null,new Rect(-25,6.6,50*amt,2.1),1,1);
                if(focus==3)Round(c,w+7,h+7,11,null,E((done&(right?2:1))!=0?"#63E6BD":"#F5C581",3));
            }
            c.Pop();
        }

        void Face(DrawingContext c,int mask,double x,double y,string key,string color,double r=16.2)
        {
            bool pressed=On(mask);
            Plane(c,x,y,1);
            Disk(c,0,1,r+2,dark,E("#71849A",1));
            if(pressed)Disk(c,0,0,r*1.95,softGlow);
            c.Pop();
            for(int i=0;i<3;i++)
            {
                Plane(c,x,y,2+(pressed?.5:3.6)*i);
                Disk(c,0,0,r, i==2?(pressed?B(color):pad):dark,i!=2?null:E(pressed?"#E4FFFC":"#526B80",1.1));
                if(i==2)
                {
                    c.DrawEllipse(keyLight,null,new Point(-2,-r*.65),r*.75,r*.30);
                    Label(c,key,0,0,r>14?17:15,pressed?dark:B(color));
                }
                c.Pop();
            }
        }
        void Stick(DrawingContext c,int index,double x,double y,short ax,short ay,int bit)
        {
            bool selected=focus==0||focus==index+1;
            bool pressed=On(bit);
            double u=ax/32768.0,v=-ay/32768.0;
            Plane(c,x,y,0);
            Disk(c,0,0,44.5,rim,E("#1B2C3A",1.5));
            Disk(c,0,0,41,socket,E("#435062",1.4));
            Disk(c,0,0,36.5,dark,E("#050F19",1.5));
            if(pressed||ax!=0||ay!=0)Disk(c,0,0,41,null,E("#6DEBCC",1.5));
            if(selected)
            {
                Disk(c,0,0,49,null,E("#63E6BD",3));
                if(focus!=0)for(int j=0;j<4;j++)
                {
                    c.PushTransform(new RotateTransform(j*90));
                    Disk(c,0,-49,7,(done&(1<<j))>0?mint:dark,E("#63E6BD",2));
                    c.Pop();
                }
            }
            c.Pop();
            double dx=15*u,dy=15*v,sz=pressed?15:21;
            for(int i=0;i<4;i++)
            {
                double t=i/3.0;
                Plane(c,x+dx*t,y+dy*t,sz*.69*t);
                Disk(c,0,0,24.5-t*6,socket);
                c.Pop();
            }
            for(int i=0;i<=3;i++)
            {
                Plane(c,x+dx,y+dy,sz-7+i*7.0/3);
                Disk(c,0,0,28.5,i==3?(pressed?mint:cap):B("#0B1621"),i==3?E(pressed?"#CBFFF4":"#8EA5B7",1.3):null);
                if(i==3)
                {
                    Disk(c,0,0,21,pressed?null:Grad("#152330","#304252"),E(pressed?"#309E89":"#536579",1.1));
                    Label(c,index==0?"LS":"RS",0,0,12,pressed?dark:B("#B6C7D8"));
                    for(int k=0;k<24;k++)
                    {
                        double t=k*Math.PI/12;
                        Disk(c,24.7*Math.Cos(t),24.7*Math.Sin(t),.9,B("#4B091422"));
                    }
                }
                c.Pop();
            }
        }
        void DPad(DrawingContext c)
        {
            Plane(c,236,201,1);
            Disk(c,0,0,43.5,pad,E("#718497",1.1));
            Disk(c,0,0,39,socket);
            c.DrawGeometry(dark,E("#0D1923",3),cross);
            c.Pop();
            Plane(c,236,201,7);
            c.DrawGeometry(cap,E("#71879A",1.4),cross);
            var bits=new[]{1,8,2,4};
            for(int i=0;i<4;i++)
            {
                c.PushTransform(new RotateTransform(90*i));
                bool pressed=On(bits[i]);
                if(pressed)c.DrawRoundedRectangle(mint,null,new Rect(-8.5,-34,17,26),2,2);
                c.DrawGeometry(pressed?dark:B("#9FB1C2"),null,arrow);
                c.Pop();
            }
            c.Pop();
        }
        void Middle(DrawingContext c)
        {
            Face(c,32,251,126,"‹","#D9E5EE",12);
            Face(c,16,349,126,"≡","#D9E5EE",12);
            Plane(c,300,102,5);
            Disk(c,0,1,22,rim,E("#304252",1));
            Disk(c,0,0,19,On(0x400)?mint:dark);
            Label(c,"P",0,0,20,On(0x400)?dark:mint);
            c.Pop();
            Plane(c,300,146,1);
            c.DrawEllipse(softGlow,null,new Point(0,0),32,7);
            Round(c,32,3,1.5,mint);
            c.Pop();
        }
        protected override void OnRender(DrawingContext c)
        {
            if(ActualWidth<1||ActualHeight<1)return;
            SetCamera();
            c.PushTransform(new ScaleTransform(ActualWidth/600,ActualHeight/350));
            if(housingLayer==null)
            {
                var group=new DrawingGroup();
                using(var wall=group.Open())
                {
                    wall.DrawEllipse(softShadow,null,new Point(300+turn*34,305-tilt*14),240-25*tilt,42+6*tilt);
                    Hull(wall);
                    Shoulder(wall,false,true);Shoulder(wall,true,true);
                    Shoulder(wall,false,false);Shoulder(wall,true,false);
                }
                group.Freeze();
                housingLayer=group;
            }
            c.DrawDrawing(housingLayer);
            Middle(c);
            DPad(c);
            Stick(c,0,156,141,frame.LX,frame.LY,64);
            Stick(c,1,364,201,frame.RX,frame.RY,128);
            Face(c,0x1000,445,176,"A","#78E7AA");
            Face(c,0x2000,481,140,"B","#FF8584");
            Face(c,0x4000,409,140,"X","#72BEFF");
            Face(c,0x8000,445,104,"Y","#FFDA7C");
            c.Pop();
        }
    }
}
