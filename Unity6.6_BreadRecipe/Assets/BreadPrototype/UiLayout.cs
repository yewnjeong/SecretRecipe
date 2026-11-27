using System;
using System.IO;
using UnityEngine;

namespace BreadPrototype
{
    // Reads layer rectangles from the UI layout editor (UI_Editor/layout.json, 1280x720 canvas).
    // In the Unity editor the file is read straight from the editor folder and reloaded when it changes,
    // so a save in the editor shows up in Play mode right away. Builds use the copy that
    // UI_Editor/tools/export_to_unity.py writes to Resources/BakeUI/ui_layout.json.
    public static class UiLayout
    {
        [Serializable] private class Layout { public Space[] spaces; }
        [Serializable] private class Space { public Screen[] screens; }
        [Serializable] private class Screen { public string key; public Layer[] layers; }
        [Serializable] private class Layer { public string id; public float x, y, w, h; }

        private static Layout layout;
        private static DateTime loadedStamp;
        private static float nextCheck;

        // The layer's rectangle, or fallback when the layout or the layer is missing.
        public static Rect Rect(string screen, string layer, Rect fallback)
        {
            Refresh();
            if (layout?.spaces == null) return fallback;
            foreach (Space space in layout.spaces)
            {
                if (space?.screens == null) continue;
                foreach (Screen s in space.screens)
                {
                    if (s?.key != screen || s.layers == null) continue;
                    foreach (Layer l in s.layers)
                        if (l != null && l.id == layer) return new Rect(l.x, l.y, l.w, l.h);
                }
            }
            return fallback;
        }

        private static void Refresh()
        {
#if UNITY_EDITOR
            if (Time.unscaledTime < nextCheck && layout != null) return;
            nextCheck = Time.unscaledTime + 1;
            string path = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "..", "UI_Editor", "layout.json"));
            if (File.Exists(path))
            {
                DateTime stamp = File.GetLastWriteTimeUtc(path);
                if (layout != null && stamp == loadedStamp) return;
                try
                {
                    layout = JsonUtility.FromJson<Layout>(File.ReadAllText(path));
                    loadedStamp = stamp;
                    return;
                }
                catch (Exception e) { Debug.LogWarning("UI layout could not be read: " + e.Message); }
            }
#endif
            if (layout != null) return;
            TextAsset copy = Resources.Load<TextAsset>("BakeUI/ui_layout");
            layout = copy != null ? JsonUtility.FromJson<Layout>(copy.text) : new Layout();
        }
    }
}
