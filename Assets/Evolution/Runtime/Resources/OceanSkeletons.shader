Shader "Evolution/OceanSkeletons"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent" }
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "OceanWater.hlsl"
            UNITY_INSTANCING_BUFFER_START(Props)
                UNITY_DEFINE_INSTANCED_PROP(float4, _InstanceColor) // X: how much of the shell is left, Y: its seed.
            UNITY_INSTANCING_BUFFER_END(Props)
            struct Attributes { float4 positionOS : POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 positionCS : SV_POSITION; float3 positionOS : TEXCOORD0; float3 positionWS : TEXCOORD1; UNITY_VERTEX_INPUT_INSTANCE_ID };
            Varyings Vert(Attributes input) {
                Varyings o; UNITY_SETUP_INSTANCE_ID(input); UNITY_TRANSFER_INSTANCE_ID(input, o);
                o.positionOS = input.positionOS.xyz; o.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS); return o;
            }
            // Rings of round windows around the upright axis. X: cover of the lace, Y: its shade.
            float2 Lace(float3 p, float left, float seed, float pixel) {
                float height = acos(clamp(p.y, -1, 1)) * 2.8648, ring = floor(height), middle = (ring + .5) / 2.8648;
                float windows = max(3, floor(17.9999 * sin(middle) + .5));
                float turn = (atan2(p.z, p.x) / 6.2831853 + .5) * windows, tile = floor(turn);
                float2 inside = float2(turn - tile, height - ring) - .5;
                float chance = frac(sin(dot(float2(tile + seed * 31, ring), float2(127.1,311.7))) * 43758.5453);
                // Windows widen as the shell wears thin, and ragged pieces fall out near the end.
                float window = .33 + .07 * chance + .10 * (1 - left), soft = clamp(pixel * 9, .03, .5);
                float wall = smoothstep(window - soft, window + soft, length(inside));
                wall = lerp(wall, .45, smoothstep(.06, .16, pixel));
                float worn = OceanNoise(p.xz * 2.7 + p.y * 1.9 + seed * 31) * .8 + OceanNoise(p.zx * 8 - p.y * 5 + seed * 17) * .2;
                return float2(wall * (1 - smoothstep(left * 1.5 - .04, left * 1.5 + .04, worn)), .8 + .2 * chance);
            }
            // The ray meets a hollow ball twice: the far wall is seen through the windows of the near one.
            half4 Shell(float3 origin, float3 ray, float left, float seed, float pixel) {
                float along = dot(origin, ray), depth = along * along - dot(origin, origin) + 1;
                if (depth <= 0) return 0;
                float reach = sqrt(depth);
                float3 front = origin + ray * (-along - reach), back = origin + ray * (-along + reach);
                float3 sun = float3(.36, .82, -.45);
                float2 near = Lace(front, left, seed, pixel), far = Lace(back, left, seed, pixel);
                half edge = 1 - smoothstep(0, .25, reach);
                half3 bone = half3(.90,.93,.84), shadow = half3(.16,.36,.47);
                half3 outer = lerp(shadow, bone, (.45 + .55 * saturate(dot(front, sun))) * near.y);
                half3 inner = lerp(shadow, bone, (.10 + .35 * saturate(-dot(back, sun))) * far.y);
                half a = near.x * (.72 + .2 * edge), b = far.x * .55;
                half cover = a + b * (1 - a);
                half3 color = (outer * a + inner * b * (1 - a)) / max(.001, cover);
                // Fades out at the very rim, where the lace is thinner than a pixel.
                return half4(color * (1 - .5 * _Day.x), cover * smoothstep(0, .12, reach) * smoothstep(0, .25, left));
            }
            half4 Frag(Varyings i) : SV_Target {
                UNITY_SETUP_INSTANCE_ID(i);
                float4 shell = UNITY_ACCESS_INSTANCED_PROP(Props, _InstanceColor);
                // The mesh is inscribed in a radius of .5 and holds a ball of .46.
                float3 eye = TransformWorldToObject(GetCameraPositionWS()) / .46;
                float3 ray = normalize(i.positionOS / .46 - eye);
                half4 color = Shell(eye, ray, shell.x, shell.y, length(fwidth(i.positionOS)));
                return half4(OceanFog(color.rgb, i.positionWS), color.a);
            }
            ENDHLSL
        }
    }
}
