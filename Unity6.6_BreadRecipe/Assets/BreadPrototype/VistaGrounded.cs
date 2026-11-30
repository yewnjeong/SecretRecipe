using UnityEngine;

namespace BreadPrototype
{
    // Keeps scenery standing on the outer terrain: after "바깥 풍경 굽기" this object (or, with seatChildren,
    // each of its children) is moved up or down onto the new ground, plus heightOffset.
    // Put it on landmarks you place by hand (a negative offset sinks the foot into the ground) and on groups
    // of small things like flowers.
    public class VistaGrounded : MonoBehaviour
    {
        [Tooltip("자식들을 하나씩 땅에 붙여요 (꽃 무리 같은 그룹용)")]
        public bool seatChildren;
        [Tooltip("땅 높이에서 더하는 값 (m) — 음수면 살짝 묻혀요")]
        public float heightOffset;
    }
}
