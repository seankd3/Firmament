// Cloud density field, shared by the raymarch, sky lighting and ground shadows.
#include "noise.hlsl"
Texture3D<float4> _Base, _Detail; Texture2D<float4> _WeatherTex;
float4 _CloudA; // bottom, top, coverage, density
float4 _CloudB; // steps, history weight, cirrus amount, max distance
float3 _CloudTint; float3 _AmbUp, _AmbHz; float2 _Wind;
float2 WeatherUv(float3 b) { return float2(atan2(b.z, b.x) / (2 * PI) + .5, asin(clamp(b.y, -1, 1)) / PI + .5); }

float Density(float3 bp, float h, float lod, bool detail, out float hf) {
    hf = saturate((h - _CloudA.x) / (_CloudA.y - _CloudA.x));
    float3 dir = normalize(bp); float4 w = _WeatherTex.SampleLevel(sampler_LinearRepeat, WeatherUv(dir), 0);
    float cov = saturate((w.r - (1 - _CloudA.z)) / max(_CloudA.z, .01));
    if (cov <= 0) return 0;
    float top = lerp(.28, 1, w.g * saturate(cov * 1.4));
    float shape = saturate(hf / .09) * saturate((top - hf) / (top * .55));
    if (shape <= 0) return 0;
    float3 q = bp + float3(_Wind.x, 0, _Wind.y);
    float4 n = _Base.SampleLevel(sampler_LinearRepeat, q / 11000, 0);
    float b = Remap(n.r, 1 - (n.g * .625 + n.b * .25 + n.a * .125), 1, .0, 1) * .5 + n.r * .75;
    float d = saturate(Remap(b * shape, 1 - cov * .92, 1, 0, 1)) ;
    // Beyond noise resolution the weather map carries the look.
    d = lerp(d, shape * cov * cov * .55, saturate(lod));
    if (detail && d > 0) {
        float3 dn = _Detail.SampleLevel(sampler_LinearRepeat, q / 1300 + n.gba * .12, 0).rgb; float f = dn.r * .625 + dn.g * .25 + dn.b * .125;
        f = lerp(f, 1 - f, saturate(hf * 7)); d = Remap(d, f * .38 * (1 - saturate(lod * 2)), 1, 0, 1);
    }
    return d * _CloudA.w * lerp(.55, 1.25, hf);
}
float SunOd(float3 bp, float3 sb, float h, float smu, float lod) {
    float od = 0, t = 0, st = 55, x;
    for (int i = 0; i < 6; i++) { float m = t + st * .5; float3 p = bp + sb * m; float hh = HeightAt(h, smu, m); if (hh > _CloudA.y) break; od += Density(p, hh, lod, i < 2, x) * st; t += st; st *= 1.9; }
    return od;
}
