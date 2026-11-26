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

        // Returns the NPC that reacted (null if none stands there), so the dialogue can show who is talking.
        public static NpcGreeter Greet(Vector3 spot, Func<bool> stillTalking)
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
            return nearest;
        }

        // Model kind, e.g. "Raccoon" from "Raccoon_Rigged"; picks the waving portrait art.
        public string Species => (animator != null ? animator.name : name).Replace("_Rigged", "");

        // The NPC's name is the scene object two levels up (e.g. 대굴/Raccoon/Raccoon_Rigged). An NPC standing
        // outside a shop ("그믐화덕 · 외관") is that shop's owner, who has a name inside the shop.
        public string SpeakerName
        {
            get
            {
                string own = NameObject(this)?.name;
                if (string.IsNullOrEmpty(own) || !own.Contains("·")) return own;
                string shop = own.Split('·')[0].Trim();
                foreach (NpcGreeter other in active)
                {
                    Transform named = NameObject(other);
                    if (other == this || other.Species != Species || named == null || named.name.Contains("·")) continue;
                    if (named.parent != null && named.parent.name.Contains(shop)) return named.name;
                }
                return null;
            }
        }

        private static Transform NameObject(NpcGreeter greeter) => greeter.transform.parent != null ? greeter.transform.parent.parent : null;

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
