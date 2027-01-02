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
// R: light, G: toxins, B: the organic floor, A: the current along X. The other map keeps the current along Z in A.
TEXTURE2D(_Ecology); SAMPLER(sampler_Ecology);
TEXTURE2D(_Resources); SAMPLER(sampler_Resources);
float _WorldSize;
// Fast water draws out into pale threads that run along the current. Slow water shows nothing.
float Streaks(float2 p) {
    float2 flow = (float2(SAMPLE_TEXTURE2D_LOD(_Ecology, sampler_Ecology, p / _WorldSize, 0).a,
        SAMPLE_TEXTURE2D_LOD(_Resources, sampler_Resources, p / _WorldSize, 0).a) - .5) * 2.4;
    float speed = length(flow), strength = smoothstep(.30, .85, speed);
    if (strength <= 0) return 0;
    // Two copies of the pattern ride the current in turn. Each is smeared along it.
    float2 along = flow / speed * .38;
    float first = frac(_OceanTime * .7), second = frac(first + .5), a = 0, b = 0;
    for (float k = -4; k <= 4; k++) {
        a += OceanNoise((p - flow * (first - .5) * 1.4286 + along * k) * 2.3);
        b += OceanNoise((p - flow * (second - .5) * 1.4286 + along * k) * 2.3 + 37);
    }
    return strength * smoothstep(.50, .76, lerp(a, b, abs(first * 2 - 1)) / 9);
}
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
// Up to two natural places: centre, how far it has grown (0 for none), and its radius, negative for a hot spring.
float4 _PlaceFirst;
float4 _PlaceSecond;
// Floating plates of ice. X: how close the crack between two plates is, Y: the shade of this plate.
float2 IcePlates(float2 p) {
    float2 tile = floor(p), inside = frac(p);
    float nearest = 8, second = 8, shade = 0;
    for (float y = -1; y <= 1; y++) for (float x = -1; x <= 1; x++) {
        float2 cell = float2(x, y), h = frac(sin(float2(dot(tile + cell, float2(127.1,311.7)), dot(tile + cell, float2(269.5,183.3)))) * 43758.5453);
        float2 away = cell + .15 + .7 * h - inside;
        float reach = length(away);
        if (reach < nearest) { second = nearest; nearest = reach; shade = h.x; }
        else second = min(second, reach);
    }
    return float2(1 - smoothstep(.01, .10, second - nearest), shade);
}
// Bubbles of a hot spring come up towards the eye: each grows, drifts and fades at its own moment.
float Bubbles(float2 p, float time) {
    float2 tile = floor(p), h = frac(sin(float2(dot(tile, float2(127.1,311.7)), dot(tile, float2(269.5,183.3)))) * 43758.5453);
    float life = frac(time * (.10 + .10 * h.y) + h.x * 7), size = .05 + .17 * life * (.4 + .6 * h.y);
    float reach = length(frac(p) - .3 - .4 * h - .08 * float2(sin(time * .9 + h.x * 40), cos(time * .7 + h.y * 40)));
    return (1 - smoothstep(size * .8, size, reach)) * (.25 + .75 * smoothstep(size * .3, size * .9, reach)) * sin(life * 3.1416);
}
half3 NaturalPlace(half3 water, float2 living, float4 place) {
    float2 d = living - place.xy;
    d -= _WorldSize * floor(d / _WorldSize + .5);
    float reach = length(d) / max(1, abs(place.w));
    if (place.z <= 0 || reach > 1.15) return water;
    // The torn edge spreads from the middle as the place grows and draws back as it goes.
    float ragged = reach + (OceanNoise(living * .45) - .5) * .30;
    float cover = (1 - smoothstep(.55, 1, ragged / (.25 + .75 * place.z))) * saturate(place.z * 3);
    half dim = 1 - .55 * _Day.x;
    if (place.w > 0) {
        float2 bent = living + .5 * float2(OceanNoise(living * 1.3), OceanNoise(living * 1.3 + 31));
        float2 plate = IcePlates(bent * .34);
        half frost = OceanNoise(living * 2.6) * .5 + OceanNoise(living * 6.1) * .5;
        half3 ice = lerp(half3(.16,.43,.58), half3(.34,.62,.74), plate.y * .6 + frost * .4) + plate.x * half3(.30,.30,.26);
        return lerp(water, ice * dim, cover * (.45 + .30 * plate.y + .15 * plate.x));
    }
    // Hot water wells up in slow billows that spread from the middle: two copies widen in turn, so none ever jumps.
    float first = frac(_OceanTime * .06), second = frac(_OceanTime * .06 + .5);
    float swell = lerp(OceanNoise(d * (.62 - .34 * first) + place.xy), OceanNoise(d * (.62 - .34 * second) + place.yx + 9), abs(first * 2 - 1));
    half heat = cover * smoothstep(.10, .95, swell * .75 + (1 - reach) * .5);
    water = lerp(water, half3(.66,.10,.36) * dim, heat * .52);
    water += heat * heat * heat * half3(.26,.12,.01) * dim;
    float rise = Bubbles(living * .55, _OceanTime) + .7 * Bubbles(living * 1.1 + 5.3, _OceanTime * 1.3);
    return water + rise * cover * half3(.36,.30,.26) * dim;
}
// Clear lagoon water. The bed point carries the pattern, the living point carries the ecology.
half3 LagoonWater(float2 bed, float2 living) {
    half3 zone = SAMPLE_TEXTURE2D_LOD(_Ecology, sampler_Ecology, living / _WorldSize, 0).rgb;
    half2 food = SAMPLE_TEXTURE2D_LOD(_Resources, sampler_Resources, living / _WorldSize, 0).rg;
    half sun = smoothstep(.05,.85,zone.r);
    float swell = OceanNoise(bed * .035 + _OceanTime * .006);
    float drift = OceanNoise(bed * .09 - _OceanTime * .008);
    half pool = swell * .65 + drift * .35;
    // Broad, cool layers remain visible below the sunlit shallows.
    half3 deep = half3(.010,.105,.235) + (swell - .5) * (1 - sun) * half3(.004,.054,.104);
    half3 water = lerp(deep, half3(.022,.300,.430), sun * (.30 + .70 * smoothstep(.15,.85,pool)));
    // Finer banks on the lilac floor warm where organic remains accumulate.
    half silt = smoothstep(.18,.82, drift * .65 + swell * .35);
    half3 floorWater = lerp(half3(.116,.081,.277), half3(.196,.144,.393), silt);
    floorWater += food.g * (.25 + .75 * silt) * half3(.096,.062,.005);
    water = lerp(water, floorWater, zone.b * .80);
    // The night is deep indigo, dawn and dusk turn the sunlit water violet and rose.
    water *= lerp(half3(1,1,1), half3(.42,.42,.62), _Day.x);
    water = lerp(water, water * half3(1,.66,1.05) + half3(.135,.005,.055), _Day.y * (.25 + .75 * sun));
    // Details melt away with distance, as they do outside the focus of a lens.
    half focus = exp(-length(float3(bed.x, -12, bed.y) - GetCameraPositionWS()) * .022);
    water += Caustics(bed * .13, _OceanTime) * (1 - .82 * _Day.x) * lerp(half3(1,1,1), half3(3.4,.62,.62), _Day.y) * (.2 + .8 * sun) * focus * half3(.10,.42,.44);
    water += (Bokeh(bed * .16 + _OceanTime * .004) + .6 * Bokeh(bed * .29 + 7.3 - _OceanTime * .003)) * focus * (.3 + .7 * sun) * half3(.020,.070,.075);
    water += food.r * pool * half3(.01,.06,.04);
    water = lerp(water, half3(.36,.10,.34), zone.g * .4);
    return NaturalPlace(NaturalPlace(water, living, _PlaceFirst), living, _PlaceSecond);
}
#endif
