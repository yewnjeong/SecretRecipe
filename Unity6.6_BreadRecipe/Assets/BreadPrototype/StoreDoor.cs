using System.Collections.Generic;
using UnityEngine;

namespace BreadPrototype
{
    // Opens a store's door leaves outward when the player comes near.
    // Put it on the store root. Leaves are children whose name contains "Door" but not "Frame";
    // each leaf's pivot must sit on its hinge (set in Blender).
    public class StoreDoor : MonoBehaviour
    {
        [SerializeField] private Transform player;
        [SerializeField] private float openAngle = 95f;
        [SerializeField] private float openRadius = 1.6f;
        [SerializeField] private float speed = 4f;
        [SerializeField] private bool autoOpen = true;

        private readonly List<Transform> leaves = new List<Transform>();
        private readonly List<Quaternion> closedRotations = new List<Quaternion>();
        private readonly List<float> outwardSigns = new List<float>();
        private float openAmount, target;

        public bool IsOpen => target > 0.5f;

        private void Awake()
        {
            foreach (var t in GetComponentsInChildren<Transform>(true))
            {
                if (t == transform || !t.name.Contains("Door") || t.name.Contains("Frame")) continue;
                if (!t.TryGetComponent<MeshFilter>(out var filter) || filter.sharedMesh == null) continue;
                leaves.Add(t);
                closedRotations.Add(t.localRotation);
                outwardSigns.Add(OutwardSign(t, filter.sharedMesh));
            }
        }

        // Picks the swing direction that moves the leaf away from the store center.
        private float OutwardSign(Transform leaf, Mesh mesh)
        {
            Vector3 center = transform.position;
            foreach (var r in GetComponentsInChildren<Renderer>()) center += r.bounds.center;
            center /= GetComponentsInChildren<Renderer>().Length + 1;
            Vector3 leafCenter = leaf.TransformPoint(mesh.bounds.center);
            Vector3 hinge = leaf.position;
            Vector3 outward = Vector3.ProjectOnPlane(hinge - center, Vector3.up).normalized;
            Vector3 arm = leafCenter - hinge;
            Vector3 swung = Quaternion.AngleAxis(90f, Vector3.up) * arm;
            return Vector3.Dot(swung, outward) >= 0f ? 1f : -1f;
        }

        public void Open() => target = 1f;
        public void Close() => target = 0f;
        public void Toggle() => target = IsOpen ? 0f : 1f;

        private void Start()
        {
            if (player != null) return;
            var tagged = GameObject.FindWithTag("Player");
            player = tagged != null ? tagged.transform : Camera.main != null ? Camera.main.transform : null;
        }

        private void Update()
        {
            if (autoOpen && player != null)
            {
                bool near = false;
                foreach (var leaf in leaves)
                    near |= Vector3.ProjectOnPlane(player.position - leaf.position, Vector3.up).magnitude <= openRadius;
                target = near ? 1f : 0f;
            }

            if (Mathf.Approximately(openAmount, target)) return;
            openAmount = Mathf.MoveTowards(openAmount, target, speed * Time.deltaTime);
            float eased = Mathf.SmoothStep(0f, 1f, openAmount);
            for (int i = 0; i < leaves.Count; i++)
                leaves[i].localRotation = closedRotations[i] * Quaternion.AngleAxis(outwardSigns[i] * openAngle * eased, Vector3.up);
        }
    }
}
