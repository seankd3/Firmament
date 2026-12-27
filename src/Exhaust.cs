using System;
using System.Collections.Generic;
using UnityEngine;

namespace Firmament
{
    /// <summary>Turns firing engines into light-emitting volumes, and their blast into drifting smoke.</summary>
    public class Exhaust
    {
        public struct Plume { public Vector3 Pos; public float Radius; public Vector3 Dir; public float Power; public Vector3 Core; public float Length; public Vector3 Edge; public float Spread, Diamonds, Soot, Seed, Pad; }
        public struct Puff { public Vector3 Pos; public float Radius, Density, Heat, Seed, Age; }
        class Smoke { public Vector3d Body; public Vector3 Vel; public float Age, Life, Size, Grow, Thick, Heat, Seed; }

        public const int MaxPlumes = 32, MaxPuffs = 72;
        public readonly ComputeBuffer Plumes = new ComputeBuffer(MaxPlumes, 80), Puffs = new ComputeBuffer(MaxPuffs, 32);
        public int PlumeCount, PuffCount;
        readonly Plume[] plumes = new Plume[MaxPlumes]; readonly Puff[] puffs = new Puff[MaxPuffs];
        readonly List<Smoke> smoke = new List<Smoke>(); readonly Dictionary<Renderer, bool> hidden = new Dictionary<Renderer, bool>();
        readonly System.Random rnd = new System.Random(7); float nextScan, spawnDue, trailDue;
        CelestialBody body; int stockAero = -1; float padScan;
        public Vector4 PlasmaA, PlasmaB, PlasmaC;

        // Stock already works out how hard the air is hitting; only its picture is replaced.
        void Entry(Vector3 cam)
        {
            PlasmaB = Vector4.zero; var v = FlightGlobals.ActiveVessel; StockEntry(v == null || v.srf_velocity.magnitude < 200); if (v == null) return;
            Vector3 vel = v.srf_velocity; if (vel.magnitude < 200) return;
            double rho = v.atmDensity; float heat = Mathf.Clamp01((vel.magnitude - 1000) / 700), flux = (float)(rho * Math.Pow(vel.magnitude / 1000, 3)), power = Mathf.Clamp01(flux * 9) * heat + Mathf.Clamp01((float)(rho * .9)) * Mathf.Clamp01(1 - Mathf.Abs((float)v.mach - 1.15f) * 3.2f) * .06f;
            if (power < .003f) return;
            Vector3 flow = -vel.normalized, c = v.CoM; float side = .4f, nose = .4f; foreach (var p in v.parts) { Vector3 q = p.transform.position - c; float along = Vector3.Dot(q, flow); side = Mathf.Max(side, (q - flow * along).magnitude + .7f); nose = Mathf.Max(nose, -along + .9f); }
            PlasmaA = new Vector4(c.x - cam.x, c.y - cam.y, c.z - cam.z, side); PlasmaB = new Vector4(flow.x, flow.y, flow.z, power); PlasmaC = new Vector4(nose, (nose + side) * Mathf.Lerp(3, 9, heat), heat, Time.time % 100);
        }

        struct Look { public Vector3 Core, Edge; public float Power, Length, Soot, Diamonds; }

        static Look LookOf(ModuleEngines e)
        {
            bool solid = false, air = false, xenon = false, ox = false, mono = false;
            foreach (var p in e.propellants) { solid |= p.name == "SolidFuel"; air |= p.name == "IntakeAir"; xenon |= p.name == "XenonGas" || p.name == "ArgonGas"; ox |= p.name == "Oxidizer"; mono |= p.name == "MonoPropellant"; }
            if (xenon) return new Look { Core = new Vector3(.55f, .8f, 1.6f), Edge = new Vector3(.12f, .3f, 1.1f), Power = 2.2f, Length = 1.3f };
            if (solid) return new Look { Core = new Vector3(1.5f, 1.05f, .55f), Edge = new Vector3(1.2f, .42f, .1f), Power = 13, Length = 1.25f, Soot = .55f, Diamonds = .15f };
            if (air) return new Look { Core = new Vector3(.8f, .75f, 1f), Edge = new Vector3(.9f, .38f, .2f), Power = 2.6f, Length = .6f, Diamonds = .9f };
            if (mono) return new Look { Core = new Vector3(.9f, .9f, .95f), Edge = new Vector3(.35f, .4f, .5f), Power = .8f, Length = .6f };
            if (!ox) return new Look { Core = new Vector3(.75f, .8f, 1.2f), Edge = new Vector3(.35f, .22f, .75f), Power = 2.4f, Length = 1.2f, Diamonds = .4f };
            return new Look { Core = new Vector3(1.35f, 1.05f, .78f), Edge = new Vector3(1.15f, .4f, .12f), Power = 8, Length = 1, Soot = .06f, Diamonds = .8f };
        }

        public void Update(CelestialBody b, Vector3d centre, QuaternionD rot, Vector3 cam, Vector3 up)
        {
            if (b != body) { smoke.Clear(); body = b; }
            Entry(cam); PlumeCount = 0; float dt = Mathf.Min(Time.deltaTime, .1f); bool scan = Time.unscaledTime > nextScan; if (scan) nextScan = Time.unscaledTime + .5f;
            if (Time.unscaledTime > padScan) { padScan = Time.unscaledTime + 5; foreach (var r in UnityEngine.Object.FindObjectsOfType<ParticleSystemRenderer>()) if (r.name.StartsWith("PadSmoke") && !hidden.ContainsKey(r)) { hidden[r] = r.forceRenderingOff; r.forceRenderingOff = true; } }
            spawnDue += dt; trailDue += dt; bool blast = spawnDue > .09f, trail = trailDue > .16f; if (blast) spawnDue = 0; if (trail) trailDue = 0; bool usedTrail = false, usedBlast = false;
            QuaternionD inv = QuaternionD.Inverse(rot);
            foreach (var v in FlightGlobals.VesselsLoaded)
            {
                float atm = (float)(v.staticPressurekPa / 101.325);
                foreach (var part in v.parts) foreach (PartModule m in part.Modules)
                {
                    if (!(m is ModuleEngines e) || e.thrustTransforms == null) continue;
                    if (scan) Hide(part);
                    if (!e.EngineIgnited || e.finalThrust <= .01f || e.maxThrust <= 0) continue;
                    var k = LookOf(e); int count = Mathf.Max(1, e.thrustTransforms.Count); float level = Mathf.Clamp01(e.finalThrust / e.maxThrust), radius = Mathf.Clamp(.0235f * Mathf.Sqrt(e.maxThrust / count), .05f, 2.5f);
                    for (int i = 0; i < e.thrustTransforms.Count && PlumeCount < MaxPlumes; i++)
                    {
                        var t = e.thrustTransforms[i]; float spread = .018f + .42f * Mathf.Exp(-atm * 9), len = radius * k.Length * Mathf.Lerp(24, 62, Mathf.Exp(-atm * 6)) * (.45f + .55f * level);
                        plumes[PlumeCount++] = new Plume { Pos = t.position - cam, Dir = t.forward, Radius = radius, Length = len, Spread = spread, Core = k.Core, Edge = k.Edge, Power = k.Power * (.35f + .65f * level), Soot = k.Soot * Mathf.Clamp01(atm * 3), Diamonds = k.Diamonds * Mathf.Clamp01(atm * 4), Seed = (part.flightID % 97) * .37f + i };
                        if (atm < .02f) continue;
                        if (blast && Physics.Raycast(t.position, t.forward, out var hit, 24 + radius * 60, 1 << 15, QueryTriggerInteraction.Ignore))
                        {
                            float power = Mathf.Clamp01(radius / .8f) * level * (1 - hit.distance / (24 + radius * 60)); usedBlast = true;
                            for (int n = 0; n < (PlumeCount < 4 ? 2 : 1); n++)
                            {
                                float a = (float)rnd.NextDouble() * 6.283f; var side = Quaternion.AngleAxis(a * 57.3f, up) * Vector3.Cross(up, Math.Abs(up.y) < .9f ? Vector3.up : Vector3.right).normalized;
                                Add(centre, inv, hit.point + side * 2 + up * 1.5f, side * (13 + 14 * (float)rnd.NextDouble()) * (.4f + power) + up * 1.6f, 2.2f + 2 * radius, 3.4f + 2.5f * power, .22f * (.3f + power), 7 + 5 * (float)rnd.NextDouble(), 1);
                            }
                        }
                        else if (trail && k.Soot > .3f) { usedTrail = true; Add(centre, inv, t.position + t.forward * len * .8f, t.forward * 6, radius * 2.6f, 1.5f, .16f * Mathf.Clamp01(atm * 2), 8, .5f); }
                    }
                }
            }
            if (!usedBlast) spawnDue = Mathf.Min(spawnDue, .1f); if (!usedTrail) trailDue = Mathf.Min(trailDue, .2f);
            Advance(centre, rot, cam, up, dt); Plumes.SetData(plumes, 0, 0, PlumeCount); Puffs.SetData(puffs, 0, 0, PuffCount);
        }

        void Add(Vector3d centre, QuaternionD inv, Vector3 at, Vector3 vel, float size, float grow, float thick, float life, float heat)
        {
            if (smoke.Count >= MaxPuffs) smoke.RemoveAt(0);
            smoke.Add(new Smoke { Body = inv * ((Vector3d)at - centre), Vel = inv * vel, Size = size, Grow = grow, Thick = thick, Life = life, Heat = heat, Seed = (float)rnd.NextDouble() * 10 });
        }

        // Smoke lives in the planet's frame, so launches, floating origin shifts and warp never drag it along.
        void Advance(Vector3d centre, QuaternionD rot, Vector3 cam, Vector3 up, float dt)
        {
            PuffCount = 0; Vector3d camBody = QuaternionD.Inverse(rot) * ((Vector3d)cam - centre); Vector3 lift = QuaternionD.Inverse(rot) * up;
            for (int i = smoke.Count - 1; i >= 0; i--) { var s = smoke[i]; s.Age += dt * TimeWarp.CurrentRate; if (s.Age > s.Life) { smoke.RemoveAt(i); continue; } s.Vel *= Mathf.Exp(-dt * .75f); s.Vel += lift * (dt * .55f); s.Body += (Vector3d)(s.Vel * dt); }
            foreach (var s in smoke)
            {
                float u = s.Age / s.Life, r = s.Size + s.Grow * (1 - Mathf.Exp(-s.Age * .55f)) * 3; Vector3 rel = rot * (s.Body - camBody);
                puffs[PuffCount++] = new Puff { Pos = rel, Radius = r, Density = s.Thick * Mathf.Clamp01(s.Age * 5) * Mathf.Pow(1 - u, 1.5f) * Mathf.Min(1, 5 / r * 1.6f), Heat = s.Heat * Mathf.Exp(-s.Age * 6), Seed = s.Seed, Age = s.Age };
            }
        }

        void Hide(Part p)
        {
            foreach (var r in p.GetComponentsInChildren<ParticleSystemRenderer>(true)) if (!hidden.ContainsKey(r)) { hidden[r] = r.forceRenderingOff; r.forceRenderingOff = true; }
            foreach (var w in p.GetComponentsInChildren<Renderer>(true)) if (!hidden.ContainsKey(w) && w.sharedMaterial != null && w.sharedMaterial.shader.name.StartsWith("Waterfall/")) { hidden[w] = w.forceRenderingOff; w.forceRenderingOff = true; } // one exhaust, not two
            foreach (var l in p.GetComponentsInChildren<KSPParticleEmitter>(true)) { var r = l.GetComponent<Renderer>(); if (r != null && !hidden.ContainsKey(r)) { hidden[r] = r.forceRenderingOff; r.forceRenderingOff = true; } }
        }

        /// <summary>Stops drawing and gives the stock flames, smoke and entry glow back.</summary>
        public void Off()
        {
            PlumeCount = PuffCount = 0; PlasmaB = Vector4.zero; smoke.Clear();
            foreach (var h in hidden) if (h.Key != null) h.Key.forceRenderingOff = h.Value; hidden.Clear();
            StockEntry(true);
        }

        // This is the player's own setting, and KSP may write it to disk, so it is only borrowed while our glow shows.
        void StockEntry(bool show)
        {
            if (!show && stockAero < 0) { stockAero = GameSettings.AERO_FX_QUALITY; GameSettings.AERO_FX_QUALITY = 0; }
            else if (show && stockAero >= 0) { GameSettings.AERO_FX_QUALITY = stockAero; stockAero = -1; }
        }

        public void Release() { Off(); Plumes.Release(); Puffs.Release(); }
    }
}
