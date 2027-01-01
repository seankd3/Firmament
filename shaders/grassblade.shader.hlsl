//@shader Firmament/Grass
//@pass Blade vs=GrassV ps=GrassP ztest=4 zwrite=1 cull=0 stencil=32 read=255 write=35 comp=8 op=2
#include "grass.hlsl"
StructuredBuffer<Blade> _Blades; float4x4 _GrassVP; float4 _GrassWind; float _GrassPx, _TreeFar; // xyz direction, w clock
struct V { float4 pos : SV_Position; float3 n : TEXCOORD0; float3 c : TEXCOORD1; float h : TEXCOORD2; float k : TEXCOORD3; float3 u : TEXCOORD4; }; // u: across, along, kind
// Four plants share these five triangles. The kind is the tens of the width: 0 grass, 1 daisy, 2 fern frond, 3 flower spike.
V GrassV(uint v : SV_VertexID, uint i : SV_InstanceID) {
    Blade b = _Blades[i + (_TreeFar > 0 ? NEAR_BLADES : 0)]; float kind = floor(b.width / 10); b.width -= kind * 10; float2 K[7] = { {-1,0},{1,0},{-.8,.4},{.8,.4},{-.5,.75},{.5,.75},{0,1} }; uint X[15] = { 0,1,2, 2,1,3, 2,3,4, 4,3,5, 4,5,6 }; float2 k = K[X[v]]; if (_TreeFar > 0) { k = v == 2 ? float2(0, 1) : float2(v ? 1 : -1, 0); b.width *= 1.3; } /* one triangle covering as much as the five */ float s, c; sincos(b.turn, s, c);
    float3 a = normalize(cross(b.up, abs(b.up.y) < .9 ? float3(0,1,0) : float3(1,0,0))), d = cross(b.up, a), side = a * c + d * s, fwd = cross(side, b.up); float px = b.width * _GrassPx / max(length(b.root), .1), wide = b.width / clamp(px, .2, 1), cover = smoothstep(.5, 2.6, px); float gust = sin(_GrassWind.w * 1.7 + dot(b.root, _GrassWind.xyz) * .55) * .5 + sin(_GrassWind.w * 4.3 + b.turn * 5) * .18;
    V o; float bend = k.y * k.y; float3 p, blow = _GrassWind.xyz * gust * .35 * b.height;
    if (kind == 1) { // a stem and an open face of petals
        float3 top = b.root + b.up * b.height + fwd * b.height * .22 + blow, face = normalize(b.up + fwd * .55); float2 q = k;
        if (v < 3) { p = v == 2 ? top : b.root + side * (v ? 1 : -1) * .004; k = float2(0, 2); } else if (v < 9) { float2 C[6] = { {-1,-1},{1,-1},{-1,1}, {-1,1},{1,-1},{1,1} }; q = C[v - 3]; p = top + (side * q.x + cross(face, side) * q.y) * wide; k = q; } else { p = b.root; k = 0; }
        o.n = v < 3 ? b.up : normalize(face + b.up * .5); o.c = v < 3 ? float3(.2, .3, .1) : b.tint; o.h = 1; o.k = 1;
    } else if (kind == 2) { // an arching frond, laid out from the crown of the plant
        float y = k.y, x = k.y < 1 ? sign(k.x) : 0, pose = frac(b.turn * 5.3); /* young fronds upright, old ones laid out */ float3 lie = fwd * (lerp(.28, .62, pose) * y + .5 * y * y) + b.up * (lerp(1.8, 1.25, pose) * y - lerp(.95, 1.12, pose) * y * y); p = b.root + lie * b.height + side * x * wide + blow * bend * .4 - b.up * abs(x) * wide * .3; k = float2(x, y);
        o.n = normalize(b.up * 1.5 + fwd * (y - .3) + side * x * .3); o.c = b.tint * lerp(.5, 1.4, smoothstep(0, .75, y)) * lerp(1, float3(1.16, 1.02, .82), smoothstep(.45, 1, y)); /* dark heart, light yellower tips */ o.h = lerp(.55, 1, y); o.k = .6;
    } else if (kind == 3) { // a flower spike: a rounded column, so it always shows its full width whichever way we look
        float x = k.y < 1 ? sign(k.x) : 0; float3 look = normalize(b.root), sd = normalize(cross(b.up, look) + 1e-4); p = b.root + b.up * k.y * b.height + (fwd * (.14 + .24 * frac(b.turn * 2.3)) * b.height + blow * .8) * bend - b.up * bend * k.y * (.06 + .12 * frac(b.turn * 4.1)) * b.height + sd * x * wide /* heavy heads curl over, each by its own amount */; k = float2(x, k.y);
        o.n = normalize(b.up * .55 - look * .75 + sd * x * .95); o.c = b.tint; o.h = lerp(.7, 1, k.y); o.k = .5; }
    else {
        p = b.root + b.up * k.y * b.height * (1 - bend * .12) + side * k.x * wide + fwd * (.32 + .2 * s) * bend * b.height + blow * bend;
        o.n = normalize(b.up * 1.4 + (fwd * .5 + side * k.x * .45) * cover); o.c = b.tint * lerp(1, lerp(.8, 1.25, k.y), cover); o.h = lerp(1, k.y, cover); o.k = cover; } // A blade thinner than a pixel cannot show its own shading without sparkling: widen it and let it take the lawn's.
    o.pos = mul(_GrassVP, float4(p, 1)); o.u = float3(k, kind + (kind > 1.5 ? frac(b.turn * 3.7) * .45 : 0)); return o;
}
float Lum1(float3 c) { return dot(c, float3(.2126, .7152, .0722)); }
float H1(float x) { return frac(sin(x * 91.7) * 4375.5); }
struct G { float4 a : SV_Target0; float4 b : SV_Target1; float4 c : SV_Target2; float d : SV_Target3; };
G GrassP(V i) {
    G g; float2 p = i.u.xy;
    if (i.u.z > .5 && i.u.z < 1.5 && p.y < 1.5) { float r = length(p), an = atan2(p.y, p.x); if (r > .62 + .38 * abs(cos(an * 5))) discard; if (r < .3) i.c = float3(.62, .4, .06) * (1.1 - r); else i.c *= .75 + .3 * r; }
    else if (i.u.z > 1.5 && i.u.z < 2.5) { // a fern: pairs of leaflets, each cut again into lobes, longest a third of the way up
        float own = frac(i.u.z) * 200, w = abs(p.x), full = min(p.y * 3.4 + .16, 1) * pow(saturate(1.015 - p.y), .7), run = p.y * 27 - w * 2.2 - w * w * 2.4 + (p.x > 0 ? .5 : 0) + own, s = frac(run) - .5, h = H1(floor(run)), len = full * (.82 + .2 * h), along = saturate(w / max(len, .02)); // leaflets sweep forward
        float cut = saturate(1.25 - fwidth(run) * 5), beat = along * lerp(34, 16, p.y) - abs(s) * 2.2, lobe = 1 - .72 * cut * pow(1 - abs(sin(beat)), 2.5), half_ = .47 * pow(1 - along, .5) * lerp(1, lobe, smoothstep(.02, .15, along)), rib = abs(s + .06 * along); /* each leaflet cut again into rounded teeth, matching on both sides with narrow cuts between, swept toward its tip; smooth where a pixel cannot show them */ if (w > .032 * (1.25 - p.y) && (w > len || abs(s) > half_)) discard;
        i.c *= (.66 + .5 * saturate(.5 - s) + .3 * along) * (.86 + .28 * h) * (rib < .05 && w > .03 ? 1.2 : 1) * lerp(1, .78 + .34 * abs(sin(beat)) - .12 * abs(s) * 2, cut) * lerp(1, 1.18, smoothstep(.7, 1, p.y)); if (w < .028 * (1.25 - p.y)) i.c = float3(.2, .19, .08); i.n += float3(s, .9, s) * .2; /* gently: a strong tilt turned half of every leaflet black in low sun */ }
    else if (i.u.z > 2.5) { float w = abs(p.x); if (p.y < .38) { if (w > .13) discard; i.c = float3(.2, .3, .1); } else { // a spire of small bells round a stem, opening from the bottom up: a front layer, and a darker one showing between
        float see_ = saturate(1.3 - fwidth(p.y) * 30); /* 1 where a pixel can show single petals */ float own = frac(i.u.z) * 200, y = (p.y - .38) / .62, bud = pow(1 - y, .5) * (.84 + .1 * sin(y * 23 + own) + .08 * sin(y * 51 + own * 1.7)), turn_ = asin(clamp(p.x / max(bud, .1), -1, 1)); float t1 = H1(floor(own) + 3), t2 = H1(floor(own) + 11); float3 base = i.c * lerp(float3(.95, .96, 1.06), float3(1.05, .99, .96), t1) * (.88 + .24 * t2); /* no two plants quite the same colour */ base = lerp(base, Lum1(base) * float3(1.5, 1.05, .7), .65 * smoothstep(.16 + .14 * t2, 0, y)); /* the lowest bells have faded */ bool hit = false; if (w > bud) discard;
        for (int L = 0; L < 2 && !hit; L++) {
            float run = y * 22 + L * .5 + .55 * w * w + .45 * sin(turn_ * 1.7 + own + y * 5) + .25 * sin(y * 19 + own), /* whorls that wander, no two spikes alike */ row = floor(run), s = frac(run) - .5, lane = turn_ * 1.5 + (fmod(row, 2) < 1 ? 0 : .5) + L * .37, col = floor(lane), x = frac(lane) - .5, h = H1(row * 7 + col * 3 + 1 + L * 40 + floor(own)); if (L == 0 && h < .14 * see_) continue; // here and there a bell has dropped
            float open = lerp(.58, .36, y) * (.62 + .6 * frac(h * 7.3)), lx = (x + (h - .5) * .16) / open, ly = (s + (H1(row + col * 5) - .5) * .2) * 1.05 / open, r = length(float2(lx, ly)); if (r > 1 || w > bud * (.72 + .28 * h + .2 * sqrt(saturate(1 - ly * ly)) - .2)) continue; hit = true; /* bells of different reach make a ragged edge */
            { float an = atan2(ly, lx), five = abs(cos(an * 2.5 + h * 6)); if (r > lerp(1, .72 + .28 * five, see_)) { hit = false; continue; } } // five petals to a bell
            float3 c = base * lerp(1.12, L ? .62 : 1.15, see_) * (.86 + .26 * h) * lerp(1.45, .8, saturate(.5 - ly * .5)); c *= (.8 + .35 * sqrt(saturate(1 - lx * lx))) * (1 - .22 * exp(-lx * lx * 50)); c = lerp(c, c * 1.55 + .03, .8 * smoothstep(.45, .95, r) * step(ly, 0)); c *= 1 - .6 * exp(-(lx * lx + (ly + .6) * (ly + .6)) * 14);
            i.c = lerp(c, float3(.24, .32, .13), .85 * smoothstep(.72 + .12 * t1, 1, y)); i.n = normalize(i.n) + float3(lx, ly, -lx * .5) * .6; i.c *= 1 - .3 * see_ * pow(w / max(bud, .1), 3); /* round: the sides turn from us and shade each other */ }
        if (!hit) { if (w > bud * .3) discard; i.c = lerp(base * .8, base * .4 + float3(.02, .04, .01), see_); } } }
    if (i.u.z < .5) { float x = p.x / max(1.02 - p.y * .75, .2), n_ = i.k; i.c *= lerp(1, (.8 + .3 * abs(x)) * (x > 0 ? 1.06 : .94) * (.94 + .1 * step(.5, frac(x * 3.5))), n_); i.c = lerp(i.c, Lum1(i.c) * float3(1.55, 1.2, .55), .55 * n_ * smoothstep(.72, 1, p.y)); } // folded along its rib, faintly veined, dry at the tip
    g.a = float4(i.c, lerp(.7, 1, i.h)); g.b = lerp(float4(.05, .05, .05, .1), float4(.16, .17, .13, .42), i.k * (i.u.z > .5 ? .4 : 1)); g.c = float4(normalize(i.n) * .5 + .5, 1); g.d = i.pos.z; return g;
}
