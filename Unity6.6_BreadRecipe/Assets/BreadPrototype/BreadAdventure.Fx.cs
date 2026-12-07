using System.Collections.Generic;
using UnityEngine;

namespace BreadPrototype
{
    // Effects: the same state changes that play sounds (BreadAdventure.Audio.cs) also play effects from the
    // scene's FxLibrary ("이펙트 · FX"). World effects are named after the templates under "이벤트 원본";
    // screen effects after the library's "UI 연출" entries. A missing name simply plays nothing.
    public partial class BreadAdventure
    {
        private FxLibrary fxLibrary;
        private bool fxSearched;
        private Matrix4x4 fxCanvasMatrix = Matrix4x4.identity;
        // Where things were drawn last frame (canvas coordinates), for screen effects triggered from Update.
        private readonly Dictionary<string, Rect> fxAnchors = new();

        private FxLibrary Fx
        {
            get
            {
                if (fxLibrary == null && !fxSearched) { fxLibrary = FindAnyObjectByType<FxLibrary>(); fxSearched = true; }
                return fxLibrary;
            }
        }

        private void WorldFx(string key, Vector3 at, Transform follow = null)
        {
            if (Fx != null) Fx.Play(key, at, follow);
        }

        private void UiFx(string key, Vector2 canvasPoint, float amount = 1)
        {
            if (Fx != null) Fx.PlayUi(key, canvasPoint, amount);
        }

        private void UiFxAt(string key, string anchor, float amount = 1)
        {
            if (fxAnchors.TryGetValue(anchor, out Rect r)) UiFx(key, r.center, amount);
        }

        // Remembers a rect drawn under the current GUI.matrix, in canvas coordinates.
        private void FxAnchor(string key, Rect drawn)
        {
            if (Event.current == null || Event.current.type != EventType.Repaint) return;
            Matrix4x4 toCanvas = fxCanvasMatrix.inverse * GUI.matrix;
            Vector2 a = toCanvas.MultiplyPoint3x4(drawn.min), b = toCanvas.MultiplyPoint3x4(drawn.max);
            fxAnchors[key] = Rect.MinMaxRect(Mathf.Min(a.x, b.x), Mathf.Min(a.y, b.y), Mathf.Max(a.x, b.x), Mathf.Max(a.y, b.y));
        }

        private void DrawUiFx()
        {
            if (Fx != null) Fx.DrawUi();
        }

        // Top of a character (its renderers' bounds), for bubbles over heads.
        private static Vector3 HeadOf(Transform body, float above = .35f)
        {
            Bounds? bounds = null;
            foreach (Renderer r in body.GetComponentsInChildren<Renderer>())
            {
                if (r is ParticleSystemRenderer) continue;
                if (bounds is Bounds b) { b.Encapsulate(r.bounds); bounds = b; }
                else bounds = r.bounds;
            }
            return bounds is Bounds found ? new Vector3(found.center.x, found.max.y + above, found.center.z) : body.position + Vector3.up * 2;
        }

        private void PlayFxChanges(AudioState was, AudioState now)
        {
            if (Fx == null || hero == null) return;
            Vector3 feet = hero.position, chest = hero.position + Vector3.up * .8f;
            if (was.Mode != now.Mode && was.Mode == ScreenMode.Baking) Fx.ClearUi();

            // --- baking (screen): only the finished bread gets a burst (see ResultFx)
            if (now.Mode == ScreenMode.Baking && now.Step != was.Step && now.Step == Step.Result) bakeResultFxPending = true;

            // --- stamps and coins (screen)
            if (now.Mode == ScreenMode.Stamp && was.Mode == ScreenMode.Stamp && now.Stamp > was.Stamp)
                UiFx("반짝 작게", new Vector2(StampKeyLefts[Mathf.Clamp(now.Stamp - 1, 0, StampKeyLefts.Length - 1)] + 35, 502));
            for (int i = 0; i < 3; i++)
                if ((now.DailyScore & ~was.DailyScore & (1 << i)) != 0) { UiFx("도장 잉크", new Vector2(490 + i * 150, 316)); UiFx("링", new Vector2(490 + i * 150, 316)); }
            if (now.DailyCoins > was.DailyCoins) UiFx("동전", new Vector2(CanvasWidth / 2, CanvasHeight / 2));
            if (now.CoinsSpent > was.CoinsSpent || now.GoodwillSpent > was.GoodwillSpent) WorldFx("반짝", chest);

            // --- village
            if (Gained(was.Finds, now.Finds)) WorldFx("반짝", chest);
            if (Gained(was.Chairs, now.Chairs)) WorldFx("먼지 퐁", feet);

            // --- break-ins
            if (now.Hiding != was.Hiding) WorldFx("먼지 퐁", feet);
            if (Gained(was.Clues, now.Clues)) WorldFx("반짝", chest);
            if (now.Stolen && !was.Stolen) WorldFx("훔치기", chest);
            if (now.Disposed && !was.Disposed) WorldFx("먼지 퐁", feet);
            for (int i = 0; i < 2; i++)
            {
                Transform body = watches[i].Body;
                if (body == null) continue;
                if (now.Chasing[i] && !was.Chasing[i]) WorldFx("놀람 !", HeadOf(body), body);
                bool rising = now.Suspicion[i] > DetectionThreshold * .3f && was.Suspicion[i] <= DetectionThreshold * .3f;
                if (rising && !now.Chasing[i] && Now - suspiciousFxAt[i] > 3) { WorldFx("의심 ?", HeadOf(body), body); suspiciousFxAt[i] = Now; }
            }
            if (Gained(was.AlarmClues, now.AlarmClues)) WorldFx("놀람 !", HeadOf(hero), hero);
        }

        private readonly float[] suspiciousFxAt = { -99, -99 };
        private bool bakeResultFxPending;

        // The finished (or burnt) bread gets its burst on the first frame the result is drawn.
        private void ResultFx(Rect art, bool success)
        {
            FxAnchor("result", art);
            if (!bakeResultFxPending) return;
            bakeResultFxPending = false;
            if (success) { UiFxAt("완성 반짝", "result"); UiFxAt("완성 꽃가루", "result"); UiFxAt("링", "result"); }
        }

        private void FootstepFx()
        {
            if (room == Room.Village && !Sneaking) WorldFx("발걸음 먼지", hero.position);
        }
    }
}
