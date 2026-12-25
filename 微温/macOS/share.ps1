$ErrorActionPreference='Stop'
Set-Location $PSScriptRoot
New-Item -ItemType Directory -Force obj/shared | Out-Null
# The simulation and desktop artwork are shared with the Windows build.
$names='Brand BubbleArt BubbleLayout Bubbles Colors Drop Face Gaze Gravity HeatField Interaction JelloAdapter JelloBody JelloMethods Mist Motion Powder QuestionDrop Questions Rig SleepBubble SoftMenu StageArt Suspension Thermal Dialogue Journal'.Split(' ')
foreach($name in $names){
 $s=Get-Content -Raw -Encoding utf8 "../src/$name.cs"
 $s=$s.Replace("`r","")
 if($name -eq 'StageArt'){$s=$s.Substring(0,$s.IndexOf('    internal sealed class Scene'))+"}"}
 if($name -eq 'Journal'){
    $s="using System; using System.Collections.Generic; namespace WeiWen {`n"+$s.Substring($s.IndexOf('    internal sealed class Pending'),$s.IndexOf('    internal sealed class Journal')-$s.IndexOf('    internal sealed class Pending'))+"}"
    # Teaching records depend on the cloud-only Windows features.
    $s=$s.Replace('public Teaching[] Growth;', '')
 }
 if($name -eq 'Dialogue'){
    $s="using System; namespace WeiWen {`n"+$s.Substring($s.IndexOf('    internal sealed class ResponseLine'),$s.IndexOf('    internal sealed partial class OpenAiReader')-$s.IndexOf('    internal sealed class ResponseLine'))+$s.Substring($s.IndexOf('    internal sealed partial class Session'),$s.IndexOf('    internal sealed partial class BuddyWindow')-$s.IndexOf('    internal sealed partial class Session'))+"}"
 }
 if($name -eq 'Colors'){
    $s=$s.Replace('Microsoft YaHei UI, Microsoft YaHei, Segoe UI','PingFang SC, Microsoft YaHei UI, Arial')
    $s=$s.Replace('StartLineCap=PenLineCap.Round, EndLineCap','LineCap').Replace('size,B(color),dpi','size,B(color)').Replace('p.BeginFigure(new Point(-5.5,-1),false,false)','p.BeginFigure(new Point(-5.5,-1),false)').Replace('p.BezierTo','p.CubicBezierTo').Replace('new Point(5.5,-1),true,true);','new Point(5.5,-1));p.EndFigure(false);')
 }
 $s=$s -replace 'using System.Windows[^;]*;',''
 $s=$s.Replace('BitmapSource','CanvasBitmap').Replace('WriteableBitmap','CanvasBitmap').Replace('PixelFormats.Pbgra32','0').Replace('Int32Rect','PixelRect').Replace('DrawingContext','Painter').Replace('Rect.Empty','default(Rect)').Replace('Vector.Multiply(','Vector.Dot(')
 $s=$s.Replace('box.Union(','box=box.Union(').Replace('halo.Inflate(i,i*.72);','halo=halo.Inflate(new Thickness(i,i*.72));')
 $s=$s.Replace('velocity.X=Math.Sign','velocity=velocity.WithX(Math.Sign').Replace('Math.Abs(velocity.X);','Math.Abs(velocity.X));').Replace('velocity.Y=Math.Sign','velocity=velocity.WithY(Math.Sign').Replace('Math.Abs(velocity.Y);','Math.Abs(velocity.Y));')
 $s=$s.Replace('Center=new Point(.55,.54),GradientOrigin=new Point(.64,.31),RadiusX=.62,RadiusY=.62','Center=new RelativePoint(.55,.54,RelativeUnit.Relative),GradientOrigin=new RelativePoint(.64,.31,RelativeUnit.Relative),Radius=.62')
 $s=$s -replace '\b\w+\.Freeze\(\);',''
 $s=$s.Replace('d.PushTransform(new ScaleTransform(Scale,Scale))','d.PushTransform(Matrix.CreateScale(Scale,Scale))')
 $s=$s.Replace('FontStyles.','FontStyle.').Replace('FontWeights.','FontWeight.').Replace('FontStretches.','FontStretch.')

 $s=$s.Replace('var delta=(at-head)/scale','Vector delta=(at-head)/scale').Replace('var axis=Destination-other','Vector axis=Destination-other').Replace('var axis=startB-startA','Vector axis=startB-startA').Replace('var span=Position-mouth','Vector span=Position-mouth').Replace('var tail=tip-center','Vector tail=tip-center')
 foreach($expr in 'at-stillAt','p-path[path.Count-1].Pos','pt-rest','Model(p)-BubbleCenter','at-rig.Limbs[limb].Points[i].XY'){$s=$s.Replace("($expr).Length","((Vector)($expr)).Length")}
 $s=$s.Replace('var q=rig.Dynamics.Local','Vector q=rig.Dynamics.Local')
 $s=$s -replace '(\w+)\.LengthSquared','Vector.Dot($1,$1)'
 $s=$s.Replace('((Vector)(at-rig.Limbs[limb].Points[i].XY)).LengthSquared','Math.Pow(((Vector)(at-rig.Limbs[limb].Points[i].XY)).Length,2)')
 $s=$s -replace '(dest|meeting)\.Y=(Math.Max\([^;]+);','$1=$1.WithY($2);'
 if($name -eq 'SoftMenu'){
    $s=$s -replace '(?m)^\s*Add\(ActionId.Consent,.*$', ''
    $s=$s.Replace('Add(ActionId.Home,-119,25,81,51,2,"返回");','Add(ActionId.Home,0,25,125,51,2,"返回菜单");')
 }
 if($name -eq 'StageArt'){$s=$s.Replace('if(State.Dozing)'+[char]10+'            {','if(State.Dozing && !Menu)'+[char]10+'            {')}
 Set-Content "obj/shared/$name.cs" -Value $s -Encoding utf8
}
