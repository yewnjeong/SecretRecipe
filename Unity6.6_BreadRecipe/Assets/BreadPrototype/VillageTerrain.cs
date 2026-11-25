using UnityEngine;

namespace BreadPrototype
{
    // Settings for the village's rolling ground: the GroundHill children raise the meadow mesh.
    // Baking is editor-only (VillageTerrainEditor); in play mode the baked mesh is just a
    // WalkSurface the player and walkers follow.
    public class VillageTerrain : MonoBehaviour
    {
        public MeshRenderer ground;
        public string meshPath = "Assets/ART/Ground/VillageTerrain.asset";
        [Tooltip("격자 간격 (m) — 작을수록 부드러운 언덕")]
        [Range(0.25f, 2f)] public float cellSize = 0.5f;
        [Tooltip("언덕 위의 잔물결 높이 (m) — 평지는 그대로")]
        [Range(0f, 0.4f)] public float bumpiness = 0.08f;
        [Tooltip("지형을 굽고 나서 마을 오브젝트를 새 높이로 옮겨요")]
        public bool seatObjects = true;

        // Height above the flat meadow at a world XZ point.
        public float HeightAt(GroundHill[] hills, float x, float z)
        {
            var p = new Vector2(x, z);
            float h = 0f, top = 0f;
            foreach (GroundHill hill in hills)
            {
                if (hill == null || !hill.isActiveAndEnabled) continue;
                float k = hill.HeightAt(p);
                h = Mathf.Max(h, k);
                if (hill.height > 0.01f) top = Mathf.Max(top, k / hill.height);
            }
            if (h <= 0f || bumpiness <= 0f) return h;
            float bump = (Mathf.PerlinNoise(x * 0.23f + 31f, z * 0.23f + 57f) - 0.5f) * 2f * bumpiness;
            // ripples fade out at the foot and on the flat top, where buildings sit
            return Mathf.Max(0f, h + bump * top * (1f - top) * 4f);
        }
    }
}
