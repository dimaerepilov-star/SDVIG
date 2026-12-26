using static Sdvig.Physics;
using System.Numerics;

namespace Sdvig;

public static partial class Simulation
{
    public const double Step = 1.0 / 30;
    public const int Cost = 10;

    public static void Tick(World world)
    {
        if(world.Home!=null && world.Online.Count>0)
        {
            double previous=world.ClockMinutes;
            world.ShiftTicks++;
            if(world.Rules is {Mode:>=0} rules)
                world.CalendarMinutes+=ShiftCycle.DayLength*Step/(rules.DayMinutes*60);
            if(world.Locker!=null)
            {
                if(world.Rules==null)world.Duty.Advance(world);
                else
                {
                    var power=world.Locker.Early.Power;
                    // Settle automatic trips before advancing a batch, including its final tick.
                    power.Advance(world,world.ClockMinutes-previous);
                    if(!power.Workshop)
                        foreach(var owner in world.Players.Values)
                            if(owner.Making is {} batch)owner.Making=batch with {Due=batch.Due+1};
                }
                Production.Advance(world);
                world.Locker.Early.Advance(world);
                SupplyRun.BackgroundTick(world);
            }
        }
        var active = world.Players.Values.Where(p => p.Zone != 0 && world.Online.Contains(p.Id));
        // Materialize the groups before a contract can spawn a new map or remove a finished one.
        foreach (var group in active.GroupBy(p => p.Zone))
        {
            var map = world.Maps[group.Key];
            map.PatrolTrace=world.PatrolTrace;
            map.Time += Step;
            map.Outing?.Advance(world,map,group);
            foreach (var p in group)
            {
                if (map.SettlementVehicle is { } truck && truck.Driver == p.Id) truck.Step(world, p);
                else UpdatePlayer(world, map, p);
            }
            if (world.InYard(map.Id)) continue;
            if(map.Flights.Count>0)
            {
                int first=world.Beams.Count;
                AdvanceFlights(world,map,group);
                for(int i=first;i<world.Beams.Count;i++)
                {
                    var beam=world.Beams[i].Beam;
                    if(beam.Final && group.Any(p=>p.Id==beam.Owner) && !beam.Red)
                        PatrolMiss(map,new((float)beam.X,(float)beam.Y,(float)beam.Z),
                            new((float)beam.Tx,(float)beam.Ty,(float)beam.Tz));
                }
            }
            if(map.Id>0 && map.Caches!=null)Salvage.SearchStep(world,map,group);
            if(world.Rules!=null && world.Locker!=null && map.Region>0 && map.Patrols!=null && map.Caches!=null)
                SupplyDrop.Tick(world,map,group);
            if(map.Patrols!=null)Patrol.Tick(world,map,group);
            foreach (var t in map.Targets)
            {
                UpdateTarget(world, map, t, group);
                map.PatrolTrace?.ObserveCover(map,t,group);
            }
            UpdateBolts(world, map, group);
            foreach(var p in group)FieldActions.Step(world,map,p);
        }
    }

    static void UpdatePlayer(World world, Sector map, Player p)
    {
        p.Idle += Step;
        if (p.Idle > .45) p.Stop();
        var input = p.Keys;
        if (input.Forward != 0 || input.Right != 0 || input.Fire || p.Tap) p.Arriving = false;
        p.Yaw = input.Yaw;
        p.Pitch = input.Pitch;
        if(p.Down){p.Tap=false;Locomotion.Tick(p,map,p.X,p.Z);return;}
        double dx = Math.Sin(p.Yaw), dz = -Math.Cos(p.Yaw);
        double throttle=Math.Sqrt(Square(input.Forward)+Square(input.Right));
        double speed=throttle==0?0:ActorActions.Stride(p.Pace,throttle,p.Sprint)/throttle;
        double x = p.X + (dx * input.Forward - dz * input.Right) * speed;
        double z = p.Z + (dz * input.Forward + dx * input.Right) * speed;
        Locomotion.Tick(p,map,x,z);

        if (world.InYard(map.Id))
        {
            p.Wave = input.Forward != 0 || input.Right != 0 ? 0 : Math.Max(0, p.Wave - Step);
            return;
        }

        if(p.Action==null)Inventory.Collect(world,map,p);

        if (p.Body==null && p.Recovery > 0 && (p.Recovery -= Step) <= 0 && p.Shield < p.MaxShield && p.Repairs > 0)
        {
            p.Repairs--;
            p.Shield = Math.Min(p.MaxShield, p.Shield + p.Kit.Repair + 4 * world.BaseLevel);
            p.Recovery = p.Shield < p.MaxShield ? 5 : 0;
            world.Notices.Add(new(p.Id, $"Защита отремонтирована. Осталось ремонтов: {p.Repairs}.", "ok"));
        }
        // The server owns the entire reload timer, including when a player reconnects.
        if (p.Ammo == 0 && p.Reload <= 0 && FieldSupply.CanUse(p)) world.StartReload(p);
        if (p.Reload > 0)
        {
            p.Reload = WeaponCycle.AdvanceReload(p.Reload);
            if (p.Reload == 0)
            {
                FieldSupply.Refill(p);
                world.RecordWeapon(p,"reloadEnd");
            }
        }
        // Preserve fractional timing during continuous input. A refill or an idle tick
        // must not give credit for time spent with an already expired timer.
        p.Cooldown = WeaponCycle.AdvanceCooldown(p.Cooldown);
        // Keep the carried model aimed at the same point before, during and after a shot.
        var eye = new Vector3((float)p.X, (float)(p.Feet+p.EyeHeight), (float)p.Z);
        float yaw = (float)p.Yaw, pitch = (float)p.Pitch;
        var forward = new Vector3(MathF.Sin(yaw)*MathF.Cos(pitch), MathF.Sin(pitch), -MathF.Cos(yaw)*MathF.Cos(pitch));
        var focus = Trace(map,eye,forward).End;
        p.AimDepth = Vector3.Dot(focus-eye,forward);
        if (!p.CarryingPartner && p.Action==null && WeaponCycle.Fire(p.Stats,p.Display[0].Kind=="rubezh",p.Tap,input.Fire,p.Cooldown,p.Reload,p.Ammo) is double next)
        {
            p.Cooldown = next;
            p.Energy -= Cost;
            Volley(world, map, p, eye, forward, focus);
            world.RecordWeapon(p,"shot");
            if (p.Ammo == 0 && FieldSupply.CanUse(p)) world.StartReload(p);
        }
        else if (p.Cooldown < 0) p.Cooldown = 0;
        p.Tap = false;
    }

    public const float Spread = .074f;

    // Sample area uniformly in the plane of the reticle, including when looking up or down.
    public static Vector2 Scatter(Random rng)
    {
        double angle = Math.Tau * rng.NextDouble();
        return new Vector2((float)Math.Cos(angle),(float)Math.Sin(angle)) * (Spread * MathF.Sqrt((float)rng.NextDouble()));
    }

    // The local view and the two third-person meshes share this transform.
    static Vector3 RigOffset(Vector3 forward,Vector3 right,RigShape shape) =>
        right * shape.Side - Vector3.Cross(right,forward) * shape.Drop + forward * shape.Depth;

    static Vector3 GameRay(Vector3 forward,Vector3 right,bool scatter)
    {
        if(!scatter)return forward;
        var offset=Scatter(Random.Shared);
        return Vector3.Normalize(forward+right*offset.X+Vector3.Cross(right,forward)*offset.Y);
    }

    public static void RivalVolley(World world,Sector map,Target t,Rival pose,IEnumerable<Player> group)
    {
        var stats=t.Appearance(map);
        float yaw=(float)(Math.PI-pose.Yaw), pitch=(float)pose.Pitch;
        var forward=new Vector3(MathF.Sin(yaw)*MathF.Cos(pitch),MathF.Sin(pitch),-MathF.Cos(yaw)*MathF.Cos(pitch));
        var right=new Vector3(MathF.Cos(yaw),0,MathF.Sin(yaw));
        var eye=new Vector3((float)t.X,(float)t.Y,(float)t.Z);
        var delta=RigOffset(forward,right,stats.Model);
        if(Wall(map,t.X,t.Y,t.Z,delta.X,delta.Y,delta.Z,1)<1)return;
        var origin=eye+delta;
        if(world.Rules!=null)
        {
            var groupShot=new Flight(null,stats,pose.Special>0,map.Time);
            for(int i=0;i<stats.Rays;i++)
            {
                var point=eye+GameRay(forward,right,stats.Model.Shotgun)*(float)pose.Depth;
                groupShot.Add(origin,Vector3.Normalize(point-origin));
            }
            map.Flights.Add(groupShot);
            return;
        }
        var scores=new Dictionary<Player,int>();
        for(int i=0;i<stats.Rays;i++)
        {
            var aim=eye+GameRay(forward,right,stats.Model.Shotgun)*(float)pose.Depth;
            var ray=Vector3.Normalize(aim-origin);
            double best=Wall(map,origin.X,origin.Y,origin.Z,ray.X,ray.Y,ray.Z,48);
            Player? hit=null;
            foreach(var p in group)
            {
                if(p.Arriving||p.Down||p.Zone!=map.Id)continue;
                double mark(double y)=>Sphere(ray.X,ray.Y,ray.Z,p.X-origin.X,p.Feet+y*p.BodyHeight/1.79-origin.Y,p.Z-origin.Z,.39);
                double dist=Math.Min(mark(1.48),Math.Min(mark(.96),mark(.43)));
                if(dist>=best)continue;
                best=dist;
                hit=p;
            }
            if(hit!=null)scores[hit]=scores.GetValueOrDefault(hit)+1;
        }
        // Opponents award half the normal paint points, rounded once per player.
        foreach(var (player,hits) in scores)
            FieldActions.Impact(world,map,player,(stats.DamageForHits(hits)+1)/2);
    }

    static void Volley(World world, Sector map, Player p, Vector3 eye, Vector3 forward, Vector3 focus)
    {
        int hitsBefore = p.Hits;
        bool special=FieldSupply.Spend(p);
        if (map.Id < 0) p.LastRangeHits = 0;
        float yaw = (float)p.Yaw;
        var right = new Vector3(MathF.Cos(yaw), 0, MathF.Sin(yaw));
        var model = p.Stats.Model;
        var delta = RigOffset(forward,right,model);
        double clearance = Wall(map,eye.X,eye.Y,eye.Z,delta.X,delta.Y,delta.Z,1);
        if (clearance < 1)
        {
            var contact = eye + delta * (float)clearance;
            p.Shots += p.Stats.Rays;
            world.Beams.Add((p.Zone, new(p.Id, contact.X, contact.Y, contact.Z, contact.X, contact.Y, contact.Z, false)));
            return;
        }
        var origin = eye + delta;
        if(world.Rules!=null)
        {
            var shot=new Flight(p,p.Stats,special,map.Time);
            for(int i=0;i<p.Stats.Rays;i++)
            {
                var ray=GameRay(forward,right,model.Shotgun);
                var point=model.Shotgun?Trace(map,eye,ray).End:focus;
                if(Vector3.Dot(point-origin,ray)>0)ray=Vector3.Normalize(point-origin);
                shot.Add(origin,ray);
                p.Shots++;
                if(p.Ammo<5)
                    world.Beams.Add((p.Zone,new(p.Id,origin.X,origin.Y,origin.Z,point.X,point.Y,point.Z,false,true)));
            }
            map.Flights.Add(shot);
            return;
        }

        // Resolve a shotgun salvo against one snapshot. A broken plate cannot let later pellets pass through.
        Dictionary<Target,int>? impacts = model.Shotgun ? new() : null;
        for (int i = 0; i < p.Stats.Rays; i++)
        {
            var direction = GameRay(forward,right,model.Shotgun);
            // The centre ray and the rendered model share one focus. Scatter only affects individual marks.
            var aim = model.Shotgun ? Trace(map,eye,direction).End : focus;
            if (Vector3.Dot(aim-origin,direction) > 0) direction = Vector3.Normalize(aim-origin);
            var (end,hit) = Trace(map,origin,direction);
            PatrolMiss(map,origin,end,hit);
            p.Shots++;
            world.Beams.Add((p.Zone, new(p.Id, origin.X, origin.Y, origin.Z, end.X, end.Y, end.Z, hit != null)));
            if (hit == null) continue;
            p.Hits++;
            if (impacts != null) impacts[hit] = impacts.GetValueOrDefault(hit) + 1;
            else ApplyHit(world,map,p,hit,p.Stats.DamageForHits(1));
        }
        if (impacts != null)
        {
            int distributed = 0;
            foreach (var (target,count) in impacts)
            {
                // Carry rounding across targets so splitting a volley cannot increase total damage.
                int damage = p.Stats.DamageForHits(distributed + count) - p.Stats.DamageForHits(distributed);
                ApplyHit(world,map,p,target,damage);
                distributed += count;
            }
        }
        if (map.Id < 0) p.LastRangeHits = p.Hits - hitsBefore;
    }

    static (Vector3 End, Target? Hit) Trace(Sector map, Vector3 start, Vector3 dir,double length=48)
    {
        double reach = Wall(map, start.X, start.Y, start.Z, dir.X, dir.Y, dir.Z, length);
        Target? hit = null;
        foreach (var t in map.Targets)
        {
            if (t.Hp <= 0) continue;
            double marker(double y,double r)=>Sphere(dir.X,dir.Y,dir.Z,t.X-start.X,t.Y-Eye+y-start.Y,t.Z-start.Z,r);
            double dist = t.Kind=="drone"?Math.Min(marker(1.50,.36),Math.Min(marker(.97,.35),marker(.42,.32))):marker(t.Y,t.Radius);
            if (dist >= reach) continue;
            reach = dist;
            hit = t;
        }
        return (start + dir * (float)reach, hit);
    }

    static void ApplyHit(World world, Sector map, Player p, Target hit, int power,int area=1,bool special=false,string? mode=null)
    {
        int before=hit.Hp;
        if(world.Rules!=null && hit.Rival!=null)NpcBody.Strike(map,hit,power,area,special);
        else hit.Hp = Math.Max(0, hit.Hp - power);
        if(hit.Rival is {Team:>0} member)member.React(map,hit,p,before-hit.Hp);
        if (hit.Hp != 0) return;
        p.Score++;
        if (map.Id < 0)
        {
            hit.Timer = 1.5;
            return;
        }
        p.Progress.Train(mode??p.Stats.Mode);
        world.Changed = true;
        if (hit.Kind=="drone" && world.Locker!=null) Salvage.Retire(world,map,hit);
        else if (hit.Kind == "drone") map.Drops.Add(new(100 + hit.Id, hit.X, hit.Z, 2));
        if (hit.Kind != map.Goal || hit.Visiting || map.Complete && map.Count>map.Required) return;
        map.Contributors.Add(p.Id);
        if (map.Complete) world.Finish(map);
        else foreach (var player in world.Players.Values.Where(m => m.Accepted.Contains(map.Id)))
            world.Notices.Add(new(player.Id, $"Контракт №{map.Id}  ·  {map.Count} из {map.Required}"));
    }

    static void UpdateTarget(World world, Sector map, Target t, IEnumerable<Player> group)
    {
        t.Timer -= Step;
        if (t.Kind == "plate")
        {
            if (t.Hp == 0 && t.Timer <= 0) t.Hp = t.MaxHp;
            if (t.Id % 2 == 1) t.X = t.HomeX + Math.Sin(map.Time * 1.5 + t.Id) * 1.15;
            return;
        }
        // "drone" is the on-disk contract id retained for older worlds.
        if (t.Kind=="drone")(t.Rival??=new Rival()).Update(world,map,t,group);
    }

    static void UpdateBolts(World world, Sector map, IEnumerable<Player> group)
    {
        for (int i = map.Bolts.Count - 1; i >= 0; i--)
        {
            var b = map.Bolts[i];
            const double dt = Step;
            if (Wall(map, b.X, b.Y, b.Z, b.Dx, b.Dy, b.Dz, dt) < dt)
            {
                map.Bolts.RemoveAt(i);
                continue;
            }
            var next = b with { X = b.X + dt * b.Dx, Y = b.Y + dt * b.Dy, Z = b.Z + dt * b.Dz };
            var victim = group.FirstOrDefault(p => !p.Arriving && !p.Down && p.Zone == map.Id &&
                Distance(p.X, p.Z, next.X, next.Z) < .53 && next.Y>p.Feet && next.Y<p.Feet+p.BodyHeight+.21);
            if (victim == null)
            {
                map.Bolts[i] = next;
                continue;
            }
            map.Bolts.RemoveAt(i);
            FieldActions.Impact(world,map,victim,16);
        }
    }
}
