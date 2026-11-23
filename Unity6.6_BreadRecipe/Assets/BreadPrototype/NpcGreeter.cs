using System;
using System.Collections.Generic;
using UnityEngine;

namespace BreadPrototype
{
    // Put it next to an NPC's Animator. When the player talks to the NPC (E), the game calls Greet with the spot it used:
    // the NPC either plays its greeting once (the controller's "Greet" trigger) or, with holdWhileTalking, keeps
    // greeting (the "Talking" bool) until the dialogue closes.
    public class NpcGreeter : MonoBehaviour
    {
        // Greeters register themselves so the game can find the one standing at the spot the player talked to.
        private static readonly List<NpcGreeter> active = new();

        [SerializeField] private bool holdWhileTalking;
        [SerializeField] private float reach = 2.5f;

        private Animator animator;
        private Func<bool> stillTalking;

        private void Awake() => animator = GetComponentInChildren<Animator>();

        private void OnEnable() => active.Add(this);

        private void OnDisable()
        {
            active.Remove(this);
            StopTalking();
        }

        public static void Greet(Vector3 spot, Func<bool> stillTalking)
        {
            NpcGreeter nearest = null;
            float best = float.MaxValue;
            foreach (NpcGreeter greeter in active)
            {
                float distance = Vector3.ProjectOnPlane(greeter.transform.position - spot, Vector3.up).magnitude;
                if (distance > greeter.reach || distance >= best) continue;
                best = distance;
                nearest = greeter;
            }
            nearest?.Begin(stillTalking);
        }

        // A guard that has just spotted the player jumps in surprise (the controller's "Alert" trigger), if it has one.
        public static void Startle(Transform body)
        {
            if (body == null) return;
            foreach (Animator animator in body.GetComponentsInChildren<Animator>())
                if (Array.Exists(animator.parameters, p => p.name == "Alert")) animator.SetTrigger("Alert");
        }

        private void Begin(Func<bool> talking)
        {
            if (animator == null) return;
            if (!holdWhileTalking)
            {
                animator.SetTrigger("Greet");
                return;
            }
            stillTalking = talking;
            animator.SetBool("Talking", true);
        }

        private void Update()
        {
            if (stillTalking != null && !stillTalking()) StopTalking();
        }

        private void StopTalking()
        {
            if (stillTalking == null) return;
            stillTalking = null;
            if (animator != null && animator.isActiveAndEnabled) animator.SetBool("Talking", false);
        }
    }
}
