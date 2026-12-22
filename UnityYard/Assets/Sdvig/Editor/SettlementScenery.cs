using UnityEditor;
using UnityEngine;
using static StreetKit;

public static class SettlementScenery
{
    public static void Add(Transform root, float? vehicleAccessZ = null)
    {
        var brick = Mat("Жжёный кирпич",new Color(.78f,.63f,.50f),"brick");
        var plaster = Mat("Штукатурка",new Color(.73f,.70f,.59f),"wall");
        var cement = Mat("Сборный бетон",new Color(.64f,.64f,.60f),"concrete");
        var steel = Mat("Тёмная сталь",new Color(.16f,.18f,.18f));
        var trim = Mat("Крашеная рама",new Color(.74f,.72f,.62f));
        var pane = Mat("Стекло",new Color(.20f,.30f,.34f),smooth:.36f);
        var curtain = Mat("Занавеска",new Color(.46f,.43f,.36f));
        void Solid(Transform parent,string name,Vector3 position,Vector3 size,Material material)
            => Box(parent,name,position,size,material).AddComponent<BoxCollider>();

        // Local front faces -Z. Rotate each entrance towards its street.
        void House(float x,float z,float yaw,int floors,int bays,Material finish)
        {
            var house = new GameObject("Жилой корпус").transform;
            house.SetParent(root,false);
            house.localPosition = new Vector3(x,0,z);
            house.localRotation = Quaternion.Euler(0,yaw,0);
            float width=bays*3.2f, height=floors*3;
            Solid(house,"Корпус",new Vector3(0,height/2,0),new Vector3(width,height,10),finish);
            Box(house,"Карниз",new Vector3(0,height,0),new Vector3(width+.5f,.28f,10.5f),cement);
            for (int floor=0;floor<floors;floor++)
            for (int bay=0;bay<bays;bay++)
            {
                float u=(bay-(bays-1)*.5f)*3.2f, y=1.6f+floor*3;
                if (floor==0 && bay==bays/2)
                {
                    Box(house,"Подъезд",new Vector3(u,1.15f,-5.04f),new Vector3(1.45f,2.3f,.14f),steel);
                    Box(house,"Козырёк",new Vector3(u,2.49f,-5.55f),new Vector3(2.5f,.17f,1.25f),cement);
                    continue;
                }
                Box(house,"Переплёт",new Vector3(u,y,-5.03f),new Vector3(1.78f,1.55f,.13f),trim);
                for (int leaf=0;leaf<2;leaf++)
                    Box(house,"Створка",new Vector3(u+(leaf-.5f)*.82f,y,-5.11f),
                        new Vector3(.73f,1.37f,.05f),(floor+bay+leaf)%5==0 ? curtain : pane);
                if (floor>0 && bay%3==1)
                    Box(house,"Балкон",new Vector3(u,y-.85f,-5.5f),new Vector3(2.3f,.83f,1),cement);
            }
        }
        foreach (int z in new[]{-224,-180,-147,-91,-51,-18})
        {
            if (z!=-180) House(99,z,-90,z%2==0 ? 3 : 2,7,brick);
            House(z==-18 ? 168 : 151,z,90,z%3==0 ? 5 : 3,8,plaster);
        }
        // The boiler house occupies the east side at Z=-23.
        // Set the skyline behind both rows and leave the north gate open.
        for(int i=0;i<5;i++)
        {
            if (i!=2) House(i<2 ? 18+i*39 : 195+(i-3)*36,-6,180,3+i%3,6,cement);
            House(40,-44-i*40,-90,2+i%2,5,plaster);
            House(207,-50-i*39,90,3,6,brick);
        }

        var tree=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Sdvig/Prefabs/Tree.prefab");
        var van=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Sdvig/Prefabs/Van.prefab");
        foreach (int side in new[]{-1,1})
        {
            for(int i=0;i<15;i++)
            {
                int z=-239+i*16;
                if (Mathf.Abs(z+125)<10 || Mathf.Abs(z+185)<5) continue;
                var t=Object.Instantiate(tree,root);
                t.transform.localPosition=new Vector3(125+side*(11+i%3),0,z);
                t.transform.localScale=Vector3.one*(1.3f+.18f*(i%4));
                t.transform.localRotation=Quaternion.Euler(0,i*71,0);
                if (!t.GetComponentInChildren<Collider>())
                {
                    var trunk=t.AddComponent<CapsuleCollider>();
                    trunk.radius=.22f; trunk.height=3; trunk.center=Vector3.up*1.5f;
                }
            }
            foreach (int z in new[]{-211,-165,-78,-43})
            {
                var car=Object.Instantiate(van,root);
                car.transform.localPosition=new Vector3(125+side*7.9f,0,z);
                car.transform.localRotation=Quaternion.Euler(0,side>0 ? 180 : 0,0);
                if (!car.GetComponentInChildren<Collider>())
                {
                    var bounds=new Bounds();
                    bool first=true;
                    foreach (var renderer in car.GetComponentsInChildren<Renderer>())
                    {
                        if (first) bounds=renderer.bounds;
                        else bounds.Encapsulate(renderer.bounds);
                        first=false;
                    }
                    var hull=car.AddComponent<BoxCollider>();
                    hull.center=car.transform.InverseTransformPoint(bounds.center);
                    hull.size=bounds.size;
                }
            }
            for(int z=-245;z<=-5;z+=5)
            {
                if (Mathf.Abs(z+125)<10 || Mathf.Abs(z+185)<7 ||
                    (side == -1 && vehicleAccessZ.HasValue && Mathf.Abs(z - vehicleAccessZ.Value) <= 2.5f)) continue;
                Solid(root,"Бордюр",new Vector3(125+side*4.32f,.09f,z),new Vector3(.24f,.18f,4.96f),cement);
            }
        }
        for(int span=0;span<9;span++)
        for(int strand=0;strand<2;strand++)
        {
            Vector3 Node(int k)
            {
                float t=k/4f;
                return new Vector3(119.6f+strand*.10f,5.92f-.72f*4*t*(1-t)-strand*.18f,-12-25*(span+t));
            }
            for(int k=0;k<4;k++)
            {
                var a=Node(k); var b=Node(k+1);
                var wire=Box(root,"Кабель",(a+b)*.5f,new Vector3(.035f,.035f,(b-a).magnitude),steel);
                wire.transform.localRotation=Quaternion.LookRotation(b-a);
            }
        }
    }
}


