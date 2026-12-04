using UnityEngine;

namespace BreadPrototype
{
    // Drives the player model's Animator (Assets/ART/Player/Player.controller) from the game state:
    // "Sneaking" while creeping with Shift on a mission, "Talking" while a talk with an NPC is open.
    // Walking and running come from NpcLocomotion on the model itself.
    public sealed partial class BreadAdventure
    {
        private Animator heroAnimator;
        private bool talkingToNpc, guestPretending;

        private void UpdateHeroPose()
        {
            if (!hero.gameObject.activeInHierarchy) return;
            if (heroAnimator == null) heroAnimator = hero.GetComponentInChildren<Animator>();
            if (heroAnimator == null || heroAnimator.runtimeAnimatorController == null) return;
            // The talk (and any shop it led into) is over once the game is back to exploring.
            if (mode == ScreenMode.Explore) talkingToNpc = false;
            heroAnimator.SetBool("Sneaking", mode == ScreenMode.Explore && Sneaking);
            heroAnimator.SetBool("Talking", talkingToNpc);
            // Pretending to be a guest in 비밀정원: seated on the chair (Pose_Sit).
            heroAnimator.SetBool("Sitting", guestPretending);
        }

        private SkinnedMeshRenderer[] heroSkins;
        private bool heroHidden;

        // In a cramped room the follow camera can be pushed right up against the player and end up inside the
        // head, showing the open insides of the sleeves and hair. While the camera is inside (or almost touching)
        // the model, draw it as shadow only, so the floor shadow stays but the inside of the mesh is never seen.
        // Also hidden whenever the camera is closer to the focus point than the head is wide: from there it looks
        // up under the open hem of the hair.
        private void HideHeroAroundCamera(Vector3 cameraPosition, float cameraDistance)
        {
            if (heroSkins == null || heroSkins.Length == 0)
                heroSkins = hero.GetComponentsInChildren<SkinnedMeshRenderer>(false);
            bool inside = cameraDistance < (heroHidden ? 1.15f : 1f);
            foreach (SkinnedMeshRenderer skin in heroSkins)
            {
                if (skin == null) continue;
                Bounds bounds = skin.bounds;
                // Expanded by a bit more than the near clip plane, and a little more again to let go, so it doesn't flicker.
                bounds.Expand(heroHidden ? .3f : .2f);
                if (bounds.Contains(cameraPosition)) { inside = true; break; }
            }
            if (inside == heroHidden) return;
            heroHidden = inside;
            var casting = inside ? UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly : UnityEngine.Rendering.ShadowCastingMode.On;
            foreach (SkinnedMeshRenderer skin in heroSkins)
                if (skin != null) skin.shadowCastingMode = casting;
        }
    }
}
