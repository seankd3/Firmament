// Shared layout, camera reconstruction and the planet atmosphere model. Distances are metres.
// All positions are relative to the camera; the planet centre is at -_Up * (_R + _CamH).
#define PI 3.14159265359
SamplerState sampler_LinearClamp, sampler_LinearRepeat, sampler_PointClamp;
float4 _Size;        // full-res width, height, 1/w, 1/h
float4 _Low;         // low-res target width, height, 1/w, 1/h
float4 _ZP;          // 1/eye = z*x + y
float3 _RayO, _RayX, _RayY; // world ray with unit view depth = O + X*u + Y*v
float3 _Up, _SunDir;
float _R, _CamH, _AtmH, _SunE;
float3 _RayB; float _RayHs;
float3 _MieB; float _MieHs;
float3 _MieA; float _MieG;
float3 _OzB; float _OzC, _OzW;
float3 _Ground;
float4x4 _ToBody;    // world direction to planet-fixed direction
float3 _BodyCam;     // unit planet-fixed camera direction
float3 _BodyUp, _BodySun; // planet-fixed up and sun directions
float _Time, _Frame, _HasBody, _Ocean;
Texture2D<float4> _TransLut, _MsLut;

float2 PxToUv(uint2 p, float4 s) { return (p + 0.5) * s.zw; }
float3 Ray(float2 uv) { return _RayO + _RayX * uv.x + _RayY * uv.y; }
float EyeDepth(float z) { return 1.0 / (z * _ZP.x + _ZP.y); }
float3 ToLin(float3 c) { return pow(max(c, 0), 2.2); }
float3 ToGam(float3 c) { return pow(max(c, 0), 1 / 2.2); }
float Lum(float3 c) { return dot(c, float3(.2126, .7152, .0722)); }
float FastAcos(float x) { float a = abs(x), r = (-0.0187293 * a + 0.0742610) * a - 0.2121144; r = (r * a + 1.5707288) * sqrt(saturate(1 - a)); return x >= 0 ? r : PI - r; }
float FastAtan2(float y, float x) { float ax = abs(x), ay = abs(y), a = min(ax, ay) / max(max(ax, ay), 1e-12), s = a * a; float r = ((-0.0464964749 * s + 0.15931422) * s - 0.327622764) * s * a + a; if (ay > ax) r = 1.57079637 - r; if (x < 0) r = 3.14159274 - r; return y < 0 ? -r : r; }
float Ign(float2 p, float f) { p += 5.588238 * fmod(f, 64); return frac(52.9829189 * frac(dot(p, float2(.06711056, .00583715)))); }

// Height above sea level at distance t along a ray, written to avoid subtracting planet-sized squares.
float HeightAt(float h0, float mu, float t) {
    float a = _R + h0, k = 2 * _R * h0 + h0 * h0 + 2 * a * t * mu + t * t;
    return k / (sqrt(max(_R * _R + k, 0)) + _R);
}
// Near and far distance to the sphere at height h; x > y means a miss.
float2 HitSphere(float h0, float mu, float h) {
    float a = _R + h0, b = a * mu, c = (h0 - h) * (2 * _R + h0 + h), d = b * b - c;
    if (d < 0) return float2(1, -1);
    d = sqrt(d);
    float q = b > 0 ? -b - d : -b + d; // stable root
    float r = abs(q) > 1e-6 ? c / q : 0;
    return float2(min(q, r), max(q, r));
}
void Medium(float h, out float3 sR, out float3 sM, out float3 ext) {
    float dR = exp(-max(h, 0) / _RayHs), dM = exp(-max(h, 0) / _MieHs), dO = max(0, 1 - abs(h - _OzC) / _OzW);
    float edge = saturate((_AtmH - h) / (_AtmH * .15));
    sR = _RayB * dR * edge; sM = _MieB * dM * edge;
    ext = sR + sM + _MieA * dM * edge + _OzB * dO;
}
float2 LutUv(float h, float mu) { // square-root spacing keeps detail at the horizon
    float hor = -sqrt(max(0, 1 - pow(_R / (_R + max(h, 0)), 2)));
    float x = mu > hor ? .5 + .5 * sqrt(saturate((mu - hor) / (1 - hor))) : .5 - .5 * sqrt(saturate((hor - mu) / (1 + hor)));
    return float2(x, sqrt(saturate(h / _AtmH)));
}
float3 SunTrans(float h, float mu) {
    if (h >= _AtmH) { float2 g = HitSphere(h, mu, 0); return g.x <= g.y && g.x > 0 ? 0 : 1; } // a miss comes back as x > y
    float2 uv = LutUv(h, mu);
    return _TransLut.SampleLevel(sampler_LinearClamp, uv, 0).rgb;
}
float3 MultiScat(float h, float mu) { return _MsLut.SampleLevel(sampler_LinearClamp, float2(mu * .5 + .5, sqrt(saturate(h / _AtmH))), 0).rgb; }
float PhaseR(float c) { return .0596831 * (1 + c * c); }
float PhaseHG(float c, float g) { float g2 = g * g; return .0795775 * (1 - g2) / pow(max(1 + g2 - 2 * g * c, 1e-4), 1.5); }

// Single plus multiple scattering toward the camera, and transmittance, between two distances.
void Scatter(float3 dir, float t0, float t1, int steps, float jit, out float3 L, out float3 T) {
    L = 0; T = 1;
    if (_HasBody <= 0) return;
    float mu = dot(dir, _Up), cs = dot(dir, _SunDir), sunUp = dot(_SunDir, _Up);
    float2 a = HitSphere(_CamH, mu, _AtmH);
    t0 = max(t0, a.x); t1 = min(t1, a.y);
    if (a.x > a.y || t1 <= t0) return;
    float pR = PhaseR(cs), pM = PhaseHG(cs, _MieG);
    float prev = t0;
    for (int i = 0; i < steps; i++) {
        float f = (i + 1.0) / steps; float t = t0 + (t1 - t0) * (_CamH < _AtmH ? f * f : f);
        float dt = t - prev, m = prev + dt * lerp(.3, .7, jit);
        prev = t;
        float h = HeightAt(_CamH, mu, m), r = _R + h;
        float smu = ((_R + _CamH) * sunUp + m * cs) / r;
        float3 sR, sM, e; Medium(h, sR, sM, e);
        float3 st = exp(-e * dt);
        float3 S = SunTrans(h, smu) * (sR * pR + sM * pM) + MultiScat(h, smu) * (sR + sM);
        L += T * (S - S * st) / max(e, 1e-9);
        T *= st;
    }
    L *= _SunE;
}
