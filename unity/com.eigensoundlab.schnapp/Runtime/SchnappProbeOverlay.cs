using UnityEngine;

namespace Eigensoundlab.Schnapp
{
    /// <summary>
    /// Internal helper for the Schnapp OBS bridge: fills the whole game render area with one solid colour,
    /// drawn with IMGUI on top of cameras and UI, so OBS can find the app area in its capture.
    /// Works in Edit and Play mode, in every render pipeline and in the Device Simulator.
    /// Created and destroyed by the editor package within about a second.
    /// </summary>
    [ExecuteAlways]
    [AddComponentMenu("")]
    public sealed class SchnappProbeOverlay : MonoBehaviour
    {
        public Color color = Color.magenta;

        void OnGUI()
        {
            GUI.depth = int.MinValue;
            if (Event.current.type != EventType.Repaint)
                return;
            var previous = GUI.color;
            GUI.color = color;
            GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), Texture2D.whiteTexture, ScaleMode.StretchToFill, false);
            GUI.color = previous;
        }
    }
}
