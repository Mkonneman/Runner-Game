using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using Runner_Game.StateManagement;

namespace Runner_Game.Screens
{
    /// <summary>
    /// The cave map: pick which cave (and which checkpoint you've reached in it) Play starts. Only the blue cave is open at first,
    /// beating a cave's boss opens the next one
    /// </summary>
    public class MapScreen : GameScreen
    {
        // Checkpoint platforms on the map art (854x480), each cave in order: cave, then boss (the void has a hallway between)
        private static readonly Vector2[][] Spots =
        {
            new[] { new Vector2(180, 334), new Vector2(273, 406) },                          // blue: by the cave mouth, by its arena
            new[] { new Vector2(584, 408), new Vector2(690, 333) },                          // ember
            new[] { new Vector2(460, 279), new Vector2(545, 238) },                          // moss
            new[] { new Vector2(270, 221), new Vector2(360, 180), new Vector2(437, 128) },   // void: cave, hallway, golem
        };
        private const float HitRadius = 26f;
        private static readonly Vector2 FlagMid = new(6, -12), BossMid = new(0, -18);  // middle of a flag (or boss icon) and its platform (the spot is the platform's base), clicks land around this
        private static Vector2 Mid(int cave, int stop) => stop == Spots[cave].Length - 1 ? BossMid : FlagMid;
        private static readonly Rectangle BackButton = new(714, 426, 120, 40);  // bottom right

        // Weather over each cave on the art (center, half size): snow on the ice, embers off the lava, green motes in the moss, purple in the void
        private static readonly (Vector2 Center, Vector2 Half, float Rate)[] Areas =
        {
            (new Vector2(215, 330), new Vector2(125, 80), 16f),  // blue
            (new Vector2(650, 335), new Vector2(115, 75), 12f),  // ember
            (new Vector2(505, 240), new Vector2(100, 65), 8f),   // moss
            (new Vector2(420, 90), new Vector2(95, 60), 9f),     // void
        };
        private static readonly Color[] AreaColors = { Color.White, new(255, 140, 40), new(120, 255, 120), new(170, 80, 255) };
        private readonly System.Collections.Generic.List<(Vector2 Pos, Vector2 Vel, float Age, float Life, int Cave)> _motes = new();
        private Texture2D _map, _pixel, _glow, _weakArrows, _button;
        private SpriteFont _backFont;
        private int _cave = CaveZones.Story, _stop = CaveZones.Checkpoint;  // highlighted spot
        private (int Cave, int Stop)? _hover;                                // mouse over a spot (could be a locked one)
        private float _time;
        private Texture2D[] _bossArt;  // bat, dragon, plant, golem: the same art as the heads on their health bars
        // Each cave's boss icon on its boss spot: just the drawn part of its art (trimmed so it centers), and how big, all about the same size
        private static readonly (Rectangle Src, float Scale)[] Icons =
        {
            (new(64, 4, 16, 6), 2.5f),    // bat, wings spread
            (new(0, 0, 16, 16), 2f),      // dragon skull
            (new(12, 5, 43, 48), 0.65f),  // plant head
            (new(36, 24, 30, 19), 1.5f),  // golem head and shoulders
        };
        private static Texture2D _cut;  // the map with its flat navy background cut out (made once), so the sky shows behind the islands
        private MouseState _lastMouse;

        public MapScreen()
        {
            TransitionOnTime = TimeSpan.FromSeconds(0.3);
            TransitionOffTime = TimeSpan.FromSeconds(0.3);
        }

        public override void Activate()
        {
            var content = ScreenManager.Game.Content;
            _map = content.Load<Texture2D>("Images/Menu/map");
            _cut ??= CutOut(_map);
            _glow = content.Load<Texture2D>("Images/Particles/particle");
            _weakArrows = content.Load<Texture2D>("Images/Fx/weak_arrows");
            _bossArt = new[] { content.Load<Texture2D>("Images/Boss/bat_sprite"), content.Load<Texture2D>("Images/Boss/dragon_bone"), content.Load<Texture2D>("Images/Boss/plant_head"), content.Load<Texture2D>("Images/Boss/golem_dark") };  // the boss fight's weak spot corners, marks the pick
            _button = content.Load<Texture2D>("Images/Menu/title_button");
            _backFont = content.Load<SpriteFont>("Fonts/SettingsFont");
            _pixel = new Texture2D(ScreenManager.GraphicsDevice, 1, 1);
            _pixel.SetData(new[] { Color.White });
            _lastMouse = VirtualMouse.GetState();
        }

        private static bool Open(int cave, int stop) => CaveZones.Unlocked(cave) && stop <= CaveZones.Reached[cave];

        // Every open spot in map order, arrows step through these
        private static (int, int)[] OpenSpots()
        {
            var list = new System.Collections.Generic.List<(int, int)>();
            for (int c = 0; c < Spots.Length; c++)
                for (int s = 0; s < Spots[c].Length; s++)
                    if (Open(c, s)) list.Add((c, s));
            return list.ToArray();
        }

        public override void Update(GameTime gameTime, bool otherScreenHasFocus, bool coveredByOtherScreen)
        {
            base.Update(gameTime, otherScreenHasFocus, coveredByOtherScreen);
            float dt = (float)gameTime.ElapsedGameTime.TotalSeconds;
            _time += dt;

            // New motes somewhere over each cave, then drift: snow falls, the rest float up (embers flicker side to side)
            for (int c = 0; c < Areas.Length; c++)
            {
                if (RandomHelper.NextFloat(0, 1) > Areas[c].Rate * dt) continue;
                float ang = RandomHelper.NextFloat(0, MathHelper.TwoPi), r = MathF.Sqrt(RandomHelper.NextFloat(0, 1));
                var at = Areas[c].Center + new Vector2(MathF.Cos(ang) * Areas[c].Half.X, MathF.Sin(ang) * Areas[c].Half.Y) * r;
                var vel = c switch
                {
                    0 => new Vector2(RandomHelper.NextFloat(-8, 8), RandomHelper.NextFloat(16, 28)),
                    1 => new Vector2(RandomHelper.NextFloat(-10, 10), RandomHelper.NextFloat(-45, -25)),
                    _ => new Vector2(RandomHelper.NextFloat(-6, 6), RandomHelper.NextFloat(-16, -8)),
                };
                _motes.Add((at - (c == 0 ? new Vector2(0, 30) : Vector2.Zero), vel, 0, c == 1 ? RandomHelper.NextFloat(1f, 2f) : RandomHelper.NextFloat(2f, 3.5f), c));
            }
            for (int i = _motes.Count - 1; i >= 0; i--)
            {
                var m = _motes[i];
                m.Age += dt;
                m.Pos += (m.Vel + new Vector2(m.Cave == 1 ? 18 * MathF.Sin(m.Age * 9 + i) : m.Cave == 0 ? 6 * MathF.Sin(m.Age * 2 + i) : 0, 0)) * dt;
                if (m.Age > m.Life) _motes.RemoveAt(i); else _motes[i] = m;
            }
        }

        public override void HandleInput(GameTime gameTime, InputState input)
        {
            if (input.IsNewKeyPress(Keys.Escape) || input.IsNewKeyOnly(Keys.Back)) { Sfx.UiBack(); ExitScreen(); return; }

            // Mouse: hovering shows what a spot is, clicking an open one picks it. Only once it moves or clicks,
            // a cursor just sitting on a spot used to grab the pick back every frame so the pad/arrows couldn't move it
            var mouse = VirtualMouse.GetState();
            bool click = mouse.LeftButton == ButtonState.Pressed && _lastMouse.LeftButton == ButtonState.Released;
            if (mouse.Position != _lastMouse.Position || click)
            {
                _hover = null;
                for (int c = 0; c < Spots.Length; c++)
                    for (int s = 0; s < Spots[c].Length; s++)
                        if (Vector2.Distance(mouse.Position.ToVector2(), Spots[c][s] + Mid(c, s)) < HitRadius) _hover = (c, s);
                if (_hover is (int hc, int hs) && Open(hc, hs))
                {
                    if ((hc, hs) != (_cave, _stop)) Sfx.UiMove();
                    (_cave, _stop) = (hc, hs);
                }
            }
            _lastMouse = mouse;

            // Arrows / d-pad / stick step through the open spots
            var open = OpenSpots();
            int at = Array.IndexOf(open, (_cave, _stop));
            int step = input.IsNewKeyPress(Keys.Right) || input.IsNewKeyPress(Keys.Down) ? 1 : input.IsNewKeyPress(Keys.Left) || input.IsNewKeyPress(Keys.Up) ? -1 : 0;
            if (step != 0 && open.Length > 0)
            {
                (_cave, _stop) = open[((at < 0 ? 0 : at + step) % open.Length + open.Length) % open.Length];
                _hover = null;  // the info line follows the pick, not where the mouse was left
                Sfx.UiMove();
            }

            if (click && BackButton.Contains(mouse.Position)) { Sfx.UiBack(); ExitScreen(); return; }
            if (input.IsNewKeyPress(Keys.Enter) || input.IsNewKeyOnly(Keys.Space) || click && _hover is (int pc, int ps) && Open(pc, ps))  // picks it and goes back to the main menu with it set
            {
                CaveZones.Story = _cave; CaveZones.Checkpoint = _stop;
                SaveSystem.Save();
                Sfx.UiPick();
                ExitScreen();
            }
        }

        public override void Draw(GameTime gameTime)
        {
            var sb = ScreenManager.SpriteBatch;
            float a = TransitionAlpha;
            sb.Begin();
            DrawSky(sb, a);
            sb.End();
            sb.Begin(samplerState: SamplerState.PointClamp);
            sb.Draw(_cut, new Rectangle(0, 0, 854, 480), Color.White * a);
            foreach (var m in _motes)  // snow: plain flakes
                if (m.Cave == 0) sb.Draw(_pixel, new Rectangle((int)m.Pos.X, (int)m.Pos.Y, 2, 2), Color.White * 0.85f * MathF.Sin(MathHelper.Pi * m.Age / m.Life) * a);
            sb.End();

            // Glows: each warm / magic cave breathes a soft light, and its motes shine (added light)
            sb.Begin(blendState: BlendState.Additive);
            float Breathe(float speed, float seed) => 0.75f + 0.25f * MathF.Sin(_time * speed + seed);
            sb.Draw(_glow, new Vector2(650, 335), null, AreaColors[1] * 0.16f * Breathe(2.2f, 0) * a, 0f, new Vector2(8), new Vector2(15, 9), SpriteEffects.None, 0f);
            foreach (var crystal in new[] { new Vector2(556, 352), new Vector2(676, 296), new Vector2(740, 322), new Vector2(640, 384) })
                sb.Draw(_glow, crystal, null, new Color(255, 170, 60) * 0.35f * Breathe(5f, crystal.X) * a, 0f, new Vector2(8), 2.4f, SpriteEffects.None, 0f);
            sb.Draw(_glow, new Vector2(505, 240), null, AreaColors[2] * 0.12f * Breathe(1.6f, 1) * a, 0f, new Vector2(8), new Vector2(13, 8), SpriteEffects.None, 0f);
            sb.Draw(_glow, new Vector2(398, 100), null, AreaColors[3] * 0.3f * Breathe(2.6f, 2) * a, 0f, new Vector2(8), new Vector2(6, 5), SpriteEffects.None, 0f);  // the portal
            foreach (var m in _motes)
            {
                if (m.Cave == 0) continue;
                float life = MathF.Sin(MathHelper.Pi * m.Age / m.Life) * (m.Cave == 1 ? 0.7f + 0.3f * MathF.Sin(m.Age * 30) : 1f);
                sb.Draw(_glow, m.Pos, null, AreaColors[m.Cave] * 0.55f * life * a, 0f, new Vector2(8), m.Cave == 1 ? 0.35f : 0.55f, SpriteEffects.None, 0f);
                sb.Draw(_pixel, new Rectangle((int)m.Pos.X, (int)m.Pos.Y, 2, 2), Color.Lerp(AreaColors[m.Cave], Color.White, 0.5f) * life * a);
            }
            sb.End();

            sb.Begin();
            Vector2? pickAt = null;
            _bossAt.Clear();
            for (int c = 0; c < Spots.Length; c++)
            {
                var color = CaveZones.BarColors[c == CaveZones.VoidCave ? CaveZones.VoidZone : c];
                for (int s = 0; s < Spots[c].Length; s++)
                {
                    var p = Spots[c][s];
                    bool picked = (c, s) == (_cave, _stop);
                    if (_hover == (c, s) && !picked)  // mouse over any spot (lock, flag, unreached) lights it up
                        sb.Draw(_glow, p + new Vector2(0, -10), null, (Open(c, s) ? color : Color.White) * (0.4f + 0.1f * MathF.Sin(_time * 6)) * a, 0f, new Vector2(8), 3.6f, SpriteEffects.None, 0f);
                    bool boss = s == Spots[c].Length - 1;  // boss spots always show who's there, dark till you reach them
                    if (!boss && !CaveZones.Unlocked(c)) { DrawLock(sb, p, a); continue; }
                    if (!boss && !Open(c, s)) { Ring(sb, p, 14, Color.Black * 0.55f * a); continue; }  // not reached yet, just a dark spot
                    if (picked)
                    {
                        sb.Draw(_glow, p, null, color * (0.5f + 0.2f * MathF.Sin(_time * 5)) * a, 0f, new Vector2(8), 4.5f, SpriteEffects.None, 0f);
                        pickAt = p;
                    }
                    if (boss)  // its icon (drawn sharp after), its shadow shrinking and fading as it bobs up
                    {
                        float w = Icons[Icon(c)].Src.Width * Icons[Icon(c)].Scale;
                        Ring(sb, p, w * 0.45f - Lift(p), Color.Black * (0.6f - 0.05f * Lift(p)) * a);
                        _bossAt.Add((c, p));
                    }
                    else { Ring(sb, p + new Vector2(2, 0), 8, Color.Black * 0.45f * a); DrawFlag(sb, p, color, a); }
                }
            }

            sb.End();
            sb.Begin(samplerState: SamplerState.PointClamp);  // sharp pixels
            foreach (var (c, p) in _bossAt) DrawBoss(sb, c, p, a);
            if (pickAt is Vector2 pick)  // the boss's weak spot corners around the pick, same pulse
            {
                float r = 20 + 3 * MathF.Sin(_time * 6);
                var mid = pick + Mid(_cave, _stop);  // around the flag (or boss) and its platform
                for (int k = 0; k < 4; k++)  // top left, top right, bottom left, bottom right
                    sb.Draw(_weakArrows, mid + new Vector2(k % 2 == 0 ? -r : r, k < 2 ? -r : r), new Rectangle(k * 11, 0, 11, 11), Color.White * a, 0f, new Vector2(5.5f), 2f, SpriteEffects.None, 0f);
            }
            sb.End();
            sb.Begin();

            // Name of the pick (or of the locked spot under the mouse) and the keys
            var font = ScreenManager.TitleFont;
            void Centered(string text, float y, Color color, float scale)
            {
                var size = font.MeasureString(text) * scale;
                sb.DrawString(font, text, new Vector2(427 - size.X / 2 + 2, y + 2), Color.Black * a, 0f, Vector2.Zero, scale, SpriteEffects.None, 0f);
                sb.DrawString(font, text, new Vector2(427 - size.X / 2, y), color * a, 0f, Vector2.Zero, scale, SpriteEffects.None, 0f);
            }
            void Text(string text, Vector2 at, Color color, float scale)
            {
                sb.DrawString(font, text, at + new Vector2(2), Color.Black * a, 0f, Vector2.Zero, scale, SpriteEffects.None, 0f);
                sb.DrawString(font, text, at, color * a, 0f, Vector2.Zero, scale, SpriteEffects.None, 0f);
            }
            Text("Map", new Vector2(24, 12), Color.Yellow, 0.7f);
            // Top right: the area you're on (or the mouse is over), its name in its color like a title
            var (sc, ss) = _hover ?? (_cave, _stop);
            int zone = sc == CaveZones.VoidCave ? CaveZones.VoidZone : sc;
            string name = CaveZones.Names[zone] + (ss > 0 ? "  -  " + CaveZones.Stops[sc][ss] : "");
            float nameScale = MathF.Min(0.6f, 520 / font.MeasureString(name).X);
            var nameSize = font.MeasureString(name) * nameScale;
            var glowColor = CaveZones.BarColors[zone];
            glowColor.A = 0;  // added light
            sb.Draw(_glow, new Vector2(830 - nameSize.X / 2, 18 + nameSize.Y / 2), null, glowColor * (0.45f + 0.1f * MathF.Sin(_time * 2)) * a, 0f, new Vector2(8), new Vector2(nameSize.X / 11, nameSize.Y / 8), SpriteEffects.None, 0f);  // soft glow behind the title
            Text(name, new Vector2(830 - nameSize.X, 18), CaveZones.BarColors[zone], nameScale);
            if (!CaveZones.Unlocked(sc)) Centered($"Beat the {CaveZones.Bosses[sc - 1]} to open this", 458, Color.LightGray, 0.3f);
            else if (!Open(sc, ss)) Centered("Reach this checkpoint first", 458, Color.LightGray, 0.3f);
            else
            {
                Hud.KeyLine(sb, ScreenManager.MenuFont, "", Controls.UsingPad ? "A" : "Enter", "pick", new Vector2(360, 456), 0.4f, Color.White, a);
                Hud.KeyLine(sb, ScreenManager.MenuFont, "", Controls.UsingPad ? "B" : "Esc", "back", new Vector2(494, 456), 0.4f, Color.White, a);
            }

            // Rock Back button like the other menus
            bool backHot = BackButton.Contains(VirtualMouse.GetState().Position);
            MenuButton.Draw(sb, _button, BackButton, MenuButton.Tint(backHot) * a, true, backHot);
            var backSize = _backFont.MeasureString("Back") * 0.5f;
            var backAt = new Vector2(BackButton.Center.X - backSize.X / 2, BackButton.Center.Y - backSize.Y / 2);
            sb.DrawString(_backFont, "Back", backAt + new Vector2(2), Color.Black * a, 0f, Vector2.Zero, 0.5f, SpriteEffects.None, 0f);
            sb.DrawString(_backFont, "Back", backAt, (backHot ? Color.Yellow : Color.White) * a, 0f, Vector2.Zero, 0.5f, SpriteEffects.None, 0f);
            sb.End();
        }

        private static int Icon(int cave) => cave == CaveZones.VoidCave ? 3 : cave;
        private readonly System.Collections.Generic.List<(int Cave, Vector2 At)> _bossAt = new();  // boss spots this frame, drawn sharp after the rest
        private static readonly Vector2[] Outline = { new(-2, 0), new(2, 0), new(0, -2), new(0, 2) };
        private float Lift(Vector2 p) => 2 + 2 * MathF.Sin(_time * 2.5f + p.X * 0.05f);  // each one bobs out of step

        // The boss's icon centered over its spot, floating a lil above it, black outline (gold once you've beaten it), a dark shape till it's reached
        private void DrawBoss(SpriteBatch sb, int cave, Vector2 p, float a)
        {
            bool lit = Open(cave, Spots[cave].Length - 1);
            var (src, scale) = Icons[Icon(cave)];
            var at = new Vector2(p.X, p.Y - 3 - Lift(p) - src.Height * scale / 2);
            var mid = new Vector2(src.Width / 2f, src.Height / 2f);
            var flip = cave == CaveZones.VoidCave ? SpriteEffects.FlipHorizontally : SpriteEffects.None;  // the golem faces left like on his bar
            foreach (var o in Outline)
                sb.Draw(_bossArt[Icon(cave)], at + o, src, (CaveZones.Beaten[cave] ? Color.Gold : Color.Black) * a, 0f, mid, scale, flip, 0f);
            sb.Draw(_bossArt[Icon(cave)], at, src, (lit ? Color.White : new Color(55, 55, 70)) * a, 0f, mid, scale, flip, 0f);
        }

        // Behind the islands: a deep void with the caves' colors drifting through it as big soft clouds, two layers of twinkling stars
        // sliding past (near ones quicker), and a shooting star every 6s
        private void DrawSky(SpriteBatch sb, float a)
        {
            static float Hash(float x) { x = MathF.Sin(x) * 43758.5453f; return x - MathF.Floor(x); }
            sb.Draw(_pixel, new Rectangle(0, 0, 854, 480), new Color(10, 13, 27) * a);
            var clouds = new[] { new Color(80, 140, 255), AreaColors[1], AreaColors[2], AreaColors[3] };
            for (int i = 0; i < 6; i++)
            {
                var at = new Vector2(427 + MathF.Sin(_time * 0.05f * (1 + i * 0.3f) + i * 2.1f) * 380, 240 + MathF.Cos(_time * 0.04f * (1 + i * 0.2f) + i * 1.3f) * 200);
                Hud.Glow(sb, at, new Vector2(460, 320), clouds[i % 4] * 0.13f * a);
            }
            for (int i = 0; i < 150; i++)
            {
                bool near = i % 4 == 0;
                float x = (Hash(i * 1.7f) * 854 - _time * (near ? 7 : 2.5f)) % 854;
                if (x < 0) x += 854;
                float y = Hash(i * 3.3f + 7) * 480, twinkle = 0.5f + 0.5f * MathF.Sin(_time * (1.5f + Hash(i + 0.5f) * 3) + i);
                sb.Draw(_pixel, new Rectangle((int)x, (int)y, near ? 2 : 1, near ? 2 : 1), Color.Lerp(Color.White, clouds[i % 4], 0.35f) * (near ? 0.85f : 0.55f) * twinkle * a);
            }
            int n = (int)(_time / 6);
            float k = (_time - n * 6) / 0.8f;
            if (k >= 1) return;
            var dir = Vector2.Normalize(new Vector2(-1, 0.45f));
            var head = new Vector2(250 + Hash(n * 9.1f) * 600, Hash(n * 4.7f) * 140) + dir * 420 * k;
            for (int t = 0; t < 12; t++)  // its tail fading out behind it
                sb.Draw(_pixel, new Rectangle((int)(head.X - dir.X * t * 5), (int)(head.Y - dir.Y * t * 5), 2, 2), Color.White * (1 - t / 12f) * MathF.Sin(MathHelper.Pi * k) * a);
        }

        // Cuts the map's flat navy background out: floods in from the edges over anything close to it, so the islands (even their dark bits) stay whole
        private static Texture2D CutOut(Texture2D map)
        {
            int w = map.Width, h = map.Height;
            var px = new Color[w * h];
            map.GetData(px);
            static bool Navy(Color c) => Math.Abs(c.R - 19) <= 12 && Math.Abs(c.G - 26) <= 12 && Math.Abs(c.B - 42) <= 12;
            var todo = new System.Collections.Generic.Stack<int>();
            for (int x = 0; x < w; x++) { todo.Push(x); todo.Push((h - 1) * w + x); }
            for (int y = 0; y < h; y++) { todo.Push(y * w); todo.Push(y * w + w - 1); }
            while (todo.Count > 0)
            {
                int i = todo.Pop();
                if (px[i].A == 0 || !Navy(px[i])) continue;
                px[i] = Color.Transparent;
                if (i % w > 0) todo.Push(i - 1);
                if (i % w < w - 1) todo.Push(i + 1);
                if (i >= w) todo.Push(i - w);
                if (i < w * (h - 1)) todo.Push(i + w);
            }
            System.Diagnostics.Debug.Assert(px[0].A == 0 && px[406 * w + 273].A > 0, "map cut out: corner gone, the blue cave's boss platform kept");
            var cut = new Texture2D(map.GraphicsDevice, w, h);
            cut.SetData(px);
            return cut;
        }

        // Little pole with a waving cloth on the platform
        private void DrawFlag(SpriteBatch sb, Vector2 p, Color color, float a)
        {
            sb.Draw(_pixel, new Rectangle((int)p.X - 1, (int)p.Y - 26, 2, 26), new Color(60, 60, 72) * a);
            for (int col = 0; col < 14; col += 2)
            {
                float wave = MathF.Sin(_time * 8 - col * 0.5f) * 1.5f * col / 14;
                sb.Draw(_pixel, new Rectangle((int)p.X + 1 + col, (int)(p.Y - 26 + wave), 2, 9), Color.Lerp(color, Color.Black, 0.2f + 0.15f * MathF.Sin(_time * 8 - col * 0.5f)) * a);
            }
        }

        // Padlock: dark body with a keyhole, arched shackle on top, black outline, bobbing a little over its spot
        private void DrawLock(SpriteBatch sb, Vector2 p, float a)
        {
            Ring(sb, p, 14, Color.Black * 0.6f * a);  // the shadow stays put on the platform
            int x = (int)p.X, y = (int)(p.Y - 2 + 2 * MathF.Sin(_time * 2.5f + p.X * 0.05f));  // each one floats out of step
            var metal = new Color(150, 150, 165);
            var parts = new[]
            {
                (new Rectangle(x - 6, y - 16, 2, 9), metal), (new Rectangle(x + 4, y - 16, 2, 9), metal), (new Rectangle(x - 5, y - 18, 10, 2), metal),
                (new Rectangle(x - 8, y - 8, 16, 12), new Color(90, 90, 105)),
            };
            foreach (var (r, _) in parts) { var o = r; o.Inflate(1, 1); sb.Draw(_pixel, o, Color.Black * a); }  // outline first so the pieces sit on it
            foreach (var (r, c) in parts) sb.Draw(_pixel, r, c * a);
            sb.Draw(_pixel, new Rectangle(x - 1, y - 5, 2, 5), Color.Black * a);  // keyhole
        }

        // Flat filled dot (the soft glow texture squashed onto the platform)
        private void Ring(SpriteBatch sb, Vector2 p, float r, Color c) =>
            sb.Draw(_glow, p, null, c, 0f, new Vector2(8), new Vector2(r / 8f, r / 13f), SpriteEffects.None, 0f);
    }
}
