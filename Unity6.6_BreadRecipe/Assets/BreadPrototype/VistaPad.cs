using UnityEngine;

namespace BreadPrototype
{
    // A patch of the outer terrain pressed to a set height when "바깥 풍경 굽기" runs: a hill top for a
    // landmark, a level spot for a building, or a basin under a waterfall (put it below 0).
    // Move it (its Y is the ground height it makes), rotate (Y) and scale (X, Z = width and depth in metres).
    public class VistaPad : MonoBehaviour
    {
        [Tooltip("평평한 가운데 비율 — 클수록 넓은 단, 작을수록 둥근 언덕")]
        [Range(0f, 0.95f)] public float flatTop = 0.45f;

        private static readonly Color Wire = new Color(0.55f, 0.4f, 0.2f, 1f);

        // How strongly this pad sets the ground at a world XZ point (0 outside .. 1 on the flat top).
        public float Weight(float x, float z)
        {
            Vector3 local = Quaternion.Inverse(Quaternion.Euler(0f, transform.eulerAngles.y, 0f))
                            * new Vector3(x - transform.position.x, 0f, z - transform.position.z);
            float rx = Mathf.Max(0.05f, Mathf.Abs(transform.lossyScale.x) * 0.5f);
            float rz = Mathf.Max(0.05f, Mathf.Abs(transform.lossyScale.z) * 0.5f);
            float r = new Vector2(local.x / rx, local.z / rz).magnitude;
            if (r >= 1f) return 0f;
            float t = Mathf.Clamp01((1f - r) / Mathf.Max(0.01f, 1f - flatTop));
            return t * t * (3f - 2f * t);
        }

        public float Height => transform.position.y;

        private void OnDrawGizmos()
        {
            Gizmos.color = Wire;
            Ring(1f);
            Ring(flatTop);
        }

        private void Ring(float scale)
        {
            Gizmos.matrix = Matrix4x4.TRS(transform.position, Quaternion.Euler(0f, transform.eulerAngles.y, 0f),
                new Vector3(Mathf.Abs(transform.lossyScale.x) * scale, 1f, Mathf.Abs(transform.lossyScale.z) * scale));
            Vector3 prev = new Vector3(0.5f, 0f, 0f);
            for (int i = 1; i <= 48; i++)
            {
                float a = i * Mathf.PI * 2f / 48;
                var next = new Vector3(Mathf.Cos(a) * 0.5f, 0f, Mathf.Sin(a) * 0.5f);
                Gizmos.DrawLine(prev, next);
                prev = next;
            }
            Gizmos.matrix = Matrix4x4.identity;
        }
    }
}
