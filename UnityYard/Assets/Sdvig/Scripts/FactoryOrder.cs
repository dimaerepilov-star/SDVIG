// Linked into the independent server and the Unity player. No Unity types in the rules.
#nullable disable
using System;
using System.Collections.Generic;
using System.Linq;
#if UNITY_5_3_OR_NEWER
using Stored = UnityEngine.SerializeField;
#else
using Stored = System.Text.Json.Serialization.JsonIncludeAttribute;
#endif

namespace Sdvig
{
    // Bit order is north, east, south, west. Both game modes use the same generator and trace.
    public static class ConveyorGrid
    {
        const int North = 1, East = 2, South = 4, West = 8, Size = 4;

        public static void Generate(Random random,int id,int[] cells,out int inlet,out int outlet)
        {
            int row = random.Next(Size);
            inlet = row;
            // Build an unbroken route first. Later lines contain more bends.
            int[] columns = {0, 1, 2, 3};
#if UNITY_5_3_OR_NEWER
            for (int i=0;i<columns.Length-1;i++)
            {
                int pick=random.Next(i,columns.Length);
                (columns[i],columns[pick])=(columns[pick],columns[i]);
            }
#else
            random.Shuffle(columns);
#endif
            for (int col = 0; col < Size; col++)
            {
                int end = row;
                if (columns[col] <= id)
                {
                    do end = random.Next(Size); while (end == row);
                }
                int step = Math.Sign(end - row);
                int enter = West;
                while (row != end)
                {
                    cells[row * Size + col] = enter | (step > 0 ? South : North);
                    row += step;
                    enter = step > 0 ? North : South;
                }
                cells[row * Size + col] = enter | East;
            }
            outlet = row;
            int[] solution = (int[])cells.Clone();
            do
            {
                for (int i = 0; i < solution.Length; i++)
                {
                    int turns = random.Next(4);
                    int ports = solution[i];
                    for (int j = 0; j < turns; j++) ports = Rotate(ports);
                    cells[i] = ports;
                }
            } while (Trace(inlet,outlet,cells).Ready || cells.Where((mask, i) => mask != solution[i]).Count() < id + 2);
        }

        public static int Rotate(int mask) => (mask << 1 & 15) | (mask >> 3);

        public static (int[] Path, bool Ready) Trace(int inlet,int outlet,int[] cells)
        {
            int col = 0, row = inlet, enter = West;
            var path = new List<int>(Size * Size);
            while (col >= 0 && col < Size && row >= 0 && row < Size)
            {
                int index = row * Size + col;
                int mask = cells[index];
                if ((mask & enter) == 0 || path.Contains(index)) break;
                path.Add(index);
                switch (mask ^ enter)
                {
                    case North: row--; enter = South; break;
                    case East: col++; enter = West; break;
                    case South: row++; enter = North; break;
                    case West: col--; enter = East; break;
                    default: return (path.ToArray(), false);
                }
            }
            return (path.ToArray(), col == Size && row == outlet);
        }

        // Each column was built as a single vertical run. Work from the inlet and give one turn hint.
        public static (int Tile,int Turns) Hint(int inlet,int[] cells)
        {
            int row=inlet;
            for(int col=0;col<4;col++)
            {
                int first=0,last=3;
                while(first<4 && cells[first*4+col]==0) first++;
                while(last>=0 && cells[last*4+col]==0) last--;
                if (row!=first && row!=last) return (-1,0);
                int end=row==first?last:first, step=end>=row?1:-1;
                for(int r=row;;r+=step)
                {
                    int tile=r*4+col, mask=cells[tile];
                    int target=(r==row?West:step==1?North:South) | (r==end?East:step==1?South:North);
                    for(int turns=1;mask!=target && turns<=3;turns++)
                    {
                        mask=Rotate(mask);
                        if(mask==target) return (tile,turns);
                    }
                    if(r==end) break;
                }
                row=end;
            }
            return (-1,0);
        }
    }

    // Metres from the player start. +Z points into the workshop. The west layout reflects X.
    public readonly struct YardStation
    {
        public readonly int Id;
        public readonly float X,Z,Width,Depth,Height;
        public readonly string Name;
        public readonly bool Sideways;
        YardStation(int id,string name,float x,float z,float w,float d,float h,bool sideways=false)
        {
            Id=id; Name=name; X=x; Z=z; Width=w; Depth=d; Height=h; Sideways=sideways;
        }

        public static YardStation At(int id,bool west)
        {
            int side=west?-1:1;
            switch(id)
            {
                case 0: return new YardStation(0,"КПП",-3.03f*side,1.56f,1.65f,.91f,1.27f);
                case 1: return new YardStation(1,"Двор",-5.95f*side,22.83f,3.8f,1.24f,1.16f);
                case 2: return new YardStation(2,"Склад",11.4f*side,25.35f,1.24f,3.8f,1.16f,true);
                case 3: return new YardStation(3,"Сборочный цех",0,40.48f,3.8f,1.24f,1.16f);
                default: throw new ArgumentOutOfRangeException(nameof(id));
            }
        }

        // A marked apron at the checkpoint admits all four arrival pads. Line switches face the aisle.
        public static int Near(bool west,double x,double y,double z)
        {
            if (Math.Abs(y)>.55 || double.IsNaN(x+y+z)) return -1;
            if (west) x=-x;
            if(x>=-3.98 && x<=1.65 && z>=-1.95 && z<=2.26) return 0;
            for(int id=1;id<=3;id++)
            {
                var station=At(id,false);
                double front=station.Sideways?x-station.X:station.Z-z;
                double lateral=station.Sideways?z-station.Z:x-station.X;
                if(front>=.55 && front<=2.58 && Math.Abs(lateral)<=2.05) return id;
            }
            return -1;
        }
    }

    [Serializable]
    public sealed class YardLine
    {
        [Stored] public int inlet, outlet, tunedBy, startedBy;
        [Stored] public int[] cells=new int[16], revisions=new int[16];
        public (int[] Path,bool Ready) Trace() => ConveyorGrid.Trace(inlet,outlet,cells);
        public int[] Path => Trace().Path;
        public bool Running => startedBy>0;
        public bool Ready => tunedBy>0;

        public bool Valid(Func<int,bool> known)
        {
            if(inlet<0 || inlet>=4 || outlet<0 || outlet>=4 || cells==null || cells.Length!=16 ||
               revisions==null || revisions.Length!=16 || !known(tunedBy) || !known(startedBy) ||
               !Array.TrueForAll(cells,m=>m==0 || m==3 || m==5 || m==6 || m==9 || m==10 || m==12) ||
               !Array.TrueForAll(revisions,r=>r>=0 && r<int.MaxValue) ||
               Ready!=Trace().Ready || Running && !Ready) return false;
            // A corrupted save must never strand a shift with an unsolvable layout.
            var solve=(int[])cells.Clone();
            for(int i=0;i<16;i++)
            {
                var hint=ConveyorGrid.Hint(inlet,solve);
                if (hint.Tile<0) break;
                for(int n=0;n<hint.Turns;n++)solve[hint.Tile]=ConveyorGrid.Rotate(solve[hint.Tile]);
            }
            var trace=ConveyorGrid.Trace(inlet,outlet,solve);
            return trace.Ready && trace.Path.Length==cells.Count(c=>c!=0);
        }
    }

    [Serializable]
    public sealed class FactoryOrder
    {
        public const int Reward=12*Rubles.Unit;
        [Stored] public int number;
        [Stored] public YardLine[] lines;
        public int Count => lines.Count(l=>l.Running);
        public bool Complete => Count==3;

        public static FactoryOrder Create(int number,Random random)
        {
            var order=new FactoryOrder { number=number,lines=new YardLine[3] };
            for(int i=0;i<3;i++)
            {
                var line=order.lines[i]=new YardLine();
                ConveyorGrid.Generate(random,i+1,line.cells,out line.inlet,out line.outlet);
            }
            return order;
        }

        public bool Valid(Func<int,bool> known) => number>0 && number<int.MaxValue && lines!=null &&
            lines.Length==3 && Array.TrueForAll(lines,line=>line!=null && line.Valid(known));

        public string Apply(int player,int station,string action,int order,int id,int tile,int rev)
        {
            if(order!=number) return "Этот заказ уже закрыт.";
            if(id<1 || id>3) return "Нет такой линии.";
            var line=lines[id-1];
            if(line.Running) return "Линия уже работает.";
            if(action=="lineStart")
            {
                if(station!=id) return "Запуск доступен только у самой линии.";
                if(!line.Ready) return "Сначала соедините вход и выход.";
                line.startedBy=player;
                return null;
            }
            if(action!="lineTurn") return "Нет такой команды.";
            if(station!=0 && station!=id) return "Подойдите к линии или к КПП.";
            if(line.Ready) return "Маршрут уже готов к запуску.";
            if(tile<0 || tile>=16 || line.cells[tile]==0) return "Здесь нет секции.";
            if(line.revisions[tile]!=rev) return "Напарник уже повернул секцию.";
            line.cells[tile]=ConveyorGrid.Rotate(line.cells[tile]);
            line.revisions[tile]=rev==int.MaxValue-1?0:rev+1;
            if(line.Trace().Ready) line.tunedBy=player;
            return null;
        }
    }
}
