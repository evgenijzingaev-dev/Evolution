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
                half3 zone = SAMPLE_TEXTURE2D(_Ecology, sampler_Ecology, i.world.xz / _WorldSize).rgb;
                half3 water = LagoonWater(i.world.xz, LivingPlane(i.world));
                // A second, finer net of light. Cells leave it out, because it is lost behind their bodies.
                water += Caustics(i.world.xz * .83 + 40, _OceanTime * 1.3) * (.08 + .37 * zone.r) * half3(.11,.31,.31);
                return half4(OceanFog(water, i.world),1);
            }
            ENDHLSL
        }
    }
}
