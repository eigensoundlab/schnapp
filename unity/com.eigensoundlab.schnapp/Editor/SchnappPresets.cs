using System;
using UnityEditor;
using UnityEngine;

namespace Eigensoundlab.Schnapp.Editor
{
    [Serializable]
    internal sealed class PresetFile
    {
        public string specVersion;
        public PresetGroup[] groups;
    }

    [Serializable]
    internal sealed class PresetGroup
    {
        public string id;
        public string label;
        public string aspect;
        public Preset[] presets;
    }

    [Serializable]
    internal sealed class Preset
    {
        public string id;
        public string label;
        public int width;
        public int height;
        public string store;
    }

    /// <summary>Loads the capture presets shipped with the package (a copy of spec/presets.json).</summary>
    internal static class SchnappPresets
    {
        // GUID of presets.json.meta: finds the file whether the package is in Packages/ or imported into Assets/.
        const string PresetsGuid = "f4966f9649124a02b6524f68ddba4b02";

        static PresetGroup[] s_Groups;

        public static PresetGroup[] Groups
        {
            get
            {
                if (s_Groups == null)
                    Load();
                return s_Groups;
            }
        }

        public static Preset Find(string id)
        {
            if (string.IsNullOrEmpty(id))
                return null;
            foreach (var group in Groups)
            {
                if (group.presets == null)
                    continue;
                foreach (var preset in group.presets)
                {
                    if (preset.id == id)
                        return preset;
                }
            }
            return null;
        }

        static void Load()
        {
            s_Groups = Array.Empty<PresetGroup>();
            var path = AssetDatabase.GUIDToAssetPath(PresetsGuid);
            var asset = string.IsNullOrEmpty(path) ? null : AssetDatabase.LoadAssetAtPath<TextAsset>(path);
            if (asset == null)
            {
                Debug.LogWarning("[Schnapp] presets.json not found; only Game view and custom sizes are available.");
                return;
            }
            var file = JsonUtility.FromJson<PresetFile>(asset.text);
            if (file != null && file.groups != null)
                s_Groups = file.groups;
        }
    }
}
