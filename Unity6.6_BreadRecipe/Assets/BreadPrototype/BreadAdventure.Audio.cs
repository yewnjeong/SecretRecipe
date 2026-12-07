using System.Collections.Generic;
using UnityEngine;

namespace BreadPrototype
{
    // Music, ambience and sound effects. Clips are loaded from Resources/Audio/{Music,Ambience,Sfx};
    // an effect recorded in several takes (knead_1, knead_2 ...) plays one of them at random.
    // Most effects are not called from the game code: UpdateAudio compares this frame's state with the last
    // (a knead counted, a clue picked up, a guard starting to chase ...) and plays what changed.
    // The clips were made for this game (sources and generator in Tools/Sound).
    public sealed partial class BreadAdventure
    {
        private const string MusicVolumeKey = "BreadPrototype.MusicVolume", SfxVolumeKey = "BreadPrototype.SfxVolume";
        private const float MusicFadeSeconds = 1.6f, MusicLevel = .55f, AmbienceLevel = .45f;

        // Loudness of each track relative to the others.
        private static readonly Dictionary<string, float> MusicGain = new()
        {
            ["bgm_title"] = .9f, ["bgm_village_day"] = .85f, ["bgm_village_evening"] = .8f, ["bgm_village_night"] = .65f,
            ["bgm_shop"] = .7f, ["bgm_cafe"] = .7f, ["bgm_sneak"] = .75f, ["bgm_chase"] = .8f, ["bgm_baking"] = .75f, ["bgm_ending"] = 1f,
        };

        // Default loudness of an effect (1 when not listed).
        private static readonly Dictionary<string, float> SfxGain = new()
        {
            ["ui_hover"] = .35f, ["ui_click"] = .6f, ["notify"] = .45f, ["step_dirt"] = .3f, ["step_floor"] = .3f, ["step_sneak"] = .22f,
            ["voice"] = .32f, ["key"] = .45f, ["shape_point"] = .6f, ["ingredient_pick"] = .7f, ["suspicious"] = .7f,
        };

        // Voice pitch of each NPC model, so a bear rumbles and a hamster squeaks.
        private static readonly Dictionary<string, float> VoicePitch = new()
        {
            ["Bear"] = .74f, ["LeafBear"] = .78f, ["ShefBear"] = .8f, ["Owl"] = .84f, ["Raccoon"] = .95f, ["Cat"] = 1.02f,
            ["Fox"] = 1.05f, ["Sheep"] = 1.1f, ["Puppy"] = 1.18f, ["Rabbit"] = 1.28f, ["Hedgehog"] = 1.34f, ["Squirrel"] = 1.4f,
            ["HatMouse"] = 1.42f, ["Mouse"] = 1.48f,
        };

        private readonly Dictionary<string, AudioClip[]> soundClips = new();
        private readonly Dictionary<string, float> musicResume = new();
        private readonly AudioSource[] musicSources = new AudioSource[2];
        private readonly AudioSource[] sfxSources = new AudioSource[10];
        private AudioSource ambienceSource;
        private int musicSlot, sfxSlot;
        private string musicNow, ambienceNow;
        private float musicVolume = 1, sfxVolume = 1, duckUntil, chaseSince = -99, lastStepAt;
        private int sfxFrame = -1, notifyFrame = -1;

        // ------------------------------------------------------------ setup and playback

        private void SetupAudio()
        {
            if (musicSources[0] != null) return;
            musicVolume = PlayerPrefs.GetFloat(MusicVolumeKey, 1);
            sfxVolume = PlayerPrefs.GetFloat(SfxVolumeKey, 1);
            var root = new GameObject("사운드 · Audio").transform;
            root.SetParent(transform, false);
            AudioSource Make(string name)
            {
                var source = new GameObject(name).AddComponent<AudioSource>();
                source.transform.SetParent(root, false);
                source.playOnAwake = false;
                source.spatialBlend = 0;
                return source;
            }
            for (int i = 0; i < musicSources.Length; i++) { musicSources[i] = Make("음악 " + i); musicSources[i].volume = 0; musicSources[i].priority = 0; }
            for (int i = 0; i < sfxSources.Length; i++) sfxSources[i] = Make("효과음 " + i);
            ambienceSource = Make("환경음");
            ambienceSource.loop = true;
            ambienceSource.volume = 0;
        }

        private AudioClip[] SoundClips(string folder, string name)
        {
            string key = folder + "/" + name;
            if (soundClips.TryGetValue(key, out AudioClip[] found)) return found;
            var list = new List<AudioClip>();
            if (Resources.Load<AudioClip>("Audio/" + key) is AudioClip single) list.Add(single);
            for (int i = 1; Resources.Load<AudioClip>($"Audio/{key}_{i}") is AudioClip take; i++) list.Add(take);
            if (list.Count == 0) Debug.LogWarning("사운드 없음: Audio/" + key);
            return soundClips[key] = list.ToArray();
        }

        // Plays an effect once. volume scales the effect's own default; jitter varies the pitch a little each time.
        private void Sfx(string name, float volume = 1, float pitch = 1, float jitter = .04f)
        {
            if (musicSources[0] == null) return;
            AudioClip[] clips = SoundClips("Sfx", name);
            if (clips.Length == 0) return;
            AudioSource source = sfxSources[sfxSlot = (sfxSlot + 1) % sfxSources.Length];
            source.Stop();
            source.clip = clips[Random.Range(0, clips.Length)];
            source.pitch = pitch * (1 + Random.Range(-jitter, jitter));
            string gainKey = name.StartsWith("voice_") ? "voice" : name;
            source.volume = volume * sfxVolume * (SfxGain.TryGetValue(gainKey, out float gain) ? gain : 1);
            source.Play();
            sfxFrame = Time.frameCount;
        }

        // A jingle plays over the music, which steps back while it rings.
        private void Jingle(string name, float volume = 1)
        {
            Sfx(name, volume, 1, 0);
            AudioClip[] clips = SoundClips("Sfx", name);
            if (clips.Length > 0) duckUntil = Now + clips[0].length * .85f;
        }

        // ------------------------------------------------------------ music and ambience

        private string WantedMusic()
        {
            switch (mode)
            {
                case ScreenMode.Title: return "bgm_title";
                case ScreenMode.Ending: return "bgm_ending";
                case ScreenMode.Baking or ScreenMode.Puzzle: return "bgm_baking";
                case ScreenMode.Naming: return musicNow ?? "bgm_title";
            }
            switch (room)
            {
                case Room.Village:
                    DayCycle.Phase phase = dayCycle != null ? dayCycle.Current : DayCycle.Phase.Day;
                    return phase switch
                    {
                        DayCycle.Phase.Afternoon => "bgm_village_evening",
                        DayCycle.Phase.Night => "bgm_village_night",
                        _ => "bgm_village_day"
                    };
                case Room.Cafe: return "bgm_cafe";
                case Room.Baguette or Room.Dessert when OnMission:
                    bool chased = false;
                    foreach (Watch watch in watches) chased |= watch.Body != null && watch.Chasing;
                    if (chased) chaseSince = Now;
                    // A chase keeps its music a moment after the guards give up, so it doesn't flicker.
                    return Now - chaseSince < 2.5f ? "bgm_chase" : "bgm_sneak";
                default: return "bgm_shop";
            }
        }

        private void PlayMusic(string name)
        {
            if (name == musicNow) return;
            AudioSource leaving = musicSources[musicSlot];
            if (musicNow != null && musicNow.StartsWith("bgm_village") && leaving.isPlaying) musicResume[musicNow] = leaving.time;
            musicNow = name;
            AudioClip[] clips = SoundClips("Music", name);
            if (clips.Length == 0) return;
            AudioSource next = musicSources[musicSlot = 1 - musicSlot];
            next.clip = clips[0];
            next.loop = name != "bgm_ending";
            next.volume = 0;
            next.Play();
            // The village picks up where it left off, like coming back outside.
            if (musicResume.TryGetValue(name, out float time) && time < next.clip.length) next.time = time;
        }

        private string WantedAmbience() => mode is ScreenMode.Title or ScreenMode.Ending ? null : room switch
        {
            Room.Village => "amb_village",
            Room.Baguette => "amb_hearth",
            Room.Dessert => "amb_stream",
            _ => "amb_bakery"
        };

        private void UpdateMusicAndAmbience()
        {
            PlayMusic(WantedMusic());
            float duck = Now < duckUntil ? .35f : 1;
            float pause = mode == ScreenMode.Pause ? .45f : 1;
            float step = Time.unscaledDeltaTime / MusicFadeSeconds;
            for (int i = 0; i < musicSources.Length; i++)
            {
                AudioSource source = musicSources[i];
                float target = i == musicSlot ? MusicLevel * musicVolume * duck * pause * (MusicGain.TryGetValue(musicNow ?? "", out float g) ? g : 1) : 0;
                // Ducking dips quickly and comes back slowly; crossfades take the full fade time.
                float rate = target < source.volume && i == musicSlot ? step * 3 : step;
                source.volume = Mathf.MoveTowards(source.volume, target, rate);
                if (i != musicSlot && source.volume <= 0 && source.isPlaying) source.Stop();
            }

            // Ambience fades out, swaps clip while silent, and fades back in.
            string wanted = WantedAmbience();
            bool night = room == Room.Village && dayCycle != null && dayCycle.Current == DayCycle.Phase.Night;
            float ambienceTarget = wanted != null && wanted == ambienceNow ? AmbienceLevel * sfxVolume * (night ? .55f : 1) : 0;
            ambienceSource.volume = Mathf.MoveTowards(ambienceSource.volume, ambienceTarget, step);
            if (wanted != ambienceNow && ambienceSource.volume <= 0)
            {
                ambienceNow = wanted;
                ambienceSource.Stop();
                AudioClip[] clips = wanted != null ? SoundClips("Ambience", wanted) : null;
                if (clips is { Length: > 0 }) { ambienceSource.clip = clips[0]; ambienceSource.Play(); }
            }
        }

        // ------------------------------------------------------------ footsteps and voices

        private Vector3 lastStepPosition;
        private float stepDistance;

        private void UpdateFootsteps()
        {
            Vector3 delta = Flat(hero.position - lastStepPosition);
            lastStepPosition = hero.position;
            // A jump of more than a stride is a teleport (entering a room), not walking.
            if (mode != ScreenMode.Explore || hiding != 0 || delta.magnitude > 1.5f) { stepDistance = 0; return; }
            stepDistance += delta.magnitude;
            float stride = Walking ? .5f : Running ? 1.05f : .78f;
            if (stepDistance < stride || Now - lastStepAt < .16f) return;
            stepDistance = 0;
            lastStepAt = Now;
            string surface = Sneaking ? "step_sneak" : room == Room.Village ? "step_dirt" : "step_floor";
            Sfx(surface, Walking ? .6f : Running ? 1.15f : 1, 1, .08f);
            if (!Walking) FootstepFx();
        }

        private static readonly int[] Pentatonic = { 0, 2, 4, 7, 9 };
        private int voicedChars;
        private string voicedLine;

        // While a line types out, the speaker chirps (뾱 · 삐 · 뿌) every few letters. The vowel picks the chirp's shape
        // and the letter picks a note of a five-note scale, so a line comes out as a tiny tune in the speaker's own pitch.
        private void UpdateVoice()
        {
            if (mode != ScreenMode.Dialogue || string.IsNullOrEmpty(dialogue)) { voicedLine = null; return; }
            if (voicedLine != dialogue || voicedChars > dialogue.Length) { voicedLine = dialogue; voicedChars = 0; }
            int shown = Mathf.Clamp(Mathf.FloorToInt((Now - dialogueStart) * TypeCharsPerSecond), 0, dialogue.Length);
            if (shown - voicedChars > 6) voicedChars = shown; // skipped ahead with E
            // Narration and letters (nobody named) type out with keyboard taps instead of a voice.
            if (string.IsNullOrEmpty(speakerName))
            {
                while (voicedChars < shown)
                    if (!char.IsWhiteSpace(dialogue[voicedChars++])) Sfx("key", 1, 1, .12f);
                return;
            }
            while (voicedChars < shown)
            {
                char c = dialogue[voicedChars++];
                if (voicedChars % 3 != 1 || c < '가' || c > '힣') continue;
                // Medial vowel of the syllable: ㅏㅐㅑㅒㅓㅔㅕㅖㅗㅘㅙㅚㅛㅜㅝㅞㅟㅠㅡㅢㅣ
                string chirp = ((c - '가') % 588 / 28) switch
                {
                    0 or 2 or 4 or 6 or 8 or 9 or 12 or 14 => "voice_pop",
                    13 or 16 or 17 or 18 => "voice_pup",
                    _ => "voice_pip"
                };
                float pitch = speakerSpecies != null && VoicePitch.TryGetValue(speakerSpecies, out float p) ? p : 1;
                float note = Mathf.Pow(2, Pentatonic[c * 7 % Pentatonic.Length] / 12f);
                // A line ending in ? or ! lifts its last chirps a little.
                bool lift = dialogue.Length - voicedChars < 4 && (dialogue[^1] == '?' || dialogue[^1] == '!');
                Sfx(chirp, 1, pitch * note * (lift ? 1.12f : 1), .02f);
            }
        }

        // ------------------------------------------------------------ state watching

        private sealed class AudioState
        {
            public ScreenMode Mode;
            public Step Step;
            public Room Room;
            public bool Accepted, Stolen, Disposed;
            public int Quest, Kneads, Shapes, Checkpoint, OvenHits, Misses, Ingredients, Drag, PendingTechniques,
                CoinsSpent, GoodwillSpent, DailyCoins, SalesCoins, DailyScore, Stamp, Pets, Affinity, Finds, Chairs, Errand, Clues, AlarmClues, Hiding;
            public float Fullness;
            public DayCycle.Phase Phase;
            public readonly bool[] Chasing = new bool[2];
            public readonly float[] Suspicion = new float[2];
        }

        private AudioState heard;
        private readonly float[] suspiciousAt = { -99, -99 };

        private AudioState ListenNow()
        {
            var s = new AudioState
            {
                Mode = mode, Step = step, Room = room, Accepted = progress.accepted, Stolen = progress.sampleStolen,
                Disposed = progress.evidenceDisposed, Quest = progress.quest, Kneads = kneads, Shapes = shapes,
                Checkpoint = shapeCheckpoint, OvenHits = ovenHits, Misses = stageMisses, Ingredients = ingredientMask,
                Drag = dragIngredient, PendingTechniques = pendingTechniqueGames, CoinsSpent = progress.coinsSpent, GoodwillSpent = progress.goodwillSpent,
                DailyCoins = progress.dailyCoins, SalesCoins = progress.salesCoins, DailyScore = progress.dailyScore, Stamp = stampProgress, Pets = progress.pets,
                Finds = progress.finds, Chairs = progress.chairsFixed, Errand = progress.errand, Clues = progress.clues,
                AlarmClues = alarmClues, Hiding = hiding, Phase = dayCycle != null ? dayCycle.Current : DayCycle.Phase.Day,
            };
            foreach (int a in progress.petAffinity) s.Affinity += a;
            foreach (float f in progress.petFullness) s.Fullness += f;
            for (int i = 0; i < watches.Length && i < 2; i++)
            {
                s.Chasing[i] = watches[i].Body != null && watches[i].Chasing;
                s.Suspicion[i] = watches[i].Body != null ? watches[i].Suspicion : 0;
            }
            return s;
        }

        private static bool Gained(int before, int after) => (after & ~before) != 0;

        private void UpdateAudio()
        {
            SetupAudio();
            AudioState was = heard, now = ListenNow();
            heard = now;
            if (was != null) { PlayChanges(was, now); PlayFxChanges(was, now); }
            else lastStepPosition = hero.position;
            UpdateMusicAndAmbience();
            // Steps and babble are background; they shouldn't stop a notice from chiming.
            int lastEffect = sfxFrame;
            UpdateFootsteps();
            UpdateVoice();
            sfxFrame = lastEffect;
            // A notice with nothing else to say gets a soft chime.
            if (notifyFrame >= 0 && notifyFrame < Time.frameCount)
            {
                if (sfxFrame < notifyFrame) Sfx("notify");
                notifyFrame = -1;
            }
            // Moving onto another control ticks; a control that slides under a still pointer (title scrolls) doesn't keep ticking.
            bool another = hoverSeen.HasValue && (!hoverHeard.HasValue || (hoverSeen.Value.center - hoverHeard.Value.center).magnitude > 24);
            if (another && Now - hoverTickAt > .1f) { Sfx("ui_hover", 1, 1, .02f); hoverTickAt = Now; }
            hoverHeard = hoverSeen;
            hoverSeen = null;
        }

        private void PlayChanges(AudioState was, AudioState now)
        {
            bool notebook(ScreenMode m) => m is ScreenMode.Book or ScreenMode.Bag or ScreenMode.Album;

            // --- screens
            if (was.Mode != now.Mode)
            {
                if (was.Mode == ScreenMode.Title) Jingle("jingle_start", .8f);
                else if (now.Mode == ScreenMode.Ending) Jingle("jingle_final");
                else if (was.Mode == ScreenMode.Naming) Sfx("ui_confirm");
                else if (notebook(now.Mode)) Sfx("ui_page");
                else if (was.Mode == ScreenMode.Stamp && now.DailyScore != was.DailyScore) { Sfx("stamp", 1.1f, .9f, 0); Sfx("shape_point", 1, 1.3f); }
            }

            // --- baking
            if (now.Mode == ScreenMode.Baking && was.Mode == ScreenMode.Baking)
            {
                if (now.Step != was.Step)
                {
                    if (now.Step == Step.Oven && was.Step != Step.Oven) Sfx("oven_open");
                    else if (now.Step == Step.Result)
                    {
                        Sfx("oven_close");
                        if (result >= 0) Jingle("jingle_bake_success");
                        else { Sfx("bake_flop"); Jingle("jingle_bake_fail", .9f); }
                    }
                    else if (now.Step == Step.Ingredients && was.Step != Step.Result) Sfx("stage_fail"); // two misses: start over
                }
                if (now.Kneads > was.Kneads) Sfx("knead", 1, 1 + now.Kneads * .03f);
                if (now.Shapes > was.Shapes) Sfx("shape_roll");
                if (now.Checkpoint > was.Checkpoint) Sfx("shape_point", 1, 1 + now.Checkpoint * .06f, 0);
                if (now.OvenHits > was.OvenHits) Sfx("check_ok", 1, 1 + now.OvenHits * .04f, 0);
                if (now.Misses > was.Misses && now.Step == was.Step) Sfx(now.Step == Step.Oven ? "oven_miss" : "check_miss");
                if (Gained(was.Ingredients, now.Ingredients)) Sfx("ingredient_drop");
                else if (Gained(now.Ingredients, was.Ingredients)) Sfx("ingredient_pick", 1, .85f);
                if (now.Drag >= 0 && was.Drag < 0) Sfx("ingredient_pick");
                if (Gained(now.PendingTechniques, was.PendingTechniques) && now.Step != Step.Ingredients) Sfx("technique_done");
            }

            // --- story and village
            if (now.Accepted && !was.Accepted) Jingle("jingle_quest_accept");
            if (now.Quest > was.Quest && !Finished) Jingle("jingle_quest_complete");
            if (now.CoinsSpent > was.CoinsSpent || now.GoodwillSpent > was.GoodwillSpent) Sfx("buy");
            if (now.SalesCoins > was.SalesCoins) Sfx("coin");
            if (now.DailyCoins > was.DailyCoins) { Jingle("jingle_daily_complete"); Sfx("coin"); }
            if (now.Mode == ScreenMode.Stamp && was.Mode == ScreenMode.Stamp)
            {
                if (now.Stamp > was.Stamp) Sfx("ui_click", 1.2f, 1 + now.Stamp * .08f, 0);
                else if (now.Stamp < was.Stamp) Sfx("check_miss");
            }
            if (Gained(was.Pets, now.Pets)) Jingle("jingle_befriend");
            else if (now.Affinity > was.Affinity) Sfx("pet_eat");
            if (now.Fullness > was.Fullness + 10) Sfx("pet_eat");
            if (Gained(was.Finds, now.Finds)) Jingle("jingle_item_get");
            if (Gained(was.Chairs, now.Chairs)) Sfx("chair");
            if (now.Errand > was.Errand) Jingle("jingle_daily_complete");
            if (now.Phase != was.Phase)
                Jingle(now.Phase switch { DayCycle.Phase.Afternoon => "jingle_evening", DayCycle.Phase.Night => "jingle_night", _ => "jingle_morning" }, .8f);
            if (now.Room != was.Room && now.Room == Room.Village && Now - passageSoundAt > 1.5f) Sfx("door_open", .7f);

            // --- break-ins
            if (now.Hiding != was.Hiding) Sfx(now.Hiding == 1 ? "hide_in" : "hide_out");
            if (Gained(was.Clues, now.Clues)) Sfx("clue");
            if (Gained(was.AlarmClues, now.AlarmClues)) Sfx("siren");
            if (now.Stolen && !was.Stolen) Sfx("steal");
            if (now.Disposed && !was.Disposed) Sfx("bin_lid");
            for (int i = 0; i < 2; i++)
            {
                // Spotted by sight; a siren or a stolen sample has its own sound.
                if (now.Chasing[i] && !was.Chasing[i] && !Gained(was.AlarmClues, now.AlarmClues)) Sfx("spotted");
                bool rising = now.Suspicion[i] > DetectionThreshold * .3f && was.Suspicion[i] <= DetectionThreshold * .3f;
                if (rising && !now.Chasing[i] && Now - suspiciousAt[i] > 3) { Sfx("suspicious"); suspiciousAt[i] = Now; }
            }
        }

        private float passageSoundAt = -99;

        // Door and passage sounds are played where they happen (see EnterThroughDoor, SneakIn, SneakOut).
        private void DoorSound(bool shopDoor)
        {
            passageSoundAt = Now;
            if (shopDoor) { Sfx("door_open"); Sfx("door_bell", .8f); }
            else Sfx("passage_open");
        }

        // ------------------------------------------------------------ UI

        private Rect? hoverSeen, hoverHeard;
        private float hoverTickAt = -99;

        // Called from Clicked: remembers the hovered control so moving onto a new one ticks.
        private void HoverSound(Rect rect, bool hovered)
        {
            if (hovered && Event.current != null && Event.current.type == EventType.Repaint) hoverSeen = rect;
        }
    }
}
