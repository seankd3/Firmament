//@shader Firmament/Grass
//@pass Blade vs=GrassV ps=GrassP ztest=4 zwrite=1 cull=0 stencil=32 read=255 write=35 comp=8 op=2
#include "grass.hlsl"
StructuredBuffer<Blade> _Blades; float4x4 _GrassVP; float4 _GrassWind; float _GrassPx; // xyz direction, w clock
struct V { float4 pos : SV_Position; float3 n : TEXCOORD0; float3 c : TEXCOORD1; float h : TEXCOORD2; float k : TEXCOORD3; float3 u : TEXCOORD4; }; // u: across, along, kind
// Four plants share these five triangles. The kind is the tens of the width: 0 grass, 1 daisy, 2 fern frond, 3 flower spike.
V GrassV(uint v : SV_VertexID, uint i : SV_InstanceID) {
    Blade b = _Blades[i]; float kind = floor(b.width / 10); b.width -= kind * 10; float2 K[7] = { {-1,0},{1,0},{-.8,.4},{.8,.4},{-.5,.75},{.5,.75},{0,1} }; uint X[15] = { 0,1,2, 2,1,3, 2,3,4, 4,3,5, 4,5,6 }; float2 k = K[X[v]]; float s, c; sincos(b.turn, s, c);
    float3 a = normalize(cross(b.up, abs(b.up.y) < .9 ? float3(0,1,0) : float3(1,0,0))), d = cross(b.up, a), side = a * c + d * s, fwd = cross(side, b.up); float px = b.width * _GrassPx / max(length(b.root), .1), wide = b.width / clamp(px, .2, 1), cover = smoothstep(.5, 2.6, px); float gust = sin(_GrassWind.w * 1.7 + dot(b.root, _GrassWind.xyz) * .55) * .5 + sin(_GrassWind.w * 4.3 + b.turn * 5) * .18;
    V o; float bend = k.y * k.y; float3 p, blow = _GrassWind.xyz * gust * .35 * b.height;
    if (kind == 1) { // a stem and an open face of petals
        float3 top = b.root + b.up * b.height + fwd * b.height * .22 + blow, face = normalize(b.up + fwd * .55); float2 q = k;
        if (v < 3) { p = v == 2 ? top : b.root + side * (v ? 1 : -1) * .004; k = float2(0, 2); } else if (v < 9) { float2 C[6] = { {-1,-1},{1,-1},{-1,1}, {-1,1},{1,-1},{1,1} }; q = C[v - 3]; p = top + (side * q.x + cross(face, side) * q.y) * wide; k = q; } else { p = b.root; k = 0; }
        o.n = v < 3 ? b.up : normalize(face + b.up * .5); o.c = v < 3 ? float3(.2, .3, .1) : b.tint; o.h = 1; o.k = 1;
    } else if (kind == 2) { // an arching frond, laid out from the crown of the plant
        float y = k.y, x = k.y < 1 ? sign(k.x) : 0; float3 lie = fwd * (.38 * y + .5 * y * y) + b.up * (1.75 * y - 1.05 * y * y); p = b.root + lie * b.height + side * x * wide + blow * bend * .4 - b.up * abs(x) * wide * .3; k = float2(x, y);
        o.n = normalize(b.up * 1.5 + fwd * (y - .3) + side * x * .3); o.c = b.tint * lerp(.7, 1.15, y); o.h = lerp(.55, 1, y); o.k = .6;
    } else if (kind == 3) { float x = k.y < 1 ? sign(k.x) : 0; p = b.root + b.up * k.y * b.height + side * x * wide + (fwd * .3 * b.height + blow * .8) * bend - b.up * bend * k.y * .14 * b.height; k = float2(x, k.y); o.n = normalize(b.up + fwd * .5 + side * x * .8); o.c = b.tint; o.h = lerp(.7, 1, k.y); o.k = .5; }
    else {
        p = b.root + b.up * k.y * b.height * (1 - bend * .12) + side * k.x * wide + fwd * (.32 + .2 * s) * bend * b.height + blow * bend;
        o.n = normalize(b.up * 1.4 + (fwd * .5 + side * k.x * .45) * cover); o.c = b.tint * lerp(1, lerp(.8, 1.25, k.y), cover); o.h = lerp(1, k.y, cover); o.k = cover; } // A blade thinner than a pixel cannot show its own shading without sparkling: widen it and let it take the lawn's.
    o.pos = mul(_GrassVP, float4(p, 1)); o.u = float3(k, kind); return o;
}
float Lum1(float3 c) { return dot(c, float3(.2126, .7152, .0722)); }
float H1(float x) { return frac(sin(x * 91.7) * 4375.5); }
struct G { float4 a : SV_Target0; float4 b : SV_Target1; float4 c : SV_Target2; float d : SV_Target3; };
G GrassP(V i) {
    G g; float2 p = i.u.xy;
    if (i.u.z > .5 && i.u.z < 1.5 && p.y < 1.5) { float r = length(p), an = atan2(p.y, p.x); if (r > .62 + .38 * abs(cos(an * 5))) discard; if (r < .3) i.c = float3(.85, .6, .1); else i.c *= .75 + .3 * r; }
    else if (i.u.z > 1.5 && i.u.z < 2.5) { // a fern: pairs of leaflets, each cut again into lobes, longest a third of the way up
        float w = abs(p.x), full = min(p.y * 5 + .12, 1) * pow(saturate(1.02 - p.y), .8), run = p.y * 21 - w * 2.2 + (p.x > 0 ? .5 : 0), s = frac(run) - .5, len = full * (.88 + .12 * H1(floor(run))), along = saturate(w / max(len, .02));
        float lobe = .75 + .25 * abs(sin(along * 22)), half_ = .46 * (1 - along * along) * lobe; if (w > .035 * (1.2 - p.y) && (w > len || abs(s) > half_)) discard;
        i.c *= (.72 + .5 * saturate(.5 - s) + .25 * along) * (abs(s) < .05 && w > .03 ? 1.2 : 1) * (.9 + .2 * abs(sin(along * 22 + 1.5))) * (.85 + .3 * H1(floor(run) + 9)); if (w < .03) i.c = float3(.2, .2, .08); i.n += float3(s, .3, s) * .5; }
    else if (i.u.z > 2.5) { float w = abs(p.x); if (p.y < .38) { if (w > .13) discard; i.c = float3(.2, .3, .1); } else { // a loose spire of small bells round a green stem, opening from the bottom up
        float y = (p.y - .38) / .62, bud = pow(1 - y, .6), run = y * 15 + .35 * w, row = floor(run), s = frac(run) - .5, lane = p.x * 1.9 / max(bud, .12) + (fmod(row, 2) < 1 ? 0 : .5) + (H1(row) - .5) * .25, col = floor(lane), x = frac(lane) - .5, h = H1(row * 7 + col * 3 + 1);
        float open = lerp(.54, .36, y) * (.8 + .35 * h), dx = x + (h - .5) * .2, dy = s + (H1(row + col * 5) - .5) * .25, r = length(float2(dx, dy * 1.15)) / open; bool stem = w < .07;
        if (w > bud * (.86 + .3 * h) || (r > 1 && !stem)) discard;
        if (r > 1) i.c = float3(.17, .27, .1); else { i.c *= lerp(1.35, .55, saturate(r * .4 + dy + .35)) * (.75 + .5 * h) * (1 - .3 * w); i.c = lerp(i.c, float3(.5, .45, .42) * Lum1(i.c) * 3, .3 * smoothstep(.25, .5, -dy) * (1 - y)); i.c = lerp(i.c, float3(.22, .3, .13), .6 * smoothstep(.75, 1, y));
            // each bell is rounded, folded down the middle, pale at the lip and dark in the throat
            float lx = dx / open, ly = dy * 1.15 / open; i.c *= (.78 + .4 * sqrt(saturate(1 - lx * lx))) * (1 - .3 * exp(-lx * lx * 60)) * (1 + .1 * sin(lx * 26)); i.c = lerp(i.c, i.c * 1.5 + .05, .7 * smoothstep(.62, .95, r) * step(ly, 0)); i.c *= 1 - .55 * exp(-((lx * lx) + (ly + .62) * (ly + .62)) * 16); i.n += float3(lx, ly, lx * .5) * .6; } } }
    g.a = float4(i.c, lerp(.7, 1, i.h)); g.b = lerp(float4(.05, .05, .05, .1), float4(.16, .17, .13, .42), i.k * (i.u.z > .5 ? .4 : 1)); g.c = float4(normalize(i.n) * .5 + .5, 1); g.d = i.pos.z; return g;
}
