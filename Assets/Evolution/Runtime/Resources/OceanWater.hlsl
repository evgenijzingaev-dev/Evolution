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
        veiled = lerp(color, lerp(half3(.115,.190,.225), half3(.225,.310,.335), wisps), cover * .93);
    }
    return veiled;
}
half3 OceanFog(half3 color, float3 positionWS) {
    float distanceInWater = length(positionWS - GetCameraPositionWS());
    // Modest scattering retains readable organisms even at the overview zoom.
    half mist = 1 - exp(-distanceInWater * .0045);
    return RegionVeil(lerp(color, half3(.065,.24,.34), min(.52,mist)), positionWS);
}
#endif
