using static Sdvig.Physics;
using static Sdvig.Simulation;

namespace Sdvig;

// Opponents in the factory paint game share one pose and one focus across all
// clients. A patrol is anchored to its assigned workshop so objectives stay findable.
public sealed partial class Rival
{
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public Guid PersistentId {get;set;}
    const double Windup=.89;
    public string Mode { get; set; }="patrol";
    public double Yaw { get; set; }
    public double Phase { get; set; }
    public double Speed { get; set; }
    public double Wait { get; set; }
    public double Wind { get; set; }
    public double Follow { get; set; }
    public double Pitch { get; set; }
    public double Depth { get; set; }=12;
    public double Cooldown { get; set; }
    public Backpack? Supplies { get; set; }
    public double Reload { get; set; }
    public int Ammo { get; set; }=-1;
    public int Special { get; set; }
    public int Shots { get; set; }
    public int Focus { get; set; }
    public double LastX { get; set; }
    public double LastZ { get; set; }
    public double Memory { get; set; }
    public int Corner { get; set; }
    public double Retired { get; set; }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public int SurrenderCache { get; set; }

    public object Pose(Target? actor=null)=>new {PersistentId,
        gear=Account==null?null:new {weapon=actor?.HeldWeapon?.Id,integrity=actor?.HeldWeapon?.Integrity,pack=Account.Pack?.Id,Special},
        Mode,Surrendered,SurrenderCache,Shots,Ammo,Team,Place,Reaction,gesture=Math.Round(Gesture,2),sequence=Event,reload=Math.Round(Reload,3),pitch=Math.Round(Pitch,4),
        depth=Math.Round(Depth,3),yaw=Math.Round(Yaw,4),phase=Math.Round(Phase,4),
        speed=Math.Round(Speed,3),follow=Math.Round(Follow,3),retired=Math.Round(Retired,3)};
    public double Charge=>Wind/Windup;

    void Face(double dx,double dz)
    {
        if(Math.Abs(dx)+Math.Abs(dz)<.001)return;
        double delta=Math.IEEERemainder(Math.Atan2(dx,dz)-Yaw,Math.Tau);
        Yaw=Math.IEEERemainder(Yaw+Math.Clamp(delta,-4.9*Step,4.9*Step),Math.Tau);
    }

    [System.Text.Json.Serialization.JsonInclude]
    public int Stance {get;private set;}
    public double Lift {get;set;}
    public double Vertical {get;set;}
    public double Landing {get;set;}
    public double Perch {get;set;}
    double Floor(Target actor)=>actor.Y-Eye-Lift-Perch;

    public bool TryJump(Sector scene,Target actor)
    {
        if(actor.Rival!=this || actor.Hp<=0 || actor.Condition?.Unconscious==true || Surrendered ||
            Lift>0 || Vertical!=0)return false;
        int from=Stance;
        if(!TryStance(scene,actor,0))return false;
        if(from==2 || Landing>0)return false;
        Vertical=Locomotion.LaunchSpeed(CarryLoad.Of(actor,scene),actor.Condition?.Mobility??1);
        return Vertical>0;
    }

    void LandStep(Target actor,double floor,double support)
    {
        if(Math.Abs(support-Perch)>.00001)
        {
            Lift=Math.Max(0,Perch+Lift-support);
            Perch=support;
        }
        actor.Y=floor+Perch+Lift+Eye;
    }

    public bool TryStance(Sector scene,Target actor,int stance)
    {
        if(actor.Rival!=this || stance is <0 or >2 || Lift>0 || Vertical!=0 ||
            !Physics.RoomAbove(scene,actor.X,Floor(actor),actor.Z,Perch,Locomotion.Height(stance)))return false;
        if(Stance!=stance){path.Clear();cursor=0;routeAfter=0;}
        Stance=stance;
        return true;
    }

    bool Walkable(Sector m,Target t,IEnumerable<Player> group,double x,double z)
    {
        if(Distance(t.HomeX,t.HomeZ,x,z)>6.7||!Physics.Footing(m,x,z,Floor(t),Perch+Lift,Locomotion.Height(Stance),out _,out _)||m.District?.Height(x,z)>.01)return false;
        if(Distance(m.StartX,m.StartZ,x,z)<3.15)return false;
        if(m.Outing is {Unlocked:true} op&&Distance(op.Exit.X,op.Exit.Z,x,z)<2.6)return false;
        foreach(var player in group)
            if(Math.Abs(player.Y)<1.9&&Distance(player.X,player.Z,x,z)<(player.Down?1.9:1.04))return false;
        foreach(var other in m.Targets)
            if(t!=other&&other.Hp>0&&Square(other.X-x)+Square(other.Z-z)<.66)return false;
        return true;
    }

    double WalkStride(Target t,double requestedSpeed)
    {
        double pace=ActorActions.WalkSpeed*(t.Condition?.Mobility??1)*Wardrobe.CutPace(t.Cut);
        return ActorActions.Stride(pace*Locomotion.PaceFactor(Stance),requestedSpeed/ActorActions.WalkSpeed);
    }

    bool Move(Sector m,Target t,IEnumerable<Player> group,double x,double z,double speed)
    {

        double dx=x-t.X,dz=z-t.Z,d=Math.Sqrt(dx*dx+dz*dz);
        if(d<.12)return false;
        Face(dx,dz);
        double k=Math.Min(d,WalkStride(t,speed))/d;
        double nextX=t.X+dx*k,nextZ=t.Z+dz*k;
        if(!Walkable(m,t,group,nextX,nextZ))
        {
            // Slide along shelving and door frames, without cutting across their corners.
            if(Math.Abs(dx)>.15*d&&Walkable(m,t,group,nextX,t.Z))nextZ=t.Z;
            else if(Math.Abs(dz)>.15*d&&Walkable(m,t,group,t.X,nextZ))nextX=t.X;
            else
            {
                if(Physics.Footing(m,nextX,nextZ,Floor(t),Perch+Locomotion.JumpHeight(Locomotion.LaunchSpeed(CarryLoad.Of(t,m),t.Condition?.Mobility??1)),Locomotion.Height(0),out _,out double top) && top>Perch)
                    TryJump(m,t);
                return false;
            }
        }
        if(!Physics.Footing(m,nextX,nextZ,Floor(t),Perch+Lift,Locomotion.Height(Stance),out var floor,out var support))return false;
        LandStep(t,floor,support);
        double moved=Distance(t.X,t.Z,nextX,nextZ);
        t.X=nextX;t.Z=nextZ;
        Speed=moved/Step;
        Phase=(Phase+moved*4.68)%Math.Tau;
        return true;
    }

    Player? Find(Sector map,Target t,IEnumerable<Player> group)
    {
        Player? picked=null;
        double nearest=double.MaxValue;
        foreach(var p in group)
        {
            if(p.Zone!=map.Id||p.Down||p.Arriving)continue;
            double dx=p.X-t.X,dy=p.Feet+p.EyeHeight*.8064516129-t.Y,dz=p.Z-t.Z;
            double dist=dx*dx+dy*dy+dz*dz;
            if(dist>15*15||Wall(map,t.X,t.Y,t.Z,dx,dy,dz,1)<1)continue;
            if(p.Id==Focus&&Wind>0)return p;
            if(dist>=nearest)continue;
            picked=p;
            nearest=dist*(p.Id==Focus?.8:1);
        }
        return picked;
    }

    public void Update(World world,Sector map,Target t,IEnumerable<Player> group)
    {
        Speed=0;
        if(Lift!=0 || Vertical!=0 || Landing>0)
        {
            double floor=Floor(t);
            (Lift,Vertical,Landing)=Locomotion.AirStep(map,t.X,floor,t.Z,Perch,Locomotion.Height(Stance),Lift,Vertical,Landing,out bool landed);
            if(landed)Landing=Locomotion.LandingDelay(CarryLoad.Of(t,map),t.Condition?.Mobility??1);
            t.Y=floor+Perch+Lift+Eye;
        }
        var coveredAid=Team>0?Assignment(map,t):null;
        if(coveredAid!=null && (t.Hp<=0 || Surrendered || t.Condition?.Unconscious==true || Reload>0 ||
            !QuietForAid(this,map)))coveredAid.StopAid(map,"guardUnavailable",t.Id);
        var team=Team>0 && map.Patrols!=null?map.Patrols[Team-1]:null;
        if(team!=null)ExpireReport(map,t,team);
        void Interrupt(string reason)
        {
            ClearOrder(t,reason);
            Decision.Cancel(reason,(_,_)=>StopAid(map,reason));
            if(AidTarget.HasValue)StopAid(map,reason);
            coveredAid?.StopAid(map,"guardPaused",t.Id);
        }
        if(t.Hp<=0)
        {
            Interrupt("medicDead");Mode="out";Wind=0;Follow=0;
            Retired=Math.Min(1.5,Retired+Step);
            return;
        }
        if(t.Condition?.Advance(t)==true){Interrupt("medicUnconscious");return;}
        if(team!=null)UpdatePsychology(map,t);
        if(Surrendered){Interrupt("medicSurrendered");AwaitMercy(map,t,group);return;}
        if(WeaponLost && team!=null){Interrupt("unarmed");Pause(world,map,t,team,group);return;}
        var leader=team==null?null:Command(map,team,t);
        if(Flanking && !SupportsFlank(map,t,leader,Focus))CancelFlank(t);
        if(Team>0 && world.Locker!=null)Salvage.Weapon(world.Locker,map,t);
        var stats=t.Appearance(map);
        if(Ammo<0)Ammo=stats.Magazine;
        string family=stats.Family.Length==0?"ammo":stats.Family;
        if(Supplies==null)
        {
            Supplies=new Backpack{Width=t.PackSize==6?6:5};
            bool marked=t.Grade>=4 && t.Chief!=null && Goods.ByKey.ContainsKey(family+"ap");
            if(marked)Special=Ammo;
            if(Team>0 && Place==1 && world.Rules!=null && world.Locker!=null)
                Supplies.Issue(world.Locker,"aid",1,-5);
            if(Team>0 && map.Region>0 && (t.Origin>=2 || Team==2) && world.Locker!=null)
            {
                Supplies.Issue(world.Locker,"radio",1,-6);
                RadioChannel=Team;
            }
            Supplies.Issue(world.Locker,marked?family+"ap":family,FieldSupply.StartingStock,-4);
        }
        if(Account!=null)Salvage.SyncWeapon(world.Rules!,map,t);
        int reserve=FieldSupply.Available(Supplies,family);
        Cooldown=WeaponCycle.AdvanceCooldown(Cooldown);
        double reloadTime=stats.ReloadTime*(t.Condition?.Hands==true?1.18:1);
        void StartReload()
        {
            Reload=reloadTime;
            world.RecordWeapon(t,map,"reloadStart",reserve);
        }
        if(Ammo==0 && Reload<=0 && reserve>0)StartReload();
        Follow=Math.Max(0,Follow-Step/.3);
        if(Reload>0)
        {
            Reload=WeaponCycle.AdvanceReload(Reload);
            if(Reload==0)
            {
                var (loaded,special)=FieldSupply.Withdraw(Supplies,family,stats.Magazine-Ammo,true);
                Ammo+=loaded;
                Special+=special;
                reserve-=loaded;
                if(Account!=null){Salvage.SyncWeapon(world.Rules!,map,t);team?.Record(map,"reload",t.Id);}
                world.RecordWeapon(t,map,"reloadEnd",reserve);
            }
        }

        if(team!=null && leader==null && PlanReason=="leaderLost" && Morale>=.42 && Startle<=map.Time)
        {
            Interrupt("commanderUnavailable");Mode="listen";Wind=0;return;
        }
        bool wasFrozen=FreezeUntil>map.Time;
        if(team!=null && Startle<=map.Time && Hesitate<=map.Time && Pause(world,map,t,team,group))
        {
            Interrupt(Mode);
            if(!wasFrozen && FreezeUntil>map.Time)NotifyFreeze(map,t,team);
            return;
        }
        bool startled=team!=null && Startle>map.Time;
        bool listening=team!=null && Hesitate>map.Time && Focus==0;
        var p=team==null?Find(map,t,group):startled || listening?null:Observe(map,t,group);
        if(coveredAid!=null && (p!=null || Notice>0))
        {
            coveredAid.aidWaitUntil=map.Time+1;
            coveredAid.StopAid(map,"guardContact",t.Id);
        }
        void Tactic(bool danger)
        {
            if(startled){ClearOrder(t,"underFire");Mode="flinch";Wind=0;return;}
            if(listening && danger){Mode="listen";return;}
            if(p!=null)
            {
                StopAid(map,"medicContact");
                if(Focus!=p.Id)Wind=0;
                Focus=p.Id;LastX=p.X;LastZ=p.Z;Memory=3.7;
                double dx=p.X-t.X,dz=p.Z-t.Z,dy=p.Feet+p.EyeHeight*.8064516129-t.Y;
                double d=Math.Sqrt(dx*dx+dy*dy+dz*dz);
                // Commit to one animation early enough for the player to sidestep it.
                if(Wind<.39 || Wind>=Windup)
                {
                    Face(dx,dz);
                    Pitch=Math.Atan2(dy,Math.Sqrt(dx*dx+dz*dz));
                    Depth=Math.Max(1.7,d);
                }
                if(Reload>0){StopAid(map,"reload");ClearOrder(t,"reload");Mode="reload";return;}
                if(team!=null && Follow<=0 && Maneuver(map,t,team,leader,p,group))return;
                if(team!=null && coverRoute && coverThreat?.Id==p.Id)
                {
                    Respond(map,t,group,p);
                    if(Speed>0 || Mode=="cover" && coverRoute){Wind=0;return;}
                }
                var turned=Math.Abs(Math.IEEERemainder(Math.Atan2(dx,dz)-Yaw,Math.Tau))<.2;
                if(d<=11.7 && (turned || Wind>0))
                {
                    coverRoute=false;ReservedUntil=0;
                    CancelFlank(t);
                    Mode="signal";
                    Wind=Math.Min(Windup,Wind+Step);
                    if(Wind<Windup)return;
                    bool single=(t.Outfit??map.RivalGear)[0].Kind=="rubezh";
                    if(WeaponCycle.Fire(stats,single,single,true,Cooldown,Reload,Ammo) is not double next)return;
                    Cooldown=next;
                    RivalVolley(world,map,t,this,group);
                    if(team!=null)Patrol.Gunshot(map,t.X,t.Y,t.Z,t);
                    if(Special>0)Special--;
                    Shots++;
                    Ammo--;
                    if(Account!=null)Salvage.SyncWeapon(world.Rules!,map,t);
                    world.RecordWeapon(t,map,"shot",reserve);
                    if(Ammo==0 && reserve>0)StartReload();
                    Follow=1;Mode="watch";
                    return;
                }
                Wind=0;
                Mode="watch";
                if(team!=null)Respond(map,t,group,p);
                else if(d>6.2&&Follow==0&&Move(map,t,group,p.X,p.Z,2.18))Mode="follow";
                return;
            }
            if(team!=null && !coverRoute && orderedBy!=null)ClearOrder(t,"lostContact");
            // Leave the downed avatar accessible for the other players.
            CancelFlank(t);
            if(team==null && Focus!=0 && group.Any(q=>q.Id==Focus && q.Down))Memory=0;
            Focus=0;
            Wind=0;
            if(Follow>0){StopAid(map,"followThrough");Mode="watch";return;}
            Pitch*=.85;
            if(Reload>0){StopAid(map,"reload");ClearOrder(t,"reload");Mode="reload";return;}
            if(team!=null)
            {
                if(danger && ContinueCover(map,t,group))return;
                if(danger){Routine(map,t,group,team);return;}
                Memory=Math.Max(0,Memory-Step);
                EvaluateAt=0;
                if(map.Targets.Any(m=>m.Rival?.AidTarget==t.Id && m.Rival.AidProgress>0))
                {
                    StopAid(map,"receivingAid");Mode="receiveAid";return;
                }
                if(!ReviewReturn(map,t,team)){Mode="wait";return;}
                if(CoverAid(map,t,coveredAid,group))return;
                if(coveredAid?.AidGuard==t.Id){coveredAid.AidGuard=null;coveredAid.AidPost=null;}
                Routine(map,t,group,team,search:false);return;
            }
        }
        if(team!=null)
        {
            Decide(world,map,t,team,group,p,startled,Tactic);
            return;
        }
        Tactic(false);
        if(p!=null || Follow>0 || Reload>0)return;
        if(Memory>0)
        {
            Mode="search";
            Memory=Math.Max(0,Memory-Step);
            if(Memory>1.3&&Move(map,t,group,LastX,LastZ,1.64))return;
            Yaw+=Math.Sin(4.5*Memory)*1.76*Step;
            return;
        }
        if(Distance(t.X,t.Z,t.HomeX,t.HomeZ)>3.25)
        {
            Mode="return";
            if(Move(map,t,group,t.HomeX,t.HomeZ,1.55))return;
        }
        Mode="patrol";
        if((Wait-=Step)>0)return;
        double a=t.Id*2.174+Corner*1.571+.52;
        double x=t.HomeX+Math.Cos(a)*2.12,z=t.HomeZ+Math.Sin(a)*1.97;
        if(Move(map,t,group,x,z,.94))return;
        Corner=(Corner+1)%4;
        Wait=.67+.17*(t.Id%4);
    }
}
