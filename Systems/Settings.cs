using Microsoft.Xna.Framework.Audio;
using Microsoft.Xna.Framework.Media;

namespace Runner_Game
{
    /// <summary>
    /// Player settings from the settings menu (saved with SaveSystem when the menu closes)
    /// </summary>
    public static class Settings
    {
        // Music volume from 0 to 1 (the title and shop fades stop at this instead of full)
        private static float _musicVolume = 1f;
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
        public static float SfxVolume { get; set; } = 1f;

        // Menu clicks have their own slider
        public static float UiVolume { get; set; } = 1f;

        // How hard the screen shakes (0 = none, for anyone it makes queasy)
        public static float ShakeAmount { get; set; } = 1f;

        // Controller rumble strength (0 = off)
        public static float Rumble { get; set; } = 1f;

        // Couple frame freeze on big hits
        public static bool HitStop { get; set; } = true;

        // Easy / Normal / Hard / Rocky: how much hits hurt. Rocky also speeds the bosses up, packs the caves tighter,
        // and takes away the warnings (! marks, red floor bars, warning sounds) and the smash ring / crouch hint
        public enum Difficulty { Easy, Normal, Hard, Rocky }
        public static Difficulty Level { get; set; } = Difficulty.Normal;
        public static float DamageScale => Level switch { Difficulty.Easy => 0.6f, Difficulty.Hard => 1.4f, Difficulty.Rocky => 1.75f, _ => 1f };
        public static bool Rocky => Level == Difficulty.Rocky;

        // How visible the smash range ring is (0 turns it off)
        public static float SmashRingOpacity { get; set; } = 0.25f;

        // How much of the skin particle flair shows (0 turns it off)
        public static float SkinFxAmount { get; set; } = 1f;

        // Testing toggle, shop shows a pile of gems and buying is free
        public static bool InfiniteMoney { get; set; }

        // Hover Boots level 3: true = hold jump to hover, false = double jump (swapped in Gear)
        public static bool AirHover { get; set; }

        // "Equip it now?" popup after buying gear (its Don't show again button turns this off, Settings turns it back on)
        public static bool EquipPrompt { get; set; } = true;

        // Testing: where Play drops you instead of the map pick (not saved, always back to Map on launch)
        public static readonly string[] StartNames = { "Map", "Blue", "Ember", "Moss", "Void", "Bat", "Dragon", "Plant", "Hallway", "Golem" };
        public static int TestStart;
        public static bool Invincible;      // testing: nothing hurts, holes don't drop you
        public enum Obstacle { Off, Walls, Spikes, Rocks, Lasers, Crystals, Icicles, Vines, Mushrooms, VineSwing }
        public static Obstacle OnlySpawn;   // testing: only this shows up, over and over
        public static bool CaveEnd;         // testing: start near the end of the cave, right before the door
        public static bool PadUi;           // testing: every prompt shows Xbox buttons, even on keyboard
        public static bool ShowHitboxes;  // testing: outlines on the boss fight hitboxes (F3 flips it in the arena)
    }
}
