using Sdvig;

var path=Path.GetFullPath(args[0]);
var slot=Guid.ParseExact(args[1],"N");
var trial=new SettlementCampaign(args[2]){Scenario="ordinary"};
if(Directory.EnumerateFileSystemEntries(Path.GetDirectoryName(path)!).Any())throw new IOException("New fixture folder only");
var w=World.New();
ExpeditionRules.CheckSlot(w,path,args[1],null,"0",false);
Yard17.Attach(w,17002,true);
w.SettlementTrial=trial;
w.SettlementLayoutHash=trial.Hash;
w.Routes.Add(SettlementCampaign.Region);
w.Locker!.Garage.Level=Garage.Required(SettlementCampaign.Region);
DistrictJobs.Migrate(w);
trial.Prepare(w);
int seed=int.Parse(args[3]);
var m=RegionLayout.Build(w.NextMap++,Routes.Get(1),seed,0);
w.Maps.Add(m.Id,m);
// Only stage the initial post. No new actors, items, accounts, routes or changes after startup.
var pair=m.Targets.Take(2).ToArray();
if(pair.Length!=2 || Math.Abs(pair[0].X-pair[1].X)>3 || Math.Abs(pair[0].Z-pair[1].Z)>3)
    throw new InvalidDataException("This seed has no two-member first post.");
for(int i=0;i<2;i++)
{
    var t=pair[i];
    t.X=t.HomeX=255+i*2.6;
    t.Z=t.HomeZ=455;
    if(!Physics.Clear(m,t.X,t.Z))throw new InvalidDataException("Obstructed post");
}
var file=new WorldFile(path){SettlementTrial=trial};
file.Write(w,false);
w=file.Read(slot);
Console.WriteLine($"seed={seed} zone={m.Id} targets={pair[0].Id},{pair[1].Id} start=256,480 post=255,455+257.6,455");
if(args.Length==4)return;
var a=w.Connect("a");var b=w.Connect("b");
w.Enter(a,w.Maps[m.Id]);w.Enter(b,w.Maps[m.Id]);
for(int i=0;i<72;i++)Simulation.Tick(w);
w.Return(b,false);w.Return(a,false);
for(int i=0;i<1650;i++)Simulation.Tick(w);
var team=w.Maps[m.Id].Patrols![0];
foreach(var e in team.History!.Events)Console.WriteLine($"{e.Kind} {e.Time:f2} carrier={e.Carrier} item={e.Item} {string.Join(" ",e.Members.Select(v=>$"{v.Target}({v.X:f1},{v.Z:f1})"))}");
if(team.Outfitter?.RunResult!="delivered")throw new Exception("No delivery");
