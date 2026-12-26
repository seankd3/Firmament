//@shader Firmament/Stone
//@pass Stone vs=StoneV ps=StoneP ztest=4 zwrite=1 cull=0 stencil=2 read=255 write=35 comp=8 op=2
#include "grass.hlsl"
StructuredBuffer<Blade> _Blades; float4x4 _GrassVP; float4 _StoneMode; // terrain gloss
struct V { float4 pos : SV_Position; float3 p : TEXCOORD0; float3 n : TEXCOORD1; float3 c : TEXCOORD2; };
// A cube split into 48 triangles and pushed onto a lumpy ellipsoid, different for every stone.
float3 Shape(float3 q, Blade b) { q = normalize(q); float s = b.width * 40; float l = sin(q.x * 3.1 + s) * sin(q.y * 2.7 + s * 1.7) * .22 + sin(q.z * 5.3 + s * 2.3) * sin(q.x * 4.1 - s) * .13; return q * float3(1, .62, .8 + .4 * frac(s)) * (1 + l); }
V StoneV(uint v : SV_VertexID, uint i : SV_InstanceID) {
    Blade b = _Blades[i]; uint t = v / 3, k = v % 3, face = t / 8, cellId = (t % 8) / 2, half_ = t & 1; float2 o = float2(cellId & 1, cellId >> 1); float2 A[6] = { {0,0},{1,0},{0,1}, {0,1},{1,0},{1,1} }; float2 uv = (o + A[half_ * 3 + k]) - 1; float sg = face & 1 ? -1 : 1; uint ax = face >> 1; float3 q = ax == 0 ? float3(sg, uv) : ax == 1 ? float3(uv.x, sg, uv.y) : float3(uv, sg);
    float3 x = Shape(q, b); float s, c; sincos(b.turn, s, c); float3 a = normalize(cross(b.up, abs(b.up.y) < .9 ? float3(0,1,0) : float3(1,0,0))), d = cross(b.up, a), e1 = a * c + d * s, e2 = cross(e1, b.up);
    float3 w = (e1 * x.x + b.up * x.y + e2 * x.z); V r; r.p = b.root + w * b.height; r.pos = mul(_GrassVP, float4(r.p, 1)); r.n = normalize(w); r.c = b.tint * (.75 + .25 * saturate(x.y + .6)); return r;
}
struct G { float4 a : SV_Target0; float4 b : SV_Target1; float4 c : SV_Target2; float d : SV_Target3; };
G StoneP(V i) { G g; float3 f = normalize(cross(ddy(i.p), ddx(i.p))); if (dot(f, i.n) < 0) f = -f; g.a = float4(i.c, 1); g.b = float4(.1, .1, .1, .22); g.c = float4(normalize(lerp(i.n, f, .7)) * .5 + .5, 1); g.d = i.pos.z; return g; }
