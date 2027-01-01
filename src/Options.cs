using System.IO;
using UnityEngine;

namespace Firmament
{
    /// <summary>What the player can change, saved beside the mod.</summary>
    public class Options
    {
        public static Options Now = Load();
        [Persistent] public bool Clouds = true, Grass = true, Stones = true, Trees = true, GroundDetail = true, Exhaust = true, CityLights = true, AutoQuality = true, Smooth = true, FineLand = true;
        [Persistent] public float Exposure = 1, Bloom = .06f, Saturation = 1.14f, Vignette = .55f, Shimmer = 1, CloudCover = 1, GrassRange = 60, Target = 60;
        [Persistent] public float Quality = .75f; // 0 fastest, 1 best

        static string PathOf => KSPUtil.ApplicationRootPath + "GameData/Firmament/PluginData/options.cfg";
        static Options Load() { var o = new Options(); if (File.Exists(PathOf)) ConfigNode.LoadObjectFromConfig(o, ConfigNode.Load(PathOf)); return o; }
        public void Save() { Directory.CreateDirectory(Path.GetDirectoryName(PathOf)); ConfigNode.CreateConfigFromObject(this).Save(PathOf); }
    }

    /// <summary>Settings window, opened with Ctrl+Alt+F, and the governor that trades quality for frame rate.</summary>
    public class OptionsWindow : MonoBehaviour
    {
        bool open; Rect box = new Rect(80, 80, 340, 10); float slow, before, triedAt = -99; bool testing; int id;
        void Start() { id = GetInstanceID(); slow = 1 / 60f; }

        void Update()
        {
            if (Input.GetKey(KeyCode.LeftControl) && Input.GetKey(KeyCode.LeftAlt) && Input.GetKeyDown(KeyCode.F)) { open = !open; if (!open) Options.Now.Save(); }
            slow = Mathf.Lerp(slow, Time.unscaledDeltaTime, .03f); var o = Options.Now; if (!o.AutoQuality || Time.unscaledTime - triedAt < 4) return;
            float want = 1 / Mathf.Max(o.Target, 20);
            // Lowering quality only helps when the graphics card is the limit: if a step bought nothing, take it back and wait.
            if (testing) { testing = false; triedAt = Time.unscaledTime; if (slow > before * .96f) { o.Quality = Mathf.Min(1, o.Quality + .15f); triedAt += 40; } return; }
            if (slow > want * 1.12f && o.Quality > .1f) { before = slow; o.Quality = Mathf.Max(0, o.Quality - .15f); testing = true; triedAt = Time.unscaledTime; }
            else if (slow < want * .85f && o.Quality < 1) { o.Quality = Mathf.Min(1, o.Quality + .1f); triedAt = Time.unscaledTime + 6; }
        }

        void OnGUI() { if (!open) return; GUI.skin = HighLogic.Skin; box = GUILayout.Window(id, box, Draw, "Firmament"); }

        static float Slide(string name, float v, float a, float b, string f = "0.00") { GUILayout.BeginHorizontal(); GUILayout.Label(name, GUILayout.Width(110)); v = GUILayout.HorizontalSlider(v, a, b); GUILayout.Label(v.ToString(f), GUILayout.Width(44)); GUILayout.EndHorizontal(); return v; }

        void Draw(int w)
        {
            var o = Options.Now;
            o.AutoQuality = GUILayout.Toggle(o.AutoQuality, "Adjust quality to hold frame rate"); if (o.AutoQuality) o.Target = Slide("Frame rate", o.Target, 30, 144, "0"); o.Quality = Slide("Quality", o.Quality, 0, 1);
            o.Smooth = GUILayout.Toggle(o.Smooth, "Smooth edges (when KSP's own setting is off)"); o.FineLand = GUILayout.Toggle(o.FineLand, "Finer distant land (when there is speed to spare)"); o.Clouds = GUILayout.Toggle(o.Clouds, "Clouds"); o.CityLights = GUILayout.Toggle(o.CityLights, "City lights on Kerbin"); o.CloudCover = Slide("Cloud cover", o.CloudCover, .5f, 1.3f); o.Grass = GUILayout.Toggle(o.Grass, "Grass"); o.GrassRange = Slide("Grass distance", o.GrassRange, 20, 120, "0"); o.Trees = GUILayout.Toggle(o.Trees, "Trees"); o.Stones = GUILayout.Toggle(o.Stones, "Stones"); o.GroundDetail = GUILayout.Toggle(o.GroundDetail, "Ground detail"); o.Exhaust = GUILayout.Toggle(o.Exhaust, "Engine exhaust and smoke");
            o.Exposure = Slide("Brightness", o.Exposure, .5f, 2); o.Bloom = Slide("Glow", o.Bloom, 0, .2f); o.Saturation = Slide("Colour", o.Saturation, .6f, 1.5f); o.Vignette = Slide("Dark corners", o.Vignette, 0, 1.5f); o.Shimmer = Slide("Heat shimmer", o.Shimmer, 0, 2);
            GUILayout.BeginHorizontal(); if (GUILayout.Button("Reset")) Options.Now = new Options(); if (GUILayout.Button("Save and close")) { o.Save(); open = false; } GUILayout.EndHorizontal(); GUI.DragWindow();
        }
    }
}
