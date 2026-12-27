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

        public void HideRim(CelestialBody b) { if (b.scaledBody != null && b.scaledBody.GetComponent<Renderer>() is Renderer s && s.sharedMaterial != null) Set(s.sharedMaterial, "_rimBlend", 0); }

        void Set(Material m, string name, float value)
        {
            if (!m.HasProperty(name)) return; float was = m.GetFloat(name);
            Once((m, name), () => m.SetFloat(name, value), () => { if (m != null) m.SetFloat(name, was); });
        }

        public void Restore() { foreach (var a in undo.Values) a(); undo.Clear(); }
    }
}
