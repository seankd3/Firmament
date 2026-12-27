//@shader Firmament/Grass
//@pass Blade vs=GrassV ps=GrassP ztest=4 zwrite=1 cull=0 stencil=32 read=255 write=35 comp=8 op=2
#include "grass.hlsl"
StructuredBuffer<Blade> _Blades; float4x4 _GrassVP; float4 _GrassWind; float _GrassPx; // xyz direction, w clock
struct V { float4 pos : SV_Position; float3 n : TEXCOORD0; float3 c : TEXCOORD1; float h : TEXCOORD2; float k : TEXCOORD3; };
V GrassV(uint v : SV_VertexID, uint i : SV_InstanceID) {
    Blade b = _Blades[i]; float2 K[7] = { {-1,0},{1,0},{-.8,.4},{.8,.4},{-.5,.75},{.5,.75},{0,1} }; uint X[15] = { 0,1,2, 2,1,3, 2,3,4, 4,3,5, 4,5,6 }; float2 k = K[X[v]]; float s, c; sincos(b.turn, s, c);
    float3 a = normalize(cross(b.up, abs(b.up.y) < .9 ? float3(0,1,0) : float3(1,0,0))), d = cross(b.up, a), side = a * c + d * s, fwd = cross(side, b.up); bool flower = b.width < 0; b.width = abs(b.width); float px = b.width * _GrassPx / max(length(b.root), .1), wide = b.width / clamp(px, .2, 1), cover = smoothstep(.5, 2.6, px); float gust = sin(_GrassWind.w * 1.7 + dot(b.root, _GrassWind.xyz) * .55) * .5 + sin(_GrassWind.w * 4.3 + b.turn * 5) * .18;
    if (flower) wide *= k.y > .7 && k.y < .8 ? 5.5 : .8; // thin stem, broad head
    float bend = k.y * k.y; float3 p = b.root + b.up * k.y * b.height * (1 - bend * .12) + side * k.x * wide + (fwd * (.32 + .2 * s) + _GrassWind.xyz * gust * .35) * bend * b.height;
    V o; o.pos = mul(_GrassVP, float4(p, 1)); // A blade thinner than a pixel cannot show its own shading without sparkling: widen it and let it take the lawn's.
    o.n = normalize(b.up * 1.4 + (fwd * .5 + side * k.x * .45) * cover); o.c = flower ? lerp(float3(.16, .24, .08), b.tint, smoothstep(.45, .7, k.y)) : b.tint * lerp(1, lerp(.8, 1.25, k.y), cover); o.h = lerp(1, k.y, cover); o.k = cover; return o;
}
struct G { float4 a : SV_Target0; float4 b : SV_Target1; float4 c : SV_Target2; float d : SV_Target3; };
G GrassP(V i) { G g; g.a = float4(i.c, lerp(.7, 1, i.h)); g.b = lerp(float4(.05, .05, .05, .1), float4(.16, .17, .13, .42), i.k); g.c = float4(normalize(i.n) * .5 + .5, 1); g.d = i.pos.z; return g; }
