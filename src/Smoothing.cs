using System;
using System.Reflection;
using KSP.Retooled.Rendering;
using UnityEngine;

namespace Firmament
{
    /// <summary>Gives smooth edges to players who never chose any, using Retooled's temporal smoothing. DLSS stays the player's
    /// own choice: at 1080p it left dark dashes along the horizon and thin poles. Any setting they made is left alone.</summary>
    public class Smoothing : MonoBehaviour
    {
        const BindingFlags Any = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
        int oldMode, oldShare; bool ours;

        static object Call(string name, params object[] a) { foreach (var m in typeof(AntiAliasing).GetMethods(Any)) if (m.Name == name && m.GetParameters().Length == a.Length) return m.Invoke(null, a); return null; }

        void Set(AntiAliasingMode m, int share) { GameSettings.ANTI_ALIASING_MODE = (int)m; GameSettings.SUPERSAMPLING = share; Call("Apply"); Debug.Log("[Firmament] Edge smoothing: " + m + " at " + share + "%"); }

        void Update()
        {
            bool want = Options.Now.Smooth && (HighLogic.LoadedSceneIsFlight || HighLogic.LoadedScene == GameScenes.SPACECENTER);
            if (!ours && want && GameSettings.ANTI_ALIASING_MODE == (int)AntiAliasingMode.Off && GameSettings.SUPERSAMPLING == 100)
            { oldMode = GameSettings.ANTI_ALIASING_MODE; oldShare = GameSettings.SUPERSAMPLING; ours = true; Set(AntiAliasingMode.Taa, 100); }
            else if (ours && !Options.Now.Smooth) Back();
        }

        void Back() { if (!ours) return; ours = false; GameSettings.ANTI_ALIASING_MODE = oldMode; GameSettings.SUPERSAMPLING = oldShare; Call("Apply"); }
        void OnDestroy() { try { Back(); } catch (Exception e) { Debug.LogWarning("[Firmament] Could not restore edge smoothing: " + e.Message); } }
    }
}
