using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;

namespace BreadPrototype
{
    // Title screen, a port of UI_Editor/title.html. Pictures and positions come from
    // Resources/BakeUI/title (written by UI_Editor/tools/export_title_to_unity.py).
    // "Picture" numbers are pixels of the 1672x941 title picture; "canvas" numbers are the 1280x720 UI canvas.
    public sealed partial class BreadAdventure
    {
        [Serializable] private class TitlePiece { public string file, kind; public float x, y, w, h, rot, opacity = 1; public bool flip; public float[] pivot; }
        [Serializable] private class TitleChalk { public string text, file, doodle; public float x, y, w, h; public float[] hit; }
        [Serializable] private class TitleData
        {
            public float[] size, hinge;
            public string background, grassMask, closedBackground; // closedBackground: mailbox painted out
            public TitlePiece door, mouth, closed, logo, brush;
            public TitlePiece[] items, extras;
            public TitleChalk[] chalk;
        }
        private sealed class TitleShot { public TitlePiece it; public float start, dur, fromX, fromY, arc, spin, flutter, phase; }

        // Timeline in seconds, same as the web page.
        private const float TitleRattleFrom = .7f, TitleRattleTo = 1.55f, TitleDoorOffFrom = 1.55f, TitleDoorOffTo = 1.7f;
        private const float TitleLidFrom = 1.66f, TitleLidTo = 2.05f, TitlePour = 1.8f, TitleGap = .035f;
        private static readonly Vector2[] TitleWrite = { new(.25f, .85f), new(.97f, 1.6f) };
        private const float TitleBrushOffFrom = 1.6f, TitleBrushOffTo = 1.95f;
        private const float TitleLineSplit = .485f; // where the logo splits into its two painted lines
        private static readonly Vector2 BrushTip = new(.12f, .86f); // bristle tip inside the brush picture

        private TitleData titleData;
        private readonly Dictionary<string, Texture2D> titleArt = new();
        private readonly List<TitleShot> titlePlan = new();
        private Material titleGrass;
        private Texture2D titlePuff;
        private float titleStart, titleLogoAt;
        private bool titleHelp;

        private float TitleTime => Now - titleStart;
        private float TitleSettledAt => titleLogoAt + .45f * (titleData?.chalk?.Length ?? 0) + .6f;

        // Shown once when the game starts; afterwards play goes on as it used to (naming or the intro).
        private void ShowTitle()
        {
            var json = Resources.Load<TextAsset>("BakeUI/title/title");
            if (json == null) { LeaveTitle(); return; }
            titleData = JsonUtility.FromJson<TitleData>(json.text);
            MakeTitlePlan();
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

        // ---------- the pour ----------

        private void MakeTitlePlan()
        {
            titlePlan.Clear();
            uint seed = 7;
            float hx = titleData.hinge[0], hy = titleData.hinge[1];
            float spawnX = hx - 70, spawnY = hy - 60;
            int Order(string kind) => kind == "letter" ? 0 : kind == "bread" ? 1 : 2;
            var items = titleData.items.OrderBy(i => Order(i.kind)).ThenByDescending(i => i.x + i.w).ToList();
            var crumbs = items.Where(i => i.kind == "crumb").ToList();
            var seq = new List<TitlePiece>();
            int n = 0;
            foreach (var it in items.Where(i => i.kind != "crumb"))
            {
                seq.Add(it);
                if (n++ % 2 == 1) { seq.AddRange(crumbs.Take(3)); crumbs.RemoveRange(0, Mathf.Min(3, crumbs.Count)); }
            }
            seq.AddRange(crumbs);
            float start = TitlePour;
            foreach (var it in seq)
            {
                float cx = it.x + it.w / 2, cy = it.y + it.h / 2;
                float dist = Vector2.Distance(new(cx, cy), new(spawnX, spawnY));
                bool letter = it.kind == "letter", crumb = it.kind == "crumb";
                var shot = new TitleShot
                {
                    it = it, start = start,
                    dur = (crumb ? .36f : letter ? .72f : .5f) + dist / 4200 + Rand(ref seed) * .08f,
                    fromX = spawnX + (Rand(ref seed) - .5f) * 30, fromY = spawnY + (Rand(ref seed) - .5f) * 30,
                    arc = (crumb ? 80 : 140) + Rand(ref seed) * 120,
                };
                shot.spin = (Rand(ref seed) < .5f ? -1 : 1) * (letter ? .6f : crumb ? 3 : 1.4f) * Mathf.PI * (.6f + Rand(ref seed));
                shot.flutter = letter ? 18 + Rand(ref seed) * 14 : 0;
                shot.phase = Rand(ref seed) * 6.28f;
                titlePlan.Add(shot);
                start += crumb ? TitleGap * .45f : TitleGap * (letter ? 1.6f : 1.2f);
            }
            titleLogoAt = Mathf.Max(TitleBrushOffTo, titlePlan.Count > 0 ? titlePlan.Max(p => p.start + p.dur) : 0) + .1f;
        }

        // Same small random generator as the web page (mulberry32), so the pour looks the same.
        private static float Rand(ref uint a)
        {
            a += 0x6D2B79F5;
            uint t = (a ^ (a >> 15)) * (1 | a);
            t = (t + ((t ^ (t >> 7)) * (61 | t))) ^ t;
            return (float)((t ^ (t >> 14)) / 4294967296.0);
        }

        private static float EaseOutBack(float t) { const float c = 1.9f; return 1 + (c + 1) * Mathf.Pow(t - 1, 3) + c * Mathf.Pow(t - 1, 2); }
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
            if (titleData == null) return;
            float t = TitleTime;
            Matrix4x4 canvas = GUI.matrix;
            // cover the letterbox too
            Fill(new Rect(-padding.x / scale, -padding.y / scale, Screen.width / scale, Screen.height / scale), new Color(.11f, .09f, .08f));
            DrawTitleBackground(t, scale, padding);

            float k = CanvasWidth / titleData.size[0];
            Matrix4x4 picture = canvas * Matrix4x4.Scale(new Vector3(k, k, 1));
            DrawTitleMailbox(t, picture);
            foreach (var shot in titlePlan) DrawTitleShot(shot, t, picture);
            GUI.matrix = canvas;
            DrawTitleLogo(t, canvas);
            DrawTitleChalk(t, canvas);
            GUI.matrix = canvas;
            GUI.color = Color.white;
            if (titleHelp) DrawTitleHelp();
        }

        private void DrawTitleBackground(float t, float scale, Vector2 padding)
        {
            // while the closed mailbox is up, the background has no mailbox, so the open one can't peek out
            Texture2D bg = TitleArt(t < TitleDoorOffFrom && !string.IsNullOrEmpty(titleData.closedBackground) ? titleData.closedBackground : titleData.background);
            if (bg == null) return;
            if (titleGrass == null)
            {
                Shader shader = Shader.Find("Hidden/BreadPrototype/TitleGrass");
                if (shader != null) titleGrass = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
            }
            if (titleGrass == null) { GUI.DrawTexture(new Rect(0, 0, CanvasWidth, CanvasHeight), bg); return; }
            titleGrass.SetTexture("_Mask", TitleArt(titleData.grassMask));
            titleGrass.SetFloat("_T", t);
            titleGrass.SetFloat("_Wind", 1);
            Matrix4x4 keep = GUI.matrix;
            GUI.matrix = Matrix4x4.identity;
            Graphics.DrawTexture(new Rect(padding.x, padding.y, CanvasWidth * scale, CanvasHeight * scale), bg, titleGrass);
            GUI.matrix = keep;
        }

        // Draws a picture-space rect with the origin moved to (px, py), turned and scaled there.
        private static void DrawAt(Matrix4x4 space, Texture2D tex, float px, float py, float radians, float sx, float sy, Rect local, float alpha = 1)
        {
            if (tex == null || alpha <= 0) return;
            GUI.matrix = space * Matrix4x4.TRS(new Vector3(px, py, 0), Quaternion.Euler(0, 0, radians * Mathf.Rad2Deg), new Vector3(sx, sy, 1));
            GUI.color = new Color(1, 1, 1, alpha);
            GUI.DrawTexture(local, tex);
        }

        private void DrawTitleMailbox(float t, Matrix4x4 pic)
        {
            float hx = titleData.hinge[0], hy = titleData.hinge[1];
            TitlePiece closed = titleData.closed;
            bool hasClosed = closed != null && !string.IsNullOrEmpty(closed.file);
            float rattle = 0, lift = 0;
            if (t > TitleRattleFrom && t < TitleRattleTo)
            {
                float u = (t - TitleRattleFrom) / (TitleRattleTo - TitleRattleFrom);
                rattle = Mathf.Sin(u * Mathf.PI * 7) * Mathf.Sin(u * Mathf.PI);
            }
            if (hasClosed && t < TitleDoorOffTo)
            {
                // the closed mailbox hops and rattles, then is swapped for the open one behind a puff of dust
                float px = closed.pivot[0], py = closed.pivot[1], sx = 1, sy = 1, alpha = 1;
                lift = Mathf.Abs(rattle) * 5;
                if (t >= TitleDoorOffFrom)
                {
                    float u = Mathf.Clamp01((t - TitleDoorOffFrom) / (TitleDoorOffTo - TitleDoorOffFrom));
                    sx = 1 + .05f * Mathf.Sin(u * Mathf.PI); sy = 1 - .05f * Mathf.Sin(u * Mathf.PI); alpha = 1 - u;
                }
                DrawAt(pic, TitleArt(closed.file), px, py, rattle * .012f, sx, sy, new Rect(closed.x - px, closed.y - py - lift, closed.w, closed.h), alpha);
            }
            else if (!hasClosed && t < TitleDoorOffTo)
            {
                TitlePiece d = titleData.door;
                float sy = t >= TitleDoorOffFrom ? 1 - EaseOutCubic(Mathf.Clamp01((t - TitleDoorOffFrom) / (TitleDoorOffTo - TitleDoorOffFrom))) : 1;
                DrawAt(pic, TitleArt(d.file), hx, hy, rattle * .06f, 1, Mathf.Max(sy, .001f), new Rect(d.x - hx, d.y - hy - Mathf.Abs(rattle) * 4, d.w, d.h));
            }
            if (t >= TitleLidFrom)
            {
                TitlePiece m = titleData.mouth;
                float s = EaseOutBack(Mathf.Clamp01((t - TitleLidFrom) / (TitleLidTo - TitleLidFrom)));
                DrawAt(pic, TitleArt(m.file), hx, hy, 0, .55f + .45f * s, Mathf.Max(s, .001f), new Rect(m.x - hx, m.y - hy, m.w, m.h));
            }
            if (hasClosed && t >= TitleDoorOffFrom - .05f && t < TitleDoorOffFrom + .6f) DrawTitlePuff(t - TitleDoorOffFrom + .05f, pic);
        }

        // Dust puff at the mailbox mouth: soft cream circles that swell and fade.
        private void DrawTitlePuff(float u, Matrix4x4 pic)
        {
            if (titlePuff == null) titlePuff = SoftDisc(64);
            float hx = titleData.hinge[0], hy = titleData.hinge[1];
            uint seed = 11;
            float alpha = .85f * (1 - Mathf.Clamp01((u - .15f) / .45f));
            GUI.matrix = pic;
            for (int i = 0; i < 14; i++)
            {
                float a = Rand(ref seed) * Mathf.PI * 2, d = (40 + Rand(ref seed) * 90) * EaseOutCubic(Mathf.Min(1, u / .45f));
                float x = hx - 60 + Mathf.Cos(a) * d * 1.3f, y = hy - 90 + Mathf.Sin(a) * d * .8f;
                float r = (26 + Rand(ref seed) * 30) * (.5f + .8f * EaseOutCubic(Mathf.Min(1, u / .3f)));
                GUI.color = new Color(1, .965f, .9f, alpha);
                GUI.DrawTexture(new Rect(x - r, y - r, r * 2, r * 2), titlePuff);
            }
        }

        private static Texture2D SoftDisc(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave };
            var pixels = new Color32[size * size];
            float c = (size - 1) / 2f;
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float d = Mathf.Sqrt((x - c) * (x - c) + (y - c) * (y - c)) / c;
                    pixels[y * size + x] = new Color32(255, 255, 255, (byte)(255 * Mathf.Clamp01((1 - d) * size / 4f)));
                }
            tex.SetPixels32(pixels);
            tex.Apply();
            return tex;
        }

        private void DrawTitleShot(TitleShot p, float t, Matrix4x4 pic)
        {
            if (t < p.start) return;
            TitlePiece it = p.it;
            float u = Mathf.Clamp01((t - p.start) / p.dur);
            float cx = it.x + it.w / 2, cy = it.y + it.h / 2, x, y, rot, sx = 1, sy = 1;
            if (u < 1)
            {
                float ux = EaseOutCubic(u) * .35f + u * .65f;
                x = p.fromX + (cx - p.fromX) * ux + Mathf.Sin(u * 9 + p.phase) * p.flutter * (1 - u);
                y = p.fromY + (cy - p.fromY) * u - p.arc * 4 * u * (1 - u);
                rot = p.spin * (1 - EaseOutCubic(u)) + (p.flutter > 0 ? Mathf.Sin(u * 11 + p.phase) * .35f * (1 - u) : 0);
                sx = sy = .35f + .65f * EaseOutCubic(Mathf.Min(1, u * 1.6f));
            }
            else
            {
                // landing squash
                float v = Mathf.Clamp01((t - p.start - p.dur) / .22f);
                float b = Mathf.Sin(v * Mathf.PI) * (1 - v) * (it.kind == "crumb" ? .1f : .2f);
                x = cx; y = cy + b * it.h * .25f; rot = 0; sx = 1 + b; sy = 1 - b;
            }
            DrawAt(pic, TitleArt(it.file), x, y + it.h / 2, rot, sx, sy, new Rect(-it.w / 2, -it.h, it.w, it.h));
        }

        // Reveals a band of a picture from the left with a soft edge; edge is the share revealed (can go past 0..1).
        private static void Wipe(Texture2D tex, Rect rect, float v0, float v1, float edge, float soft, float alpha)
        {
            if (tex == null || edge <= 0) return;
            float solid = Mathf.Clamp01(edge);
            GUI.color = new Color(1, 1, 1, alpha);
            if (solid > 0)
                GUI.DrawTextureWithTexCoords(new Rect(rect.x, rect.y, rect.width * solid, rect.height), tex, new Rect(0, v0, solid, v1 - v0));
            const int strips = 6;
            for (int i = 0; i < strips; i++)
            {
                float a = edge + soft * i / strips, b = edge + soft * (i + 1) / strips;
                if (a >= 1) break;
                b = Mathf.Min(b, 1);
                if (b <= 0) continue;
                a = Mathf.Max(a, 0);
                GUI.color = new Color(1, 1, 1, alpha * (1 - (i + .5f) / strips));
                GUI.DrawTextureWithTexCoords(new Rect(rect.x + rect.width * a, rect.y, rect.width * (b - a), rect.height), tex, new Rect(a, v0, b - a, v1 - v0));
            }
        }

        // The logo is painted on with the brush: top line, then bottom line. Other pictures drop in afterwards.
        private void DrawTitleLogo(float t, Matrix4x4 canvas)
        {
            TitlePiece L = titleData.logo;
            if (L != null && !string.IsNullOrEmpty(L.file))
            {
                Texture2D logo = TitleArt(L.file);
                GUI.matrix = canvas;
                Rect r = new(L.x, L.y, L.w, L.h);
                float p0 = EaseInOut(Mathf.Clamp01((t - TitleWrite[0].x) / (TitleWrite[0].y - TitleWrite[0].x)));
                float p1 = EaseInOut(Mathf.Clamp01((t - TitleWrite[1].x) / (TitleWrite[1].y - TitleWrite[1].x)));
                float split = r.height * TitleLineSplit;
                Wipe(logo, new Rect(r.x, r.y, r.width, split), 1 - TitleLineSplit, 1, p0 * 1.12f - .08f, .07f, L.opacity);
                Wipe(logo, new Rect(r.x, r.y + split, r.width, r.height - split), 0, 1 - TitleLineSplit, p1 * 1.12f - .08f, .07f, L.opacity);
                DrawTitleBrush(t, canvas, L, p0, p1);
            }
            if (titleData.extras == null) return;
            for (int n = 0; n < titleData.extras.Length; n++)
            {
                TitlePiece e = titleData.extras[n];
                float u = Mathf.Clamp01((t - titleLogoAt - n * .05f) / .7f);
                float s = .3f + .7f * EaseOutBack(u), y = (1 - EaseOutCubic(u)) * -260;
                DrawAt(canvas, TitleArt(e.file), e.x + e.w / 2, e.y + e.h / 2 + y, e.rot * Mathf.Deg2Rad, s * (e.flip ? -1 : 1), s,
                    new Rect(-e.w / 2, -e.h / 2, e.w, e.h), e.opacity * Mathf.Min(1, u * 3));
            }
        }

        private void DrawTitleBrush(float t, Matrix4x4 canvas, TitlePiece L, float p0, float p1)
        {
            TitlePiece B = titleData.brush;
            if (B == null || string.IsNullOrEmpty(B.file) || t >= TitleBrushOffTo) return;
            Vector2 TipAt(int line, float u) => new(
                L.x + L.w * (u * 1.12f - .08f),
                L.y + L.h * (line == 1 ? .5f + (1 - TitleLineSplit) / 2 : TitleLineSplit / 2) + Mathf.Sin(u * Mathf.PI * 9) * L.h * .11f);
            Vector2 at;
            float rot = 0, alpha = 1;
            float line0End = TitleWrite[0].y, line1Start = TitleWrite[1].x;
            if (t < line1Start)
            {
                at = TipAt(0, p0);
                if (t > line0End)
                {
                    // quick hop back to the start of the second line
                    float u = EaseInOut(Mathf.Clamp01((t - line0End) / (line1Start - line0End)));
                    Vector2 to = TipAt(1, 0);
                    at = Vector2.Lerp(at, to, u) - new Vector2(0, Mathf.Sin(u * Mathf.PI) * 40);
                }
                alpha = Mathf.Clamp01((t - TitleWrite[0].x + .15f) / .15f);
            }
            else if (t < TitleBrushOffFrom) at = TipAt(1, p1);
            else
            {
                // done: a last flick up and to the right, fading out
                float u = Mathf.Clamp01((t - TitleBrushOffFrom) / (TitleBrushOffTo - TitleBrushOffFrom)), e = EaseOutCubic(u);
                at = TipAt(1, 1) + new Vector2(90 * e, -110 * e); rot = 35 * e; alpha = 1 - u;
            }
            if (t < TitleBrushOffFrom) rot = Mathf.Sin(t * 30) * 6 - 8; // the brush wiggles while painting
            DrawAt(canvas, TitleArt(B.file), at.x, at.y, (B.rot + rot) * Mathf.Deg2Rad, 1, 1,
                new Rect(-B.w * BrushTip.x, -B.h * BrushTip.y, B.w, B.h), alpha * B.opacity);
        }

        // Chalk words on the bricks, scribbled on one after another; then their circle/underline.
        // "시작하기" starts the game, "게임 방법" opens the controls page.
        private void DrawTitleChalk(float t, Matrix4x4 canvas)
        {
            if (titleData.chalk == null) return;
            GUI.matrix = canvas;
            for (int i = 0; i < titleData.chalk.Length; i++)
            {
                TitleChalk c = titleData.chalk[i];
                float start = titleLogoAt + i * .45f;
                float u = Mathf.Clamp01((t - start) / .45f), d = Mathf.Clamp01((t - start - .4f) / .5f);
                Rect r = new(c.x, c.y, c.w, c.h);
                Rect hit = c.hit is { Length: 4 } ? new Rect(c.hit[0], c.hit[1], c.hit[2], c.hit[3]) : r;
                bool ready = !titleHelp && t >= TitleSettledAt;
                bool hovered = ready && hit.Contains(pointer);
                if (hovered)
                {
                    // a soft glow behind the words
                    GUI.color = new Color(1, .95f, .8f, .35f);
                    GUI.DrawTexture(new Rect(r.x - 3, r.y - 3, r.width + 6, r.height + 6), TitleArt(c.file));
                }
                Wipe(TitleArt(c.file), r, 0, 1, u * 1.15f - .08f, .08f, .93f);
                if (d > 0) Wipe(TitleArt(c.doodle), r, 0, 1, EaseInOut(d) * 1.1f, .06f, .93f);
                if (ready && Clicked(hit, hovered))
                {
                    if (c.text.Contains("방법")) titleHelp = true;
                    else { LeaveTitle(); return; }
                }
            }
        }

        private void DrawTitleHelp()
        {
            if (menuHeading == null) SetupMenuStyles();
            Fill(new Rect(0, 0, CanvasWidth, CanvasHeight), MenuDim);
            Art("menu_restart", new Rect(370, 103, 541, 516));
            GUI.Label(new Rect(468, 178, 332, 44), "게임 방법", menuHeading);
            for (int i = 0; i < HelpLines.Length; i++)
            {
                float y = 246 + i * 33;
                GUI.Label(new Rect(420, y, 170, 30), HelpLines[i].key, helpKey);
                GUI.Label(new Rect(612, y, 260, 30), HelpLines[i].what, helpText);
            }
            if (TapeButton(new Rect(436, 492, 160, 52), new Rect(448, 503, 135, 29), "돌아가기")) titleHelp = false;
            else if (TapeButton(new Rect(698, 492, 164, 52), new Rect(710, 503, 140, 31), "시작하기")) LeaveTitle();
        }
    }
}
