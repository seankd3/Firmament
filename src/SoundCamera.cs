using System;
using System.Linq.Expressions;
using System.Reflection;
using UnityEngine;

namespace Firmament
{
    /// <summary>
    /// Once in a long while the flight camera's distance or angle turns into no number at all. The game never gets out of that by itself: the
    /// view goes black, or stops answering the mouse, until the scene is loaded again. The far worlds are placed by a running
    /// sum of the camera's moves, and are lost with it. This puts back the last good view and starts that sum again. Nothing is touched otherwise.
    /// </summary>
    [DefaultExecutionOrder(32000)]
    public class SoundCamera : MonoBehaviour
    {
        float pitch = .2f, heading, distance = 40;

        static readonly FieldInfo Sum = typeof(ScaledSpace).GetField("totalOffset", BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public);
        static readonly Func<Vector3d> GetSum = Sum != null ? Expression.Lambda<Func<Vector3d>>(Expression.Field(null, Sum)).Compile() : null;

        static bool Fine(float a) => !float.IsNaN(a) && !float.IsInfinity(a);
        static bool Fine(Vector3 a) => Fine(a.x) && Fine(a.y) && Fine(a.z);

        void LateUpdate() { Look(); Worlds(); }

        static void Worlds()
        {
            var far = ScaledSpace.Instance; if (far == null || GetSum == null || Fine((Vector3)GetSum())) return;
            Sum.SetValue(null, Vector3d.zero); int lost = 0;
            // Worlds go straight to their true places. The game reckons sunshine by where the sun stands here: put it beside the ship for a single frame and the ship burns.
            foreach (var b in FlightGlobals.Bodies) if (b.scaledBody != null && !Fine(b.scaledBody.transform.position)) { b.scaledBody.transform.position = ScaledSpace.LocalToScaledSpace(b.position); lost++; }
            var eye = ScaledCamera.Instance; if (eye != null && !Fine(eye.transform.position) && FlightCamera.fetch != null) eye.transform.position = ScaledSpace.LocalToScaledSpace(FlightCamera.fetch.mainCamera.transform.position);
            foreach (Transform t in far.transform) if (!Fine(t.localPosition)) { t.localPosition = Vector3.zero; lost++; } // marks on the map, set anew by the game each frame
            Debug.LogWarning("[Firmament] The far worlds lost their places (" + lost + "); set out afresh");
        }

        void Look()
        {
            var c = FlightCamera.fetch; var v = HighLogic.LoadedSceneIsFlight ? FlightGlobals.ActiveVessel : null; if (c == null || v == null || c.mainCamera == null) return;
            var lens = c.mainCamera.transform; var pivot = c.GetPivot();
            if (Fine(c.camPitch) && Fine(c.camHdg) && Fine(c.Distance) && Fine(lens.position) && Fine(pivot.position)) { pitch = c.camPitch; heading = c.camHdg; distance = c.Distance; return; }
            if (!Fine((Vector3)v.CoM)) return; // the ship itself is lost; there is nothing to look at
            Debug.LogWarning("[Firmament] The camera lost its place (pitch " + c.camPitch + ", heading " + c.camHdg + ", distance " + c.Distance + ", at " + lens.position + "); put back");
            c.camPitch = pitch; c.camHdg = heading; c.SetDistanceImmediate(distance); if (!Fine(pivot.position)) pivot.position = v.CoM; if (!Fine(pivot.rotation.x + pivot.rotation.w)) pivot.rotation = Quaternion.identity;
            if (!Fine(c.transform.localPosition)) c.transform.localPosition = Vector3.back * distance; if (!Fine(c.transform.localRotation.x + c.transform.localRotation.w)) c.transform.localRotation = Quaternion.identity;
            if (lens != c.transform && !Fine(lens.localPosition)) { lens.localPosition = Vector3.zero; lens.localRotation = Quaternion.identity; }
        }
    }
}
