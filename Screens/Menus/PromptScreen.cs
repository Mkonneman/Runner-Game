using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using Runner_Game.StateManagement;

namespace Runner_Game.Screens
{
    /// <summary>
    /// Two button question over whatever is underneath (equip it now? after a buy)
    /// </summary>
    public class PromptScreen : GameScreen
    {
        private readonly string _title, _line;
        private readonly string[] _labels;
        private readonly Action _yes, _no;
        private readonly Action _third;        // optional small button under the two (Don't show again)
        private Texture2D _pixel, _button;
        private int _choice;
        private MouseState _lastMouse;
        private Rectangle Button(int b) => b == 2 ? new Rectangle(327, 316, 200, 36) : new Rectangle(b == 0 ? 252 : 447, 250, 155, 48);
        private int ButtonCount => _third != null ? 3 : 2;

        public PromptScreen(string title, string line, string yesLabel, string noLabel, Action yes, Action no, string thirdLabel = null, Action third = null)
        {
            (_title, _line, _labels, _yes, _no, _third) = (title, line, new[] { yesLabel, noLabel, thirdLabel }, yes, no, third);
            IsPopup = true;
            TransitionOnTime = TimeSpan.FromSeconds(0.3);
            TransitionOffTime = TimeSpan.FromSeconds(0.2);
        }

        public override void Activate()
        {
            _pixel = new Texture2D(ScreenManager.GraphicsDevice, 1, 1);
            _pixel.SetData(new[] { Color.White });
            _button = ScreenManager.Game.Content.Load<Texture2D>("Images/Menu/button");
            _lastMouse = VirtualMouse.GetState();
        }

        public override void HandleInput(GameTime gameTime, InputState input)
        {
            int was = _choice;
            if (input.IsNewKeyPress(Keys.Left)) _choice = 0;
            if (input.IsNewKeyPress(Keys.Right)) _choice = 1;
            if (input.IsNewKeyPress(Keys.Down) && _third != null) _choice = 2;
            if (input.IsNewKeyPress(Keys.Up) && _choice == 2) _choice = 0;
            var mouse = VirtualMouse.GetState();
            bool click = mouse.LeftButton == ButtonState.Pressed && _lastMouse.LeftButton == ButtonState.Released;
            bool moved = mouse.Position != _lastMouse.Position;
            _lastMouse = mouse;
            bool choose = input.IsNewKeyPress(Keys.Enter);
            if (input.IsNewKeyPress(Keys.Escape)) { _choice = 1; choose = true; }  // Esc / B = the no button
            for (int b = 0; b < ButtonCount; b++)
                if (Button(b).Contains(mouse.Position)) { if (moved || click) _choice = b; if (click) choose = true; }
            if (_choice != was) Sfx.UiMove();
            if (!choose) return;

            if (_choice == 0) Sfx.UiPick(); else Sfx.UiBack();
            ExitScreen();
            (_choice == 0 ? _yes : _choice == 1 ? _no : _third)();
        }

        public override void Draw(GameTime gameTime)
        {
            var spriteBatch = ScreenManager.SpriteBatch;
            var viewport = ScreenManager.GraphicsDevice.Viewport;
            spriteBatch.Begin(samplerState: SamplerState.PointClamp);
            spriteBatch.Draw(_pixel, new Rectangle(0, 0, viewport.Width, viewport.Height), Color.Black * 0.6f * TransitionAlpha);
            // Its own crystal panel so it stands apart from the menu behind (wide enough for long item names)
            int w = (int)Math.Clamp(ScreenManager.BigFont.MeasureString(_title).X * 0.5f + 70, 470, viewport.Width - 20), bottom = ButtonCount == 3 ? 384 : 330;
            Hud.Frame(spriteBatch, new Rectangle(viewport.Width / 2 - w / 2, 74, w, bottom - 74), 18, Color.White * TransitionAlpha);
            DrawCentered(_title, 105, Color.OrangeRed, 0.5f, ScreenManager.BigFont);
            var font = ScreenManager.Game.Content.Load<SpriteFont>("Fonts/SettingsFont");  // Pixellari, reads cleaner than the body font here (content caches it)
            DrawCentered(_line, 180, Color.White, 0.46f, font);
            for (int b = 0; b < ButtonCount; b++)
            {
                var rect = Button(b);
                bool quiet = b == 2;  // the third one is small and quiet
                float scale = quiet ? 0.32f : 0.42f;
                MenuButton.Draw(spriteBatch, _button, rect, MenuButton.Tint(_choice == b) * (quiet && _choice != 2 ? 0.7f : 1f) * TransitionAlpha);
                var size = font.MeasureString(_labels[b]) * scale;
                Shadowed(_labels[b], new Vector2(rect.Center.X - size.X / 2, rect.Center.Y - size.Y / 2), _choice == b ? Color.Yellow : quiet ? Color.LightGray : Color.White, scale, font);
            }
            spriteBatch.End();
        }

        private void DrawCentered(string text, float y, Color color, float scale, SpriteFont font)
        {
            float scaleFit = MathF.Min(scale, (ScreenManager.GraphicsDevice.Viewport.Width - 60) / font.MeasureString(text).X);
            var size = font.MeasureString(text) * scaleFit;
            Shadowed(text, new Vector2(ScreenManager.GraphicsDevice.Viewport.Width / 2 - size.X / 2, y), color, scaleFit, font);
        }

        private void Shadowed(string text, Vector2 position, Color color, float scale, SpriteFont font)
        {
            ScreenManager.SpriteBatch.DrawString(font, text, MenuButton.TextPos(position) + new Vector2(2), Color.Black * TransitionAlpha, 0f, Vector2.Zero, MenuButton.TextScale(position, scale), SpriteEffects.None, 0f);
            ScreenManager.SpriteBatch.DrawString(font, text, MenuButton.TextPos(position), color * TransitionAlpha, 0f, Vector2.Zero, MenuButton.TextScale(position, scale), SpriteEffects.None, 0f);
        }
    }
}
