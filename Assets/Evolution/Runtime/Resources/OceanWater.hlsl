#ifndef EVOLUTION_OCEAN_WATER
#define EVOLUTION_OCEAN_WATER
float _OceanTime;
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
    return RegionVeil(lerp(color, half3(.02,.24,.42), min(.45,mist)), positionWS);
}
// R: light, G: toxins, B: the organic floor.
TEXTURE2D(_Ecology); SAMPLER(sampler_Ecology);
TEXTURE2D(_Resources); SAMPLER(sampler_Resources);
float _WorldSize;
// Bright lines where the moving surface focuses sunlight.
float WaterRidge(float2 p) { float r = 1 - abs(OceanNoise(p) * 2 - 1); return r * r * r; }
float Caustics(float2 p, float time) {
    float2 bent = p + 1.3 * float2(OceanNoise(p * .8 + time * .21), OceanNoise(p * .8 + 17 - time * .17));
    float2 a = float2(dot(bent, float2(.8,.6)), dot(bent, float2(-.6,.8))), b = float2(dot(bent, float2(.5,-.87)), dot(bent, float2(.87,.5)));
    return WaterRidge(a + time * .09) * WaterRidge(b * 1.27 - time * .07);
}
// Clear lagoon water. The bed point carries the pattern, the living point carries the ecology.
half3 LagoonWater(float2 bed, float2 living) {
    half3 zone = SAMPLE_TEXTURE2D_LOD(_Ecology, sampler_Ecology, living / _WorldSize, 0).rgb;
    half food = SAMPLE_TEXTURE2D_LOD(_Resources, sampler_Resources, living / _WorldSize, 0).r;
    half sun = smoothstep(.05,.85,zone.r);
    half pool = OceanNoise(bed * .045 + _OceanTime * .008) * .6 + OceanNoise(bed * .11 - _OceanTime * .01) * .4;
    half3 water = lerp(half3(.010,.120,.300), half3(.030,.400,.560), sun * (.42 + .58 * smoothstep(.2,.8,pool)));
    water = lerp(water, half3(.17,.10,.36), zone.b * .75);
    water += Caustics(bed * .36, _OceanTime) * (.18 + .82 * sun) * half3(.11,.31,.31);
    water += food * pool * half3(.02,.08,.05);
    return lerp(water, half3(.36,.10,.34), zone.g * .4);
}
#endif
