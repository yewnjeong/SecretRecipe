using System.Collections.Generic;
using UnityEngine;

namespace BreadPrototype
{
    // Swings a store's door leaves outward. The game opens them when the player presses E at the door;
    // autoOpen brings back the old open-when-near behaviour.
    // Put it on the store root. Leaves are children whose name contains "Door" but not "Frame";
    // each leaf's pivot must sit on its hinge (set in Blender).
    public class StoreDoor : MonoBehaviour
    {
        [SerializeField] private Transform player;
        [SerializeField] private float openAngle = 95f;
        [SerializeField] private float openRadius = 1.6f;
        [SerializeField] private float speed = 4f;
        [SerializeField] private bool autoOpen;
        // Set for a door whose own renderers don't tell inside from outside (a shop's inside door):
        // the leaves swing toward this world direction instead of away from the store's center.
        [SerializeField] private Vector3 swingToward;

        private readonly List<Transform> leaves = new List<Transform>();
        private readonly List<Quaternion> closedRotations = new List<Quaternion>();
        private readonly List<float> outwardSigns = new List<float>();
        private readonly List<float> openAmounts = new List<float>();
        private readonly List<float> targets = new List<float>();

        public bool IsOpen => targets.Exists(t => t > 0.5f);

        private void Awake()
        {
            foreach (var t in GetComponentsInChildren<Transform>(true))
            {
                if (t == transform || !t.name.Contains("Door") || t.name.Contains("Frame")) continue;
                if (!t.TryGetComponent<MeshFilter>(out var filter) || filter.sharedMesh == null) continue;
                leaves.Add(t);
                closedRotations.Add(t.localRotation);
                outwardSigns.Add(OutwardSign(t, filter.sharedMesh));
                openAmounts.Add(0f);
                targets.Add(0f);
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
            Vector3 outward = swingToward != Vector3.zero
                ? Vector3.ProjectOnPlane(swingToward, Vector3.up).normalized
                : Vector3.ProjectOnPlane(hinge - center, Vector3.up).normalized;
            Vector3 arm = leafCenter - hinge;
            Vector3 swung = Quaternion.AngleAxis(90f, Vector3.up) * arm;
            return Vector3.Dot(swung, outward) >= 0f ? 1f : -1f;
        }

        public void Open() => SetAll(1f);
        public void Close() => SetAll(0f);
        public void Toggle() => SetAll(IsOpen ? 0f : 1f);

        // Opens only the leaf closest to a point, for stores with more than one door.
        public void Open(Vector3 near)
        {
            int nearest = Nearest(near);
            if (nearest >= 0) targets[nearest] = 1f;
        }

        // Shows the door already open so it can swing shut behind the player.
        public void SnapOpen(Vector3 near)
        {
            int nearest = Nearest(near);
            if (nearest < 0) return;
            openAmounts[nearest] = targets[nearest] = 1f;
            Apply(nearest);
        }

        // Shuts every leaf at once, e.g. before the room it belongs to is put away.
        public void SnapClosed()
        {
            for (int i = 0; i < leaves.Count; i++)
            {
                openAmounts[i] = targets[i] = 0f;
                Apply(i);
            }
        }

        private int Nearest(Vector3 point)
        {
            int nearest = -1;
            float best = float.MaxValue;
            for (int i = 0; i < leaves.Count; i++)
            {
                float distance = Vector3.ProjectOnPlane(point - leaves[i].position, Vector3.up).sqrMagnitude;
                if (distance >= best) continue;
                best = distance;
                nearest = i;
            }
            return nearest;
        }

        private void SetAll(float value)
        {
            for (int i = 0; i < targets.Count; i++) targets[i] = value;
        }

        private void Start()
        {
            if (player != null) return;
            var tagged = GameObject.FindWithTag("Player");
            player = tagged != null ? tagged.transform : Camera.main != null ? Camera.main.transform : null;
        }

        private void Update()
        {
            for (int i = 0; i < leaves.Count; i++)
            {
                if (autoOpen && player != null)
                    targets[i] = Vector3.ProjectOnPlane(player.position - leaves[i].position, Vector3.up).magnitude <= openRadius ? 1f : 0f;
                if (Mathf.Approximately(openAmounts[i], targets[i])) continue;
                openAmounts[i] = Mathf.MoveTowards(openAmounts[i], targets[i], speed * Time.deltaTime);
                Apply(i);
            }
        }

        private void Apply(int i)
        {
            float eased = Mathf.SmoothStep(0f, 1f, openAmounts[i]);
            // Swing around the world's vertical through the hinge, whatever way the leaf's own axes lie
            // (the shops' inside doors were exported lying down, so their local up is horizontal).
            Transform parent = leaves[i].parent;
            Vector3 up = parent != null ? parent.InverseTransformDirection(Vector3.up) : Vector3.up;
            leaves[i].localRotation = Quaternion.AngleAxis(outwardSigns[i] * openAngle * eased, up) * closedRotations[i];
        }
    }
}
