float3 Hash3(float3 p) { p = frac(p * float3(.1031, .1030, .0973)); p += dot(p, p.yxz + 33.33); return frac((p.xxy + p.yxx) * p.zyx); }
float3 Wrap(float3 p, float n) { return p - n * floor(p / n); }
float Perlin(float3 p, float per) {
    float3 i = floor(p), f = p - i, u = f * f * f * (f * (f * 6 - 15) + 10); float r = 0;
    for (int k = 0; k < 8; k++) { float3 o = float3(k & 1, (k >> 1) & 1, k >> 2); float3 g = Hash3(Wrap(i + o, per) + 7.3) * 2 - 1; float3 w = lerp(1 - u, u, o); r += w.x * w.y * w.z * dot(g, f - o); }
    return r;
}
float Worley(float3 p, float per) {
    float3 i = floor(p), f = p - i; float d = 9;
    for (int z = -1; z <= 1; z++) for (int y = -1; y <= 1; y++) for (int x = -1; x <= 1; x++) { float3 o = float3(x, y, z), q = o + Hash3(Wrap(i + o, per) + 1.7) - f; d = min(d, dot(q, q)); }
    return 1 - saturate(sqrt(d));
}
float PerlinFbm(float3 p, float per, int oct) { float a = .5, s = 0; for (int i = 0; i < oct; i++) { s += a * Perlin(p, per); p *= 2; per *= 2; a *= .5; } return s; }
float WorleyFbm(float3 p, float per) { return Worley(p, per) * .625 + Worley(p * 2, per * 2) * .25 + Worley(p * 4, per * 4) * .125; }
float Remap(float v, float a, float b, float c, float d) { return c + (saturate((v - a) / (b - a))) * (d - c); }
