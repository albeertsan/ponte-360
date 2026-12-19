using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Media;

namespace Ponte
{
    static class Paint
    {
        static Dictionary<string,SolidColorBrush> cache=new Dictionary<string,SolidColorBrush>();
        public static SolidColorBrush B(string value)
        {
            SolidColorBrush b;
            if(!cache.TryGetValue(value,out b))
            {
                b=new SolidColorBrush((Color)ColorConverter.ConvertFromString(value));
                b.Freeze();cache.Add(value,b);
            }
            return b;
        }
        public static LinearGradientBrush Shade(string top,string bottom)
        {
            var b=new LinearGradientBrush(B(top).Color,B(bottom).Color,90); b.Freeze();return b;
        }
    }

    sealed class AxisView : FrameworkElement
    {
        double x,y,rawX,rawY,dead;
        public void Set(double a,double b,double u,double v,double dz)
        {
            if(x==a&&y==b&&rawX==u&&rawY==v&&dead==dz)return;
            x=a;y=b;rawX=u;rawY=v;dead=dz;InvalidateVisual();
        }
        protected override void OnRender(DrawingContext c)
        {
            double a=ActualWidth/2,b=ActualHeight/2,r=Math.Min(a,b)-7;
            if(r<1)return;
            var p=new Point(a,b);
            Pen grid=new Pen(Paint.B("#3B4C5B"),1),mint=new Pen(Paint.B("#63E6BD"),1.5);
            c.DrawEllipse(Paint.B("#111922"),grid,p,r,r);c.DrawEllipse(null,grid,p,r*.65,r*.65);
            c.DrawLine(grid,new Point(a-r,b),new Point(a+r,b));c.DrawLine(grid,new Point(a,b-r),new Point(a,b+r));
            c.DrawEllipse(Paint.B("#3363E6BD"),new Pen(Paint.B("#4F9A89"),1),p,dead*r,dead*r);
            Point end=new Point(a+r*x,b-r*y);
            c.DrawLine(mint,p,end);c.DrawEllipse(Paint.B("#63E6BD"),null,end,5,5);
            c.DrawEllipse(null,new Pen(Paint.B("#F1C57E"),1.5),new Point(a+r*rawX,b-r*rawY),7.5,7.5);
        }
    }
}
