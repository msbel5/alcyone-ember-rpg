Shader "Ember/PaintedFigure"
{
    Properties
    {
        [MainTexture] _BaseMap ("Painted cloth", 2D) = "white" {}
        [MainColor] _BaseColor ("Figure light and tint", Color) = (1,1,1,1)
        [HideInInspector] _Cull ("Cull", Float) = 2
        [HideInInspector] _Cutoff ("Cutoff", Float) = 0.5
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Tags { "LightMode"="UniversalForwardOnly" }
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);
            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
            CBUFFER_END

            struct View
            {
                float4 position : SV_POSITION;
                float2 uv : TEXCOORD0;
                half shade : TEXCOORD1;
                half fog : TEXCOORD2;
                half face : TEXCOORD3;
            };

            View Vert(float4 positionOS : POSITION, float3 normal : NORMAL, float2 uv : TEXCOORD0, half4 detail : COLOR)
            {
                View o;
                o.position = TransformObjectToHClip(positionOS.xyz);
                o.uv = uv;
                // Only the painted face needs the finer mip. Fade to the ordinary
                // filter before small details can shimmer while walking past.
                o.face = detail.r * (1.0h - smoothstep(2.6h, 5.0h, o.position.w));
                o.fog = ComputeFogFactor(o.position.z);
                // The sprite already contains painted shadows. RuntimeFigureLight supplies
                // the same occluded sky and lamplight in both modes. Add only the relief.
                Light sun = GetMainLight();
                half diffuse = dot(TransformObjectToWorldNormal(normal), sun.direction);
                o.shade = 0.94h + 0.15h * diffuse * saturate(length(sun.color));
                return o;
            }

            half4 Frag(View i) : SV_Target
            {
                half3 paint = SAMPLE_TEXTURE2D_BIAS(_BaseMap, sampler_BaseMap, i.uv, -0.85h * i.face).rgb;
                return half4(MixFog(paint * _BaseColor.rgb * i.shade, i.fog), 1.0h);
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
        UsePass "Universal Render Pipeline/Lit/DepthNormals"
    }
}
