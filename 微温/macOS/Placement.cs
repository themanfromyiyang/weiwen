using System;
namespace WeiWen;

internal sealed partial class Thermal {
    internal Rect InkBounds(){
        int left=edge,right=-1,top=edge,bottom=-1;
        for(int row=0;row<edge;row++){
            int index=row*edge,x=0;
            while(x<edge && (uint)pixels[index+x]>>24==0)x++;
            if(x==edge)continue;
            int end=edge-1;
            while(end>x && (uint)pixels[index+end]>>24==0)end--;
            left=Math.Min(left,x);right=Math.Max(right,end);
            top=Math.Min(top,row);bottom=row;
        }
        double unit=Size/edge;
        return right<0?default:new Rect(Left+left*unit,Top+top*unit,(right-left+1)*unit,(bottom-top+1)*unit);
    }
}

internal sealed partial class Companion {
    Point pressWindow,rest;
    double cursorX;
    bool bodyDrag;
    Rect work;
    void BeginPlacement(){
        pressWindow=Apple.Frame(this).TopLeft;
        work=Apple.Work(this);
        start=rest;
    }
    void PositionPet(Vector drift){
        var target=pressWindow+(start-new Point())+drift*art.Scale;
        var size=ClientSize;
        // Move the transparent host early enough to leave room for elastic motion.
        static double Origin(double value,double initial,double min,double max,double length,double before,double after){
            double origin=Math.Clamp(initial,value-length+after,value-before);
            return Math.Round(Math.Clamp(origin,min,Math.Max(min,max-length)));
        }
        double x=Origin(target.X,pressWindow.X,work.X,work.Right,size.Width,Math.Min(165,size.Width*.4),Math.Min(165,size.Width*.4));
        double y=Origin(target.Y,pressWindow.Y,work.Y,work.Bottom,size.Height,Math.Min(250,size.Height*.6),Math.Min(90,size.Height*.25));
        var desired=new Point(x,y);
        if(Apple.Frame(this).TopLeft!=desired)Apple.Place(this,desired);
        var actual=Apple.Frame(this).TopLeft;
        double side=Math.Min(74,size.Width*.45);
        rest=new Point(Math.Clamp(target.X-actual.X,side,size.Width-side),
            Math.Clamp(target.Y-actual.Y,Math.Min(178,size.Height*.7),size.Height-42));
        art.Anchor=rest;
    }
    void DropPet(){
        if(art.Dragging){
            double dx=art.Pet.Rig.Dynamics.TakeSlide()*art.Scale;
            double side=Math.Min(74,ClientSize.Width*.45);
            double landing=rest.X+dx;
            if(bodyDrag){
                if(cursorX<=work.Left+2)landing=side;
                if(cursorX>=work.Right-2)landing=ClientSize.Width-side;
            }
            rest=new Point(Math.Clamp(landing,side,ClientSize.Width-side),rest.Y);
            art.Anchor=rest;
        }
        art.Dragging=false;
        art.Pet.Rig.Release();
        KeepVisible();
    }
    void KeepVisible(){
        var ink=art.Pet.InkBounds();
        if(ink.Width==0)return;
        var a=art.World(ink.TopLeft);
        var b=art.World(ink.BottomRight);
        static double Fit(double min,double max,double length)=>Math.Max(2-min,Math.Min(0,length-2-max));
        art.Anchor+=new Vector(Fit(a.X,b.X,ClientSize.Width),Fit(a.Y,b.Y,ClientSize.Height));
    }
    void UpdatePet(double time,Point pointer){
        art.Anchor=rest;
        art.Update(time,false,pointer);
        KeepVisible();
    }
}

internal sealed partial class Suspension {
    // Transfer the horizontal slide at drop, preserving vertical bounce and limb motion.
    internal double TakeSlide(){
        double dx=slide.X;
        slide.X=0;
        return dx;
    }
}
