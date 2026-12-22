using System;
using System.Linq;
using Sdvig.Yard;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class SettlementWalkLab
{
    [MenuItem("Sdvig/Labs/Open settlement 2.0.1")]
    public static void Open()
    {
        if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        Create(false);
    }

    internal static string Create(bool live) => Create(live,out _,out _);

    internal static string Create(bool live,out Transform landscape,out SettlementLive client)
    {
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene);
        var points = SettlementLab.Create();
        SettlementLab.Validate(points);
        Vector3 Point(string id)
        {
            var p = points.Single(v => v.id == id);
            return new Vector3(p.x, 0, -p.z);
        }
        var root = new GameObject("Рабочий посёлок 250 × 250").transform;
        landscape=root;
        client=null;
        var ground = StreetKit.Mat("Грунт", new Color(.37f,.33f,.25f), "concrete");
        var asphalt = StreetKit.Mat("Проезжая часть", Color.gray, "asphalt");
        var brick = StreetKit.Mat("Кирпич", Color.white, "brick");
        var concrete = StreetKit.Mat("Бетон", Color.gray, "concrete");
        void Box(string name, Vector3 center, Vector3 size, Material material)
        {
            StreetKit.Box(root, name, center, size, material).AddComponent<BoxCollider>().size = Vector3.one;
        }
        Box("Участок", new Vector3(125,-.5f,-125),new Vector3(250,1,250),ground);
        Box("Проезд",new Vector3(125,.025f,-125),new Vector3(8,.05f,250),asphalt);
        Box("Двор",new Vector3(96,.025f,-125),new Vector3(50,.05f,18),concrete);
        var iron = StreetKit.Mat("Крашеная сталь",new Color(.17f,.21f,.2f));
        var glass = StreetKit.Mat("Оконное стекло",new Color(.22f,.33f,.39f),smooth:.83f);
        var paint = StreetKit.Mat("Выцветшая разметка",new Color(.72f,.68f,.54f));
        void Detail(string name,Vector3 position,Vector3 size,Material material)
            => StreetKit.Box(root,name,position,size,material);
        Detail("Бетонная обочина",new Vector3(130.4f,.02f,-125),new Vector3(2.8f,.04f,250),concrete);
        Detail("Котельная",new Vector3(141,3,-23),new Vector3(12,6,9),brick);
        Detail("Дымовая труба",new Vector3(147,10,-20),new Vector3(2,20,2),brick);
        foreach (int y in new[]{15,18})
            Detail("Пояс трубы",new Vector3(147,y,-20),new Vector3(2.06f,1,2.06f),paint);
        for (int z=5; z<250; z+=12)
            Detail("Осевая полоса",new Vector3(125,.055f,-z),new Vector3(.13f,.008f,4),paint);
        var canopies = new System.Collections.Generic.List<Bounds>();
        foreach (var id in new[]{"house","shop","entry"})
        {
            var door = Point(id);
            void Wall(string name,float x,float y,float z,float w,float h,float d, Material m)
                => Box(id+" "+name,door+new Vector3(x,y,z),new Vector3(w,h,d),m);
            foreach (int side in new[]{-1,1})
            {
                Wall("фасад",side*5,2,0,8,4,.4f,brick);
                foreach (int z in new[]{3,7,11,15})
                {
                    Detail("Боковая рама",door+new Vector3(side*9.24f,2,z),new Vector3(.12f,1.55f,1.7f),paint);
                    Detail("Стекло",door+new Vector3(side*9.32f,2,z),new Vector3(.04f,1.34f,1.48f),glass);
                }
                Wall("торец",side*9,2,9,.4f,4,18,brick);
            }
            foreach (int x in new[]{-7,-3,3,7})
            {
                Detail("Рама",door+new Vector3(x,2,-.25f),new Vector3(1.7f,1.55f,.13f),paint);
                foreach (float dx in new[]{-.39f,.39f})
                    Detail("Створка",door+new Vector3(x+dx,2,-.33f),new Vector3(.7f,1.34f,.04f),glass);
            }
            var canopy = StreetKit.Box(root,"Козырёк",door+new Vector3(0,3.2f,-.8f),new Vector3(3,.13f,1.7f),iron);
            canopies.Add(canopy.GetComponent<Renderer>().bounds);
            var sign=new GameObject("Вывеска").AddComponent<TextMesh>();
            sign.transform.SetParent(root,false);
            sign.transform.position=door+new Vector3(0,3.75f,-.25f);
            sign.anchor=TextAnchor.MiddleCenter;
            sign.fontSize=64;
            sign.characterSize=.047f;
            sign.text=id=="shop" ? "ПРОДУКТЫ" : id=="entry" ? "ПОДЪЕЗД 1" : "УЛ. ЗАВОДСКАЯ  7";
            Wall("перемычка",0,3.5f,0,2,1,.4f,brick);
            Wall("задняя стена",0,2,18,18,4,.4f,brick);
            Wall("крыша",0,4.2f,9,19,.4f,19,concrete);
        }
        var sun = new GameObject("Освещение").AddComponent<Light>();
        sun.type = LightType.Directional;
        sun.shadows = LightShadows.Soft;
        sun.transform.rotation = Quaternion.Euler(48,-32,0);
        var vehicle = new GameObject("VehicleStart").transform;
        vehicle.position = Point("arrival");
        Physics.SyncTransforms();
        void Check(Vector3 a,Vector3 b,float radius,float height)
        {
            Vector3 delta=b-a;
            var lower=a+Vector3.up*(radius+.1f);
            var upper=a+Vector3.up*(height-radius+.1f);
            if (Physics.CapsuleCast(lower,upper,radius,delta.normalized,delta.magnitude))
                throw new InvalidOperationException(a+" -> "+b+" blocked");
        }
        Check(Point("arrival"),Point("yard"),.4f,1.8f);
        var approach=Point("entry")+Vector3.back*3;
        Check(Point("yard"),approach,.4f,1.8f);
        Check(approach,Point("flat"),.4f,1.8f);
        Check(Point("arrival"),Point("north"),1.25f,3);
        if (live)
        {
            // The live route ends at a physical barrier; the side block obstructs the driver's first exit.
            Box("Заграждение маршрута",new Vector3(125,.8f,-209),new Vector3(7.5f,1.5f,1),iron);
            Box("Блок у двери машины",new Vector3(122.85f,.7f,-212.7f),new Vector3(.65f,1.3f,2.6f),concrete);
        }
        var player = new GameObject("Пешеход");
        player.transform.position=Point("arrival")+Vector3.up*.1f;
        var body=player.AddComponent<CharacterController>();
        body.height=1.8f;
        body.radius=.4f;
        body.center=Vector3.up*.9f;
        var camera=new GameObject("Вид игрока").AddComponent<Camera>();
        camera.nearClipPlane=.05f;
        camera.transform.SetParent(player.transform,false);
        camera.transform.localPosition=Vector3.up*1.65f;
        var weather=root.gameObject.AddComponent<SettlementAtmosphere>();
        weather.view=camera;
        weather.sun=sun;
        weather.asphalt=asphalt;
        weather.canopies = canopies.ToArray();
        var lamps=new System.Collections.Generic.List<Light>();
        for (int z=12; z<250; z+=25)
        {
            float x=119.6f;
            Detail("Фонарный столб",new Vector3(x,3,-z),new Vector3(.18f,6,.18f),iron);
            Detail("Кронштейн",new Vector3(x+1,6,-z),new Vector3(2,.12f,.12f),iron);
            var fixture=StreetKit.Box(root,"Уличный светильник",new Vector3(x+2,5.9f,-z),new Vector3(.78f,.15f,.45f),paint);
            var lamp=new GameObject("Свет на проезжую часть").AddComponent<Light>();
            lamp.transform.position=fixture.transform.position+Vector3.down*.2f;
            lamp.transform.SetParent(root,true);
            lamp.transform.rotation=Quaternion.Euler(68,90,0);
            lamp.type=LightType.Spot;
            lamp.range=23;
            lamp.spotAngle=108;
            lamp.color=new Color(1,.79f,.51f);
            lamps.Add(lamp);
        }
        weather.lamps=lamps.ToArray();
        var walker = player.AddComponent<SettlementWalk>();
        walker.eyes = camera;
        var truck = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Sdvig/Prefabs/Truck.prefab");
        var art = (GameObject)PrefabUtility.InstantiatePrefab(truck, scene);
        art.transform.SetParent(vehicle, false);
        vehicle.gameObject.layer = LayerMask.NameToLayer("Ignore Raycast");
        var hull = vehicle.gameObject.AddComponent<BoxCollider>();
        hull.center = Vector3.up * 1.6f;
        hull.size = new Vector3(2 * SettlementDriveRoute.HalfWidth, 3, 2 * SettlementDriveRoute.HalfLength);
        if (live)
        {
            // The original display prefab is smaller than the route hull.
            // Fit its footprint so the visual bumper stops at the collision bumper.
            var renderers = art.GetComponentsInChildren<Renderer>();
            Bounds Artwork()
            {
                var bounds = renderers[0].bounds;
                foreach (var renderer in renderers) bounds.Encapsulate(renderer.bounds);
                return bounds;
            }
            var size = Artwork().size;
            art.transform.localScale = new Vector3((hull.size.x - .06f) / size.x, 2.85f / size.y,
                (hull.size.z - .06f) / size.z);
            var fitted = Artwork();
            art.transform.position += new Vector3(vehicle.position.x - fitted.center.x,
                vehicle.position.y - fitted.min.y, vehicle.position.z - fitted.center.z);
        }
        if (!live)
        {
            var drive = vehicle.gameObject.AddComponent<SettlementDrive>();
            drive.walker = walker;
            drive.start = vehicle.position;
            drive.finish = Point("north");
            drive.hull = hull;
        }
        player.transform.position += Vector3.left * (SettlementDriveRoute.HalfWidth + .8f);
        var resident=SettlementFieldman.Create();
        resident.transform.position=Point("entry")+Vector3.right*4+Vector3.back*2;
        resident.transform.rotation=Quaternion.Euler(0,180,0);
        SettlementScenery.Add(root, live ? vehicle.position.z : (float?)null);
        string layout = null;
        if (live)
        {
            var peer = UnityEngine.Object.Instantiate(resident);
            peer.name = "Settlement peer model";
            peer.SetActive(false);
            client = player.AddComponent<SettlementLive>();
            client.peerModel = peer;
            client.truck = vehicle;
            var shot = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Sdvig/Art/Resources/Range/compact-First.wav");
            if (!shot || !Resources.Load<AudioClip>("Range/Open") || !Resources.Load<AudioClip>("Range/Close"))
                throw new InvalidOperationException("Missing live Settlement weapon cues.");
            var localWeapon = SettlementWeapons.Create(camera.transform,new Vector3(.12f,-.24f,.48f),true);
            // Clone the geometry before attaching either view controller.
            var peerWeapon = SettlementWeapons.Create(peer.transform,new Vector3(.082f,1.29f,.435f),false);
            client.selfWeapon = localWeapon.gameObject.AddComponent<SettlementCombatView>();
            client.selfWeapon.firstPerson = true;
            client.selfWeapon.rig = SettlementFieldman.ViewArms(resident,camera.transform);
            client.selfWeapon.shot = shot;
            var peerCombat = peerWeapon.gameObject.AddComponent<SettlementCombatView>();
            peerCombat.rig = peer.transform;
            peerCombat.shot = shot;
            client.interior = new GameObject("Содержимое подъезда");
            client.interior.transform.position = Point("entry");
            resident.transform.SetParent(client.interior.transform, true);
            client.resident = resident;
            client.item = StreetKit.Box(client.interior.transform, "Металлолом",
                Point("flat") + Vector3.up * .32f, new Vector3(.65f,.38f,.46f), paint);
            var shade = new GameObject("Свет в подъезде").AddComponent<Light>();
            shade.transform.SetParent(client.interior.transform, false);
            shade.transform.position = Point("flat") + new Vector3(1,3.8f,-2);
            shade.type = LightType.Point;
            shade.range = 11;
            shade.intensity = 4;
            shade.color = new Color(1,.82f,.62f);
            client.interior.SetActive(false);
            walker.live = client;
            Physics.SyncTransforms();
            layout = client.Configure(points, scene.GetRootGameObjects()
                .SelectMany(g => g.GetComponentsInChildren<Collider>()).Where(c => !c.isTrigger && c != body &&
                    c != hull && !c.transform.IsChildOf(vehicle))
                .Select(c => c.bounds).Where(b => b.min.y >= -.01f && b.size.y > .1f).ToArray());
        }
        camera.gameObject.AddComponent<AudioListener>();
        if (!live)
        {
            var replay=root.gameObject.AddComponent<SettlementReplay>();
            replay.viewArms=SettlementFieldman.ViewArms(resident,camera.transform);
            replay.compactShot=AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Sdvig/Art/Resources/Range/compact-First.wav");
            replay.playerWeapon=SettlementWeapons.Create(camera.transform,new Vector3(.14f,-.15f,.50f),true);
            replay.npcWeapon=SettlementWeapons.Create(resident.transform,new Vector3(.082f,1.29f,.435f),false);
        }
        Debug.Log("PASS Settlement 2.0.1 pedestrian route and vehicle clearance");
        return layout;
    }
}






