using Meitou.Simulation.Population;
using System.Reflection;
using System.Numerics;
using System.Runtime.CompilerServices;
using Meitou.Data.Ui;
using Fanfare;
using QuestLog.Data;

static void Require(bool ok,string reason)
{
    if(!ok) throw new Exception(reason);
}
foreach(string name in new[]{"Meitou.Simulation","GuildQuests","QuestLog","ProvingGrounds.Core","ProvingGroundsMeitou"})
    Assembly.Load(name);
var game=Assembly.Load("MeitouClient");
var hooks=new List<string>();
Mod.Install(new HarmonyLib.Harmony("Fanfare.Check"), hooks.Add);
foreach(var msg in hooks) Console.WriteLine(msg);
Require(hooks.Count==14 && hooks.All(x=>x.StartsWith("Listening:")), "Hook missing");
object Blank(string name)=>RuntimeHelpers.GetUninitializedObject(game.DefinedTypes.Single(t=>t.Name==name));
var canvas=Blank("KitCanvas");
HarmonyLib.AccessTools.Field(canvas.GetType(),"<Renderer>k__BackingField").SetValue(canvas,Blank("MeitouUiRenderer"));
_ = new Banner(canvas);

var quest=new QuestEntry{Id="test",Group=QuestGroup.Storylines,Title="Crossing",Subject="giver",
    Tasks=[new QuestTask("work","reward"){Dialogues=["hand-in"]}]};
var journal=new QuestLog.Live.Journal();
Require(!Mod.Eligible(quest),"passive completion");
journal.AddRewarded("other","hand-in");
journal.AddRewarded("giver","other");
Require(!Mod.Eligible(quest),"unrelated rewards");
journal.AddRewarded("giver","hand-in");
Require(Mod.Eligible(quest),"matched task");
Require(!Mod.Eligible(quest with {Group=QuestGroup.Exploration}),"discovery");
var build=typeof(Mod).GetMethod("Quests",BindingFlags.Static|BindingFlags.NonPublic)!;
build.Invoke(null,[null,true]);
Require(!Mod.Eligible(quest),"load baseline");

Feed.Win(false,350);
Feed.Win(true,0);
Feed.Credit(-200);
Require(Feed.Frame()==null,"loss, refund or charge");
Feed.Win(true,2400);
Feed.Credit(250);
long now=Environment.TickCount64;
Require(Feed.Frame(now)?.Item.Cats==2400 && Feed.Frame(now+3400)==null && Feed.Frame(now+4400)?.Item.Cats==250,"order");
Feed.Reset();
Require(Feed.Frame()==null,"session reset");
foreach(var result in Enum.GetValues<RaidOutcome>())
{
    Require(Session.Defence(true,true,result)==(result==RaidOutcome.Defeated),"raid result");
    Require(!Session.Defence(true,false,result) && !Session.Defence(false,true,result),"unfought or away");
}
var firsts=new Firsts();
Require(!new Firsts().Town(true) && firsts.Town(false) && !firsts.Town(false),"town first");
Require(!firsts.Ally("existing",false) && !firsts.Ally("existing",true) && firsts.Ally("new",true),"first ally");
using var memory=new MemoryStream();
firsts.Write(memory); memory.Position=0;
var loaded=new Firsts();
loaded.Read(memory);
Require(!loaded.Town(false) && !loaded.Ally("new",true) && loaded.Ally("different",true),"save/load");
Mod.Finish(new(){Rank="B",Cats=400});
Require(Feed.Frame(now)?.Item is {Label:"GUILD PROMOTION",Title:"Rank B",Cats:400}
        && Feed.Frame(now+4400)==null,"one promotion");
Feed.Reset();
Feed.Settings.Promotion=false;
Mod.Finish(new(){Rank="B",Cats=400});
Require(Feed.Frame()?.Item is {Label:"QUEST COMPLETE",Cats:400},"muted promotion");
Feed.Reset();
Feed.Settings.Money=false;
Feed.Credit(100);
Feed.Send("GUILD PROMOTION","Rank A");
Feed.Send("OUTPOST DEFENDED","Testing");
Require(Feed.Frame()?.Item.Label=="OUTPOST DEFENDED","event settings");
Feed.Reset();
Feed.Settings=new();
foreach(long amount in new long[]{1,9,10,999,1000,34567,1500000,long.MaxValue})
{
    var fake=new Canvas();
    long prev=0;
    for(int i=0;i<=200;i++)
    {
        float age=i/60f;
        var (value,fraction)=Banner.Count(amount,age);
        Require(value>=prev && value<=amount && fraction>=0 && fraction<1,"counter");
        prev=value;
        fake.Readout="";
        Banner.Draw(fake,1280,720,(new("QUEST COMPLETE","A distant crossing",amount,0),age));
        Require(!fake.Clipped,"clip leaked");
    }
    Require(prev==amount && fake.Readout==new string(amount.ToString("N0",System.Globalization.CultureInfo.InvariantCulture).Reverse().ToArray()),"final digits");
}
Console.WriteLine("PASS: bindings, journal evidence, queue, payouts, 1608 simulated HUD frames");
class Canvas
{
    public Canvas Renderer=>this;
    public bool Clipped;
    public string Readout="";
    public void DrawCenteredText(string t,UiRect r,float s,Vector4 color,float spacing,bool upper){if(Clipped && color.X>.5f) Readout+=t;}
    public void GradientRect(UiRect r,Vector4 a,Vector4 b,float rad){if(r.Width>30 && r.Height>6) throw new Exception("background panel");}
    public void PushClip(UiRect r)=>Clipped=true;
    public void PopClip()=>Clipped=false;
    public string FitText(string t,float width,float px,float spacing,bool upper)=>t;
}
