using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace BreadPrototype
{
    // Title screen, a live port of UI_Editor/tools/make_title_paint_gif.py:
    // the logo is chalked onto the wall, the mailbox rattles and bursts open, letters and bread pour out,
    // two scrolls fly up into the sky and "게임 시작" / "게임 방법" are written on them.
    // Pictures, positions and the already-rolled random flights come from Resources/BakeUI/title_paint
    // (written by UI_Editor/tools/export_title_paint_to_unity.py).
    // "Picture" numbers are pixels of the 1672x941 painting; "frame" numbers are the 1280x720 UI canvas.
    public sealed partial class BreadAdventure
    {
        [Serializable] private class PaintLogo { public string[] files; public float x, y, w, rot, imgW, imgH; }
        [Serializable] private class PaintBox { public string file; public float x, y, s, imgW, imgH; }
        [Serializable] private class PaintScroll { public string file, text, ink; public float imgW, imgH, cx, cy, w, rot, inkX, inkY, inkW, inkH, inkRot; }
        [Serializable] private class PaintItem { public string file; public float imgW, imgH, x, y, s, rot, start, dur, arc, spin, flutter, phase; }
        [Serializable] private class PaintLeaf { public float y, speed, phase, t0, size; }
        [Serializable] private class TitlePaint
        {
            public float[] size, write, rattle, scrollTimes, ink, mouth, pivot;
            public float pop, length, cloudSpeed, windWhite, grassSway;
            public PaintLogo logo;
            public PaintBox closed, open;
            public PaintScroll[] scrolls;
            public PaintItem[] items;
            public PaintLeaf[] leaves;
        }

        private TitlePaint titlePaint;
        private readonly Dictionary<string, Texture2D> titleArt = new();
        private readonly Material[] titleInk = new Material[4]; // two logo strokes, two scroll words
        private readonly float[] titleHover = new float[2];
        private Material titleBg;
        private Texture2D titlePuff, titleMist, titleLeaf;
        private float titleStart;
        private bool titleHelp;

        private int worldMask = ~0;

        private float TitleTime => Now - titleStart;

        // The title painting covers the whole screen, so the village under it isn't drawn (no geometry, no shadows).
        private void HideWorldUnderTitle()
        {
            if (view == null) return;
            if (mode == ScreenMode.Title)
            {
                if (view.cullingMask != 0) { worldMask = view.cullingMask; view.cullingMask = 0; }
            }
            else if (view.cullingMask == 0) view.cullingMask = worldMask;
        }
        private float TitleSettledAt => titlePaint.ink[3] + .1f; // both words written

        // Shown once when the game starts; afterwards play goes on as it used to (naming or the intro).
        private void ShowTitle()
        {
            var json = Resources.Load<TextAsset>("BakeUI/title_paint/title_paint");
            if (json == null) { LeaveTitle(); return; }
            titlePaint = JsonUtility.FromJson<TitlePaint>(json.text);
            titleStart = Now;
            titleHelp = false;
            mode = ScreenMode.Title;
        }

        private void LeaveTitle()
        {
            titleHelp = false;
            mode = ScreenMode.Explore;
            if (string.IsNullOrEmpty(progress.shopName)) BeginNaming("", "");
            else if (!progress.prologue) ShowIntro();
        }

        private void UpdateTitle(Keyboard keys)
        {
            if (keys == null) return;
            if (titleHelp)
            {
                if (keys.escapeKey.wasPressedThisFrame || keys.enterKey.wasPressedThisFrame) titleHelp = false;
                return;
            }
            bool any = keys.anyKey.wasPressedThisFrame || Mouse.current?.leftButton.wasPressedThisFrame == true;
            if (TitleTime < TitleSettledAt)
            {
                if (any) titleStart = Now - TitleSettledAt; // skip to the finished screen
                return;
            }
            if (keys.enterKey.wasPressedThisFrame || keys.spaceKey.wasPressedThisFrame || keys.eKey.wasPressedThisFrame) LeaveTitle();
        }

        private static float EaseOutCubic(float t) => 1 - Mathf.Pow(1 - t, 3);
        private static float EaseInOut(float u) => u < .5f ? 2 * u * u : 1 - Mathf.Pow(-2 * u + 2, 2) / 2;

        // ---------- drawing ----------

        private Texture2D TitleArt(string path)
        {
            if (string.IsNullOrEmpty(path)) return null;
            if (!titleArt.TryGetValue(path, out Texture2D texture)) titleArt[path] = texture = Resources.Load<Texture2D>(path);
            return texture;
        }

        private void DrawTitle(float scale, Vector2 padding)
        {
            if (titlePaint == null) return;
            float t = TitleTime;
            Matrix4x4 frame = GUI.matrix;
            // cover the letterbox too
            Fill(new Rect(-padding.x / scale, -padding.y / scale, Screen.width / scale, Screen.height / scale), new Color(.11f, .09f, .08f));
            DrawTitleBackground(t, scale, padding);
            GUI.matrix = frame;
            DrawTitleWind(t);

            Matrix4x4 pic = frame * Matrix4x4.Scale(new Vector3(CanvasWidth / titlePaint.size[0], CanvasWidth / titlePaint.size[0], 1));
            DrawTitleLogo(t, pic);
            DrawTitleLeaves(t, pic);
            DrawTitleMailbox(t, pic);
            DrawTitlePuff(t, pic);
            foreach (PaintItem it in titlePaint.items) DrawTitleItem(it, t, pic);
            for (int i = 0; i < titlePaint.scrolls.Length; i++) DrawTitleScroll(i, t, pic);
            GUI.matrix = frame;
            GUI.color = Color.white;
            if (titleHelp) DrawTitleHelp();
        }

        private void DrawTitleBackground(float t, float scale, Vector2 padding)
        {
            Texture2D bg = TitleArt("BakeUI/title_paint/bg");
            if (bg == null) return;
            if (titleBg == null)
            {
                Shader shader = Shader.Find("Hidden/BreadPrototype/TitlePaintBg");
                if (shader != null) titleBg = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
            }
            if (titleBg == null) { GUI.DrawTexture(new Rect(0, 0, CanvasWidth, CanvasHeight), bg); return; }
            Texture2D sky = TitleArt("BakeUI/title_paint/sky");
            if (sky != null) sky.wrapMode = TextureWrapMode.Mirror; // the clouds keep sliding left past the edge
            titleBg.SetTexture("_Sky", sky);
            titleBg.SetTexture("_Mask", TitleArt("BakeUI/title_paint/mask"));
            titleBg.SetFloat("_T", t);
            titleBg.SetFloat("_CloudSpeed", titlePaint.cloudSpeed);
            titleBg.SetFloat("_Sway", titlePaint.grassSway);
            GUI.matrix = Matrix4x4.identity;
            Graphics.DrawTexture(new Rect(padding.x, padding.y, CanvasWidth * scale, CanvasHeight * scale), bg, titleBg);
        }

        // Draws a rect around the origin moved to (px, py), turned and scaled there.
        private static void DrawAt(Matrix4x4 space, Texture2D tex, float px, float py, float radians, float sx, float sy, Rect local, float alpha = 1)
        {
            if (tex == null || alpha <= 0) return;
            GUI.matrix = space * Matrix4x4.TRS(new Vector3(px, py, 0), Quaternion.Euler(0, 0, radians * Mathf.Rad2Deg), new Vector3(sx, sy, 1));
            GUI.color = new Color(1, 1, 1, alpha);
            GUI.DrawTexture(local, tex);
        }

        // A picture of imgW x imgH drawn at scale s, centred on picture point (cx, cy) and turned by rot degrees.
        private static void Paste(Matrix4x4 pic, Texture2D tex, float imgW, float imgH, float cx, float cy, float s, float rot, float sx = 1, float sy = 1)
            => DrawAt(pic, tex, cx, cy, rot * Mathf.Deg2Rad, s * sx, s * sy, new Rect(-imgW / 2, -imgH / 2, imgW, imgH));

        // Written from the left up to share u, with a slanted soft edge, in the current GUI.matrix.
        private void DrawWritten(int slot, Texture2D tex, Rect rect, float u, float slant)
        {
            if (tex == null || u <= 0) return;
            if (titleInk[slot] == null)
            {
                Shader shader = Shader.Find("Hidden/BreadPrototype/TitleReveal");
                if (shader == null) { GUI.color = Color.white; GUI.DrawTexture(rect, tex); return; }
                titleInk[slot] = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
            }
            Material m = titleInk[slot];
            m.SetFloat("_Edge", u >= 1 ? 2 : u * (1 + slant) - slant);
            m.SetFloat("_Slant", slant);
            m.SetFloat("_Soft", 8f / tex.width);
            m.SetFloat("_Alpha", 1);
            Graphics.DrawTexture(rect, tex, m);
        }

        // ---------- the chalk logo ----------

        private void DrawTitleLogo(float t, Matrix4x4 pic)
        {
            PaintLogo L = titlePaint.logo;
            float[] w = titlePaint.write;
            float p0 = EaseInOut(Mathf.Clamp01((t - w[0]) / (w[1] - w[0]))), p1 = EaseInOut(Mathf.Clamp01((t - w[2]) / (w[3] - w[2])));
            if (p0 <= 0) return;
            float s = L.w / L.imgW, cx = L.x + L.imgW * s / 2, cy = L.y + L.imgH * s / 2;
            GUI.matrix = pic * Matrix4x4.TRS(new Vector3(cx, cy, 0), Quaternion.Euler(0, 0, L.rot), new Vector3(s, s, 1));
            var rect = new Rect(-L.imgW / 2, -L.imgH / 2, L.imgW, L.imgH);
            DrawWritten(0, TitleArt(L.files[0]), rect, p0, .18f);
            DrawWritten(1, TitleArt(L.files[1]), rect, p1, .18f);

            // chalk dust at the writing tip
            for (int line = 0; line < 2; line++)
            {
                if (t <= w[line * 2] || t >= w[line * 2 + 1]) continue;
                float u = line == 0 ? p0 : p1;
                float tx = L.x + L.w * (u * 1.1f - .05f) - cx;
                float ty = L.y + L.imgH * s * (line == 0 ? .28f : .7f) + Mathf.Sin(t * 40) * 18 - cy;
                float a = L.rot * Mathf.Deg2Rad;
                float x = cx + tx * Mathf.Cos(a) - ty * Mathf.Sin(a), y = cy + tx * Mathf.Sin(a) + ty * Mathf.Cos(a);
                var rnd = new System.Random((int)(t * 100));
                GUI.matrix = pic;
                for (int k = 0; k < 10; k++)
                {
                    float dx = Gauss(rnd, 0, 14), dy = Gauss(rnd, 8, 12), r = (1 + (float)rnd.NextDouble() * 1.6f) / (CanvasWidth / titlePaint.size[0]);
                    GUI.color = new Color(1, .99f, .94f, (120 + rnd.Next(111)) / 255f);
                    GUI.DrawTexture(new Rect(x + dx - r, y + dy - r, r * 2, r * 2), Puff);
                }
            }
        }

        private static float Gauss(System.Random rnd, float mean, float sigma)
            => mean + sigma * Mathf.Sqrt(-2 * Mathf.Log(1 - (float)rnd.NextDouble())) * Mathf.Cos(2 * Mathf.PI * (float)rnd.NextDouble());

        // ---------- the mailbox ----------

        private void DrawTitleMailbox(float t, Matrix4x4 pic)
        {
            if (t < titlePaint.pop)
            {
                float rot = 0, lift = 0;
                float[] r = titlePaint.rattle;
                if (t > r[0] && t < r[1])
                {
                    float u = (t - r[0]) / (r[1] - r[0]);
                    float pulse = Mathf.Sin(u * Mathf.PI * 8) * Mathf.Sin(u * Mathf.PI);
                    rot = pulse * 2.2f; lift = Mathf.Abs(pulse) * 7;
                }
                DrawRocking(pic, titlePaint.closed, rot, lift, 1, 1);
            }
            else
            {
                float u = Mathf.Clamp01((t - titlePaint.pop) / .35f), squash = Mathf.Sin(u * Mathf.PI) * (1 - u) * .12f;
                DrawRocking(pic, titlePaint.open, 0, 0, 1 + squash, 1 - squash);
            }
        }

        // The mailbox rocks around the bottom of its post.
        private void DrawRocking(Matrix4x4 pic, PaintBox box, float rot, float lift, float sx, float sy)
        {
            float cx = box.x + box.imgW * box.s / 2, cy = box.y + box.imgH * box.s / 2;
            float px = titlePaint.pivot[0], py = titlePaint.pivot[1], a = rot * Mathf.Deg2Rad;
            float dx = cx - px, dy = (cy - py) * sy;
            Paste(pic, TitleArt(box.file), box.imgW, box.imgH,
                px + dx * Mathf.Cos(a) - dy * Mathf.Sin(a), py + dx * Mathf.Sin(a) + dy * Mathf.Cos(a) - lift, box.s, rot, sx, sy);
        }

        private Texture2D Puff => titlePuff != null ? titlePuff : titlePuff = SoftDisc(64, false);

        // Dust puff at the mailbox mouth: cream circles that swell and fade.
        private void DrawTitlePuff(float t, Matrix4x4 pic)
        {
            float u = t - titlePaint.pop;
            if (u <= -.02f || u >= .7f) return;
            var rnd = new System.Random(11);
            float mx = titlePaint.mouth[0], my = titlePaint.mouth[1];
            GUI.matrix = pic;
            for (int i = 0; i < 16; i++)
            {
                float ang = (float)rnd.NextDouble() * Mathf.PI * 2, dist = (40 + (float)rnd.NextDouble() * 110) * EaseOutCubic(Mathf.Clamp01(u / .45f));
                float x = mx + 20 + Mathf.Cos(ang) * dist * 1.3f, y = my - 70 + Mathf.Sin(ang) * dist * .8f;
                float r = (24 + (float)rnd.NextDouble() * 30) * (.5f + .8f * EaseOutCubic(Mathf.Clamp01(u / .3f)));
                GUI.color = new Color(1, .973f, .92f, .86f * (1 - Mathf.Clamp01((u - .15f) / .5f)));
                GUI.DrawTexture(new Rect(x - r, y - r, r * 2, r * 2), Puff);
            }
        }

        // ---------- the pour ----------

        private void DrawTitleItem(PaintItem it, float t, Matrix4x4 pic)
        {
            if (t < it.start) return;
            Texture2D tex = TitleArt(it.file);
            float u = Mathf.Clamp01((t - it.start) / it.dur);
            if (u < 1)
            {
                float mx = titlePaint.mouth[0], my = titlePaint.mouth[1], ux = EaseOutCubic(u) * .35f + u * .65f;
                float x = mx + (it.x - mx) * ux + Mathf.Sin(u * 9 + it.phase) * it.flutter * (1 - u);
                float y = my + (it.y - my) * u - it.arc * 4 * u * (1 - u);
                float grow = .35f + .65f * EaseOutCubic(Mathf.Min(1, u * 1.6f));
                Paste(pic, tex, it.imgW, it.imgH, x, y, it.s * grow, it.rot + it.spin * (1 - EaseOutCubic(u)));
            }
            else
            {
                // landing squash
                float v = Mathf.Clamp01((t - it.start - it.dur) / .22f), b = Mathf.Sin(v * Mathf.PI) * (1 - v) * .18f;
                Paste(pic, tex, it.imgW, it.imgH, it.x, it.y + b * 10, it.s, it.rot, 1 + b, 1 - b);
            }
        }

        // ---------- the scrolls: the menu ----------

        // "게임 시작" starts the game, "게임 방법" opens the controls page.
        private void DrawTitleScroll(int i, float t, Matrix4x4 pic)
        {
            PaintScroll sc = titlePaint.scrolls[i];
            float t0 = titlePaint.scrollTimes[i * 2], t1 = titlePaint.scrollTimes[i * 2 + 1];
            if (t < t0) return;
            Texture2D tex = TitleArt(sc.file);
            float s = sc.w / sc.imgW, u = Mathf.Clamp01((t - t0) / (t1 - t0));
            if (u < 1)
            {
                // out of the mouth, a loop up over the wall, then drifting left into place
                float e = EaseInOut(u);
                Vector2 p0 = new(titlePaint.mouth[0] - 30, titlePaint.mouth[1] - 40), p1 = new(1120 - i * 60, 40 + i * 30);
                Vector2 p2 = new(sc.cx + 260, sc.cy - 120), p3 = new(sc.cx, sc.cy);
                Vector2 p = (1 - e) * (1 - e) * (1 - e) * p0 + 3 * (1 - e) * (1 - e) * e * p1 + 3 * (1 - e) * e * e * p2 + e * e * e * p3;
                p.y += Mathf.Sin(u * 14 + i) * 14 * (1 - u);
                float flip = Mathf.Abs(Mathf.Cos(u * Mathf.PI * 5 + i)); // paper turning over in the wind
                float sy = .25f + .75f * (u < .8f ? flip : Mathf.Max(flip, (u - .8f) / .2f));
                float rot = sc.rot + Mathf.Sin(u * 9 + i * 2) * 28 * (1 - u);
                Paste(pic, tex, sc.imgW, sc.imgH, p.x, p.y, s * (.2f + .8f * EaseOutCubic(Mathf.Min(1, u * 1.4f))), rot, 1, sy);
                return;
            }

            float k = t - t1;
            float bob = Mathf.Sin(k * 1.7f + i * 1.3f) * 7, turn = sc.rot + Mathf.Sin(k * 1.3f + i) * 1.6f;
            float settle = Mathf.Sin(Mathf.Clamp01(k / .5f) * Mathf.PI) * (1 - Mathf.Clamp01(k / .5f)) * .06f;
            float cx = sc.cx, cy = sc.cy + bob;

            // pointer in the scroll's own picture pixels, to click the words
            bool ready = !titleHelp && t >= TitleSettledAt;
            Vector2 local = Vector2.negativeInfinity;
            if (ready)
            {
                float a = -turn * Mathf.Deg2Rad, dx = pointer.x * titlePaint.size[0] / CanvasWidth - cx, dy = pointer.y * titlePaint.size[0] / CanvasWidth - cy;
                local = new Vector2((dx * Mathf.Cos(a) - dy * Mathf.Sin(a)) / s + sc.imgW / 2, (dx * Mathf.Sin(a) + dy * Mathf.Cos(a)) / s + sc.imgH / 2);
            }
            bool hovered = local.x > sc.imgW * .05f && local.x < sc.imgW * .97f && local.y > sc.imgH * .08f && local.y < sc.imgH * .92f;
            titleHover[i] = Mathf.MoveTowards(titleHover[i], hovered ? 1 : 0, Time.unscaledDeltaTime * 6);
            float grow = 1 + .05f * EaseOutCubic(titleHover[i]);

            Matrix4x4 scroll = pic * Matrix4x4.TRS(new Vector3(cx, cy, 0), Quaternion.Euler(0, 0, turn),
                new Vector3(s * grow * (1 + settle), s * grow * (1 - settle), 1));
            GUI.matrix = scroll;
            GUI.color = Color.white;
            GUI.DrawTexture(new Rect(-sc.imgW / 2, -sc.imgH / 2, sc.imgW, sc.imgH), tex);

            float iu = Mathf.Clamp01((t - titlePaint.ink[i * 2]) / (titlePaint.ink[i * 2 + 1] - titlePaint.ink[i * 2]));
            if (iu > 0)
            {
                float ix = sc.inkX + sc.inkW / 2 - sc.imgW / 2, iy = sc.inkY + sc.inkH / 2 - sc.imgH / 2;
                GUI.matrix = scroll * Matrix4x4.TRS(new Vector3(ix, iy, 0), Quaternion.Euler(0, 0, sc.inkRot), Vector3.one);
                DrawWritten(2 + i, TitleArt(sc.ink), new Rect(-sc.inkW / 2, -sc.inkH / 2, sc.inkW, sc.inkH), EaseInOut(iu), .05f);
            }

            // a stable rect stands for this scroll in Clicked's press/release check
            if (ready && Clicked(new Rect(-1000 - i, 0, 1, 1), hovered))
            {
                if (sc.text.Contains("방법")) titleHelp = true;
                else LeaveTitle();
            }
        }

        // ---------- wind and leaves ----------

        // Soft, misty wind streaks sweeping right to left across the sky now and then (frame pixels).
        private static readonly Vector4[] TitleGusts = { new(3.4f, .2f, 150, 34), new(4.1f, 1.9f, 300, 40), new(3.8f, 3.1f, 430, 30) };

        private void DrawTitleWind(float t)
        {
            if (titleMist == null) titleMist = SoftDisc(64, true);
            const int n = 48;
            var pts = new Vector2[n];
            for (int k = 0; k < TitleGusts.Length; k++)
            {
                Vector4 gst = TitleGusts[k];
                if (t < gst.y) continue;
                float u = Mathf.Repeat(t - gst.y, gst.x) / 2.4f;
                if (u > 1) continue;
                float head = 1000 - u * 1250, fade = Mathf.Sin(u * Mathf.PI);
                for (int i = 0; i < n; i++)
                {
                    float x = head + i * 8, y = gst.z + Mathf.Sin(x * .009f + k + t * .8f) * gst.w;
                    if (i < 8) // curl at the leading end
                    {
                        float a = (8 - i) / 8f * Mathf.PI * .9f;
                        y -= Mathf.Sin(a) * 16; x -= (1 - Mathf.Cos(a)) * 10;
                    }
                    pts[i] = new Vector2(x, y);
                }
                // strongest just behind the head, fading out to nothing along the tail
                for (int j = 0; j < n - 1; j++)
                {
                    float s = (j + .5f) / (n - 1);
                    float env = Mathf.Clamp01(s < .3f ? Mathf.Pow(Mathf.Sin(Mathf.PI * Mathf.Min(1, s * 1.6f)), .6f) * Mathf.Pow(1 - s, .7f) : Mathf.Pow(1 - s, 1.2f) * 1.25f);
                    Vector2 c = (pts[j] + pts[j + 1]) / 2;
                    MistDot(c, 10 + 18 * env + 18, .6f * fade * env * titlePaint.windWhite);
                    MistDot(c, 2 + 4 * env + 5, .6f * fade * env * titlePaint.windWhite);
                }
            }
        }

        // One dab of a streak; dabs sit 8px apart and overlap, so each is fainter than the streak it builds.
        private void MistDot(Vector2 c, float size, float alpha)
        {
            if (alpha <= .002f) return;
            float overlaps = Mathf.Max(1, size / 8 * .6f);
            GUI.color = new Color(236 / 255f, 246 / 255f, 1, 1 - Mathf.Pow(1 - Mathf.Min(alpha, .99f), 1 / overlaps));
            GUI.DrawTexture(new Rect(c.x - size / 2, c.y - size / 2, size, size), titleMist);
        }

        // A few green leaves riding the wind from right to left (picture pixels).
        private void DrawTitleLeaves(float t, Matrix4x4 pic)
        {
            if (titleLeaf == null) titleLeaf = LeafShape();
            foreach (PaintLeaf lf in titlePaint.leaves)
            {
                float k = Mathf.Repeat(t - lf.t0, titlePaint.length), x = 1700 - k * lf.speed;
                if (x < -40) continue;
                float y = lf.y + Mathf.Sin(k * 2 + lf.phase) * 30 + k * 12, r = lf.size;
                GUI.matrix = pic * Matrix4x4.TRS(new Vector3(x, y, 0), Quaternion.Euler(0, 0, (k * 3 + lf.phase) * Mathf.Rad2Deg), Vector3.one);
                GUI.color = new Color(176 / 255f, 214 / 255f, 96 / 255f, 230 / 255f);
                GUI.DrawTexture(new Rect(-1.6f * r, -.6f * r, 3.2f * r, 1.2f * r), titleLeaf);
            }
        }

        // ---------- generated shapes ----------

        private static Texture2D SoftDisc(int size, bool misty)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave };
            var pixels = new Color32[size * size];
            float c = (size - 1) / 2f;
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float d = Mathf.Sqrt((x - c) * (x - c) + (y - c) * (y - c)) / c;
                    float a = misty ? Mathf.Exp(-d * d * 4) * Mathf.Clamp01((1 - d) * 4) : Mathf.Clamp01((1 - d) * size / 10f);
                    pixels[y * size + x] = new Color32(255, 255, 255, (byte)(255 * a));
                }
            tex.SetPixels32(pixels);
            tex.Apply();
            return tex;
        }

        // A diamond: pointed at both ends, widest in the middle.
        private static Texture2D LeafShape()
        {
            const int w = 64, h = 24;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave };
            var pixels = new Color32[w * h];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float d = Mathf.Abs((x + .5f) / w * 2 - 1) + Mathf.Abs((y + .5f) / h * 2 - 1);
                    pixels[y * w + x] = new Color32(255, 255, 255, (byte)(255 * Mathf.Clamp01((1 - d) * 10)));
                }
            tex.SetPixels32(pixels);
            tex.Apply();
            return tex;
        }

        private void DrawTitleHelp()
        {
            if (menuHeading == null) SetupMenuStyles();
            Fill(new Rect(0, 0, CanvasWidth, CanvasHeight), MenuDim);
            int pick = DrawHelpPage("게임 시작");
            if (pick == 1) titleHelp = false;
            else if (pick == 2) LeaveTitle();
        }
    }
}
