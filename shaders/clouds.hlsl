// Cloud density field, shared by the raymarch, sky lighting and ground shadows.
#include "noise.hlsl"
Texture3D<float4> _Base, _Detail; Texture2D<float4> _WeatherTex;
float4 _CloudA; // bottom, top, coverage, density
float4 _CloudB; // steps, history weight, cirrus amount, max distance
float3 _CloudTint; float3 _AmbUp, _AmbHz; float2 _Wind;
static float gFine = 1; // how much fine cloud detail this distance can show
static float gSunJit = .5; // where in each stretch towards the sun to look
static float gFar = 0; // how much of the coarser billows stands in for it from high up
float2 WeatherUv(float3 b) { return float2(FastAtan2(b.z, b.x) * (0.5 / PI) + .5, 1.0 - FastAcos(clamp(b.y, -1, 1)) * (1.0 / PI)); }

float Density(float3 bp, float h, float lod, bool detail, out float hf) {
    hf = saturate((h - _CloudA.x) / (_CloudA.y - _CloudA.x));
    float3 dir = normalize(bp); float4 w = _WeatherTex.SampleLevel(sampler_LinearRepeat, WeatherUv(dir), 0);
    float cov = saturate((w.r - (1 - _CloudA.z)) / max(_CloudA.z, .01));
    if (cov <= 0) return 0;
    float peak = lerp(.2, 1, w.g * saturate(cov * 1.4)); if (hf >= peak * 1.1) return 0; /* above anything that can grow here */
    float3 q = bp + float3(_Wind.x, 0, _Wind.y);
    // Every cloud climbs to its own height, so systems have towers and valleys that the sun can carve.
    float2 big2 = _Base.SampleLevel(sampler_LinearRepeat, q.zxy / 31000 + .37, 0).rg; float climb = smoothstep(.25, .8, big2.x);
    float top = peak * lerp(.45, 1.1, climb); if (hf >= top) return 0;
    float shape = saturate(hf / .06) * saturate((top - hf) / (top * .5));
    float4 n = _Base.SampleLevel(sampler_LinearRepeat, q / 9200, 0);
    float base = Remap(n.r, n.g * .625 + n.b * .25 + n.a * .125 - 1, 1, 0, 1);
    // Two scales of the same volume break up repetition and give towers and gaps inside each system.
    base = lerp(base, big2.x, .3);
    float d = Remap(base * shape, 1 - cov * .82, 1, 0, 1) * lerp(.4, 1, cov);
    d = lerp(d, shape * smoothstep(.35, 1, cov) * .4, saturate(lod)); // beyond noise resolution the weather map carries the look
    if (d > 0) { // without the fine noise its average still erodes the cloud, so nothing changes size where detail ends
        float f = .5; if (gFar > 0) { float3 dn = saturate((_Detail.SampleLevel(sampler_LinearRepeat, q.yzx / 6900 + .19, 0).rgb - .5) * 1.5 + .5); float big = _Base.SampleLevel(sampler_LinearRepeat, q.zxy / 47000 + .61, 0).g; // clumps of many sizes, not one
            f = lerp(.5, saturate((1 - (dn.r * .42 + dn.g * .34 + dn.b * .24)) * .75 + (1 - big) * .75 - .22), gFar); }
        if (detail && gFine > 0) { float f0 = f; // Two turned copies at unrelated sizes: one alone repeats every kilometre and shows as woven cloth from above.
        float3 q1 = float3(q.x * .8 + q.z * .6, q.y, q.z * .8 - q.x * .6), q2 = float3(q.x * .28 - q.z * .96, q.y, q.x * .96 + q.z * .28); float3 dn = saturate((_Detail.SampleLevel(sampler_LinearRepeat, q1 / 980 + n.gba * .35, 0).rgb * .5 + _Detail.SampleLevel(sampler_LinearRepeat, q2 / 1637 + n.agb * .35, 0).rgb * .5 - .5) * 1.35 + .5); f = dn.r * .625 + dn.g * .25 + dn.b * .125; f = lerp(f0, lerp(1 - f, f, saturate(hf * 6)), gFine); }
        d = Remap(d, f * .45 * (1 - saturate(lod * 2)), 1, 0, 1);
    }
    d *= lerp(1, smoothstep(0, .45, d) * .8, gFar); // thin rims, so distant systems fray instead of ending like cut paper
    return saturate(d * 1.9) * _CloudA.w * lerp(.6, 1.3, hf);
}
float SunOd(float3 bp, float3 sb, float h, float smu, float lod) {
    bool far = gFar > .5; float od = 0, t = 0, st = far ? 170 : 55, x;
    for (int i = 0; i < (far ? 3 : 5); i++) { float m = t + st * gSunJit; float3 p = bp + sb * m; float hh = HeightAt(h, smu, m); if (hh > _CloudA.y) break; od += Density(p, hh, lod, i < 2, x) * st; t += st; st *= far ? 2.7 : 2.2; }
    return od;
}
