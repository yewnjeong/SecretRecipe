using System.Collections.Generic;
using UnityEngine;

namespace BreadPrototype
{
    // A worn dirt foot-path for VillageGroundBaker. Its children are the control points
    // (in order); the path curves smoothly through them. Move the points in the scene,
    // duplicate one (Ctrl+D) to add a bend, then press "흙바닥 굽기" on the baker.
    public class GroundDirtPath : MonoBehaviour
    {
        [Tooltip("길 폭 (m)")]
        [Range(0.5f, 8f)] public float width = 2.4f;
        [Tooltip("폭이 들쭉날쭉한 정도")]
        [Range(0f, 0.6f)] public float widthJitter = 0.3f;
        [Range(0f, 1f)] public float strength = 0.9f;
        [Tooltip("가장자리가 풀과 섞이는 폭 (m)")]
        [Range(0.05f, 3f)] public float softness = 0.25f;
        [Tooltip("가장자리 울퉁불퉁한 정도 (m)")]
        [Range(0f, 2f)] public float edgeRoughness = 0.9f;
        [Tooltip("길 중간중간 풀이 끊고 지나가는 정도 — 높을수록 듬성듬성")]
        [Range(0f, 1f)] public float patchiness = 0.6f;
        [Tooltip("끊기는 덩어리 크기 — 작을수록 잘게")]
        [Range(0.3f, 3f)] public float patchScale = 1f;

        private static readonly Color Wire = new Color(0.55f, 0.35f, 0.15f, 1f);

        // Points along the smoothed centre line (world XZ), roughly every 0.25 m.
        public List<Vector2> Sample()
        {
            var pts = new List<Vector2>();
            foreach (Transform c in transform) pts.Add(new Vector2(c.position.x, c.position.z));
            var outPts = new List<Vector2>();
            if (pts.Count < 2) return outPts;
            for (int i = 0; i < pts.Count - 1; i++)
            {
                Vector2 p0 = pts[Mathf.Max(i - 1, 0)], p1 = pts[i], p2 = pts[i + 1], p3 = pts[Mathf.Min(i + 2, pts.Count - 1)];
                int steps = Mathf.Max(2, Mathf.CeilToInt(Vector2.Distance(p1, p2) / 0.25f));
                for (int s = 0; s < steps; s++) outPts.Add(CatmullRom(p0, p1, p2, p3, s / (float)steps));
            }
            outPts.Add(pts[pts.Count - 1]);
            return outPts;
        }

        private static Vector2 CatmullRom(Vector2 p0, Vector2 p1, Vector2 p2, Vector2 p3, float t)
        {
            float t2 = t * t, t3 = t2 * t;
            return 0.5f * (2f * p1 + (p2 - p0) * t + (2f * p0 - 5f * p1 + 4f * p2 - p3) * t2 + (3f * p1 - p0 - 3f * p2 + p3) * t3);
        }

        private void OnDrawGizmos()
        {
            var line = Sample();
            if (line.Count < 2) return;
            Gizmos.color = Wire;
            for (int i = 0; i < line.Count - 1; i++)
            {
                Vector2 a = line[i], b = line[i + 1];
                Vector2 n = new Vector2(-(b - a).y, (b - a).x).normalized * width * 0.5f;
                Gizmos.DrawLine(new Vector3(a.x, 0.08f, a.y), new Vector3(b.x, 0.08f, b.y));
                Gizmos.DrawLine(new Vector3(a.x + n.x, 0.08f, a.y + n.y), new Vector3(b.x + n.x, 0.08f, b.y + n.y));
                Gizmos.DrawLine(new Vector3(a.x - n.x, 0.08f, a.y - n.y), new Vector3(b.x - n.x, 0.08f, b.y - n.y));
            }
            foreach (Transform c in transform) Gizmos.DrawSphere(new Vector3(c.position.x, 0.1f, c.position.z), 0.25f);
        }
    }
}
