using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;
using Object = UnityEngine.Object;

namespace Eigensoundlab.Schnapp.Editor
{
    /// <summary>Temporarily hides <see cref="ExcludeFromSchnapp"/> objects and excluded layers for one capture.</summary>
    internal static class SchnappClean
    {
        internal sealed class State
        {
            internal readonly List<Behaviour> Behaviours = new List<Behaviour>();
            internal readonly List<Renderer> Renderers = new List<Renderer>();
            internal readonly List<VisualElement> Elements = new List<VisualElement>();
            internal readonly List<KeyValuePair<Camera, int>> CullingMasks = new List<KeyValuePair<Camera, int>>();
            internal readonly List<string> Rules = new List<string>();
        }

        public static State Hide(LayerMask excludeLayers)
        {
            var state = new State();

            int markers = 0;
            foreach (var marker in Object.FindObjectsByType<ExcludeFromSchnapp>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                if (!marker.isActiveAndEnabled)
                    continue;
                markers++;
                bool children = marker.includeChildren;

                foreach (var canvas in children ? marker.GetComponentsInChildren<Canvas>() : marker.GetComponents<Canvas>())
                {
                    if (!canvas.enabled)
                        continue;
                    canvas.enabled = false;
                    state.Behaviours.Add(canvas);
                }

                foreach (var renderer in children ? marker.GetComponentsInChildren<Renderer>() : marker.GetComponents<Renderer>())
                {
                    if (!renderer.enabled)
                        continue;
                    renderer.enabled = false;
                    state.Renderers.Add(renderer);
                }

                // Disabling a UIDocument rebuilds its tree, so its root is made invisible instead.
                foreach (var document in children ? marker.GetComponentsInChildren<UIDocument>() : marker.GetComponents<UIDocument>())
                {
                    var root = document.rootVisualElement;
                    if (root == null || !root.visible)
                        continue;
                    root.visible = false;
                    state.Elements.Add(root);
                }
            }
            if (markers > 0)
                state.Rules.Add("component:ExcludeFromSchnapp (" + markers + ")");

            int mask = excludeLayers.value;
            if (mask != 0)
            {
                foreach (var camera in Object.FindObjectsByType<Camera>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
                {
                    state.CullingMasks.Add(new KeyValuePair<Camera, int>(camera, camera.cullingMask));
                    camera.cullingMask &= ~mask;
                }
                state.Rules.Add("layers:" + string.Join(",", LayerNames(mask)));
            }

            return state;
        }

        public static void Restore(State state)
        {
            if (state == null)
                return;
            foreach (var behaviour in state.Behaviours)
            {
                if (behaviour != null)
                    behaviour.enabled = true;
            }
            foreach (var renderer in state.Renderers)
            {
                if (renderer != null)
                    renderer.enabled = true;
            }
            foreach (var element in state.Elements)
            {
                if (element != null)
                    element.visible = true;
            }
            foreach (var pair in state.CullingMasks)
            {
                if (pair.Key != null)
                    pair.Key.cullingMask = pair.Value;
            }
        }

        static IEnumerable<string> LayerNames(int mask)
        {
            for (int i = 0; i < 32; i++)
            {
                if ((mask & (1 << i)) == 0)
                    continue;
                var name = LayerMask.LayerToName(i);
                yield return string.IsNullOrEmpty(name) ? i.ToString() : name;
            }
        }
    }
}
