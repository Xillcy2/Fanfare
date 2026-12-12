namespace Fanfare;

internal record Notice(string Label, string Title, long Cats, long At);
internal static class Feed
{
    internal static Options Settings=new();
    static readonly Queue<Notice> queue = new();
    static Notice? active;
    static long start;
    internal static void Reset() { lock(queue) { queue.Clear(); active = null; start=0; } }
    internal static void Credit(long cats) { if (cats > 0) Send("CATS RECEIVED","",cats); }
    internal static void Win(bool won,long cats) { if (won && cats > 0) Send("VICTORY","",cats); }
    internal static void Send(string label,string title,long cats=0)
    {
        if(!Settings.Allows(label)) return;
        if(!Settings.Money) cats=0;
        if(cats==0 && title.Length==0) title=label switch { "VICTORY"=>"Arena win","BOUNTY CLAIMED"=>"Bounty collected",_=>"" };
        lock(queue)
        {
            if (queue.Count >= 12) queue.Dequeue();
            queue.Enqueue(new(label,title,cats,Environment.TickCount64));
        }
    }
    internal static (Notice Item,float Age)? Frame(long? clock=null)
    {
        lock(queue)
        {
            long now = clock ?? Environment.TickCount64;
            if (active != null && now-start >= 3400) { active = null; }
            if(active==null && start!=0 && now-start<4400) return null;
            while (active == null && queue.TryDequeue(out var next))
                if (now-next.At < 45000) { active = next; start = now; }
            return active == null ? null : (active,(now-start)/1000f);
        }
    }
}
