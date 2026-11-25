using UnityEngine;

namespace BreadPrototype
{
    // One hill or raised terrace on the village meadow, used by VillageTerrain.
    // Move / rotate (Y) / scale (X, Z = width and depth in metres) it in the scene, set its height,
    // then press "지형 굽기" on the terrain. Overlapping hills take the higher one, so a building
    // sitting on a flat top stays level.
    public class GroundHill : MonoBehaviour
    {
        [Tooltip("꼭대기 높이 (m)")]
        [Range(0f, 6f)] public float height = 1f;
        [Tooltip("평평한 꼭대기 비율 — 0이면 둥근 봉우리, 클수록 넓은 단상")]
        [Range(0f, 0.9f)] public float flatTop = 0.5f;

        private static readonly Color Wire = new Color(0.25f, 0.5f, 0.2f, 1f);

        // Height this hill adds at a world XZ point (0 outside the ellipse).
        public float HeightAt(Vector2 worldXZ)
        {
            Vector3 local = Quaternion.Inverse(Quaternion.Euler(0f, transform.eulerAngles.y, 0f))
                            * new Vector3(worldXZ.x - transform.position.x, 0f, worldXZ.y - transform.position.z);
            float rx = Mathf.Max(0.05f, Mathf.Abs(transform.lossyScale.x) * 0.5f);
            float rz = Mathf.Max(0.05f, Mathf.Abs(transform.lossyScale.z) * 0.5f);
            float r = new Vector2(local.x / rx, local.z / rz).magnitude;
            if (r >= 1f) return 0f;
            float t = Mathf.Clamp01((1f - r) / Mathf.Max(0.01f, 1f - flatTop));
            return height * t * t * (3f - 2f * t);
        }

        private void OnDrawGizmos() => DrawRings(false);
        private void OnDrawGizmosSelected() => DrawRings(true);

        private void DrawRings(bool selected)
        {
            Gizmos.color = Wire;
            Ring(1f, 0.1f);
            if (selected) Ring(flatTop, height + 0.1f);
        }

        private void Ring(float scale, float y)
        {
            Gizmos.matrix = Matrix4x4.TRS(new Vector3(transform.position.x, y, transform.position.z),
                Quaternion.Euler(0f, transform.eulerAngles.y, 0f),
                new Vector3(Mathf.Abs(transform.lossyScale.x) * scale, 1f, Mathf.Abs(transform.lossyScale.z) * scale));
            const int segments = 48;
            Vector3 prev = new Vector3(0.5f, 0f, 0f);
            for (int i = 1; i <= segments; i++)
            {
                float a = i * Mathf.PI * 2f / segments;
                var next = new Vector3(Mathf.Cos(a) * 0.5f, 0f, Mathf.Sin(a) * 0.5f);
                Gizmos.DrawLine(prev, next);
                prev = next;
            }
            Gizmos.matrix = Matrix4x4.identity;
        }
    }
}
