using UnityEngine;

namespace BreadPrototype
{
    public enum VillageSpotKind { StoryResident, Walker, PlantFriend, WalkStamp, LostItem, NoticeBoard, Shop, SecretEntrance, FallenChair, Greeter, Villager }

    // A village interaction placed in the scene. The transform's position is where the player presses E,
    // so move the object itself to relocate the interaction; visuals can be children.
    // Index picks which one: residents 0-2 (두두/와앙/밤톨), walkers 0-2 (뭉치/쿠왕/휘릭), plant friends 0-1 (새싹/꽃새싹),
    // stamps 0-2, lost items 0-2 (진저브레드 쿠키/리본/도토리), secret entrances 0 (그믐화덕) / 1 (비밀정원),
    // fallen chairs 0-7 for the plaza clean-up errand (movingPart = the chair).
    // Inside a shop, a SecretEntrance spot only drives the door motion of that shop's sneak-in entrance (see RoomSpot.passage).
    public class VillageSpot : MonoBehaviour
    {
        public VillageSpotKind kind;
        public int index;
        [Tooltip("Fallen chair: the chair's own axis that points up when it stands (Y for most models).")]
        public Vector3 uprightAxis = Vector3.up;
        [Tooltip("Greeter / Shop: who is talking (shown on the label) and what they say. The shop opens after its line.")]
        public string speaker;
        [TextArea] public string line;
        [Tooltip("Walkers and plant friends loop through these points. Keep them outside the walker so they stay put.")]
        public Transform[] route;
        [Tooltip("Secret entrance: where the player lands when sneaking back out. Empty = this spot.")]
        public Transform exitPoint;
        [Tooltip("Secret entrance: the part that moves aside (e.g. the bookshelf). Pushed in first, then slid.")]
        public Transform movingPart;
        public Vector3 pushOffset, slideOffset;
        [Tooltip("Secret entrance: leaves that swing open. Each leaf's pivot must sit on its hinge (set in Blender).")]
        public Transform[] swingLeaves;
        [Tooltip("How far the leaves swing (degrees).")]
        public float swingAngle = 85;
        [Tooltip("On: leaves open outward, toward this spot. Off: they open inward, away from it.")]
        public bool openTowardPlayer = true;
        [Tooltip("Folding screen: the leaves are a chain (first one hinged to the wall, each next one hinged to the previous) that folds up zig-zag.")]
        public bool foldLikeScreen;
        [Tooltip("Folding screen whose leaves have their pivot in the middle: hinge each leaf on its edge facing the first leaf instead.")]
        public bool hingeAtEdges;
        public float openSeconds = .8f;

        private Vector3 closedPosition;
        private Quaternion[] leafRotations;
        private Vector3[] leafPositions, leafHinges;
        private float[] leafSigns;
        private bool cached;
        private float openAmount, target;

        public Vector3 ExitPosition => exitPoint != null ? exitPoint.position : transform.position;
        public bool HasMotion => movingPart != null || (swingLeaves != null && swingLeaves.Length > 0);

        private void Cache()
        {
            if (cached || !HasMotion) return;
            if (movingPart != null) closedPosition = movingPart.position;
            int count = swingLeaves?.Length ?? 0;
            leafRotations = new Quaternion[count];
            leafPositions = new Vector3[count];
            leafHinges = new Vector3[count];
            leafSigns = new float[count];
            // Chain direction: from the first leaf toward the next one.
            Vector3 chain = count > 1 && swingLeaves[0] != null && swingLeaves[1] != null
                ? Vector3.ProjectOnPlane(Center(swingLeaves[1]) - Center(swingLeaves[0]), Vector3.up).normalized : Vector3.zero;
            for (int i = 0; i < count; i++)
            {
                Transform leaf = swingLeaves[i];
                if (leaf == null) continue;
                leafRotations[i] = leaf.rotation;
                leafPositions[i] = leaf.position;
                leafHinges[i] = leaf.position;
                if (hingeAtEdges && chain != Vector3.zero && leaf.GetComponentInChildren<Renderer>() is Renderer edge)
                {
                    Vector3 half = edge.bounds.extents;
                    leafHinges[i] = edge.bounds.center - chain * (Mathf.Abs(chain.x) * half.x + Mathf.Abs(chain.z) * half.z);
                }
                // Pick the direction that swings the leaf toward (or away from) the player.
                Vector3 arm = Center(leaf) - leafHinges[i];
                Vector3 one = leafHinges[i] + Quaternion.AngleAxis(swingAngle, Vector3.up) * arm;
                Vector3 other = leafHinges[i] + Quaternion.AngleAxis(-swingAngle, Vector3.up) * arm;
                bool oneIsFarther = (one - transform.position).sqrMagnitude > (other - transform.position).sqrMagnitude;
                leafSigns[i] = oneIsFarther != openTowardPlayer ? 1 : -1;
            }
            cached = true;
        }

        private static Vector3 Center(Transform part) =>
            part.GetComponentInChildren<Renderer>() is Renderer r ? r.bounds.center : part.position + part.forward;

        public void Open() { Cache(); target = 1; }
        public void Close() { Cache(); target = 0; }

        // Shows the entrance already open so it can close behind the player.
        public void SnapOpen()
        {
            Cache();
            openAmount = target = 1;
            Apply();
        }

        private void Update()
        {
            if (!cached || Mathf.Approximately(openAmount, target)) return;
            openAmount = Mathf.MoveTowards(openAmount, target, Time.deltaTime / Mathf.Max(.05f, openSeconds));
            Apply();
        }

        private void Apply()
        {
            float angle = swingAngle * Mathf.SmoothStep(0, 1, openAmount);
            if (foldLikeScreen) ApplyFold(angle);
            else
                for (int i = 0; i < leafRotations.Length; i++)
                    if (swingLeaves[i] != null)
                        swingLeaves[i].rotation = Quaternion.AngleAxis(leafSigns[i] * angle, Vector3.up) * leafRotations[i];
            if (movingPart == null) return;
            float push = Mathf.SmoothStep(0, 1, Mathf.Clamp01(openAmount * 2));
            float slide = Mathf.SmoothStep(0, 1, Mathf.Clamp01(openAmount * 2 - 1));
            movingPart.position = closedPosition + pushOffset * push + slideOffset * slide;
        }

        // Zig-zag fold: the first leaf turns on the wall hinge, every next leaf turns the other way
        // on the hinge it shares with the previous one, so the panels stack up like a folding screen.
        private void ApplyFold(float angle)
        {
            float sign = leafSigns.Length > 0 ? leafSigns[0] : 1;
            Quaternion previousTurn = Quaternion.identity;
            Vector3 previousHinge = Vector3.zero;
            for (int i = 0; i < leafRotations.Length; i++)
            {
                Transform leaf = swingLeaves[i];
                if (leaf == null) continue;
                Quaternion turn = Quaternion.AngleAxis((i % 2 == 0 ? sign : -sign) * angle, Vector3.up);
                // Where this leaf's hinge is now: carried along by the previous leaf.
                Vector3 hinge = i == 0 ? leafHinges[0] : previousHinge + previousTurn * (leafHinges[i] - leafHinges[i - 1]);
                leaf.position = hinge + turn * (leafPositions[i] - leafHinges[i]);
                leaf.rotation = turn * leafRotations[i];
                previousTurn = turn;
                previousHinge = hinge;
            }
        }

        private void RestoreClosed()
        {
            if (movingPart != null) movingPart.position = closedPosition;
            for (int i = 0; i < leafRotations.Length; i++)
                if (swingLeaves[i] != null)
                {
                    swingLeaves[i].rotation = leafRotations[i];
                    swingLeaves[i].position = leafPositions[i];
                }
        }

#if UNITY_EDITOR
        // Right-click the component header in the Inspector to watch it open, wait, and close again.
        // In edit mode the part is put back exactly where it was afterwards.
        [ContextMenu("열리는 모션 미리보기")]
        private void PreviewOpening()
        {
            if (!HasMotion) return;
            if (Application.isPlaying)
            {
                Open();
                Invoke(nameof(Close), openSeconds + 1f);
                return;
            }
            cached = false;
            Cache();
            double start = UnityEditor.EditorApplication.timeSinceStartup;
            void Step()
            {
                float t = (float)(UnityEditor.EditorApplication.timeSinceStartup - start);
                bool done = this == null || t >= openSeconds * 2 + 1;
                openAmount = t < openSeconds ? t / openSeconds
                    : t < openSeconds + 1 ? 1 : Mathf.Clamp01(1 - (t - openSeconds - 1) / openSeconds);
                if (done)
                {
                    if (this != null) RestoreClosed();
                    openAmount = 0;
                    cached = false;
                    UnityEditor.EditorApplication.update -= Step;
                }
                else Apply();
                UnityEditor.SceneView.RepaintAll();
            }
            UnityEditor.EditorApplication.update += Step;
        }
#endif

        private static readonly Color[] KindColors =
        {
            new(1f,.62f,.3f), new(.35f,.75f,1f), new(.45f,.9f,.4f), new(1f,.85f,.2f),
            new(.9f,.45f,.9f), new(1f,1f,1f), new(.3f,1f,.85f), new(1f,.3f,.3f), new(.85f,.65f,.4f), new(1f,.7f,.85f), new(.6f,.85f,1f)
        };

        private void OnDrawGizmos()
        {
            Color color = KindColors[(int)kind];
            Gizmos.color = color;
            Vector3 p = transform.position;
            Gizmos.DrawWireSphere(p + Vector3.up * .05f, .25f);
            DrawCircle(p, 1.45f);
            if (route != null && route.Length > 1)
                for (int i = 0; i < route.Length; i++)
                    if (route[i] != null && route[(i + 1) % route.Length] != null)
                        Gizmos.DrawLine(route[i].position + Vector3.up * .1f, route[(i + 1) % route.Length].position + Vector3.up * .1f);
            if (exitPoint != null) Gizmos.DrawLine(p, exitPoint.position);
            if (kind == VillageSpotKind.SecretEntrance) DrawSecretEntrance(color);
        }

        // A see-through pillar marks the entrance, an arrow shows which way the player faces,
        // and for a sliding part, a wire box shows where it ends up when open.
        private void DrawSecretEntrance(Color color)
        {
            Vector3 p = transform.position;
            Gizmos.color = new Color(color.r, color.g, color.b, .35f);
            Gizmos.DrawCube(p + Vector3.up * 1f, new Vector3(.5f, 2f, .5f));
            Gizmos.color = color;
            Vector3 tip = p + Vector3.up * .1f + transform.forward * 1.2f;
            Gizmos.DrawLine(p + Vector3.up * .1f, tip);
            Gizmos.DrawLine(tip, tip - Quaternion.Euler(0, 30, 0) * transform.forward * .35f);
            Gizmos.DrawLine(tip, tip - Quaternion.Euler(0, -30, 0) * transform.forward * .35f);
            if (movingPart == null || movingPart.GetComponentInChildren<Renderer>() is not Renderer part) return;
            Bounds closed = part.bounds;
            if (Application.isPlaying && cached) closed.center += closedPosition - movingPart.position;
            Gizmos.DrawWireCube(closed.center, closed.size);
            Vector3 open = closed.center + pushOffset + slideOffset;
            Gizmos.DrawLine(closed.center, closed.center + pushOffset);
            Gizmos.DrawLine(closed.center + pushOffset, open);
            Gizmos.DrawWireCube(open, closed.size);
        }

        private static void DrawCircle(Vector3 center, float radius)
        {
            Vector3 last = center + new Vector3(radius, .05f, 0);
            for (int i = 1; i <= 32; i++)
            {
                float a = i * Mathf.PI * 2 / 32;
                Vector3 next = center + new Vector3(Mathf.Cos(a) * radius, .05f, Mathf.Sin(a) * radius);
                Gizmos.DrawLine(last, next);
                last = next;
            }
        }
    }
}
