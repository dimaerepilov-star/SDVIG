namespace Sdvig;

public static partial class Salvage
{
    // Looking is shared per container. Closing the pack pauses discovery, not ownership.
    public const int TicksPerFind=12;
    public static string? Search(World world,Player p,int zone,int box,string section="")
    {
        if(box==0){CloseSearch(p);return null;}
        if(!p.Native || zone<=0 || p.Zone!=zone || p.Down || p.Action!=null ||
           Nearby(p,world.Maps[zone]) is not {} bin || bin.Id!=box)return "Подойди к находке ещё раз.";
        if(section!="" || p.SectionSearch)return Inspect(world,p,bin,section);
        p.SearchBox=bin.Hidden>0?bin.Id:0;
        return null;
    }

    public static void SearchStep(World world,Sector map,IEnumerable<Player> players)
    {
        StepSections(world,map,players);
        foreach(var p in players)
        {
            if(p.SectionSearch)continue;
            if(p.SearchBox==0 && !p.AutoSearch)continue;
            if(p.Zone!=map.Id || p.Action!=null || p.Down || Nearby(p,map) is not {} bin ||
                !p.AutoSearch && bin.Id!=p.SearchBox || bin.Hidden==0)
            {
                p.SearchBox=0;
                continue;
            }
            // Two people can inspect the same shelf, but the world clock only ticks once.
            if(bin.LastSearch==map.Time)continue;
            bin.LastSearch=map.Time;
            // Use the fastest active inspector, independently of connection order.
            bool Inspecting(Player who)=>who.SearchBox==bin.Id && who.Zone==map.Id && !who.Down &&
                who.Action==null && Nearby(who,map)==bin;
            int ticks=p.Career.SearchTicks;
            if(++bin.Elapsed<ticks)
            {
                if(bin.Elapsed<TicksPerFind-Career.Skills[0].Marks.Length)continue;
                foreach(var who in players)
                    if(who!=p && Inspecting(who))ticks=Math.Min(ticks,who.Career.SearchTicks);
                if(bin.Elapsed<ticks)continue;
            }
            bin.Elapsed=0;
            bin.Discovered++;
            if(bin.Hidden==0)
            {
                // Both active inspectors get practice, but one box advances the shift only once.
                world.Locker?.Orders.Record(world,"search",1,p.Name);
                foreach(var who in players)
                    if(Inspecting(who))
                        {
                            world.Locker?.Early.Inspect(who,map,bin);
                            Career.Record(world,who,"search",shared:false);
                        }
            }
        }
    }
}
