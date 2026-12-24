using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
namespace WeiWen {
    // Material colors follow Thermal.cs + HeatField.cs. A static field avoids introducing
    // motion cues before a prompt, or coloring the low/high ends of a prediction scale.
    internal static class LabHeat {
        internal static LinearGradientBrush Blend(double angle,params string[] colors){
            var stops=new GradientStopCollection();
            for(int i=0;i<colors.Length;i++)stops.Add(new GradientStop(Ink.C(colors[i]),(double)i/(colors.Length-1)));
            var g=new LinearGradientBrush(stops,angle);g.Freeze();return g;
        }
        internal static readonly Brush Active=Blend(13,"494381","433669","513457");
        internal static readonly Brush Primary=Blend(12,"FF9685","FFAA82","FFCA87","FFD995");
        internal static readonly Brush Signal=Blend(3,"4870D0","7660BF","C3619B","F8717B","E66139");
        internal static readonly Brush Header=Blend(18,"E1ECFC","E9E5F9","F6E4EF","FFDDCE","FFF0C5");
        internal static readonly Brush Panel=Blend(7,"F0F4FF","F5F0FD","FFF1EE");
        internal static readonly Brush Surface=Field();
        static Brush Field(){
            const int w=1180,h=782;
            int[] pix=new int[w*h];var rng=new Random(839);
            Color[] shade={Ink.C("B795DC"),Ink.C("65CAF5"),Ink.C("F79ABE"),Ink.C("FF807F"),Ink.C("FFE892"),Ink.C("FFC58D"),Ink.C("D571B2"),Ink.C("5B60B9"),Ink.C("6AEEF7")};
            // Broad, overlapping currents, anchored to the corners of the window.
            for(int i=0;i<pix.Length;i++){
                double x=(i%w)/(double)w,y=(i/w)/(double)h;
                double r=250,g=247,b=251;
                void Dye(Color c,double u,double v,double rx,double ry,double mix){
                    double a=(x-u)/rx, z=(y-v)/ry;
                    double sq=a*a+z*z;if(sq>6)return;
                    double m=Math.Exp(-sq)*mix;
                    r+=(c.R-r)*m;g+=(c.G-g)*m;b+=(c.B-b)*m;
                }
                Dye(shade[0],.08,.16,.42,.31,.47);
                Dye(shade[1],-.035,.04,.19,.22,.42);
                Dye(shade[2],.51,-.01,.28,.21,.41);
                Dye(shade[3],.75,.13,.21,.25,.44);
                Dye(shade[4],.99,-.03,.25,.28,.68);
                Dye(shade[5],.00,1.005,.31,.27,.38);
                Dye(shade[6],.66,1.08,.43,.27,.12);
                Dye(shade[7],1.04,.95,.29,.29,.32);
                Dye(shade[8],.92,.62,.19,.24,.16);
                int grain=(int)Math.Round((rng.NextDouble()+rng.NextDouble()-1)*4.6);
                pix[i]=unchecked((int)0xff000000)|(Math.Min(255,(int)r+grain)<<16)|(Math.Min(255,(int)g+grain)<<8)|Math.Min(255,(int)b+grain);
            }
            var bitmap=BitmapSource.Create(w,h,96,96,PixelFormats.Bgr32,null,pix,w*4);
            bitmap.Freeze();var brush=new ImageBrush(bitmap){Stretch=Stretch.Fill};brush.Freeze();return brush;
        }
        public static FrameworkElement FieldInput(Control input){
            input.BorderThickness=new Thickness(0);input.Background=Brushes.Transparent;
            var box=LabUI.Box(input,"FAF8FD",0,11,"DDD6E9");
            input.IsKeyboardFocusWithinChanged+=(s,e)=>box.BorderBrush=Ink.B(input.IsKeyboardFocusWithin?"8571B2":"DDD6E9");
            return box;
        }
        public static FrameworkElement Picker(ComboBox menu){
            var text=LabUI.Txt("",16);
            void Select(){text.Text=menu.SelectedItem as string??"请选择";}
            menu.SelectionChanged+=(a,b)=>Select();Select();
            var field=LabUI.Box(LabUI.Ends(text,LabUI.Txt("⌄",17,"675989")),"FAF8FD",0,11,"DDD6E9");
            field.Padding=new Thickness(12,0,13,0);field.IsHitTestVisible=false;
            menu.Opacity=0;menu.Cursor=System.Windows.Input.Cursors.Hand;
            menu.IsKeyboardFocusWithinChanged+=(s,e)=>field.BorderBrush=Ink.B(menu.IsKeyboardFocusWithin?"8571B2":"DDD6E9");
            var grid=new Grid();grid.Children.Add(menu);grid.Children.Add(field);return grid;
        }
    }
}
