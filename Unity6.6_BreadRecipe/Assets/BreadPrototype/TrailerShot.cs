using UnityEngine;

namespace BreadPrototype
{
    // One trailer cut. The object's own transform is where the camera starts; an optional child "끝 구도"
    // is where it glides to over `duration`. Only TrailerDirector reads this, and only while trailer mode is on,
    // so nothing here changes the game itself.
    public class TrailerShot : MonoBehaviour
    {
        public const string EndName = "끝 구도";

        [TextArea(2, 6)] public string note;

        [Header("카메라")]
        [Tooltip("UI·미니게임·사진 모드 컷: 카메라는 게임 그대로 두고 HUD·가리기만 적용")] public bool useGameCamera;
        [Range(5, 90)] public float fovStart = 25;
        [Range(5, 90)] public float fovEnd = 25;
        [Min(.1f)] public float duration = 4;
        [Tooltip("끝 구도 쪽으로 갈 때 시작과 끝을 부드럽게 감속")] public bool smooth = true;
        [Tooltip("카메라가 플레이어가 움직인 만큼 같이 따라감 (방향은 그대로)")] public bool followPlayer;

        [Header("미완성 부분 가리기")]
        [Tooltip("이 컷에서 안 보이게 할 오브젝트 (렌더링만 끔, 충돌·게임 진행은 그대로)")]
        public GameObject[] hide = new GameObject[0];
        [Tooltip("이 컷에서만 보이는 가림판 (나무, 덤불 등). 평소엔 플레이 중 자동으로 숨겨지고 충돌도 꺼져요")]
        public GameObject[] occluders = new GameObject[0];
        [Tooltip("실내 디오라마 컷: 카메라 쪽 벽과 천장을 잘라냄")] public bool cutawayWalls;
        [Tooltip("문틀·천장에 머리가 닿을 때 촬영 중에만 플레이어 크기 줄이기")]
        [Range(.8f, 1)] public float playerScale = 1;

        [Header("화면")]
        public BreadAdventure.TrailerHudMode hud = BreadAdventure.TrailerHudMode.Hidden;
        [Tooltip("배경 흐림 (피사계 심도)")] public bool depthOfField;
        [Tooltip("초점을 플레이어에게 자동으로 맞춤")] public bool focusOnPlayer = true;
        [Min(.1f)] public float focusDistance = 6;
        [Range(1, 32)] public float aperture = 4;

        [Header("연기 (자동 배치)")]
        [Tooltip("켜면 컷이 시작될 때 플레이어를 아래 장소·위치로 옮기고 동선대로 움직여요")] public bool stage;
        public BreadAdventure.TrailerRoom place;
        [Tooltip("잠입 미션 중인 상태로 들어감 (순찰 NPC 등장, 들키지 않음)")] public bool mission;
        [Tooltip("펫이 따라다니는 상태")] public bool pet;
        public BreadAdventure.TrailerPace pace;
        [Tooltip("컷 시작 후 걷기 시작까지 (초)")] [Min(0)] public float walkDelay = .3f;
        public BreadAdventure.TrailerAction action;
        [Tooltip("컷 시작 후 행동까지 (초)")] [Min(0)] public float actionTime = 1;
        [TextArea(1, 4)] public string line;

        public const string StartName = "플레이어 시작", PathPrefix = "동선";

        public Transform End => transform.Find(EndName);
        public Transform HeroStart => transform.Find(StartName);

        public Transform[] Path()
        {
            var points = new System.Collections.Generic.List<Transform>();
            foreach (Transform child in transform)
                if (child.name.StartsWith(PathPrefix)) points.Add(child);
            return points.ToArray();
        }

        public float Progress(float t)
        {
            t = Mathf.Clamp01(t / duration);
            return smooth ? t * t * (3 - 2 * t) : t;
        }

        public void Pose(float t, out Vector3 position, out Quaternion rotation, out float fov)
        {
            float k = Progress(t);
            Transform end = End;
            position = end != null ? Vector3.Lerp(transform.position, end.position, k) : transform.position;
            rotation = end != null ? Quaternion.Slerp(transform.rotation, end.rotation, k) : transform.rotation;
            fov = Mathf.Lerp(fovStart, fovEnd, k);
        }

        private void OnDrawGizmosSelected()
        {
            float aspect = 16f / 9;
            Gizmos.color = new Color(1, .85f, .2f);
            Gizmos.matrix = transform.localToWorldMatrix;
            Gizmos.DrawFrustum(Vector3.zero, fovStart, 3, .2f, aspect);
            Gizmos.matrix = Matrix4x4.identity;
            Gizmos.color = new Color(1, .45f, .6f);
            Vector3 previous = HeroStart != null ? HeroStart.position : Vector3.zero;
            if (HeroStart != null) Gizmos.DrawWireSphere(previous, .3f);
            foreach (Transform point in Path())
            {
                if (HeroStart != null) Gizmos.DrawLine(previous, point.position);
                Gizmos.DrawSphere(point.position, .12f);
                previous = point.position;
            }
            Transform end = End;
            if (end == null) return;
            Gizmos.color = new Color(.3f, .85f, 1);
            Gizmos.matrix = end.localToWorldMatrix;
            Gizmos.DrawFrustum(Vector3.zero, fovEnd, 3, .2f, aspect);
            Gizmos.matrix = Matrix4x4.identity;
            Gizmos.DrawLine(transform.position, end.position);
        }
    }
}
