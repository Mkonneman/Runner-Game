using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using Microsoft.Xna.Framework.Media;
using Runner_Game.StateManagement;

namespace Runner_Game.Screens
{
    /// <summary>
    /// What ended the run, picks which pun list the death screen uses
    /// </summary>
    public enum DeathCause { Rock, Spike, Wall, Laser, Hole, Door, Crystal, Icicle, Vine, Mushroom, Golem, Bat, Dragon, Plant }  // Door = beat the golem, the run is cleared (not really a death lol)

    /// <summary>
    /// The game over screen (a popup over the frozen game)
    /// </summary>
    public class GameOverScreen : GameScreen
    {
        // The run that just ended (closed along with this screen) and its score
        private readonly GameScreen _gameplay;
        private readonly int _score;

        // 1x1 white pixel for the dark overlay
        private Texture2D _pixel;

        // The two stone buttons side by side (click one or use the arrows and Enter)
        private static readonly string[] Options = { "Play Again", "Shop", "Main Menu", "Gear" };
        private static readonly int[] LeftToRight = { 1, 0, 2, 3 };  // how they sit on screen: Shop, Play Again, Main Menu, Gear
        private Texture2D _button;
        private Texture2D _shopIcon, _gearIcon;
        private Texture2D _tablet;  // stone tablet the run stats sit on
        private int _selected;

        // Rock puns for rocks (and anything without its own list), random every death
        private static readonly string[] Puns =
        {
            "You've hit rock bottom.",
            "That run was a little rocky.",
            "Looks like you took that for granite.",
            "Don't take it for granite, try again!",
            "Rock beats runner. Every time.",
            "Ouch. That one really rocked you.",
            "Pebble-y should have dodged that.",
            "Sedimentary, my dear runner.",
            "That rock had your number.",
            "That rock was boulder than you.",
            "That was a slate-ly bad dodge.",
            "Shale we try that again?",
            "You're making me quarry about you.",
            "Rock and roll? More like rock and fall.",
            "Igneous-ignorance is not bliss.",
            "Just a little mineral damage.",
            "Ore you okay?",
            "Gneiss try. Really.",
            "Rock, paper, scissors. Rock won.",
            "Stone cold defeat.",
            "Pumice-ed yourself you'd dodge that one.",
            "You're on the rocks now.",
            "Rocks: 1, Skull: 0.",
            "The cave rocked your world.",
            "Pebble-ieve in yourself next time.",
            "Boulder-dash? More like boulder-crash.",
        };

        // Walls get the most since you'll be seeing these a lot (oooh the wall roasts)
        private static readonly string[] WallPuns =
        {
            "You hit a wall. Literally.",
            "Brick-ed it.",
            "The wall wins this round.",
            "Wall: {walls}, You: 0",
            "Pro tip: walls don't move. You do.",
            "You stone-walled yourself.",
            "That wall had your name on it. Now it has your face.",
            "Mortar-fied.",
            "Another one bites the wall.",
            "Hey, at least the wall is okay.",
            "The smash button misses you.",
            "You and the wall are on a first face basis now.",
            "Bold strategy, running face first.",
            "That wall is going to tell its friends about you.",
            "Wall-come back anytime.",
            "Didn't see that coming? It was a wall.",
            "You're up against the wall now.",
            "Running into problems. Literally.",
            "Splat. A classic.",
            "That wall was load-bearing. So was your face.",
            "Your face just got a new wall-paper.",
            "Wall of shame: you're on it.",
        };

        // Lasers in the caves and the golem's eye beam
        private static readonly string[] LaserPuns =
        {
            "You got zapped.",
            "Laser focused... on you.",
            "Shocking, really.",
            "That red line was a hint.",
            "Well, that was a beam-er.",
            "Fried and true.",
            "You got lit up.",
            "Photon finish.",
            "Red means stop.",
            "Light work. For the laser.",
            "Tanning bed: maximum setting.",
            "That's what you get for stealing the spotlight.",
            "Ray-ted zero out of ten.",
            "Beam me up.",
        };

        // Beat the golem (not really a death lol)
        private static readonly string[] DoorPuns =
        {
            "You rocked it.",
            "That golem is gravel now.",
            "Stone cold victory.",
            "You crushed it. And him.",
            "Absolutely boulder.",
            "Ore-some work.",
            "Rock solid run.",
            "He's not a golem anymore. He's a pile.",
            "Cave cleared. Rock on.",
            "Golem? More like go-lame.",
            "Gem-erous amounts of skill.",
            "You made that boss look like a pebble.",
        };

        // No weapon on beats every other list
        private static readonly string[] NoWeaponPuns =
        {
            "Forgot your weapon? That's a rock-ie mistake.",
            "Bare hands vs a cave. The cave won.",
            "Next time pack something heavier than hope.",
            "No weapon equipped. Bold. Very bold.",
            "You brought a runner to a rock fight.",
            "Weapon slot: empty. Like your health bar.",
            "The shop sells weapons, just saying.",
            "Swing by the shop. Then swing something.",
            "Fists are a weapon. Not a good one.",
        };

        // Fell in a gap
        private static readonly string[] HolePuns =
        {
            "You fell for it.",
            "Hole-y moly.",
            "Mind the gap.",
            "That's one deep dive.",
            "Gone, but not floor-gotten.",
            "Floor not found.",
            "Gravity: still undefeated.",
            "That's the pits.",
            "Down the rabbit hole.",
            "Into the abyss. It says hi.",
            "Bottomless pit. Bottomless regret.",
            "Gap-ped out.",
            "That gap was a bit of a stretch.",
            "You've fallen and you can't get up.",
            "Ground control to runner...",
            "Jumped to conclusions. Not across the gap.",
        };

        // Floor spikes
        private static readonly string[] SpikePuns =
        {
            "Get the point?",
            "Right in the sole.",
            "That was a sharp decision.",
            "That's a pointed reminder.",
            "Spiked your chances.",
            "Stuck the landing. On a spike.",
            "On the cutting edge of failure.",
            "Pointless. Well, one point.",
            "You've been sharp-ened.",
            "Spikes 101: don't.",
            "Looks like you took that spike personally.",
        };

        // Gem spikes hanging off the ceiling
        private static readonly string[] CrystalPuns =
        {
            "Crystal clear: look up.",
            "Geode-bye.",
            "Shard luck.",
            "That gem was a cut above.",
            "Hard as diamonds. You aren't.",
            "What an ame-thyst-ake.",
            "Quartz of a second too slow.",
            "Facet-ious way to go.",
            "Some gems are better left un-touched.",
            "Hanging around is their whole thing. Not yours.",
            "You got gem-med up.",
            "Precious stone. Precious little health left.",
        };

        // Blue cave icicles
        private static readonly string[] IciclePuns =
        {
            "Ice to meet you.",
            "Chill out.",
            "Frozen in your tracks.",
            "Snow way you saw that coming.",
            "You got iced.",
            "That's an ice-ident.",
            "Icy what happened there.",
            "Freeze! ...too late.",
            "Hail no.",
            "Water you doing under there?",
            "The ceiling dropped a cold one on you.",
            "Should've looked up. Icicle you later.",
            "Cold. Ice cold.",
            "Brrr-illiant timing.",
        };

        // Died in a vine's grip (or just after it let go)
        private static readonly string[] VinePuns =
        {
            "Tangled up.",
            "You got a little too attached.",
            "Clingy much?",
            "Leaf me alone!",
            "Rooted to the spot.",
            "That's your vine-al answer?",
            "Stuck in a toxic relationship. With a plant.",
            "Hanging by a thread. Well, a vine.",
            "Plant-ly put, you're done.",
            "The grape escape didn't work out.",
            "The plant won. Let that sink in.",
            "Caught in the moss-t awkward spot.",
        };

        // Died mid mushroom launch
        private static readonly string[] MushroomPuns =
        {
            "Fun-gi, terrible landing.",
            "There wasn't mush-room for error.",
            "Lots of mushroom for improvement.",
            "Don't be a spore loser.",
            "Bounced right out of the run.",
            "Morel of the story: watch where you land.",
            "That launch was mush too much.",
            "Shroom with a view. Briefly.",
            "High hopes, low landing.",
            "Cap-tain, we're going down.",
            "Spore-adic jumping.",
        };

        // The bat: swoops, frost breath, gusts and its pits
        private static readonly string[] BatPuns =
        {
            "That bat really swooped you off your feet.",
            "Bat-tered and bruised.",
            "Bat luck.",
            "Fangs for playing.",
            "You got winged.",
            "Echo-located. Then eliminated.",
            "Frostbitten. By a bat.",
            "Screeched to a halt.",
            "You went a little batty.",
            "Hang in there. Upside down, ideally.",
            "Gone with the wind. The bat's wind.",
            "Wing and a miss.",
        };

        // The dragon skull: fireballs, the fire pour and the bursts out of the pipes
        private static readonly string[] DragonPuns =
        {
            "You got fired.",
            "Pipe down, it's over.",
            "Well done. Like, extra well done.",
            "That was a hot mess.",
            "Toast.",
            "Burnt out.",
            "You got roasted. Literally.",
            "No bones about it, you got cooked.",
            "Too hot to handle.",
            "That fireball had your name on it.",
            "Pipe dreams: over.",
            "Flame on. You off.",
        };

        // The plant: bites, thorns and vines
        private static readonly string[] PlantPuns =
        {
            "Leaf it to the professionals.",
            "You've been weeded out.",
            "Stem-ply outplayed.",
            "Nipped in the bud.",
            "Snapped up.",
            "That flower had a bite to it.",
            "A thorn in your side. And everywhere else.",
            "The root of the problem was you.",
            "Chewed up and spat out.",
            "Photosynthesis: complete. Run: not.",
            "Pushing up daisies. Literally.",
            "Petal to the metal, straight into its mouth.",
        };

        // The golem: punches, stomps and thrown rocks
        private static readonly string[] GolemPuns =
        {
            "Golem-ed over.",
            "Big rock, bigger problem.",
            "That boss was hard. Like, granite hard.",
            "Crushed it. You were the 'it'.",
            "Pro tip: he punches back.",
            "Bossed around.",
            "You got stomped.",
            "He'll be here when you get back. He's a rock.",
            "The golem says gg.",
            "A fist-ful of regret.",
            "That's a knockout.",
            "Rock solid beatdown.",
            "The bigger they are, the harder they punch.",
            "Hit the ground running? You hit the ground.",
        };

        // Every so often the pun is about the weapon you had on instead
        private static readonly Dictionary<ItemId, string[]> WeaponPuns = new()
        {
            [ItemId.Hammer] = new[] { "Hammer time is over.", "You nailed it. It was you.", "Should've hammered that home.", "Hit the nail on the head. Your head." },
            [ItemId.Pickaxe] = new[] { "You should've picked a better line.", "Pick yourself up and try again.", "Picky, picky. Just not quick enough.", "Mining your own business didn't work." },
            [ItemId.QuakeHammer] = new[] { "You shook the cave. The cave shook back.", "That's what I call a ground-breaking failure.", "Rumble? More like crumble.", "Your run was on shaky ground." },
            [ItemId.BoomerangFlail] = new[] { "What goes around comes around.", "It came back. You didn't.", "Flail-ure is part of the process.", "Threw it all away. Then it came back." },
            [ItemId.Drill] = new[] { "Drill-ed it. Not in a good way.", "You know the drill. Try again.", "Bore-ing ending.", "That run went down the drain. Er, drill." },
        };
        public static int WallDeaths;     // every death to a wall ever (saved)
        private static string _lastPun;  // so the same pun never shows twice in a row
        private readonly string _pun;
        private MouseState _lastMouse;

        private readonly bool _cleared;

        // Best score and the gem count that ticks up
        private readonly bool _newBest;
        private readonly int _gems;
        private float _age, _tickWait;
        private bool _testPick;  // testing a section: Cheats pops up once with Start at open
        private const float InputLock = 2f, PopTime = 0.4f, PopStagger = 0.12f;  // buttons stay away (and input is ignored) so mashing doesn't skip it
        private static readonly int[] PopOrder = { 0, 2, 1, 3 };  // Play Again, Main Menu, then the corners
        private float Pop(int i) => MathHelper.Clamp((_age - InputLock - Array.IndexOf(PopOrder, i) * PopStagger) / PopTime, 0, 1);
        private int _gemsShown;
        private readonly (string Value, string Label, Color Color)[] _stats;

        // Saves the run: best score, top 5, lifetime stats and achievements. True if it's a new best
        public static bool RecordRun(int score, DeathCause cause)
        {
            bool newBest = score > RunStats.Best;
            if (newBest) RunStats.Best = score;
            RunStats.Record(score, (int)(RunStats.Distance / 32));
            if (cause == DeathCause.Wall) WallDeaths++;
            Achievements.Unlock("first_run");
            Achievements.Add("runs"); Achievements.Add("meters", (int)(RunStats.Distance / 32)); Achievements.Add("seconds", (int)RunStats.Time); Achievements.Add("gems_earned", RunStats.GemsFor(score));  // lifetime stats
            if (WallDeaths >= 10) Achievements.Unlock("walls_died_10");
            SaveSystem.Save();
            return newBest;
        }

        public GameOverScreen(GameScreen gameplay, int score, DeathCause cause)
        {
            _cleared = cause == DeathCause.Door;
            if (_cleared) CaveZones.Checkpoint = 0;  // beat it, next run starts from the top
            _gameplay = gameplay;
            _score = score;
            _gems = RunStats.GemsFor(score);
            _newBest = RecordRun(score, cause);
            int seconds = (int)RunStats.Time;
            _stats = new[]
            {
                ($"{RunStats.Distance / 32:0}m", "distance", new Color(120, 200, 255)),
                ($"{seconds / 60}:{seconds % 60:00}", "time", Color.White),
                (RunStats.Walls.ToString(), "walls", new Color(110, 140, 220)),
                (RunStats.Rocks.ToString(), "rocks", new Color(200, 170, 130)),
                (RunStats.Gems.ToString(), "gems smashed", new Color(110, 240, 230)),
                ($"x{RunStats.BestMultiplier:0.0}", "best combo", Color.Orange),
            };

            // Random pun picked from whatever killed you (rerolls if it's the one you just saw)
            var puns = cause != DeathCause.Door && Shop.Equipped(Slot.Weapon) == null ? NoWeaponPuns : cause switch
            {
                DeathCause.Wall => WallPuns,
                DeathCause.Laser => LaserPuns,
                DeathCause.Hole => HolePuns,
                DeathCause.Spike => SpikePuns,
                DeathCause.Door => DoorPuns,
                DeathCause.Crystal => CrystalPuns,
                DeathCause.Icicle => IciclePuns,
                DeathCause.Vine => VinePuns,
                DeathCause.Mushroom => MushroomPuns,
                DeathCause.Golem => GolemPuns,
                DeathCause.Bat => BatPuns,
                DeathCause.Dragon => DragonPuns,
                DeathCause.Plant => PlantPuns,
                _ => Puns,
            };
            if (cause != DeathCause.Door && Shop.Equipped(Slot.Weapon) is ItemId weapon && WeaponPuns.TryGetValue(weapon, out var weaponPuns) && RandomHelper.Next(0, 3) == 0) puns = weaponPuns;
            string pick;
            do pick = puns[RandomHelper.Next(0, puns.Length - 1)]; while (pick == _lastPun);
            _lastPun = pick;
            _pun = pick.Replace("{walls}", WallDeaths.ToString());
            if (score == 67 || _gems == 67) _pun = "6... 7!";  // the meme beats any other pun

            // Popup so the crashed game stays visible behind it
            IsPopup = true;
            TransitionOnTime = TimeSpan.FromSeconds(0.3);
            TransitionOffTime = TimeSpan.FromSeconds(0.3);
        }

        public override void Activate()
        {
            _pixel = new Texture2D(ScreenManager.GraphicsDevice, 1, 1);
            _pixel.SetData(new[] { Color.White });
            _button = ScreenManager.Game.Content.Load<Texture2D>("Images/Menu/title_button");  // same rock button as the main menu
            _shopIcon = ScreenManager.Game.Content.Load<Texture2D>("Images/Menu/title_shop");  // same rock icons as the main menu
            _gearIcon = ScreenManager.Game.Content.Load<Texture2D>("Images/Menu/title_gear");
            _tablet = ScreenManager.Game.Content.Load<Texture2D>("Images/Menu/stat_tablet");
            // Dust Groove while you look over the run
            Music.Play(ScreenManager.Game.Content.Load<Song>("Audio/Music/dust_groove"), 3.5f);  // eases in slow, it's a calm one
        }

        // Gems count up from 0 with little ticks
        public override void Update(GameTime gameTime, bool otherScreenHasFocus, bool coveredByOtherScreen)
        {
            base.Update(gameTime, otherScreenHasFocus, coveredByOtherScreen);
            // Back from the shop (it stops the music on the way out), start the groove again
            if (!coveredByOtherScreen && !IsExiting) Music.Play(ScreenManager.Game.Content.Load<Song>("Audio/Music/dust_groove"), 3.5f);
            float dt = (float)gameTime.ElapsedGameTime.TotalSeconds;
            for (int k = 0; k < PopOrder.Length; k++)  // lil blip as each button springs up
            {
                float at = InputLock + k * PopStagger;
                if (_age < at && _age + dt >= at) Sfx.Play("menu_move", 0.4f, 0.1f * k);
            }
            _age += dt;
            if (!_testPick && Settings.TestStart != 0 && !CaveZones.Endless && _age >= InputLock + PopTime) { _testPick = true; ScreenManager.AddScreen(new SettingsScreen(cheats: true, openStart: true)); }  // pick the next section right here, then Play Again runs it
            int target = (int)(_gems * MathHelper.Clamp((_age - 0.5f) / 1.2f, 0, 1));
            if (target > _gemsShown && (_tickWait -= dt) <= 0)
            {
                _tickWait = 0.05f;
                Sfx.Play("gem", 0.15f, 0.05f);
            }
            _gemsShown = target;
        }

        public override void HandleInput(GameTime gameTime, InputState input)
        {
            if (_age < InputLock + PopTime) { _lastMouse = VirtualMouse.GetState(); return; }  // still mashing from the run, ignore it all
            int was = _selected;
            // Arrows or WASD move between the buttons
            int spot = Array.IndexOf(LeftToRight, _selected);
            if (input.IsNewKeyPress(Keys.Left) || input.IsNewKeyPress(Keys.A)) _selected = LeftToRight[Math.Max(spot - 1, 0)];
            if (input.IsNewKeyPress(Keys.Right) || input.IsNewKeyPress(Keys.D)) _selected = LeftToRight[Math.Min(spot + 1, LeftToRight.Length - 1)];
            bool choose = input.IsNewKeyPress(Keys.Enter) || input.IsNewKeyPress(Keys.Space) || input.IsNewButtonPress(Buttons.Start);

            // Hovering a button selects it, clicking it chooses it
            var mouse = VirtualMouse.GetState();
            for (int i = 0; i < Options.Length; i++)
            {
                if (OptionRectangle(i).Contains(mouse.Position))
                {
                    if (mouse.Position != _lastMouse.Position) _selected = i;
                    if (mouse.LeftButton == ButtonState.Pressed && _lastMouse.LeftButton == ButtonState.Released)
                    {
                        _selected = i;
                        choose = true;
                    }
                }
            }
            _lastMouse = mouse;
            if (_selected != was) Sfx.Play("menu_move", 0.4f, 0f);

            if (!choose) return;
            Sfx.Play("menu_pick", 0.5f, 0f);
            if (_selected == 1) { ScreenManager.AddScreen(new ShopScreen()); return; }  // spend those gems, Back comes right back here
            if (_selected == 3) { ScreenManager.AddScreen(new GearScreen()); return; }  // same, swap gear then come back

            // Both close this screen and the run under it (the title is still underneath)
            ExitScreen();
            _gameplay.ExitScreen();
            if (_selected == 0) { ScreenManager.AddScreen(TitleScreen.NewRun()); Iris.Start(); }  // same circle opening as starting from the title
        }

        // Clickable area of a button, both are centered on the screen
        private static Rectangle OptionRectangle(int i) => i switch
        {
            0 => new Rectangle(427 - 175, 284, 165, 48),  // Play Again, just under the gems line
            2 => new Rectangle(427 + 10, 284, 165, 48),   // Main Menu, next to it
            1 => new Rectangle(14, 422, 150, 44),         // Shop, bottom left corner
            _ => new Rectangle(690, 422, 150, 44),        // Gear, bottom right corner
        };

        public override void Draw(GameTime gameTime)
        {
            var spriteBatch = ScreenManager.SpriteBatch;
            var viewport = ScreenManager.GraphicsDevice.Viewport;

            spriteBatch.Begin();

            // Darken the game behind so the text stands out
            spriteBatch.Draw(_pixel, new Rectangle(0, 0, viewport.Width, viewport.Height), Color.Black * 0.6f * TransitionAlpha);

            if (_cleared) DrawCentered("Victory!", 70, Color.Gold, 1.6f, ScreenManager.BigFont);  // beat the golem
            else DrawCentered("You Died", 70, Color.Red, 1.6f, ScreenManager.BigFont);

            // This deaths pun, kept between the stats tablet and the right edge (splits onto two lines if it's long)
            var font = ScreenManager.Game.Content.Load<SpriteFont>("Fonts/PunFont");  // plain Arial, easy to read
            const float PunWidth = 854 - 2 * 226;
            if (font.MeasureString(_pun).X <= PunWidth) DrawCentered(_pun, 143, Color.White, 1f, font);
            else
            {
                int cut = _pun.LastIndexOf(' ', _pun.Length / 2 + 4);
                if (cut < 0) cut = _pun.IndexOf(' ');
                string a = cut > 0 ? _pun[..cut] : _pun, b = cut > 0 ? _pun[(cut + 1)..] : "";
                float scale = MathF.Min(1f, PunWidth / MathF.Max(font.MeasureString(a).X, font.MeasureString(b).X));
                DrawCentered(a, 133, Color.White, scale, font);
                DrawCentered(b, 152, Color.White, scale, font);
            }

            DrawCentered($"Score: {_score}", 180, Color.Yellow, 0.9f, ScreenManager.BigFont);
            if (_newBest) DrawCentered("NEW BEST!", 219, Color.Lerp(Color.Gold, Color.White, 0.5f + 0.5f * MathF.Sin(_age * 8)), 0.5f);
            else DrawCentered($"Best: {RunStats.Best}", 219, Color.Gold, 0.45f, ScreenManager.NumberFont);
            float pop = _gemsShown == _gems && _gems > 0 ? 1f + 0.25f * MathF.Exp(-8f * (_age - 1.7f)) * MathF.Cos((_age - 1.7f) * 25f) : 1f;  // bounces when it lands
            DrawCentered($"+{_gemsShown} gems", 243, Color.Cyan, 0.6f * MathF.Max(1f, pop), ScreenManager.NumberFont);

            // Run stats on a stone tablet down the left side, like a little leaderboard. Rows fade in one after another
            var panel = new Rectangle(16, 96, 196, 262);
            Hud.Frame(spriteBatch, _tablet, 26, panel, 22, Color.White * TransitionAlpha);
            var labelFont = ScreenManager.Game.Content.Load<SpriteFont>("Fonts/SettingsFont");  // Pixellari reads best small
            var head = ScreenManager.TitleFont;
            const string Head = "This Run";
            spriteBatch.DrawString(head, Head, new Vector2(panel.Center.X - head.MeasureString(Head).X * 0.25f + 1, panel.Y + 22 + 1), Color.Black * TransitionAlpha, 0f, Vector2.Zero, 0.5f, SpriteEffects.None, 0f);
            spriteBatch.DrawString(head, Head, new Vector2(panel.Center.X - head.MeasureString(Head).X * 0.25f, panel.Y + 22), Color.Yellow * TransitionAlpha, 0f, Vector2.Zero, 0.5f, SpriteEffects.None, 0f);
            spriteBatch.Draw(_pixel, new Rectangle(panel.X + 26, panel.Y + 50, panel.Width - 52, 1), Color.Cyan * 0.35f * TransitionAlpha);  // divider
            for (int i = 0; i < _stats.Length; i++)
            {
                float t = MathHelper.Clamp((_age - 0.3f - i * 0.12f) / 0.3f, 0, 1);
                if (t <= 0) continue;
                var (value, label, color) = _stats[i];
                float rowY = panel.Y + 60 + i * 30, slide = (1 - t) * -10;
                if (i % 2 == 0) spriteBatch.Draw(_pixel, new Rectangle(panel.X + 24, (int)rowY - 3, panel.Width - 48, 26), Color.White * 0.04f * t * TransitionAlpha);
                spriteBatch.DrawString(labelFont, label, new Vector2(panel.X + 30 + slide + 1, rowY + 3 + 1), Color.Black * t * TransitionAlpha, 0f, Vector2.Zero, 0.36f, SpriteEffects.None, 0f);
                spriteBatch.DrawString(labelFont, label, new Vector2(panel.X + 30 + slide, rowY + 3), Color.LightGray * t * TransitionAlpha, 0f, Vector2.Zero, 0.36f, SpriteEffects.None, 0f);
                var numbers = ScreenManager.NumberFont;
                float valueScale = 0.46f;
                var valueSize = numbers.MeasureString(value) * valueScale;
                var at = new Vector2(panel.Right - 30 - valueSize.X - slide, rowY + 1);
                spriteBatch.DrawString(numbers, value, at + new Vector2(1, 2), Color.Black * t * TransitionAlpha, 0f, Vector2.Zero, valueScale, SpriteEffects.None, 0f);
                spriteBatch.DrawString(numbers, value, at, color * t * TransitionAlpha, 0f, Vector2.Zero, valueScale, SpriteEffects.None, 0f);
            }

            // Same stone buttons as the title, the picked one lights up with yellow text
            for (int i = 0; i < Options.Length; i++)
            {
                var rect = OptionRectangle(i);
                var buttonFont = ScreenManager.TitleFont;
                float rise = Pop(i);
                if (rise <= 0) continue;
                if (rise < 1)
                {
                    // Springs up from below, overshoots and wobbles into place
                    float u = rise - 1, grow = 1 + 2.7f * u * u * u + 1.7f * u * u, spin = (1 - rise) * 0.35f * MathF.Sin(rise * 14f) * (i % 2 == 0 ? 1 : -1);
                    var c = rect.Center.ToVector2() + new Vector2(0, (1 - rise) * (1 - rise) * 60);
                    float a = MathF.Min(1, rise * 3) * TransitionAlpha;
                    spriteBatch.Draw(_button, c, null, new Color(170, 180, 200) * a, spin, new Vector2(_button.Width, _button.Height) / 2,
                        new Vector2(rect.Width / (float)_button.Width, rect.Height / (float)_button.Height) * grow, SpriteEffects.None, 0f);
                    float ts = MathF.Min(0.65f, (rect.Width - (Options[i] is "Shop" or "Gear" ? 66 : 28)) / buttonFont.MeasureString(Options[i]).X);
                    spriteBatch.DrawString(buttonFont, Options[i], c, Color.White * a, spin, buttonFont.MeasureString(Options[i]) / 2, ts * grow, SpriteEffects.None, 0f);
                    continue;
                }
                bool selected = i == _selected;
                bool hot = selected || rect.Contains(VirtualMouse.GetState().Position);
                MenuButton.Hover(rect, hot);  // grows and bounces like the main menu
                spriteBatch.Draw(_button, MenuButton.Squash(rect, selected), (hot ? Color.White : new Color(170, 180, 200)) * TransitionAlpha);
                float scale = MathF.Min(0.65f, (rect.Width - 28) / buttonFont.MeasureString(Options[i]).X);
                Vector2 size = buttonFont.MeasureString(Options[i]) * scale;
                // Shop and Gear get their rock icon on the left and the text nudged over to make room
                var icon = Options[i] == "Shop" ? _shopIcon : Options[i] == "Gear" ? _gearIcon : null;
                bool hasIcon = icon != null;
                if (hasIcon)
                {
                    scale = MathF.Min(scale, (rect.Width - 66) / buttonFont.MeasureString(Options[i]).X);
                    size = buttonFont.MeasureString(Options[i]) * scale;
                    ScreenManager.SpriteBatch.Draw(icon, MenuButton.Inside(new Rectangle(rect.X + 8, rect.Center.Y - icon.Height / 2, icon.Width, icon.Height)), Color.White * TransitionAlpha);
                }
                var position = new Vector2(rect.Center.X - size.X / 2 + (hasIcon ? 20 : 0), rect.Center.Y - size.Y / 2);
                spriteBatch.DrawString(buttonFont, Options[i], MenuButton.TextPos(position) + new Vector2(2), Color.Black * TransitionAlpha, 0f, Vector2.Zero, MenuButton.TextScale(position, scale), SpriteEffects.None, 0f);
                spriteBatch.DrawString(buttonFont, Options[i], MenuButton.TextPos(position), (selected ? Color.Yellow : Color.White) * TransitionAlpha, 0f, Vector2.Zero, MenuButton.TextScale(position, scale), SpriteEffects.None, 0f);
            }

            spriteBatch.End();
        }

        // Draws text centered left to right on the screen (with a shadow so it stands out)
        private void DrawCentered(string text, float y, Color color, float scale, SpriteFont font = null)
        {
            font ??= ScreenManager.MenuFont;
            var viewport = ScreenManager.GraphicsDevice.Viewport;

            Vector2 size = font.MeasureString(text) * scale;
            Vector2 position = new Vector2((viewport.Width - size.X) / 2, y);
            ScreenManager.SpriteBatch.DrawString(font, text, MenuButton.TextPos(position) + new Vector2(3), Color.Black * TransitionAlpha, 0f, Vector2.Zero, MenuButton.TextScale(position, scale), SpriteEffects.None, 0f);
            ScreenManager.SpriteBatch.DrawString(font, text, MenuButton.TextPos(position), color * TransitionAlpha, 0f, Vector2.Zero, MenuButton.TextScale(position, scale), SpriteEffects.None, 0f);
        }
    }
}
