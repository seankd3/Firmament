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
    float3 lie = map ? plain : n; /* the slope the land really has */ float lod = max(0, log2(px * _MapWidth / (2 * PI * _R)) - .4); float4 a, nm; [branch] if (lod < 1) { a = Curved(tex, m, 0); nm = Curved(nrm, m, 0); } else { a = tex.SampleLevel(sampler_LinearRepeat, m, lod); nm = nrm.SampleLevel(sampler_LinearRepeat, m, lod); }
    float2 s = float2(nm.r * nm.a, nm.g) * 2 - 1; float3 e = normalize(cross(float3(0,1,0), d)), no = cross(d, e); if (map) n = normalize(lerp(n, normalize(mul(d + (-e * s.x + no * s.y) * 2.1, (float3x3)_ToBody)), w)); // Rock the map is too coarse to hold: hills, ridges and rubble, each fading out where a pixel can no longer show it.
    float3 b = d * _R; float3 k = saturate(1.6 - px / float3(2600, 700, 170)); float3 t0 = _Base.SampleLevel(sampler_LinearRepeat, b / 52000, 0).rga, t1 = _Base.SampleLevel(sampler_LinearRepeat, b.zxy / 13000 + .3, 0).rga, t2 = _Base.SampleLevel(sampler_LinearRepeat, b.yzx / 3300 + .7, 0).rga;
    float pit = 0; gUp = d; gSun = mul((float3x3)_ToBody, _SunDir); gShade = 1; float3 holes = Pits(b, 0, 17000, 11, px, pit) + Pits(b, 1, 7300, 37, px, pit) + Pits(b, 2, 3100, 71, px, pit) + Pits(b, 0, 1300, 5, px, pit);
    [branch] if (px < 60) { holes += Pits(b, 1, 560, 23, px, pit) + Pits(b, 2, 230, 91, px, pit); [branch] if (px < 9) holes += Pits(b, 0, 94, 53, px, pit) + Pits(b, 1, 37, 7, px, pit); }
    // Broken rock and old rubble between the craters, from hillocks down to boulders: each size shows only while a pixel can hold it.
    float rough_ = 0; float3 rub = 0; [branch] if (px < 60) { float2 kr = saturate(1.7 - px / float2(38, 9)) * smoothstep(float2(120, 30), float2(700, 160), gAway); float4 r0 = _Base.SampleLevel(sampler_LinearRepeat, b / 1150 + .13, max(0, log2(px * 128 / 1150))), r1 = _Base.SampleLevel(sampler_LinearRepeat, b.zxy / 270 + .57, max(0, log2(px * 128 / 270))), r2 = _Base.SampleLevel(sampler_LinearRepeat, b.yzx / 1730 + .4, max(0, log2(px * 128 / 1730)));
        rub = ((r0.rga - .5) * .4 + (r2.arg - .5) * .2) * kr.x + (r1.rga - .5) * .36 * kr.y; rough_ = (r0.r + r2.r - 1) * .3 * kr.x + (r1.r - .5) * .32 * kr.y; /* mixed at unrelated sizes: one alone shows its cells, like cobbles */
        // Boulders and broken ledges: noise folded at its middle has sharp crests, as rock has and dunes do not.
        [branch] if (px < 7) { float ks = saturate(1.7 - px / 4) * smoothstep(12, 70, gAway); float4 r3 = _Base.SampleLevel(sampler_LinearRepeat, b / 83 + .29, max(0, log2(px * 128 / 83))), r4 = _Base.SampleLevel(sampler_LinearRepeat, b.zxy / 191 + .71, max(0, log2(px * 128 / 191))); float3 fold = (abs(r3.rga - .5) + abs(r4.gar - .5)) * 2 - .3; float field_ = smoothstep(.42, .62, r1.g * .6 + r4.r * .4); /* in fields, with smooth dust between */ rub += fold * .3 * ks * field_; rough_ += (fold.x - .1) * .4 * ks * field_; } }
    float3 bump = mul(((t0 - .45) * .34 * k.x + (t1 - .45) * .28 * k.y + (t2 - .45) * .2 * k.z) * w + (holes + rub) * gPits, (float3x3)_ToBody); n = normalize(lerp(n, plain, (map ? .35 + .45 * saturate(1 - dot(plain, _SunDir) * 1.6) : 0) * w) + (bump - n * dot(bump, n)) * saturate(dot(lie, _SunDir) * 2.5)); /* low sun turns small bumps into black specks */
    n = normalize(n + _SunDir * max(0, .35 * saturate(dot(lie, _SunDir)) - dot(n, _SunDir)) * gPits); // nor may a bump on a sunlit slope go black: crater shadows are drawn apart
    if (map) n = normalize(n + _SunDir * max(0, .3 * saturate(dot(plain, _SunDir)) - dot(n, _SunDir)) * w); // the map exaggerates cliffs: by day even a slope turned away keeps the light its surroundings throw on it
    float tone = ((t0.g - .5) * .5 * k.x + (t1.r - .5) * .45 * k.y + (t2.r - .5) * .35 * k.z); float3 mean = ToLin(tex.SampleLevel(sampler_LinearRepeat, m, 9).rgb), tint = map ? lerp(mean, ToLin(a.rgb), .55) : alb; /* the map's patches are drawn for a distant eye and look like holes up close */ alb = lerp(alb, tint * clamp(1 + tone * 1.1, .7, 1.4), w) * clamp(1 + (pit + rough_) * gPits, .7, 1.35) * lerp(1, .1 + .9 * gShade, gPits);
}

// Water leaves its mark on every slope that has weather: gullies that run downhill and branch as they shrink. After the idea of Rune Skovbo
// Johansen's erosion filter (blog.runevision.com, 2026), written afresh for shading: stripes laid along the slope in jittered cells, each size
// steered by the ones above it. Nothing flows and nothing is stored, so it costs the same anywhere on a world.
float2 Stripes(float3 q, float3 across) { // cosine: ridge to crease; sine: which side of one we are on
    float3 i = floor(q), f = q - i, u = f * f * (3 - 2 * f); float2 v = 0;
    for (int k = 0; k < 8; k++) { float3 o = float3(k & 1, (k >> 1) & 1, k >> 2), w = lerp(1 - u, u, o); float sn, cs; sincos(dot(f - o - (Hash3(i + o + 3.1) - .5) * .7, across) * 5.6, sn, cs); v += w.x * w.y * w.z * float2(cs, sn); }
    float l = length(v); return v * min(1, 2 * l) / max(l, 1e-4);
}
// b: where, n: the lie of the land, up: straight up, all in the planet's frame. Returns the new normal; carve: -1 in a crease, 1 on a ridge.
float3 Gullies(float3 b, float3 n, float3 up, float px, float away, out float carve) {
    carve = 0; float3 down = n - up * dot(n, up); float steep = length(down) / max(dot(n, up), .2), mask = 1 - saturate(1 - (steep - .1) * 2.2); mask = 1 - (1 - mask) * (1 - mask); if (mask <= .03) return n;
    float3 flow = down / max(length(down), 1e-4) * max(steep, .35), bend = 0; float cell = 1500, strength = .34, sum = 0;
    for (int o = 0; o < 6; o++, cell *= .47, strength *= .9) {
        float k = saturate(1.8 - px * 9 / cell) * smoothstep(.35, 1.1, away / cell); if (px * 5 > cell || mask < .04) break; float3 across = normalize(cross(up, flow)); float2 s = Stripes(b / cell, across);
        bend += across * s.y * strength * mask * k; carve += s.x * mask * k * (o < 1 ? .5 : .8); sum += o < 1 ? .5 : .8; flow += across * clamp(s.y * 3, -1, 1) * strength * .9;
        float side = saturate(abs(s.y)), next = 1 - (1 - side) * (1 - side); mask = (1 - pow(1 - saturate(mask), 1.5)) * lerp(.35, 1, next); // smaller ones start on the flanks, never across a ridge
    }
    carve /= max(sum, 1); return normalize(n + bend * min(1, steep * 2.2));
}
