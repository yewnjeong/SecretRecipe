using UnityEngine;

namespace BreadPrototype
{
    // Settings for the scenery around the village: a Unity Terrain that continues the meadow past
    // the playable square, rolls into hills and a ring of mountains, and carries the stream from a
    // spring in the north hills out through a southern valley. The river follows the child points of
    // riverPath (north to south). Baking is editor-only (VillageVistaEditor); nothing here runs in play.
    // Lives under the village root, so it is hidden together with the village while indoors.
    public class VillageVista : MonoBehaviour
    {
        public VillageTerrain village;
        public VillageGroundBaker groundBaker;
        public Terrain terrain;
        public string assetFolder = "Assets/ART/Vista";

        [Header("Terrain")]
        [Tooltip("한 변 길이 (m)")] public float size = 512f;
        [Tooltip("높이맵 해상도 — 마을 바닥과 0.5 m 격자를 맞추려면 size / 0.5 + 1")]
        public int heightResolution = 1025;
        [Tooltip("마을 경계에서 바깥 지형으로 넘어가는 폭 (m)")] public float seamBlend = 28f;
        [Tooltip("가까운 초원의 굴곡 (m)")] public float meadowHeight = 2.2f;
        [Tooltip("중간 언덕 높이 (m)")] public float hillHeight = 14f;
        [Tooltip("마을 경계에서 산이 시작되는 거리 (m)")] public float mountainStart = 150f;
        [Tooltip("산 높이 (m)")] public float mountainHeight = 60f;

        [Header("River")]
        public Transform riverPath;
        public float riverHalfWidth = 2.7f;
        [Tooltip("강 폭이 넓어졌다 좁아지는 정도 (0 = 일정)")] [Range(0f, 1f)] public float riverWidthVariation = 0.55f;
        [Tooltip("폭이 바뀌는 대략적인 간격 (m) — 클수록 느긋하게 변해요")] public float riverWidthPeriod = 40f;
        public float riverDepth = 0.7f;
        [Tooltip("강 양쪽 평평한 들판 폭 (m)")] public float floodplain = 16f;
        [Tooltip("마을 경계에서 이 거리까지 강가 풀·꽃을 놓아요 (m) — 돌은 강 끝까지 놓여요")] public float bankDecorLength = 160f;

        [Header("Ground")]
        [Tooltip("땅 색 섞기 해상도 (스플랫맵은 이 값의 절반)")] public int colourResolution = 2048;
        public Color mountainGreen = new Color(0.36f, 0.6f, 0.45f);
        public Color rockColour = new Color(0.62f, 0.6f, 0.53f);
        public Color riverBed = new Color(0.72f, 0.68f, 0.52f);
        [Tooltip("가까운 풀 밀도 (칸당 확률)")] [Range(0f, 1f)] public float grassDensity = 0.32f;

        [Header("Trees")]
        [Tooltip("경계 가까이 심는 마을 나무")] public GameObject nearTree;
        public int nearTreeCount = 45;
        public int farTreeCount = 2200;
        [Tooltip("숲에 심을 나무 프리팹 (루트에 MeshRenderer 또는 LOD Group). 비우면 둥근 나무를 만들어 써요")]
        public GameObject[] forestTrees;
        [Tooltip("나무가 보이는 거리 (m) — 멀면 안개에 묻혀요")] public float treeDrawDistance = 300f;
        [Tooltip("꽃·풀·돌이 사라지는 거리 (m) — 작은 것일수록 가까이서 사라져요")] public float decorDrawDistance = 60f;
        public int seed = 2611;

        private static readonly Color RiverWire = new Color(0.2f, 0.55f, 1f, 1f);

        // the river line and its width, so the points can be moved by eye
        private void OnDrawGizmos()
        {
            if (!riverPath || riverPath.childCount < 2) return;
            Gizmos.color = RiverWire;
            Transform prev = null;
            foreach (Transform p in riverPath)
            {
                Vector3 a = new Vector3(p.position.x, 0.3f, p.position.z);
                Gizmos.DrawSphere(a, 1.2f);
                if (prev)
                {
                    Vector3 b = new Vector3(prev.position.x, 0.3f, prev.position.z);
                    Vector3 side = Vector3.Cross(Vector3.up, (a - b).normalized) * riverHalfWidth;
                    Gizmos.DrawLine(b, a);
                    Gizmos.DrawLine(b + side, a + side);
                    Gizmos.DrawLine(b - side, a - side);
                }
                prev = p;
            }
        }
    }
}
