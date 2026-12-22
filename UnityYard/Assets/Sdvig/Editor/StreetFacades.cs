using UnityEditor;
using UnityEngine;

public static class StreetFacades
{
    public static void Build(Transform parent)
    {
        Material Paint(string name, string hex, string map = null, float tile = 2, float gloss = .25f)
        {
            ColorUtility.TryParseHtmlString("#" + hex, out var color);
            return StreetKit.Mat(name, color, map, tile, gloss);
        }
        var ochre = Paint("Limewash", "FFCF91", "concrete", 5.3f);
        var red = Paint("Oxide plaster", "C36143", "concrete", 3.13f);
        var grey = Paint("Precast", "E4DFD4", "concrete", 3);
        var stone = Paint("Terrazzo", "96948A", "concrete");
        var sill = Paint("Cast trim", "E8D6B6", "concrete");
        var zinc = Paint("Zinc", "747677", null, 2, .5f);
        var iron = Paint("Rail", "393332");
        var wood = Paint("Oak", "61412B");
        var black = Paint("Reveal", "242326");
        var enamel = Paint("Enamel", "C4BCA9");
        var panes = new[] { Paint("Blue glass", "415161", null, 2, .86f),
            Paint("Smoke glass", "283139", null, 2, .74f), Paint("Lace", "89847B"),
            Paint("Sky glass", "59636D", null, 2, .84f), Paint("Blind", "676057") };
        var sheets = new[] { Paint("Duck egg", "688182"), enamel, wood, Paint("Olive", "626450"), zinc };
        var random = new System.Random(4625);
        Material Pick(Material[] items) => items[random.Next(items.Length)];
        float face = 8.8f, side = 1;
        // Depth is measured out from each wall towards the street.
        GameObject B(string name, float d, float y, float z, float depth, float height, float width, Material m)
            => StreetKit.Box(parent, name, new Vector3(face-side*d,y,z),new Vector3(depth,height,width),m);

        void Flat(float y, float z, bool balcony, bool panel)
        {
            var frame = random.Next(5) == 0 ? wood : enamel;
            B("Window reveal", .017f,y,z,.04f,1.87f,1.73f,black);
            B("Sash", .045f,y,z,.028f,1.68f,1.55f,frame);
            B("Main light", .065f,y,z-.28f,.02f,1.53f,.85f,Pick(panes));
            B("Casement", .065f,y,z+.462f,.02f,1.53f,.48f,Pick(panes));
            B("Transom", .086f,y+.43f,z,.03f,.055f,1.52f,frame);
            B("Drip sill", .105f,y-.9f,z,.31f,.078f,1.85f,panel ? zinc : sill);
            if (!panel) B("Lintel", .073f,y+.975f,z,.17f,.12f,1.94f,sill);
            if (!balcony) return;
            B("Cantilever", .54f,y-1.42f,z,1.16f,.16f,2.77f,stone);
            B("Balcony door", .105f,y-.42f,z-.39f,.08f,1.85f,.79f,frame);
            B("Door glass", .16f,y-.18f,z-.39f,.04f,1.19f,.65f,Pick(panes));
            B("Handrail", 1.055f,y-.36f,z,.074f,.075f,2.62f,iron);
            bool closed = panel && random.Next(5) != 0;
            var cladding = closed ? Pick(sheets) : iron;
            foreach (int i in new[]{-1,1})
            {
                B("Return",.54f,y-.86f,z+i*1.27f,1.04f,closed ? 1 : .055f,.05f,cladding);
                B("Return rail",.54f,y-.36f,z+i*1.27f,1.04f,.06f,.055f,iron);
                if (closed) B("End glass",.535f,y+.585f,z+i*1.27f,1.03f,1.82f,.05f,Pick(panes));
                else for(int j=1;j<=4;j++) B("Side bar",.212f*j,y-.86f,z+i*1.27f,.027f,1,.027f,iron);
            }
            if (closed)
            {
                B("Skirting",1.046f,y-.86f,z,.066f,1,2.6f,cladding);
                B("Enclosure",1.04f,y+.56f,z,.07f,1.82f,2.6f,frame);
                for(int j=0;j<4;j++) B("Light",1.09f,y+.56f,z-.96f+j*.64f,.026f,1.69f,.57f,Pick(panes));
            }
            for(int j=0;j<=16;j++) B("Baluster",1.09f,y-.86f,z-1.28f+.16f*j,.03f,1,.027f,closed ? cladding : iron);
        }

        void Pipe(float z,float top)
        {
            var obj = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            obj.name = "Rainwater leader";
            Object.DestroyImmediate(obj.GetComponent<Collider>());
            obj.transform.SetParent(parent,false);
            obj.transform.position = new Vector3(face-side*.29f,(top+.4f)/2,z);
            obj.transform.localScale = new Vector3(.174f,(top-.4f)/2,.174f);
            obj.GetComponent<Renderer>().sharedMaterial = zinc;
            for(float y=.56f;y<top;y+=2.1f)
                B("Strap",.215f,y,z,.36f,.044f,.2f,iron);
            B("Hopper",.29f,top-.12f,z,.3f,.33f,.34f,zinc);
        }

        B("Apartments",-6,10.36f,33.5f,12,12.8f,61,ochre);
        B("Ground floor",-6,2,43.5f,12,4,41,red);
        B("Plinth",.045f,.4f,43.5f,.14f,.8f,41,stone);
        B("String course",.11f,4.04f,33.5f,.3f,.18f,61,sill);
        B("Flashing",.16f,4.16f,33.5f,.37f,.052f,61,zinc);
        B("Cornice",.18f,16.56f,33.5f,.51f,.28f,61,sill);
        B("Eaves",.25f,16.8f,33.5f,.66f,.18f,61,iron);
        for(float z=3.25f;z<64;z+=.55f) B("Dentil",.125f,16.31f,z,.28f,.23f,.22f,sill);
        for(int i=0;i<19;i++)
        {
            float z=4.7f+i*3.2f;
            for(int f=0;f<4;f++) Flat(5.72f+3.1f*f,z,i%4==2,false);
            if(z>24) Flat(2.07f,z,false,false);
        }
        foreach(float z in new[]{3.35f,22.72f,35.1f,51.1f,63.6f}) Pipe(z,16.7f);

        // A continuous recessed shop, open at the entrance.
        var lamp = Paint("Warm tubes","FFE0AC");
        lamp.EnableKeyword("_EMISSION");
        lamp.SetColor("_EmissionColor",new Color(4,2.3f,.83f));
        var goods = new[]{red,wood,enamel,Paint("Honey","D7983A"),Paint("Paper","E5CB86"),sheets[3]};
        var glass=Paint("Storefront glass","607081",null,2,.92f);
        glass.SetFloat("_Surface",1);
        glass.SetFloat("_SrcBlend",(float)UnityEngine.Rendering.BlendMode.SrcAlpha);
        glass.SetFloat("_DstBlend",(float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
        glass.SetFloat("_ZWrite",0);
        glass.SetColor("_BaseColor",new Color(.37f,.44f,.5f,.135f));
        glass.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        glass.SetShaderPassEnabled("ShadowCaster",false);
        glass.renderQueue=3000;
        B("Shop return",-1.71f,1.58f,3.14f,3.28f,2.95f,.27f,red);
        B("Rear wall",-3.25f,2,13,.25f,4,20,wood);
        B("Floor",-1.38f,.17f,13,3.55f,.13f,20,stone);
        B("Ceiling",-1.58f,3.02f,13,3.4f,.16f,20,enamel);
        B("Fascia",-.98f,3.51f,13,2.17f,1.02f,20,red);
        B("Awning",.22f,3.01f,13,.63f,.088f,20,iron);
        for(int i=0;i<=6;i++)
        {
            float z=3.16f+3.28f*i;
            B("Pier",-.16f,1.6f,z,.53f,2.93f,.32f,red);
            B("Footing",-.1f,.42f,z,.51f,.58f,.39f,stone);
            if(i==6) break;
            float mid=z+1.64f;
            bool entry=i==3;
            if(!entry)
            {
                B("Window glass",-.06f,1.97f,mid,.015f,1.95f,2.94f,glass);
                B("Dado",-.13f,.54f,mid,.39f,.83f,3,red);
                B("Ledge",.044f,.97f,mid,.34f,.074f,3,sill);
                for(int row=0;row<3;row++)
                {
                    float y=1.04f+row*.425f;
                    B("Shelf",-.75f,y,mid,.45f,.045f,2.92f,wood);
                    for(int j=0;j<13;j++)
                    {
                        float h=.14f+.18f*(float)random.NextDouble();
                        if(random.Next(4)==0) continue;
                        var item=Pick(goods);
                        var depth=.095f+random.Next(8)*.01f;
                        var pos=mid-1.32f+.22f*j;
                        B("Stock",-.71f,y+h*.5f+.025f,pos,depth,h,depth,item);
                        B("Label",-.706f,y+h*.55f+.025f,pos,depth+.005f,h*.38f,depth+.006f,Pick(goods));
                    }
                }
            }
            for(int j=0;j<4;j++) B("Glazing bar",.015f,1.61f,mid-1.45f+j*.967f,.1f,2.8f,.065f,entry ? enamel : iron);
            B("Fanlight",.01f,2.49f,mid,.12f,.072f,3,iron);
            B("Strip light",-.86f,2.855f,mid,.15f,.065f,2.3f,lamp);
            var bulb = new GameObject("Shop light").AddComponent<Light>();
            bulb.transform.SetParent(parent,false);
            bulb.transform.position=new Vector3(8.99f,2.61f,mid);
            bulb.type=LightType.Point;
            bulb.range=4.1f;
            bulb.color=new Color(1,.55f,.21f);
            bulb.intensity=3.5f;
        }
        var sign = new GameObject("ПРОДУКТЫ").AddComponent<TextMesh>();
        sign.transform.SetParent(parent,false);
        sign.transform.SetPositionAndRotation(new Vector3(8.63f,3.52f,13),Quaternion.Euler(0,90,0));
        sign.font=AssetDatabase.LoadAssetAtPath<Font>("Assets/Sdvig/Art/RussoOne-Regular.ttf");
        sign.GetComponent<Renderer>().sharedMaterial=sign.font.material;
        sign.anchor=TextAnchor.MiddleCenter;
        sign.fontSize=128;
        sign.characterSize=.073f;
        sign.color=new Color(.97f,.875f,.71f);
        sign.text="П Р О Д У К Т Ы";

        face=-12.5f;
        side=-1;
        B("Tower",-6,13.8f,39.5f,12,27.6f,69,grey);
        B("Basement",.05f,.52f,39.5f,.12f,1.04f,69,stone);
        B("Parapet",.095f,27.62f,39.5f,.25f,.19f,69,zinc);
        for(int i=0;i<20;i++)
        {
            float z=6.725f+3.45f*i;
            B("Panel seam",.009f,13.8f,z-1.71f,.022f,27.6f,.047f,stone);
            for(int f=0;f<9;f++) Flat(2.22f+3*f,z,f>0 && (i%5==1 || i%5==3),true);
        }
        for(int f=1;f<=9;f++) B("Joint",.012f,.51f+3*f,39.5f,.031f,.056f,69,stone);
        foreach(float z in new[]{5.2f,22.25f,42.95f,63.65f}) Pipe(z,27.6f);
    }
}

