#if UNITY_EDITOR || SDVIG_LAB
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace Sdvig.Yard
{
    // Server X/Z in metres. Only the Unity view flips Z.
    public static class SettlementLab
    {
        public const int Size=250, Seed=2000;
        public const string Name="Settlement-2000";
        [Serializable]
        public sealed class Point
        {
            public string id,kind,via;
            public int x,z;
            public Point(string id,string kind,int x,int z,string via="")
            {
                this.id=id;this.kind=kind;this.x=x;this.z=z;this.via=via;
            }
        }

        [Serializable]
        public sealed class Sample
        {
            public int tick;
            public float x,z;
            public string intent="";
        }

        [Serializable]
        public sealed class Run
        {
            public int seed;
            public Point[] points=Array.Empty<Point>();
            public Sample[] samples=Array.Empty<Sample>();
        }

        public static void ValidateRun(Run run)
        {
            if(run==null || run.seed!=Seed || run.samples==null || run.samples.Length<2)
                throw new InvalidDataException("Invalid lab replay");
            if(Manifest(run.points)!=Manifest(Create()))throw new InvalidDataException("District manifest mismatch");
            int tick=-1;
            foreach(var s in run.samples)
            {
                if(s==null || s.tick<=tick || !(s.x>=0 && s.x<Size && s.z>=0 && s.z<Size) ||
                   string.IsNullOrEmpty(s.intent))throw new InvalidDataException("Invalid frame after "+tick);
                tick=s.tick;
            }
        }

        public static Point[] Create()=>new[]{
            new Point("arrival","start",125,232),
            new Point("lane","street",125,185,"arrival"),
            new Point("house","door",67,185,"lane"),
            new Point("yard","street",125,125,"lane"),
            new Point("shop","door",152,125,"yard"),
            new Point("entry","door",81,125,"yard"),
            new Point("flat","loot",81,113,"entry"),
            new Point("north","exit",125,14,"yard"),
            new Point("east","exit",236,125,"shop")
        };

        public static void Validate(Point[] points)
        {
            if(points==null || points.Any(p=>p==null))throw new InvalidDataException("missing point");
            var ids=new Dictionary<string,Point>();
            foreach(var p in points)
            {
                if(string.IsNullOrWhiteSpace(p.id)||ids.ContainsKey(p.id))throw new InvalidDataException("id: "+p.id);
                if(p.via==null || (p.kind!="start" && p.kind!="street" && p.kind!="door" && p.kind!="loot" && p.kind!="exit"))
                    throw new InvalidDataException(p.id+" kind/via");
                if(p.x<0||p.x>=Size||p.z<0||p.z>=Size)throw new InvalidDataException(p.id+" x/z");
                if(points.Any(q=>q!=p && q.x==p.x && q.z==p.z))throw new InvalidDataException(p.id+" overlap");
                ids.Add(p.id,p);
            }
            foreach(var door in points.Where(p=>p.kind=="door"))
            {
                if(door.x<10 || door.x>Size-10 || door.z<19)throw new InvalidDataException(door.id+" footprint");
                if(points.Any(q=>q!=door && q.kind=="door" && Math.Abs(q.x-door.x)<19 && Math.Abs(q.z-door.z)<19))
                    throw new InvalidDataException(door.id+" footprint overlap");
            }
            if(points.Count(p=>p.kind=="start")!=1 || points.Count(p=>p.kind=="exit")<2)
                throw new InvalidDataException("start/exit count");
            var start=points.Single(p=>p.kind=="start");
            if(start.via!="")throw new InvalidDataException(start.id+" via");
            foreach(var p in points)
            {
                var node=p;
                for(int hops=0;node!=start;hops++)
                    if(hops>=points.Length || !ids.TryGetValue(node.via,out node))
                        throw new InvalidDataException(p.id+" via");
                if(p.kind=="exit" && Math.Pow(start.x-p.x,2)+Math.Pow(start.z-p.z,2)<Size*Size/4)
                    throw new InvalidDataException(p.id+" distance");
            }
        }
        public static string Manifest(Point[] points)
        {
            Validate(points);
            return string.Join("\n",points.Select(p=>$"{p.id},{p.kind},{p.x},{p.z},{p.via}"))+"\n";
        }
    }
}
#endif
