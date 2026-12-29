#ifndef EVOLUTION_OCEAN_WATER
#define EVOLUTION_OCEAN_WATER
float _OceanTime;
// How deep the night is, and how low the sun stands at dawn and dusk. Both are 0 in full daylight.
float4 _Day;
float OceanNoise(float2 p) {
    float2 a = floor(p), f = frac(p); f = f * f * (3 - 2 * f);
    float4 h = frac(sin(float4(dot(a,float2(127.1,311.7)),dot(a+float2(1,0),float2(127.1,311.7)),
        dot(a+float2(0,1),float2(127.1,311.7)),dot(a+1,float2(127.1,311.7)))) * 43758.5453);
    return lerp(lerp(h.x,h.y,f.x),lerp(h.z,h.w,f.x),f.y);
}
// R and G hold the shapes of the Depths and the organic floor. _VeilClosed says how closed each one is.
TEXTURE2D(_Veil); SAMPLER(sampler_Veil);
float4 _VeilClosed;
float _VeilWorld;
// The place among the cells that the camera sees through this point, so water and cells share one border.
float2 LivingPlane(float3 positionWS) {
    float3 eye = GetCameraPositionWS(), ray = positionWS - eye;
    float reach = ray.y < -.001 ? min(1, (.54 - eye.y) / ray.y) : 1;
    return eye.xz + ray.xz * max(0, reach);
}
half3 RegionVeil(half3 color, float3 positionWS) {
    half3 veiled = color;
    if (_VeilWorld > 0 && _VeilClosed.x + _VeilClosed.y > .001) {
        float2 p = LivingPlane(positionWS);
        half2 region = SAMPLE_TEXTURE2D_LOD(_Veil, sampler_Veil, p / _VeilWorld, 0).rg;
        half cover = dot(region, _VeilClosed.xy);
        float2 drift = float2(_OceanTime * .05, _OceanTime * -.03);
        half wisps = OceanNoise(p * .16 + drift) * .65 + OceanNoise(p * .47 - drift) * .35;
        // Thin torn edge, dense middle.
        cover = saturate(cover * 1.5 - (1 - cover) * wisps * .9);
        veiled = lerp(color, lerp(half3(.075,.235,.390), half3(.190,.400,.545), wisps), cover * .93);
    }
    return veiled;
}
half3 OceanFog(half3 color, float3 positionWS) {
    float distanceInWater = length(positionWS - GetCameraPositionWS());
    // Modest scattering retains readable organisms even at the overview zoom.
    half mist = 1 - exp(-distanceInWater * .0035);
    return RegionVeil(lerp(color, half3(.02,.24,.42) * (1 - .55 * _Day.x), min(.45,mist)), positionWS);
}
// R: light, G: toxins, B: the organic floor.
TEXTURE2D(_Ecology); SAMPLER(sampler_Ecology);
TEXTURE2D(_Resources); SAMPLER(sampler_Resources);
float _WorldSize;
// Broad soft bands where the moving surface gathers sunlight.
float Caustics(float2 p, float time) {
    float2 bent = p + 1.1 * float2(OceanNoise(p * .7 + time * .12), OceanNoise(p * .7 + 17 - time * .10));
    float2 a = float2(dot(bent, float2(.8,.6)), dot(bent, float2(-.6,.8))), b = float2(dot(bent, float2(.5,-.87)), dot(bent, float2(.87,.5)));
    float first = 1 - abs(OceanNoise(a + time * .05) * 2 - 1), second = 1 - abs(OceanNoise(b * 1.27 - time * .04) * 2 - 1);
    float web = first * second;
    return web * web;
}
// Specks far out of focus: pale discs that give the drop its depth.
float Bokeh(float2 p) {
    float2 tile = floor(p), h = frac(sin(float2(dot(tile, float2(127.1,311.7)), dot(tile, float2(269.5,183.3)))) * 43758.5453);
    float size = .10 + .26 * h.x * h.y, reach = length(frac(p) - .4 - .2 * h);
    return (1 - smoothstep(size * .75, size, reach)) * (.55 + .45 * smoothstep(0, size, reach)) * step(.45, h.x);
}
// Clear lagoon water. The bed point carries the pattern, the living point carries the ecology.
half3 LagoonWater(float2 bed, float2 living) {
    half3 zone = SAMPLE_TEXTURE2D_LOD(_Ecology, sampler_Ecology, living / _WorldSize, 0).rgb;
    half food = SAMPLE_TEXTURE2D_LOD(_Resources, sampler_Resources, living / _WorldSize, 0).r;
    half sun = smoothstep(.05,.85,zone.r);
    half pool = OceanNoise(bed * .035 + _OceanTime * .006) * .65 + OceanNoise(bed * .09 - _OceanTime * .008) * .35;
    half3 water = lerp(half3(.010,.105,.235), half3(.022,.300,.430), sun * (.30 + .70 * smoothstep(.15,.85,pool)));
    water = lerp(water, half3(.175,.115,.360), zone.b * .80);
    // The night is deep indigo, dawn and dusk turn the sunlit water violet and rose.
    water *= lerp(half3(1,1,1), half3(.42,.42,.62), _Day.x);
    water = lerp(water, water * half3(1,.66,1.05) + half3(.135,.005,.055), _Day.y * (.25 + .75 * sun));
    // Details melt away with distance, as they do outside the focus of a lens.
    half focus = exp(-length(float3(bed.x, -12, bed.y) - GetCameraPositionWS()) * .022);
    water += Caustics(bed * .13, _OceanTime) * (1 - .82 * _Day.x) * lerp(half3(1,1,1), half3(3.4,.62,.62), _Day.y) * (.2 + .8 * sun) * focus * half3(.10,.42,.44);
    water += (Bokeh(bed * .16 + _OceanTime * .004) + .6 * Bokeh(bed * .29 + 7.3 - _OceanTime * .003)) * focus * (.3 + .7 * sun) * half3(.020,.070,.075);
    water += food * pool * half3(.01,.06,.04);
    return lerp(water, half3(.36,.10,.34), zone.g * .4);
}
#endif
