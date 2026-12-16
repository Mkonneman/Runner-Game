using System;
using System.IO;
using System.Collections.Generic;
using System.Text.Json;

namespace Runner_Game
{
    /// <summary>
    /// Everything that gets saved (gems, gear and settings)
    /// </summary>
    public class SaveData
    {
        public int Gems { get; set; }
        public int[] UpgradeLevels { get; set; }   // the old shop, only read to convert old saves
        public int[] ItemLevels { get; set; }
        public string[] Equipped { get; set; }
        public float MusicVolume { get; set; } = 1f;
        public float SfxVolume { get; set; } = 1f;
        public float UiVolume { get; set; } = 1f;
        public float ShakeAmount { get; set; } = 1f;
        public float Rumble { get; set; } = 1f;
        public bool HitStop { get; set; } = true;
        public bool CalmFlash { get; set; }
        public int BestScore { get; set; }
        public int[] TopScores { get; set; }
        public int[] TopMeters { get; set; }
        public float SmashRingOpacity { get; set; } = 0.25f;
        public float SkinFxAmount { get; set; } = 1f;
        public bool AirHover { get; set; }
        public bool EquipPrompt { get; set; } = true;
        public int Difficulty { get; set; } = 1;  // Normal
        public string[] KeyBindings { get; set; }
        public int WallDeaths { get; set; }       // for the "Wall: N, You: 0" pun
        public int Checkpoint { get; set; }       // checkpoint in the picked cave Play starts from
        public int Story { get; set; }            // cave picked on the map
        public int[] Reached { get; set; }        // furthest checkpoint reached per cave
        public bool[] Beaten { get; set; }        // bosses beaten
        public string[] Achievements { get; set; }
        public bool Cheated { get; set; }  // cheats were used, achievements stay off till a data reset
        public Dictionary<string, int> Stats { get; set; }       // lifetime stats for the trophies (runs, meters, gems...)
    }

    /// <summary>
    /// Saves and loads the game to a JSON file in AppData (so rebuilding the game doesnt wipe it)
    /// </summary>
    public static class SaveSystem
    {
        private static readonly string SavePath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "RockRush", "save.json");
        public static bool Off;  // the smoke test runs with this on so it never touches your real save

        /// <summary>
        /// Writes the current gems, upgrades and settings to the save file
        /// </summary>
        public static void Save()
        {
            if (Off) return;
            var data = new SaveData
            {
                Gems = Shop.RealGems,
                ItemLevels = Shop.Levels(),
                Equipped = Shop.EquippedNames(),
                MusicVolume = Settings.MusicVolume,
                SfxVolume = Settings.SfxVolume,
                UiVolume = Settings.UiVolume,
                ShakeAmount = Settings.ShakeAmount,
                Rumble = Settings.Rumble,
                HitStop = Settings.HitStop,
                CalmFlash = Settings.CalmFlash,
                BestScore = RunStats.Best,
                TopScores = RunStats.TopScores,
                TopMeters = RunStats.TopMeters,
                SmashRingOpacity = Settings.SmashRingOpacity,
                SkinFxAmount = Settings.SkinFxAmount,
                AirHover = Settings.AirHover,
                EquipPrompt = Settings.EquipPrompt,
                Difficulty = (int)Settings.Level,
                KeyBindings = Controls.Save(),
                Checkpoint = CaveZones.Checkpoint,
                Story = CaveZones.Story,
                Reached = CaveZones.Reached,
                Beaten = CaveZones.Beaten,
                WallDeaths = Screens.GameOverScreen.WallDeaths,
                Achievements = Runner_Game.Achievements.SaveUnlocked(),
                Stats = Runner_Game.Achievements.SaveStats(),
                Cheated = Runner_Game.Achievements.Cheated,
            };
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(SavePath));
                File.WriteAllText(SavePath, JsonSerializer.Serialize(data, new JsonSerializerOptions { WriteIndented = true }));
            }
            catch (IOException) { }  // Couldnt save (file locked or something), the game keeps going anyway
            catch (UnauthorizedAccessException) { }
        }

        /// <summary>
        /// Loads the save file if there is one, a missing or broken file just starts fresh
        /// </summary>
        public static bool Fresh;  // no save yet = first launch (the title offers How to Play)

        public static void Load()
        {
            try
            {
                Fresh = !File.Exists(SavePath);
                if (Fresh) return;
                var data = JsonSerializer.Deserialize<SaveData>(File.ReadAllText(SavePath));
                if (data == null) return;

                // Saves from before the gear update get their old upgrades turned into gear
                Shop.Load(data.Gems, data.ItemLevels ?? Shop.FromOldUpgrades(data.UpgradeLevels), data.Equipped);
                Settings.MusicVolume = Math.Clamp(data.MusicVolume, 0, 1);
                Settings.SfxVolume = Math.Clamp(data.SfxVolume, 0, 1);
                Settings.UiVolume = Math.Clamp(data.UiVolume, 0, 1);
                Settings.ShakeAmount = Math.Clamp(data.ShakeAmount, 0, 1);
                Settings.Rumble = Math.Clamp(data.Rumble, 0, 1);
                Settings.HitStop = data.HitStop;
                Settings.CalmFlash = data.CalmFlash;
                RunStats.Best = Math.Max(0, data.BestScore);
                RunStats.TopScores = data.TopScores ?? (RunStats.Best > 0 ? new[] { RunStats.Best } : Array.Empty<int>());  // older saves only had the best
                RunStats.TopMeters = data.TopMeters ?? Array.Empty<int>();
                Settings.SmashRingOpacity = Math.Clamp(data.SmashRingOpacity, 0, 1);
                Settings.SkinFxAmount = Math.Clamp(data.SkinFxAmount, 0, 1);
                Settings.AirHover = data.AirHover;
                Settings.EquipPrompt = data.EquipPrompt;
                Settings.Level = (Settings.Difficulty)Math.Clamp(data.Difficulty, 0, 3);
                Controls.Load(data.KeyBindings);
                if (data.Reached?.Length == CaveZones.Caves) CaveZones.Reached = data.Reached;
                if (data.Beaten?.Length == CaveZones.Caves) CaveZones.Beaten = data.Beaten;
                CaveZones.Story = Math.Clamp(data.Story, 0, CaveZones.Caves - 1);
                if (!CaveZones.Unlocked(CaveZones.Story)) CaveZones.Story = 0;
                CaveZones.Checkpoint = Math.Clamp(data.Checkpoint, 0, Math.Min(CaveZones.Reached[CaveZones.Story], CaveZones.Stops[CaveZones.Story].Length - 1));  // old saves' cave flags just go back to the start, a bad number can't point past the boss
                Screens.GameOverScreen.WallDeaths = Math.Max(0, data.WallDeaths);
                Runner_Game.Achievements.Load(data.Achievements, data.Stats);
                Runner_Game.Achievements.Cheated = data.Cheated;
            }
            catch (Exception e) when (e is IOException || e is JsonException || e is UnauthorizedAccessException) { }
        }

        /// <summary>
        /// Wipes everything back to a fresh install (gems, gear, progress, settings, keys) and saves right away
        /// </summary>
        public static void ResetPlayerData()
        {
            Settings.Reset();
            Controls.ResetToDefaults();
            Shop.Load(0, null, null);
            CaveZones.Checkpoint = 0; CaveZones.Story = 0;
            CaveZones.Reached = new int[CaveZones.Caves]; CaveZones.Beaten = new bool[CaveZones.Caves];
            Screens.GameOverScreen.WallDeaths = 0;
            RunStats.Best = RunStats.SeedScore;  // back to the dev's run to beat
            RunStats.TopScores = new[] { RunStats.SeedScore }; RunStats.TopMeters = new[] { RunStats.SeedMeters };
            Runner_Game.Achievements.Load(null, null);
            Runner_Game.Achievements.Cheated = false;  // a fresh start earns achievements again
            Save();
        }
    }
}
