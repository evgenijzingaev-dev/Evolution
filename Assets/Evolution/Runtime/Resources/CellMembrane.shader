Shader "Evolution/CellMembrane"
{
    Properties {
        _InstanceColor("Color", Color) = (0.2,0.8,0.7,1)
        _MicroTex("Membrane structure", 2D) = "gray" {}
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
        Cull Back
        ZWrite On

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "CellSurface.hlsl"

        UNITY_INSTANCING_BUFFER_START(Props)
            UNITY_DEFINE_INSTANCED_PROP(float4, _InstanceColor)
            UNITY_DEFINE_INSTANCED_PROP(float4, _Pulse)
            UNITY_DEFINE_INSTANCED_PROP(float4, _Anatomy)
            UNITY_DEFINE_INSTANCED_PROP(float4, _Interior)
            // Direction and progress of the last meal, sideways shift of the contents,
            // then readiness to divide, plus 2 in the close view.
            UNITY_DEFINE_INSTANCED_PROP(float4, _Cavity)
            // Taper, arc and shift of the body, then the length of its hairs. Their density is in _Interior.w.
            UNITY_DEFINE_INSTANCED_PROP(float4, _Shape)
            // Thrust, steering, then the roll of a spiral or the way of an amoeba,
            // and the roll axis, the lag of an amoeba's rear or the length of a tail.
            UNITY_DEFINE_INSTANCED_PROP(float4, _Motion)
        UNITY_INSTANCING_BUFFER_END(Props)

        struct Attributes {
            float4 positionOS : POSITION;
            float3 normalOS : NORMAL;
            float4 bendOS : TANGENT;
            float4 hair : TEXCOORD0;
            float3 reach : TEXCOORD1;
            UNITY_VERTEX_INPUT_INSTANCE_ID
        };

        static const float SpiralBody = 5;

        // Matches MembraneDeformation.Apply for picking and attachment sockets.
        float3 Crawl(float3 p, float4 pulse, float4 motion) {
            float2 ahead = float2(cos(motion.z), sin(motion.z));
            float2 q = float2(dot(p.xz, ahead), p.z * ahead.x - p.x * ahead.y);
            float across = length(q), drive = motion.x;
            float2 side = across > .001 ? q / across : float2(1, 0);
            float equator = across * across / max(.000001, dot(p, p));
            float effort = .5 + .5 * drive, back = smoothstep(0, 1, .3 - q.x / .8);
            q.y *= (1 - .18 * effort - .12 * drive) * (1 - .30 * effort * back) * (1 + .05 * sin(pulse.x * .3 - q.x * 7));
            q.x *= 1 + .30 * effort + .18 * drive;
            for (int i = 0; i < 4; i++) {
                float index = float(i), t = frac(pulse.x * .1 / 6.2831853 + index * .25), grown = sin(3.1415927 * sqrt(t));
                float flank = 1 - 2 * frac(index * .5) * 2, way = flank * (.12 + 2.1 * t);
                float2 finger = float2(cos(way), sin(way));
                float tip = max(0, (dot(side, finger) - .66) / .34), reach = tip * tip * (2.5 - 1.5 * tip) * equator;
                q += finger * (reach * pulse.y * (.5 + drive) * (index * (3 - index) < .5 ? 1.3 : .6) * grown * (1 + .6 * motion.y * flank));
                p.y *= 1 - .25 * reach * grown;
            }
            float late = motion.w * back;
            q = float2(q.x * cos(late) - q.y * sin(late), q.x * sin(late) + q.y * cos(late));
            return float3(q.x * ahead.x - q.y * ahead.y, p.y, q.x * ahead.y + q.y * ahead.x);
        }

        float3 PulsePoint(float3 p, float4 pulse, float4 shape, float4 motion) {
            if (pulse.w == SpiralBody) {
                float s = sin(motion.z), c = cos(motion.z), y = p.y - motion.w;
                p.yz = float2(motion.w + y * c - p.z * s, y * s + p.z * c);
            }
            if (pulse.y > 0) p = Crawl(p, pulse, motion);
            float pinch = pulse.z > 0 ? 1 - pulse.z * exp(-p.x * p.x * 64) : 1;
            float wide = pinch * (1 + shape.x * p.x);
            return float3(p.x, p.y * wide, p.z * wide + shape.z - shape.y * p.x * p.x);
        }

        // A sleeper closes into a ball. The scale of the body makes the ellipsoid that fits the mesh a true sphere.
        float4 Ball(float4 interior, float4 cavity, float family) {
            return float4(interior.xyz * float3(3.2051, 2.6709, 2.6709), family == SpiralBody ? 0 : .9 * saturate(-cavity.y));
        }
        float3 BodyPoint(float3 p, float4 pulse, float4 shape, float4 motion, float4 ball) {
            p = PulsePoint(p, pulse, shape, motion);
            if (ball.w > 0) p = lerp(p, p / max(.001, length(p / ball.xyz)), ball.w);
            return p;
        }

        // Undo the arc and the taper, so that the contents follow the bent body.
        float3 Straighten(float3 p, float4 shape) {
            float wide = 1 + shape.x * p.x;
            return float3(p.x, p.y / wide, (p.z - shape.z + shape.y * p.x * p.x) / wide);
        }

        // Hair data: position from root to tip, phase, thickness, rank. Bodies have zero thickness.
        // The source is a point of the resting mesh, p is the same point on the moving body.
        float3 HairPoint(float3 source, float3 p, float3 side, float3 bend, float3 reach, float4 hair, float4 pulse, float4 shape, float4 motion, float density) {
            float drive = motion.x, turn = motion.y, s = hair.x, shown;
            if (hair.w > 1.5) {
                // A tail grows out of the rear pole along the bent axis. Waves run from its root to its tip:
                // wider and faster under thrust, almost still at rest. In a turn it swings aside like a rudder.
                float3 root = source - reach;
                float along = reach.x * motion.w, size = (.025 + .125 * drive) * s * (1.7 - .7 * s);
                p = PulsePoint(root, pulse, shape, motion);
                p += float3(along, size * .4 * cos(pulse.x - s * 7.5),
                    along * -2 * shape.y * root.x + size * sin(pulse.x - s * 7.5) + turn * .42 * s * s);
                shown = 1;
            } else {
                // Cilia row: a quick stroke to the rear and a slow return, one row after another.
                // In a turn the outer flank rows harder while the inner one backs water.
                float inner = turn * clamp(source.z * 6, -1, 1);
                float pull = (.2 + .8 * drive) * (1 - 1.6 * max(0, inner)) + .5 * max(0, -inner);
                float beat = pulse.x + hair.y;
                beat = sin(beat + .7 * sin(beat));
                p += reach * (shape.w - 1) - bend * ((beat + .3) * pull * .095 * shape.w * s * s);
                shown = step(hair.w, density);
            }
            // Far away a hair would be thinner than a pixel and flicker, so it grows with distance.
            float away = distance(TransformObjectToWorld(p), GetCameraPositionWS());
            return p + side * hair.z * clamp(away * .16, 1, 2.6) * shown;
        }
        ENDHLSL

        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #pragma instancing_options forcemaxcount:128
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN

            struct Varyings {
                float4 positionCS : SV_POSITION;
                float3 normalWS : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                float3 positionOS : TEXCOORD2;
                float hair : TEXCOORD3;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            Varyings Vert(Attributes input) {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);
                float4 pulse = UNITY_ACCESS_INSTANCED_PROP(Props, _Pulse);
                float3 source = input.positionOS.xyz;
                float4 shape = UNITY_ACCESS_INSTANCED_PROP(Props, _Shape), motion = UNITY_ACCESS_INSTANCED_PROP(Props, _Motion);
                float4 interior = UNITY_ACCESS_INSTANCED_PROP(Props, _Interior), ball = Ball(interior, UNITY_ACCESS_INSTANCED_PROP(Props, _Cavity), pulse.w);
                float3 p = BodyPoint(source, pulse, shape, motion, ball);
                float3 normal = input.normalOS;
                if (pulse.y + pulse.z + abs(shape.x) + abs(shape.y) + abs(motion.z) + ball.w > .001) {
                    float3 tangent = normalize(cross(abs(normal.y) > .9 ? float3(1,0,0) : float3(0,1,0), normal));
                    float3 bitangent = cross(normal, tangent);
                    normal = normalize(cross(BodyPoint(source + tangent * .002, pulse, shape, motion, ball) - p,
                        BodyPoint(source + bitangent * .002, pulse, shape, motion, ball) - p));
                }
                output.hair = input.hair.z > 0 ? 1 + input.hair.x : 0;
                if (input.hair.z > 0) p = HairPoint(input.positionOS.xyz, p, input.normalOS, input.bendOS.xyz, input.reach, input.hair, pulse,
                    shape, motion, interior.w);
                output.positionOS = p;
                output.positionWS = TransformObjectToWorld(p);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.normalWS = TransformObjectToWorldNormal(normal);
                return output;
            }

            static const float RodFamily = 3;
            static const float SpiralFamily = 5;
            static const float DiatomFamily = 6;
            static const float CoccusFamily = 7;
            static const float BridgeFamily = 8;

            // Integrate an ellipsoid on the viewing ray starting at the near membrane.
            // These structures are contained in the cytoplasm and never issue a draw or write depth.
            float Organelle(float3 origin, float3 direction, float3 center, float3 radii) {
                float3 offset = (origin - center) / radii;
                float3 ray = normalize(direction / radii);
                float projected = -dot(offset, ray);
                float chord = 1 - dot(offset + projected * ray, offset + projected * ray);
                return projected > 0 ? smoothstep(.02, .78, chord) : 0;
            }

            // Every species after the first wears its own markings: belts, stripes, spots, a saddle or marble.
            // Noise bends them like living skin, and they melt into their average before they get finer than a pixel.
            float Markings(float3 p, float species, float seed, float2 footprint) {
                float kind = 5 * frac((species - 2) * .2 + .01), wide = 8 + 6 * seed;
                float detail = 1 - smoothstep(.8, 2.2, (footprint.x + footprint.y) * wide);
                float2 q = p.xz + .16 * (float2(OceanNoise(p.xz * 5 + seed * 40), OceanNoise(p.zx * 5 + seed * 70)) - .5);
                float mark;
                if (kind < 1) mark = cos(q.x * wide);
                else if (kind < 2) mark = cos(q.y * wide * 1.4);
                else if (kind < 3) {
                    float2 grid = q * wide * .30;
                    float row = floor(grid.y);
                    float2 spot = float2(frac(grid.x + row * .5), frac(grid.y)) - .5;
                    mark = 1.1 - 9 * dot(spot, spot);
                }
                else if (kind < 4) { mark = 1 - 5 * abs(q.x + .3 - .6 * seed); detail = 1; }
                else mark = 4 * (OceanNoise(q * wide * .45 + seed * 40) - .5);
                return lerp(.4, smoothstep(-.35, .85, mark), detail);
            }

            // Small round grains in a jittered grid; more of its tiles are filled as an illness or old age goes on.
            float Grains(float2 p, float amount, float2 footprint) {
                float2 grid = p * 10.5, tile = floor(grid);
                float3 chance = frac(sin(float3(dot(tile, float2(127.1,311.7)), dot(tile, float2(269.5,183.3)), dot(tile, float2(419.2,371.9)))) * 43758.5453);
                float away = length(frac(grid) - .3 - .4 * chance.xy), blur = clamp((footprint.x + footprint.y) * 10.5, .16, .5);
                float share = .15 + .65 * amount;
                float sharp = 1 - smoothstep(.27 - blur * .5, .27 + blur * .5, away);
                return lerp(sharp * step(chance.z, share), share * .23, smoothstep(.4, 1, (footprint.x + footprint.y) * 10.5));
            }

            // The main structures are drawn at every zoom. Fine contents are only for the close view.
            half3 Cytoplasm(float3 position, float3 direction, float4 cavity, float3 radii, float4 anatomy,
                float family, float division, float phase, half3 albedo) {
                float3 origin = (position - float3(0, 0, cavity.z)) / max(radii, .001);
                float3 ray = normalize(direction / max(radii, .001));
                bool close = cavity.w > 1.5;
                division = max(division, close ? cavity.w - 2 : cavity.w);
                if (family == DiatomFamily) {
                    // Paired golden-brown plastids flank the clear axis beneath the silica valves.
                    float3 shape = float3(1.65,.48,.45);
                    float plastids = max(
                        Organelle(origin, ray, float3(0,0,-.92), shape),
                        Organelle(origin, ray, float3(0,0, .92), shape));
                    albedo = lerp(albedo, albedo * .40 + half3(.32,.16,.035),
                        plastids * (.50 + .30 * saturate(anatomy.x)));
                } else if (family == CoccusFamily) {
                    // The same diffuse nucleoid stays visible through the wall at either zoom.
                    float nucleoid = Organelle(origin, ray, float3(-.16,.04,-.08), float3(.78,.70,.74));
                    albedo = lerp(albedo, albedo * .46 + half3(.025,.008,.019), nucleoid * .72);
                } else if (family >= RodFamily && family <= SpiralFamily) {
                    // Bacteria have no nucleus: their DNA is one long cloud that splits as the cell divides.
                    float apart = .55 + .75 * division;
                    float3 shape = float3(1.35 - .45 * division,.92,.88);
                    float nucleoid = max(
                        Organelle(origin, ray, float3(-apart,.02,-.10), shape),
                        Organelle(origin, ray, float3(apart,.02,.10), shape));
                    albedo = lerp(albedo, albedo * .40 + half3(.030,.028,.060), nucleoid * .62);
                } else {
                    // Before a division the nucleus stretches and parts in two; each daughter keeps one.
                    float3 part = float3(.62,0,.10) * division;
                    float3 grain = float3(.52 - .12 * division,.62,.58 - .10 * division);
                    float nucleus = max(Organelle(origin, ray, float3(-.25,.04,-.08) - part, grain),
                        Organelle(origin, ray, float3(-.25,.04,-.08) + part, grain));
                    float core = max(Organelle(origin, ray, float3(-.29,.05,-.10) - part, float3(.20,.28,.23)),
                        Organelle(origin, ray, float3(-.29,.05,-.10) + part, float3(.20,.28,.23)));
                    albedo = lerp(albedo, albedo * .44 + half3(.055,.016,.07), nucleus * .77);
                    albedo = lerp(albedo, albedo * .55 + half3(.05,.02,.07), core * .67);
                    // The contractile vacuole fills slowly and empties at once.
                    float filled = frac(phase / 62.831853);
                    filled = (.45 + .65 * filled) * (1 - smoothstep(.93, 1, filled) * .6);
                    float vacuole = Organelle(origin, ray, float3(.95,-.10,.42), float3(.40,.48,.45) * filled);
                    albedo = lerp(albedo, albedo * .62 + half3(.14,.095,.05), vacuole * (.26 + anatomy.y * .55));
                }
                if (close) {
                    if (cavity.y > 0) {
                        // A swallowed bite travels from the wall to the middle and dissolves there.
                        float2 way = float2(cos(cavity.x), sin(cavity.x)) * lerp(1.9, .35, cavity.y);
                        float bite = Organelle(origin, ray, float3(way.x,.05,way.y), float3(.34,.44,.40) * (1 - .45 * cavity.y));
                        albedo = lerp(albedo, half3(.95,.70,.32), bite * .75 * (1 - cavity.y * cavity.y));
                    }
                    if (family < RodFamily && anatomy.x > .25) {
                        float plastid = Organelle(origin, ray, float3(.25,.03,-.82), float3(.40,.30,.28));
                        plastid = max(plastid, Organelle(origin, ray, float3(-.03,.22,.80), float3(.50,.26,.26)));
                        albedo = lerp(albedo, half3(.10,.31,.12) + albedo * .25, plastid * anatomy.x);
                    }
                    int granules = 2 + (int)clamp(anatomy.w * 1.4, 0, 3);
                    for (int j = 0; j < granules; j++) {
                        float angle = j * 2.399963;
                        float3 center = float3(1.25 * cos(angle), -.30, .70 * sin(angle));
                        float granule = Organelle(origin, ray, center, float3(.14,.19,.15));
                        albedo = lerp(albedo, albedo * .68 + half3(.13,.11,.08), granule * .55);
                    }
                }
                return albedo;
            }

            half4 Frag(Varyings input) : SV_Target {
                UNITY_SETUP_INSTANCE_ID(input);
                half3 tint = UNITY_ACCESS_INSTANCED_PROP(Props, _InstanceColor).rgb;
                // Whole part: markings of the species, and old age in steps of 64. Fraction: how far an illness has gone, zero in health.
                float skin = UNITY_ACCESS_INSTANCED_PROP(Props, _InstanceColor).a;
                float old = floor(skin / 64) / 31, species = fmod(floor(skin), 64), illness = frac(skin);
                float4 anatomy = UNITY_ACCESS_INSTANCED_PROP(Props, _Anatomy);
                float4 cavity = UNITY_ACCESS_INSTANCED_PROP(Props, _Cavity);
                float4 pulse = UNITY_ACCESS_INSTANCED_PROP(Props, _Pulse);
                float family = pulse.w;
                float division = smoothstep(.01, .10, pulse.z);
                float3 p = input.positionOS;
                float2 shellFootprint = fwidth(p.xz);
                // Estimate pixel coverage before branching on the instanced family.
                float rodBandPhase = p.x * 26 + sin(p.z * 14) * .45;
                float rodBandDetail = 1 - smoothstep(1, 2.5, dot(shellFootprint, float2(26, 6.3)));
                half3 n = normalize(input.normalWS);
                half3 eye = GetWorldSpaceNormalizeViewDir(input.positionWS);
                half edge = 1 - saturate(dot(n, eye));
                half grain = SAMPLE_TEXTURE2D(_MicroTex, sampler_MicroTex, p.xz * .8 + p.y * float2(.28,.35)).r;
                if (input.hair > .5) {
                    // Hairs are clear threads: lit evenly, and fading into the water at the tip.
                    half3 thread = lerp(tint * .92 + .10, tint * .62 + half3(.05,.12,.13), saturate(input.hair - 1));
                    half4 glow = CellLighting(input.positionWS, normalize(eye + half3(0,.8,0)), thread * .80, .10, .10);
                    return half4(OceanFog(glow.rgb, input.positionWS), 1);
                }
                if (species > 1.5 && family < BridgeFamily) {
                    float seed = frac(species * .618034);
                    half3 accent = .66 + .34 * cos(6.2831853 * (seed + float3(0,.33,.67)));
                    tint = lerp(tint, accent, .5 * Markings(Straighten(p, UNITY_ACCESS_INSTANCED_PROP(Props, _Shape)), species, seed, shellFootprint));
                }
                // The old lose their colour.
                tint = lerp(tint, dot(tint, half3(.30,.59,.11)) * half3(.80,.84,.78), .38 * old);
                // The ill turn pale.
                tint = lerp(tint, dot(tint, half3(.30,.59,.11)) * .75 + half3(.20,.21,.19), illness > 0 ? .30 + .30 * illness : 0);
                half3 albedo = tint * (.90 + .14 * grain);
                // Each family has its own surface signature; avoid one generic membrane material.
                if (family == 0) {
                    half mottling = .5h + .5h * sin(p.x * 7.5 + sin(p.z * 8 + p.y * 5));
                    albedo = lerp(albedo, tint * .78 + half3(.12,.07,.09), mottling * .14h);
                } else if (family == 1) {
                    half pellicle = .5h + .5h * cos(p.x * 18 + sin(p.z * 9) * .8);
                    albedo = lerp(albedo, tint * .74 + half3(.07,.10,.11), pellicle * .12h);
                } else if (family == 2) {
                    half polarCollar = smoothstep(.56,.84,p.x);
                    albedo = lerp(albedo, tint * .82 + half3(.07,.12,.12), polarCollar * .16h);
                } else if (family == CoccusFamily) {
                    // A round cell has a continuous wall without the polar bands of a rod.
                    half wall = smoothstep(.25h,.72h,edge);
                    albedo = lerp(albedo, tint * .72 + half3(.14,.095,.075), wall * .48h);
                } else if (family >= 3 && family <= 5) {
                    // Subtle peptidoglycan bands and thicker polar wall regions.
                    half wall = .5h + .5h * cos(rodBandPhase);
                    if (family == RodFamily) wall = lerp(.5h, wall, rodBandDetail);
                    half poles = smoothstep(.60,.82,abs(p.x));
                    albedo = lerp(albedo, tint * .76 + half3(.09,.07,.045), wall * .12h);
                    albedo = lerp(albedo, tint * .70 + half3(.14,.11,.07), poles * .18h);
                    if (family == 4) {
                        // A soft, offset sheath pattern follows the comma-shaped vibrio wall.
                        half commaSheath = .5h + .5h * cos(p.x * 19 + p.z * 11 + sin(p.x * 8) * .7h);
                        albedo = lerp(albedo, tint * .68 + half3(.12,.08,.04), commaSheath * .18h);
                    } else if (family == 5) {
                        // Helical surface ridges echo the organism's three-dimensional turns.
                        half spiralSheath = .5h + .5h * cos(p.x * 27 + p.y * 17 + p.z * 21);
                        albedo = lerp(albedo, tint * .55 + half3(.16,.13,.09), spiralSheath * .24h);
                    }
                }
                // Light passes through the middle of a cell, so the water behind it shows there.
                half through = 1 - smoothstep(.25h,.85h,edge);
                float3 direction = TransformWorldToObjectDir(-eye);
                float3 inside = p + direction * .16;
                float grainFade = 1 - smoothstep(.35, 1, (shellFootprint.x + shellFootprint.y) * 13);
                half granularity = lerp(.5, OceanNoise(inside.xz * 13 + inside.y * 7), grainFade);
                half clouds = OceanNoise(inside.xz * 4.3 + 17);
                float4 motion = UNITY_ACCESS_INSTANCED_PROP(Props, _Motion);
                // What floats inside is slower than the skin: it falls back in a rush and to the outside of a turn.
                float2 sway = float2(-.05 * motion.x, -.06 * motion.y);
                if (family == 0) {
                    // The plasm of an amoeba streams forward into its new pseudopods, and the nucleus trails behind.
                    float2 ahead = float2(cos(motion.z), sin(motion.z));
                    float2 flow = ahead * (.35 + .5 * motion.x);
                    float stream = frac(pulse.x * .15915494);
                    clouds = lerp(OceanNoise((inside.xz - flow * stream) * 4.3 + 17), OceanNoise((inside.xz - flow * frac(stream + .5)) * 4.3 + 43), abs(2 * stream - 1));
                    sway = -.14 * motion.x * ahead;
                }
                half3 cytoplasm = albedo * (.62 + .20 * granularity + .24 * clouds);
                half clarity = family == DiatomFamily ? .55h : .95h - .30h * anatomy.z;
                albedo = lerp(albedo, cytoplasm, through * clarity);
                float3 radii = UNITY_ACCESS_INSTANCED_PROP(Props, _Interior).xyz;
                half3 empty = albedo;
                if (family < BridgeFamily) albedo = Cytoplasm(Straighten(p, UNITY_ACCESS_INSTANCED_PROP(Props, _Shape)) - float3(sway.x, 0, sway.y), direction, cavity, radii, anatomy, family, division, pulse.x, albedo);
                if (family == DiatomFamily) {
                    // Silica striae, fine areolae and a continuous longitudinal raphe.
                    float ribPhase = cos(p.x * 92) * (.9 + .1 * cos(p.z * 18));
                    float porePhase = cos(p.x * 58) * cos(p.z * 62);
                    // Blend narrow features to their average coverage before pixels undersample them.
                    float ribDetail = 1 - smoothstep(1, 2.5, shellFootprint.x * 92);
                    float poreDetail = 1 - smoothstep(1, 2.5, dot(shellFootprint, float2(58, 62)));
                    half ribs = lerp(.16, smoothstep(.58,.94,ribPhase), ribDetail);
                    half pores = lerp(.04, smoothstep(.78,.97,porePhase), poreDetail);
                    half raphe = 1 - smoothstep(.014h,.042h,abs(p.z));
                    albedo = lerp(albedo, tint * .42 + half3(.29,.25,.125), ribs * .54h);
                    albedo = lerp(albedo, tint * .30 + half3(.12,.15,.13), pores * .22h);
                    albedo = lerp(albedo, half3(.66,.73,.68), raphe * .30h);
                }
                // The body is glass like a jellyfish: water behind it is seen through a bent ray and only lightly stained.
                float3 ray = normalize(-eye - n * .42);
                float2 bed = input.positionWS.xz + ray.xz * ((input.positionWS.y + 12) / max(.25, -ray.y));
                half3 behind = LagoonWater(bed, input.positionWS.xz);
                half warm = saturate((tint.r - tint.b) * 1.6);
                half3 color = behind * (.72 - .44 * warm + .62 * tint) + tint * (.055 + .05 * clouds + .05 * granularity);
                // Blue water would swallow lilac, coral and amber, so these pigments glow a little by themselves.
                color += tint * tint * (.55 + .12 * warm) * saturate(tint.r - .55);
                // Light gathers along the membrane, so the silhouette glows from its edge inwards.
                half halo = smoothstep(.12h,.95h,edge), wall = smoothstep(.52h,.74h,edge) * (1 - .55h * smoothstep(.86h,1,edge));
                color += tint * (halo * halo * .40 + wall * (.40 + .22 * anatomy.z));
                // Small on the screen, glass would melt into the water, so from afar the pigment and the rim brighten.
                half afar = smoothstep(9, 30, length(input.positionWS - GetCameraPositionWS()));
                color += afar * tint * (.07 + .16 * tint + .22 * halo);
                // Blue and indigo pigments are dark, so a paler rim lifts them off the deep water.
                half deep = 1 - smoothstep(.52h,.72h,dot(tint, half3(.30,.59,.11)));
                color += deep * half3(.55,.80,1) * (.05 + .30 * halo);
                // At night the living glow softly by themselves, so nobody is lost in the dark.
                color += _Day.x * tint * (.07 + .10 * through + .30 * halo);
                // Nucleus, plastids and granules float inside as the most solid part of the cell.
                half contents = saturate(dot(abs(albedo - empty), half3(1,1,1)) * (family == DiatomFamily ? 1.1h : 1.5h));
                half3 pigment = lerp(tint, saturate(albedo * 1.5), .45h);
                color = lerp(color, pigment * .68 + .12, contents * .72h);
                // A spore wears a thick pale shell in two layers around a dense, dimmed body.
                float closed = saturate(-cavity.y);
                if (closed > 0 && family < BridgeFamily) {
                    half shell = smoothstep(.40h,.52h,edge), seam = smoothstep(.60h,.66h,edge) * (1 - smoothstep(.70h,.76h,edge));
                    half3 coat = (tint * .42 + half3(.40,.38,.30)) * (1 - .45 * seam) * (1 - .45 * _Day.x);
                    half3 core = tint * .34 + half3(.09,.08,.05) + .05 * clouds;
                    color = lerp(color, lerp(core, coat, shell), closed * (.62 + .28 * shell));
                }
                if (old > 0 && family < BridgeFamily) {
                    // The rim grows uneven and dull, and amber grains of old age gather inside.
                    color -= tint * halo * old * .30 * OceanNoise(p.xz * 11 + p.y * 7);
                    float specks = Grains(Straighten(p, UNITY_ACCESS_INSTANCED_PROP(Props, _Shape)).xz * .85 + direction.xz * .14 + 5, .28 * old, shellFootprint);
                    color = lerp(color, half3(.80,.58,.26) + tint * .15, specks * through * old * .62);
                }
                // Virus grains fill the body as the illness goes on. They stay dark against the glow of the night.
                if (illness > 0 && family < BridgeFamily) {
                    float grains = Grains(Straighten(p, UNITY_ACCESS_INSTANCED_PROP(Props, _Shape)).xz + direction.xz * .1, illness, shellFootprint);
                    color = lerp(color, tint * .10 + half3(.05,.02,.07), grains * through * .72);
                }
                // Sunlight from above: a gentle gradient, a small wet highlight and the bands of the surface.
                half3 sun = normalize(half3(.35,.80,-.45));
                half gloss = saturate(dot(n, normalize(eye + sun)));
                color += tint * saturate(dot(n, sun)) * .07 + pow(gloss, 70) * .34 + pow(gloss, 10) * .05;
                color += Caustics(input.positionWS.xz * .45, _OceanTime) * (1 - .82 * _Day.x) * saturate(n.y) * .10 * (tint + .3);
                if (family == BridgeFamily) color += tint * .10;
                return half4(OceanFog(color, input.positionWS), 1);
            }
            ENDHLSL
        }

        Pass
        {
            Tags { "LightMode"="DepthOnly" }
            ColorMask R
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex DepthVertex
            #pragma fragment DepthFragment
            #pragma multi_compile_instancing
            #pragma instancing_options forcemaxcount:128

            float4 DepthVertex(Attributes input) : SV_POSITION {
                UNITY_SETUP_INSTANCE_ID(input);
                float4 pulse = UNITY_ACCESS_INSTANCED_PROP(Props, _Pulse);
                float4 shape = UNITY_ACCESS_INSTANCED_PROP(Props, _Shape), motion = UNITY_ACCESS_INSTANCED_PROP(Props, _Motion);
                float4 interior = UNITY_ACCESS_INSTANCED_PROP(Props, _Interior);
                float3 p = BodyPoint(input.positionOS.xyz, pulse, shape, motion, Ball(interior, UNITY_ACCESS_INSTANCED_PROP(Props, _Cavity), pulse.w));
                if (input.hair.z > 0) p = HairPoint(input.positionOS.xyz, p, input.normalOS, input.bendOS.xyz, input.reach, input.hair, pulse,
                    shape, motion, interior.w);
                return TransformObjectToHClip(p);
            }
            half4 DepthFragment() : SV_Target { return 0; }
            ENDHLSL
        }
    }
}
