using UnityEngine;

namespace BreadPrototype
{
    // Hooks TrailerDirector uses to stage a cut: put the thief in a room (on a break-in if asked), walk her along
    // a path and trigger one moment (a line, hiding, a talk, a menu). Nothing here runs unless a trailer cut asks for it.
    public sealed partial class BreadAdventure
    {
        public enum TrailerRoom { Village, Home, Mongle, Gloom, Cafe, Garden }
        public enum TrailerPace { Walk, Sneak, Run }
        public enum TrailerAction { None, Line, Hide, Talk, PetNaming, PhotoFlash, Bake, NoticeBoard, Shop }

        internal const string TrailerSaveKey = SaveKey;
        // Guards ignore the thief while a trailer cut is staged, so a sneak take never ends in a scolding.
        internal bool trailerUnseen;
        private TrailerPace trailerPace;
        private bool trailerMoving;

        private bool TrailerWalking => trailerMoving && trailerPace == TrailerPace.Sneak;
        private bool TrailerRunning => trailerMoving && trailerPace == TrailerPace.Run;

        internal void TrailerStage(TrailerRoom place, bool mission, Transform start, bool pet)
        {
            if (mode is ScreenMode.Naming or ScreenMode.PetNaming) EndTextInput();
            if (string.IsNullOrEmpty(progress.playerName)) progress.playerName = "빵도둑";
            if (string.IsNullOrEmpty(progress.shopName)) progress.shopName = "내 빵집";
            progress.prologue = true;
            Room target = (Room)(int)place;
            if (mission)
            {
                progress.quest = target == Room.Baguette ? 1 : 5;
                progress.publicVisit = false;
                progress.pending = -1;
                progress.clues = 0;
            }
            if (pet)
            {
                progress.pets |= 1;
                progress.activePet = 0;
                if (string.IsNullOrEmpty(progress.petNames[0])) progress.petNames[0] = "콩이";
                progress.petFullness[0] = 100;
            }
            Vector3 arrival = start != null ? start.position : mission ? VentPoint(target) : Arrival(target);
            Enter(target, arrival, false);
            if (start != null) hero.rotation = Quaternion.Euler(0, start.eulerAngles.y, 0);
            mode = ScreenMode.Explore;
            afterDialogue = ScreenMode.Explore;
            afterDialogueAction = null;
            talkingToNpc = false;
            caughtUntil = 0;
            trailerUnseen = true;
            if (pet) SpawnCompanion();
        }

        // Walks toward `target` for one frame through the normal movement (collisions, slopes, walk animation).
        internal bool TrailerWalk(Vector3 target, TrailerPace pace)
        {
            trailerPace = pace;
            Vector3 delta = Flat(target - hero.position);
            trailerMoving = delta.sqrMagnitude > .0225f;
            if (!trailerMoving) return true;
            float speed = pace == TrailerPace.Sneak ? 1.95f : pace == TrailerPace.Run ? 7.2f : 4.6f;
            Vector3 step = Vector3.ClampMagnitude(delta, speed * Time.deltaTime);
            hero.rotation = Quaternion.Slerp(hero.rotation, Quaternion.LookRotation(delta), 1 - Mathf.Exp(-14 * Time.deltaTime));
            MoveHero(step);
            return false;
        }

        internal void TrailerStop() => trailerMoving = false;

        internal void TrailerAct(TrailerAction action, string line)
        {
            switch (action)
            {
                case TrailerAction.Line: Show(line); break;
                case TrailerAction.Hide: if (hiding == 0) ToggleHide(); break;
                case TrailerAction.Talk: Interact(); break;
                case TrailerAction.PetNaming:
                    petCandidate = 0;
                    BeginTextInput("");
                    mode = ScreenMode.PetNaming;
                    break;
                case TrailerAction.PhotoFlash:
                    if (mode != ScreenMode.Photo) EnterPhotoMode();
                    photoFlashUntil = Now + .25f;
                    break;
                case TrailerAction.Bake: StartBake(); break;
                case TrailerAction.NoticeBoard: mode = ScreenMode.NoticeBoard; break;
                case TrailerAction.Shop: mode = ScreenMode.Shop; break;
            }
        }

        internal void TrailerRelease()
        {
            trailerUnseen = false;
            trailerMoving = false;
        }
    }
}
