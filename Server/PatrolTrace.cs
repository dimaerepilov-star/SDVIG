namespace Sdvig;

// Server-local evidence for a new ordinary loopback trial.
internal sealed class PatrolTrace : IDisposable
{
    readonly StreamWriter log;
    readonly Dictionary<(int Scene,int Generation,int Actor),bool> cover=[];

    internal PatrolTrace(string path,Guid worldId)
    {
        log=new StreamWriter(new FileStream(path,FileMode.CreateNew,FileAccess.Write,FileShare.Read))
            {AutoFlush=true};
        Write(new {kind="trial",worldId,stepHz=30});
    }

    void Write(object value)=>log.WriteLine(System.Text.Encoding.UTF8.GetString(Messages.Pack(value)));

    internal void Event(Sector map,string kind,int actor,object detail) =>
        Write(new {kind,scene=map.Id,generation=map.Generation,tick=(long)Math.Round(map.Time/Simulation.Step),
            time=map.Time,actor,detail});

    internal void ObserveCover(Sector map,Target actor,IEnumerable<Player> observers)
    {
        if(actor.Rival is not {} mind)return;
        var key=(map.Id,map.Generation,actor.Id);
        bool active=mind.Mode=="cover";
        if(active==cover.GetValueOrDefault(key))return;
        if(active)cover[key]=true;
        else cover.Remove(key);
        var rays=active?observers.Where(p=>p.Zone==map.Id && !p.Down).Select(p=>
        {
            double dx=p.X-actor.X,dz=p.Z-actor.Z;
            double eye=p.Feet+p.EyeHeight,chest=p.Feet+p.EyeHeight*.8064516129;
            double body=actor.Y-Physics.Eye+1.05;
            return new {observer=p.Id,threat=p.Id==mind.Focus,
                eyeRay=Physics.Wall(map,actor.X,actor.Y,actor.Z,dx,eye-actor.Y,dz,1),
                sightRay=Physics.Wall(map,actor.X,actor.Y,actor.Z,dx,chest-actor.Y,dz,1),
                bodyRay=Physics.Wall(map,actor.X,body,actor.Z,dx,eye-body,dz,1)};
        }).ToArray():null;
        Event(map,"cover",actor.Id,new {active,mind.Team,mind.Mode,actor.X,actor.Z,rays});
    }

    public void Dispose()=>log.Dispose();
}
