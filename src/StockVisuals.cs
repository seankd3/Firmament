using System;
using System.Collections.Generic;
using UnityEngine;

namespace Firmament
{
    /// <summary>Hides the stock visuals Firmament replaces around one planet, and puts every one of them back.</summary>
    public class StockVisuals
    {
        readonly Dictionary<object, Action> undo = new Dictionary<object, Action>();

        void Once(object key, Action hide, Action restore) { if (!undo.ContainsKey(key)) undo[key] = restore; hide(); }

        public void Hide(CelestialBody b)
        {
            if (b.afg != null && b.afg.GetComponent<Renderer>() is Renderer dome) { bool was = dome.enabled; Once(dome, () => dome.enabled = false, () => { if (dome != null) dome.enabled = was; }); }
            if (b.pqsController != null && b.pqsController.surfaceMaterial is Material fog && fog != null) Set(fog, "_globalDensity", 0);
            if (b.scaledBody != null && b.scaledBody.GetComponent<Renderer>() is Renderer s && s.sharedMaterial != null) Set(s.sharedMaterial, "_rimBlend", 0);
            var sun = Planetarium.fetch.Sun;
            if (sun?.scaledBody != null) foreach (var r in sun.scaledBody.GetComponentsInChildren<Renderer>()) { bool was = r.enabled; Once(r, () => r.enabled = false, () => { if (r != null) r.enabled = was; }); }
            var flare = Sun.Instance?.sunFlare; if (flare != null) { bool was = flare.enabled; Once(flare, () => flare.enabled = false, () => { if (flare != null) flare.enabled = was; }); }
        }

        // The Space Center's painted shadows and lamp flares are drawn after our air and smoke, so they shine through both.
        // The shadows go, for we work out our own; the lamps are drawn with the last of the solid things and covered like everything else.
        float nextScan;
        public void SettlePaint()
        {
            if (Time.unscaledTime < nextScan) return; nextScan = Time.unscaledTime + 10;
            foreach (var r in UnityEngine.Object.FindObjectsOfType<MeshRenderer>()) if (r.gameObject.layer == 15) foreach (var m in r.sharedMaterials)
            {
                if (m == null || m.renderQueue <= 2500) continue;
                if (m.name.StartsWith("occlusion_") || m.name.Contains("_multiply")) { bool off = r.forceRenderingOff; Once(r, () => r.forceRenderingOff = true, () => { if (r != null) r.forceRenderingOff = off; }); continue; } // painted-on contact shadows: ours are worked out from the scene
                if (m.renderQueue < 3000) continue; // lettering on the buildings needs its place in the order
                int was = m.renderQueue; Once((m, "queue"), () => m.renderQueue = 2490, () => { if (m != null) m.renderQueue = was; });
            }
        }

        public void HideRim(CelestialBody b) { if (b.scaledBody != null && b.scaledBody.GetComponent<Renderer>() is Renderer s && s.sharedMaterial != null) Set(s.sharedMaterial, "_rimBlend", 0); }

        void Set(Material m, string name, float value)
        {
            if (!m.HasProperty(name)) return; float was = m.GetFloat(name);
            Once((m, name), () => m.SetFloat(name, value), () => { if (m != null) m.SetFloat(name, was); });
        }

        public void Restore() { foreach (var a in undo.Values) a(); undo.Clear(); nextScan = 0; }
    }
}
