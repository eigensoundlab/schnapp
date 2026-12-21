using System;
using System.Collections.Generic;
using UnityEngine;

namespace Eigensoundlab.Schnapp
{
    /// <summary>
    /// Runtime entry point. In the Editor, calls go to the Schnapp editor tools.
    /// In player builds nothing is listening, so <see cref="Capture"/> returns false and does nothing.
    /// </summary>
    /// <example>
    /// <code>
    /// Schnapp.SetState("level", 3);
    /// Schnapp.SetParameter("fogDensity", 0.02f);
    /// Schnapp.Capture("boss_intro");
    /// Schnapp.StartClip("boss_fight"); Schnapp.Mark("phase 2"); Schnapp.StopClip();
    /// </code>
    /// </example>
    public static class Schnapp
    {
        static readonly Dictionary<string, object> s_State = new Dictionary<string, object>();
        static readonly Dictionary<string, object> s_Parameters = new Dictionary<string, object>();

        /// <summary>Set by the Schnapp editor package. Receives the capture label (may be null).</summary>
        public static Action<string> CaptureHandler { get; set; }

        /// <summary>Set by the Schnapp editor package when the OBS bridge is available.</summary>
        public static Action<string> ClipStartHandler { get; set; }

        /// <summary>Set by the Schnapp editor package when the OBS bridge is available.</summary>
        public static Action ClipStopHandler { get; set; }

        /// <summary>Set by the Schnapp editor package when the OBS bridge is available.</summary>
        public static Action<string> MarkHandler { get; set; }

        /// <summary>Game or app state written to <c>scene.state</c> of each capture record.</summary>
        public static IReadOnlyDictionary<string, object> State => s_State;

        /// <summary>Named parameters written to <c>research.parameters</c> of each capture record.</summary>
        public static IReadOnlyDictionary<string, object> Parameters => s_Parameters;

        /// <summary>Requests a capture with the current Schnapp settings. Returns false when no handler is installed (player builds).</summary>
        /// <param name="label">Optional label, e.g. "boss_intro". Stored as <c>capture.label</c> and usable in file names.</param>
        public static bool Capture(string label = null)
        {
            var handler = CaptureHandler;
            if (handler == null)
                return false;
            handler(label);
            return true;
        }

        /// <summary>Starts an OBS recording through the Schnapp OBS bridge. Returns false when no bridge is installed (player builds).</summary>
        /// <param name="label">Optional label, stored as <c>capture.label</c> in the clip's record.</param>
        public static bool StartClip(string label = null)
        {
            var handler = ClipStartHandler;
            if (handler == null)
                return false;
            handler(label);
            return true;
        }

        /// <summary>Stops the OBS recording; the bridge writes the clip's capture record next to the video.</summary>
        public static bool StopClip()
        {
            var handler = ClipStopHandler;
            if (handler == null)
                return false;
            handler();
            return true;
        }

        /// <summary>Adds a marker at the current time of the OBS recording (in the clip record, and as an OBS chapter where supported).</summary>
        public static bool Mark(string label)
        {
            var handler = MarkHandler;
            if (handler == null)
                return false;
            handler(label);
            return true;
        }

        /// <summary>Sets a state value. Use strings, numbers, bools, or lists and dictionaries of those.</summary>
        public static void SetState(string key, object value)
        {
            if (string.IsNullOrEmpty(key))
                throw new ArgumentException("Key must not be empty.", nameof(key));
            s_State[key] = value;
        }

        public static bool RemoveState(string key) => key != null && s_State.Remove(key);

        public static void ClearState() => s_State.Clear();

        /// <summary>Sets a research parameter (seed, condition values, tuning constants).</summary>
        public static void SetParameter(string key, object value)
        {
            if (string.IsNullOrEmpty(key))
                throw new ArgumentException("Key must not be empty.", nameof(key));
            s_Parameters[key] = value;
        }

        public static bool RemoveParameter(string key) => key != null && s_Parameters.Remove(key);

        public static void ClearParameters() => s_Parameters.Clear();

        // Static fields survive entering Play mode when domain reload is off (the default since Unity 6.6),
        // so state and parameters are cleared explicitly. CaptureHandler is owned by the Editor and kept.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetOnEnterPlayMode()
        {
            s_State.Clear();
            s_Parameters.Clear();
        }
    }
}
