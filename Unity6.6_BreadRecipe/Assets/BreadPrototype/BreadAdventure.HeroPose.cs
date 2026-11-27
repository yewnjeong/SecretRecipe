using UnityEngine;

namespace BreadPrototype
{
    // Drives the player model's Animator (Assets/ART/Player/Player.controller) from the game state:
    // "Sneaking" while creeping with Shift on a mission, "Talking" while a talk with an NPC is open.
    // Walking and running come from NpcLocomotion on the model itself.
    public sealed partial class BreadAdventure
    {
        private Animator heroAnimator;
        private bool talkingToNpc;

        private void UpdateHeroPose()
        {
            if (!hero.gameObject.activeInHierarchy) return;
            if (heroAnimator == null) heroAnimator = hero.GetComponentInChildren<Animator>();
            if (heroAnimator == null || heroAnimator.runtimeAnimatorController == null) return;
            // The talk (and any shop it led into) is over once the game is back to exploring.
            if (mode == ScreenMode.Explore) talkingToNpc = false;
            heroAnimator.SetBool("Sneaking", mode == ScreenMode.Explore && Sneaking);
            heroAnimator.SetBool("Talking", talkingToNpc);
        }
    }
}
