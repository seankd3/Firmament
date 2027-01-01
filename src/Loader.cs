using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnityEngine;
using UnityEngine.SceneManagement;

[assembly: AssemblyVersion("0.9.58.0")]
[assembly: KSPAssembly("Firmament", 0, 9, 58)]

namespace Firmament
{
    [KSPAddon(KSPAddon.Startup.MainMenu, true)]
    public class Loader : MonoBehaviour
    {
        public static Loader Instance { get; private set; }
        public readonly Dictionary<string, ComputeShader> Shaders = new Dictionary<string, ComputeShader>();
        public Material Mask { get; private set; }
        public Material Grass { get; private set; }
        public Material Stone { get; private set; }
        public Material Tree { get; private set; }
        AssetBundle bundle, raster; bool mapWas;
        Camera[] camBuf = new Camera[16];
        /// <summary>Parallax already covers the ground, so ours stays bare while it is installed.</summary>
        public bool GroundTaken { get; private set; }

        // These draw the same sky, clouds or final image. Two at once would look wrong and cost double, so step aside.
        static readonly Dictionary<string, string> Rivals = new Dictionary<string, string> { { "Scatterer", "Scatterer" }, { "EVEManager", "Environmental Visual Enhancements" }, { "TUFX", "TUFX" }, { "KS3P", "KS3P" }, { "KSPRaytracing", "KSPRaytracing" }, { "Firefly", "Firefly" }, { "CinematicShaders", "Cinematic Shaders" } };

        bool Clash()
        {
            var names = new HashSet<string>(System.AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetName().Name), System.StringComparer.OrdinalIgnoreCase); GroundTaken = names.Contains("ParallaxContinued") || names.Contains("Parallax");
            var found = Rivals.Where(r => names.Contains(r.Key)).Select(r => r.Value).ToList(); if (found.Count == 0) return false;
            string list = string.Join(", ", found); Debug.LogWarning("[Firmament] Staying off beside: " + list);
            PopupDialog.SpawnPopupDialog(new Vector2(.5f, .5f), new Vector2(.5f, .5f), "FirmamentClash", "Firmament is off", "Firmament replaces these mods and cannot run beside them:\n\n" + list + "\n\nRemove them to use Firmament, or remove Firmament to keep them.", "OK", true, HighLogic.UISkin);
            return true;
        }

        /// <summary>Starts the renderer; development reloads call this on a freshly loaded assembly.</summary>
        public static void Boot() => new GameObject("Firmament").AddComponent<Loader>();

        public static void Shutdown()
        {
            if (Instance != null) DestroyImmediate(Instance.gameObject);
        }

        void Awake()
        {
            if (Instance != null) { Destroy(this); return; }
            Instance = this;
            DontDestroyOnLoad(gameObject);
            if (Clash()) { enabled = false; return; }
            bundle = AssetBundle.LoadFromFile(KSPUtil.ApplicationRootPath + "GameData/Firmament/Shaders/firmament.bundle");
            if (bundle == null) { Debug.LogError("[Firmament] Shader bundle missing; staying off"); enabled = false; return; }
            foreach (var cs in bundle.LoadAllAssets<ComputeShader>()) Shaders[cs.name] = cs;
            raster = AssetBundle.LoadFromFile(KSPUtil.ApplicationRootPath + "GameData/Firmament/Shaders/firmament-raster.bundle");
            var blade = raster?.LoadAllAssets<Shader>().FirstOrDefault(s => s.name == "Firmament/Grass"); if (blade != null && blade.isSupported) Grass = new Material(blade); else Debug.LogWarning("[Firmament] Grass shader unavailable");
            var stone = raster?.LoadAllAssets<Shader>().FirstOrDefault(s => s.name == "Firmament/Stone"); if (stone != null && stone.isSupported) Stone = new Material(stone); else Debug.LogWarning("[Firmament] Stone shader unavailable");
            var tree = raster?.LoadAllAssets<Shader>().FirstOrDefault(s => s.name == "Firmament/Tree"); if (tree != null && tree.isSupported) Tree = new Material(tree); else Debug.LogWarning("[Firmament] Tree shader unavailable");
            gameObject.AddComponent<OptionsWindow>(); gameObject.AddComponent<Smoothing>(); gameObject.AddComponent<FineLand>(); gameObject.AddComponent<SteadyGround>(); gameObject.AddComponent<SoundCamera>();
            var mask = raster?.LoadAllAssets<Shader>().FirstOrDefault(s => s.name == "Firmament/Mask");
            if (mask != null && mask.isSupported) Mask = new Material(mask); else Debug.LogWarning("[Firmament] Surface mask unavailable; parts and ground share one material response");
            Debug.Log("[Firmament] Loaded " + Shaders.Count + " shader sets");
        }

        // Scene cameras come and go, so attach whenever one shows up without a view.
        void LateUpdate()
        {
            // Wherever our view is not the one drawing (map, tracking station, editors, menus) the stock sun and planet air must show.
            bool map = MapView.MapIsEnabled, away = map || HighLogic.LoadedScene != GameScenes.FLIGHT && HighLogic.LoadedScene != GameScenes.SPACECENTER;
            if (nearWas > 0 && !HighLogic.LoadedSceneIsFlight) SeeFar();
            if (away != mapWas) { mapWas = away; foreach (var v in Resources.FindObjectsOfTypeAll<LocalView>()) v.MapOpen(away); }
            if (HighLogic.LoadedSceneIsEditor) { ImagePass.Assign(Camera.main); return; }
            if (HighLogic.LoadedScene != GameScenes.FLIGHT && HighLogic.LoadedScene != GameScenes.SPACECENTER) { ImagePass.Assign(null); return; }
            // In the cockpit the interior is drawn last, over the world, and both must share one exposure.
            Camera world = null, inside = null;
            int nCams = Camera.allCamerasCount; if (nCams > camBuf.Length) camBuf = new Camera[nCams + 4];
            nCams = Camera.GetAllCameras(camBuf);
            for (int i = 0; i < nCams; i++) { var cam = camBuf[i]; if (cam.name == "Camera 00") world = cam; else if (cam.name == "InternalCamera") inside = cam; }
            if (inside != null && inside.actualRenderingPath == RenderingPath.DeferredShading && inside.GetComponent<Cabin>() == null) inside.gameObject.AddComponent<Cabin>();
            ImagePass.Assign(map ? null : inside != null ? inside : world);
            if (world != null && HighLogic.LoadedSceneIsFlight && FlightGlobals.ActiveVessel != null) SeeClose(world);
            if (world != null && world.GetComponent<LocalView>() == null) world.gameObject.AddComponent<LocalView>();
        }

        // KSP draws nothing nearer than about 20 cm. With the camera down in the grass that slices the ground open and shows the
        // sea beneath it, so the limit shrinks with the height above ground and returns as soon as there is room.
        float nearWas = -1; Camera nearCam;
        void SeeFar() { if (nearWas > 0 && nearCam != null) nearCam.nearClipPlane = nearWas; nearWas = -1; nearCam = null; }
        void SeeClose(Camera cam)
        {
            var up = (Vector3)FlightGlobals.upAxis; bool low = Physics.Raycast(cam.transform.position + up * .5f, -up, out var hit, 1.5f, 1 << 15, QueryTriggerInteraction.Ignore);
            if (low) { if (nearCam != cam) { SeeFar(); nearCam = cam; nearWas = cam.nearClipPlane; } cam.nearClipPlane = Mathf.Clamp((hit.distance - .5f) * .45f, .015f, nearWas); }
            else SeeFar();
        }

        void OnDestroy()
        {
            SeeFar(); ImagePass.Assign(null); foreach (var v in Resources.FindObjectsOfTypeAll<LocalView>()) DestroyImmediate(v); foreach (var v in Resources.FindObjectsOfTypeAll<Cabin>()) DestroyImmediate(v);
            if (bundle != null) bundle.Unload(true); if (raster != null) raster.Unload(true); if (Mask != null) Destroy(Mask); if (Grass != null) Destroy(Grass); if (Stone != null) Destroy(Stone); if (Tree != null) Destroy(Tree);
            if (Instance == this) Instance = null;
        }
    }
}
