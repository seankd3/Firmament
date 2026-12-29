// Smooth curves through a map's texels. Plain filtering shows them as squares once each covers many pixels, and round craters turn boxy.
float4 Curved(Texture2D<float4> t, float2 uv, float lod) {
    float2 wh; t.GetDimensions(wh.x, wh.y); wh /= exp2(floor(lod)); float2 x = uv * wh - .5, f = frac(x), b = floor(x) + .5, f2 = f * f, f3 = f2 * f;
    float2 w0 = (1 - f) * (1 - f) * (1 - f) / 6, w1 = (4 - 6 * f2 + 3 * f3) / 6, w3 = f3 / 6, w2 = 1 - w0 - w1 - w3, g0 = w0 + w1, g1 = w2 + w3, h0 = (b - 1 + w1 / g0) / wh, h1 = (b + 1 + w3 / g1) / wh;
    return (t.SampleLevel(sampler_LinearRepeat, float2(h0.x, h0.y), floor(lod)) * g0.x + t.SampleLevel(sampler_LinearRepeat, float2(h1.x, h0.y), floor(lod)) * g1.x) * g0.y + (t.SampleLevel(sampler_LinearRepeat, float2(h0.x, h1.y), floor(lod)) * g0.x + t.SampleLevel(sampler_LinearRepeat, float2(h1.x, h1.y), floor(lod)) * g1.x) * g1.y;
}
static float gAway = 1e9, gPits = 1; // metres to the ground being drawn; how much of the small craters to add, which go on nearer than the rest
// Craters too small for the map, one to a cell of rock at most. The ground cuts through balls, so rims are true circles of many sizes.
// They are bowls, not paint: the eye's ray is followed down into each, so far walls rise and near ones hide as you pass, and a low sun leaves the floor in the rim's shade.
static float3 gEye = 0, gUp, gSun; static float gShade = 1; // towards the eye, up and towards the sun in the planet's frame; how much sun the bowls let in
float3 Turn(float3 v, int k) { return k == 1 ? v.zxy : k == 2 ? v.yzx : v; }
float3 Pits(float3 b, int turn, float cell, float seed, float px, inout float tone) {
    float k = saturate(1.7 - px * 16 / cell) * smoothstep(.1, .4, gAway / cell); if (k <= 0) return 0; float3 q = Turn(b, turn) / cell, id = floor(q), h = Hash3(id + seed); if (h.x > .72) return 0;
    float3 v = q - id - .5 - (h.yzx - .5) * .34; float r = .06 + .14 * h.z * h.z + .03 * h.y, d = length(v) / r; if (d > 1.6) return 0;
    float worn = .55 + .45 * h.y, deep = .383 * r * worn * k; // old ones are worn shallow
    if (d < 1) {
        float3 up = Turn(gUp, turn), e = Turn(gEye, turn), s = Turn(gSun, turn); float ce = max(dot(e, up), .3), cs = dot(s, up); e -= up * dot(e, up); s -= up * cs; float3 v0 = v;
        for (int i = 0; i < 3; i++) { v = v0 - e / ce * deep * (1 - d * d * d); d = min(length(v) / r, 1); }
        float sl = length(s), low = deep * (1 - d * d * d); if (sl > .01) { s /= sl; float a = dot(v, s), t = -a + sqrt(max(a * a + r * r - dot(v, v), 0)); gShade *= 1 - k * smoothstep(-.12, .12, low * sl / max(t, 1e-4) - max(cs, 0)); }
    }
    float rim = saturate(1 - (d - 1) / .6), slope = d < 1 ? 1.15 * d * d * smoothstep(1.02, .86, d) : -.42 * rim * rim * smoothstep(.98, 1.1, d); tone += k * (d < 1 ? -.1 * (1 - d * d) : .12 * rim * rim); return Turn(-v / max(length(v), 1e-4) * slope * k * worn, turn == 1 ? 2 : turn == 2 ? 1 : 0);
}
// The ground of an airless world as its map tells it, with the hills, pits and rubble the map is too coarse to hold. d: straight up in the
// planet's own frame, plain: the same in ours, px: metres to a pixel, w: how much of this replaces what was there.
void MapGround(Texture2D<float4> tex, Texture2D<float4> nrm, float3 d, float2 m, float3 plain, float px, float w, bool map, inout float3 n, inout float3 alb) { // map: false keeps the slopes and colour that are there and only adds to them
    float lod = max(0, log2(px * _MapWidth / (2 * PI * _R)) - .4); float4 a, nm; [branch] if (lod < 1) { a = Curved(tex, m, 0); nm = Curved(nrm, m, 0); } else { a = tex.SampleLevel(sampler_LinearRepeat, m, lod); nm = nrm.SampleLevel(sampler_LinearRepeat, m, lod); }
    float2 s = float2(nm.r * nm.a, nm.g) * 2 - 1; float3 e = normalize(cross(float3(0,1,0), d)), no = cross(d, e); if (map) n = normalize(lerp(n, normalize(mul(d + (-e * s.x + no * s.y) * 2.1, (float3x3)_ToBody)), w)); // Rock the map is too coarse to hold: hills, ridges and rubble, each fading out where a pixel can no longer show it.
    float3 b = d * _R; float3 k = saturate(1.6 - px / float3(2600, 700, 170)); float3 t0 = _Base.SampleLevel(sampler_LinearRepeat, b / 52000, 0).rga, t1 = _Base.SampleLevel(sampler_LinearRepeat, b.zxy / 13000 + .3, 0).rga, t2 = _Base.SampleLevel(sampler_LinearRepeat, b.yzx / 3300 + .7, 0).rga;
    float pit = 0; gUp = d; gSun = mul((float3x3)_ToBody, _SunDir); gShade = 1; float3 holes = Pits(b, 0, 17000, 11, px, pit) + Pits(b, 1, 7300, 37, px, pit) + Pits(b, 2, 3100, 71, px, pit) + Pits(b, 0, 1300, 5, px, pit);
    [branch] if (px < 60) { holes += Pits(b, 1, 560, 23, px, pit) + Pits(b, 2, 230, 91, px, pit); [branch] if (px < 9) holes += Pits(b, 0, 94, 53, px, pit) + Pits(b, 1, 37, 7, px, pit); }
    float3 bump = mul(((t0 - .45) * .34 * k.x + (t1 - .45) * .28 * k.y + (t2 - .45) * .2 * k.z) * w + holes * gPits, (float3x3)_ToBody); n = normalize(lerp(n, plain, (map ? .35 + .45 * saturate(1 - dot(plain, _SunDir) * 1.6) : 0) * w) + (bump - n * dot(bump, n)) * saturate(dot(plain, _SunDir) * 2.5)); /* low sun turns small bumps into black specks */
    if (map) n = normalize(n + _SunDir * max(0, .3 * saturate(dot(plain, _SunDir)) - dot(n, _SunDir)) * w); // the map exaggerates cliffs: by day even a slope turned away keeps the light its surroundings throw on it
    float tone = ((t0.g - .5) * .5 * k.x + (t1.r - .5) * .45 * k.y + (t2.r - .5) * .35 * k.z); float3 mean = ToLin(tex.SampleLevel(sampler_LinearRepeat, m, 9).rgb), tint = map ? lerp(mean, ToLin(a.rgb), .55) : alb; /* the map's patches are drawn for a distant eye and look like holes up close */ alb = lerp(alb, tint * clamp(1 + tone * 1.1, .7, 1.4), w) * clamp(1 + pit * gPits, .75, 1.3) * lerp(1, .1 + .9 * gShade, gPits);
}
