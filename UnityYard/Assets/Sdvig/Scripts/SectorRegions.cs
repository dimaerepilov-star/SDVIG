using System;
using UnityEngine;
using System.Collections.Generic;
using Object=UnityEngine.Object;
using static Sdvig.Yard.CampaignData;
using static Sdvig.Yard.SectorGeometry;

namespace Sdvig.Yard
{
    internal sealed partial class SectorView
    {
        const int TileSize=DistrictGrid.Step;
        const float DetailRange=141,ReleaseRange=189;
        sealed class Cell
        {
            public int x,z,width,depth;
            public Transform detail;
            public GameObject distant;
            public readonly List<Mesh> owned=new List<Mesh>();
            public readonly List<Block> blocks=new List<Block>();
            public readonly List<RectXZ> buildings=new List<RectXZ>();
            public readonly List<Hill> hills=new List<Hill>();
            public readonly List<TunnelBay> spans=new List<TunnelBay>();
            public float Distance(Vector3 p)
            {
                float dx=Mathf.Max(0,Mathf.Max(x-p.x,p.x-x-width));
                float dz=Mathf.Max(0,Mathf.Max(z+p.z,-p.z-z-depth));
                return dx*dx+dz*dz;
            }
        }
        Cell[] cells;
        int cellWidth;
        readonly List<Cell> queue=new List<Cell>();
        Vector3 observer,planned;
        int firstLoad;
        float oldFar;
        public int VisibleCells{get;private set;}
        public int DiscardedCells{get;private set;}
        public bool Loaded{get;private set;}=true;
        public float Progress=>Loaded?1f:Mathf.Clamp01(VisibleCells/(float)Math.Max(1,firstLoad));
        bool InView(Point point)=>site.region==0 || (point.Pos-observer).sqrMagnitude<DetailRange*DetailRange;

        void BuildRegion()
        {
            Loaded=false;
            oldFar=walk.view.farClipPlane;
            walk.view.farClipPlane=IsTunnel(site)?111f:Mathf.Max(oldFar,site.region==8?800f:415f);
            observer=P(site.startX,0,site.startZ);
            cellWidth=DistrictGrid.Count(site.width);
            int rows=DistrictGrid.Count(site.depth);
            cells=new Cell[cellWidth*rows];
            for(int i=0;i<cells.Length;i++)
            {
                int x=i%cellWidth*TileSize,z=i/cellWidth*TileSize;
                cells[i]=new Cell{x=x,z=z,width=DistrictGrid.Span(x,site.width),depth=DistrictGrid.Span(z,site.depth)};
            }
            Cell At(float x,float z)=>cells[DistrictGrid.Index(x,cellWidth)+DistrictGrid.Index(z,rows)*cellWidth];
            foreach(var b in site.blocks)
            {
                if(string.IsNullOrEmpty(b.prop) || b.prop=="outer" || b.prop=="header")continue;
                At(b.x,b.z).blocks.Add(b);
            }
            foreach(var b in site.district.buildings)At((b.x1+b.x2)*.5f,(b.z1+b.z2)*.5f).buildings.Add(b);
            if(IsTunnel(site))
            {
                foreach(var span in TunnelBays(site))At(span.center.x,-span.center.z).spans.Add(span);
                TunnelShell();
                return;
            }
            foreach(var cell in cells)
            {
                foreach(var h in site.district.hills)
                    if(h.x+h.rx>=cell.x && h.x-h.rx<=cell.x+cell.width && h.z+h.rz>=cell.z && h.z-h.rz<=cell.z+cell.depth)cell.hills.Add(h);
                // Only a silhouette at long distance. Trees, rooms, props and detailed ground
                // have a separate, bounded lifetime and never share meshes with this layer.
                foreach(var zone in cell.buildings)
                    g.Box(Exterior(zone.kind),(zone.x1+zone.x2)*.5f,zone.height*.49f,(zone.z1+zone.z2)*.5f,
                        zone.x2-zone.x1,zone.height,zone.z2-zone.z1);
                foreach(var b in cell.blocks)
                    if(b.prop=="tree" || b.prop=="fir")
                    {
                        g.Column("Charcoal",b.Pos,b.h*.56f,.2f,.115f,5);
                        var crown=b.Pos+Vector3.up*b.h*.35f;
                        g.Column("Green",crown,b.h*.42f,b.h*.16f,b.h*.29f,7);
                        g.Column("Green",crown+Vector3.up*b.h*.41f,b.h*.18f,b.h*.29f,b.h*.12f,7);
                    }
                cell.distant=g.Flush("Силуэты "+cell.x+" / "+cell.z);
            }
            g.Box(site.region==8?"Floor":"Verge",site.width*.5f,-.175f,site.depth*.5f,site.width+185,.26f,site.depth+185);
            if(site.region==8)g.Box("Slate",site.width*.5f,11.4f,site.depth*.5f,site.width+5,.75f,site.depth+5);
            g.Flush("Земля");
            MainRoads();
            Edges();
            ExtractionPosts();
            foreach(var gate in site.crossings)BorderPost(gate);
            g.Flush("Съезды и эвакуация");
        }

        public void Stream(Vector3 focus)
        {
            if(settlement)
            {
                observer=focus;
                settlement.Render(focus,walk.view.transform.position,host.Cycle);
            }
            if(cells==null)return;
            if(firstLoad==0 || (planned-focus).sqrMagnitude>=64f)
            {
                planned=focus;queue.Clear();
                foreach(var c in cells)
                    if(!c.detail && c.Distance(focus)<DetailRange*DetailRange)queue.Add(c);
                queue.Sort((a,b)=>b.Distance(focus).CompareTo(a.Distance(focus)));
                if(firstLoad==0)firstLoad=queue.Count;
            }
            double until=Time.realtimeSinceStartupAsDouble+(Loaded?.002:.006);
            while(queue.Count>0)
            {
                var cell=queue[queue.Count-1];queue.RemoveAt(queue.Count-1);
                LoadCell(cell);
                if(Time.realtimeSinceStartupAsDouble>=until)break;
            }
            if(queue.Count>0)return;
            Loaded=true;
            // Keep a margin behind the player. Crossing a cell edge repeatedly does not
            // destroy and re-create the same geometry each frame.
            foreach(var c in cells)
                if(c.detail && c.Distance(focus)>ReleaseRange*ReleaseRange)Release(c);
        }

        static float Rise(Cell cell,int x,int z)
        {
            foreach(var h in cell.hills)
            {
                float u=(x-h.x)/h.rx,v=(z-h.z)/h.rz,a=1-u*u-v*v;
                if(a>0)return h.rise*a*a;
            }
            return 0;
        }
        void LoadCell(Cell cell)
        {
            cell.detail=CampaignLibrary.Root(root,"Участок "+cell.x+" / "+cell.z);
            var mesh=new SectorGeometry(art,cell.detail,cell.owned,walk.lettering);
            if(IsTunnel(site))
            {
                TunnelCell(cell,mesh);
                VisibleCells++;
                return;
            }
            if(cell.hills.Count>0)
            {
                Vector3 GroundPoint(int x,int z)=>P(x,Rise(cell,x,z)-.045f,z);
                for(int x=cell.x;x<cell.x+cell.width;x++)
                for(int z=cell.z;z<cell.z+cell.depth;z++)
                {
                    var a=GroundPoint(x,z);var b=GroundPoint(x+1,z);
                    var c=GroundPoint(x,z+1);var d=GroundPoint(x+1,z+1);
                    if(Mathf.Max(Mathf.Max(a.y,b.y),Mathf.Max(c.y,d.y))<=-.045f)continue;
                    mesh.Triangle("Verge",a,b,c);mesh.Triangle("Verge",d,c,b);
                }
            }
            foreach(var b in cell.buildings)Premises(mesh,b);
            foreach(var b in cell.blocks)
            {
                if(b.prop=="kiosk")mesh.Box("Sage",b.x,1.18f,b.z,b.w,b.h,b.d);
                else if(b.prop=="pillar")mesh.Box("Footing",b.x,5.5f,b.z,b.w,11,b.d);
                else if(!Landmark(mesh,b))Prop(b,mesh,cell.detail);
            }
            Vegetation(mesh,cell);
            mesh.Flush("Проезды и здания");
            if(cell.distant)cell.distant.SetActive(false);
            VisibleCells++;
        }

        void Release(Cell c)
        {
            c.detail.gameObject.SetActive(false);
            Object.Destroy(c.detail.gameObject);c.detail=null;
            foreach(var mesh in c.owned)Object.Destroy(mesh);
            c.owned.Clear();
            if(c.distant)c.distant.SetActive(true);
            VisibleCells--;DiscardedCells++;
        }
        void DisposeCells()
        {
            if(cells==null)return;
            if(walk && walk.view)walk.view.farClipPlane=oldFar;
            foreach(var c in cells)if(c.detail)Release(c);
            cells=null;
            queue.Clear();
        }
    }
}
