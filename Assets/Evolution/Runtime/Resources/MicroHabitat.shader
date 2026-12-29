Shader "Evolution/MicroHabitat"
{
    Properties { _Resources("Resource field", 2D) = "white" {} _Ecology("Ecological zones", 2D) = "white" {} }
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
            TEXTURE2D(_Resources); SAMPLER(sampler_Resources);
            TEXTURE2D(_Ecology); SAMPLER(sampler_Ecology);
            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 world : TEXCOORD0; };
            float _Temperature, _WorldSize;
            Varyings Vert(Attributes input) {
                Varyings o; o.world = TransformObjectToWorld(input.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.world); return o;
            }
            half4 Frag(Varyings i) : SV_Target {
                float2 p = i.world.xz, flow = float2(_OceanTime * .018, _OceanTime * .011);
                half2 habitatData = SAMPLE_TEXTURE2D(_Ecology, sampler_Ecology, p / _WorldSize).rg;
                half3 food = SAMPLE_TEXTURE2D(_Resources, sampler_Resources, p / _WorldSize).rgb;
                float n = OceanNoise(p * .055 + flow), detail = OceanNoise(p * .37 - flow);
                float depth = OceanNoise(p * .023 - flow * .2);
                float light = pow(saturate(sin(p.x * .21 + sin(p.y * .19) + _OceanTime * .09)), 18);
                half3 water = lerp(half3(.063,.169,.220),half3(.278,.478,.471), n);
                water = lerp(water,half3(.063,.169,.220),depth*.3);
                water += half3(.10,.19,.14) * food.r * detail + half3(.22,.13,.07) * food.g;
                water = lerp(water, water * half3(1.25,1,.8), food.b * .4);
                water += light * half3(.07,.12,.10) + saturate(_Temperature / 50) * half3(.018,.014,.008);
                water *= .7 + .3 * habitatData.r;
                water = lerp(water, half3(.19,.12,.18), habitatData.g * .32);
                // Settled remains make the organic floor brown and grainy.
                float2 bed = LivingPlane(i.world);
                half silt = SAMPLE_TEXTURE2D(_Ecology, sampler_Ecology, bed / _WorldSize).b;
                // Each layer is turned and bent, so the square cells of the noise do not show up close.
                float2 bent = bed + float2(OceanNoise(bed * .7 + 9), OceanNoise(bed * .7 + 31)) * 1.6;
                half grains = OceanNoise(float2(dot(bent, float2(.8,.6)), dot(bent, float2(-.6,.8))) * .8) * .5
                    + OceanNoise(float2(dot(bent, float2(.5,.87)), dot(bent, float2(-.87,.5))) * 1.9) * .3
                    + OceanNoise(float2(dot(bent, float2(.26,-.97)), dot(bent, float2(.97,.26))) * 4.3) * .2;
                water = lerp(water, half3(.200,.150,.095) * (.62 + .75 * grains) + water * .28, silt * .82);
                water *= .80; // Keep the backdrop darker than the organisms.
                return half4(OceanFog(water, i.world),1);
            }
            ENDHLSL
        }
    }
}
