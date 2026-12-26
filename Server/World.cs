using System.Text.Json.Serialization;

namespace Sdvig;

public record Controls(double Forward = 0, double Right = 0, double Yaw = 0, double Pitch = 0,
    bool Run = false, bool Fire = false, int Zone = 0, int Seq = 0, bool Drive = false, bool Brake = false)
{
    public bool Camera {get;init;}
    public double VerticalFov {get;init;}
    public double Aspect {get;init;}
    public double ViewYaw {get;init;}
    public double ViewPitch {get;init;}
}

public record OfflinePayment(int Contract,int Amount);
public record HeroPreview(int Id,string Name,int Generation,string[] Gear,bool Jacket,bool Backpack,bool Armored,bool Pouch);
public record WorldPreview(int Group,string[] Projects,int GarageLevel,HeroPreview[] Heroes);

public partial class Player
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public int Generation {get;set;}=1;
    public bool NeedsCharacter {get;set;}
    public Progress Progress { get; set; } = new();
    public Career Career {get;set;}=new();
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public Relations? Relations {get;set;}
    public Part[] Gear { get; set; } = Armory.Starter();
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public Part[]? Draft {get;set;}
    public int DraftRevision {get;set;}=1;
    [JsonIgnore] public Part[]? Demo {get;set;}
    [JsonIgnore] public Part[]? DemoPack {get;set;}
    [JsonIgnore] public Part[] Display=>Demo??Gear;
    public Part[] Pack { get; set; } = Workshop.Starter();
    public int Repairs { get; set; }
    public List<int> Accepted { get; set; } = [];
    public int RaidContracts {get;set;}
    public long RaidContractPay {get;set;}
    public List<OfflinePayment> OfflinePayments {get;set;}=[];
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public List<int>? DistrictRewards {get;set;}
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public bool ProspectorAvailable {get;set;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public HashSet<int>? PreviousAreas {get;set;}
    public int Zone { get; set; }
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)] public long PresentUntil {get;set;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)] public bool RaidDeath {get;set;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)] public int EntryFrom {get;set;}
    public int HubDesk { get; set; }
    public double X { get; set; }
    public double Y { get; set; }
    public double Z { get; set; }
    public double Yaw { get; set; }
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)] public int Stance {get;set;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)] public double Perch {get;set;}
    [JsonIgnore] public double Lift,Vertical,Landing;
    [JsonIgnore] public double Feet=>Y+Perch+Lift;
    [JsonIgnore] public double EyeHeight=>Stance switch{1=>1.13,2=>.44,_=>Physics.Eye};
    [JsonIgnore] public double BodyHeight=>Locomotion.Height(Stance);
    [JsonIgnore] public double Pace=>Speed*Locomotion.PaceFactor(Stance);
    [JsonIgnore] public bool Sprint=>Keys.Run && Stance==0 && Dragging==0 && Body?.Mobility is not <.7;
    public void Grounded(bool reset=false)
    {
        Vertical=Lift=Landing=0;
        if(reset){Stance=0;Perch=0;}
    }
    public double Pitch { get; set; }
    public double Shield { get; set; }
    public double Energy { get; set; }
    public int LoanSpecial {get;set;}
    public double Recovery { get; set; }
    public double Cooldown { get; set; }
    public double Reload { get; set; }
    public int Cargo { get; set; }
    public int Health { get; set; }=100;
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public Body? Body {get;set;}
    [JsonIgnore] public int Dragging {get;set;}
    [JsonIgnore] public bool OnShoulders {get;set;}
    [JsonIgnore] public bool CarryingPartner=>Dragging!=0 && OnShoulders;
    public int Kits { get; set; }=1;
    public bool Parcel { get; set; }
    public Batch? Making {get;set;}
    public int DriverJob {get;set;}
    public int BagRevision { get; set; }
    public int PackWidth { get; set; } = 5;
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public Find? BagItem {get;set;}
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public Backpack? Grid {get;set;}
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public Find? Trophy {get;set;}
    // Trophy and Gear always describe what is in the player's hands. The two
    // numbered positions stay fixed when the active one changes.
    public int ActiveSlot {get;set;}=1;
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public Find? Standby {get;set;}
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public bool StandbyLoan {get;set;}
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public int LoanRounds {get;set;}
    [JsonIgnore] public bool CarriesLoan=>Trophy==null || StandbyLoan;
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public Find? Pouch {get;set;}
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public Find? VestItem {get;set;}
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public Find? Helmet {get;set;}
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public Part[]? PersonalKit {get;set;}
    public List<Find> Stash {get;set;}=[];
    public List<Find> Prepared {get;set;}=[];
    public int BroughtBack {get;set;}
    public double DownTime { get; set; }
    public double TripTime { get; set; }
    public bool AirChecked {get;set;}
    public int Rescues { get; set; }
    public TripResult? LastTrip { get; set; }
    [JsonIgnore] public Work? Action { get; set; }
    [JsonIgnore] public double LastFullHint { get; set; }=-10;
    [JsonIgnore] public int Slots => Grid is {} b ? b.Width*b.Height:6+(Kit.Haul>0?1:0);
    [JsonIgnore] public int Used => Grid?.Used??((Cargo+7)/8+Kits+(Parcel?2:0));
    [JsonIgnore] public int RoomForCargo => Grid?.Remaining("metal")??Math.Max(0,(Slots-Kits-(Parcel?2:0))*8-Cargo);
    [JsonIgnore] public bool ParcelFits => !Parcel && (Grid?.Remaining("parcel")>0 || Grid==null && Used+2<=Slots);
    [JsonIgnore] public bool Down => DownTime>0;
    public string Sample { get; set; } = "";
    public long Delivered { get; set; }
    public long Wallet { get; set; }
    public int Score { get; set; }
    public int Hits { get; set; }
    public int Shots { get; set; }
    public bool Arriving { get; set; }
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)] public bool ConfirmExit {get;set;}

    [JsonIgnore] public Controls Keys { get; set; } = new();
    [JsonIgnore] public bool Tap { get; set; }
    [JsonIgnore] public double Idle { get; set; }
    [JsonIgnore] public double Wave { get; set; }
    [JsonIgnore] public int Vest { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public YardOutfit? Outfit { get; set; }
    [JsonIgnore] public float AimDepth { get; set; }
    [JsonIgnore] public int? LastRangeHits { get; set; }
    [JsonIgnore] public Specs Stats { get; set; } = Armory.Describe(Armory.Starter());
    [JsonIgnore] public KitStats Kit { get; set; } = Workshop.Describe(Workshop.Starter());
    [JsonIgnore] public int MaxRepairs => Kit.Repairs + (Progress.Perk == "return" ? 1 : 0);
    // Keep the stored resource scale so an interrupted expedition from 0.1 can resume.
    [JsonIgnore] public bool Campaign { get; set; }
    [JsonIgnore] public bool Native { get; set; }
    [JsonIgnore] public int SearchBox { get; set; }
    [JsonIgnore] public bool AutoSearch { get; set; }
    [JsonIgnore] public int MaxAmmo => Stats.Magazine + (Campaign?0:Progress.Rank("reserve"));
    [JsonIgnore] public int ProtectedCargo => Kit.Saved + (Progress.Perk=="insurance"?4:0) + (Campaign?Progress.Rank("reserve"):0);
    [JsonIgnore] public int MaxEnergy => MaxAmmo * Simulation.Cost;
    [JsonIgnore] public int Ammo => Math.Clamp((int)(Energy / Simulation.Cost), 0, MaxAmmo);
    [JsonIgnore] public double ReloadTime => Stats.ReloadTime*(Body?.Hands==true?1.18:1) /
        (1 + Progress.Rank("flow") * .04 + Math.Min(5, Progress.Practice(Stats.Mode) / 5) * .03);
    [JsonIgnore] public int MaxShield => Body==null?Stats.Armor + Kit.Armor + Progress.Rank("shield") * 5 + Wardrobe.Protection(this):Wardrobe.Protection(this);
    [JsonIgnore] public double Speed => ActorActions.WalkSpeed * (1 + Progress.Rank("speed") * .03 + Kit.Mobility * .01 + (Campaign?(5-PackWidth)*.03:0))
        * (Grid==null?1:1-CarryLoad.Of(this).Penalty*.01)
        * (Zone>0?(Body?.Mobility??1)*Wardrobe.Pace(this)*(CarryingPartner?.68:Dragging>0?.52:1):1);

    public void Stop()
    {
        Keys = new(Yaw: Yaw, Pitch: Pitch, Zone: Zone);
        Tap = false;
        Idle = 0;
    }

    public void Input(Controls input)
    {
        if (Zone == 0 || Zone != input.Zone || !double.IsFinite(input.Forward + input.Right + input.Yaw + input.Pitch)) return;
        Tap |= input.Fire && !Keys.Fire;
        Keys = input with
        {
            Forward = Math.Clamp(input.Forward, -1, 1), Right = Math.Clamp(input.Right, -1, 1),
            Yaw = input.Yaw % Math.Tau, Pitch = Math.Clamp(input.Pitch, -1.32, 1.32)
        };
        Idle = 0;
    }
}

public record Notice(int To, string Message, string Tone = "info");

public class World
{
    internal PatrolTrace? PatrolTrace {get;set;}
    public event Action<string,string,string,int,int>? WeaponEvent;
    internal event Action<Player,string>? SettlementWeaponEvent;
    internal void RecordWeapon(Player p,string kind)
    {
        WeaponEvent?.Invoke("player",kind,p.Display[0].Kind,p.Ammo,FieldSupply.Available(p));
        SettlementWeaponEvent?.Invoke(p,kind);
    }
    internal void RecordWeapon(Target t,Sector map,string kind,int reserve)=>
        WeaponEvent?.Invoke("npc",kind,(t.Outfit??map.RivalGear)[0].Kind,t.Rival!.Ammo,reserve);

    internal void StartReload(Player p)
    {
        p.Reload=p.ReloadTime;
        RecordWeapon(p,"reloadStart");
    }

    public const int CurrentVersion = 20;
    public int Version { get; set; } = CurrentVersion;
    public ExpeditionRules? Rules {get;set;}
    // Existing timers, backups and production use elapsed ticks. Only the calendar
    // follows the adjustable day length, without jumping when the owner edits it.
    public double CalendarMinutes {get;set;}
    [JsonIgnore] public double ClockMinutes=>Rules is {Mode:>=0}?CalendarMinutes:ShiftTicks/(double)ShiftCycle.Frequency;
    public List<RuleChange> RuleHistory {get;set;}=[];
    // The preview is derived from the same world as the SQLite payload. It is
    // never consumed as authoritative state when deserializing a save.
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public WorldPreview? Preview=>Rules==null?null:new(Players.Count,Locker?.Projects.ToArray()??[],
        Locker?.Garage.Level??0,Players.Values.Select(p=>new HeroPreview(p.Id,p.Name,p.Generation,
            p.Gear.Select(g=>g.Kind).ToArray(),p.Outfit?.Jacket??true,true,p.VestItem!=null || p.Body!=null,
            p.Pouch!=null)).ToArray());
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public string? SettlementLayoutHash {get;set;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public string? SettlementScenario {get;set;}
    internal SettlementCampaign? SettlementTrial {get;set;}
    public Guid WorldId { get; set; } = Guid.NewGuid();
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public YardRound? Yard { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public YardRound? Home { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public Locker? Locker {get;set;}
    public AtlasCampaign Atlas06 {get;set;}=new();
    public ShiftDuty Duty {get;set;}=new();
    [JsonIgnore] public YardRound? Courtyard => Yard ?? Home;
    [JsonIgnore] public int YardId => Yard != null ? Yard17.Id : Yard17.HomeId;
    public bool InYard(int zone) => Courtyard != null && zone == YardId;
    public Dictionary<string, Player> Players { get; set; } = [];
    public Dictionary<int, Sector> Maps { get; set; } = [];
    public List<Blueprint> Library { get; set; } = [];
    public Part[] Bench { get; set; } = Workshop.Starter();
    public int Revision { get; set; } = 1;
    public Part[] Rack { get; set; } = Armory.Starter();
    public int RackRevision { get; set; } = 1;
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public long ShiftTicks {get;set;}
    public HashSet<int> Routes {get;set;}=[1];
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public DistrictJob[]? Jobs {get;set;}
    public int NextMap { get; set; } = 1;
    public int NextPlan { get; set; } = 1;
    // The cash desk and lifetime delivery earnings are stored in whole rubles.
    public long Balance { get; set; }
    [JsonInclude, JsonPropertyName("alloy"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    internal int? LegacyAlloy { get; set; }
    public int BaseLevel { get; set; }
    public HashSet<string> Research { get; set; } = [];
    public Dictionary<string,OperationReceipt> Operations {get;set;} = [];
    public List<string> Log { get; set; } = [];

    [JsonIgnore] public int UpgradeCost => (15 + BaseLevel * 10) * Rubles.Unit;
    [JsonIgnore] public List<Notice> Notices { get; } = [];
    [JsonIgnore] public List<(int Zone, Beam Beam)> Beams { get; } = [];
    [JsonIgnore] public HashSet<int> Online { get; } = [];
    [JsonIgnore] public HashSet<int> LineUpdates { get; } = [];
    [JsonIgnore] public bool Changed { get; set; }
    [JsonIgnore] internal bool CommitAfterTick { get; set; }

    public static World New()
    {
        var world = new World();
        world.Maps.Add(-1, Sector.Range());
        world.CreateMission("relay");
        world.CreateMission("drone");
        world.CreateMission("sorting");
        return world;
    }

    internal void CreateMission(string goal)
    {
        int id = NextMap++;
        var sector=Sector.Generate(id, goal, Random.Shared.Next(10000, 1000000));
        if(Home!=null)Salvage.PrepareSite(sector,Rules==null);
        Maps.Add(id,sector);
    }

    public Player Connect(string token, bool startInYard = false)
    {
        if (!Players.TryGetValue(token, out var p))
        {
            int id = Players.Count + 1;
            p = new Player { Name = $"Механик {id:00}", Id = id };
            if(Rules!=null){p.Gear=LoadoutDraft.Free();p.Draft=Rack.ToArray();p.PackWidth=FieldPacks.Basic;}
            if(Rules!=null && Home!=null)p.Wallet=150000;
            Players.Add(token, p);
        }
        if(Rules!=null && Maps.TryGetValue(p.Zone,out var district) && district.Region!=0 && !Online.Contains(p.Id))
            RaidSites.Resume(this,p,district);
        if(Rules!=null && Locker!=null)
        {
            p.IssueClothes(Locker);
            if(p.Grid!=null)p.Grid.Reserves=p.Reserves;
        }
        p.PresentUntil=0;
        Online.Add(p.Id);
        p.Native=startInYard;
        if(Rules!=null){p.Body??=Body.Fresh(p);p.Relations??=new();UnifiedTrade.Restore(this,p);}
        p.SearchBox=0;p.AutoSearch=false;
        p.Campaign=Home!=null;
        if(p.Campaign)Sdvig.Routes.CheckTrust(this,p);
        p.Stats=Armory.Describe(p.Gear,p.Campaign);
        p.Kit = Workshop.Describe(p.Pack);
        if(p.Campaign){p.Energy=Math.Min(p.Energy,p.MaxEnergy);p.Shield=Math.Min(p.Shield,p.MaxShield);}
        if (Yard != null || Home != null && (p.Zone == Yard17.HomeId || startInYard && p.Zone == 0))
            JoinYard(p);
        p.Stop();
        Changed = true;
        return p;
    }

    public void JoinYard(Player p)
    {
        p.Outfit ??= new YardOutfit { Foreman = p.Id%2 == 0 };
        if (p.Zone == 0)
        {
            var map=Maps[YardId];
            var (x,z,turn)=(p.X,p.Z,p.Yaw);
            bool returnHere=Home!=null && p.HubDesk>0 && p.HubDesk==HubStop.Near(map.Seed==Yard17.West,x-map.StartX,0,map.StartZ-z)
                && Physics.Stand(map,x,z,0,out double floor) && Math.Abs(floor)<.01;
            Enter(p,map);
            if(returnHere){p.X=x;p.Z=z;p.Yaw=turn;p.Stop();}
        }
        if (Rules==null && Courtyard!.Order is { Complete:false } order) p.Outfit.JoinedOrder = order.number;
        var occupied = Players.Values.Where(q => q != p && q.Zone == YardId && Online.Contains(q.Id)).Select(q => q.Vest).ToHashSet();
        p.Vest = Enumerable.Range(0,4).Select(n => (p.Id - 1 + n) % 4 + 1).First(v => !occupied.Contains(v));
        Changed = true;
    }

    internal void LeaveScene(Player p)
    {
        if(!Maps.TryGetValue(p.Zone,out var scene) || scene.Flights.Count==0)return;
        if(Players.Values.Any(q=>q!=p && q.Zone==scene.Id && Online.Contains(q.Id)))
            scene.Flights.RemoveAll(f=>f.Owner==p);
        else scene.Flights.Clear();
    }

    public void Disconnect(Player p,bool voluntary=false)
    {
        if(!Online.Contains(p.Id))return;
        p.Atlas06.Preview=null;
        UI05Coop.Reset(this,p);
        if(Rules!=null && Maps.TryGetValue(p.Zone,out var district) && district.Region!=0)
        {
            if(p.Body?.State==Body.Final)Return(p,false,true);
            else p.PresentUntil=voluntary?0:ShiftTicks+120*30;
        }
        LeaveScene(p);
        if(Rules!=null && p.Zone==-1)Return(p,false);
        Online.Remove(p.Id);
        p.Dragging=0;
        p.Grounded();
        Salvage.CloseSearch(p);
        p.SearchBox=0;
        p.Wave = 0;
        p.Action=null;
        p.Stop();
        Changed = true;
    }

    public void Report(string message)
    {
        Log.Insert(0, message);
        if (Log.Count > 8) Log.RemoveAt(Log.Count - 1);
        Changed = true;
    }

    internal static readonly (double X,double Z)[] RaidArrivalOffsets=[(0,0),(1.25,1.15),(-1.25,1.15),(0,-1.35)];

    public void Enter(Player p, Sector sector)
    {
        if(Rules!=null && sector.Region!=0 && p.Zone<=0)UI05Coop.Reset(this,p);
        // Change kits only between outings. A late join or reconnect must not
        // change the model or refill anyone's magazine in an ongoing game.
        if(sector.Id>0 && Home==null && !Players.Values.Any(q=>q.Zone==sector.Id))
            sector.EquipRivals(p.Gear);
        p.SearchBox=0;
        p.HubDesk=0;
        p.EntryFrom=0;
        p.Zone = sector.Id;
        p.ConfirmExit=false;
        p.Grounded(true);
        // Keep the first arrival centred. Other players can enter the same sector independently.
        (p.X,p.Z)=RaidSites.Arrival(this,p,sector,sector.StartX,sector.StartZ,RaidArrivalOffsets);
        p.Dragging=0;
        if(p.Body==null)p.Health=100;
        else if(sector.Id>0)p.Body.Begin();
        p.Kits=sector.Id<=0?0:Locker?.Projects.Contains("clinic")==true?2:1;
        p.DownTime=p.TripTime=0;
        p.RaidContracts=0;p.RaidContractPay=0;
        p.AirChecked=false;
        p.Action=null; p.Parcel=false; p.BagRevision++; p.Rescues=0; p.LastFullHint=-10;
        p.Y = sector.District?.Height(p.X,p.Z) ?? 0;
        p.Yaw = sector.Id > 0 && !Physics.Clear(sector, sector.StartX, sector.StartZ - 5) ? Math.PI/2 : 0;
        p.Pitch = p.Cooldown = p.Recovery = p.Reload = 0;
        p.Shield = p.MaxShield;
        p.Repairs = p.MaxRepairs;
        p.Energy = p.MaxEnergy;
        p.Score = p.Shots = p.Hits = p.Cargo = 0;
        p.LastRangeHits = null;
        p.Sample = "";
        if(Locker!=null && sector.Id>0)Salvage.Enter(this,sector,p);
        p.Arriving = true;
        p.Stop();
        Changed = true;
    }

    public void Equip(Player p, bool modern = false)
    {
        if(Rules!=null && modern)throw new InvalidOperationException("Use a confirmed quote.");
        if(Locker!=null)p.BagRevision++; // Refresh the equipped weight on the base screen.
        if (modern)
        {
            if(p.Trophy!=null)Salvage.Unwear(p,false,p.Stash);
            p.Gear = Rack.ToArray();
            p.Stats=Armory.Describe(p.Gear,Home!=null);
        }
        else
        {
            p.Pack = Bench.ToArray();
            p.Kit = Workshop.Describe(p.Pack);
        }
    }

    public void Replace(bool modern, Part[] parts)
    {
        if (modern) { Rack = parts; RackRevision++; }
        else { Bench = parts; Revision++; }
        Changed = true;
    }

    void DeliverScrap(Player p,int amount)
    {
        if(Locker==null)
        {
            long payment=Rubles.Scrap(amount);
            Balance+=payment;p.Delivered+=payment;
            Report($"{p.Name} доставил металлолом · {Rubles.Gain(payment)}");
            return;
        }
        for(int left=amount;left>0;left-=Goods.ByKey["metal"].Cap)
            Locker.Store(Locker.Create("metal",Math.Min(left,Goods.ByKey["metal"].Cap)));
        Locker.Revision++;
        Report($"{p.Name} доставил на склад металлолом ×{amount}.");
        Notices.Add(new(p.Id,$"На складе · металлолом ×{amount}","ok"));
    }

    public void Return(Player p, bool extract, bool down = false)
    {
        LeaveScene(p);
        int zone = p.Zone;
        if (zone == 0) return;
        int cargo=p.Cargo,amount=0,saved=0,parcel=0;
        string sample=p.Sample;
        if (p.Sample != "")
        {
            if (extract && Research.Add(p.Sample))
            {
                var name = Workshop.Catalog.First(m => m.Key == p.Sample).Name;
                Report($"{p.Name} доставил комплект «{name}» для всей смены.");
                foreach (int id in Online) Notices.Add(new(id, $"Доступны комплект «{name}» и новый вариант в оружейной.", "ok"));
            }
            else if (extract) p.Cargo += 5;
            else Notices.Add(new(p.Id, "Комплект потерян.", "bad"));
            p.Sample = "";
        }
        if (extract && p.Cargo > 0)
        {
            amount = p.Cargo + p.Progress.Rank("haul") + p.Kit.Haul
                + (p.Progress.Perk == "relay" && Maps[zone].Complete ? 2 : 0);
            DeliverScrap(p,amount);
        }
        else if (down && p.Cargo > 0 && p.ProtectedCargo>0)
        {
            saved = Math.Min(p.ProtectedCargo, p.Cargo);
            DeliverScrap(p,saved);
        }
        else if (zone > 0 && !extract)
        {
            var reason = down ? "Аварийный возврат." : "Вы на базе.";
            Notices.Add(new(p.Id, reason + (p.Cargo > 0 ? $" Потеряно металлолома ×{p.Cargo}." : ""), down ? "bad" : "info"));
        }
        if(zone>0)
        {
            var m=Maps[zone];
            if(m.Region>0)p.Relations?.BaseUsed.Clear();
            if(extract){Economy.SettleExit(this,p,m);Sdvig.Routes.ArrivedHome(this,p,m);}
            if(p.Parcel&&extract)
            {
                if(Locker?.Dispatch is {Accepted:true} dispatch)dispatch.Complete(this);
                parcel=Outing.ParcelValue;
                if(Locker==null)Balance+=parcel;else p.Wallet+=parcel;
                p.Delivered+=parcel;
                Report($"{p.Name} доставил посылку. Выплата {Rubles.Gain(parcel)}.");
                Notices.Add(new(p.Id,$"Посылка доставлена · {Rubles.Gain(parcel)}","ok"));
            }
            string exit=extract?Outing.ExitAt(p,m,Rules!=null) switch {2=>m.Outing!.Exit.Name,3=>Outing.Lift.Name,1 or 4 when Rules!=null=>Evacuation.At(m,p)!.Name,_=>m.Region>0?Sdvig.Routes.Get(m.Region).Name:"Главный вход"}:"";
            p.LastTrip=new(zone,m.Goal,extract?"delivered":down?"down":"left",exit,extract?cargo:0,
                amount-(extract?cargo:0),saved,extract?0:cargo-saved,parcel,sample,p.Rescues,(int)(p.TripTime+1e-8),m.Complete,ScrapInStorage:Locker!=null);
        }
        if(zone>0 && Locker!=null)
        {
            Locker.Early.ReturnFromRaid(this,p,Maps[zone],extract);
            Salvage.Return(this,p,extract,down);
        }
        if(zone>0 && p.LastTrip!=null)
        {
            p.LastTrip=p.LastTrip with {Contracts=p.RaidContracts,ContractPay=p.RaidContractPay};
            p.RaidContracts=0;p.RaidContractPay=0;
            CommitAfterTick=true;
        }
        if(zone==-1 && Rules!=null)LoadoutDraft.EndTrial(p);
        p.Cargo = 0;
        bool died=down && Rules!=null && Maps[zone].Region!=0 && p.Body?.State==Body.Final;
        if(Rules!=null && Maps[zone].Region!=0)
        {
            UI05Coop.Reset(this,p);
            UI06Atlas.Trip(this,p,Maps[zone],died,extract);
            p.ExpeditionHistory.Add($"{Maps[zone].Region} · {(died?"Гибель":extract?"Эвакуация":"Возврат")} · {ShiftTicks}");
        }
        if(died)p.RaidDeath=true;
        p.EntryFrom=0;
        if(zone>0 && p.Body!=null)
        {
            int bleeding=p.Body.Bleeding;
            p.Body.Back(p);
            for(int i=0;i<7;i++)
                if(p.Body.Report![i]!=p.Body.Zones[i] || bleeding==i+1)p.RecordCare(this,i,p.Body.Report[i],"back");
        }
        if(p.Body==null)p.Health=100;
        p.Dragging=0;p.Action=null;p.Kits=0;p.Parcel=false;p.DownTime=0;
        p.Zone = 0;
        p.Grounded(true);
        p.Y = 0;
        p.Stop();
        if(zone>0)
        {
            if((Maps[zone].Complete || Jobs!=null && Maps[zone].Region==0) && !Players.Values.Any(other=>other.Zone==zone))Maps.Remove(zone);
            if(Rules!=null)UI06Atlas.EndRaid(this);
            if(Rules!=null && Locker!=null)RaidSites.Finish(this,p,zone,extract);
            if(Rules!=null && Locker!=null && p.Native)p.ProspectorAvailable=true;
            if(died && Rules?.Mode==3)Successor(p);
        }
        Changed = true;
    }

    void Successor(Player p)
    {
        // Keep the live connection and the raid exclusion, reset personal ownership.
        Locker!.Early.Needs.RemoveAll(n=>n.Owner==p.Id);
        Locker.Early.Orders.RemoveAll(o=>o.Owner==p.Id);
        Locker.Early.Durability.Remove(p.Id);
        Locker.Early.Last.Remove(p.Id);
        Locker.Data05.Outputs.Remove(p.Id);
        p.Generation++;p.NeedsCharacter=true;
        p.Atlas06=new(){Left=p.Atlas06.Left,InvitedBy=p.Atlas06.InvitedBy};
        foreach(var q in Players.Values)q.Atlas06.Last.Remove(p.Id);
        p.Name=$"Механик {p.Id:00} · {p.Generation}";
        p.Progress=new();p.Career=new();p.Relations=new();p.Outfit=null;
        p.Accepted=[];p.DistrictRewards=null;p.OfflinePayments=[];p.Making=null;p.DriverJob=0;
        p.Wallet=150000;p.Delivered=0;p.Score=p.Hits=p.Shots=p.Rescues=p.Repairs=0;
        p.Gear=LoadoutDraft.Free();p.Draft=Rack.ToArray();p.DraftRevision++;
        p.Pack=Workshop.Starter();p.PackWidth=FieldPacks.Basic;p.PersonalKit=null;
        p.Stash=[];p.Prepared=[];p.BagItem=p.VestItem=p.Helmet=p.Trophy=p.Standby=p.Pouch=null;
        p.Carriers=[Locker!.Create("jacket"),Locker.Create("rig"),Locker.Create("belt")];
        p.ReceivedClothes=true;p.Reserves=[];p.SortProfile="size";
        p.Quick=new int[8];p.Studied.Clear();p.Pinned.Clear();p.TreatmentHistory.Clear();p.InjurySequence=0;
        p.ActiveSlot=1;p.StandbyLoan=false;p.LoanRounds=p.LoanSpecial=p.BroughtBack=0;
        p.Stats=Armory.Describe(p.Gear,true);p.Kit=Workshop.Describe(p.Pack);
        p.Health=100;p.Body=Body.Fresh(p);p.Energy=p.MaxEnergy;p.Shield=p.MaxShield;
        p.ProspectorAvailable=false;p.LastTrip=null;p.BagRevision++;
        Locker!.Returns.Remove(p.Id);Locker.StashLevels.Remove(p.Id);
        foreach(var job in Jobs??[])job.Contributors.Remove(p.Id);
        // Old personal returns must not become the next character's property.
        foreach(var box in Maps.Values.SelectMany(m=>m.Caches??[]))
            if(box.Items.RemoveAll(i=>i.Owner==p.Id)>0)
            {
                box.Discovered=Math.Min(box.Discovered,box.Items.Count);
                box.Revision++;
            }
        foreach(var other in Players.Values.Where(q=>q.Grid!=null))
        {
            var items=other.Grid!.Items;
            for(int i=0;i<items.Count;i++)
                if(items[i].Owner==p.Id)
                {
                    items[i]=items[i] with {Owner=0,Origin=0};
                    other.BagRevision++;
                }
        }
        Report($"Персонаж погиб. Новый персонаж — {p.Name}.");
    }

    public string? Support(Player sender, int zone)
    {
        if (zone <= 0 || !Maps.TryGetValue(zone, out var map) || map.Region!=0 || map.Complete || map.Supported)
            return "Для этого сектора резерв недоступен.";
        if (!sender.Accepted.Contains(zone)) return "Сначала примите контракт.";
        var group = Players.Values.Where(p => p.Zone == zone && Online.Contains(p.Id)).ToList();
        if (group.Count == 0) return "В секторе никого нет.";
        if (group.All(p => p.Shield >= p.MaxShield && p.Energy >= p.MaxEnergy))
            return "Броня и боезапас группы уже полны.";
        foreach (var member in group)
        {
            member.Shield = member.MaxShield;
            member.Recovery = 0;
            member.Energy = member.MaxEnergy;
            member.Reload = 0;
            Notices.Add(new(member.Id, $"{sender.Name} пополнил броню и боезапас группы.", "ok"));
        }
        map.Contributors.Add(sender.Id);
        map.Supported = true;
        Report($"{sender.Name} отправил резерв в сектор №{zone}.");
        Notices.Add(new(sender.Id, "Запасы группы восстановлены.", "ok"));
        return null;
    }

    public void Finish(Sector map)
    {
        // The active board is replenished immediately. Occupants can finish looting the old sector.
        if (Jobs!=null || !map.Complete || Maps.Values.Any(m => m.Goal == map.Goal && !m.Complete)) return;
        RewardContract(map.Id,map.Goal,map.Reward,map.Contributors,map);
        CreateMission(map.Goal);
    }

    internal void RewardContract(int id,string goal,int reward,HashSet<int> crew,Sector? field=null)
    {
        int beneficiaries = 0;
        foreach (var member in Players.Values)
        {
            if (!member.Accepted.Remove(id)) continue;
            if(field==null && member.Zone>0)member.RaidContracts++;
            member.Progress.Wins++;
            member.Progress.Points++;
            beneficiaries++;
            bool restock=Locker!=null && member.Career.Spent.Count>0;
            if(restock)member.Career.Spent.Clear();
            if(member.Relations is {} book)
            {
                if(book.Restock())restock=true;
                Locker?.Early.Dispatch(this,member);
                if(Locker?.Trade.Assign(book) is {} arrival)
                {
                    restock=true;
                    Notices.Add(new(member.Id,$"{Factions.All[arrival.Shop].Title} · поступление «{arrival.Item.Type.Name}»", "ok"));
                }
            }
            Factions.Record(this,member,"contract");
            Notices.Add(new(member.Id, $"Контракт №{id} выполнен. +1 очко навыков"+(restock?"   /   Партии пополнены":""), "ok"));
        }
        if(Locker!=null)
        {
            Locker.Revision++;
            if(Rules!=null)Locker.Trade.Contract(goal);
            Locker.Orders.Record(this,goal,1,"Смена");
        }
        Economy.PayCrew(this,crew,reward,$"Контракт №{id}",field,districtId:field==null?id:null);
        Report($"Контракт №{id} закрыт. Зачёт у {beneficiaries} чел. Награда {Rubles.Format(reward)}");
    }
}
