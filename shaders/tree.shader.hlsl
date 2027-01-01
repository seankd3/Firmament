//@shader Firmament/Tree
//@pass Tree vs=TreeV ps=TreeP ztest=4 zwrite=1 cull=0 stencil=32 read=255 write=35 comp=8 op=2
//@pass Shadow vs=TreeS ps=ShadowP ztest=4 zwrite=1 cull=0
#include "grass.hlsl"
StructuredBuffer<Blade> _Blades; float _GrassPx, _TreeFar; // 1 while drawing the distant trees, which sit in the second part of the buffer and use a third of the cards
#define NEAR 4096
 float4x4 _GrassVP, _SunVP; float4 _GrassWind;
struct V { float4 pos : SV_Position; float3 n : TEXCOORD0; float3 c : TEXCOORD1; float4 u : TEXCOORD2; float3 o : TEXCOORD3; }; // o.z: how squarely the card faces us; u: card coordinates, kind, distance; o: shelter, seed
float H(float2 p) { p = frac(p * float2(.1031, .1130)); p += dot(p, p.yx + 33.33); return frac((p.x + p.y) * p.x); }
float N(float2 p) { float2 i = floor(p), f = p - i; f = f * f * (3 - 2 * f); return lerp(lerp(H(i), H(i + float2(1, 0)), f.x), lerp(H(i + float2(0, 1)), H(i + 1), f.x), f.y); }
// Three kinds of tree, every one 200 triangles: cards of foliage on a trunk, cut to leaves in the pixel shader.
// Kinds of card: 0 bark, 1 clump of leaves, 2 needle branch, 3 palm frond, 4 dark heart of a conifer.
struct Leaf { float3 q, n, flat; /* the card's own plane */ float3 mid; // where it is fixed
    float2 uv; float kind, shade; float3 dye; };
Leaf Part(uint t, uint k, float seed, uint species) {
    bool twin = t >= 200; if (twin) t -= 200; // close by, every bough of a conifer is crossed by a second, narrower one, so it has a body from any side
    if (_TreeFar > 0) { uint j = t >> 1; j = j < 27 ? j * 3 + 1 + (j % 3 == 1 ? 1 : 0) : j < 30 ? 90 + (j - 27) * 2 : 96 + (j - 30); t = j * 2 + (t & 1); }
    static const float2 C[6] = { {-1,-1}, {1,-1}, {-1,1}, {-1,1}, {1,-1}, {1,1} }; Leaf l = (Leaf)0; bool done = false; l.n = float3(0, 1, 0); l.dye = 1; float2 c = C[(t & 1) * 3 + k]; uint m = t >> 1; float sn, cs; float r1 = H(float2(m + 1, seed * 91)), r2 = H(float2(m * 3 + 7, seed * 57)), r3 = H(float2(m * 5 + 2, seed * 33));
    l.uv = c;
    if (species == 1) { // round crown: six billows of leaves
        if (m < 90) {
            uint b = m % 6, j = m / 6; float3 mid = float3((frac(seed * 7) - .5) * .1, .76, (frac(seed * 13) - .5) * .1); float R = .165 + .05 * frac(seed * 5); if (b > 0) { float a = b * 1.2566 + seed * 6.283; sincos(a, sn, cs); float y = H(float2(b, seed * 13)); float o_ = H(float2(b + 4, seed * 19)), out_ = .13 + .13 * o_ + .05 * (1 - y); mid = float3(cs * out_, .4 + .3 * y, sn * out_); R = .11 + .08 * H(float2(b + 9, seed * 7)); } /* boughs of uneven height, reach and size */
            float y1 = 1 - 2 * (j + .5) / 15, w = sqrt(1 - y1 * y1); sincos(j * 2.39996 + b, sn, cs); float3 dir = float3(cs * w, y1, sn * w), at = mid + dir * R * float3(1.15, .8, 1.15) * (.6 + .55 * r1 * r1);
            float3 f = normalize(dir * .45 + float3(r1, r2, r3) - .5), ax = normalize(cross(f, abs(f.y) < .9 ? float3(0,1,0) : float3(1,0,0))), ay = cross(f, ax); l.q = at + (ax * c.x + ay * c.y) * (.082 + .05 * r2) - f * dot(c, c) * .014 /* cupped, not flat */; l.kind = 1; l.flat = f; l.mid = at;
            l.n = normalize(dir * .8 + (at - float3(0, .52, 0)) * 2.2 + float3(0, .25, 0)); l.shade = saturate(.12 + .85 * length(at - float3(0, .48, 0)) / .34 * (.55 + .45 * dir.y)); l.dye = lerp(float3(.8, .85, .8), float3(1.25, 1.12, .8), r3 * .6 + saturate(dir.y) * .4); done = true;
        }
        if (!done) { m -= 90; if (m < 6) { sincos((m + (c.x > 0)) * 1.0472, sn, cs); float y = c.y > 0, w = lerp(.03, .014, y); l.q = float3(cs * w, y * .56, sn * w); l.n = float3(cs, 0, sn); l.shade = .75; done = true; }
        if (!done && m < 10) { float a = (m - 6) * 1.7 + seed * 6.283; sincos(a, sn, cs); float y = c.y > 0; l.q = float3(cs * .17 * y, .3 + .24 * y, sn * .17 * y) + float3(-sn, .4, cs) * c.x * lerp(.011, .004, y); l.n = float3(-sn, .3, cs); l.shade = .6; done = true; } }
    } else if (species == 2) { // palm
        if (!twin && t < 160) { // sixteen fronds: young ones stand up from the heart, old ones hang against the trunk
            uint fr = m / 5, s = m % 5; float a = fr * 2.39996 + seed * 6.283, y = (s + (c.y > 0)) / 5.0, age = frac(fr * .618 + seed), rise = lerp(1.45, -.55, age * age * .35 + age * .65), len = .27 + .09 * H(float2(fr, seed * 5)); sincos(a, sn, cs); float3 out_ = float3(cs, 0, sn), side = float3(-sn, 0, cs); float x0 = .11 * sin(seed * 9), roll = (H(float2(fr + 3, seed * 11)) - .5) * .9;
            l.q = float3(x0, .84, 0) + out_ * len * (y - .16 * y * y * (1.4 - rise)) + float3(0, len * (rise * y - (.62 + .42 * max(rise, 0)) * y * y), 0) + (side * .95 + float3(0, roll * c.x > 0 ? roll * .5 : roll * .3, 0) - float3(0, .38 * abs(c.x), 0)) * c.x * .07; l.uv = float2(c.x, y); l.n = normalize(float3(cs * .3, 1, sn * .3) + side * c.x * .45); l.kind = 3; l.mid = float3(x0, .84, 0) + out_ * len * .5; l.shade = lerp(.6, 1, y) * lerp(1, .72, age); l.dye = lerp(float3(1.12, 1.08, .8), float3(1.05, .92, .72), age); if (age > .93) l.dye = float3(1.12, .8, .62); /* the oldest have gone brown */ done = true;
        }
        if (twin) { done = m < 90; uint s = m / 10, h = m % 10; sincos((h + (c.x > 0)) * .6283185, sn, cs); float y = (s + (c.y > 0)) / 9.0, w = lerp(.0165, .0105, sqrt(y)) * (1 + .5 * exp(-y * 26)); /* ten sides, from the cards other trees give to boughs */ l.q = float3(cs * w + .11 * sin(seed * 9) * y * y, y * .85, sn * w); l.n = float3(cs, 0, sn); l.uv = float2(c.x, y); l.kind = 5; l.shade = .95; l.dye = float3(1.05, 1.05, 1.12); }
    } else { // conifer: ninety drooping branches round a dark heart
        if (m < 90) {
            float f = (m + .5) / 90, y = lerp(.1, .96, pow(f, .85)), len = lerp(.25, .04, f) * (.8 + .4 * r1), roll = (r2 - .5) * 1.7, u = c.y * .5 + .5; sincos(m * 2.39996 + seed * 6.283, sn, cs); float3 d = float3(cs, -.18 - .3 * (1 - f) + r3 * .16, sn), side = normalize(float3(-sn, 0, cs) + float3(0, roll, 0)); if (twin) { side = normalize(cross(d, side)); len *= .93; }
            l.q = float3(0, y, 0) + d * len * u + side * c.x * (len * (twin ? .3 : .5) + .008) - float3(0, abs(c.x) * len * .1 * u, 0); l.flat = normalize(cross(d, side)); l.mid = float3(0, y, 0) + d * len * .4; l.uv = float2(c.x, u); l.kind = 2; l.n = normalize(float3(cs, .55, sn) + side * c.x * .25); l.shade = lerp(.34, 1, u * u) * lerp(.8, 1, f); l.dye = lerp(.95, 1.45, r3) * (twin ? (c.x * side.y > 0 ? 1.15 : .84) : 1) /* lit above, dark below */ * lerp(float3(.8, .92, 1.05), float3(1.02, 1, .86), u); done = true;
        }
        if (!done) { m -= 90; if (m < 6) { sincos((m + (c.x > 0)) * 1.0472, sn, cs); float y = c.y > 0, w = lerp(.022, .002, y); l.q = float3(cs * w, y * .95, sn * w); l.n = float3(cs, 0, sn); l.shade = .7; done = true; }
        if (!done && m < 10) { uint s = t - 192; sincos((s + (k == 2)) * .7854, sn, cs); l.q = k == 0 ? float3(0, .93, 0) : float3(cs * .055, .13, sn * .055); l.n = float3(cs, .3, sn); l.kind = 4; l.shade = .4; done = true; } }
    }
    if (!done || (twin && (species == 1 || m >= 90))) l.kind = -1; return l;
}
void Frame(Blade b, out float3 a, out float3 d) { float3 e = normalize(cross(b.up, abs(b.up.y) < .9 ? float3(0,1,0) : float3(1,0,0))), g = cross(b.up, e); float s, c; sincos(b.turn, s, c); a = e * c + g * s; d = cross(a, b.up); }
V TreeV(uint v : SV_VertexID, uint i : SV_InstanceID) {
    Blade b = _Blades[i + (_TreeFar > 0 ? NEAR : 0)]; float fold = floor(b.width / 4) / 63; b.width -= floor(b.width / 4) * 4; if (fold > .99) return (V)0; /* we are inside the trunk: only its shadow shows */ fold = smoothstep(0, .95, fold); uint species = (uint)b.width; float seed = frac(b.width); Leaf l = Part(v / 3, v % 3, seed, species); V r = (V)0; float3 a = 0, d = 0; Frame(b, a, d);
    if (_TreeFar > 0 && l.kind > .5 && l.kind < 2.5) l.q = l.mid + (l.q - l.mid) * (l.kind < 1.5 ? 1.62 : float3(1.4, 1.75, 1.4)); // fewer cards, larger, for the same fullness
    // Foliage about to touch the lens draws back into its stem, a whole card at a time.
    if (l.kind > .5 && l.kind < 3.5) { float3 m = b.root + (a * l.mid.x + b.up * l.mid.y + d * l.mid.z) * b.height; float k = smoothstep(.7, 2.4, length(m)) * (1 - fold); if (l.kind < 2.5) { float3 fw = a * l.flat.x + b.up * l.flat.y + d * l.flat.z; k *= smoothstep(.1, .42, abs(dot(fw, normalize(m)))); } /* and a card seen edge on, which is only a streak, folds away */ l.q = lerp(l.mid, l.q, k); }
    if (l.kind == 4) l.q.xz *= (1 - fold) * smoothstep(16, 60, length(b.root)); // the dark heart only fills gaps seen from afar
    if (l.kind == 0 || l.kind == 5) l.q.xz += l.n.xz * max(0, .85 * length(b.root) / (_GrassPx * b.height) - .01); /* a far trunk never thins below a pixel, or its crown would float */
    float sway = sin(_GrassWind.w * .9 + b.turn * 7 + dot(b.root, _GrassWind.xyz) * .05) * .012, flutter = l.kind > 0 && l.kind < 4 ? sin(_GrassWind.w * 3.1 + l.q.x * 40 + l.q.z * 33 + b.turn) * .0022 : 0;
    float3 w = b.root + (a * l.q.x + b.up * (l.q.y + flutter) + d * l.q.z) * b.height + _GrassWind.xyz * sway * l.q.y * l.q.y * b.height * 2; r.pos = l.kind < 0 ? float4(0, 0, 0, 1) : mul(_GrassVP, float4(w, 1)); r.n = normalize(a * l.n.x + b.up * l.n.y + d * l.n.z);
    r.c = l.kind == 0 || l.kind == 5 ? (species == 2 ? float3(.27, .236, .196) : float3(.175, .158, .14)) * l.dye * l.shade : (species == 0 ? lerp(b.tint, dot(b.tint, float3(.3, .6, .1)) * float3(.98, 1.03, .8), .45) * 1.12 : b.tint) * l.dye * lerp(.58, 1.1, l.shade); r.u = float4(l.uv, l.kind, length(w)); float3 fl = a * l.flat.x + b.up * l.flat.y + d * l.flat.z; r.o = float3(l.shade, l.kind == 5 ? seed : seed + (v / 6) * .137, /* bark runs on from card to card */ dot(l.flat, l.flat) > 0 ? abs(dot(fl, normalize(w))) : 1); return r;
}
struct Sh { float4 pos : SV_Position; };
Sh TreeS(uint v : SV_VertexID, uint i : SV_InstanceID) { // the sun map is too coarse for leaves, so cards shrink to let the right share of light through
    Sh o; Blade b = _Blades[i + (_TreeFar > 0 ? NEAR : 0)]; b.width -= floor(b.width / 4) * 4; Leaf l = Part(v / 3, v % 3, frac(b.width), (uint)b.width); float3 a = 0, d = 0; Frame(b, a, d); if (_TreeFar > 0 && l.kind > .5 && l.kind < 2.5) l.q = l.mid + (l.q - l.mid) * 1.5; if (l.kind == 1) { l.q = lerp(float3(0, .56, 0), l.q, .94); if ((v / 6) % 5 < 2) l.kind = -1; } float4 at = mul(_SunVP, float4(b.root + (a * l.q.x + b.up * l.q.y + d * l.q.z) * b.height, 1)); o.pos = l.kind < 0 ? float4(0, 0, 0, 1) : at; return o; }
float ShadowP(Sh i) : SV_Target { return i.pos.z; }
struct G { float4 a : SV_Target0; float4 b : SV_Target1; float4 c : SV_Target2; float d : SV_Target3; };
G TreeP(V i, bool face : SV_IsFrontFace) {
    G g; float2 p = i.u.xy, fine_ = fwidth(p); float kind = i.u.z, near = saturate(1.7 - i.u.w / 130); bool crisp = H(i.pos.xy + 11) < near; float sd = i.o.y; float3 n = i.n;
    if (kind > .5 && kind < 1.5) {
        if (crisp) { // Two layers of leaves at odd angles. A leaf is kept or left out whole, so no edge cuts through one, and all point outward.
            bool hit = false; for (int k = 0; k < 3 && !hit; k++) {
                float ca = k == 1 ? .8 : k ? .42 : .94, sa = k == 1 ? -.6 : k ? .907 : .34, S = k == 1 ? 8.6 : k ? 7.8 : 9.6; float2 off = sd * 17 + k * 7.3, q = float2(p.x * ca + p.y * sa, p.y * ca - p.x * sa) * S + off; float odd = .5 * fmod(abs(floor(q.y)), 2); q.x += odd;
                float2 id = floor(q), f = q - id - .5, jit = (float2(H(id + 5 + k), H(id + 19 + k)) - .5) * .4; float h = H(id + 3 + k * 31); f += jit; float2 m = (id + .5 - jit - float2(odd, 0) - off) / S, at = float2(m.x * ca - m.y * sa, m.y * ca + m.x * sa); /* the leaf's own middle, back on the card */
                if (length(at) + (h - .5) * .45 + .12 * sin(atan2(at.y, at.x) * 5 + sd * 50) > .74) continue; float2 way = normalize(at + (float2(h, frac(h * 7)) - .5) * .7); way = float2(way.x * ca + way.y * sa, way.y * ca - way.x * sa); f = float2(dot(f, way), dot(f, float2(-way.y, way.x)));
                float w = .27 * (1 - f.x * f.x / .42) * (1 - .35 * f.x); if (abs(f.x) < .64 && abs(f.y) < w) { hit = true; i.c *= (.86 - .19 * k + .36 * h) * (abs(f.y) < .025 ? 1.15 : 1) * (f.y > 0 ? 1.06 : .94); n += (float3(h, frac(h * 7), frac(h * 13)) - .5) * .7; } }
            if (!hit) discard; }
        else if (length(p) + (N(p * 3.1 + sd * 40) - .5) * .8 > .84) discard;
        else if (N(p * 5 + sd * 29) < .3) discard;
    } else if (kind > 1.5 && kind < 2.5) {
        float w = abs(p.x), full = (1 - p.y * .8) * saturate(p.y * 7 + .25); float tw_ = p.y * 11 - w * 2.4 + (p.x > 0 ? 40 : 0); if (w > full * (.3 + .7 * H(float2(floor(tw_), floor(sd * 50))) * (1 - .55 * abs(frac(tw_) - .5) * 2))) discard; /* boughs are ragged, no two sides alike */
        if (crisp) { float blur = saturate((fine_.y * 13 + fine_.x * 3.4) * 2.2 - .4), run = p.y * 13 - w * (2.6 + 1.6 * N(float2(p.y * 4 + sd * 31, 7))) + sd + (N(float2(p.y * 6 + sd * 19, p.x * 2.5)) - .5) * 1.3, /* twigs crowd and part, never a comb */ s = frac(run), twig = abs(s - .45), needle = H(floor(float2(run * 1.0 + (p.x > 0 ? 50 : 0), w * 34 + (s > .45 ? .5 : 0)))), bare = saturate(1 - w / max(full, .05)); if (w > .045 && twig > lerp(.15 + (.24 + .2 * needle) * (.4 + .6 * bare), .6, blur)) discard; if (blur > .3 && H(i.pos.xy + 3) < .3 * blur * saturate(w * 3)) discard; /* merged twigs still let some sky through */ float shut = max(saturate(i.u.w / 7 - 1), saturate(fine_.x * 46 * 1.6 - .35)); /* needles thinner than a pixel merge instead of breaking into dots */ if (i.u.w < 14 && w > .045 && twig > .04) { // close by, single needles: each its own length, lean and green, tapering to a point
            float side_ = s > .45 ? 1 : 0, row = w * 46 - twig * (13 + 5 * H(float2(floor(run), side_))), id = floor(row), h = H(float2(id + side_ * 71, floor(run) * 3 + 5)), x = abs(frac(row) - .5 + (h - .5) * .3), reach = (.2 + .24 * h) * (.55 + .45 * bare), tip = saturate(twig / reach);
            if (x > lerp(.46 * (1 - tip * tip) + .05, .6, shut)) discard; i.c *= lerp(.72 + .55 * h + .25 * tip, 1, shut); n += lerp(float3(h - .5, .3 * tip, .5 - x) * .8, 0, shut); } /* close by, single needles */ /* side twigs, each fringed with needles of uneven length */ i.c *= .72 + .6 * needle * saturate(twig * 4) + .25 * (1 - bare); n += float3(s - .4, .2, p.x) * .3; }
    } else if (kind > 2.5 && kind < 3.5) {
        float w = abs(p.x), full = sqrt(saturate(sin(3.1416 * (p.y * .86 + .12)))); if (w > full || p.y < .05 && w > .1) discard;
        float run = p.y * 30 - w * 5.5 - w * w * 2 + sd + (p.x > 0 ? .5 : 0), s = frac(run) - .5, h = H(float2(floor(run), p.x > 0 ? 3 : 8)), see_ = saturate(1.6 - fwidth(run) * 1.25), along = w / (full * (.74 + .26 * h)); // long narrow leaflets swept toward the tip, no two the same length
        if (w > .05 && see_ > 0 && (along > 1 || abs(s) > lerp(.62, .43 * sqrt(saturate(1.02 - along * along)) + .03, see_))) discard;
        i.c *= 1.22 * lerp(1, (.72 + .42 * h) * (s > 0 ? 1.1 : .9), see_) * (w < .05 ? 1.35 : 1); n += float3(s, 0, h - .5) * .5 * see_;
    } else if (kind > 4.5) { float turn_ = atan2(i.n.z, i.n.x), high = p.y * 4 + sd * 3, run = high * 15 + 1.5 * N(float2(cos(turn_) * 1.6 + 9, sin(turn_) * 1.6 + high * 6)) + .8 * N(float2(cos(turn_) * 4 + 30, sin(turn_) * 4 + high * 19)), ring = frac(run), see_ = saturate(1.5 - fwidth(run) * 2.2);
        float bark = N(float2(cos(turn_) * 7 + high * 3, sin(turn_) * 7 + high * 46)) * .5 + N(float2(cos(turn_) * 19, sin(turn_) * 19 + high * 130)) * .5 * see_ + .25 * (1 - see_); i.c *= (.66 + .62 * bark) * lerp(1, .8 + .24 * smoothstep(0, .22, ring) * smoothstep(1.02, .8, ring), see_); n.y += (bark - .5) * .3 * see_; n.xz += (bark - .5) * .25 * see_; } /* old leaf scars, close together and worn */
    else if (kind < .5) i.c *= .7 + .6 * N(float2(atan2(i.n.z, i.n.x) * 6, i.u.y * 9 + sd * 30));
    g.a = float4(i.c, lerp(kind > 1.5 && kind < 2.5 ? .55 : .68, 1, i.o.x)); g.b = float4(.07, .075, .06, kind < .5 || kind > 4.5 ? .1 : .18); g.c = float4(normalize(n) * .5 + .5, 1); g.d = i.pos.z; return g;
}
