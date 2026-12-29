using System;
using UnityEngine;

namespace Firmament
{
    /// <summary>Optical properties of a planet's air. Coefficients are per metre at sea level.</summary>
    public class BodyModel
    {
        public Vector3 RayB = new Vector3(5.8e-6f, 13.56e-6f, 33.1e-6f), MieB = Vector3.one * 4e-6f, MieA = Vector3.one * .44e-6f, OzB = new Vector3(.65e-6f, 1.88e-6f, .085e-6f);
        public float RayH = 8000, MieH = 1200, MieG = .8f, OzC = 25000, OzW = 15000;
        public Vector3 Ground = Vector3.one * .15f, CloudTint = Vector3.one;
        public Vector3 WaterDeep = new Vector3(.006f, .034f, .062f), WaterAbs = new Vector3(.5f, .13f, .085f);
        public float CloudBottom, CloudTop, CloudCover, CloudDensity, Ice, Calm;
        public double Radius, AtmH;

        public static BodyModel For(CelestialBody b)
        {
            var m = new BodyModel { Radius = b.Radius, AtmH = b.atmosphere ? b.atmosphereDepth : 0 };
            if (!b.atmosphere) return m;
            // Small planets have thin shells: keep Earth's vertical optical depth over the shorter scale height.
            m.RayH = (float)(b.atmosphereDepth * .083); m.MieH = m.RayH * .2f;
            m.OzC = (float)b.atmosphereDepth * .3f; m.OzW = m.OzC * .55f;
            float k = 8000 / m.RayH;
            float p = Mathf.Clamp((float)(b.atmospherePressureSeaLevel / 101.325), .05f, 5f);
            m.RayB *= k * Mathf.Sqrt(p); m.MieB *= k * 1.1f; m.MieA *= k; m.OzB *= 25000 / m.OzC;
            switch (b.bodyName)
            {
                default: if (!m.FromScatterer(b)) m.FromPack(b, k * Mathf.Sqrt(p)); break;
                case "Kerbin": m.MieB *= .55f; m.Clouds(1500, 7800, .72f, .055f); m.Ice = .8f; break;
                case "Laythe": m.Clouds(1200, 4600, .62f, .05f); m.Ice = .8f; break;
                case "Eve":
                    m.WaterDeep = new Vector3(.03f, .021f, .038f); m.WaterAbs = new Vector3(.3f, .5f, .22f);
                    m.RayB = new Vector3(6.5e-6f, 2.6e-6f, 8.5e-6f) * k; m.MieB = new Vector3(9e-6f, 4.6e-6f, 10.5e-6f); m.MieA = new Vector3(2.4e-6f, 7e-6f, 1.8e-6f);
                    m.OzB = Vector3.zero; m.MieH = m.RayH * .7f; m.Ground = new Vector3(.2f, .12f, .24f); m.CloudTint = new Vector3(.86f, .64f, .95f); m.Clouds(9000, 15000, .75f, .03f); break;
                case "Duna":
                    m.RayB = new Vector3(6e-6f, 4.6e-6f, 3.4e-6f) * k; m.MieB = new Vector3(20e-6f, 13e-6f, 8e-6f); m.MieA = new Vector3(1.2e-6f, 3e-6f, 6e-6f);
                    m.OzB = Vector3.zero; m.MieH = m.RayH * .8f; m.MieG = .72f; m.Calm = .5f; m.Ground = new Vector3(.32f, .14f, .07f); break;
                case "Jool":
                    m.RayB = new Vector3(1.6e-6f, 5e-6f, 1.6e-6f); m.MieB = new Vector3(.8e-6f, 1.6e-6f, .6e-6f); m.OzB = Vector3.zero; m.Ground = new Vector3(.2f, .4f, .12f); break;
            }
            if (m.CloudCover <= 0) m.FromEve(b);
            return m;
        }

        public Texture CloudMap; public Texture[] CloudFaces; public Vector4 CloudMask;

        // Packs describe clouds for EVE as flat layers. We take the lowest real layer's height, colour and map, and give it depth.
        void FromEve(CelestialBody b)
        {
            float best = float.MaxValue;
            foreach (var root in GameDatabase.Instance.GetConfigNodes("EVE_CLOUDS")) foreach (var o in root.GetNodes("OBJECT"))
            {
                float alt = 0; var set = o.GetNode("settings"); string name = (o.GetValue("name") ?? "").ToLowerInvariant();
                if (o.GetValue("body") != b.bodyName || set == null || !o.TryGetValue("altitude", ref alt) || alt <= 0 || alt >= best || alt > b.atmosphereDepth * .5 || name.Contains("lightning") || name.Contains("aurora")) continue;
                best = alt; Vector4 c = Vector4.one * 255; if (!set.TryGetValue("_Color", ref c)) { Vector3 rgb = Vector3.one * 255; if (set.TryGetValue("_Color", ref rgb)) c = rgb; }
                float top = Mathf.Max(c.x, Mathf.Max(c.y, c.z), 1); CloudTint = new Vector3(Mathf.Pow(c.x / top, 2.2f), Mathf.Pow(c.y / top, 2.2f), Mathf.Pow(c.z / top, 2.2f));
                string map = set.GetValue("_MainTex") ?? set.GetNode("_MainTex")?.GetValue("value"); CloudMap = map != null ? GameDatabase.Instance.GetTexture(map, false) : null; CloudFaces = map != null && CloudMap == null ? Faces(map) : null;
                string mask = set.GetNode("_MainTex")?.GetValue("alphaMask"); CloudMask = mask == "ALPHAMAP_R" ? new Vector4(1, 0, 0, 0) : mask == "ALPHAMAP_G" ? new Vector4(0, 1, 0, 0) : mask == "ALPHAMAP_B" ? new Vector4(0, 0, 1, 0) : mask == "ALPHAMAP_A" ? new Vector4(0, 0, 0, 1) : Vector4.zero;
                // Without a readable map stay sparse rather than bury the planet.
                Clouds(alt * .8f, alt * .8f + Mathf.Max(1500, alt * .55f), CloudMap != null || CloudFaces != null ? .8f : .5f, .045f * Mathf.Clamp01(c.w / 255) * Mathf.Clamp(top / 255, .3f, 1));
            }
        }

        // A six-sided map is a named set of six ordinary textures.
        static Texture[] Faces(string name)
        {
            foreach (var root in GameDatabase.Instance.GetConfigNodes("EVE_TEXTURE_CONFIG")) foreach (var o in root.GetNodes("OBJECT"))
            {
                if (o.GetValue("name") != name || o.GetValue("type") != "TEX_CUBE_6") continue; var f = new Texture[6]; int i = 0;
                foreach (var k in new[] { "texXp", "texXn", "texYp", "texYn", "texZp", "texZn" }) { f[i] = o.HasValue(k) ? GameDatabase.Instance.GetTexture(o.GetValue(k), false) : null; if (f[i++] == null) return null; }
                return f;
            }
            return null;
        }

        // Planet packs often describe their air for Scatterer. Its coefficients are per kilometre and its heights in kilometres.
        bool FromScatterer(CelestialBody b)
        {
            foreach (var root in GameDatabase.Instance.GetConfigNodes("Scatterer_atmosphere")) foreach (var a in root.GetNodes("Atmo"))
            {
                if (a.GetValue("name") != b.bodyName) continue; Vector3 ray = Vector3.zero, mie = Vector3.zero; float hr = 0, hm = 0;
                if (!a.TryGetValue("m_betaR", ref ray) || !a.TryGetValue("HR", ref hr) || hr <= 0) return false; a.TryGetValue("BETA_MSca", ref mie); a.TryGetValue("HM", ref hm); a.TryGetValue("m_mieG", ref MieG);
                RayB = ray * .001f; RayH = hr * 1000; MieB = mie * .001f; MieA = MieB * .11f; MieH = Mathf.Max(hm * 1000, 100); MieG = Mathf.Clamp(MieG, 0, .9f); OzB = Vector3.zero;
                if (b.ocean && b.atmosphereContainsOxygen) Clouds((float)b.atmosphereDepth * .021f, (float)b.atmosphereDepth * .074f, .68f, .05f); return true;
            }
            return false;
        }

        // Worlds we do not know carry their sky colour as the wavelengths of the stock sky dome, which planet packs set.
        void FromPack(CelestialBody b, float scale)
        {
            if (b.afg == null) return; Color w = b.afg.waveLength; float F(float x, float earth, float rate) => x > .05f ? rate * Mathf.Clamp(Mathf.Pow(earth / x, 4), .05f, 12) * scale : rate * scale;
            RayB = new Vector3(F(w.r, .65f, 5.8e-6f), F(w.g, .57f, 13.56e-6f), F(w.b, .475f, 33.1e-6f));
            if (b.ocean && b.atmosphereContainsOxygen) Clouds((float)b.atmosphereDepth * .021f, (float)b.atmosphereDepth * .074f, .68f, .05f);
        }

        void Clouds(float bottom, float top, float cover, float density) { CloudBottom = bottom; CloudTop = top; CloudCover = cover; CloudDensity = density; }

        /// <summary>Sunlight colour reaching a height, matching the shader's transmittance table.</summary>
        public Vector3 SunAt(double h, double mu)
        {
            if (AtmH <= 0) return Vector3.one;
            h = Math.Max(h, 0); double r0 = Radius + h, hor = -Math.Sqrt(Math.Max(0, 1 - Math.Pow(Radius / r0, 2)));
            float vis = Mathf.SmoothStep(0, 1, (float)((mu - hor + .006) / .012));
            if (vis <= 0) return Vector3.zero;
            double b = r0 * mu, d = b * b - r0 * r0 + (Radius + AtmH) * (Radius + AtmH), far = -b + Math.Sqrt(Math.Max(d, 0));
            if (far <= 0) return Vector3.one * vis;
            Vector3 od = Vector3.zero; float dt = (float)(far / 32);
            for (int i = 0; i < 32; i++)
            {
                double t = (i + .5) * dt, hh = Math.Max(0, Math.Sqrt(r0 * r0 + 2 * b * t + t * t) - Radius);
                od += (RayB * Mathf.Exp((float)(-hh / RayH)) + (MieB + MieA) * Mathf.Exp((float)(-hh / MieH)) + OzB * Mathf.Max(0, 1 - Mathf.Abs((float)hh - OzC) / OzW)) * dt;
            }
            return new Vector3(Mathf.Exp(-od.x), Mathf.Exp(-od.y), Mathf.Exp(-od.z)) * vis;
        }
    }
}
