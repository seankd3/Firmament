using System;
using System.Collections.Generic;
using UnityEngine;

namespace Firmament
{
    /// <summary>Turns firing engines into light-emitting volumes, and their blast into drifting smoke.</summary>
    public class Exhaust
    {
        public struct Plume { public Vector3 Pos; public float Radius; public Vector3 Dir; public float Power; public Vector3 Core; public float Length; public Vector3 Edge; public float Spread, Diamonds, Soot, Seed, Haze; }
        public struct Puff { public Vector3 Pos; public float Radius, Density, Heat, Seed, Age; }
        class Smoke { public Vector3d Body; public Vector3 Vel; public float Age, Life, Size, Grow, Thick, Heat, Seed; }

        public const int MaxPlumes = 32, MaxPuffs = 72;
        public readonly ComputeBuffer Plumes = new ComputeBuffer(MaxPlumes, 80), Puffs = new ComputeBuffer(MaxPuffs, 32);
        public int PlumeCount, PuffCount;
        readonly Plume[] plumes = new Plume[MaxPlumes]; readonly Puff[] puffs = new Puff[MaxPuffs];
        readonly List<Smoke> smoke = new List<Smoke>(); readonly Dictionary<Renderer, bool> hidden = new Dictionary<Renderer, bool>();
        readonly System.Random rnd = new System.Random(7); float nextScan, spawnDue, trailDue;
        CelestialBody body; float padScan;
        public Vector4 PlasmaA, PlasmaB, PlasmaC; public Vector3 SmokeAt; Vector3d anchor;

        // Stock already works out how hard the air is hitting; only its picture is replaced.
        void Entry(Vector3 cam)
        {
            PlasmaB = Vector4.zero; var v = FlightGlobals.ActiveVessel; StockEntry(false); if (v == null) return;
            Vector3 vel = v.srf_velocity; if (vel.magnitude < 200) return;
            double rho = v.atmDensity; float heat = Mathf.Clamp01((vel.magnitude - 1000) / 700), flux = (float)(rho * Math.Pow(vel.magnitude / 1000, 3)), power = Mathf.Sqrt(Mathf.Clamp01(flux * 9)) * heat + Mathf.Clamp01((float)(rho * .9)) * Mathf.Clamp01(1 - Mathf.Abs((float)v.mach - 1.15f) * 3.2f) * .06f;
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
            spawnDue += dt; trailDue += dt; bool blast = spawnDue > .15f, trail = trailDue > .16f; if (blast) spawnDue = 0; if (trail) trailDue = 0; bool usedTrail = false, usedBlast = false; int blasts = 0; Vector3 blastAt = default; float blastPower = 0, blastRadius = 0, blastSum = 0;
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
                        var look = k; Design(part, t.forward, radius, ref look, ref len, ref spread);
                        plumes[PlumeCount++] = new Plume { Pos = t.position - cam, Dir = t.forward, Radius = radius, Length = len, Spread = spread, Core = look.Core, Edge = look.Edge, Power = k.Power * (.35f + .65f * level) * Mathf.Lerp(.3f, 1, Mathf.Clamp01(atm * 5)) /* with no air to burn in, exhaust barely glows */, Soot = k.Soot * Mathf.Clamp01(atm * 3), Diamonds = k.Diamonds * Mathf.Clamp01(atm * 4), Seed = (part.flightID % 97) * .37f + i, Haze = Mathf.Clamp01(atm * 1.4f) * (.4f + .6f * level) };
                        if (atm < .02f) continue;
                        if (blast && Physics.Raycast(t.position, t.forward, out var hit, 24 + radius * 60, 1 << 15, QueryTriggerInteraction.Ignore))
                        {
                            float power = Mathf.Clamp01(radius / .8f) * level * (1 - hit.distance / (24 + radius * 60)); usedBlast = true;
                            blasts++; if (rnd.NextDouble() * blasts < 1) { blastAt = hit.point; blastPower = power; blastRadius = radius; } blastSum += power;
                        }
                        else if (trail && k.Soot > .3f) { usedTrail = true; Add(centre, inv, t.position + t.forward * len * .8f, t.forward * 6, radius * 2.6f, 1.5f, .16f * Mathf.Clamp01(atm * 2), 8, .5f); }
                    }
                }
            }
            // However many engines fire, one blast feeds one cloud: a few large puffs that live out their lives, never a crowd cut short.
            if (blasts > 0) for (int n = 0; n < 2; n++)
            {
                /* like a flame trench: out both ends, leaving the rocket in clear air */ float a = (n + ((float)rnd.NextDouble() - .5f) * .42f) * 3.1416f, big = Mathf.Min(1.7f, Mathf.Sqrt(Mathf.Max(1, blastSum))); var side = Quaternion.AngleAxis(a * 57.3f, up) * Vector3.Cross(up, Math.Abs(up.y) < .9f ? Vector3.up : Vector3.right).normalized;
                Add(centre, inv, blastAt + side * 2 * big + up * 1.5f, side * (15 + 22 * (float)rnd.NextDouble()) * (.4f + blastPower) + up * (1 + 3 * (float)rnd.NextDouble()), (2.4f + 2 * blastRadius) * big, (.9f + .8f * blastPower) * big, .3f * (.3f + blastPower), 6 + 4 * (float)rnd.NextDouble(), 1);
            }
            if (!usedBlast) spawnDue = Mathf.Min(spawnDue, .2f); if (!usedTrail) trailDue = Mathf.Min(trailDue, .2f);
            Advance(centre, rot, cam, up, dt); Plumes.SetData(plumes, 0, 0, PlumeCount); Puffs.SetData(puffs, 0, 0, PuffCount);
        }

        static readonly int StartTint = Shader.PropertyToID("_StartTint"), EndTint = Shader.PropertyToID("_EndTint"), Bright = Shader.PropertyToID("_Brightness"), Lin1 = Shader.PropertyToID("_ExpandLinear"), Lin2 = Shader.PropertyToID("_ExpandSquare"), Lin0 = Shader.PropertyToID("_ExpandBounded");
        readonly Dictionary<uint, List<Renderer>> designs = new Dictionary<uint, List<Renderer>>();

        // Waterfall works out colour, brightness and size for every layer each frame and leaves them on ordinary materials. We
        // read the result, so any pack's design steers our flame without its files being parsed or its shaders drawn.
        bool Design(Part part, Vector3 dir, float radius, ref Look k, ref float length, ref float spread)
        {
            if (!designs.TryGetValue(part.flightID, out var layers) || layers.Count == 0) return false;
            Vector3 a = Vector3.zero, b = Vector3.zero; float sumA = 0, sumB = 0, far = 0, wide = 0, wideW = 0;
            foreach (var r in layers)
            {
                if (r == null || !r.enabled || !r.gameObject.activeInHierarchy) continue; var m = r.sharedMaterial; if (m == null || !m.HasProperty(Bright) || !m.HasProperty(StartTint)) continue;
                float w = m.GetFloat(Bright); if (w < .005f) continue; Color s = m.GetColor(StartTint), e = m.HasProperty(EndTint) ? m.GetColor(EndTint) : s; var x = r.bounds.extents; w *= x.magnitude; /* big faint layers matter as much as small bright ones */ float wa = w * s.maxColorComponent, wb = w * e.maxColorComponent;
                // How far each layer has swollen by its tip, in metres: the design's own widening, scaled as the layer is in the scene.
                float F(int id) => m.HasProperty(id) ? m.GetFloat(id) : 0; var sc = r.transform.lossyScale; wideW += wb; wide += wb * Mathf.Max(0, F(Lin1) + F(Lin2) + F(Lin0)) * Mathf.Min(Mathf.Abs(sc.x), Mathf.Abs(sc.z));
                // Start and end are weighed apart: a layer may be dark at the nozzle and carry the whole look further out.
                a += Lin(s) * wa; b += Lin(e) * wb; sumA += wa; sumB += wb; far = Mathf.Max(far, 2 * (Mathf.Abs(x.x * dir.x) + Mathf.Abs(x.y * dir.y) + Mathf.Abs(x.z * dir.z)));
            }
            if (sumA + sumB <= 0) return false;
            // Keep our own brightness, which is matched to the scene's light; take hue and reach from the design.
            k.Core = Hue(a / Mathf.Max(sumA, 1e-4f), k.Core); k.Edge = Hue(b / Mathf.Max(sumB, 1e-4f), k.Edge); if (far > radius * 4) length = Mathf.Clamp(far, radius * 8, radius * 140);
            spread = Mathf.Clamp(wide / Mathf.Max(wideW, 1e-4f) / Mathf.Max(length, .1f), .012f, .85f); return true;
        }

        static Vector3 Lin(Color c) => new Vector3(Mathf.Pow(Mathf.Max(c.r, 0), 2.2f), Mathf.Pow(Mathf.Max(c.g, 0), 2.2f), Mathf.Pow(Mathf.Max(c.b, 0), 2.2f));
        static Vector3 Hue(Vector3 c, Vector3 like) { float top = Mathf.Max(c.x, Mathf.Max(c.y, c.z)); if (top < 1e-4f) return like; c = c / top + Vector3.one * .06f; return c * Mathf.Max(like.x, Mathf.Max(like.y, like.z)); }

        void Add(Vector3d centre, QuaternionD inv, Vector3 at, Vector3 vel, float size, float grow, float thick, float life, float heat)
        {
            // A rocket held down keeps blowing its own smoke away: once the pad is full, new puffs come thinner and leave faster.
            float full = Mathf.Clamp01((smoke.Count - 16) / 40f); thick *= 1 - .72f * full; vel *= 1 + .9f * full; life *= 1 - .45f * full;
            if (smoke.Count >= MaxPuffs) return; // wait for room: removing one still in view makes the whole cloud blink
            smoke.Add(new Smoke { Body = inv * ((Vector3d)at - centre), Vel = inv * vel, Size = size, Grow = grow, Thick = thick, Life = life, Heat = heat, Seed = (float)rnd.NextDouble() * 10 });
        }

        // Smoke lives in the planet's frame, so launches, floating origin shifts and warp never drag it along.
        void Advance(Vector3d centre, QuaternionD rot, Vector3 cam, Vector3 up, float dt)
        {
            PuffCount = 0; Vector3d camBody = QuaternionD.Inverse(rot) * ((Vector3d)cam - centre); if ((camBody - anchor).sqrMagnitude > 4e6) anchor = camBody; SmokeAt = camBody - anchor; Vector3 lift = QuaternionD.Inverse(rot) * up;
            for (int i = smoke.Count - 1; i >= 0; i--) { var s = smoke[i]; s.Age += dt * TimeWarp.CurrentRate; if (s.Age > s.Life) { smoke.RemoveAt(i); continue; } s.Vel *= Mathf.Exp(-dt * .75f); s.Vel += lift * (dt * .55f); s.Body += (Vector3d)(s.Vel * dt); }
            foreach (var s in smoke)
            {
                float u = s.Age / s.Life, r = s.Size + s.Grow * (1 - Mathf.Exp(-s.Age * .55f)) * 3; Vector3 rel = rot * (s.Body - camBody);
                puffs[PuffCount++] = new Puff { Pos = rel, Radius = r, Density = s.Thick * Mathf.SmoothStep(0, 1, s.Age * 2) * Mathf.Pow(1 - u, 1.5f) * Mathf.Min(1, 5 / r * 1.6f), Heat = s.Heat * Mathf.Exp(-s.Age * 6), Seed = s.Seed, Age = s.Age };
            }
        }

        void Hide(Part p)
        {
            foreach (var r in p.GetComponentsInChildren<ParticleSystemRenderer>(true)) if (!hidden.ContainsKey(r)) { hidden[r] = r.forceRenderingOff; r.forceRenderingOff = true; }
            foreach (var w in p.GetComponentsInChildren<Renderer>(true)) if (!hidden.ContainsKey(w) && w.sharedMaterial != null && w.sharedMaterial.shader.name.StartsWith("Waterfall/")) { hidden[w] = w.forceRenderingOff; w.forceRenderingOff = true; if (!designs.TryGetValue(p.flightID, out var l)) designs[p.flightID] = l = new List<Renderer>(); l.Add(w); } // one exhaust, not two
            foreach (var l in p.GetComponentsInChildren<KSPParticleEmitter>(true)) { var r = l.GetComponent<Renderer>(); if (r != null && !hidden.ContainsKey(r)) { hidden[r] = r.forceRenderingOff; r.forceRenderingOff = true; } }
        }

        /// <summary>Stops drawing and gives the stock flames, smoke and entry glow back.</summary>
        public void Off()
        {
            PlumeCount = PuffCount = 0; PlasmaB = Vector4.zero; smoke.Clear();
            foreach (var h in hidden) if (h.Key != null) h.Key.forceRenderingOff = h.Value; hidden.Clear(); designs.Clear();
            StockEntry(true);
        }

        // KSP draws its entry flames and shock cone with a camera of their own. It is left running but given nothing to see:
        // turning it off in mid-frame breaks the camera stack that edge smoothing reads. The player's settings stay untouched.
        Camera entryCam; int entryMask, entryLit; Light entryLight;
        void StockEntry(bool show)
        {
            if (!show)
            {
                var fx = FXCamera.Instance; if (fx == null) { entryCam = null; return; }
                if (entryCam == null)
                {
                    entryCam = fx.GetComponent<Camera>(); if (entryCam == null) return; entryMask = entryCam.cullingMask;
                    var a = UnityEngine.Object.FindObjectOfType<AerodynamicsFX>(); entryLight = a != null ? a.fxLight : null; if (entryLight != null) entryLit = entryLight.cullingMask;
                }
                entryCam.cullingMask = 0; if (entryLight != null) entryLight.cullingMask = 0;
            }
            else if (entryCam != null) { entryCam.cullingMask = entryMask; if (entryLight != null) entryLight.cullingMask = entryLit; entryCam = null; entryLight = null; }
        }

        public void Release() { Off(); Plumes.Release(); Puffs.Release(); }
    }
}
