using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Audio;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using Runner_Game.StateManagement;

namespace Runner_Game.Screens
{
    /// <summary>
    /// Settings, its own full screen in the crystal frame (music, sound effects, gameplay), also the Cheats menu
    /// </summary>
    public class SettingsScreen : GameScreen
    {
        private Texture2D _pixel;
        private Texture2D _button;
        private SoundEffect _testSound;   // plays when the sound effect volume changes so you can hear it

        // Settings: sound, gameplay, and the Cheats button over the third column. Rows are numbered straight through, then Controls / Reset side by side and Back under them
        // Cheats is the same screen as its own menu: the testing rows in 3 columns, Back / Play logo under them. Turning one on stops achievements till a data reset
        private static readonly string[] Labels = { "Music", "Sound effects", "UI sounds", "Screen shake", "Rumble", "Hit stop", "Smash ring", "Skin effects", "Infinite money", "Start at", "Hitboxes", "Equip popup", "Invincible", "Only spawn", "Xbox buttons", "Start at end", "Difficulty", "Reduce flashing" };
        private static readonly string[] ColumnNames = { "Sound", "Gameplay", "Cheats" }, CheatNames = { "Run", "Player", "Debug" };
        private static readonly int[][] SettingsColumns = { new[] { 0, 1, 2 }, new[] { 16, 3, 4, 5, 17, 6, 7, 11 }, new[] { TestingRow } };  // TestingRow is the Cheats button
        private static readonly int[][] CheatColumns = { new[] { 8, 9, 15 }, new[] { 12, 10 }, new[] { 13, 14 } };
        private readonly bool _cheats;  // this is the Cheats menu
        private int[][] Columns => _cheats ? CheatColumns : SettingsColumns;
        private static readonly Rectangle Panel = new Rectangle(8, 4, 838, 472);  // crystal frame over the whole screen
        private const int ColumnX = 49, ColumnWidth = 244, ColumnGap = 256, RowY = 112, RowSpacing = 29;  // 8 rows in the gameplay column (7 under testing's header), inside the frame
        private static readonly Rectangle ControlsButton = new Rectangle(355, 342, 190, 38);  // under the gameplay / testing columns, the mini cave has the left side
        private static readonly Rectangle ResetButton = new Rectangle(565, 342, 190, 38);
        private static readonly Rectangle BackButton = new Rectangle(425, 386, 120, 38);  // Back / Play logo side by side under Controls / Reset
        private static readonly Rectangle LogoButton = new Rectangle(565, 386, 120, 38);  // cheats: plays the studio logo again
        private int ColumnOf(int row) => Array.FindIndex(Columns, c => Array.IndexOf(c, row) >= 0);
        private int SpotInColumn(int row) => Array.IndexOf(Columns[ColumnOf(row)], row);
        private const int TestingRow = 18;
        private const int ControlsRow = 19;
        private const int ResetRow = 20;
        private const int BackRow = 21;
        private const int LogoRow = 22;
        private int _selected;
        private readonly HoldConfirm _wipe = new(2f);  // Reset is a 2s hold so you can't wipe everything by accident
        private string _message = "";
        private MouseState _lastMouse;

        // Each row gets its own control: volumes and amounts are sliders, on / off is a switch, pick-one-of-many is a drop down
        private static readonly int[] Toggles = { 5, 8, 10, 11, 12, 14, 15, 17 };
        private static readonly int[] Lists = { 9, 13, 16 };
        private static bool IsToggle(int row) => Array.IndexOf(Toggles, row) >= 0;
        private static bool IsList(int row) => Array.IndexOf(Lists, row) >= 0;  // the rest are sliders
        private readonly float[] _knob = new float[Labels.Length];  // switch knobs slide over instead of snapping
        private int _open = -1;   // row whose drop down is open
        private int _pick;        // highlighted choice in it
        private int _drag = -1;   // slider being dragged with the mouse

        // Mini cave under the sound column: he runs, hops and smashes falling rocks so the ring, hitboxes, skin effects and shake show right here
        private static readonly Rectangle Preview = new Rectangle(49, 214, 244, 200);
        private const float MiniFloor = 398, MiniScale = 0.5f, SwipeTime = 0.25f;  // floor tile top, half the game's size
        private const float RockRadius = 128 * 0.4f * 0.42f, RockHit = 128 * 0.4f * 0.32f;  // same ratios as Bolders (big smash circle, small hurt circle)
        private Runner _mini;
        private SkinFx _miniFx;
        private Texture2D _wall, _pillars, _floorTiles, _rock, _hammer;
        private float _scroll, _rockY = -1, _rockFall, _rockWait = 0.6f, _hopIn = 1.4f, _swipe, _cool, _ring = 1, _shakeLeft, _shakePower;
        private Vector2 _shake;
        private readonly System.Collections.Generic.List<(Vector2 Pos, Vector2 Vel, float Age)> _chunks = new();
        private static readonly RasterizerState Clip = new RasterizerState { ScissorTestEnable = true };
        private Vector2 RockCenter => new Vector2(MiniSwing().Center.X + 18, _rockY);
        private Swing MiniSwing() { var b = _mini.Bounds; return new Swing(ItemId.Hammer, new Vector2(b.X + b.Width / 2 + 15, b.Y), Shop.HammerReach * MiniScale, 0); }
        private void MiniShake(float power) { _shakePower = power * Settings.ShakeAmount; _shakeLeft = 0.3f; }

        private readonly bool _openStart;  // game over after a test run opens it with Start at dropped down

        public SettingsScreen(bool cheats = false, bool openStart = false)
        {
            _cheats = cheats;
            _selected = cheats ? CheatColumns[0][0] : 0;
            _openStart = openStart;
            // Still a popup underneath (pause and the title keep running as they were), it just covers them
            IsPopup = true;
            TransitionOnTime = TimeSpan.FromSeconds(0.2);
            TransitionOffTime = TimeSpan.FromSeconds(0.2);
        }

        public override void Activate()
        {
            _pixel = new Texture2D(ScreenManager.GraphicsDevice, 1, 1);
            _pixel.SetData(new[] { Color.White });
            _button = ScreenManager.Game.Content.Load<Texture2D>("Images/Menu/button");  // same stone button as the title
            _testSound = ScreenManager.Game.Content.Load<SoundEffect>("Audio/Sfx/crash");

            // So the click that opened the menu doesn't also press something
            _lastMouse = VirtualMouse.GetState();
            foreach (int row in Toggles) _knob[row] = ToggleOn(row) ? 1 : 0;
            if (_openStart) Open(_selected = 9);  // Start at

            var content = ScreenManager.Game.Content;
            _wall = content.Load<Texture2D>("Images/Cave/cave_wall");
            _pillars = content.Load<Texture2D>("Images/Cave/cave_pillars");
            _floorTiles = content.Load<Texture2D>("Images/Cave/floor_ice");
            _rock = content.Load<Texture2D>("Images/Gameplay/spike_rock");
            _hammer = content.Load<Texture2D>("Images/Gameplay/hammer");
            _mini = new Runner { Scale = 2f, MinX = 0, MaxX = 2000 };
            _mini.LoadContent(content);
            _mini.GroundY = MiniFloor + 3;  // feet right on the ice lip (the frame has a 1px gap under them)
            _mini.Position = new Vector2(Preview.X + 66, _mini.GroundY);
            _miniFx = new SkinFx();
        }

        // Runs the mini cave: a rock drops every couple seconds and he smashes it, with a hop in between
        public override void Update(GameTime gameTime, bool otherScreenHasFocus, bool coveredByOtherScreen)
        {
            base.Update(gameTime, otherScreenHasFocus, coveredByOtherScreen);
            if (_mini == null) return;
            float dt = (float)gameTime.ElapsedGameTime.TotalSeconds;
            _scroll += 130 * dt;
            _mini.AutoWalkTo = _mini.Position.X;  // stands his ground and ignores the controls
            if ((_hopIn -= dt) <= 0) { _hopIn = 99; _mini.Bounce(0.5f); }
            _mini.Update(gameTime);
            _cool -= dt; _swipe -= dt;
            float target = _cool > 0 ? 0.15f : 1f;  // same fade as the cave ring
            _ring = target < _ring ? target : MathF.Min(target, _ring + dt * 1.5f);
            bool smashed = false;
            if (_rockY < 0) { if ((_rockWait -= dt) <= 0) { _rockY = Preview.Y - 30; _rockFall = 60; } }
            else
            {
                _rockFall += 300 * dt; _rockY += _rockFall * dt;
                var c = RockCenter;
                bool hit = _cool <= 0 && MiniSwing().Hits(c, RockRadius);
                if (hit || _rockY > MiniFloor - RockHit)  // smashed, or it missed and broke on the floor
                {
                    if (hit) { smashed = true; _swipe = SwipeTime; _cool = 0.9f; }
                    for (int i = 0; i < 10; i++) _chunks.Add((c, new Vector2(RandomHelper.NextFloat(-90, 90), RandomHelper.NextFloat(-160, -40)), 0));
                    MiniShake(hit ? 3f : 2f);
                    _rockY = -1; _rockWait = 1.9f; _hopIn = 0.8f;
                }
            }
            for (int i = _chunks.Count - 1; i >= 0; i--)
            {
                var (pos, vel, age) = _chunks[i];
                vel.Y += 500 * dt;
                if ((age += dt) > 0.6f) _chunks.RemoveAt(i); else _chunks[i] = (pos + vel * dt, vel, age);
            }
            _miniFx.Update(dt, _mini, MiniFloor + 6, smashed);
            _shakeLeft -= dt;
            _shake = _shakeLeft > 0 ? new Vector2(RandomHelper.NextFloat(-1, 1), RandomHelper.NextFloat(-1, 1)) * _shakePower * _shakeLeft / 0.3f : Vector2.Zero;
        }

        // The mini cave, clipped to its box (the shake moves everything inside it)
        private void DrawPreview(GameTime gameTime)
        {
            var sb = ScreenManager.SpriteBatch;
            float a = TransitionAlpha;
            ScreenManager.GraphicsDevice.ScissorRectangle = Preview;
            sb.Begin(samplerState: SamplerState.PointClamp, rasterizerState: Clip, transformMatrix: Matrix.CreateTranslation(MathF.Round(_shake.X), MathF.Round(_shake.Y), 0));
            var box = new Rectangle(Preview.X - 12, Preview.Y - 12, Preview.Width + 24, Preview.Height + 24);  // a lil extra so the shake never shows an edge
            sb.Draw(_pixel, box, new Color(8, 10, 20) * a);
            float sceneTop = MiniFloor - 228;  // the cave art at half size, floor in the same spot
            for (int k = 0; k < 2; k++)
            {
                sb.Draw(_wall, new Vector2(box.X - (_scroll * 0.12f % 800) + k * 800, sceneTop), null, Color.White * 0.6f * a, 0f, Vector2.Zero, MiniScale, SpriteEffects.None, 0f);
                sb.Draw(_pillars, new Vector2(box.X - (_scroll * 0.3f % 800) + k * 800, sceneTop - 26), null, Color.White * a, 0f, Vector2.Zero, MiniScale, SpriteEffects.None, 0f);
            }
            int first = (int)(_scroll / 16);
            for (int i = 0; i * 16 < box.Width + 32; i++)
            {
                int column = first + i, id = 1 + ((column % 7) + 7) % 7;  // plain tiles in order, same as the caves
                sb.Draw(_floorTiles, new Rectangle(box.X + i * 16 - (int)(_scroll % 16), (int)MiniFloor, 16, 16), new Rectangle(id * 32, 0, 32, 32), Color.White * a);
            }
            sb.Draw(_pixel, new Rectangle(box.X, (int)MiniFloor + 16, box.Width, 20), new Color(10, 22, 40) * a);
            if (_rockY >= 0) sb.Draw(_rock, RockCenter, null, Color.White * a, 0f, new Vector2(64), 0.4f, SpriteEffects.None, 0f);
            _mini.Color = Color.White * a;
            _miniFx.DrawBehind(sb, _mini, a);
            _mini.Draw(gameTime, sb);

            var b = _mini.Bounds;
            var swing = MiniSwing();
            if (_swipe > 0)  // hammer swinging down the arc, like the cave swipe
            {
                float t = 1 - _swipe / SwipeTime, fade = MathF.Min(1, (1 - t) * 2);
                float end = Swing.Start + (swing.End - Swing.Start) * MathF.Min(1, t * 2);
                var shoulder = new Vector2(b.X + b.Width / 2, b.Y + 20);
                var tip = swing.At(end);
                sb.Draw(_hammer, shoulder, null, Color.White * fade * a, MathF.Atan2(tip.Y - shoulder.Y, tip.X - shoulder.X) + MathHelper.ToRadians(56), new Vector2(6, 92), MiniScale, SpriteEffects.None, 0f);
                for (float an = Swing.Start; an <= end; an += 0.06f)
                {
                    float along = (an - Swing.Start) / (end - Swing.Start + 0.001f);
                    int size = (int)(2 + 3 * along);
                    var dot = swing.At(an);
                    sb.Draw(_pixel, new Rectangle((int)dot.X - size / 2, (int)dot.Y - size / 2, size, size), Color.White * along * fade * a);
                }
            }
            float ring = Settings.Rocky ? 0 : Settings.SmashRingOpacity;
            if (ring > 0) swing.Draw(sb, _pixel, Color.White * _ring * ring * a);
            foreach (var (pos, _, age) in _chunks) sb.Draw(_pixel, new Rectangle((int)pos.X - 2, (int)pos.Y - 2, 4, 4), new Color(120, 110, 105) * (1 - age / 0.6f) * a);
            _miniFx.Draw(sb, _pixel, a);

            if (Settings.ShowHitboxes)  // his box in green, the rock's smash circle (yellow in reach) and hurt circle (red)
            {
                void Line(int x, int y, int w, int h) => sb.Draw(_pixel, new Rectangle(x, y, w, h), Color.Lime * a);
                Line((int)b.X, (int)b.Y, (int)b.Width, 1); Line((int)b.X, (int)b.Bottom - 1, (int)b.Width, 1);
                Line((int)b.X, (int)b.Y, 1, (int)b.Height); Line((int)b.Right - 1, (int)b.Y, 1, (int)b.Height);
                void Circle(Vector2 c, float r, Color color) { for (float an = 0; an < MathHelper.TwoPi; an += 4 / r) sb.Draw(_pixel, new Rectangle((int)(c.X + MathF.Cos(an) * r), (int)(c.Y + MathF.Sin(an) * r), 2, 2), color); }
                if (_rockY >= 0)
                {
                    Circle(RockCenter, RockRadius, (swing.Hits(RockCenter, RockRadius) ? Color.Yellow : Color.White * 0.5f) * a);
                    Circle(RockCenter, RockHit, Color.Red * a);
                }
            }
            sb.End();
        }

        public override void HandleInput(GameTime gameTime, InputState input)
        {
            if (_open >= 0) { HandleList(input); return; }  // an open drop down takes all the input

            // Up/Down picks a row, Left/Right changes it (Controls and Reset sit side by side so Left/Right hops between them)
            int was = _selected;
            bool sideBySide = _selected >= ControlsRow;
            // Up/Down stays in the column, off the bottom drops to the buttons. Q / E (or the d-pad / stick sideways) hops columns
            if (input.IsNewKeyPress(Keys.Up) || input.IsNewKeyPress(Keys.W))
                _selected = _selected switch
                {
                    BackRow => _cheats ? Columns[1][^1] : ControlsRow,
                    LogoRow or ResetRow => Columns[2][^1],
                    ControlsRow => Columns[1][^1],
                    _ => SpotInColumn(_selected) > 0 ? Columns[ColumnOf(_selected)][SpotInColumn(_selected) - 1] : _selected,
                };
            else if (input.IsNewKeyPress(Keys.Down) || input.IsNewKeyPress(Keys.S))
                _selected = _selected switch
                {
                    ControlsRow or ResetRow => BackRow,
                    BackRow or LogoRow => _selected,
                    _ when _selected != Columns[ColumnOf(_selected)][^1] => Columns[ColumnOf(_selected)][SpotInColumn(_selected) + 1],
                    _ => ColumnOf(_selected) == 2 ? (_cheats ? LogoRow : ResetRow) : _cheats ? BackRow : ControlsRow,  // off the bottom of a column drops to the buttons under it
                };
            bool left = input.IsNewKeyPress(Keys.Left) || input.IsNewKeyPress(Keys.A);
            bool right = input.IsNewKeyPress(Keys.Right) || input.IsNewKeyPress(Keys.D);
            // Keyboard arrows change the setting, the controller's sideways d-pad / stick moves columns instead (bumpers change it)
            bool keyLeft = (input.CurrentKeyboardState.IsKeyDown(Keys.Left) && input.LastKeyboardState.IsKeyUp(Keys.Left)) || input.IsNewKeyPress(Keys.A);
            bool keyRight = (input.CurrentKeyboardState.IsKeyDown(Keys.Right) && input.LastKeyboardState.IsKeyUp(Keys.Right)) || input.IsNewKeyPress(Keys.D);
            int hop = (input.IsNewKeyPress(Keys.E) || (right && !keyRight) ? 1 : 0) - (input.IsNewKeyPress(Keys.Q) || (left && !keyLeft) ? 1 : 0);
            if (hop != 0 && _selected <= TestingRow)
            {
                int from = ColumnOf(_selected), column = Math.Clamp(from + hop, 0, 2);
                _selected = Columns[column][Math.Clamp(SpotInColumn(_selected), 0, Columns[column].Length - 1)];
            }
            if (sideBySide)
            {
                bool bottom = _selected >= BackRow;
                if (left) _selected = bottom ? BackRow : ControlsRow;
                if (right) _selected = bottom ? (_cheats ? LogoRow : BackRow) : ResetRow;
            }
            else
            {
                if (keyLeft || input.IsNewButtonPress(Buttons.LeftShoulder)) Change(_selected, -1);
                if (keyRight || input.IsNewButtonPress(Buttons.RightShoulder)) Change(_selected, 1);
            }
            bool back = input.IsNewKeyPress(Keys.Escape) || input.IsNewButtonPress(Buttons.Back) || (_selected == BackRow && input.IsNewKeyPress(Keys.Enter));
            bool reset = _selected == ResetRow && (input.IsNewKeyPress(Keys.Enter) || input.IsNewKeyPress(Keys.Space));
            bool controls = _selected == ControlsRow && (input.IsNewKeyPress(Keys.Enter) || input.IsNewKeyPress(Keys.Space));
            bool logo = _selected == LogoRow && (input.IsNewKeyPress(Keys.Enter) || input.IsNewKeyPress(Keys.Space));
            if ((input.IsNewKeyPress(Keys.Enter) || input.IsNewKeyPress(Keys.Space)) && _selected <= TestingRow)  // Enter flips a switch or opens a list
            {
                if (_selected == TestingRow) OpenCheats();
                else if (IsToggle(_selected)) Change(_selected, 1);
                else if (IsList(_selected)) Open(_selected);
            }

            // Mouse support, hovering a row picks it and clicking the < or > changes it
            var mouse = VirtualMouse.GetState();
            bool click = mouse.LeftButton == ButtonState.Pressed && _lastMouse.LeftButton == ButtonState.Released;
            for (int i = 0; i <= TestingRow; i++)
            {
                if (ColumnOf(i) < 0) continue;  // folded away
                if (mouse.Position != _lastMouse.Position && RowRectangle(i).Contains(mouse.Position)) _selected = i;
                if (!click || !(i == TestingRow ? RowRectangle(i) : ControlRectangle(i)).Contains(mouse.Position)) continue;  // the whole Cheats header is clickable
                if (i == TestingRow) OpenCheats();
                else if (IsToggle(i)) Change(i, 1);
                else if (IsList(i)) Open(i);
                else _drag = i;
            }
            if (mouse.LeftButton == ButtonState.Released) _drag = -1;
            if (_drag >= 0) SetSlider(_drag, mouse.Position.X);  // follows the mouse while held
            if (!_cheats && mouse.Position != _lastMouse.Position && ControlsButton.Contains(mouse.Position)) _selected = ControlsRow;
            if (!_cheats && mouse.Position != _lastMouse.Position && ResetButton.Contains(mouse.Position)) _selected = ResetRow;
            if (!_cheats && click && ControlsButton.Contains(mouse.Position)) controls = true;
            if (mouse.Position != _lastMouse.Position && BackButton.Contains(mouse.Position)) _selected = BackRow;
            if (!_cheats && click && ResetButton.Contains(mouse.Position)) { reset = true; _selected = ResetRow; }
            if (click && BackButton.Contains(mouse.Position)) back = true;
            if (_cheats && mouse.Position != _lastMouse.Position && LogoButton.Contains(mouse.Position)) _selected = LogoRow;
            if (_cheats && click && LogoButton.Contains(mouse.Position)) logo = true;
            _lastMouse = mouse;
            if (_selected != was) Sfx.Play("menu_move", 0.4f, 0f);

            if (controls)
            {
                Sfx.UiPick();
                ScreenManager.AddScreen(new KeybindsScreen());
                return;
            }
            if (logo)
            {
                Sfx.UiPick();
                ScreenManager.AddScreen(new SplashScreen());
                return;
            }

            // Hold to reset: the press has to stay on Reset (Enter / Space / A, or the mouse button on it), letting go or moving off drains it
            if (reset) _wipe.Start();
            bool wipeHeld = _selected == ResetRow && (input.IsConfirmHeld || mouse.LeftButton == ButtonState.Pressed && ResetButton.Contains(mouse.Position));
            if (_wipe.Holding && !wipeHeld) _message = "Hold to reset";
            if (_wipe.Update(wipeHeld, (float)gameTime.ElapsedGameTime.TotalSeconds))
            {
                SaveSystem.ResetPlayerData();
                _message = "Player data reset";
                MenuButton.Trigger(ResetButton);
                Sfx.UiPick();
            }

            if (back)
            {
                SaveSystem.Save();  // Keeps the new volume and ring settings
                Sfx.UiBack();
                ExitScreen();
            }
        }

        private void OpenCheats() { Sfx.UiPick(); ScreenManager.AddScreen(new SettingsScreen(cheats: true)); }

        // The first cheat asks before it turns achievements off (they stay off till you reset your data)
        private void Cheat(Action apply)
        {
            if (Achievements.Cheated) { apply(); return; }
            ScreenManager.AddScreen(new PromptScreen("Turn on cheats?", "Achievements stay off until you reset your data", "Turn on", "Cancel",
                () => { Achievements.Cheated = true; SaveSystem.Save(); apply(); }, () => { }));
        }
        // Whether this change switches a cheat on (toggles going on, a list leaving its first choice)
        private bool TurnsOn(int row, int direction) => _cheats && (IsToggle(row) ? !ToggleOn(row) : (ListIndex(row) + direction + Options(row).Length) % Options(row).Length != 0);

        // Steps a setting (volumes go by 10%, the rest by 25%), each one gives a little taste of what it does
        private void Change(int row, int direction)
        {
            if (!Achievements.Cheated && TurnsOn(row, direction)) { Cheat(() => Change(row, direction)); return; }
            if (row != 1 && row != 2) Sfx.UiMove();  // those two play their own sample
            switch (row)
            {
                case 0: Settings.MusicVolume = Step(Settings.MusicVolume, 0.1f * direction); break;
                case 1: Settings.SfxVolume = Step(Settings.SfxVolume, 0.1f * direction); _testSound.PlaySfx(); break;
                case 2: Settings.UiVolume = Step(Settings.UiVolume, 0.1f * direction); Sfx.Play("menu_pick", 0.6f, 0f); break;
                case 3: Settings.ShakeAmount = Step(Settings.ShakeAmount, 0.25f * direction); MiniShake(6f); break;  // the mini cave shakes at the new amount
                case 4: Settings.Rumble = Step(Settings.Rumble, 0.25f * direction); Rumble.Play("test"); break;
                case 5: Settings.HitStop = !Settings.HitStop; break;
                case 17: Settings.CalmFlash = !Settings.CalmFlash; break;
                case 6: Settings.SmashRingOpacity = Step(Settings.SmashRingOpacity, 0.25f * direction); break;
                case 7: Settings.SkinFxAmount = Step(Settings.SkinFxAmount, 0.25f * direction); break;
                case 8: Settings.InfiniteMoney = !Settings.InfiniteMoney; break;
                case 9: Settings.TestStart = (Settings.TestStart + direction + Settings.StartNames.Length) % Settings.StartNames.Length; break;  // either arrow flips it
                case 10: Settings.ShowHitboxes = !Settings.ShowHitboxes; break;
                case 11: Settings.EquipPrompt = !Settings.EquipPrompt; break;
                case 12: Settings.Invincible = !Settings.Invincible; break;
                case 14: Settings.PadUi = !Settings.PadUi; break;
                case 15: Settings.CaveEnd = !Settings.CaveEnd; break;
                case 16: Settings.Level = (Settings.Difficulty)(((int)Settings.Level + direction + 4) % 4); break;
                case 13: { int n = Enum.GetValues<Settings.Obstacle>().Length; Settings.OnlySpawn = (Settings.Obstacle)(((int)Settings.OnlySpawn + direction + n) % n); break; }
            }
        }

        // Drop down: Up / Down or the mouse picks, Enter or a click sets it, Esc or a click outside closes it
        private void HandleList(InputState input)
        {
            var mouse = VirtualMouse.GetState();
            bool click = mouse.LeftButton == ButtonState.Pressed && _lastMouse.LeftButton == ButtonState.Released;
            int n = Options(_open).Length, was = _pick;
            if (input.IsNewKeyPress(Keys.Up) || input.IsNewKeyPress(Keys.W)) _pick = Math.Max(0, _pick - 1);
            if (input.IsNewKeyPress(Keys.Down) || input.IsNewKeyPress(Keys.S)) _pick = Math.Min(n - 1, _pick + 1);
            int under = -1;
            for (int i = 0; i < n; i++) if (OptionRectangle(i).Contains(mouse.Position)) under = i;
            if (under >= 0 && (mouse.Position != _lastMouse.Position || click)) _pick = under;
            if (_pick != was) Sfx.UiMove();
            bool pick = input.IsNewKeyPress(Keys.Enter) || input.IsNewKeyPress(Keys.Space) || (click && under >= 0);
            bool close = input.IsNewKeyPress(Keys.Escape) || input.IsNewButtonPress(Buttons.Back) || click;
            _lastMouse = mouse;
            if (pick) { SetList(_open, _pick); Sfx.UiPick(); _open = -1; }
            else if (close) { Sfx.UiBack(); _open = -1; }
        }

        private void Open(int row) { _open = row; _pick = ListIndex(row); _drag = -1; Sfx.UiPick(); }

        private static string[] Options(int row) => row switch
        {
            16 => Enum.GetNames<Settings.Difficulty>(),
            9 => Settings.StartNames,
            _ => Array.ConvertAll(Enum.GetValues<Settings.Obstacle>(), o => o == Settings.Obstacle.VineSwing ? "Vine swing" : o.ToString()),
        };
        private static int ListIndex(int row) => row switch { 16 => (int)Settings.Level, 9 => Settings.TestStart, _ => (int)Settings.OnlySpawn };
        private void SetList(int row, int i)
        {
            if (_cheats && !Achievements.Cheated && i != 0) { Cheat(() => SetList(row, i)); return; }
            if (row == 16) Settings.Level = (Settings.Difficulty)i;
            else if (row == 9) Settings.TestStart = i;
            else Settings.OnlySpawn = (Settings.Obstacle)i;
        }
        // Difficulty gets its own colors, easy green up to rocky red
        private static Color ListColor(int row, int i) => row != 16 ? Color.Cyan : i switch { 0 => new Color(120, 230, 120), 1 => Color.White, 2 => Color.Orange, _ => new Color(255, 80, 70) };

        private static bool ToggleOn(int row) => Text(row) == "On";
        private static float Amount(int row) => row switch { 0 => Settings.MusicVolume, 1 => Settings.SfxVolume, 2 => Settings.UiVolume, 3 => Settings.ShakeAmount, 4 => Settings.Rumble, 6 => Settings.SmashRingOpacity, _ => Settings.SkinFxAmount };

        // Mouse x on a slider -> steps it there one notch at a time through Change, so the sound / rumble taste still plays
        private void SetSlider(int row, int mouseX)
        {
            var track = SliderTrack(ControlRectangle(row));
            float step = row <= 2 ? 0.1f : 0.25f, v = MathHelper.Clamp((mouseX - track.X) / (float)track.Width, 0, 1);
            int notches = (int)MathF.Round((MathF.Round(v / step) * step - Amount(row)) / step);
            for (int k = 0; k < Math.Abs(notches); k++) Change(row, Math.Sign(notches));
        }

        // Rounded so repeated 0.1 steps land exactly on 0 and 1
        private static float Step(float value, float amount) => MathHelper.Clamp(MathF.Round((value + amount) * 100) / 100, 0, 1);

        // What shows between the arrows
        private static string Text(int row) => row switch
        {
            5 => Settings.HitStop ? "On" : "Off",
            17 => Settings.CalmFlash ? "On" : "Off",
            8 => Settings.InfiniteMoney ? "On" : "Off",
            9 => Settings.StartNames[Settings.TestStart],
            10 => Settings.ShowHitboxes ? "On" : "Off",
            11 => Settings.EquipPrompt ? "On" : "Off",
            12 => Settings.Invincible ? "On" : "Off",
            14 => Settings.PadUi ? "On" : "Off",
            15 => Settings.CaveEnd ? "On" : "Off",
            16 => Settings.Level.ToString(),
            13 => Settings.OnlySpawn == Settings.Obstacle.VineSwing ? "Vine swing" : Settings.OnlySpawn.ToString(),
            _ => Percent(row switch { 0 => Settings.MusicVolume, 1 => Settings.SfxVolume, 2 => Settings.UiVolume, 3 => Settings.ShakeAmount, 4 => Settings.Rumble, 6 => Settings.SmashRingOpacity, _ => Settings.SkinFxAmount }, row >= 3),
        };
        private static string Percent(float value, bool offAtZero) => offAtZero && value == 0 ? "Off" : $"{value * 100:0}%";

        // Whole row (for hover) and its < / > buttons
        private Rectangle RowRectangle(int row) => row == TestingRow ? new Rectangle(ColumnX + 2 * ColumnGap, 66, ColumnWidth, 30)  // the Cheats header
            : new Rectangle(ColumnX + ColumnOf(row) * ColumnGap, RowY + SpotInColumn(row) * RowSpacing - 4, ColumnWidth, 28);
        private Rectangle ControlRectangle(int row) { var r = RowRectangle(row); return new Rectangle(r.X + 134, r.Y + 5, r.Width - 140, 20); }
        private static Rectangle SliderTrack(Rectangle c) => new Rectangle(c.X + 4, c.Center.Y - 3, c.Width - 54, 6);  // leaves room for "100%"
        private Rectangle OptionRectangle(int i)  // opens under its box, or over it if it would run off the bottom
        {
            var c = ControlRectangle(_open);
            int n = Options(_open).Length, h = 18, top = c.Bottom + 2 + n * h <= 462 ? c.Bottom + 2 : c.Y - 2 - n * h;
            return new Rectangle(c.X, top + i * h, c.Width, h);
        }

        public override void Draw(GameTime gameTime)
        {
            var spriteBatch = ScreenManager.SpriteBatch;
            var font = ScreenManager.Game.Content.Load<SpriteFont>("Fonts/SettingsFont");  // settings keeps the original Pixellari, easiest to read here
            var viewport = ScreenManager.GraphicsDevice.Viewport;

            spriteBatch.Begin(samplerState: SamplerState.PointClamp);  // keeps the button art crisp

            // Dark over whatever was behind, then the crystal frame
            spriteBatch.Draw(_pixel, new Rectangle(0, 0, viewport.Width, viewport.Height), Color.Black * 0.75f * TransitionAlpha);
            Hud.Frame(spriteBatch, Panel, 20, Color.White * TransitionAlpha);
            spriteBatch.End();
            DrawPreview(gameTime);
            spriteBatch.Begin(samplerState: SamplerState.PointClamp);
            foreach (var edge in new[] { new Rectangle(Preview.X - 2, Preview.Y - 2, Preview.Width + 4, 2), new Rectangle(Preview.X - 2, Preview.Bottom, Preview.Width + 4, 2), new Rectangle(Preview.X - 2, Preview.Y, 2, Preview.Height), new Rectangle(Preview.Right, Preview.Y, 2, Preview.Height) })
                spriteBatch.Draw(_pixel, edge, Color.Cyan * 0.6f * TransitionAlpha);  // same plain outline as the How to Play pictures
            DrawText("Preview", new Vector2(Preview.X + 6, Preview.Y + 4), Color.Gray, 0.3f);
            string title = _cheats ? "Cheats" : "Settings";
            DrawText(title, new Vector2(427 - ScreenManager.TitleFont.MeasureString(title).X * 0.425f, 22), Color.Yellow, 0.85f, ScreenManager.TitleFont);

            // Column headers with a line under each (in Settings the third one is the Cheats button)
            var heads = _cheats ? CheatNames : ColumnNames;
            for (int c = 0; c < heads.Length; c++)
            {
                float x = ColumnX + c * ColumnGap, half = font.MeasureString(heads[c]).X * 0.25f;
                bool button = !_cheats && c == 2, picked = button && _selected == TestingRow;
                if (picked) spriteBatch.Draw(_pixel, RowRectangle(TestingRow), new Color(30, 90, 60) * 0.85f * TransitionAlpha);
                DrawText(heads[c], new Vector2(x + ColumnWidth / 2f - half, 72), picked ? Color.Yellow : Color.Gold, 0.5f);
                spriteBatch.Draw(_pixel, new Rectangle((int)x, 96, ColumnWidth, 2), Color.Gold * 0.5f * TransitionAlpha);
                if (!button) continue;
                // Arrow next to the name (it opens the Cheats menu), and whether achievements are still on
                int ax = (int)(x + ColumnWidth / 2f + half + 14), ay = 84;
                for (int k = 0; k < 6; k++)
                    spriteBatch.Draw(_pixel, new Rectangle(ax - 3 + k, ay - 5 + k, 1, 11 - 2 * k), (picked ? Color.Yellow : Color.Gold) * TransitionAlpha);
                string under = Achievements.Cheated ? "Achievements off" : "Click to open";
                DrawText(under, new Vector2(x + ColumnWidth / 2f - font.MeasureString(under).X * 0.15f, 108), Achievements.Cheated ? new Color(255, 110, 100) : Color.Gray, 0.3f);
            }

            float dt = (float)gameTime.ElapsedGameTime.TotalSeconds, pulse = 0.5f + 0.5f * MathF.Sin((float)gameTime.TotalGameTime.TotalSeconds * 6);
            for (int i = 0; i < Labels.Length; i++)
            {
                if (ColumnOf(i) < 0) continue;  // lives in the other menu
                bool selected = i == _selected;
                var row = RowRectangle(i);
                if (selected) spriteBatch.Draw(_pixel, row, new Color(30, 90, 60) * 0.85f * TransitionAlpha);
                float labelScale = MathF.Min(0.42f, 124 / font.MeasureString(Labels[i]).X);  // long names shrink to fit
                DrawText(Labels[i], new Vector2(row.X + 8, row.Y + 5), selected ? Color.Yellow : Color.White, labelScale);
                var c = ControlRectangle(i);
                if (IsToggle(i)) DrawToggle(c, i, selected, dt, font);
                else if (IsList(i)) DrawList(c, i, selected, font);
                else DrawSlider(c, i, selected, pulse, font);
            }
            string hint = "Keyboard: Up / Down to pick, Left / Right to change, Enter opens lists, Q / E to switch columns";
            DrawText(hint, new Vector2(427 - font.MeasureString(hint).X * 0.15f, 428), Color.Gray, 0.3f);
            hint = "Controller: D-pad / stick to move and switch columns, LB / RB to change";
            DrawText(hint, new Vector2(427 - font.MeasureString(hint).X * 0.15f, 440), Color.Gray, 0.3f);

            if (_cheats)  // where Controls / Reset sit in Settings: what cheats do to achievements
            {
                string note = Achievements.Cheated ? "Cheats used: achievements are off till you reset your data in Settings" : "Turning on a cheat stops achievements till you reset your data";
                float noteScale = MathF.Min(0.32f, 480 / font.MeasureString(note).X);
                DrawText(note, new Vector2(555 - font.MeasureString(note).X * noteScale / 2, 352), Achievements.Cheated ? new Color(255, 110, 100) : Color.Orange, noteScale);
            }
            else
            {
                // Controls button opens the keybinds
                bool controlsSelected = _selected == ControlsRow;
                MenuButton.Draw(spriteBatch, _button, ControlsButton, MenuButton.Tint(controlsSelected) * TransitionAlpha);
                DrawText("Controls", new Vector2(ControlsButton.Center.X - font.MeasureString("Controls").X * 0.25f, ControlsButton.Y + 7), controlsSelected ? Color.Yellow : Color.White, 0.5f);

                // Reset button, a red shade fills it while it's held
                bool resetSelected = _selected == ResetRow;
                string resetText = _wipe.Holding ? "Keep holding" : _message != "" ? _message : "Reset data";
                MenuButton.Draw(spriteBatch, _button, ResetButton, MenuButton.Tint(resetSelected) * TransitionAlpha);
                _wipe.Draw(spriteBatch, _pixel, ResetButton, new Color(255, 70, 60), TransitionAlpha);
                DrawText(resetText, new Vector2(ResetButton.Center.X - font.MeasureString(resetText).X * 0.25f, ResetButton.Y + 7), resetSelected ? Color.Yellow : Color.White, 0.5f);
            }

            // Back button
            bool backSelected = _selected == BackRow;
            MenuButton.Draw(spriteBatch, _button, BackButton, MenuButton.Tint(backSelected) * TransitionAlpha);
            DrawText("Back", new Vector2(BackButton.Center.X - font.MeasureString("Back").X * 0.3f, BackButton.Y + 6), backSelected ? Color.Yellow : Color.White, 0.6f);

            // Play logo button (cheats)
            bool logoSelected = _selected == LogoRow;
            if (_cheats) MenuButton.Draw(spriteBatch, _button, LogoButton, MenuButton.Tint(logoSelected) * TransitionAlpha);
            if (_cheats) DrawText("Play logo", new Vector2(LogoButton.Center.X - font.MeasureString("Play logo").X * 0.25f, LogoButton.Y + 7), logoSelected ? Color.Yellow : Color.White, 0.5f);

            if (_open >= 0) DrawOpenList(font);  // on top of everything
            spriteBatch.End();
        }

        // Track with a cyan fill and a knob (pulses on the picked row), the value on the right
        private void DrawSlider(Rectangle c, int row, bool selected, float pulse, SpriteFont font)
        {
            var sb = ScreenManager.SpriteBatch;
            float a = TransitionAlpha, v = Amount(row);
            var track = SliderTrack(c);
            int fill = (int)(track.Width * v);
            sb.Draw(_pixel, new Rectangle(track.X - 1, track.Y - 1, track.Width + 2, track.Height + 2), Color.Black * 0.8f * a);
            sb.Draw(_pixel, track, new Color(22, 34, 58) * a);
            sb.Draw(_pixel, new Rectangle(track.X, track.Y, fill, track.Height), Color.Lerp(new Color(30, 110, 200), Color.Cyan, v) * a);
            sb.Draw(_pixel, new Rectangle(track.X, track.Y, fill, 2), Color.White * 0.35f * a);  // shine on top
            var knob = new Rectangle(track.X + fill - 3, track.Center.Y - 7, 6, 14);
            sb.Draw(_pixel, new Rectangle(knob.X - 1, knob.Y - 1, knob.Width + 2, knob.Height + 2), Color.Black * a);
            sb.Draw(_pixel, knob, (selected ? Color.Lerp(Color.White, Color.Yellow, pulse) : new Color(200, 210, 225)) * a);
            string text = Text(row);
            DrawText(text, new Vector2(c.Right - font.MeasureString(text).X * 0.32f, c.Y + 3), Color.Cyan, 0.32f);
        }

        // Pill switch, green with the knob on the right when it's on
        private void DrawToggle(Rectangle c, int row, bool selected, float dt, SpriteFont font)
        {
            var sb = ScreenManager.SpriteBatch;
            float a = TransitionAlpha;
            bool on = ToggleOn(row);
            _knob[row] = MathHelper.Clamp(_knob[row] + (on ? 1 : -1) * dt * 8, 0, 1);
            var sw = new Rectangle(c.Right - 40, c.Y + 1, 40, 18);
            Hud.Pill(sb, new Rectangle(sw.X - 2, sw.Y - 2, sw.Width + 4, sw.Height + 4), (selected ? Color.Yellow : Color.Black * 0.8f) * a);
            Hud.Pill(sb, sw, Color.Lerp(new Color(45, 50, 66), new Color(40, 170, 90), _knob[row]) * a);
            Hud.Pill(sb, new Rectangle(sw.X + 2 + (int)((sw.Width - 18) * _knob[row]), sw.Y + 2, 14, 14), Color.White * a);
            string text = on ? "On" : "Off";
            DrawText(text, new Vector2(sw.X - 8 - font.MeasureString(text).X * 0.32f, c.Y + 3), on ? Color.Cyan : Color.Gray, 0.32f);
        }

        // Closed drop down: outlined box, the choice, a lil down arrow
        private void DrawList(Rectangle c, int row, bool selected, SpriteFont font)
        {
            var sb = ScreenManager.SpriteBatch;
            float a = TransitionAlpha;
            sb.Draw(_pixel, c, Color.Cyan * (selected || _open == row ? 0.85f : 0.35f) * a);
            sb.Draw(_pixel, new Rectangle(c.X + 1, c.Y + 1, c.Width - 2, c.Height - 2), new Color(14, 24, 44) * a);
            string text = Text(row);
            float s = MathF.Min(0.34f, (c.Width - 28) / font.MeasureString(text).X);
            DrawText(text, new Vector2(c.X + 6, c.Y + 3), ListColor(row, ListIndex(row)), s);
            for (int k = 0; k < 4; k++)
                sb.Draw(_pixel, new Rectangle(c.Right - 15 + k, c.Center.Y - 2 + k, 8 - k * 2, 1), Color.Cyan * a);
        }

        // The open list over everything, the highlighted choice in green
        private void DrawOpenList(SpriteFont font)
        {
            var sb = ScreenManager.SpriteBatch;
            float a = TransitionAlpha;
            var names = Options(_open);
            var all = Rectangle.Union(OptionRectangle(0), OptionRectangle(names.Length - 1));
            sb.Draw(_pixel, new Rectangle(all.X - 2, all.Y - 2, all.Width + 4, all.Height + 4), Color.Cyan * 0.85f * a);
            sb.Draw(_pixel, all, new Color(10, 18, 34) * a);
            for (int i = 0; i < names.Length; i++)
            {
                var r = OptionRectangle(i);
                if (i == _pick) sb.Draw(_pixel, r, new Color(30, 90, 60) * a);
                float s = MathF.Min(0.32f, (r.Width - 12) / font.MeasureString(names[i]).X);
                DrawText(names[i], new Vector2(r.X + 6, r.Y + 3), i == _pick ? Color.Yellow : ListColor(_open, i), s);
            }
        }

        // Text with a shadow
        private void DrawText(string text, Vector2 position, Color color, float scale, SpriteFont font = null)
        {
            font ??= ScreenManager.Game.Content.Load<SpriteFont>("Fonts/SettingsFont");
            ScreenManager.SpriteBatch.DrawString(font, text, MenuButton.TextPos(position) + new Vector2(2), Color.Black * TransitionAlpha, 0f, Vector2.Zero, MenuButton.TextScale(position, scale), SpriteEffects.None, 0f);
            ScreenManager.SpriteBatch.DrawString(font, text, MenuButton.TextPos(position), color * TransitionAlpha, 0f, Vector2.Zero, MenuButton.TextScale(position, scale), SpriteEffects.None, 0f);
        }
    }
}
