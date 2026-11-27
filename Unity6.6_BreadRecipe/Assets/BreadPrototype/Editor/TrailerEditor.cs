using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace BreadPrototype
{
    [CustomEditor(typeof(TrailerShot))]
    public class TrailerShotEditor : UnityEditor.Editor
    {
        private static float previewTime;
        private static RenderTexture previewTexture;
        private static Camera previewCamera;

        public override void OnInspectorGUI()
        {
            var shot = (TrailerShot)target;
            if (!string.IsNullOrEmpty(shot.note)) EditorGUILayout.HelpBox(shot.note, MessageType.None);

            SceneView sceneView = SceneView.lastActiveSceneView;
            using (new EditorGUI.DisabledScope(sceneView == null))
            {
                EditorGUILayout.LabelField("씬 뷰로 구도 잡기", EditorStyles.boldLabel);
                using (new EditorGUILayout.HorizontalScope())
                {
                    if (GUILayout.Button("씬 뷰 → 시작 구도")) SaveFromSceneView(shot.transform, sceneView, shot);
                    if (GUILayout.Button("씬 뷰 → 끝 구도")) SaveFromSceneView(EnsureEnd(shot), sceneView, shot);
                }
                using (new EditorGUILayout.HorizontalScope())
                {
                    if (GUILayout.Button("시작 구도 보기")) sceneView.AlignViewToObject(shot.transform);
                    using (new EditorGUI.DisabledScope(shot.End == null))
                    {
                        if (GUILayout.Button("끝 구도 보기")) sceneView.AlignViewToObject(shot.End);
                        if (GUILayout.Button("끝 구도 삭제")) Undo.DestroyObjectImmediate(shot.End.gameObject);
                    }
                }
            }

            if (Application.isPlaying)
            {
                var director = shot.GetComponentInParent<TrailerDirector>();
                if (director != null && GUILayout.Button("▶ 이 컷 재생", GUILayout.Height(26)))
                    director.Play(System.Array.IndexOf(director.Shots, shot));
            }

            if (!shot.useGameCamera) DrawPreview(shot);
            EditorGUILayout.Space();
            DrawDefaultInspector();
        }

        private static Transform EnsureEnd(TrailerShot shot)
        {
            if (shot.End != null) return shot.End;
            var end = new GameObject(TrailerShot.EndName).transform;
            Undo.RegisterCreatedObjectUndo(end.gameObject, "끝 구도 추가");
            end.SetParent(shot.transform, false);
            return end;
        }

        // The Scene view shows a wide 60° lens, so only position and direction are taken; the shot keeps its own narrow FOV.
        private static void SaveFromSceneView(Transform target, SceneView sceneView, TrailerShot shot)
        {
            Transform cam = sceneView.camera.transform;
            Undo.RecordObject(target, "구도 저장");
            target.SetPositionAndRotation(cam.position, cam.rotation);
            EditorSceneManager.MarkSceneDirty(shot.gameObject.scene);
        }

        private static void DrawPreview(TrailerShot shot)
        {
            EditorGUILayout.Space();
            EditorGUILayout.LabelField("미리보기 (16:9, 실제 FOV)", EditorStyles.boldLabel);
            if (shot.End != null)
                previewTime = EditorGUILayout.Slider("시간 (초)", Mathf.Min(previewTime, shot.duration), 0, shot.duration);
            Rect rect = GUILayoutUtility.GetAspectRect(16f / 9);
            if (Event.current.type != EventType.Repaint) return;
            Render(shot, shot.End != null ? previewTime : 0);
            GUI.DrawTexture(rect, previewTexture, ScaleMode.ScaleToFit, false);
        }

        private static void Render(TrailerShot shot, float time)
        {
            if (previewTexture == null)
                previewTexture = new RenderTexture(960, 540, 24) { hideFlags = HideFlags.HideAndDontSave, antiAliasing = 4 };
            if (previewCamera == null)
            {
                var go = new GameObject("트레일러 미리보기 카메라") { hideFlags = HideFlags.HideAndDontSave };
                previewCamera = go.AddComponent<Camera>();
                previewCamera.enabled = false;
            }
            Camera main = Camera.main;
            if (main != null) previewCamera.CopyFrom(main);
            var data = previewCamera.GetUniversalAdditionalCameraData();
            data.renderPostProcessing = false;
            previewCamera.orthographic = false;
            previewCamera.targetTexture = previewTexture;
            previewCamera.aspect = 16f / 9;
            shot.Pose(time, out Vector3 position, out Quaternion rotation, out float fov);
            previewCamera.transform.SetPositionAndRotation(position, rotation);
            previewCamera.fieldOfView = fov;

            // Show the frame as the trailer will see it: this cut's hidden objects off, other cuts' occluders off.
            var restore = new Dictionary<Renderer, bool>();
            void Hide(GameObject go)
            {
                if (go == null) return;
                foreach (Renderer r in go.GetComponentsInChildren<Renderer>())
                    if (!restore.ContainsKey(r)) { restore[r] = r.forceRenderingOff; r.forceRenderingOff = true; }
            }
            foreach (GameObject go in shot.hide) Hide(go);
            var director = shot.GetComponentInParent<TrailerDirector>();
            if (director != null)
                foreach (TrailerShot other in director.Shots)
                    if (other != shot)
                        foreach (GameObject go in other.occluders)
                            if (System.Array.IndexOf(shot.occluders, go) < 0) Hide(go);
            try { previewCamera.Render(); }
            finally
            {
                foreach (var pair in restore) pair.Key.forceRenderingOff = pair.Value;
            }
        }
    }

    [CustomEditor(typeof(TrailerDirector))]
    public class TrailerDirectorEditor : UnityEditor.Editor
    {
        public override void OnInspectorGUI()
        {
            EditorGUILayout.HelpBox(
                "트레일러 촬영 (Play 중)\n" +
                "F9 촬영 모드 켜기/끄기 · ] 다음 컷 · [ 이전 컷 · F10 이 컷 다시\n" +
                "F8 HUD 보이기 → 대화만 → 숨기기\n\n" +
                "컷 만들기: 컷 오브젝트 선택 → 씬 뷰에서 구도 잡고 '씬 뷰 → 시작 구도' (움직이는 컷은 '끝 구도'도)\n" +
                "컷 순서 = 하이어라키 순서. 컷 오브젝트를 복제(Ctrl+D)하면 새 컷이 돼요.\n" +
                "가림판: 나무·덤불을 컷 안에 두고 occluders에 넣으면 그 컷에서만 보여요.",
                MessageType.Info);
            DrawDefaultInspector();
            var director = (TrailerDirector)target;
            TrailerShot[] shots = director.Shots;
            EditorGUILayout.Space();
            EditorGUILayout.LabelField($"컷 {shots.Length}개", EditorStyles.boldLabel);
            for (int i = 0; i < shots.Length; i++)
                using (new EditorGUILayout.HorizontalScope())
                {
                    bool current = Application.isPlaying && director.Current == shots[i];
                    GUILayout.Label((current ? "▶ " : "") + $"{i + 1}. {shots[i].name}");
                    if (GUILayout.Button("선택", GUILayout.Width(44))) Selection.activeGameObject = shots[i].gameObject;
                    if (Application.isPlaying && GUILayout.Button("재생", GUILayout.Width(44))) director.Play(i);
                }
            if (Application.isPlaying)
            {
                if (GUILayout.Button(director.Active ? "촬영 모드 끄기" : "촬영 모드 켜기")) director.SetActive(!director.Active);
                Repaint();
            }
        }

        // One camera angle of a storyboard cut. Unset overrides fall back to the cut's own settings.
        private struct Angle
        {
            public string label, note;
            public float fov;
            public bool dof;
            public bool? follow, cutaway, gameCamera;
            public BreadAdventure.TrailerHudMode? hud;
        }

        private struct Cut
        {
            public string scene, name, caution;
            public bool follow, cutaway, gameCamera;
            public BreadAdventure.TrailerHudMode hud;
            public Angle[] angles;
        }

        private static Angle A(string label, float fov, string note, bool dof = false, bool? follow = null, bool? cutaway = null,
            bool? gameCamera = null, BreadAdventure.TrailerHudMode? hud = null)
            => new() { label = label, fov = fov, note = note, dof = dof, follow = follow, cutaway = cutaway, gameCamera = gameCamera, hud = hud };

        private static Cut C(string scene, string name, string caution, Angle[] angles, bool follow = false, bool cutaway = false,
            bool gameCamera = false, BreadAdventure.TrailerHudMode hud = BreadAdventure.TrailerHudMode.Hidden)
            => new() { scene = scene, name = name, caution = caution, angles = angles, follow = follow, cutaway = cutaway, gameCamera = gameCamera, hud = hud };

        private const BreadAdventure.TrailerHudMode Ui = BreadAdventure.TrailerHudMode.Shown, Talk = BreadAdventure.TrailerHudMode.DialogueOnly,
            NoHud = BreadAdventure.TrailerHudMode.Hidden;
        private const string S1 = "Scene 01 · 도입", S2 = "Scene 02 · 사건", S3 = "Scene 03 · 동기", S4 = "Scene 04 · 모험",
            S5 = "Scene 05 · 확장", S6 = "Scene 06 · 휴식", S7 = "Scene 07 · 결말";

        private static readonly Cut[] Storyboard =
        {
            C(S1, "01-① 마을 전경", "광장 정면 방향에서 찍어 건물 뒷면이 안 보이게. 지형 끝이 보이면 FOV를 줄여 잘라내기.", new[]
            {
                A("A", 20, "높은 부감 60°에서 35°로 천천히 내려옴 (끝 구도). 분수 정중앙, 강·다리가 대각선."),
                A("B", 25, "강 건너편에서 수평으로 천천히 옆 이동 (끝 구도). 강·다리를 화면 앞에 두고 마을이 옆으로 흘러감."),
                A("C", 30, "분수 가까이 낮은 시점에서 위로 들어올림 (끝 구도). 물줄기에서 마을과 하늘로."),
            }),
            C(S1, "01-② 다리 건너기", "다리 난간에 몸이 겹치지 않게 가운데로 걷기.", new[]
            {
                A("A", 25, "3/4 시점 35°, 플레이어 뒤 비스듬히 따라감. 난간이 화면 앞에, 광장이 화면 위쪽에.", follow: true),
                A("B", 25, "다리 옆에서 측면 고정. 강물을 앞에 두고 플레이어가 화면을 왼쪽→오른쪽으로 가로지름."),
                A("C", 30, "광장 쪽 낮은 눈높이에서 정면. 다가오는 플레이어, 배경 흐림.", dof: true),
            }),
            C(S1, "01-③ 오가는 주민", "주민끼리 겹쳐 지나가는 순간은 잘라내기.", new[]
            {
                A("A", 25, "3/4 시점 35° 고정. 광장 넓게, 주민 2~3명이 화면을 가로지르게."),
                A("B", 30, "나무·꽃 너머로 엿보는 구도. 앞에 잎사귀를 흐리게 걸기.", dof: true),
                A("C", 20, "거의 수직(70°) 부감. 길 위를 오가는 작은 캐릭터들의 패턴."),
            }),
            C(S2, "02-① 문 앞 편지와 빵", "처마에 머리가 닿으니 플레이어는 한 걸음 앞에.", new[]
            {
                A("A", 30, "눈높이보다 살짝 위, 편지 클로즈업. 아주 느리게 다가감 (끝 구도).", dof: true),
                A("B", 30, "바닥 높이 낮은 시점. 편지를 화면 앞에 두고, 뒤로 문이 열리며 플레이어 발이 등장.", dof: true),
                A("C", 25, "집 전체 정면 와이드. 문 앞에 작은 편지가 놓여 있는 게 보이게."),
            }),
            C(S2, "02-② 갸웃하는 플레이어", "처마·문틀이 화면에 걸리면 머리가 뚫려 보이니 구도에서 빼기.", new[]
            {
                A("A", 30, "눈높이(0.7m) 상반신 정면, 배경 흐림.", dof: true),
                A("B", 30, "3/4 측면 상반신. 편지가 화면 앞쪽에 흐리게.", dof: true),
                A("C", 25, "살짝 위에서 미디엄. 플레이어와 편지가 한 화면에."),
            }),
            C(S2, "02-③ 봉투 열기", "", new[]
            {
                A("A", 30, "어깨 너머 시점, 손과 편지에 초점.", dof: true),
                A("B", 30, "정면 미디엄. 봉투를 여는 순간의 표정.", dof: true),
                A("C", 30, "위에서 수직으로 손 클로즈업."),
            }, hud: Talk),
            C(S3, "03-① 편지 UI", "", new[]
            {
                A("A", 30, "편지 UI 화면 그대로 녹화 (게임 카메라 사용)."),
            }, gameCamera: true, hud: Ui),
            C(S3, "03-② 가게 훑기", "옆으로 돌면 매장 안이 보이니 간판 정면 쪽에서만.", new[]
            {
                A("A", 25, "3/4 시점, 옆으로 느리게 이동 (끝 구도). 그믐화덕·비밀정원 간판 정면."),
                A("B", 25, "가게마다 정면 고정 컷 (그믐화덕, 비밀정원 각각 따로 찍기)."),
                A("C", 30, "가게 앞 낮은 시점에서 간판을 올려보며 위로 (끝 구도).", dof: true),
            }),
            C(S4, "04-① 책장 열림", "통과하는 순간은 찍지 말고 열리는 데서 컷.", new[]
            {
                A("A", 30, "눈높이 정면, 책장이 화면을 꽉 채우게."),
                A("B", 30, "측면 45°. 책장 패널이 접히는 움직임이 잘 보이게."),
                A("C", 30, "플레이어 어깨 너머로 열리는 책장 (뒷모습 실루엣).", dof: true),
            }),
            C(S4, "04-② 살금살금", "가구에 몸이 겹치는 구간은 잘라내기.", new[]
            {
                A("A", 30, "무릎 높이 옆모습, 플레이어와 나란히. 앞쪽에 가구를 걸어 숨어 보는 느낌.", follow: true),
                A("B", 30, "정면 낮은 시점. 플레이어가 카메라 쪽으로 살금살금 걸어옴, 배경 흐림.", dof: true),
                A("C", 25, "실내 디오라마 부감. 작은 플레이어가 방을 가로지름.", cutaway: true),
            }),
            C(S4, "04-③ 순찰 시야", "천장이 보이면 부감 각도를 더 세우기.", new[]
            {
                A("A", 25, "디오라마 부감 45~50° (천장이 화면 밖으로). 순찰 NPC와 플레이어를 대각선으로.", cutaway: true),
                A("B", 30, "순찰 NPC 어깨 너머로 숨은 플레이어 쪽을 봄 (긴장감).", dof: true),
                A("C", 30, "숨은 플레이어 시점 낮게. 앞에 가구를 걸고, 지나가는 순찰 NPC.", dof: true),
            }),
            C(S4, "04-④ 찬장에 숨기", "들어가는 순간은 컷, 숨은 뒤부터.", new[]
            {
                A("A", 30, "눈높이 찬장 정면, 틈 사이로 눈만.", dof: true),
                A("B", 25, "방 와이드. 찬장 앞을 지나가는 순찰 NPC (찬장은 화면 한쪽).", cutaway: true),
                A("C", 30, "찬장 측면 클로즈업, 문틈."),
            }),
            C(S4, "04-⑤ 환기구", "몸이 벽을 뚫는 구간은 잘라내기.", new[]
            {
                A("A", 30, "낮은 시점 뒤쪽, 엉덩이만 쏙."),
                A("B", 30, "환기구 출구 쪽 정면. 얼굴이 쏙 나오는 컷.", dof: true),
                A("C", 25, "측면 와이드. 벽과 환기구가 한 화면 (벽 뚫림이 보이면 이 구도는 버리기).", cutaway: true),
            }),
            C(S4, "04-⑥ 레시피 획득", "", new[]
            {
                A("A", 30, "눈높이에서 살짝 올려봄, 천천히 다가감 (끝 구도). 영웅 컷.", dof: true),
                A("B", 30, "정면 클로즈업. 레시피를 든 손과 얼굴.", dof: true),
                A("C", 25, "와이드 부감. 레시피를 들고 문 쪽으로 뛰어나감.", follow: true),
            }),
            C(S5, "05-① NPC 대화", "너무 붙으면 몸이 겹치니 간격 두기. 두두·와앙·밤톨 각각 찍기.", new[]
            {
                A("A", 30, "눈높이, 두 캐릭터를 옆에서 투샷. 말풍선 들어갈 공간 남기기.", dof: true),
                A("B", 30, "플레이어 어깨 너머로 NPC 얼굴.", dof: true),
                A("C", 30, "NPC 어깨 너머로 플레이어 얼굴.", dof: true),
            }, hud: Talk),
            C(S5, "05-② 게시판", "", new[]
            {
                A("A", 25, "3/4 시점, 게시판 정면과 플레이어 뒷모습."),
                A("B", 30, "게시판 쪽에서 플레이어 정면 (게시판을 보는 표정).", dof: true),
                A("C", 22, "광장 와이드. 게시판과 분수가 한 화면."),
            }),
            C(S5, "05-③ 의자 세우기", "", new[]
            {
                A("A", 25, "3/4 시점 35°, 쓰러진 의자들이 전부 화면 안에."),
                A("B", 30, "낮은 시점, 의자 하나 클로즈업. 세워지는 순간.", dof: true),
                A("C", 20, "거의 수직 부감. 정리 전/후 같은 구도로 두 번 찍기."),
            }),
            C(S5, "05-④ 덜컹상회", "정면에서만 (옆으로 돌면 안이 보일 수 있음).", new[]
            {
                A("A", 25, "3/4 시점 가게 정면, 느린 이동 (끝 구도)."),
                A("B", 30, "카운터 정면 미디엄. 뚱땅과 플레이어 투샷.", dof: true),
                A("C", 25, "길 건너편 와이드. 가게 앞을 지나가는 주민이 화면 앞쪽에."),
            }),
            C(S6, "06-① 펫 이름 짓기 UI", "", new[]
            {
                A("A", 30, "이름 짓기 UI 그대로 (게임 카메라)."),
            }, gameCamera: true, hud: Ui),
            C(S6, "06-② 따라오는 펫", "펫이 몸을 뚫는 순간은 잘라내기.", new[]
            {
                A("A", 30, "펫 눈높이 낮은 시점, 펫이 앞·플레이어가 뒤. 같이 따라 이동.", dof: true, follow: true),
                A("B", 30, "측면에서 나란히 걷는 둘을 따라감.", follow: true),
                A("C", 20, "높은 부감 와이드. 길 위 둘의 작은 실루엣."),
            }),
            C(S6, "06-③ 사진 모드", "", new[]
            {
                A("A", 30, "사진 모드 화면 그대로 (게임 카메라). 셔터 플래시까지."),
            }, gameCamera: true, hud: Ui),
            C(S7, "07-① 반죽·굽기", "", new[]
            {
                A("A", 30, "굽기 미니게임 화면 그대로 (게임 카메라).", gameCamera: true, hud: Ui),
                A("B", 30, "작업대 옆 눈높이, 반죽하는 플레이어. UI 숨김, 배경 흐림.", dof: true, hud: NoHud),
            }),
            C(S7, "07-② 갓 구운 빵", "", new[]
            {
                A("A", 30, "눈높이 클로즈업, 아주 느리게 다가감 (끝 구도). 배경 흐림.", dof: true),
                A("B", 30, "위에서 수직으로 빵 트레이."),
                A("C", 30, "오븐 쪽에서 바깥을 봄. 오븐 문이 열리며 플레이어 얼굴.", dof: true),
            }),
            C(S7, "07-③ 가게 꾸미기", "벽이 뚫린 쪽에서 안을 들여다보게.", new[]
            {
                A("A", 30, "실내 디오라마 부감, 방 전체.", cutaway: true),
                A("B", 30, "눈높이 소품 클로즈업 (진열대, 화분).", dof: true),
                A("C", 30, "꾸미기 전/후 같은 구도로 두 번 찍기 (편집에서 비교).", cutaway: true),
            }),
            C(S7, "07-④ 손님 방문", "문틀에 머리 닿기 전까지만 쓰기 (필요하면 playerScale 0.92).", new[]
            {
                A("A", 30, "계산대 뒤에서 문 쪽. 문 종 딸랑."),
                A("B", 25, "바깥에서 가게 정면. 손님이 문으로 들어감.", cutaway: false),
                A("C", 30, "손님 어깨 너머로 인사하는 플레이어.", dof: true),
            }, cutaway: true),
            C(S7, "07-⑤ 노을 진 마을", "", new[]
            {
                A("A", 20, "높은 부감, 천천히 멀어지며 위로 (끝 구도). 01-① A와 같은 구도로 처음과 끝을 잇기."),
                A("B", 25, "빵집 정면 와이드 고정. 창문에 불빛."),
                A("C", 25, "강·다리 쪽에서 마을 실루엣과 하늘, 옆으로 천천히 이동 (끝 구도)."),
            }),
        };

        private static string ShotName(Cut cut, Angle angle) => $"{cut.name} · {angle.label}";

        private static string Note(Cut cut, Angle angle) => angle.note + (string.IsNullOrEmpty(cut.caution) ? "" : "\n주의: " + cut.caution);

        private static void Apply(TrailerShot shot, Cut cut, Angle angle)
        {
            shot.note = Note(cut, angle);
            shot.fovStart = shot.fovEnd = angle.fov;
            shot.depthOfField = angle.dof;
            shot.followPlayer = angle.follow ?? cut.follow;
            shot.cutawayWalls = angle.cutaway ?? cut.cutaway;
            shot.useGameCamera = angle.gameCamera ?? cut.gameCamera;
            shot.hud = angle.hud ?? cut.hud;
        }

        // Builds the rig on first use; afterwards adds only the storyboard angles that are missing.
        [MenuItem("Tools/몰래 구운 맛/트레일러 촬영 세팅 만들기")]
        private static void CreateRig()
        {
            var game = FindAnyObjectByType<BreadAdventure>();
            if (game == null) { EditorUtility.DisplayDialog("트레일러", "Bread Adventure가 있는 씬을 열어 주세요.", "확인"); return; }
            var director = FindAnyObjectByType<TrailerDirector>();
            if (director == null)
            {
                var root = new GameObject("트레일러 촬영");
                Undo.RegisterCreatedObjectUndo(root, "트레일러 촬영 세팅");
                root.transform.SetParent(game.transform, false);
                director = root.AddComponent<TrailerDirector>();
                var so = new SerializedObject(director);
                so.FindProperty("game").objectReferenceValue = game;
                so.ApplyModifiedPropertiesWithoutUndo();
            }
            int added = SyncStoryboard(director.transform);
            Selection.activeGameObject = director.gameObject;
            EditorSceneManager.MarkSceneDirty(director.gameObject.scene);
            Debug.Log($"[트레일러] 컷 구도 {added}개 추가");
        }

        // Existing shots keep their position and settings. A shot from the single-angle storyboard (named just
        // after the cut) becomes angle A, and new angles start where the previous angle is so they are easy to find.
        private static int SyncStoryboard(Transform root)
        {
            Transform pose = SceneView.lastActiveSceneView != null ? SceneView.lastActiveSceneView.camera.transform : null;
            int added = 0;
            foreach (Cut cut in Storyboard)
            {
                Transform folder = root.Find(cut.scene);
                if (folder == null)
                {
                    folder = new GameObject(cut.scene).transform;
                    Undo.RegisterCreatedObjectUndo(folder.gameObject, "트레일러 컷 추가");
                    folder.SetParent(root, false);
                }
                Transform legacy = folder.Find(cut.name);
                if (legacy != null && legacy.GetComponent<TrailerShot>() is { } legacyShot)
                {
                    Undo.RecordObject(legacy.gameObject, "트레일러 컷 이름");
                    legacy.name = ShotName(cut, cut.angles[0]);
                    Undo.RecordObject(legacyShot, "트레일러 컷 메모");
                    legacyShot.note = Note(cut, cut.angles[0]);
                }
                Transform previous = null;
                foreach (Angle angle in cut.angles)
                {
                    Transform existing = folder.Find(ShotName(cut, angle));
                    if (existing != null) { previous = existing; continue; }
                    var go = new GameObject(ShotName(cut, angle));
                    Undo.RegisterCreatedObjectUndo(go, "트레일러 컷 추가");
                    go.transform.SetParent(folder, false);
                    Transform from = previous != null ? previous : pose;
                    if (from != null) go.transform.SetPositionAndRotation(from.position, from.rotation);
                    if (previous != null) go.transform.SetSiblingIndex(previous.GetSiblingIndex() + 1);
                    Apply(go.AddComponent<TrailerShot>(), cut, angle);
                    previous = go.transform;
                    added++;
                }
            }
            return added;
        }
    }
}
