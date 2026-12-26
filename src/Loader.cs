using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnityEngine;
using UnityEngine.SceneManagement;

[assembly: AssemblyVersion("0.1.0.0")]
[assembly: KSPAssembly("Firmament", 0, 1)]

namespace Firmament
{
    [KSPAddon(KSPAddon.Startup.MainMenu, true)]
    public class Loader : MonoBehaviour
    {
        public static Loader Instance { get; private set; }
        public readonly Dictionary<string, ComputeShader> Shaders = new Dictionary<string, ComputeShader>();
        public Material Mask { get; private set; }
        public Material Grass { get; private set; }
        AssetBundle bundle, raster;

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
            bundle = AssetBundle.LoadFromFile(KSPUtil.ApplicationRootPath + "GameData/Firmament/Shaders/firmament.bundle");
            if (bundle == null) { Debug.LogError("[Firmament] Shader bundle missing; staying off"); enabled = false; return; }
            foreach (var cs in bundle.LoadAllAssets<ComputeShader>()) Shaders[cs.name] = cs;
            raster = AssetBundle.LoadFromFile(KSPUtil.ApplicationRootPath + "GameData/Firmament/Shaders/firmament-raster.bundle");
            var blade = raster?.LoadAllAssets<Shader>().FirstOrDefault(s => s.name == "Firmament/Grass"); if (blade != null && blade.isSupported) Grass = new Material(blade); else Debug.LogWarning("[Firmament] Grass shader unavailable");
            gameObject.AddComponent<OptionsWindow>();
            var mask = raster?.LoadAllAssets<Shader>().FirstOrDefault(s => s.name == "Firmament/Mask");
            if (mask != null && mask.isSupported) Mask = new Material(mask); else Debug.LogWarning("[Firmament] Surface mask unavailable; parts and ground share one material response");
            Debug.Log("[Firmament] Loaded " + Shaders.Count + " shader sets");
        }

        // Scene cameras come and go, so attach whenever one shows up without a view.
        void LateUpdate()
        {
            if (HighLogic.LoadedScene != GameScenes.FLIGHT && HighLogic.LoadedScene != GameScenes.SPACECENTER) return;
            foreach (var cam in Camera.allCameras)
                if (cam.name == "Camera 00" && cam.GetComponent<LocalView>() == null) cam.gameObject.AddComponent<LocalView>();
        }

        void OnDestroy()
        {
            foreach (var v in Resources.FindObjectsOfTypeAll<LocalView>()) DestroyImmediate(v);
            if (bundle != null) bundle.Unload(true); if (raster != null) raster.Unload(true); if (Mask != null) Destroy(Mask); if (Grass != null) Destroy(Grass);
            if (Instance == this) Instance = null;
        }
    }
}
