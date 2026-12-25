using System;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Linq;

namespace WeiWen {
internal static class LabUI {
    public const string Charcoal="302E46", Mauve="635B78", Accent="A9394D", Rose="FFE6DD", Stone="F2EFF6", Teal="3C5189", Light="FFFEFE", Paper="F9F7FC", Green="E4EFFC", Line="E7DFEC";
    public static SolidColorBrush B(string c)=>Ink.B(c);
    public static T Space<T>(T u,double l=0,double t=0,double r=0,double b=0) where T:FrameworkElement { u.Margin=new Thickness(l,t,r,b);return u; }
    public static T Align<T>(T u,HorizontalAlignment a=HorizontalAlignment.Center,VerticalAlignment v=VerticalAlignment.Center) where T:FrameworkElement {u.HorizontalAlignment=a;u.VerticalAlignment=v;return u;}
    public static TextBlock Txt(string s,double size=16,string color=Charcoal,bool bold=false,double top=0) {
        return Space(new TextBlock{FontSize=size,FontFamily=Ink.Font,Foreground=B(color),Text=s,TextWrapping=TextWrapping.Wrap,FontWeight=bold?FontWeights.Bold:FontWeights.Normal,VerticalAlignment=VerticalAlignment.Center,LineHeight=Math.Round(size*1.52),LineStackingStrategy=LineStackingStrategy.BlockLineHeight},0,top);
    }
    public static Border Box(UIElement child,string fill=Light,double pad=22,double radius=18,string stroke=null) {
        return new Border{Background=B(fill),Padding=new Thickness(pad),CornerRadius=new CornerRadius(radius),Child=child,BorderThickness=new Thickness(stroke==null?0:1),BorderBrush=stroke==null?null:B(stroke)};
    }
    public static Border Chip(string label, string fg=Mauve,string bg=Stone) {
        var chip=Box(Txt(label,14,fg,true),bg,0,14);
        chip.Padding=new Thickness(13,4,13,4);chip.VerticalAlignment=VerticalAlignment.Center;return chip;
    }
    public static StackPanel Col(params UIElement[] items) {
        var p=new StackPanel();foreach(var u in items) if(u!=null) p.Children.Add(u);return p;
    }
    public static StackPanel Row(params UIElement[] items) {
        var p=Col(items);p.Orientation=Orientation.Horizontal;return p;
    }
    public static Grid Split(UIElement one,UIElement two,double width,bool fixedLeft=false,double gap=16) {
        var g=new Grid();
        var a=new GridLength(width);var b=new GridLength(1,GridUnitType.Star);
        g.ColumnDefinitions.Add(new ColumnDefinition{Width=fixedLeft?a:b});
        g.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(gap)});
        g.ColumnDefinitions.Add(new ColumnDefinition{Width=fixedLeft?b:a});
        Grid.SetColumn(one,0);Grid.SetColumn(two,2);
        g.Children.Add(one);g.Children.Add(two);return g;
    }
    public static Grid Ends(UIElement left,UIElement right,double top=0){
        var g=new Grid();left.SetValue(FrameworkElement.HorizontalAlignmentProperty,HorizontalAlignment.Left);right.SetValue(FrameworkElement.HorizontalAlignmentProperty,HorizontalAlignment.Right);
        g.Children.Add(left);g.Children.Add(right);return Space(g,0,top);
    }
    public static ScrollViewer Scroll(UIElement body,double height) {
        return new ScrollViewer {Height=height,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,Content=body,PanningMode=PanningMode.VerticalOnly};
    }
    public static Button Btn(string s,Action act,double w=0,string bg=Charcoal,string fg=Light,double h=46,double fs=16) {
        var b=new Button{Content=s,Foreground=B(fg),Background=B(bg),FontWeight=FontWeights.SemiBold,FontSize=fs,FontFamily=Ink.Font,Height=h,Padding=new Thickness(17,0,17,0),Cursor=Cursors.Hand,HorizontalContentAlignment=HorizontalAlignment.Center,VerticalContentAlignment=VerticalAlignment.Center};
        if(bg==Charcoal)b.Background=LabHeat.Active;
        if(bg==Accent&&fg==Light){b.Background=LabHeat.Primary;b.Foreground=B("452842");}
        if(w>0)b.Width=w;
        var frame=new FrameworkElementFactory(typeof(Border));
        frame.SetValue(Border.BackgroundProperty,new TemplateBindingExtension(Control.BackgroundProperty));
        frame.SetValue(Border.CornerRadiusProperty,new CornerRadius(11));
        frame.SetValue(Border.PaddingProperty,new TemplateBindingExtension(Control.PaddingProperty));
        var p=new FrameworkElementFactory(typeof(ContentPresenter));p.SetValue(FrameworkElement.HorizontalAlignmentProperty,new TemplateBindingExtension(Control.HorizontalContentAlignmentProperty));p.SetValue(FrameworkElement.VerticalAlignmentProperty,VerticalAlignment.Center);
        frame.AppendChild(p);
        var tpl=new ControlTemplate(typeof(Button)){VisualTree=frame};
        foreach(var pair in new[]{Tuple.Create(UIElement.IsMouseOverProperty,true,0.82),Tuple.Create(ButtonBase.IsPressedProperty,true,0.63),Tuple.Create(UIElement.IsEnabledProperty,false,0.38)}){
            var trigger=new Trigger{Property=pair.Item1,Value=pair.Item2};trigger.Setters.Add(new Setter(UIElement.OpacityProperty,pair.Item3));tpl.Triggers.Add(trigger);
        }
        b.Template=tpl;
        b.Click+=(x,e)=>{e.Handled=true;act();};return b;
    }
    public static Button Soft(string s,Action act,double w=0,double h=42)=>Btn(s,act,w,Stone,Charcoal,h,15);
    public static void Mark(Button b,bool highlight,bool done=false){
        b.Background=highlight?LabHeat.Active:B(done?Green:Stone);b.Foreground=B(highlight?Light:done?Teal:Charcoal);
    }
    public static TextBox Input(string text="",int max=60,double height=44) {
        return new TextBox{Text=text??"",FontFamily=Ink.Font,FontSize=16,Foreground=B(Charcoal),Padding=new Thickness(10,5,10,5),VerticalContentAlignment=VerticalAlignment.Center,BorderBrush=B("D8D6E4"),Background=B(Light),MaxLength=max,Height=height};
    }
    public static ComboBox Menu(string[] labels,int index=0) {
        return new ComboBox{FontFamily=Ink.Font,FontSize=16,Foreground=B(Charcoal),ItemsSource=labels,Height=43,Padding=new Thickness(10,7,6,7),SelectedIndex=index,VerticalContentAlignment=VerticalAlignment.Center};
    }
    public static CheckBox Check(string s,bool initial=false) {
        return new CheckBox{Content=Txt(s,16),VerticalContentAlignment=VerticalAlignment.Center,FontFamily=Ink.Font,FontSize=16,IsChecked=initial,Margin=new Thickness(0,8,0,8)};
    }
    public static string Clock(double seconds) {
        var t=(int)Math.Max(0,seconds);return (t/60).ToString("00")+":"+(t%60).ToString("00");
    }
    public static StackPanel Logo(string word,bool host) {
        if(host){
            var icon=new Viewbox{Width=55,Height=49,Child=new Portrait()};
            return Row(icon,Space(Txt(word,22,Charcoal,true),6));
        }
        var mark=Row();int i=0;
        foreach(int h in new[]{12,22,30,18,10}){
            var bar=Box(null,new[]{"4870D0","7C65BC","D571B2","F8717B","FF8843"}[i++],0,4);bar.Height=h;bar.Width=5;
            mark.Children.Add(Space(Align(bar),0,0,3));
        }
        return Row(mark,Space(Txt(word,host?22:20,Charcoal,true),9));
    }
    // Keep type and controls proportional at small sizes. Give any extra width
    // or height back to the WPF layout so forms can reflow and edges stay aligned.
    sealed class AdaptiveFrame : Decorator {
        readonly double designWidth,designHeight;
        readonly ScaleTransform zoom=new ScaleTransform();
        public AdaptiveFrame(Border surface,int width,int height){
            designWidth=width;designHeight=height;
            surface.RenderTransform=zoom;
            Child=surface;
        }
        double Scale(Size size)=>Math.Max(.001,Math.Min(size.Width/designWidth,size.Height/designHeight));
        protected override Size MeasureOverride(Size available){
            var size=new Size(double.IsInfinity(available.Width)?designWidth:available.Width,
                              double.IsInfinity(available.Height)?designHeight:available.Height);
            double scale=Scale(size);
            Child.Measure(new Size(size.Width/scale,size.Height/scale));
            return size;
        }
        protected override Size ArrangeOverride(Size size){
            double scale=Scale(size);
            zoom.ScaleX=zoom.ScaleY=scale;
            Child.Arrange(new Rect(0,0,size.Width/scale,size.Height/scale));
            return size;
        }
    }
    public static FrameworkElement Frame(UIElement body,int w,int h,string bg=Paper) {
        var border=Box(body,bg,0,0);if(bg==Paper)border.Background=LabHeat.Surface;
        TextOptions.SetTextFormattingMode(border,TextFormattingMode.Ideal);
        return new AdaptiveFrame(border,w,h);
    }
    public static Border Rule(double top=14,double bottom=14) {
        var z=Box(null,Line,0,0);z.Height=1;return Space(z,0,top,0,bottom);
    }
}
}
