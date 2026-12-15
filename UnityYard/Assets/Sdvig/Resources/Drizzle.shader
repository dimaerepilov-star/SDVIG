Shader "Sdvig/Drizzle"
{
    Properties { _Tint ("Rain",Color) = (.68,.78,.85,.30) }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            ZWrite Off
            Cull Off
            Blend SrcAlpha OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            struct Input { float4 positionOS:POSITION; half2 uv:TEXCOORD0; };
            struct Result { float4 positionCS:SV_POSITION; half2 uv:TEXCOORD0; };
            CBUFFER_START(UnityPerMaterial)
            half4 _Tint;
            CBUFFER_END
            Result vert(Input v)
            {
                Result o;
                o.positionCS=TransformObjectToHClip(v.positionOS.xyz);
                o.uv=v.uv;
                return o;
            }
            half4 frag(Result i):SV_Target
            {
                half2 f=1-abs(i.uv*2-1);
                return half4(_Tint.rgb,_Tint.a*f.x*f.y);
            }
            ENDHLSL
        }
    }
}
