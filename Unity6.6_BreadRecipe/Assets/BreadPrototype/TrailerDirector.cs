using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace BreadPrototype
{
    // Trailer recording rig. Off until F9 is pressed in Play mode; while on, it takes the camera after the game's
    // own LateUpdate and plays the TrailerShot children in hierarchy order. The player can still be moved as usual.
    //   F9 trailer mode on/off · ] / [ next / previous cut · F10 replay the cut · F8 cycle HUD (shown → dialogue only → hidden)
    [DefaultExecutionOrder(1000)]
    public class TrailerDirector : MonoBehaviour
    {
        [SerializeField] private BreadAdventure game;

        public bool Active { get; private set; }
        public int Index { get; private set; }
        public TrailerShot[] Shots => GetComponentsInChildren<TrailerShot>(true);
        public TrailerShot Current => Active && Index < shots.Length ? shots[Index] : null;

        private TrailerShot[] shots = new TrailerShot[0];
        private float shotStart;
        private Vector3 heroAnchor;
        private Vector3 heroScale;
        private bool savedPostProcessing;
        private readonly Dictionary<Renderer, bool> hidden = new();
        private Volume volume;
        private DepthOfField dof;
        private Transform[] path = new Transform[0];
        private int pathIndex;
        private bool acted;
        // The game's save as it was before any staged cut moved the thief around; put back when Play mode ends.
        // Never serialized: a script reload would turn null into "" (Unity can't keep null strings), and with
        // Enter Play Mode Options skipping the scene reload, that "" reached OnDisable and deleted the save.
        [NonSerialized] private string saveBackup;
        [NonSerialized] private bool hasSaveBackup;

        private void Awake()
        {
            if (game == null) game = FindAnyObjectByType<BreadAdventure>();
            shots = Shots;
            foreach (TrailerShot shot in shots)
                foreach (GameObject occluder in shot.occluders)
                {
                    if (occluder == null) continue;
                    foreach (Collider c in occluder.GetComponentsInChildren<Collider>(true)) c.enabled = false;
                    occluder.SetActive(false);
                }
        }

        private void OnDisable()
        {
            if (Active) SetActive(false);
            if (hasSaveBackup)
            {
                if (!string.IsNullOrEmpty(saveBackup)) PlayerPrefs.SetString(BreadAdventure.TrailerSaveKey, saveBackup);
                else PlayerPrefs.DeleteKey(BreadAdventure.TrailerSaveKey);
                PlayerPrefs.Save();
                saveBackup = null;
                hasSaveBackup = false;
            }
            BreadAdventure.TrailerHud = BreadAdventure.TrailerHudMode.Shown;
        }

        private void Update()
        {
            if (game == null) return;
            if (Active) Act(Current);
#if UNITY_EDITOR
            // Trailer/capture hotkeys are editor-only. They must never activate in a player build.
            Keyboard keys = Keyboard.current;
            if (keys == null) return;
            if (keys.f9Key.wasPressedThisFrame) SetActive(!Active);
            if (keys.f8Key.wasPressedThisFrame)
                BreadAdventure.TrailerHud = (BreadAdventure.TrailerHudMode)(((int)BreadAdventure.TrailerHud + 1) % 3);
            if (!Active) return;
            if (keys.rightBracketKey.wasPressedThisFrame) Play(Index + 1);
            if (keys.leftBracketKey.wasPressedThisFrame) Play(Index - 1);
            if (keys.f10Key.wasPressedThisFrame) Play(Index);
#endif
        }

        public void SetActive(bool on)
        {
            if (on == Active || game == null || game.View == null) return;
            if (on)
            {
                shots = Shots;
                if (shots.Length == 0) { Debug.LogWarning("[트레일러] 컷이 없어요. TrailerShot을 자식으로 추가하세요."); return; }
                var data = game.View.GetUniversalAdditionalCameraData();
                savedPostProcessing = data.renderPostProcessing;
                Active = true;
                Play(Mathf.Clamp(Index, 0, shots.Length - 1));
            }
            else
            {
                Leave(Current);
                Active = false;
                game.View.GetUniversalAdditionalCameraData().renderPostProcessing = savedPostProcessing;
                BreadAdventure.TrailerHud = BreadAdventure.TrailerHudMode.Shown;
                Debug.Log("[트레일러] 촬영 모드 끔");
            }
        }

        public void Play(int index)
        {
            if (!Active) { Index = Mathf.Clamp(index, 0, Mathf.Max(0, shots.Length - 1)); SetActive(true); return; }
            Leave(Current);
            Index = (index % shots.Length + shots.Length) % shots.Length;
            TrailerShot shot = shots[Index];
            if (shot.stage)
            {
                if (!hasSaveBackup)
                {
                    saveBackup = PlayerPrefs.GetString(BreadAdventure.TrailerSaveKey, "");
                    hasSaveBackup = true;
                }
                game.TrailerStage(shot.place, shot.mission, shot.HeroStart, shot.pet);
            }
            path = shot.stage ? shot.Path() : new Transform[0];
            pathIndex = 0;
            acted = !shot.stage || shot.action == BreadAdventure.TrailerAction.None;
            shotStart = Time.time;
            Transform hero = game.Hero;
            heroAnchor = hero != null ? hero.position : Vector3.zero;
            if (hero != null)
            {
                heroScale = hero.localScale;
                hero.localScale = heroScale * shot.playerScale;
            }
            foreach (GameObject occluder in shot.occluders)
                if (occluder != null) occluder.SetActive(true);
            foreach (GameObject target in shot.hide)
                if (target != null)
                    foreach (Renderer r in target.GetComponentsInChildren<Renderer>(true))
                        if (!hidden.ContainsKey(r)) hidden[r] = r.forceRenderingOff;
            BreadAdventure.TrailerHud = shot.hud;
            Debug.Log($"[트레일러] {Index + 1}/{shots.Length} {shot.name}");
        }

        private void Leave(TrailerShot shot)
        {
            if (shot == null) return;
            game.TrailerRelease();
            Transform hero = game.Hero;
            if (hero != null && heroScale != Vector3.zero) hero.localScale = heroScale;
            heroScale = Vector3.zero;
            foreach (GameObject occluder in shot.occluders)
                if (occluder != null) occluder.SetActive(false);
            foreach (var pair in hidden)
                if (pair.Key != null) pair.Key.forceRenderingOff = pair.Value;
            hidden.Clear();
        }

        // Staged acting: walk the path after the delay, then the cut's one action at its time.
        private void Act(TrailerShot shot)
        {
            if (shot == null || !shot.stage) return;
            float t = Time.time - shotStart;
            if (t >= shot.walkDelay && pathIndex < path.Length)
            {
                if (path[pathIndex] == null || game.TrailerWalk(path[pathIndex].position, shot.pace)) pathIndex++;
                if (pathIndex >= path.Length) game.TrailerStop();
            }
            if (!acted && t >= shot.actionTime)
            {
                acted = true;
                game.TrailerAct(shot.action, shot.line);
            }
        }

        // Plays the given cuts one after another for automatic recording: each cut is staged, left to settle,
        // then replayed from the start while `started`/`ended` bracket the take.
        public IEnumerator AutoShoot(int[] indices, Action<TrailerShot, int> started, Action<TrailerShot, int> ended, Action finished,
            float settle = .8f, float tail = .6f)
        {
            yield return new WaitForSeconds(1.5f);
            shots = Shots;
            foreach (int i in indices)
            {
                if (i < 0 || i >= shots.Length) continue;
                Play(i);
                yield return new WaitForSeconds(settle);
                Play(i);
                started?.Invoke(shots[i], i);
                yield return new WaitForSeconds(shots[i].duration + tail);
                ended?.Invoke(shots[i], i);
                yield return null;
            }
            SetActive(false);
            finished?.Invoke();
        }

        private void LateUpdate()
        {
            TrailerShot shot = Current;
            if (shot == null) return;
            Camera view = game.View;
            foreach (Renderer r in hidden.Keys)
                if (r != null) r.forceRenderingOff = true;
            if (shot.useGameCamera)
            {
                view.GetUniversalAdditionalCameraData().renderPostProcessing = savedPostProcessing;
                if (volume != null) volume.weight = 0;
                return;
            }
            shot.Pose(Time.time - shotStart, out Vector3 position, out Quaternion rotation, out float fov);
            Transform hero = game.Hero;
            if (shot.followPlayer && hero != null) position += hero.position - heroAnchor;
            view.orthographic = false;
            view.fieldOfView = fov;
            view.transform.SetPositionAndRotation(position, rotation);
            // The game re-decides wall cutaways every frame from its own camera, so the trailer camera overrides after it.
            game.TrailerCutaway(position, shot.cutawayWalls);
            UpdateDepthOfField(shot, view, hero);
        }

        private void UpdateDepthOfField(TrailerShot shot, Camera view, Transform hero)
        {
            view.GetUniversalAdditionalCameraData().renderPostProcessing = shot.depthOfField || savedPostProcessing;
            if (volume == null)
            {
                var go = new GameObject("트레일러 배경 흐림") { hideFlags = HideFlags.DontSave };
                go.transform.SetParent(transform, false);
                volume = go.AddComponent<Volume>();
                volume.isGlobal = true;
                volume.priority = 100;
                volume.profile = ScriptableObject.CreateInstance<VolumeProfile>();
                dof = volume.profile.Add<DepthOfField>(true);
                dof.mode.Override(DepthOfFieldMode.Bokeh);
            }
            volume.weight = shot.depthOfField ? 1 : 0;
            if (!shot.depthOfField) return;
            float distance = shot.focusOnPlayer && hero != null
                ? Vector3.Distance(view.transform.position, hero.position + Vector3.up * .7f)
                : shot.focusDistance;
            dof.focusDistance.Override(distance);
            dof.aperture.Override(shot.aperture);
            // Physical focal length for this field of view on a 24 mm sensor, so narrow trailer FOVs blur like a real telephoto.
            dof.focalLength.Override(Mathf.Clamp(12f / Mathf.Tan(view.fieldOfView * .5f * Mathf.Deg2Rad), 1, 300));
        }
    }
}
