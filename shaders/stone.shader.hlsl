//@shader Firmament/Stone
//@pass Stone vs=StoneV ps=StoneP ztest=4 zwrite=1 cull=2 stencil=2 read=255 write=35 comp=8 op=2
#include "grass.hlsl"
StructuredBuffer<Blade> _Blades; float4x4 _GrassVP; float4 _StoneMode; // terrain gloss
struct V { float4 pos : SV_Position; float3 p : TEXCOORD0; float3 n : TEXCOORD1; float3 c : TEXCOORD2; float3 q : TEXCOORD3; float bed : TEXCOORD4; };
// A cube split into 48 triangles and pushed onto a lumpy ellipsoid, different for every stone.
// A broken plate of layered rock: a ragged outline with steep sides, stepped where beds have come away.
float3 Plate(float3 q, float s) {
    float y = clamp(q.y * 1.6, -1, 1); q.y = 0; q = normalize(q + float3(1e-4, 0, 0)) * min(length(q) * 1.5, 1); for (int k = 0; k < 7; k++) { float an = k * .8976 + frac(sin(k * 41.3 + s) * 4375.5) * .8, sn, cs; sincos(an, sn, cs); float3 a = float3(cs, 0, sn); q -= a * max(dot(q, a) - (.5 + .38 * frac(sin(k * 17.1 + s * 3) * 917.3)), 0); }
    q *= 1 - .1 * floor((y * .5 + .5) * 3 + frac(s)) * frac(s * 2.3); return float3(q.x * 1.25, y * (.17 + .1 * frac(s * 5.1)), q.z * (.8 + .4 * frac(s))); }
float3 Lump(float3 q, Blade b) { float s = b.width * 40; float l = sin(q.x * 3.1 + s) * sin(q.y * 2.7 + s * 1.7) * .22 + sin(q.z * 5.3 + s * 2.3) * sin(q.x * 4.1 - s) * .13; q *= 1 + l * .6;
    // Real rocks break along flat faces in every direction: cut the lump with nine planes that differ from stone to stone.
    for (int k = 0; k < 9; k++) { float3 a = frac(sin(float3(k * 12.99 + s, k * 78.23 + s * 1.7, k * 37.72 + s * 2.3)) * 43758.5) * 2 - 1; a = normalize(a + float3(0, k < 2 ? 1.6 : 0, 0)); q -= a * max(dot(q, a) - (.62 + .2 * frac(s * (k + 1.37))), 0); }
    float slab = frac(s * 1.7) > .7 ? .45 : .85; return q * float3(1.15, slab, .9 + .4 * frac(s)); }
float3 Shape(float3 q, Blade b) { q = normalize(q); [branch] return b.width > 5 ? Plate(q, (b.width - 10) * 40) : Lump(q, b); }
V StoneV(uint v : SV_VertexID, uint i : SV_InstanceID) {
    Blade b = _Blades[i]; uint t = v / 3, k = v % 3, face = t / 8, cellId = (t % 8) / 2, half_ = t & 1; uint ax = face >> 1; if (((ax == 1) ? 1u : 0u) != (face & 1u)) k = k == 1 ? 2 : k == 2 ? 1 : 0; float2 o = float2(cellId & 1, cellId >> 1); float2 A[6] = { {0,0},{1,0},{0,1}, {0,1},{1,0},{1,1} }; float2 uv = (o + A[half_ * 3 + k]) - 1; float sg = face & 1 ? -1 : 1; float3 q = ax == 0 ? float3(sg, uv) : ax == 1 ? float3(uv.x, sg, uv.y) : float3(uv, sg);
    float3 x = Shape(q, b); float s, c; sincos(b.turn, s, c); float3 a = normalize(cross(b.up, abs(b.up.y) < .9 ? float3(0,1,0) : float3(1,0,0))), d = cross(b.up, a), e1 = a * c + d * s, e2 = cross(e1, b.up);
    float3 w = (e1 * x.x + b.up * x.y + e2 * x.z); V r; r.p = b.root + w * b.height; r.pos = mul(_GrassVP, float4(r.p, 1)); r.n = normalize(w); r.c = b.tint * (.75 + .25 * saturate(x.y + .6)); r.q = x * (1 + b.height) + frac(b.width) * 31; r.bed = b.width > 5 ? x.y : -9; return r;
}
struct G { float4 a : SV_Target0; float4 b : SV_Target1; float4 c : SV_Target2; float d : SV_Target3; };
float H3(float3 p) { p = frac(p * .3183 + .1); p *= 17; return frac(p.x * p.y * p.z * (p.x + p.y + p.z)); }
float N3(float3 p) { float3 i = floor(p), f = p - i; f = f * f * (3 - 2 * f); return lerp(lerp(lerp(H3(i), H3(i + float3(1,0,0)), f.x), lerp(H3(i + float3(0,1,0)), H3(i + float3(1,1,0)), f.x), f.y), lerp(lerp(H3(i + float3(0,0,1)), H3(i + float3(1,0,1)), f.x), lerp(H3(i + float3(0,1,1)), H3(i + 1), f.x), f.y), f.z); }
G StoneP(V i) { G g; float g1 = N3(i.q * 5), g2 = N3(i.q * 17), g3 = N3(i.q * 47); i.c *= .72 + .3 * g1 + .22 * g2 + .16 * g3; i.n += (float3(g2, g3, g1) - .5) * .55; if (i.bed > -5) { float side = 1 - abs(normalize(cross(ddy(i.q), ddx(i.q))).y), lay = N3(float3(i.bed * 13 + N3(i.q * 1.3) * 2.6 + g1 * .7, i.q.xz * .35)); i.c *= lerp(1.06, .66 + .5 * smoothstep(.3, .58, lay), side); /* beds of uneven thickness that swell and pinch out */ } float3 f = normalize(cross(ddy(i.p), ddx(i.p))); if (dot(f, i.n) < 0) f = -f; g.a = float4(i.c, 1); g.b = float4(.1, .1, .1, .22); g.c = float4(normalize(lerp(i.n, f, .7)) * .5 + .5, 1); g.d = i.pos.z; return g; }
