using UnityEngine;

namespace Firmament
{
    /// <summary>
    /// The game places its ground textures by adding up every shift of the world's origin since it began. After a long trip that sum is too
    /// large for the graphics card to hold to the centimetre and the ground turns to streaks. Starting the sum again moves the texture once, so
    /// it is done where nobody sees: in space, high up, or as the ship arrives somewhere new. Failing all those, before the streaks show.
    /// </summary>
    public class SteadyGround : MonoBehaviour
    {
        const float Worth = 20000, MustAt = 250000, Jump = 5000; Vector3 last;

        void LateUpdate()
        {
            if (!HighLogic.LoadedSceneIsFlight && HighLogic.LoadedScene != GameScenes.SPACECENTER) return;
            var sum = (Vector3)FloatingOrigin.TerrainShaderOffset; float size = sum.magnitude; bool jumped = (sum - last).magnitude > Jump; last = sum; if (size < Worth) return;
            var v = HighLogic.LoadedSceneIsFlight ? FlightGlobals.ActiveVessel : null;
            if (size > MustAt || jumped || v != null && v.altitude - System.Math.Max(v.terrainAltitude, 0) > 4000) { FloatingOrigin.ResetTerrainShaderOffset(); last = FloatingOrigin.TerrainShaderOffset; }
        }
    }
}
