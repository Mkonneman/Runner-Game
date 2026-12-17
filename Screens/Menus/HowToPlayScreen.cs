using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using Runner_Game.StateManagement;

namespace Runner_Game.Screens
{
    /// <summary>
    /// How to play, one full screen styled like settings: every topic listed on the left, the picked one's picture and text on the right
    /// </summary>
    public class HowToPlayScreen : GameScreen
    {
        private Texture2D _pixel;
        private Texture2D _button;
        private SpriteFont _arial;  // plain Arial for the slide text, easier to read than the pixel font
        private MouseState _lastMouse;

        // Pictures pulled straight from the game art
        private Texture2D _player, _wallStone, _rock, _spike, _dashIcon, _smashIcon, _golem, _golemRage, _boulder, _glow, _icicle, _vines, _mushroom, _bat, _skull, _plantHead, _arrows;
        private static readonly Rectangle SpikeSource = new Rectangle(27, 0, 74, 80); // same crop as the game uses

        // Each slide: title, a one line summary under it, then the text
        // [words] are gold, {Jump} / {Smash} / {Dash} / {Left} / {Right} / {Pause} turn into that button's icon (keyboard or controller), "" is a small gap
        private static readonly (string Title, string Tag, string[] Lines)[] Slides =
        {
            ("Controls", "Run, jump, smash. Don't stop.", new[] { "{Left} {Right}  move", "{Jump}  jump", "{Smash}  smash what's in front", "{Dash}  use your ability", "", "{Pause}  pause" }),
            ("Walls", "One touch and the run is over", new[] { "A red [!] flashes on the right", "just before a wall slides in", "", "Touching one [kills] you", "", "{Smash} it to rubble", "before you reach it" }),
            ("Falling Rocks", "Look up!", new[] { "Rocks drop from the ceiling", "and [hurt] if they land on you", "", "Get under one and {Smash}", "it for bonus points" }),
            ("Spikes", "Watch your feet", new[] { "Crystal spikes slide along", "the floor and [hurt a lot]", "", "{Jump} over them, or smash", "them if you're quick" }),
            ("Combos", "Keep breaking, keep scoring", new[] { "Smash things back to back", "", "Every [4] breaks adds [x0.5]", "to your points, up to [x3]", "", "Getting hit or going [6s]", "without a break resets it" }),
            ("The Caves", "Pick where to go on the Map", new[] { "[Blue], [ember], [moss],", "then [the Void]", "", "Each cave ends in a [boss],", "beat it to open the next", "", "Checkpoints you reach can", "be picked on the map too" }),
            ("Cave Tricks", "Every cave has its own", new[] { "[Blue]: icicles drop when", "you run under them", "", "[Orange]: crystals hang from", "the roof, don't jump into them", "", "[Green]: vines grab you,", "mushrooms launch you" }),
            ("Vine Swing", "Some pits are too wide to jump", new[] { "Jump toward the vine and", "press {Jump} again near", "the end to grab it", "", "He lets go on the far side,", "or press {Jump} to jump off early" }),
            ("The Hallway", "No weapons in the hallway", new[] { "Boulders roll down the", "narrow stone hallway", "", "Hold {Smash} to crouch", "in the dips and let", "them roll over you" }),
            ("The Bosses", "Every cave ends in one", new[] { "[Bat], [Dragon], [Plant]", "and the [Stone Golem]", "", "They all [attack] you, watch", "for their [red warnings]", "", "Each one has [two phases]" }),
            ("Weak Spots", "Hit them when the arrows show", new[] { "Hits only really count when", "the [blue arrows] are on them", "", "Dodge until they [tire out],", "then {Smash} away" }),
            ("Second Phase", "Two health bars", new[] { "Empty the first bar and", "it [roars], healing to full", "", "Then it gets [faster]", "and throws [new attacks]", "at you" }),
            ("Stone Golem", "The boss of the Void", new[] { "{Smash} him, but don't", "run into him", "", "Break his [fists] and the", "[walls] he summons, jump", "his [eye laser]", "", "Curled up or glowing [blue]", "means hits bounce off" }),
            ("The Shop", "Spend your gems", new[] { "Every [10 points] = [1 gem]", "", "Upgrade weapons, abilities,", "pets, augments and health", "", "Upgrades climb the rarity", "colors, [red] is legendary" }),
            ("Gear & Skins", "Dress for the run", new[] { "Equip a weapon, ability,", "armor and skin in [Gear]", "", "Drag an item onto a slot", "to wear it", "", "Every skin has its", "own sparkles" }),
        };
        private static readonly (string Name, int Count)[] Groups = { ("Basics", 5), ("Caves", 4), ("Bosses", 4), ("Shop & Gear", 2) };  // the slides above in order
        private int _slide;
        private float _time;  // drives the little animations on the pictures

        private static readonly Rectangle Panel = new Rectangle(8, 4, 838, 472);  // same crystal frame as settings
        private static readonly Rectangle BackButton = new Rectangle(492, 400, 120, 40);
        private static readonly Rectangle PictureBox = new Rectangle(296, 118, 230, 262);
        private static readonly string[] ClimbIcons = { "hammer", "spring_boots", "bubble_shield", "quake_hammer", "rocket_launcher" };  // the shop slide: one real item per rarity color
        private Texture2D[] _climb;
        private Gem3D _gem3D;  // shop slide's floating gems
        private const int ListX = 40, ListW = 226, ListY = 70, HeaderH = 24, RowH = 19;
        private const int TextX = 544, LineH = 30, GapH = 12;
        private SpriteFont _listFont;

        // A topic's row in the list (each group gets a gold header above its rows)
        private static Rectangle RowRectangle(int slide)
        {
            int y = ListY, first = 0;
            foreach (var (_, count) in Groups)
            {
                y += HeaderH;
                if (slide < first + count) return new Rectangle(ListX, y + (slide - first) * RowH, ListW, RowH);
                y += count * RowH; first += count;
            }
            return Rectangle.Empty;
        }

        public HowToPlayScreen(int slide = 0)
        {
            _slide = slide;  // topic it opens on (the smoke test opens others)
            // Popup underneath, it just covers the title
            IsPopup = true;
            TransitionOnTime = TimeSpan.FromSeconds(0.2);
            TransitionOffTime = TimeSpan.FromSeconds(0.2);
        }

        public override void Activate()
        {
            _pixel = new Texture2D(ScreenManager.GraphicsDevice, 1, 1);
            _pixel.SetData(new[] { Color.White });
            var content = ScreenManager.Game.Content;
            _button = content.Load<Texture2D>("Images/Menu/button");  // same stone button as the title
            _arial = content.Load<SpriteFont>("Fonts/PunFont");
            _listFont = content.Load<SpriteFont>("Fonts/SettingsFont");  // same font as the settings rows

            _player = content.Load<Texture2D>(Shop.SkinFolder(Shop.Equipped(Slot.Skin)) + "/run");  // whatever skin you're wearing
            _golem = content.Load<Texture2D>("Images/Boss/golem_dark");
            _golemRage = content.Load<Texture2D>("Images/Boss/golem_rage_dark");
            _boulder = content.Load<Texture2D>("Images/Arena/boulder");
            _wallStone = content.Load<Texture2D>("Images/Gameplay/wall_stone");
            _rock = content.Load<Texture2D>("Images/Gameplay/spike_rock");
            _spike = content.Load<Texture2D>("Images/Gameplay/stalactite");
            _climb = Array.ConvertAll(ClimbIcons, n => content.Load<Texture2D>("Images/Items/" + n));
            _gem3D = new Gem3D(ScreenManager.GraphicsDevice);
            _glow = content.Load<Texture2D>("Images/Particles/particle");
            _dashIcon = content.Load<Texture2D>("Images/HUD/CooldownShiftButton");
            _smashIcon = content.Load<Texture2D>("Images/HUD/SmashCooldownButton");
            _icicle = content.Load<Texture2D>("Images/Gameplay/icicle");
            _vines = content.Load<Texture2D>("Images/Gameplay/vines");
            _mushroom = content.Load<Texture2D>("Images/Gameplay/mushroom");
            _bat = content.Load<Texture2D>("Images/Boss/bat_sprite");
            _skull = content.Load<Texture2D>("Images/Boss/dragon_bone");
            _plantHead = content.Load<Texture2D>("Images/Boss/plant_head");
            _arrows = content.Load<Texture2D>("Images/Fx/weak_arrows");

            // So the click that opened it doesn't also press something
            _lastMouse = VirtualMouse.GetState();
        }

        public override void Update(GameTime gameTime, bool otherScreenHasFocus, bool coveredByOtherScreen)
        {
            base.Update(gameTime, otherScreenHasFocus, coveredByOtherScreen);
            _time += (float)gameTime.ElapsedGameTime.TotalSeconds;
        }

        public override void HandleInput(GameTime gameTime, InputState input)
        {
            var mouse = VirtualMouse.GetState();
            bool click = mouse.LeftButton == ButtonState.Pressed && _lastMouse.LeftButton == ButtonState.Released;

            // Up / Down (or Left / Right) picks a topic, hovering one picks it too, Enter / Esc / Back closes
            int was = _slide;
            if (input.IsNewKeyPress(Keys.Up) || input.IsNewKeyPress(Keys.W) || input.IsNewKeyPress(Keys.Left) || input.IsNewKeyPress(Keys.A)) _slide = Math.Max(0, _slide - 1);
            if (input.IsNewKeyPress(Keys.Down) || input.IsNewKeyPress(Keys.S) || input.IsNewKeyPress(Keys.Right) || input.IsNewKeyPress(Keys.D)) _slide = Math.Min(Slides.Length - 1, _slide + 1);
            for (int i = 0; i < Slides.Length; i++)
                if (mouse.Position != _lastMouse.Position && RowRectangle(i).Contains(mouse.Position)) _slide = i;
            _lastMouse = mouse;
            if (_slide != was) Sfx.UiMove();
            bool back = input.IsNewKeyPress(Keys.Escape) || input.IsNewButtonPress(Buttons.Back) || input.IsNewKeyPress(Keys.Enter) || (click && BackButton.Contains(mouse.Position));
            if (back) { Sfx.UiBack(); ExitScreen(); }
        }

        public override void Draw(GameTime gameTime)
        {
            var spriteBatch = ScreenManager.SpriteBatch;
            var viewport = ScreenManager.GraphicsDevice.Viewport;
            var mouse = VirtualMouse.GetState().Position;
            var (title, tag, lines) = Slides[_slide];

            // PointClamp so the pixel art pictures stay sharp
            spriteBatch.Begin(samplerState: SamplerState.PointClamp);

            // Dark over the title, then the crystal frame and the big title, same as settings
            spriteBatch.Draw(_pixel, new Rectangle(0, 0, viewport.Width, viewport.Height), Color.Black * 0.75f * TransitionAlpha);
            Hud.Frame(spriteBatch, Panel, 20, Color.White * TransitionAlpha);
            DrawText("How to Play", new Vector2(427 - ScreenManager.TitleFont.MeasureString("How to Play").X * 0.35f, 20), Color.Yellow, 0.7f, ScreenManager.TitleFont);

            // Topic list: gold group headers with a line, rows like the settings rows (green behind the picked one)
            int first = 0;
            foreach (var (name, count) in Groups)
            {
                var top = RowRectangle(first);
                DrawText(name, new Vector2(ListX + 4, top.Y - HeaderH + 3), Color.Gold, 0.44f, _listFont);
                spriteBatch.Draw(_pixel, new Rectangle(ListX, top.Y - 3, ListW, 2), Color.Gold * 0.5f * TransitionAlpha);
                first += count;
            }
            for (int i = 0; i < Slides.Length; i++)
            {
                var row = RowRectangle(i);
                if (i == _slide) spriteBatch.Draw(_pixel, row, new Color(30, 90, 60) * 0.85f * TransitionAlpha);
                DrawText(Slides[i].Title, new Vector2(row.X + 10, row.Y + 3), i == _slide ? Color.Yellow : Color.White, 0.38f, _listFont);
            }
            spriteBatch.Draw(_pixel, new Rectangle(282, 70, 2, 370), Color.Gold * 0.3f * TransitionAlpha);  // splits the list from the topic

            // The picked topic: its name, the one liner, a thin line
            const float Mid = 555;  // middle of the right side
            DrawText(title, new Vector2(Mid - ScreenManager.MenuFont.MeasureString(title).X * 0.3f, 62), Color.Yellow, 0.6f);
            float tagW = _arial.MeasureString(tag).X;
            DrawText(tag, new Vector2(Mid - tagW / 2, 88), new Color(150, 220, 255), 1f, _arial);
            spriteBatch.Draw(_pixel, new Rectangle(300, 112, 510, 1), Color.Cyan * 0.35f * TransitionAlpha);

            // Picture on a crystal card on the left, text centered up and down next to it
            // Plain dark square with a thin line around it
            spriteBatch.Draw(_pixel, PictureBox, new Color(12, 22, 44) * TransitionAlpha);
            var edge = Color.Cyan * 0.5f * TransitionAlpha;
            spriteBatch.Draw(_pixel, new Rectangle(PictureBox.X, PictureBox.Y, PictureBox.Width, 2), edge);
            spriteBatch.Draw(_pixel, new Rectangle(PictureBox.X, PictureBox.Bottom - 2, PictureBox.Width, 2), edge);
            spriteBatch.Draw(_pixel, new Rectangle(PictureBox.X, PictureBox.Y, 2, PictureBox.Height), edge);
            spriteBatch.Draw(_pixel, new Rectangle(PictureBox.Right - 2, PictureBox.Y, 2, PictureBox.Height), edge);
            DrawPicture(spriteBatch);
            int height = 0;
            foreach (var line in lines) height += line == "" ? GapH : LineH;
            float y = PictureBox.Center.Y - height / 2f;
            foreach (var line in lines)
            {
                if (line == "") { y += GapH; continue; }
                DrawRich(line, TextX, y, Panel.Right - 36 - TextX);
                y += LineH;
            }

            DrawButton(BackButton, "Back", true, mouse);

            spriteBatch.End();
        }

        // The picture for the current slide, inside PictureBox
        private void DrawPicture(SpriteBatch spriteBatch)
        {
            var fade = Color.White * TransitionAlpha;
            var center = new Vector2(PictureBox.Center.X, PictureBox.Center.Y);
            switch (Slides[_slide].Title)
            {
                case "Controls":
                    // Him running in place (same animation as the game) with the ability icons under him
                    int frame = (int)(_time / 0.08f) % 8;
                    spriteBatch.Draw(_player, center + new Vector2(0, 10), new Rectangle(frame * 56, 0, 56, 37), new Color(185, 205, 255) * TransitionAlpha, 0f, new Vector2(28, 37), 3.5f, SpriteEffects.None, 0f);
                    spriteBatch.Draw(_dashIcon, new Rectangle((int)center.X - 60, (int)center.Y + 40, 48, 48), fade);
                    spriteBatch.Draw(_smashIcon, new Rectangle((int)center.X + 12, (int)center.Y + 40, 48, 48), fade);
                    break;
                case "Walls":
                    // The stone wall with a blinking red ! like the warning in game
                    spriteBatch.Draw(_wallStone, new Rectangle((int)center.X - 27, PictureBox.Y + 34, 54, 206), new Rectangle(0, 0, 72, 330), fade);
                    if ((int)(_time * 4) % 2 == 0) DrawText("!", new Vector2(center.X - 8, PictureBox.Y + 4), Color.Red, 1.2f);
                    break;
                case "Falling Rocks":
                    // A rock bobbing down like it's falling
                    float drop = (_time * 60) % 60 - 30;
                    spriteBatch.Draw(_rock, center + new Vector2(0, drop), null, fade, 0f, new Vector2(64), 1.4f, SpriteEffects.None, 0f);
                    break;
                case "Spikes":
                    // The crystal spike, tinted blue like in the cave
                    spriteBatch.Draw(_spike, new Vector2(center.X, PictureBox.Bottom - 40), SpikeSource, new Color(150, 200, 255) * TransitionAlpha, 0f, new Vector2(SpikeSource.Width / 2f, SpikeSource.Height), 2.5f, SpriteEffects.None, 0f);
                    break;
                case "The Caves":
                    DrawCheckpoint(spriteBatch);
                    break;
                case "Cave Tricks":
                    // Icicle hanging and wobbling, the vine clump, a mushroom squashing
                    float wob = MathF.Sin(_time * 30) * ((int)(_time * 1.5f) % 2 == 0 ? 1.5f : 0);
                    spriteBatch.Draw(_icicle, new Vector2(PictureBox.X + 58 + wob, PictureBox.Y + 22), null, fade, 0f, new Vector2(_icicle.Width / 2f, 0), 0.9f, SpriteEffects.None, 0f);
                    spriteBatch.Draw(_vines, new Vector2(PictureBox.Right - 70, PictureBox.Y + 14), null, fade, 0f, new Vector2(_vines.Width / 2f, 0), 0.7f, SpriteEffects.None, 0f);
                    float sq = MathF.Max(0, MathF.Sin(_time * 4)) * 0.2f;
                    spriteBatch.Draw(_mushroom, new Vector2(center.X, PictureBox.Bottom - 26), null, fade, 0f, new Vector2(_mushroom.Width / 2f, _mushroom.Height), new Vector2(1.1f + sq * 0.6f, 1.1f - sq), SpriteEffects.None, 0f);
                    break;
                case "Vine Swing":
                    // The swing vine going back and forth with him hanging off the end
                    // Clump hangs inside the box, he hangs by the top of his head off the rope tip (like in the cave)
                    var anchor = new Vector2(center.X, PictureBox.Y + 58);
                    float swing = MathF.Sin(_time * 2.2f) * 0.6f;
                    var tip = anchor + new Vector2(MathF.Sin(swing), MathF.Cos(swing)) * 110;
                    Line(spriteBatch, anchor, tip, 7, new Color(10, 30, 12));
                    Line(spriteBatch, anchor, tip, 4, new Color(70, 190, 60));
                    spriteBatch.Draw(_player, tip, new Rectangle(0, 0, 56, 37), new Color(185, 205, 255) * TransitionAlpha, -swing * 0.5f, new Vector2(30, 7), 2.3f, SpriteEffects.None, 0f);  // (30, 7) = top of his head in the frame
                    spriteBatch.Draw(_vines, new Vector2(anchor.X, PictureBox.Y + 6), null, fade, 0f, new Vector2(_vines.Width / 2f, 0), 0.6f, SpriteEffects.None, 0f);
                    break;
                case "Combos":
                    // The combo meter climbing x1.5 to x3 over and over, same pips and colors as the HUD
                    int step = (int)(_time / 1.2f) % 4;
                    float m = 1.5f + 0.5f * step, t = _time % 1.2f;
                    var color = m >= 3 ? Color.OrangeRed : m >= 2.5f ? Color.OrangeRed : m >= 2 ? Color.Orange : Color.Gold;
                    string combo = $"x{m:0.0}";
                    var big = ScreenManager.BigFont;
                    float scale = 1.3f * (1f + 0.4f * MathF.Exp(-8f * t) * MathF.Cos(t * 25f));  // same springy pop as the HUD
                    var size = big.MeasureString(combo) * scale;
                    spriteBatch.Draw(_glow, center - new Vector2(0, 20), null, color * 0.35f * TransitionAlpha, 0f, new Vector2(_glow.Width / 2f, _glow.Height / 2f), 160f / _glow.Width, SpriteEffects.None, 0f);
                    spriteBatch.DrawString(big, combo, center - new Vector2(size.X / 2, size.Y / 2 + 20) + new Vector2(3), Color.Black * TransitionAlpha, 0f, Vector2.Zero, scale, SpriteEffects.None, 0f);
                    spriteBatch.DrawString(big, combo, center - new Vector2(size.X / 2, size.Y / 2 + 20), color * TransitionAlpha, 0f, Vector2.Zero, scale, SpriteEffects.None, 0f);
                    int lit = (int)(t / 0.3f) + 1;
                    for (int i = 0; i < 4; i++)
                        Hud.Pill(spriteBatch, new Rectangle((int)center.X - 76 + i * 40, (int)center.Y + 40, 32, 8), (i < lit ? color : Color.Gray * 0.4f) * TransitionAlpha);
                    break;
                case "The Hallway":
                    // A boulder rolling past
                    float roll = (_time * 60) % 150 - 75;  // stays inside the frame
                    spriteBatch.Draw(_boulder, center + new Vector2(-roll, 60), null, fade, -roll / 30f, new Vector2(_boulder.Width / 2f, _boulder.Height / 2f), 70f / _boulder.Width, SpriteEffects.None, 0f);
                    break;
                case "The Bosses":  // all four idling in a 2x2 grid, names under them
                    for (int k = 0; k < 4; k++)
                    {
                        var at = new Vector2(PictureBox.X + 57 + k % 2 * 116, PictureBox.Y + 62 + k / 2 * 126);
                        DrawBoss(spriteBatch, k, at, 1f);
                        string name = BossNames[k];
                        DrawText(name, new Vector2(at.X - _arial.MeasureString(name).X * 0.4f, at.Y + 42), Color.Gold, 0.8f, _arial);
                    }
                    break;
                case "Weak Spots":  // the three that tire out, in turn, worn out with the blue arrows pulsing around them like in the fight
                {
                    DrawBoss(spriteBatch, (int)(_time / 2f) % 3, center, 1.6f, tired: true);
                    float r = 62 + 3 * MathF.Sin(_time * 6);
                    for (int k = 0; k < 4; k++)
                        spriteBatch.Draw(_arrows, center + new Vector2(k % 2 == 0 ? -r : r, k < 2 ? -r : r), new Rectangle(k * 11, 0, 11, 11), fade, 0f, new Vector2(5.5f), 3f, SpriteEffects.None, 0f);
                    break;
                }
                case "Second Phase":  // each boss in turn raging: a red glow behind it (the golem's is purple)
                {
                    int k = (int)(_time / 2f) % 4;
                    spriteBatch.Draw(_glow, center, null, (k == 3 ? new Color(150, 80, 255) : Color.Red) * (0.35f + 0.12f * MathF.Sin(_time * 6)) * TransitionAlpha, 0f, new Vector2(_glow.Width / 2f, _glow.Height / 2f), 220f / _glow.Width, SpriteEffects.None, 0f);
                    DrawBoss(spriteBatch, k, center, 1.6f, rage: true);
                    break;
                }
                case "Stone Golem":  // idling, then curled up glowing blue (hits bounce off), every other 2s
                {
                    bool shield = (int)(_time / 2f) % 2 == 1;
                    int g = shield ? 3 + (int)(_time / 0.12f) % 3 : (int)(_time / 0.15f) % 4;
                    spriteBatch.Draw(_golem, new Vector2(center.X, PictureBox.Bottom - 30), new Rectangle(g * 100, (shield ? 1 : 0) * 100, 100, 100), fade, 0f, new Vector2(50, 70), 2.3f, SpriteEffects.FlipHorizontally, 0f);
                    break;
                }
                case "The Shop":
                {
                    // Real shop items climbing the rarity colors, a gray hammer zigzagging up to a red legendary, gems floating in the gaps
                    Vector2 Step(int k) => center + (k == 4 ? new Vector2(0, -88) : new Vector2(k % 2 == 0 ? -55 : 55, 95 - k * 45));
                    for (int k = 0; k < 4; k++)  // faint path up between them
                    {
                        Vector2 from = Step(k), d = Step(k + 1) - from;
                        spriteBatch.Draw(_pixel, from, null, Color.White * 0.12f * TransitionAlpha, MathF.Atan2(d.Y, d.X), new Vector2(0, 0.5f), new Vector2(d.Length(), 2), SpriteEffects.None, 0f);
                    }
                    for (int k = 0; k < _climb.Length; k++)
                    {
                        var at = Step(k) + new Vector2(0, MathF.Sin(_time * 2.5f + k) * 4);
                        var box = new Rectangle((int)at.X - 24, (int)at.Y - 24, 48, 48);
                        Rarity.DrawGlow(spriteBatch, box, Rarity.Colors[k], TransitionAlpha);
                        if (k == 4) Rarity.DrawSparks(spriteBatch, box, Rarity.Colors[k], TransitionAlpha);  // legendary twinkles
                        spriteBatch.Draw(_climb[k], box, fade);
                    }
                    spriteBatch.End();  // 3D gems go between batches
                    foreach (var (gx, gy, seed) in new[] { (55f, 95f, 0f), (-55f, -40f, 2f) })
                        _gem3D.Draw(center + new Vector2(gx, gy + MathF.Sin(_time * 2f + seed) * 6), 12, _time * 2f + seed, Matrix.Identity, TransitionAlpha);
                    spriteBatch.Begin(samplerState: SamplerState.PointClamp);
                    break;
                }
                case "Gear & Skins":
                    // Him in your skin, with a few sparkles circling
                    int f9 = (int)(_time / 0.08f) % 8;
                    spriteBatch.Draw(_player, center + new Vector2(0, 30), new Rectangle(f9 * 56, 0, 56, 37), fade, 0f, new Vector2(28, 37), 3.5f, SpriteEffects.None, 0f);
                    for (int k = 0; k < 6; k++)
                    {
                        float a = _time * 2 + k;
                        spriteBatch.Draw(_pixel, new Rectangle((int)(center.X + MathF.Cos(a) * 80), (int)(center.Y - 20 + MathF.Sin(a * 1.3f) * 60), 4, 4), new Color(255, 230, 120) * TransitionAlpha);
                    }
                    break;
            }
        }

        // One boss centered on a spot: 0 bat, 1 dragon, 2 plant, 3 golem. size 1 = the grid, tired = worn out pose, rage = phase two
        private static readonly string[] BossNames = { "Bat", "Dragon", "Plant", "Golem" };
        private void DrawBoss(SpriteBatch spriteBatch, int k, Vector2 at, float size, bool tired = false, bool rage = false)
        {
            var tint = (rage && k < 2 ? Color.Lerp(Color.White, Color.Red, 0.3f + 0.1f * MathF.Sin(_time * 8)) : Color.White) * TransitionAlpha;  // reds up like in the fight (the plant has raging frames)
            switch (k)
            {
                case 0: spriteBatch.Draw(_bat, at, new Rectangle((tired ? 3 : (int)(_time * 10) % 5) * 16, 0, 16, 24), tint, 0f, new Vector2(8, 7), 5f * size, SpriteEffects.None, 0f); break;
                case 1: spriteBatch.Draw(_skull, at, new Rectangle(0, 0, 17, 16), tint, tired ? 0.35f : 0f, new Vector2(8.5f, 8), 3.5f * size, SpriteEffects.None, 0f); break;
                case 2:
                    int f = tired ? 14 + (int)(_time * 4) % 2 : rage ? 16 + (int)(_time * 8) % 3 : (int)(_time * 6) % 4;
                    spriteBatch.Draw(_plantHead, at, new Rectangle(f * 60, 0, 60, 60), tint, 0f, new Vector2(33, 29), 1.3f * size, SpriteEffects.None, 0f);
                    break;
                default: spriteBatch.Draw(rage ? _golemRage : _golem, at, new Rectangle((int)(_time / 0.15f) % 4 * 100, 0, 100, 100), tint, 0f, new Vector2(49, 47), 1.3f * size, SpriteEffects.FlipHorizontally, 0f); break;
            }
        }

        // A checkpoint flag getting reached: grey flag low on the pole, he runs past, it shoots up and turns gold with sparkles. Loops every 3s
        private void DrawCheckpoint(SpriteBatch spriteBatch)
        {
            float t = _time % 3f, rise = MathHelper.Clamp((t - 0.9f) / 0.4f, 0, 1);
            rise = 1 - (1 - rise) * (1 - rise);  // eases to the top
            var foot = new Vector2(PictureBox.Center.X + 20, PictureBox.Bottom - 24);
            spriteBatch.Draw(_pixel, new Rectangle(PictureBox.X + 12, (int)foot.Y, PictureBox.Width - 24, 3), new Color(60, 80, 120) * TransitionAlpha);  // ground
            spriteBatch.Draw(_pixel, new Rectangle((int)foot.X - 3, (int)foot.Y - 190, 6, 190), new Color(60, 60, 72) * TransitionAlpha);  // pole
            spriteBatch.Draw(_pixel, new Rectangle((int)foot.X - 6, (int)foot.Y - 196, 12, 8), new Color(150, 150, 165) * TransitionAlpha);  // cap
            var cloth = Color.Lerp(new Color(110, 110, 120), Color.Gold, rise);
            float top = foot.Y - 70 - rise * 116;
            for (int col = 0; col < 56; col += 4)  // waves harder once it's up
            {
                float wave = MathF.Sin(_time * 8 - col * 0.15f) * (1 + 3 * rise) * col / 56;
                spriteBatch.Draw(_pixel, new Rectangle((int)foot.X + 3 + col, (int)(top + wave), 4, 34), Color.Lerp(cloth, Color.Black, 0.15f + 0.12f * MathF.Sin(_time * 8 - col * 0.15f)) * TransitionAlpha);
            }
            if (rise >= 1)  // sparkles fly off and the banner pops
            {
                float after = t - 1.3f;
                for (int k = 0; k < 10; k++)
                {
                    float a = k * MathHelper.TwoPi / 10, d = 20 + after * 70;
                    var p = new Vector2(foot.X + 30, top + 17) + new Vector2(MathF.Cos(a), MathF.Sin(a)) * d;
                    spriteBatch.Draw(_pixel, new Rectangle((int)p.X - 2, (int)p.Y - 2, 4, 4), new Color(255, 230, 120) * MathF.Max(0, 1 - after / 1.2f) * TransitionAlpha);
                }
                float pop = MathF.Min(1, after * 5);
                var font = ScreenManager.MenuFont;
                float s = 0.5f * (0.6f + 0.4f * pop);
                DrawText("Checkpoint!", new Vector2(PictureBox.Center.X - font.MeasureString("Checkpoint!").X * s / 2, PictureBox.Y + 10), Color.Gold * pop, s);
            }
            // him running past the pole
            float run = MathHelper.Clamp(t / 1.4f, 0, 1);
            int frame = (int)(_time / 0.08f) % 8;
            spriteBatch.Draw(_player, new Vector2(MathHelper.Lerp(PictureBox.X + 30, PictureBox.Right - 30, run), foot.Y), new Rectangle(frame * 56, 0, 56, 37), new Color(185, 205, 255) * MathF.Min(1, (1 - run) * 5) * TransitionAlpha, 0f, new Vector2(28, 34), 2f, SpriteEffects.None, 0f);
        }

        private void Line(SpriteBatch spriteBatch, Vector2 from, Vector2 to, float thick, Color color)
        {
            var d = to - from;
            spriteBatch.Draw(_pixel, from, null, color * TransitionAlpha, MathF.Atan2(d.Y, d.X), new Vector2(0, 0.5f), new Vector2(d.Length(), thick), SpriteEffects.None, 0f);
        }

        // One line of slide text: [gold words] and {Action} button icons inline, shrinks if it's too wide
        private void DrawRich(string line, float x, float y, float maxWidth)
        {
            var font = _arial;
            const float KeyH = 20, Pad = 5;
            var parts = System.Text.RegularExpressions.Regex.Split(line, @"(\[[^\]]+\]|\{[^}]+\})");
            float Width(string p, float s) => p.StartsWith('{') ? Hud.KeyWidth(font, KeyFor(p), KeyH) + Pad * 2 : font.MeasureString(p.Trim('[', ']')).X * s;
            float scale = 1f, total = 0;  // 1:1 so Arial stays crisp under PointClamp
            foreach (var p in parts) total += Width(p, scale);
            if (total > maxWidth) scale *= maxWidth / total;
            float mid = font.MeasureString("A").Y * scale / 2;
            foreach (var p in parts)
            {
                if (p == "") continue;
                if (p.StartsWith('{')) Hud.Key(ScreenManager.SpriteBatch, font, KeyFor(p), new Vector2(x + Width(p, scale) / 2, y + mid), TransitionAlpha, KeyH);
                else DrawText(p.Trim('[', ']'), new Vector2(x, y), p.StartsWith('[') ? Color.Gold : Color.White, scale, font);
                x += Width(p, scale);
            }
        }

        // {Jump} -> whatever Jump is bound to right now
        private static string KeyFor(string part) => part.Trim('{', '}') switch
        {
            "Pause" => Controls.UsingPad ? "Start" : "Esc",
            var name => Controls.Label(Enum.Parse<PlayerAction>(name)),
        };

        // A box button, dim when it can't be used
        private void DrawButton(Rectangle button, string label, bool enabled, Point mouse)
        {
            var font = ScreenManager.MenuFont;
            bool hover = enabled && button.Contains(mouse);
            MenuButton.Draw(ScreenManager.SpriteBatch, _button, button, MenuButton.Tint(hover) * (enabled ? 1f : 0.4f) * TransitionAlpha);
            Vector2 size = font.MeasureString(label) * 0.6f;
            DrawText(label, new Vector2(button.Center.X - size.X / 2, button.Center.Y - size.Y / 2), (hover ? Color.Yellow : Color.White) * (enabled ? 1f : 0.4f), 0.6f);
        }

        // Text with a shadow
        private void DrawText(string text, Vector2 position, Color color, float scale, SpriteFont font = null)
        {
            font ??= ScreenManager.MenuFont;
            ScreenManager.SpriteBatch.DrawString(font, text, MenuButton.TextPos(position) + new Vector2(2), Color.Black * TransitionAlpha, 0f, Vector2.Zero, MenuButton.TextScale(position, scale), SpriteEffects.None, 0f);
            ScreenManager.SpriteBatch.DrawString(font, text, MenuButton.TextPos(position), color * TransitionAlpha, 0f, Vector2.Zero, MenuButton.TextScale(position, scale), SpriteEffects.None, 0f);
        }
    }
}
