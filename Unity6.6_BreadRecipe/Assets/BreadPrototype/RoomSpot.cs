using UnityEngine;

namespace BreadPrototype
{
    public enum RoomSpotKind { Storage, Planter, Vent, TrashBin, SampleTray, Patrol, Siren }

    // An interior interaction placed in the scene. The transform's position is where the player presses E
    // (for Vent: where the player appears when sneaking in); visuals can be children.
    // Storage/Planter are for 내 빵집. Vent, TrashBin, SampleTray and Patrol only show up during a break-in.
    // Siren sits on the bell that rings when its note is picked up; every guard then storms over to the thief, angry.
    // The thief can press E at the bell first to switch it off.
    public class RoomSpot : MonoBehaviour
    {
        public RoomSpotKind kind;
        [Tooltip("Patrol: the points this guard walks between. Keep them outside the guard so they stay put.")]
        public Transform[] route;
        [Tooltip("Vent: the inside half of the secret entrance (bookshelf / window) that opens when the player sneaks in or out.")]
        public VillageSpot passage;
        [Tooltip("TrashBin: the swing lid that wobbles when the player presses E here. It rocks around its own X axis.")]
        public Transform movingPart;
        [Tooltip("Siren: the note (쪽지) that sets this bell off. Left empty, it rings for whichever note is nearest.")]
        public GameObject clue;

        private static readonly Color[] KindColors =
            { new(.9f,.6f,.3f), new(.95f,.5f,.7f), new(.6f,.6f,.6f), new(.5f,.55f,.45f), new(1f,.8f,.35f), new(1f,.35f,.35f), new(1f,.2f,.6f) };

        private void OnDrawGizmos()
        {
            Gizmos.color = KindColors[(int)kind];
            Vector3 p = transform.position;
            Gizmos.DrawWireSphere(p + Vector3.up * .05f, .25f);
            if (kind == RoomSpotKind.Siren)
            {
                if (clue != null) Gizmos.DrawLine(p, clue.transform.position + Vector3.up * .1f);
                return;
            }
            Vector3 last = p + new Vector3(1.45f, .05f, 0);
            for (int i = 1; i <= 32; i++)
            {
                float a = i * Mathf.PI * 2 / 32;
                Vector3 next = p + new Vector3(Mathf.Cos(a) * 1.45f, .05f, Mathf.Sin(a) * 1.45f);
                Gizmos.DrawLine(last, next);
                last = next;
            }
            if (route == null || route.Length < 2) return;
            for (int i = 0; i < route.Length; i++)
                if (route[i] != null && route[(i + 1) % route.Length] != null)
                    Gizmos.DrawLine(route[i].position + Vector3.up * .1f, route[(i + 1) % route.Length].position + Vector3.up * .1f);
        }
    }
}
