using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using Microsoft.Xna.Framework.Media;
using Runner_Game.StateManagement;

namespace Runner_Game.Screens
{
    /// <summary>
    /// Rolls after the golem goes down: thank you, then everyone whose work is in the game. Skip any time
    /// </summary>
    public class CreditsScreen : GameScreen
    {
        // Only work tied to a person (ASSETS.md has the full list, AI tools and all)
        private static readonly (string Head, (string Name, string Work)[] People)[] Sections =
        {
            ("Music", new[] { ("Gian Hill", "Court Death, Plunder") }),
            ("Art", new[]
            {
                ("Maxwell Konneman", "Logo, button icons, map and boss art"),
                ("Drasnus", "Platformer Hero Pack"),
                ("Kronovi", "Mecha-stone Golem"),
                ("PixelFantasy", "Pixel Fantasy Caves"),
                ("Raou", "Dungeon Sidescroller tileset"),
                ("Elthen's Pixel Art Shop", "Bat Sprite Pack"),
                ("NedoKontent", "UI: Wooden Controls"),
                ("artistworld", "AW VFX Mega Pack"),
                ("mrgolddevk4", "Pixel Ice VFX Pack"),
                ("Frakassets", "Free Magic Effects (CC BY 4.0)"),
            }),
            ("Sound", new[]
            {
                ("mOsh", "Ultimate 8BIT SFX Library Vol 1"),
                ("Diablo Luna", "16bits Monster Growls Pack"),
            }),
            ("Fonts", new[]
            {
                ("Hewett Tsoi", "Alagard"),
                ("Brian Kent", "Upheaval"),
                ("Stefie Justprince", "Pixelify Sans"),
                ("Jayvee Enaguas", "Pixel Operator"),
                ("Daniel Linssen", "m5x7"),
                ("Zacchary Dempsey-Plante", "Pixellari"),
            }),
        };

        private const float Speed = 45f, NoSkip = 1f;  // first second ignores input so a held jump doesn't skip it
        private static readonly Rectangle SkipButton = new(722, 430, 112, 36);
        private Texture2D _pixel, _button, _logo;
        private MouseState _lastMouse;
        private float _scroll, _age, _height = float.MaxValue;  // height gets measured on the first draw
        private SpriteFont Font => ScreenManager.Game.Content.Load<SpriteFont>("Fonts/SettingsFont");

        public CreditsScreen()
        {
            TransitionOnTime = TimeSpan.FromSeconds(0.3);
            TransitionOffTime = TimeSpan.FromSeconds(0.3);
        }

        public override void Activate()
        {
            var content = ScreenManager.Game.Content;
            _pixel = new Texture2D(ScreenManager.GraphicsDevice, 1, 1);
            _pixel.SetData(new[] { Color.White });
            _button = content.Load<Texture2D>("Images/Menu/button");
            _logo = content.Load<Texture2D>("Images/Menu/logo");
            _lastMouse = VirtualMouse.GetState();
            Music.Play(content.Load<Song>("Audio/Music/title_screen"), 2f);  // the title keeps it going after
            Iris.Center = new Vector2(427, 240);
            Iris.Start();  // the arena left it shut
        }

        public override void Update(GameTime gameTime, bool otherScreenHasFocus, bool coveredByOtherScreen)
        {
            base.Update(gameTime, otherScreenHasFocus, coveredByOtherScreen);
            float dt = (float)gameTime.ElapsedGameTime.TotalSeconds;
            _age += dt;
            _scroll += Speed * dt;
            if (_scroll > _height + 480 && !IsExiting) ExitScreen();  // all of it's gone off the top
        }

        public override void HandleInput(GameTime gameTime, InputState input)
        {
            var mouse = VirtualMouse.GetState();
            bool click = mouse.LeftButton == ButtonState.Pressed && _lastMouse.LeftButton == ButtonState.Released && SkipButton.Contains(mouse.Position);
            _lastMouse = mouse;
            if (_age < NoSkip || IsExiting) return;
            if (click || input.IsNewKeyPress(Keys.Escape) || input.IsNewKeyPress(Keys.Enter) || input.IsNewButtonPress(Buttons.Start) || input.IsNewButtonPress(Buttons.Back))
            {
                Sfx.UiPick();
                MenuButton.Trigger(SkipButton);
                ExitScreen();
            }
        }

        public override void Draw(GameTime gameTime)
        {
            var sb = ScreenManager.SpriteBatch;
            float a = TransitionAlpha;
            sb.Begin(samplerState: SamplerState.PointClamp);
            sb.Draw(_pixel, new Rectangle(0, 0, 854, 480), new Color(10, 20, 30) * a);

            float top = 480 - _scroll, y = top;
            sb.Draw(_logo, new Vector2(427 - _logo.Width / 2, MathF.Round(y)), Color.White * a * Edge(y + _logo.Height / 2));
            y += _logo.Height + 10;
            y = Line("Thank you for playing!", y, Color.Gold, 0.75f, ScreenManager.TitleFont) + 70;
            foreach (var (head, people) in Sections)
            {
                y = Line(head, y, Color.Yellow, 0.55f, ScreenManager.TitleFont) + 12;
                foreach (var (name, work) in people)
                {
                    y = Line(name, y, Color.White, 0.42f, Font);
                    y = Line(work, y, Color.Gray, 0.3f, Font) + 14;
                }
                y += 40;
            }
            _height = y - top;

            bool hover = SkipButton.Contains(VirtualMouse.GetState().Position);
            MenuButton.Draw(sb, _button, SkipButton, MenuButton.Tint(hover) * a);
            var size = Font.MeasureString("Skip") * 0.5f;
            var at = new Vector2(SkipButton.Center.X - size.X / 2, SkipButton.Center.Y - size.Y / 2);
            sb.DrawString(Font, "Skip", MenuButton.TextPos(at), (hover ? Color.Yellow : Color.White) * a, 0f, Vector2.Zero, MenuButton.TextScale(at, 0.5f), SpriteEffects.None, 0f);
            sb.End();
        }

        // Centered line with a drop shadow, returns the y under it
        private float Line(string text, float y, Color color, float scale, SpriteFont font)
        {
            var size = font.MeasureString(text) * scale;
            var at = new Vector2(MathF.Round(427 - size.X / 2), MathF.Round(y));
            float a = TransitionAlpha * Edge(y + size.Y / 2);
            var sb = ScreenManager.SpriteBatch;
            sb.DrawString(font, text, at + new Vector2(2), Color.Black * a, 0f, Vector2.Zero, scale, SpriteEffects.None, 0f);
            sb.DrawString(font, text, at, color * a, 0f, Vector2.Zero, scale, SpriteEffects.None, 0f);
            return y + size.Y;
        }

        private static float Edge(float y) => MathHelper.Clamp(MathF.Min(y, 480 - y) / 50f, 0, 1);  // fades in at the bottom, out at the top
    }
}
