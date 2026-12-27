// Engine exhaust as light-emitting volumes. The same description draws the flame and lights whatever is near it.
struct Plume { float3 pos; float radius; float3 dir; float power; float3 core; float length; float3 edge; float spread; float diamonds, soot, seed, haze; };
StructuredBuffer<Plume> _Plumes; int _PlumeCount;
struct Puff { float3 pos; float radius; float density, heat, seed, age; };
StructuredBuffer<Puff> _Puffs; int _PuffCount;

float4 _PlasmaA, _PlasmaB, _PlasmaC; // centre, radius; airflow direction, strength; nose distance, tail length, heat 0..1, clock
float3 PlasmaColor(float u) { float3 mild = float3(.85, .9, 1.05); float3 hot = lerp(float3(1.7, 1.0, .5), float3(1.35, .3, .08), saturate(u)); return lerp(mild, lerp(hot, float3(.75, .22, .8), saturate(u - 1) * .7), _PlasmaC.z); }

// Light from each exhaust, treated as two lamps along its length: one at the bright base, one in the body.
float3 PlumeLamp(Plume p, int i, out float3 at) { at = p.pos + p.dir * (i ? p.length * .4 : p.radius * 2.5); return lerp(p.core, p.edge, i * .7) * p.power * p.radius * p.length * (i ? .5 : .35); }
