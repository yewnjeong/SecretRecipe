using UnityEngine;

namespace BreadPrototype
{
    // Settings for baking the village meadow: the colour map (grass + dirt from the
    // GroundDirtPatch children) and the scattered grass. Baking is editor-only
    // (VillageGroundBakerEditor); nothing here runs in play mode.
    public class VillageGroundBaker : MonoBehaviour
    {
        [Header("Ground")]
        public MeshRenderer ground;
        public string baseMapPath = "Assets/ART/Ground/VillageGround_Base.png";
        [Tooltip("픽셀 / m")] public int pixelsPerMetre = 30;
        public Texture2D dirtTexture;
        public Texture2D mottleTexture;
        public Color grassLight = new Color(0.66f, 0.83f, 0.38f);
        public Color grassDeep = new Color(0.50f, 0.71f, 0.32f);
        public Color grassWarm = new Color(0.82f, 0.86f, 0.45f);
        public Color dirtColor = new Color(0.86f, 0.76f, 0.58f);
        [Tooltip("흙이 풀과 만나는 테두리를 어둡게 하는 정도 — 0이면 그라데이션만")]
        [Range(0f, 1f)] public float edgeDarkening = 0.08f;

        [Header("Grass")]
        public bool scatterGrass = true;
        public string grassRootName = "바닥 · 풀밭";
        public GameObject animeGrassPrefab;
        public Material animeGrassMaterial;
        [Tooltip("Anime 풀 덤불 간격 (m) — 작을수록 빽빽")] public float animeSpacing = 0.7f;
        public Mesh tuftMesh;
        public Material tuftMaterialA;
        public Material tuftMaterialB;
        [Tooltip("NatureStarterKit 풀 포기 간격 (m) — 작을수록 빽빽")] public float tuftSpacing = 0.6f;
        [Range(0f, 1f)] public float tuftChance = 0.45f;
        public int seed = 1117;
    }
}
