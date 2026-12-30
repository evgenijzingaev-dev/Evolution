Shader "Evolution/MicroHabitat"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
        Pass
        {
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "OceanWater.hlsl"
            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 world : TEXCOORD0; };
            Varyings Vert(Attributes input) {
                Varyings o; o.world = TransformObjectToWorld(input.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.world); return o;
            }
            half4 Frag(Varyings i) : SV_Target {
                float2 living = LivingPlane(i.world);
                half3 water = LagoonWater(i.world.xz, living);
                water += Streaks(living) * half3(.09,.20,.23) * (1 - .55 * _Day.x);
                return half4(OceanFog(water, i.world),1);
            }
            ENDHLSL
        }
    }
}
