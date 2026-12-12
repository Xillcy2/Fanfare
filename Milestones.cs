using Meitou.Modding;
using Meitou.Simulation;
using Meitou.Simulation.Population;
using Meitou.Simulation.Factions;
using System.Text;

namespace Fanfare;

public sealed class Options
{
    [Setting("Outpost defended")] public bool Defence {get;set;} = true;
    [Setting("First outpost")] public bool Founded {get;set;} = true;
    [Setting("New alliances")] public bool Alliance {get;set;} = true;
    [Setting("Guild promotions")] public bool Promotion {get;set;} = true;
    [Setting("Escape from slavery")] public bool Escape {get;set;} = true;
    [Setting("Unique enemies defeated")] public bool Unique {get;set;} = true;
    [Setting("Quest completion")] public bool Quest {get;set;} = true;
    [Setting("Recruitment")] public bool Recruit {get;set;} = true;
    [Setting("Bounties")] public bool Bounty {get;set;} = true;
    [Setting("Arena wins")] public bool Victory {get;set;} = true;
    [Setting("Show cats and dialogue payments")] public bool Money {get;set;} = true;

    internal bool Allows(string label) => label switch
    {
        "OUTPOST DEFENDED" => Defence, "A NEW BEGINNING" => Founded,
        "ALLIANCE FORGED" => Alliance, "GUILD PROMOTION" => Promotion,
        "FREEDOM" => Escape, "LEGEND FELLED" => Unique,
        "QUEST COMPLETE" => Quest, "NEW RECRUIT" => Recruit,
        "BOUNTY CLAIMED" => Bounty, "VICTORY" => Victory,
        "CATS RECEIVED" => Money, _ => false
    };
}

// Persist firsts only. Rebuild live observations silently on each load.
internal sealed class Firsts
{
    bool founded;
    readonly HashSet<string> allies = new(StringComparer.Ordinal);
    public bool Town(bool baseline) { bool show=!baseline && !founded; founded=true; return show; }
    public bool Ally(string id,bool crossed) => allies.Add(id) && crossed;
    public void Write(Stream s)
    {
        using var w=new BinaryWriter(s,Encoding.UTF8,true);
        w.Write(1); w.Write(founded); w.Write(allies.Count);
        foreach(var id in allies.Order(StringComparer.Ordinal)) w.Write(id);
    }
    public void Read(Stream s)
    {
        using var r=new BinaryReader(s,Encoding.UTF8,true);
        if(r.ReadInt32()!=1) return;
        founded=r.ReadBoolean();
        int count=r.ReadInt32();
        if(count is <0 or >100000) return;
        for(int i=0;i<count;i++) allies.Add(r.ReadString());
    }
}

internal sealed class Session(PopulationData data) : IRaidObserver, IModSaveData
{
    readonly Firsts firsts=new();
    readonly Dictionary<int,bool> relations=new();
    readonly HashSet<(int,int)> defended=new();
    World? world;
    public void Write(Stream stream)=>firsts.Write(stream);
    public void Read(Stream stream)
    {
        try { firsts.Read(stream); }
        catch(Exception e) when(e is IOException or FormatException) { Mod.Warn(e.Message); }
    }
    public void SlowWorld(World w)
    {
        var p=w.Player;
        if(!p.Exists || p.InCreation || p.Faction<0) return;
        bool baseline=world==null;
        if(!baseline && w.Tick%w.Every(30)!=0) return;
        world=w;
        var town=w.Buildings.Towns.FirstOrDefault(t=>t.Owner==p.Faction);
        if(town!=null && firsts.Town(baseline)) Feed.Send("A NEW BEGINNING",town.Name);
        for(int f=0;f<data.Factions.Count;f++)
        {
            var faction=data.Factions[f];
            if(f==p.Faction || faction.NotReal || !data.Relations.Contains(f)) continue;
            bool ally=data.Relations.IsAlly(f,p.Faction);
            bool crossed=relations.TryGetValue(f,out bool old) && !old;
            relations[f]=ally;
            if(ally && firsts.Ally(faction.Id,crossed)) Feed.Send("ALLIANCE FORGED",faction.Name);
        }
    }
    internal static bool Defence(bool reached,bool fought,RaidOutcome outcome) =>
        reached && fought && outcome==RaidOutcome.Defeated;
    public void RaidEnded(World w,in RaidEnd raid)
    {
        if(w!=world || !Defence(raid.Reached,raid.FoughtPlayer,raid.Outcome)) return;
        int number=raid.Town.PlayerTown;
        var town=w.Buildings.Towns.FirstOrDefault(t=>t.Number==number && t.Owner==w.Player.Faction);
        if(town!=null && defended.Add((raid.Faction,raid.Instance)))
            Feed.Send("OUTPOST DEFENDED",town.Name);
    }
    internal void Fallen(UniqueCharacters roster,string id,bool byPlayer,int faction)
    {
        if(!byPlayer || world==null || world.Uniques!=roster || faction==world.Player.Faction ||
           !data.Relations.Contains(faction) || !data.Relations.IsHostile(faction,world.Player.Faction) ||
           roster.Find(id) is not { State:UniqueState.Alive } entry) return;
        var h=entry.Handle;
        if(h.IsNone || !world.Characters.IsAlive(h) || world.Characters.Cold(h.Slot) is not {IsPlayer:false} c) return;
        Feed.Send("LEGEND FELLED",c.Name);
    }
}
