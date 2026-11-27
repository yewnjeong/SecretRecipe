using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.Recorder;
using UnityEditor.Recorder.Encoder;
using UnityEditor.Recorder.Input;
using UnityEngine;

namespace BreadPrototype
{
    // Records trailer cuts by itself: enters Play mode, lets TrailerDirector stage and play each cut,
    // and writes one 1080p60 MP4 per cut to <project>/../Trailer/Takes. The game's save is put back afterwards.
    [InitializeOnLoad]
    public static class TrailerAutoRecorder
    {
        private const string QueueKey = "BreadPrototype.TrailerAuto.Queue";
        private static RecorderController controller;

        public static string TakesFolder => Path.GetFullPath(Path.Combine(Application.dataPath, "../../Trailer/Takes"));

        static TrailerAutoRecorder()
        {
            EditorApplication.playModeStateChanged += OnPlayModeChanged;
        }

        [MenuItem("Tools/몰래 구운 맛/트레일러 자동 촬영 · 전체")]
        private static void RecordAll()
        {
            var director = Object.FindAnyObjectByType<TrailerDirector>();
            if (director == null) return;
            Record(Enumerable.Range(0, director.Shots.Length).ToArray());
        }

        [MenuItem("Tools/몰래 구운 맛/트레일러 자동 촬영 · 선택한 컷")]
        private static void RecordSelected()
        {
            var director = Object.FindAnyObjectByType<TrailerDirector>();
            if (director == null) return;
            TrailerShot[] shots = director.Shots;
            int[] picked = Selection.gameObjects
                .SelectMany(go => go.GetComponentsInChildren<TrailerShot>())
                .Select(shot => System.Array.IndexOf(shots, shot))
                .Where(i => i >= 0).Distinct().OrderBy(i => i).ToArray();
            if (picked.Length == 0) { EditorUtility.DisplayDialog("트레일러", "컷이나 Scene 폴더를 선택해 주세요.", "확인"); return; }
            Record(picked);
        }

        public static void Record(int[] indices)
        {
            if (EditorApplication.isPlaying) { Debug.LogWarning("[트레일러] Play 모드를 끈 뒤 실행해 주세요."); return; }
            SessionState.SetString(QueueKey, string.Join(",", indices));
            EditorApplication.isPlaying = true;
        }

        private static void OnPlayModeChanged(PlayModeStateChange change)
        {
            if (change == PlayModeStateChange.EnteredEditMode) SessionState.EraseString(QueueKey);
            if (change != PlayModeStateChange.EnteredPlayMode) return;
            string queue = SessionState.GetString(QueueKey, "");
            if (queue.Length == 0) return;
            SessionState.EraseString(QueueKey);
            var director = Object.FindAnyObjectByType<TrailerDirector>();
            if (director == null) return;
            int[] indices = queue.Split(',').Select(int.Parse).ToArray();
            Directory.CreateDirectory(TakesFolder);
            Debug.Log($"[트레일러] 자동 촬영 시작: 컷 {indices.Length}개 → {TakesFolder}");
            director.StartCoroutine(director.AutoShoot(indices, StartTake, StopTake, () =>
            {
                Debug.Log("[트레일러] 자동 촬영 끝");
                EditorApplication.isPlaying = false;
            }));
        }

        private static void StartTake(TrailerShot shot, int index)
        {
            var settings = ScriptableObject.CreateInstance<RecorderControllerSettings>();
            var movie = ScriptableObject.CreateInstance<MovieRecorderSettings>();
            movie.name = shot.name;
            movie.Enabled = true;
            movie.EncoderSettings = new CoreEncoderSettings
            {
                Codec = CoreEncoderSettings.OutputCodec.MP4,
                EncodingQuality = CoreEncoderSettings.VideoEncodingQuality.High,
            };
            movie.ImageInputSettings = new GameViewInputSettings { OutputWidth = 1920, OutputHeight = 1080 };
            movie.AudioInputSettings.PreserveAudio = false;
            movie.OutputFile = Path.Combine(TakesFolder, $"{index + 1:000}_{FileName(shot.name)}");
            settings.AddRecorderSettings(movie);
            settings.SetRecordModeToManual();
            settings.FrameRatePlayback = FrameRatePlayback.Constant;
            settings.FrameRate = 60;
            settings.CapFrameRate = true;
            controller = new RecorderController(settings);
            controller.PrepareRecording();
            controller.StartRecording();
        }

        private static void StopTake(TrailerShot shot, int index)
        {
            if (controller == null) return;
            controller.StopRecording();
            controller = null;
            Debug.Log($"[트레일러] 녹화 완료 {index + 1:000} {shot.name}");
        }

        // "04-③ 순찰 시야 · B" → "04-3_B", so file names stay plain ASCII for any video editor.
        private static string FileName(string shotName)
        {
            var sb = new StringBuilder();
            foreach (char c in shotName)
            {
                if (c >= '①' && c <= '⑳') sb.Append((char)('1' + (c - '①')));
                else if (c < 128 && (char.IsLetterOrDigit(c) || c == '-')) sb.Append(c);
                else if (c == '·') sb.Append('_');
            }
            return sb.ToString();
        }
    }
}
