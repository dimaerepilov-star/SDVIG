#if UNITY_EDITOR || SDVIG_LAB
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;

namespace Sdvig.Yard
{
    public sealed class SettlementAtmosphere : MonoBehaviour
    {
        public Light sun;
        public Light[] lamps;
        public Material asphalt;
        public Camera view;
        public bool rain, night;
        [HideInInspector] public Bounds[] canopies;
        YardRain drops;
        Renderer[] signs;
        internal float RoofHeight(float x,float z) => drops.Shelter(x,z);
        float wet, dark;
        bool covered;

        void Start()
        {
            drops = new YardRain(transform, canopies);
            signs = GetComponentsInChildren<TextMesh>().Where(t=>t.name=="Вывеска")
                .Select(t=>t.GetComponent<Renderer>()).ToArray();
            var roofs = SettlementLab.Create().Where(p => p.kind == "door").Select(p =>
                new CampaignData.RectXZ { x1=p.x-9.5f, x2=p.x+9.5f, z1=p.z-18.5f, z2=p.z+.5f, height=4.4f }
            ).ToArray();
            drops.SetPlan(new CampaignData.Sector { width=SettlementLab.Size, depth=SettlementLab.Size,
                bays=System.Array.Empty<CampaignData.Bay>(), district=new CampaignData.District { buildings=roofs } }, false);
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            asphalt.SetFloat("_EnvironmentReflections",0);
            asphalt.EnableKeyword("_ENVIRONMENTREFLECTIONS_OFF");
            view.clearFlags = CameraClearFlags.SolidColor;
        }

        void LateUpdate()
        {
            // TextMesh uses an overlay shader. Hide the reverse side and signs behind walls.
            foreach(var sign in signs)
            {
                Vector3 eye=view.transform.position, at=sign.transform.position;
                sign.enabled=Vector3.Dot(at-eye,sign.transform.forward)>0 &&
                    !Physics.Linecast(eye,at,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
            }
            bool rainKey = Application.isFocused && Input.GetKeyDown(KeyCode.F6);
            bool nightKey = Application.isFocused && Input.GetKeyDown(KeyCode.F7);
            if (rainKey) rain = !rain;
            if (nightKey) night = !night;
            Vector3 eyePosition = view.transform.position;
            bool underRoof = eyePosition.y < RoofHeight(eyePosition.x, eyePosition.z);
            if (rainKey || nightKey || underRoof != covered)
            {
                covered = underRoof;
                Debug.Log($"Settlement weather rain={rain} night={night} covered={covered} x={eyePosition.x:F2} z={-eyePosition.z:F2}");
            }
            wet = Mathf.MoveTowards(wet, rain ? 1 : 0, Time.deltaTime / 5);
            dark = Mathf.MoveTowards(dark, night ? 1 : 0, Time.deltaTime / 5);
            var sky = Color.Lerp(Color.Lerp(new Color(.54f,.69f,.82f),new Color(.38f,.43f,.47f),wet),
                new Color(.045f,.055f,.09f), dark);
            view.backgroundColor = RenderSettings.fogColor = sky;
            RenderSettings.ambientLight = sky * .8f;
            RenderSettings.fogDensity = Mathf.Lerp(.002f,.015f,wet);
            sun.intensity = Mathf.Lerp(1.25f,.42f,wet) * (1-.94f*dark);
            asphalt.SetFloat("_Smoothness", Mathf.Lerp(.19f,.42f,wet) * (1-.24f*dark));
            asphalt.SetColor("_BaseColor",Color.gray*(1-.35f*wet));
            foreach (var lamp in lamps)
            {
                lamp.range = 17;
                lamp.spotAngle = 90;
                lamp.innerSpotAngle = 46;
                lamp.intensity = 65f * Mathf.Max(dark, wet*.25f);
            }
            drops.Draw(view.transform,wet,1-dark);
        }

        void OnDestroy() => drops?.Dispose();
    }
}
#endif

