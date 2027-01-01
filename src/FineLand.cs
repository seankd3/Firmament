using UnityEngine;

namespace Firmament
{
    /// <summary>
    /// The game cuts land into squares, larger with distance, and far ridges come out saw-toothed. This has it keep each size farther
    /// out, while there is speed to spare: it means more to draw. The smallest square stays the size it was, so the ground a ship stands on does not change.
    /// </summary>
    public class FineLand : MonoBehaviour
    {
        const double Reach = 2; bool spare;
        PQS on; double[] split, merge; // the world being changed, and its own distances

        void Update()
        {
            var o = Options.Now; if (o.Quality > .95f) spare = true; else if (o.Quality < .7f) spare = false; // full quality is only reached with frames in hand; the gap keeps it from flapping
            var land = o.FineLand && spare && (HighLogic.LoadedSceneIsFlight || HighLogic.LoadedScene == GameScenes.SPACECENTER) ? FlightGlobals.currentMainBody?.pqsController : null;
            if (on != null && (on != land || !Ours())) { if (Ours()) Write(1); on = null; } // the game works its distances out afresh when a world is set up again
            if (on != null || land == null || !land.isStarted || land.subdivisionThresholds == null || land.collapseThresholds == null) return;
            on = land; split = (double[])land.subdivisionThresholds.Clone(); merge = (double[])land.collapseThresholds.Clone(); Write(Reach);
        }

        bool Ours() { var a = on.subdivisionThresholds; return a != null && a.Length == split.Length && a[0] == split[0] * Reach; }
        void Write(double k) { for (int i = 0; i < split.Length; i++) on.subdivisionThresholds[i] = split[i] * k; for (int i = 0; i < merge.Length; i++) on.collapseThresholds[i] = merge[i] * k; }
        void OnDestroy() { if (on != null && Ours()) Write(1); }
    }
}
