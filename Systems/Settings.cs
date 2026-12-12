using Microsoft.Xna.Framework.Media;

namespace Runner_Game
{
    /// <summary>
    /// Player settings from the settings menu (saved with SaveSystem when the menu closes)
    /// </summary>
    public static class Settings
    {
        static Settings() => Reset();

        // Everything back to how a fresh install starts, testing all off (Reset data uses it too)
        public static void Reset()
        {
            _musicVolume = 1f; SfxVolume = 1f; UiVolume = 1f; ShakeAmount = 1f; Rumble = 1f; HitStop = true; CalmFlash = false; Level = Difficulty.Normal;  // music volume goes in next frame (Music.Update)
            SmashRingOpacity = 0.25f; SkinFxAmount = 1f; AirHover = false; EquipPrompt = true;
            InfiniteMoney = false; TestStart = 0; Invincible = false; OnlySpawn = Obstacle.Off; CaveEnd = false; PadUi = false; ShowHitboxes = false;
        }

        // Music volume from 0 to 1 (the title and shop fades stop at this instead of full)
        private static float _musicVolume;
        public static float MusicVolume
        {
            get => _musicVolume;
            set
            {
                _musicVolume = value;
                MediaPlayer.Volume = value;
            }
        }

        // Sound effect volume from 0 to 1 (crash, smash, etc), every game sound multiplies by it (PlaySfx / Sfx.Play)
        public static float SfxVolume { get; set; }

        // Menu clicks have their own slider
        public static float UiVolume { get; set; }

        // How hard the screen shakes (0 = none, for anyone it makes queasy)
        public static float ShakeAmount { get; set; }

        // Controller rumble strength (0 = off)
        public static float Rumble { get; set; }

        // Couple frame freeze on big hits
        public static bool HitStop { get; set; }

        // Reduce flashing: full screen flashes go faint, hit flashes soften and the hurt blink turns into a steady fade
        public static bool CalmFlash { get; set; }

        // Easy / Normal / Hard / Rocky: how much hits hurt. Rocky also speeds the bosses up, packs the caves tighter,
        // and takes away the warnings (! marks, red floor bars, warning sounds) and the smash ring / crouch hint
        public enum Difficulty { Easy, Normal, Hard, Rocky }
        public static Difficulty Level { get; set; }
        public static float DamageScale => Level switch { Difficulty.Easy => 0.6f, Difficulty.Hard => 1.4f, Difficulty.Rocky => 1.75f, _ => 1f };
        public static bool Rocky => Level == Difficulty.Rocky;

        // How visible the smash range ring is (0 turns it off)
        public static float SmashRingOpacity { get; set; }

        // How much of the skin particle flair shows (0 turns it off)
        public static float SkinFxAmount { get; set; }

        // Testing toggle, shop shows a pile of gems and buying is free (not saved, always off on launch)
        public static bool InfiniteMoney { get; set; }

        // Hover Boots level 3: true = hold jump to hover, false = double jump (swapped in Gear)
        public static bool AirHover { get; set; }

        // "Equip it now?" popup after buying gear (its Don't show again button turns this off, Settings turns it back on)
        public static bool EquipPrompt { get; set; }

        // Testing: where Play drops you instead of the map pick (not saved, always back to Map on launch)
        public static readonly string[] StartNames = { "Map", "Blue", "Ember", "Moss", "Void", "Bat", "Dragon", "Plant", "Hallway", "Golem" };
        public static int TestStart;
        public static bool Invincible;      // testing: nothing hurts, holes don't drop you
        public enum Obstacle { Off, Walls, Spikes, Rocks, Lasers, Crystals, Icicles, Vines, Mushrooms, VineSwing }
        public static Obstacle OnlySpawn;   // testing: only this shows up, over and over
        public static bool CaveEnd;         // testing: start near the end of the cave, right before the rock wall sweep
        public static bool PadUi;           // testing: every prompt shows Xbox buttons, even on keyboard
        public static bool ShowHitboxes;  // testing: outlines on the boss fight hitboxes (F3 flips it in the arena)
    }
}
