namespace Sdvig;

internal static class WeaponCycle
{
    internal static double AdvanceCooldown(double remaining)
    {
        double next=remaining<=0?0:remaining-Simulation.Step;
        return Math.Abs(next)<1e-9?0:next;
    }

    internal static double AdvanceReload(double remaining)=>Math.Max(0,remaining-Simulation.Step);

    internal static double? Fire(Specs stats,bool singleOnly,bool tap,bool held,double cooldown,double reload,int ammo)
    {
        if(ammo<=0 || reload>0 || cooldown>0 || !(tap || held && !singleOnly))return null;
        return stats.Delay/1000d+(tap?0:cooldown);
    }
}
