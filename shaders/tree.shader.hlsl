//@shader Firmament/Tree
//@pass Tree vs=TreeV ps=TreeP ztest=4 zwrite=1 cull=0 stencil=32 read=255 write=35 comp=8 op=2
//@pass Shadow vs=TreeS ps=ShadowP ztest=4 zwrite=1 cull=0
#include "grass.hlsl"
StructuredBuffer<Blade> _Blades; float4x4 _GrassVP, _SunVP; float4 _GrassWind;
struct V { float4 pos : SV_Position; float3 n : TEXCOORD0; float3 c : TEXCOORD1; float o : TEXCOORD2; float4 q : TEXCOORD3; };
// A conifer: six drooping tiers with ragged rims over a trunk. 72 triangles of needles and 12 of bark.
V TreeV(uint v : SV_VertexID, uint i : SV_InstanceID) {
    Blade b = _Blades[i]; uint t = v / 3, k = v % 3; float3 a = normalize(cross(b.up, abs(b.up.y) < .9 ? float3(0,1,0) : float3(1,0,0))), d = cross(b.up, a), q, n; V r; float sway = sin(_GrassWind.w * .9 + b.turn * 7 + dot(b.root, _GrassWind.xyz) * .05) * .012;
    if (t < 72) {
        uint tier = t / 12, s = t % 12; float f = tier / 6.0, top = lerp(.42, 1.02, f), low = lerp(.13, .8, f), rad = lerp(.24, .055, f) * (.85 + .3 * frac(b.width * 7 + tier * .37)), an = (s + (k == 2 ? 1 : 0)) * .5236 + tier * .9 + b.turn; uint edge = (s + (k == 2 ? 1 : 0)) & 1;
        float sn, cs; sincos(an, sn, cs); if (k == 0) { q = float3(0, top, 0); n = float3(cs, 1, sn); r.o = .55; } else { float w = rad * (edge ? .68 : 1); q = float3(cs * w, low - (edge ? 0 : .035), sn * w); n = float3(cs, .45, sn); r.o = edge ? .6 : 1; }
        r.c = b.tint * lerp(.62, 1.15, r.o) * lerp(.8, 1.15, f);
    } else {
        uint s = (t - 72) / 2, h = (t - 72) & 1; float an = (s + (h ? (k == 0 ? 0 : 1) : (k == 1 ? 1 : 0))) * 1.0472, y = h ? (k == 1 ? 0 : 1) : (k == 2 ? 1 : 0); if (h && k == 0) y = 1; float sn, cs; sincos(an, sn, cs); q = float3(cs * lerp(.026, .012, y), y * .4, sn * lerp(.026, .012, y)); n = float3(cs, 0, sn); r.c = float3(.2, .15, .11); r.o = .6;
    }
    float3 w = b.root + (a * q.x + b.up * q.y + d * q.z) * b.height + _GrassWind.xyz * sway * q.y * q.y * b.height * 2; r.pos = mul(_GrassVP, float4(w, 1)); r.n = normalize(a * n.x + b.up * n.y + d * n.z); r.q = float4(q, t < 72 ? length(w) : -1); return r;
}
struct Sh { float4 pos : SV_Position; };
Sh TreeS(uint v : SV_VertexID, uint i : SV_InstanceID) { Sh o; Blade b = _Blades[i]; V t = TreeV(v, i); float3 a = normalize(cross(b.up, abs(b.up.y) < .9 ? float3(0,1,0) : float3(1,0,0))), d = cross(b.up, a); o.pos = mul(_SunVP, float4(b.root + (a * t.q.x + b.up * t.q.y + d * t.q.z) * b.height, 1)); return o; }
float ShadowP(Sh i) : SV_Target { return i.pos.z; }
float H(float2 p) { p = frac(p * float2(.1031, .1130)); p += dot(p, p.yx + 33.33); return frac((p.x + p.y) * p.x); }
float N(float2 p) { float2 i = floor(p), f = p - i; f = f * f * (3 - 2 * f); return lerp(lerp(H(i), H(i + float2(1, 0)), f.x), lerp(H(i + float2(0, 1)), H(i + 1), f.x), f.y); }
struct G { float4 a : SV_Target0; float4 b : SV_Target1; float4 c : SV_Target2; float d : SV_Target3; };
G TreeP(V i) {
    G g;
    if (i.q.w > 0) { // needles: sprays that hang down the tiers, ragged where a tier ends, melting into plain colour far away
        float near = saturate(1.5 - i.q.w / 260), an = atan2(i.q.z, i.q.x); float s = N(float2(an * 17, i.q.y * 34)) * .6 + N(float2(an * 41 + 9, i.q.y * 85)) * .4; if (near > 0 && s < (i.o - .72) * 2.1 * near) discard;
        i.c *= lerp(1, .5 + s * 1.05, near); i.o *= lerp(1, .55 + s * .6, near); i.n += (float3(s, N(float2(an * 23 + 40, i.q.y * 50)), 1 - s) - .5) * 1.1 * near;
    } g.a = float4(i.c, i.o); g.b = float4(.1, .11, .09, .3); g.c = float4(normalize(i.n) * .5 + .5, 1); g.d = i.pos.z; return g; }
