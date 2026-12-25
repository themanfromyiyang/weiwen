using System;
using System.IO;
namespace WeiWen;
internal sealed partial class Companion {
    void TestPlacement(){
        using var log=new StreamWriter("drag-test.txt");
        double time=Now;
        var saved=Apple.Frame(this);
        var anchor=rest;
        int frames=0;
        void Tick(){
            UpdatePet(time+=.03,default);
            var ink=art.Pet.InkBounds();
            var first=art.World(ink.TopLeft);
            var last=art.World(ink.BottomRight);
            var frame=Apple.Frame(this);
            if(first.X<0||first.Y<0||last.X>ClientSize.Width||last.Y>ClientSize.Height||
                frame.Left<work.Left-1||frame.Top<work.Top-1||frame.Right>work.Right+1||frame.Bottom>work.Bottom+1)
                throw new Exception($"Clipped {first}..{last}, frame={frame} area={work}");
            frames++;
        }
        void Drag(double x,double y,ActionId id=ActionId.Move){
            BeginPlacement();
            press=id;travel=0;
            down=art.World(id==ActionId.Move?art.Pet.Rig.Head.XY:art.Pet.Rig.Limbs[(int)id-(int)ActionId.ArmL].Points[4].XY);
            shake.Begin(down,Now);
            var cursor=pressWindow+(down-new Point());
            Vector delta=new Point(Math.Clamp(cursor.X+x,work.Left,work.Right-1),
                Math.Clamp(cursor.Y+y,work.Top,work.Bottom-1))-cursor;
            for(int i=1;i<=8;i++){
                var moved=Apple.Frame(this).TopLeft-pressWindow;
                DragTo(down+delta*(i/8.0)-moved);
                Tick();
                if(i==1 && delta.Length<100 && ((Vector)(Apple.Frame(this).TopLeft-pressWindow)).Length>12)
                    throw new Exception("Unexpected window jump");
            }
            press=ActionId.None;DropPet();
            for(int i=0;i<25;i++)Tick();
            var pos=Apple.Frame(this).TopLeft+(rest-new Point());
            log.WriteLine($"{id} {delta} -> {pos} work={work}");
            if(id==ActionId.Move && Math.Abs(x)>work.Width && (x>0?work.Right-pos.X:pos.X-work.Left)>76)throw new Exception("Side unreachable");
            if(id==ActionId.Move && Math.Abs(y)>work.Height && (y>0?work.Bottom-pos.Y>44:pos.Y-work.Top>180))throw new Exception("Vertical edge unreachable");
        }
        Drag(-48,-32);Drag(48,32);
        double w=work.Width*2,h=work.Height*2;
        Drag(-w,-h);Drag(w,-h);Drag(-w,h);Drag(w,h);
        Drag(-w,h,ActionId.ArmL);Drag(w,h,ActionId.ArmR);
        Apple.Place(this,saved.TopLeft);rest=art.Anchor=anchor;
        art.Update(Now,true);
        log.WriteLine($"PASS {frames} frames");
    }
}
