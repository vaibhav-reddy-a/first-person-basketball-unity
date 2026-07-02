using UnityEngine;

namespace HoopsFPS
{
    /// <summary>
    /// Identifies what the ball hit, without requiring tags or layers to be
    /// configured in the project (everything stays code-only).
    /// </summary>
    public class SurfaceMarker : MonoBehaviour
    {
        public SurfaceKind kind;

        public static void Mark(GameObject go, SurfaceKind kind)
        {
            var m = go.GetComponent<SurfaceMarker>();
            if (m == null) m = go.AddComponent<SurfaceMarker>();
            m.kind = kind;
        }
    }
}
