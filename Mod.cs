using HarmonyLib;
using Meitou.Modding;
using Meitou.Simulation;
using System.Collections;
using System.Reflection;

namespace Fanfare;

public sealed class Mod : IMod
{
    static Session? current;
    internal static void Warn(string message)=>error(message);
    static Action<string> error = Console.Error.WriteLine;
    public void Initialize(ModContext c)
    {
        error = c.LogError;
        Feed.Settings=new Options();
        c.AddSettings(Feed.Settings);
        Install(c.Harmony, c.Log);
        c.AddSystem("Fanfare.Session", b => { rewards.Clear(); Feed.Reset(); return current=new Session(b.Data); }, SystemAnchor.End);
    }

    internal static void Install(Harmony h, Action<string> log)
    {
        void Hook(string name, string method, string? after, string? before = null, bool generic = false)
        {
            try
            {
                var t = AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetType(name)).FirstOrDefault(x => x != null);
                if (t == null) { log("Unavailable: " + name); return; }
                if (generic) t = t.MakeGenericType(typeof(CharacterId));
                var target = AccessTools.DeclaredMethod(t, method) ?? throw new MissingMethodException(method);
                h.Patch(target, before == null ? null : new HarmonyMethod(typeof(Mod), before),
                    after==null ? null : new HarmonyMethod(typeof(Mod), after));
                log("Listening: " + name + "." + method);
            }
            catch (Exception e) { error(name + "." + method + ": " + e.Message); }
        }
        Hook("Meitou.Game.Ui.Hud.HudBanners", "Draw", nameof(Draw));
        const string dialogue = "Meitou.Simulation.Dialogue.DialogueSystem";
        Hook(dialogue, "MoneyEffect", nameof(Paid), nameof(Balance));
        Hook(dialogue, "Recruit", nameof(Joined), nameof(Candidate));
        foreach (string m in new[]{"Claim","PayBounty"})
            Hook("Meitou.Simulation.Crime.ArrestSystem", m, nameof(Bounty));
        Hook("Meitou.Simulation.Locks.FixtureRegistry","SetSlave",nameof(Escape),nameof(Enslaved));
        Hook("Meitou.Simulation.Factions.UniqueCharacters","Died",null,nameof(Death));
        Hook("GuildQuests.Game.GuildSystem","Apply",nameof(BoardEnd),nameof(BoardStart));
        Hook("GuildQuests.Game.GuildSystem","AfterStanding",nameof(Standing));
        Hook("GuildQuests.Game.Goods", "Pay", nameof(Guild), nameof(Balance));
        Hook("QuestLog.Live.Journal", "AddRewarded", nameof(Reward));
        Hook("QuestLog.Live.SnapshotBuilder", "Build", nameof(Quests));
        Hook("ProvingGrounds.Town.TownBookie", "Settle", nameof(Bet), nameof(Balance));
        Hook("ProvingGrounds.Core.Glue.TownArenaLogic`1", "SettleChallenge", nameof(Arena), nameof(ArenaStart), true);
    }

    static void Balance(World __0, out long __state) => __state = __0.Player.Money;
    static void Paid(World __0, long __state) => Feed.Credit(__0.Player.Money - __state);
    static void Enslaved(CharacterCold __1,out bool __state) => __state=__1.IsPlayer && __1.SlaveState==1;
    static void Escape(CharacterCold __1,bool __state)
    {
        if(__state && __1.SlaveState==2 && __1.DiedTick<0 && __1.Medical?.Dead!=true)
            Feed.Send("FREEDOM",__1.Name);
    }
    static void Death(Meitou.Simulation.Factions.UniqueCharacters __instance,string __0,bool __1,int __2)
    {
        try { current?.Fallen(__instance,__0,__1,__2); } catch(Exception e){error(e.Message);}
    }

    // Only combine payment and rank within one board command. Trials finish independently.
    internal sealed class Turn { internal long? Cats; internal string? Rank; }
    [ThreadStatic] static Turn? turn;
    static void BoardStart(out Turn? __state) { __state=turn; turn=new(); }
    static void BoardEnd(Turn? __state)
    {
        var done=turn;
        turn=__state;
        if(done!=null) Finish(done);
    }
    internal static void Finish(Turn done)
    {
        if(done.Rank!=null && Feed.Settings.Promotion)
            Feed.Send("GUILD PROMOTION","Rank "+done.Rank,done.Cats??0);
        else if(done.Cats is long cats) Feed.Send("QUEST COMPLETE","Guild contract",cats);
    }
    static void Guild(World __0,long __state)
    {
        long amount=Math.Max(0,__0.Player.Money-__state);
        if(turn!=null) turn.Cats=amount;
        else Finish(new(){Cats=amount});
    }
    static void Standing(object __instance,object __1)
    {
        try
        {
            object Get(object o,string name)=>AccessTools.Property(o.GetType(),name).GetValue(o)!;
            var rank=Get(Get(Get(__instance,"State"),"Standing"),"Rank");
            if(Convert.ToInt32(rank)<=Convert.ToInt32(Get(__1,"Rank"))) return;
            if(turn!=null) turn.Rank=rank.ToString();
            else Finish(new(){Rank=rank.ToString()});
        }
        catch(Exception e){error(e.Message);}
    }
    static void Bounty(int __result) { if (__result > 0) Feed.Send("BOUNTY CLAIMED", "", __result); }
    static void Bet(object __instance, World __0, int __1, long __state)
    {
        // Eligibility may change during settlement, converting even a decisive match to a refund.
        long paid = __0.Player.Money - __state;
        if (__1 < 0 || paid <= 0) return;
        try
        {
            var logic = AccessTools.Property(__instance.GetType(), "Logic").GetValue(__instance)!;
            var result = AccessTools.Property(logic.GetType(), "Result").GetValue(logic)!;
            Feed.Win(result.GetType().GetField("Outcome")?.GetValue(result)?.ToString() == "Won", paid);
        }
        catch (Exception e) { error(e.Message); }
    }
    static void ArenaStart(object __0, out long? __state) => __state = ArenaWorld(__0)?.Player.Money;
    static void Arena(object __0, int __1, long? __state)
    {
        if (__state is long was && ArenaWorld(__0) is World w) Feed.Win(__1 == 1, w.Player.Money - was);
    }
    static World? ArenaWorld(object host)
    {
        try { return AccessTools.Property(host.GetType(), "W")?.GetValue(host) as World; }
        catch { return null; }
    }
    static void Candidate(World __0, CharacterId __2, out string? __state)
    {
        var table = __0.Characters;
        __state = table.TryResolveNext(__2, out int i) && table.Cold(i) is { IsPlayer:false } c ? c.Name : null;
    }
    static void Joined(World __0, CharacterId __2, string? __state, bool __result)
    {
        var table = __0.Characters;
        if (__result && __state != null && table.TryResolveNext(__2, out int i) && table.Cold(i) is { IsPlayer:true })
            Feed.Send("NEW RECRUIT", __state);
    }

    // Journal updates are drained by the tracker on the simulation thread before Build.
    static readonly HashSet<(string Giver,string Dialogue)> rewards = new();
    static void Reward(string __0,string __1) => rewards.Add((__0,__1));
    internal static bool Eligible(object entry)
    {
        object? Read(string key) => entry.GetType().GetProperty(key)?.GetValue(entry);
        if (Read("Group")?.ToString() is not ("Storylines" or "Factions")
            || Read("Subject") is not string giver || Read("Tasks") is not IEnumerable tasks) return false;
        foreach (object task in tasks)
            if (task.GetType().GetProperty("Dialogues")?.GetValue(task) is IEnumerable<string> ids
                && ids.Any(id => rewards.Contains((giver,id)))) return true;
        return false;
    }
    // Consume the journal's announcement stream, never a scan of completed entries.
    static void Quests(object __result, bool __4)
    {
        if (__4 || rewards.Count == 0) { rewards.Clear(); return; }
        try
        {
            var pair = (System.Runtime.CompilerServices.ITuple)__result;
            var snap = pair[0]!;
            var steps = snap.GetType().GetMethod("StepsOf")!;
            foreach (object entry in (IEnumerable)pair[1]!)
            {
                string Read(string key) => entry.GetType().GetProperty(key)?.GetValue(entry)?.ToString() ?? "";
                if (!Eligible(entry)) continue;
                if (steps.Invoke(snap,[entry]) is Array {Length: > 0} tasks && tasks.Cast<object>().All(x=>x.ToString()=="Done"))
                    Feed.Send("QUEST COMPLETE", Read("Title"));
            }
        }
        catch (Exception e) { error(e.Message); }
        finally { rewards.Clear(); }
    }

    static bool failed;
    static void Draw(object __0, float __3, float __4)
    {
        if (failed) return;
        try { if (Feed.Frame() is {} frame) Banner.Draw(__0,__3,__4,frame); }
        catch (Exception e) { failed = true; error("Fanfare display disabled: " + e); }
    }
}
