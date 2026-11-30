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

        // One editor layer. Text layers also carry their wording and lettering.
        [Serializable]
        public class Layer
        {
            public string id, type, text, font, color, align, valign, asset;
            public float x, y, w, h, size, opacity = 1;
            public bool hidden;
            public float[] points; // guide layers: [u0, v0, u1, v1, ...] relative to the layer box
            public Rect Rect => new(x, y, w, h);

            // A guide layer's points on the canvas, or null when the layer has fewer than two.
            public Vector2[] CanvasPoints()
            {
                if (points == null || points.Length < 4) return null;
                var result = new Vector2[points.Length / 2];
                for (int i = 0; i < result.Length; i++) result[i] = new Vector2(x + points[i * 2] * w, y + points[i * 2 + 1] * h);
                return result;
            }
        }

        private static Layout layout;
        private static DateTime loadedStamp;
        private static float nextCheck;

        // The layer's rectangle, or fallback when the layout or the layer is missing.
        public static Rect Rect(string screen, string layer, Rect fallback) => Find(screen, layer)?.Rect ?? fallback;

        public static bool HasScreen(string screen)
        {
            Refresh();
            if (layout?.spaces == null) return false;
            foreach (Space space in layout.spaces)
                if (space?.screens != null)
                    foreach (Screen s in space.screens)
                        if (s?.key == screen) return true;
            return false;
        }

        // The whole layer, or null when the layout or the layer is missing.
        public static Layer Find(string screen, string layer)
        {
            Refresh();
            if (layout?.spaces == null) return null;
            foreach (Space space in layout.spaces)
            {
                if (space?.screens == null) continue;
                foreach (Screen s in space.screens)
                {
                    if (s?.key != screen || s.layers == null) continue;
                    foreach (Layer l in s.layers)
                        if (l != null && l.id == layer) return l;
                }
            }
            return null;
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
