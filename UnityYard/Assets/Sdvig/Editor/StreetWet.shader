Shader "Hidden/Sdvig/StreetWet"
{
 SubShader
 {
  Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent-50" "RenderType"="Transparent" }
  Pass
  {
   Blend SrcAlpha OneMinusSrcAlpha
   ZWrite Off
   HLSLPROGRAM
   #pragma vertex Vert
   #pragma fragment Frag
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
   struct V {float4 pos:SV_POSITION; float3 world:TEXCOORD0;};
   V Vert(float4 p:POSITION)
   {
    V v;
    v.world=TransformObjectToWorld(p.xyz);
    v.pos=TransformWorldToHClip(v.world);
    return v;
   }
   sampler2D _Mirror;
   sampler2D _Stone;
   float hash(float2 p){float3 q=frac(p.xyx*float3(.1031,.1030,.0973)); q+=dot(q,q.yzx+33.33);return frac((q.x+q.y)*q.z);}
   float noise(float2 p){
    float2 g=floor(p),f=frac(p); f=f*f*(3-2*f);
    return lerp(lerp(hash(g),hash(g+float2(1,0)),f.x),lerp(hash(g+float2(0,1)),hash(g+1),f.x),f.y);
   }
   half4 Frag(V v):SV_Target
   {
    float2 p=v.world.xz;
    float2 uv=GetNormalizedScreenSpaceUV(v.pos);
    uv.y=1-uv.y;
    float stone=tex2D(_Stone,p*.24).r;
    float n=noise(p*float2(.75,.35))*.52+noise(p*1.6)*.25+noise(p*6)*.15+noise(p*22)*.08;
    float wet=smoothstep(.50,.64,n+.05-stone*.32);
    float2 ripple=float2(noise(p*28)-.5,noise(p*float2(11,70))-.5);
    uv+=ripple*(.003+.015*(1-wet));
    float3 col=tex2D(_Mirror,uv).rgb;
    float fresnel=pow(1-saturate(GetWorldSpaceNormalizeViewDir(v.world).y),3);
    return half4(col*float3(.74,.82,.87),(.055+.73*wet)*(.18+.82*fresnel));
   }
   ENDHLSL
  }
 }
}
