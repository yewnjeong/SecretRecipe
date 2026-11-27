using UnityEngine;

namespace BreadPrototype
{
    // Put it next to an NPC's Animator. Whatever moves the NPC (a patrol, a stroll), the Animator's "Moving" bool
    // follows how fast the model actually travels over the ground, so the NPC walks while moving and idles when it stops.
    public class NpcLocomotion : MonoBehaviour
    {
        [SerializeField] private float walkSpeed = .15f;
        // Ground speed at which the walk clip plays at normal speed (used when the controller has a "WalkRate" float).
        [SerializeField] private float walkRateSpeed = 2f;
        [SerializeField] private Vector2 walkRateRange = new(.8f, 2.2f);

        private Animator animator;
        private Vector3 last;
        private float speed;
        private bool hasWalkRate, hasMoveSpeed;

        private void Awake()
        {
            animator = GetComponent<Animator>();
            // An NPC without a walk (no "Moving" parameter) just keeps idling.
            if (animator != null && System.Array.TrueForAll(animator.parameters, p => p.name != "Moving")) animator = null;
            hasWalkRate = animator != null && System.Array.Exists(animator.parameters, p => p.name == "WalkRate");
            // A walk/run blend tree reads the ground speed in m/s from "MoveSpeed".
            hasMoveSpeed = animator != null && System.Array.Exists(animator.parameters, p => p.name == "MoveSpeed");
        }

        private void OnEnable()
        {
            last = transform.position;
            speed = 0;
        }

        private void LateUpdate()
        {
            float dt = Time.deltaTime;
            if (animator == null || dt <= 0) return;
            Vector3 step = Vector3.ProjectOnPlane(transform.position - last, Vector3.up);
            last = transform.position;
            // A jump to another room is a teleport, not a walk.
            float now = step.magnitude > 2 ? 0 : step.magnitude / dt;
            speed = Mathf.Lerp(speed, now, 1 - Mathf.Exp(-10 * dt));
            animator.SetBool("Moving", speed > walkSpeed);
            if (hasWalkRate) animator.SetFloat("WalkRate", Mathf.Clamp(speed / walkRateSpeed, walkRateRange.x, walkRateRange.y));
            if (hasMoveSpeed) animator.SetFloat("MoveSpeed", speed);
        }
    }
}
