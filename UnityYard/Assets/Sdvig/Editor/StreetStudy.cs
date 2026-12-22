using System.IO;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditor.Media;
using static StreetKit;

public static class StreetStudy
{
    static Transform root;
    static Material steel,black,dust,white,glass;
    static Color C(string value){ ColorUtility.TryParseHtmlString("#"+value,out var c); return c; }
    static GameObject B(string name,float x,float y,float z,float w,float h,float d,Material m) =>
        Box(root,name,new Vector3(x,y,z),new Vector3(w,h,d),m);
    static void Beam(Vector3 a,Vector3 b,float w,Material m)
    {
        var t=Box(root,"Балка",(a+b)*.5f,new Vector3(w,w,(b-a).magnitude),m).transform;
        t.rotation=Quaternion.LookRotation(b-a);
    }
    static void Wire(Vector3 a,Vector3 b,float sag)
    {
        var last=a;
        for(int i=1;i<=12;i++){
            float s=i/12f;
            var p=Vector3.Lerp(a,b,s)+Vector3.down*(4*sag*s*(1-s));
            Beam(last,p,.021f,black);last=p;
        }
    }

    static void Ground()
    {
        var road=Mat("Асфальт",C("b0a9a0"),"asphalt",5,.36f);
        var pavement=Mat("Тротуар",C("c7bdb0"),"concrete",2.5f,.28f);
        var stripe=Mat("Разметка",C("fff7ce"),"concrete",.85f,.18f);
        var seam=Mat("Стык",C("36302c"));
        B("Улица",-1.5f,-.1f,38,34,.2f,110,road);
        for(int side=-1;side<=1;side+=2)
        {
            float x=side>0?5.1f:-8.5f;
            B("Основание",x+side*2.7f,.057f,40,5.4f,.114f,106,seam);
            for (int i=-10;i<88;i++){
                B("Бордюр",x,.071f,i,.215f,.182f,.99f,pavement);
                for(int j=0;j<4;j++)B("Плита",x+side*(.615f+j),.129f,i,.991f,.042f,.991f,pavement);
                if (i%6==0) B("Разметка",x-side*3.35f,.001f,i,.10f,.002f,2.4f,stripe);
                if (i%12==3){
                    B("Ливнёвка",x-side*.36f,.002f,i,.42f,.004f,.8f,black);
                    for(int j=0;j<14;j++) B("Решётка",x-side*.36f,.009f,i-.37f+j*.056f,.42f,.012f,.026f,steel);
                }
            }
        }
        for(int i=0;i<15;i++)
            B("Переход",-8+i*.87f,.003f,5.6f,.41f,.005f,2.85f,stripe);
        for(int i=-1;i<=1;i+=2){
            float x=-1.85f+i*.76f;
            B("Паз рельса",x,.0025f,37,.185f,.004f,101,black);
            B("Рельс",x,.008f,37,.093f,.01f,101,steel);
        }
    }

    static void Tram()
    {
        const float x=-1.85f,z=26f;
        var ivory=Mat("Эмаль",C("ffedc1"),"concrete",2,.41f);
        var red=Mat("Киноварь",C("bf392a"),"concrete",2,.36f);
        var trim=Mat("Рама",C("c7bfa9"));
        B("Тележка",x,.52f,z,1.96f,.55f,11.9f,black);
        foreach(float dz in new[]{-4.9f,-3.3f,3.3f,4.9f}){
            var axle=GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            axle.transform.SetParent(root,false);
            axle.transform.SetPositionAndRotation(new(x,.35f,z+dz),Quaternion.Euler(0,0,90));
            axle.transform.localScale=new(.68f,.9f,.68f);
            axle.GetComponent<Renderer>().sharedMaterial=steel;
        }
        B("Кузов",x,1.26f,z,2.47f,1.13f,12.8f,red);
        B("Пояс",x,.85f,z,2.49f,.095f,12.82f,ivory);
        B("Остекление",x,2.23f,z,2.42f,1.06f,12.74f,glass);
        B("Крыша",x,2.91f,z,2.49f,.39f,12.83f,ivory);
        B("Крыша",x,3.15f,z,2.14f,.10f,12.55f,dust);
        for(int s=-1;s<=1;s+=2){
            for(int j=0;j<=10;j++)
                B("Стойка",x+s*1.22f,2.23f,z-6.28f+j*1.256f,.066f,1.1f,.113f,ivory);
            B("Пояс",x+s*1.24f,1.81f,z,.04f,.17f,12.78f,ivory);
            B("Молдинг",x+s*1.24f,1.17f,z,.026f,.046f,12.78f,trim);
            for(int j=0;j<3;j++)
            {
                float d=z-5.31f+j*5.25f;
                B("Дверь",x+s*1.25f,1.68f,d,.055f,2.13f,1.25f,ivory);
                for(int k=-1;k<=1;k+=2) B("Стекло",x+s*1.282f,1.97f,d+.293f*k,.02f,1.18f,.48f,glass);
            }
            B("Штанга",x+s*1.12f,2.25f,z-6.38f,.17f,1.13f,.095f,ivory);
            B("Фонарь",x+s*.94f,1.25f,z-6.435f,.22f,.13f,.08f,black);
            Beam(new(x+s*.43f,3.2f,z),new(x+s*.57f,4.35f,z-1.6f),.055f,steel);
            Beam(new(x+s*.57f,4.35f,z-1.6f),new(x+s*.48f,5.5f,z),.055f,steel);
        }
        B("Рама",x,2.25f,z-6.39f,.075f,1.16f,.055f,ivory);
        B("Бампер",x,.79f,z-6.45f,2.43f,.15f,.14f,steel);
        B("Номер",x,2.92f,z-6.425f,.72f,.28f,.03f,black);
        B("Дуга",x,5.50f,z,1.61f,.07f,.065f,steel);
        float front=z-6.46f;
        B("Молдинг",x,1.82f,front,2.47f,.12f,.05f,ivory);
        B("Уплотнитель",x,2.65f,front,2.16f,.049f,.045f,black);
        B("Фрамуга",x,2.47f,front,2.16f,.035f,.055f,trim);
        B("Сцепка",x,.48f,front,.33f,.21f,.54f,steel);
        var marker=Mat("Габариты",C("ff4a19"));
        marker.EnableKeyword("_EMISSION");
        marker.SetColor("_EmissionColor",new Color(2.6f,.16f,.012f));
        for(int s=-1;s<=1;s+=2){
            B("Шов",x+s*.82f,1.31f,front,.019f,.81f,.018f,steel);
            B("Лампа",x+s*1.04f,1.24f,front,.097f,.19f,.048f,marker);
            B("Габарит",x+s*.99f,2.94f,front,.14f,.062f,.044f,marker);
            Beam(new(x+s*.18f,1.86f,front),new(x+s*.68f,2.33f,front),.036f,black);
            B("Борт",x+s*1.19f,1.68f,front,.081f,1.90f,.064f,trim);
        }
        Number("17",new(x,2.917f,front-.02f),.031f);
        Number("312",new(x,1.45f,front-.02f),.025f);
    }

    static void City()
    {
        var pole=Mat("Столб",C("b5b3ac"),"concrete",1.3f);
        for(int j=0;j<6;j++)
        {
            float z=-12+j*16;
            Wire(new(-8,7.3f,z),new(5.6f,7.3f,z),.8f);
            for(int k=0;k<2;k++){
                float x=k==0?-8:5.6f;
                B("Опора",x,4.05f,z,.24f,8.1f,.24f,pole);
                B("Цоколь",x,.63f,z,.27f,1.25f,.27f,steel);
                float offset=k==0?1.9f:-1.9f;
                Beam(new(x,6.6f,z),new(x+offset,7.76f,z),.09f,steel);
                B("Светильник",x+offset,7.76f,z,1,.14f,.41f,steel);
                B("Рассеиватель",x+offset,7.673f,z,.92f,.05f,.36f,white);
                Wire(new(x,7.93f,z),new(x,7.93f,z+16),1.24f);
                Wire(new(x,7.65f,z),new(x,7.65f,z+16),1.05f);
            }
            Wire(new(-1.85f,6.54f,z),new(-1.85f,5.51f,z),0);
            Wire(new(-1.85f,5.52f,z),new(-1.85f,5.52f,z+16),.04f);
        }
        for(int i=0;i<15;i++){
            float x=-53+i*7.5f,z=82+Mathf.Abs(i-6)*2.1f;
            float h=Random.Range(9,24);
            B("Квартал",x,h*.5f,z,7.48f,h,8,pole);
            for(int k=0;k<3;k++) for(float y=2;y<h-1;y+=3)
                B("Окно",x+k*2.25f-2.25f,y,z-4.02f,1.32f,1.42f,.09f,glass);
        }
        var tree=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Sdvig/Prefabs/Tree.prefab");
        void Plant(float x,float z,float h)
        {
            var t=Object.Instantiate(tree,root);
            t.transform.position=new Vector3(x,.12f,z);
            t.transform.localScale=Vector3.one*(h/4.7f);
            t.transform.eulerAngles=new(0,Random.Range(0,360),0);
            var tint=new Color(Random.Range(1.7f,2.7f),Random.Range(.71f,1.1f),.25f);
            foreach(var r in t.GetComponentsInChildren<Renderer>()){
                var materials=r.sharedMaterials;
                for(int a=0;a<materials.Length;a++) if(materials[a] && materials[a].name=="Leaf"){
                    materials[a]=new Material(materials[a]);
                    materials[a].SetColor("_BaseColor",tint);
                }
                r.sharedMaterials=materials;
            }
        }
        foreach(float z in new[]{-1f,19,26,38,42,55,61,73})Plant(5.97f,z,Random.Range(7f,11f));
        for(int i=0;i<13;i++) Plant(-9.1f,1+i*6.4f,Random.Range(7f,14f));
        for(int i=0;i<12;i++) Plant(i*3-18,74,Random.Range(6f,12f));
    }

    // A single mesh for the entire scatter, including drifts beside both kerbs.
    static void FallenLeaves()
    {
        const int count=4200;
        Vector3[] vertices=new Vector3[count*6];
        Color[] colors=new Color[vertices.Length];
        int[] indices=new int[count*12];
        int[] fan={0,1,5,1,2,5,2,3,5,3,4,5};
        Color[] palette={C("d59835"),C("e6ad3c"),C("95471f"),C("e8c754"),C("aa6825")};
        for(int i=0;i<count;i++){
            int side=Random.value>.5f?1:-1;
            float x=Random.Range(-9.8f,7.8f);
            if(i%2==0)x=(side>0?5.1f:-8.5f)+Random.Range(-1.45f,.85f)*side;
            if(Mathf.Abs(x-5.1f)<.12f || Mathf.Abs(x+8.5f)<.12f)x-=side*.18f;
            float z=Random.Range(2,34f);
            var p=new Vector3(x,(x>5.1f||x< -8.5f?.156f:.013f)+Random.value*.006f,z);
            var d=Quaternion.Euler(0,Random.Range(0,360),0)*Vector3.forward*Random.Range(.038f,.099f);
            var r=Vector3.Cross(Vector3.up,d)*Random.Range(.36f,.84f);
            int k=i*6;
            vertices[k]=p-d;
            vertices[k+1]=p-r-d*.48f;
            vertices[k+2]=p-r*.8f+d*.37f;
            vertices[k+3]=p+d+Vector3.up*.016f;
            vertices[k+4]=p+r+d*.25f;
            vertices[k+5]=p+r*.57f-d*.44f;
            var col=palette[Random.Range(0,palette.Length)].linear;
            for(int j=0;j<6;j++)colors[k+j]=col;
            for(int j=0;j<12;j++)indices[i*12+j]=k+fan[j];
        }
        var mesh=new Mesh{vertices=vertices,triangles=indices,colors=colors};
        mesh.RecalculateNormals();
        var mat=new Material(Shader.Find("Universal Render Pipeline/Particles/Lit"));
        mat.SetFloat("_Cull",0);
        mat.SetFloat("_Smoothness",.17f);
        Place(root,"Листопад",mesh,mat);
    }

    static void Crossing()
    {
        var blue=Mat("Эмаль знака",C("1655ae"));
        float x=-8.04f,z=10.4f;
        B("Стойка знака",x,1.52f,z,.075f,2.95f,.075f,steel);
        B("Кант",x,2.69f,z,.97f,.97f,.05f,white);
        B("Знак",x,2.69f,z-.03f,.91f,.91f,.012f,blue);
        var tri=new Mesh{vertices=new[]{new Vector3(x-.397f,2.36f,z-.041f),new Vector3(x,3.05f,z-.041f),new Vector3(x+.397f,2.36f,z-.041f)},triangles=new[]{0,1,2}};
        tri.RecalculateNormals();
        Place(root,"Треугольник",tri,white);
        Vector3 P(float dx,float y)=>new(x+dx,y,z-.073f);
        Beam(P(.04f,2.78f),P(-.025f,2.61f),.058f,black);
        Beam(P(.03f,2.74f),P(.128f,2.625f),.035f,black);
        Beam(P(.04f,2.75f),P(-.09f,2.69f),.032f,black);
        Beam(P(-.02f,2.61f),P(.12f,2.47f),.042f,black);
        Beam(P(-.01f,2.63f),P(-.14f,2.46f),.042f,black);
        var head=GameObject.CreatePrimitive(PrimitiveType.Sphere);
        head.transform.SetParent(root,false);
        head.transform.position=P(.051f,2.85f);
        head.transform.localScale=Vector3.one*.092f;
        head.GetComponent<Renderer>().sharedMaterial=black;
        for(int j=-2;j<=2;j++)B("Полоса",x+j*.141f,2.41f,z-.062f,.08f,.041f,.017f,black);
        for(int i=0;i<7;i++){
            float a=8.4f+i*1.35f;
            B("Ограда",-8.28f,.61f,a,.065f,1.02f,.065f,steel);
            if(i==6)break;
            foreach(float y in new[]{.38f,1.05f})B("Перила",-8.28f,y,a+.675f,.042f,.048f,1.35f,steel);
            Beam(new(-8.28f,.38f,a),new(-8.28f,1.05f,a+1.35f),.029f,steel);
            Beam(new(-8.28f,1.05f,a),new(-8.28f,.38f,a+1.35f),.029f,steel);
        }
    }

    static void Number(string text,Vector3 position,float size)
    {
        var label=new GameObject("Надпись").AddComponent<TextMesh>();
        label.transform.SetParent(root,false);
        label.transform.position=position;
        label.font=AssetDatabase.LoadAssetAtPath<Font>("Assets/Sdvig/Art/RussoOne-Regular.ttf");
        label.GetComponent<Renderer>().sharedMaterial=label.font.material;
        label.anchor=TextAnchor.MiddleCenter;
        label.fontSize=96;
        label.characterSize=size;
        label.color=C("ffe3a2");
        label.text=text;
    }

    static void Build()
    {
        Random.InitState(1717);
        root=new GameObject("Сдвиг · улица").transform;
        steel=Mat("Сталь",C("494846"),null,1,.6f);
        black=Mat("Антрацит",C("1f2020"));
        dust=Mat("Крыша",C("858378"));
        white=Mat("Лампа",C("fdf3dd"));
        glass=Mat("Стекло",C("273540"),null,1,.86f);
        RenderSettings.skybox=AssetDatabase.LoadAssetAtPath<Material>("Assets/Sdvig/Materials/Clouds.mat");
        RenderSettings.ambientMode=AmbientMode.Trilight;
        RenderSettings.ambientSkyColor=C("b2c4dc");
        RenderSettings.ambientEquatorColor=C("888e94");
        RenderSettings.ambientGroundColor=C("756d64");
        RenderSettings.defaultReflectionMode=DefaultReflectionMode.Custom;
        RenderSettings.customReflectionTexture=AssetDatabase.LoadAssetAtPath<Cubemap>("Assets/Sdvig/Art/Surfaces/Kloofendal.hdr");
        RenderSettings.reflectionIntensity=.34f;
        RenderSettings.fog=true;
        RenderSettings.fogMode=FogMode.ExponentialSquared;
        RenderSettings.fogColor=C("b0bbca");
        RenderSettings.fogDensity=.0105f;
        var sun=new GameObject("Осеннее солнце").AddComponent<Light>();
        sun.transform.SetParent(root,false);
        sun.type=LightType.Directional;
        sun.transform.rotation=Quaternion.LookRotation(new Vector3(.69f,-.89f,-1.23f));
        sun.color=C("ffdbab");
        sun.intensity=3.45f;
        sun.shadows=LightShadows.Soft;
        sun.shadowBias=.035f;
        sun.shadowNormalBias=.21f;
        RenderSettings.sun=sun;
        Ground();
        StreetFacades.Build(root);
        City();
        Tram();
        Crossing();
        FallenLeaves();
    }

    [MenuItem("Sdvig/Street study/Preview")]
    public static void Preview()
    {
        if(!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())return;
        Render(CreateStudy());
    }

    internal static Camera CreateStudy()
    {
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
        Build();
        var cam=new GameObject("Street Camera").AddComponent<Camera>();
        cam.transform.SetPositionAndRotation(new(-3,1.63f,0),Quaternion.Euler(-4,18,0));
        cam.fieldOfView=60;
        cam.nearClipPlane=.07f;
        cam.farClipPlane=350;
        cam.clearFlags=CameraClearFlags.Skybox;
        var urp=cam.GetUniversalAdditionalCameraData();
        urp.renderPostProcessing=true;
        urp.antialiasing=AntialiasingMode.FastApproximateAntialiasing;
        var volume=new GameObject("Цвет").AddComponent<Volume>();
        volume.isGlobal=true;
        var profile=ScriptableObject.CreateInstance<VolumeProfile>();
        volume.sharedProfile=profile;
        profile.Add<Tonemapping>().mode.Override(TonemappingMode.Neutral);
        var color=profile.Add<ColorAdjustments>();
        color.contrast.Override(12);
        color.saturation.Override(7);
        return cam;
    }

    static void Render(Camera cam)
    {
        var path=Path.GetFullPath("../artifacts/Sdvig-Street");
        Directory.CreateDirectory(path);
        var wet=new Material(AssetDatabase.LoadAssetAtPath<Shader>("Assets/Sdvig/Editor/StreetWet.shader"));
        wet.SetTexture("_Stone",Texture("worn_asphalt"));
        var mirror=new RenderTexture(1440,810,24,RenderTextureFormat.DefaultHDR);
        var screen=new RenderTexture(2560,1440,24);
        var area=B("Вода",-1.7f,.0006f,37,13.4f,.001f,100,wet);
        area.GetComponent<Renderer>().shadowCastingMode=ShadowCastingMode.Off;
        var roads=new System.Collections.Generic.List<Transform>();
        foreach(Transform t in root)if(t.name=="Улица" || t.name=="Вода" || t.name=="Переход" || t.name=="Разметка")roads.Add(t);
        var frame=new Texture2D(screen.width,screen.height,TextureFormat.RGBA32,false);
        void Shot(string file,Vector3 position,float yaw,float tilt,float fov)
        {
            cam.fieldOfView=fov;
            foreach(var t in roads)t.gameObject.SetActive(false);
            cam.targetTexture=mirror;
            cam.transform.SetPositionAndRotation(new(position.x,-position.y,position.z),Quaternion.Euler(-tilt,yaw,0));
            cam.GetUniversalAdditionalCameraData().renderPostProcessing=false;
            cam.Render();
            foreach(var t in roads)t.gameObject.SetActive(true);
            wet.SetTexture("_Mirror",mirror);
            cam.transform.SetPositionAndRotation(position,Quaternion.Euler(tilt,yaw,0));
            cam.GetUniversalAdditionalCameraData().renderPostProcessing=true;
            cam.targetTexture=screen;
            cam.Render();
            var old=RenderTexture.active;
            RenderTexture.active=screen;
            frame.ReadPixels(new Rect(0,0,screen.width,screen.height),0,0);
            RenderTexture.active=old;
            cam.targetTexture=null;
            if(file==null)return;
            File.WriteAllBytes(Path.Combine(path,file+".png"),frame.EncodeToPNG());
            Debug.Log("[Street] "+file+" written "+root.childCount);
        }
        Shot("store",new(2.6f,1.65f,4.35f),37,-7,54);
        Shot("corner",new(2.35f,1.58f,1.4f),2,-6,57);
        Shot("street",new(-4.2f,1.65f,.35f),15,-5,57);
        Object.DestroyImmediate(screen);
        Object.DestroyImmediate(frame);
        if(System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"-streetMovie")<0)return;
        screen=new RenderTexture(1920,1080,24);
        frame=new Texture2D(1920,1080,TextureFormat.RGBA32,false);
        var track=new VideoTrackAttributes{width=1920,height=1080,frameRate=new MediaRational(30),
            bitRateMode=VideoBitrateMode.High,includeAlpha=false};
        using(var movie=new MediaEncoder(Path.Combine(path,"Walk.mp4"),track))
        {
            for(int i=0;i<240;i++)
            {
                float t=i/239f;
                float turn=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.16f,.98f,t));
                Shot(null,new(-4.2f+t*9.15f,1.65f,.35f+4.9f*t),15+31*turn,-5-2*turn,57);
                if(!movie.AddFrame(frame))throw new System.Exception("Street video frame "+i);
            }
        }
        Debug.Log("[Street] 240 frames encoded");
        Object.DestroyImmediate(screen);
        Object.DestroyImmediate(frame);
    }
}
