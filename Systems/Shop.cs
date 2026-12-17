using System;
using System.Linq;
using Microsoft.Xna.Framework;

namespace Runner_Game
{
    /// <summary>
    /// The 3 gear slots, one item equipped in each
    /// </summary>
    // Skin is just looks, picked in the shop (not in Gear). Armor = augments, there's two spots (Armor2 is the second one).
    // Health is the shop's max health upgrade, never worn. Pet goes with you (Mini Golem, Mini Bat or Dragon Head)
    public enum Slot { Weapon, Ability, Armor, Skin, Armor2, Health, Pet }

    /// <summary>
    /// Every item in the game (append new ones at the end so old saves still line up!)
    /// </summary>
    public enum ItemId
    {
        Hammer, Pickaxe, QuakeHammer, RocketLauncher,
        Dash, PatchUp, BubbleShield, TimeSlow,
        HazardHat, MinersVest, MirrorHelm, SpringBoots, CrystalPlate, HoverBoots, LuckyCharm, PhoenixHeart,
        Drill,
        SkinExplorer, SkinTraveller, SkinThief, SkinSoldier, SkinNinja, SkinHazmat, SkinSpacesuit,
        SkinGoldenExplorer, SkinRetroExplorer, SkinRoyalTraveller, SkinGlitchThief, SkinFrostSoldier, SkinStoneSoldier, SkinVoidNinja, SkinCrimsonNinja, SkinMagmaHazmat, SkinNegativeSpacesuit,
        BoomerangFlail, GolemiteCharm, HealthUp,
        BatPet, DragonPet
    }

    /// <summary>
    /// One item the merchant can sell
    /// </summary>
    public class Item
    {
        public ItemId Id;
        public string Name;
        public Slot Slot;
        public string Icon;           // texture path
        public int Price;             // gems to buy it (0 = worn from the start). Weapons, abilities and pets start owned anyway, theirs just sets the rarity
        public int UpgradePrice;      // each level costs this times the level you're on
        public float[] Values;        // the stat at level 1, 2, 3... (one value = can't be upgraded)
        public Func<float, string> Show;
        public bool InShop = true;    // flip this to hide it from the shop
        public ItemId? BaseSkin;      // recolored skins: the skin they came from (its flair, and they sit next to it in the shop)
        public Color[] Fx;            // recolored skins: colors their flair particles use instead
        public int MaxLevel => Values.Length;
        public bool StartsOwned => Price == 0 || InShop && Slot is Slot.Weapon or Slot.Ability or Slot.Pet;  // the shop only sells their upgrades
    }

    /// <summary>
    /// Gems, what you own, what level it's at, and what you have equipped
    /// </summary>
    public static class Shop
    {
        // Grouped by slot, order here does not matter
        public static readonly Item[] Items = new Item[]
        {
            // Weapons (what Smash does)
            new() { Id = ItemId.Hammer, Name = "Hammer", Slot = Slot.Weapon, Icon = "Images/Items/hammer", Price = 0, UpgradePrice = 15,
                    Values = new[] { 3f, 2.5f, 2f, -1.6f }, Show = v => v < 0 ? $"Smash walls and rocks, more reach, {-v:0.#}s cooldown that melts with your combo (none at x4). Missing ends the combo" : v < 3 ? $"Smash walls and rocks, more reach, {v:0.#}s cooldown that shrinks a bit with your combo" : $"Smash walls and rocks, {v:0.#}s cooldown" },
            new() { Id = ItemId.Pickaxe, Name = "Sacred Pick", Slot = Slot.Weapon, Icon = "Images/Items/pickaxe", Price = 600, UpgradePrice = 200,
                    Values = new[] { 1.4f, 1.15f, 0.75f }, Show = v => $"Quick, breaks spikes too, reach grows each level, {v:0.##}s cooldown" },
            new() { Id = ItemId.QuakeHammer, Name = "Quake Hammer", Slot = Slot.Weapon, Icon = "Images/Items/quake_hammer", Price = 400, UpgradePrice = 140,
                    Values = new[] { 3.5f, 2.8f, 2.2f, 1.6f }, Show = v => $"Huge swing that sends a shockwave along the ground{(v <= 2.8f ? ", smash midair to ground pound" : "")}{(v <= 2.2f ? ", taller shockwave" : "")}, {v:0.#}s cooldown" },
            new() { Id = ItemId.BoomerangFlail, Name = "Boomerang Flail", Slot = Slot.Weapon, Icon = "Images/Items/boomerang_flail", Price = 280, UpgradePrice = 100,
                    Values = new[] { 1.6f, 1.3f, 1f }, Show = v => $"Flies out and back, smashing everything it passes, bigger loop each level{(v <= 1 ? ", the chain cuts rocks too" : "")}, {v:0.#}s cooldown" },

            // Abilities (on the Ability key)
            new() { Id = ItemId.Dash, Name = "Dash", Slot = Slot.Ability, Icon = "Images/Items/dash", Price = 0, UpgradePrice = 30,
                    Values = new[] { 2f, 1.6f, 1.3f, 1.2f }, Show = v => $"Quick burst of speed, {v:0.##}s cooldown{(v <= 1.3f ? ", breaks everything you dash through" : "")}{(v <= 1.2f ? ", holds 2 dashes" : "")}" },
            new() { Id = ItemId.PatchUp, Name = "Heal Locket", Slot = Slot.Ability, Icon = "Images/Items/heal_locket", Price = 50, UpgradePrice = 50,
                    Values = new[] { 0.2f, 0.3f, -0.4f }, Show = v => $"Heals {MathF.Abs(v) * 100:0}% health, 25s cooldown{(v < 0 ? $", everything you break heals {LifeSteal * 100:0.#} HP" : "")}" },
            new() { Id = ItemId.BubbleShield, Name = "Bubble Shield", Slot = Slot.Ability, Icon = "Images/Items/bubble_shield", Price = 150, UpgradePrice = 70,
                    Values = new[] { 3f, 4f, 5f, -4f }, Show = v => v < 0 ? $"Nothing can hurt you for {-v:0}s, 9s cooldown" : $"A bubble that blocks one hit, lasts {v:0}s, {21 - 2 * v:0}s cooldown" },
            new() { Id = ItemId.TimeSlow, Name = "Time Slow", Slot = Slot.Ability, Icon = "Images/Items/time_slow", Price = 250, UpgradePrice = 100,
                    Values = new[] { 2.5f, 3.5f, -4.5f }, Show = v => v < 0 ? $"Slows the world to a third speed for {-v:0.#}s while you stay full speed, 20s cooldown" : $"Slows the world to half speed for {v:0.#}s, 20s cooldown" },
            // negative cooldown = homing rockets (the last upgrade)
            new() { Id = ItemId.RocketLauncher, Name = "Rocket Launcher", Slot = Slot.Ability, Icon = "Images/Items/rocket_launcher", Price = 300, UpgradePrice = 130,
                    Values = new[] { 8f, 6.5f, 5f, -5f }, Show = v => v < 0 ? $"Homing rockets, holds 2 at once, {-v:0.#}s cooldown" : v < 8 ? $"Homing rockets, {v:0.#}s cooldown" : $"Fires a rocket that blows up the next wall or rock, {v:0.#}s cooldown" },

            // Armor (always on)
            new() { Id = ItemId.HazardHat, Name = "Hazard Hat", Slot = Slot.Armor, Icon = "Images/Items/hazard_hat", Price = 0, UpgradePrice = 30,
                    Values = new[] { 0.23f, 0.21f, 0.19f }, Show = v => $"Falling rocks only take {v * 100:0}% of your health (normally 25%)" },
            new() { Id = ItemId.MinersVest, Name = "Miner's Vest", Slot = Slot.Armor, Icon = "Images/Items/miners_vest", Price = 50, UpgradePrice = 50,
                    Values = new[] { 0.97f, 0.95f, 0.92f }, Show = v => $"Everything hurts {(1 - v) * 100:0}% less" },  // tiny on purpose, max health is its own upgrade now
            new() { Id = ItemId.MirrorHelm, Name = "Mirror Helm", Slot = Slot.Armor, Icon = "Images/Items/mirror_helm", Price = 200, UpgradePrice = 150,
                    Values = new[] { 0.35f, 0.6f, 1f }, Show = v => $"Lasers bounce off you and break stuff ahead, beam lasts {v:0.##}s" + (v >= 1 ? ", hold Left to tilt it up" : "") },
            new() { Id = ItemId.SpringBoots, Name = "Spring Boots", Slot = Slot.Armor, Icon = "Images/Items/spring_boots", Price = 50, UpgradePrice = 40,
                    Values = new[] { 1.15f, 1.3f, 1.45f }, Show = v => $"Hold jump to go {(v - 1) * 100:0}% higher, tap for a hop" },
            new() { Id = ItemId.CrystalPlate, Name = "Crystal Plate", Slot = Slot.Armor, Icon = "Images/Items/crystal_plate", Price = 150, UpgradePrice = 70,
                    Values = new[] { 0.45f, 0.4f, 0.35f }, Show = v => $"Spikes only take {v * 100:0}% of your health (normally 50%)" },
            new() { Id = ItemId.HoverBoots, Name = "Hover Boots", Slot = Slot.Armor, Icon = "Images/Items/hover_boots", Price = 60, UpgradePrice = 60,
                    Values = new[] { 0.8f, 1.4f, 2f }, Show = v => $"Float over holes, hold jump in the air to hover for {v:0.#}s" },
            new() { Id = ItemId.LuckyCharm, Name = "Lucky Charm", Slot = Slot.Armor, Icon = "Images/Items/lucky_charm", Price = 50, UpgradePrice = 70,
                    Values = new[] { 1.25f, 1.5f, 2f }, Show = v => $"+{(v - 1) * 100:0}% gems from runs" },
            new() { Id = ItemId.PhoenixHeart, Name = "Phoenix Heart", Slot = Slot.Armor, Icon = "Images/Items/phoenix_heart", Price = 250, UpgradePrice = 250,
                    Values = new[] { 0.25f, 0.5f }, Show = v => $"Come back once per run with {v * 100:0}% health" },
            new() { Id = ItemId.GolemiteCharm, Name = "Mini Golem", Slot = Slot.Pet, Icon = "Images/Items/mini_golem", Price = 180, UpgradePrice = 90,
                    Values = new[] { 1f, 0.95f, 0.92f }, Show = v => v >= 1 ? "A mini golem walks with you, smashing rocks in the caves and punching bosses in boss fights" : $"Mini golem punches {(v < 0.93f ? "harder and " : "")}more often, boss hits do {(1 - v) * 100:0}% less damage" },
            new() { Id = ItemId.BatPet, Name = "Mini Bat", Slot = Slot.Pet, Icon = "Images/Items/bat_pet", Price = 180, UpgradePrice = 90,
                    Values = new[] { 1f, 1.4f, 1.8f }, Show = v => v <= 1 ? "A lil bat flies with you and grabs diamonds for you" : $"Bat flies {(v - 1) * 100:0}% faster and grabs diamonds from further away" },
            new() { Id = ItemId.DragonPet, Name = "Dragon Head", Slot = Slot.Pet, Icon = "Images/Items/dragon_pet", Price = 180, UpgradePrice = 90,
                    Values = new[] { 5f, 4f, 3f }, Show = v => $"A floating dragon skull, heals 1% health every {v:0}s while you're hurt" },
            // Max health, its own spot in the shop (not worn, always on)
            new() { Id = ItemId.HealthUp, Name = "Max Health", Slot = Slot.Health, Icon = "Images/Menu/gear_heart", Price = 100, UpgradePrice = 125,
                    Values = new[] { 1.25f, 1.5f, 1.75f }, Show = v => $"+{(v - 1) * 100:0}% max health" },
            // Drill is NOT a playable concept yet (fuel + cracking needs more design), hidden from the shop and gear till it's figured out
            // All its code is still in GameplayScreen (UpdateDrill, DrillTarget, DrawDrillCracks), flip InShop back to true to test it
            new() { Id = ItemId.Drill, Name = "Drill", Slot = Slot.Weapon, Icon = "Images/Items/drill", Price = 250, UpgradePrice = 100, InShop = false,
                    Values = new[] { 0.8f, 1.1f, 1.4f, 2.2f }, Show = v => v > 2 ? $"Drills twice as fast, {v:0.#}s of fuel" : $"Hold to drill through stuff, {v:0.#}s of fuel" },

            // Skins (cosmetic, from the Platformer Hero Pack by Drasnus), the explorer is the one you start as
            Skin(ItemId.SkinExplorer, "Explorer", "explorer", 0),
            Skin(ItemId.SkinTraveller, "Traveller", "traveller", 150),
            Skin(ItemId.SkinThief, "Thief", "thief", 200),
            Skin(ItemId.SkinSoldier, "Soldier", "soldier", 250),
            Skin(ItemId.SkinNinja, "Ninja", "ninja", 300),
            Skin(ItemId.SkinHazmat, "Hazmat", "hazmat", 350),
            Skin(ItemId.SkinSpacesuit, "Spacesuit", "spacesuit", 500),
            // Recolors of the skins above (made with Python/Pillow), their flair takes these colors
            Skin(ItemId.SkinGoldenExplorer, "Golden Explorer", "goldenexplorer", 1000, ItemId.SkinExplorer, "Solid gold from hat to boots", new Color(255, 210, 80), new Color(255, 240, 160)),
            Skin(ItemId.SkinRetroExplorer, "Retro Explorer", "retroexplorer", 300, ItemId.SkinExplorer, "Four shades of green, like an old handheld", new Color(139, 172, 15), new Color(48, 98, 48)),
            Skin(ItemId.SkinRoyalTraveller, "Royal Traveller", "royaltraveller", 400, ItemId.SkinTraveller, "Purple and gold, travels in style", new Color(170, 90, 230), new Color(255, 215, 90)),
            Skin(ItemId.SkinGlitchThief, "Glitch Thief", "glitchthief", 450, ItemId.SkinThief, "Stole a few frames, red and blue never line up", new Color(255, 60, 90), new Color(60, 220, 255)),
            Skin(ItemId.SkinFrostSoldier, "Frost Soldier", "frostsoldier", 400, ItemId.SkinSoldier, "Ice cold, the shells come out frozen", new Color(170, 230, 255)),
            Skin(ItemId.SkinStoneSoldier, "Stone Soldier", "stonesoldier", 350, ItemId.SkinSoldier, "Carved from cave rock, the golem approves", new Color(150, 145, 140)),
            Skin(ItemId.SkinVoidNinja, "Void Ninja", "voidninja", 800, ItemId.SkinNinja, "Pure shadow with a glowing edge", new Color(140, 50, 220)),
            Skin(ItemId.SkinCrimsonNinja, "Crimson Ninja", "crimsonninja", 450, ItemId.SkinNinja, "Red as a warning sign", new Color(150, 20, 30)),
            Skin(ItemId.SkinMagmaHazmat, "Magma Hazmat", "magmahazmat", 500, ItemId.SkinHazmat, "Drips lava instead of goo", new Color(255, 120, 30), new Color(255, 200, 80)),
            Skin(ItemId.SkinNegativeSpacesuit, "Negative Spacesuit", "negativespacesuit", 600, ItemId.SkinSpacesuit, "Every color flipped inside out", new Color(255, 130, 230)),
        }.OrderBy(i => i.Id).ToArray();

        private static Item Skin(ItemId id, string name, string key, int price, ItemId? baseSkin = null, string blurb = null, params Color[] fx) => new()
        {
            Id = id, Name = name, Slot = Slot.Skin, Icon = "Images/Items/skin_" + key, Price = price, UpgradePrice = 0, BaseSkin = baseSkin, Fx = fx.Length > 0 ? fx : null,
            Values = new[] { 1f }, Show = _ => blurb ?? "Cosmetic, just changes how you look"
        };

        // Folder under Images/Skins for the equipped skin's run + moves sheets
        public static string SkinFolder(ItemId? id) => "Images/Skins/" + (id ?? ItemId.SkinExplorer).ToString().Substring(4).ToLower();  // sorted so Items[(int)id] always works no matter how the list above is grouped

        public static Item Get(ItemId id) => Items[(int)id];

        private static int _gems;
        public static int Gems { get => Settings.InfiniteMoney ? 999999 : _gems; private set => _gems = value; }
        public static int RealGems => _gems;  // what actually gets saved
        private static readonly int[] _levels = new int[Items.Length];      // 0 = not owned yet
        private static readonly ItemId?[] _equipped = { ItemId.Hammer, ItemId.Dash, ItemId.HazardHat, ItemId.SkinExplorer, null, null, null };  // null = empty slot (Health is never filled) (put away in Gear)

        public static int Level(ItemId id) => Math.Min(_levels[(int)id], Get(id).MaxLevel);  // old saves can be past a max that got shorter
        public static bool Owns(ItemId id) => Level(id) > 0;
        public static bool IsMaxed(ItemId id) => Level(id) >= Get(id).MaxLevel;
        public static ItemId? Equipped(Slot slot) => (int)slot < _equipped.Length ? _equipped[(int)slot] : null;
        public static bool IsEquipped(ItemId id) => Equipped(Get(id).Slot) == id || Get(id).Slot == Slot.Armor && Equipped(Slot.Armor2) == id;  // augments: either spot

        // Max health (1 = 100 HP), only the shop's health upgrade changes it
        public static float MaxHealth => Owns(ItemId.HealthUp) ? Value(ItemId.HealthUp) : 1f;
        // What every hit gets multiplied by: the difficulty, then the Miner's Vest shaves a little off
        public static float DamageTaken => Settings.DamageScale * (IsEquipped(ItemId.MinersVest) ? Value(ItemId.MinersVest) : 1f);

        // The stat at the current level (level 1 if you don't own it, so the shop can preview it)
        public static float Value(ItemId id) => Get(id).Values[Math.Max(0, Level(id) - 1)];
        public static bool Trait(ItemId id) => Level(id) > 0 && Value(id) < 0;  // the final upgrade (stored as a negative value)

        // Gems to buy it, or to upgrade it once you own it
        // Pickaxe reach, longer every level
        public static float PickReach => 68f + 22f * Math.Max(0, Level(ItemId.Pickaxe) - 1);
        public static float HammerReach => 80f + 10f * Math.Max(0, Level(ItemId.Hammer) - 1) + (Trait(ItemId.Hammer) ? 6f : 0f);  // 80, 90, 100, 116
        public static float Momentum => Math.Max(0, Level(ItemId.Hammer) - 1) / 3f;  // how much of the combo eats the Hammer's cooldown (all of it maxed)
        public static bool TallQuake => Level(ItemId.QuakeHammer) >= 3;
        public static float BubbleCooldown => 15f - 2f * Math.Max(0, Level(ItemId.BubbleShield) - 1);  // 15, 13, 11, 9
        public static float SlowFactor => Trait(ItemId.TimeSlow) ? 0.35f : 0.5f;  // how fast the world runs during Time Slow
        public const float LifeSteal = 0.015f;  // maxed Heal Locket, 1.5 HP a break
        public static int AbilityCharges(ItemId? ability) => ability == ItemId.RocketLauncher && Trait(ItemId.RocketLauncher) ? 2 : 1;

        // Hover Boots: hold jump in the air to hover, longer each level (no double jump)
        public static void ApplyBoots(Runner runner)
        {
            if (!IsEquipped(ItemId.HoverBoots)) return;
            runner.AirHover = true;
            runner.SetHover(Value(ItemId.HoverBoots));
        }

        public static int Price(ItemId id) => Owns(id) ? Get(id).UpgradePrice * Level(id) : Get(id).Price;

        // 1 gem for every 10 points scored in a run (more with the Lucky Charm on)
        public static int GemsFromScore(int score) => (int)(score / 10 * (IsEquipped(ItemId.LuckyCharm) ? Value(ItemId.LuckyCharm) : 1f));

        public static void AddGems(int gems)
        {
            _gems += gems;
            SaveSystem.Save();
        }

        /// <summary>
        /// Buys it if you don't have it, otherwise buys the next level (false if maxed or too poor)
        /// </summary>
        public static bool Buy(ItemId id)
        {
            if (IsMaxed(id) || Gems < Price(id)) return false;
            if (!Settings.InfiniteMoney) Gems -= Price(id);
            _levels[(int)id]++;
            SaveSystem.Save();
            Achievements.Add("buys");
            if (IsMaxed(id) && Get(id).MaxLevel > 1) Achievements.Unlock("maxed");
            return true;
        }

        public static void Unequip(Slot slot)
        {
            _equipped[(int)slot] = null;
            SaveSystem.Save();
        }

        // Achievement rewards hand out items for free
        public static void Give(ItemId id) { if (!Owns(id)) { _levels[(int)id] = 1; SaveSystem.Save(); } }

        // into = which augment spot (Gear picks it), left out it takes the first empty one
        public static void Equip(ItemId id, Slot? into = null)
        {
            if (!Owns(id) || Get(id).Slot == Slot.Health || into == null && IsEquipped(id)) return;
            if (Get(id).Slot == Slot.Skin && id != ItemId.SkinExplorer) Achievements.Unlock("skin");
            var slot = Get(id).Slot;
            if (slot == Slot.Armor)
            {
                slot = into == Slot.Armor2 || into == null && _equipped[(int)Slot.Armor] != null && _equipped[(int)Slot.Armor2] == null ? Slot.Armor2 : Slot.Armor;
                int other = slot == Slot.Armor ? (int)Slot.Armor2 : (int)Slot.Armor;
                if (_equipped[other] == id) _equipped[other] = _equipped[(int)slot];  // moved between the two spots, they swap
            }
            _equipped[(int)slot] = id;
            SaveSystem.Save();
        }

        // For the save file
        public static int[] Levels() => (int[])_levels.Clone();
        public static string[] EquippedNames() => Array.ConvertAll(_equipped, e => e?.ToString() ?? "None");  // one per slot, in slot order

        /// <summary>
        /// Loads gems, levels and equipped gear from a save (anything weird gets fixed so you always have your starter gear)
        /// </summary>
        public static void Load(int gems, int[] levels, string[] equipped)
        {
            Gems = Math.Max(0, gems);
            for (int i = 0; i < _levels.Length; i++)
            {
                _levels[i] = levels != null && i < levels.Length ? Math.Clamp(levels[i], 0, Items[i].MaxLevel) : 0;
                if (Items[i].StartsOwned) _levels[i] = Math.Max(1, _levels[i]);
            }

            _equipped[0] = ItemId.Hammer; _equipped[1] = ItemId.Dash; _equipped[2] = ItemId.HazardHat; _equipped[3] = ItemId.SkinExplorer; _equipped[4] = null; _equipped[(int)Slot.Pet] = null;
            if (equipped == null) return;
            for (int slot = 0; slot < Math.Min(_equipped.Length, equipped.Length); slot++)
            {
                if (equipped[slot] == "None") _equipped[slot] = null;
                else if (Enum.TryParse(equipped[slot], out ItemId id) && Owns(id) && Get(id).InShop)
                {
                    var kind = Get(id).Slot;
                    if ((int)kind == slot || slot == (int)Slot.Armor2 && kind == Slot.Armor) _equipped[slot] = id;
                    else if (kind == Slot.Pet) _equipped[(int)Slot.Pet] = id;  // old saves wore the mini golem as armor
                }
            }
            if (_equipped[4] == _equipped[2]) _equipped[4] = null;  // same augment twice, keep one
        }

        /// <summary>
        /// Turns a save from the old 6 upgrade shop into the new gear (keeps what lines up)
        /// </summary>
        public static int[] FromOldUpgrades(int[] old)
        {
            // old order was Phase Dash, Quick Dash, Tough Heart, Heavy Hammer, Healing, Lucky Gem (level 0 = default)
            int Old(int i) => old != null && i < old.Length ? old[i] : 0;
            var levels = new int[Items.Length];
            levels[(int)ItemId.Dash] = 1 + Old(1);
            levels[(int)ItemId.Hammer] = 1 + Old(3);
            levels[(int)ItemId.HazardHat] = 1;
            levels[(int)ItemId.MinersVest] = Old(2);
            levels[(int)ItemId.PatchUp] = Old(4);
            levels[(int)ItemId.LuckyCharm] = Old(5);
            return levels;
        }

        // Quick self check that the table lines up with the enum (runs once at startup in debug)
        [System.Diagnostics.Conditional("DEBUG")]
        public static void Check()
        {
            for (int i = 0; i < Items.Length; i++)
                System.Diagnostics.Debug.Assert((int)Items[i].Id == i, $"Shop item {Items[i].Name} is out of order");
            System.Diagnostics.Debug.Assert(Items.Length == Enum.GetValues<ItemId>().Length, "every ItemId needs a shop entry");
            System.Diagnostics.Debug.Assert(Items.Where(i => i.Price == 0).Select(i => i.Slot).Distinct().Count() == 4, "one starter item per slot");
        }
    }
}
