// Engine exhaust as light-emitting volumes. The same description draws the flame and lights whatever is near it.
struct Plume { float3 pos; float radius; float3 dir; float power; float3 core; float length; float3 edge; float spread; float diamonds, soot, seed, pad; };
StructuredBuffer<Plume> _Plumes; int _PlumeCount;
struct Puff { float3 pos; float radius; float density, heat, seed, age; };
StructuredBuffer<Puff> _Puffs; int _PuffCount;

// Light from each exhaust, treated as two lamps along its length: one at the bright base, one in the body.
float3 PlumeLamp(Plume p, int i, out float3 at) { at = p.pos + p.dir * (i ? p.length * .4 : p.radius * 2.5); return lerp(p.core, p.edge, i * .7) * p.power * p.radius * p.length * (i ? .5 : .35); }
