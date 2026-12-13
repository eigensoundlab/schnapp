using UnityEngine;

namespace Eigensoundlab.Schnapp
{
    /// <summary>
    /// Hides this object (and by default its children) for the capture frame only:
    /// Renderers and Canvases are disabled, UI Toolkit documents are made invisible, then everything is restored.
    /// Use it on debug HUDs, FPS counters, dev buttons and gizmo-like helpers.
    /// </summary>
    [DisallowMultipleComponent]
    [AddComponentMenu("Schnapp/Exclude From Schnapp")]
    public sealed class ExcludeFromSchnapp : MonoBehaviour
    {
        [Tooltip("Also hide child objects.")]
        public bool includeChildren = true;
    }
}
