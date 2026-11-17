using UnityEngine;

namespace BreadPrototype
{
    // One worn-dirt area on the village meadow, used by VillageGroundBaker.
    // Move / rotate (Y) / scale (X, Z = width and depth in metres) it in the scene, then press
    // "흙바닥 굽기" on the baker. Duplicate (Ctrl+D) to add more; overlapping patches merge.
    public class GroundDirtPatch : MonoBehaviour
    {
        [Range(0f, 1f)] public float strength = 0.85f;
        [Tooltip("가장자리가 풀과 섞이는 폭 (m)")]
        [Range(0.05f, 3f)] public float softness = 0.6f;
        [Tooltip("가장자리 울퉁불퉁한 정도 (m)")]
        [Range(0f, 2f)] public float edgeRoughness = 0.7f;

        private static readonly Color Wire = new Color(0.55f, 0.35f, 0.15f, 1f);
        private static readonly Color Fill = new Color(0.75f, 0.55f, 0.3f, 0.35f);

        // Signed distance to the ellipse edge in metres on the XZ plane (negative inside).
        public float Distance(Vector2 worldXZ)
        {
            Vector3 local = Quaternion.Inverse(Quaternion.Euler(0f, transform.eulerAngles.y, 0f))
                            * new Vector3(worldXZ.x - transform.position.x, 0f, worldXZ.y - transform.position.z);
            float rx = Mathf.Max(0.05f, Mathf.Abs(transform.lossyScale.x) * 0.5f);
            float rz = Mathf.Max(0.05f, Mathf.Abs(transform.lossyScale.z) * 0.5f);
            float r = new Vector2(local.x / rx, local.z / rz).magnitude;
            return (r - 1f) * Mathf.Min(rx, rz);
        }

        public Rect Bounds()
        {
            float r = Mathf.Max(Mathf.Abs(transform.lossyScale.x), Mathf.Abs(transform.lossyScale.z)) * 0.5f + softness + edgeRoughness * 1.5f + 1f;
            return new Rect(transform.position.x - r, transform.position.z - r, r * 2f, r * 2f);
        }

        private void OnDrawGizmos() => DrawEllipse(false);
        private void OnDrawGizmosSelected() => DrawEllipse(true);

        private void DrawEllipse(bool selected)
        {
            Gizmos.matrix = Matrix4x4.TRS(new Vector3(transform.position.x, 0.08f, transform.position.z),
                Quaternion.Euler(0f, transform.eulerAngles.y, 0f),
                new Vector3(Mathf.Abs(transform.lossyScale.x), 1f, Mathf.Abs(transform.lossyScale.z)));
            Gizmos.color = Wire;
            const int segments = 48;
            Vector3 prev = new Vector3(0.5f, 0f, 0f);
            for (int i = 1; i <= segments; i++)
            {
                float a = i * Mathf.PI * 2f / segments;
                var next = new Vector3(Mathf.Cos(a) * 0.5f, 0f, Mathf.Sin(a) * 0.5f);
                Gizmos.DrawLine(prev, next);
                prev = next;
            }
            if (selected)
            {
                Gizmos.color = Fill;
                Gizmos.DrawCube(Vector3.zero, new Vector3(0.7f, 0.01f, 0.7f));
            }
            Gizmos.matrix = Matrix4x4.identity;
        }
    }
}
