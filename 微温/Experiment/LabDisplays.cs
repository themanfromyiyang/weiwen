using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using Screen=System.Windows.Forms.Screen;
using static WeiWen.LabUI;

namespace WeiWen {
internal sealed partial class LabApp {
    // DISPLAYn does not necessarily match the physical seating or Windows Identify order.
    sealed class DisplayPlan {
        public Screen Desk,Study;
        public bool Dual=>Desk!=Study;
        public string Key=>Dual?Desk.DeviceName+"|"+Study.DeviceName:"single";
        public static string Describe(Screen s){
            string label=s.Primary?"主屏":Screen.AllScreens.Length==2?"扩展屏":"扩展屏 "+s.DeviceName.Substring(s.DeviceName.LastIndexOf('Y')+1);
            return label+" "+s.Bounds.Width+"×"+s.Bounds.Height;
        }
        public string Label=>Dual?"主试 "+Describe(Desk)+"   /   学习 "+Describe(Study)
             :"单屏 · Shift + E 切换实验员面板";
    }
    static DisplayPlan[] DisplayPlans(){
        var screens=Screen.AllScreens;
        var primary=screens.First(x=>x.Primary);
        var list=new List<DisplayPlan>();
        foreach(var desk in screens.OrderByDescending(x=>x.Primary))
            foreach(var study in screens.Where(x=>x!=desk))
                list.Add(new DisplayPlan{Desk=desk,Study=study});
        list.Add(new DisplayPlan{Desk=primary,Study=primary});
        return list.ToArray();
    }
    DisplayPlan Selection(){
        var plans=DisplayPlans();
        return plans.FirstOrDefault(x=>x.Key==preferred)??plans[0];
    }
    ComboBox DisplayPicker(DisplayPlan[] plans){
        return Menu(plans.Select(x=>x.Label).ToArray(),Math.Max(0,Array.FindIndex(plans,x=>x.Key==preferred)));
    }
    void SetAreas(DisplayPlan plan){
        work=Area(plan.Study);
        side=Area(plan.Desk);
    }
    void PlaceDesk(){
        var area=side==work?LearnerArea():side;
        Place(home,area,1192,809);
    }
    void ResetLocation(){
        buddy.SetDisplays(Screen.AllScreens.Select(Area).ToArray(),work);
    }
}
}
