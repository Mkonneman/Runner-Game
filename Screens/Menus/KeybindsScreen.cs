using System;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using Runner_Game.StateManagement;

namespace Runner_Game.Screens
{
    /// <summary>
    /// Controls from Settings, same framed look: pick an action and press a new key for it, the pad buttons show as icons
    /// </summary>
    public class KeybindsScreen : GameScreen
    {
        private Texture2D _pixel;
        private Texture2D _button;
        private MouseState _lastMouse;

        private static readonly string[] Names = { "Move left", "Move right", "Jump", "Ability", "Smash" };  // Heal moved to the Heal Locket ability
        private static readonly string[][] PadIcons = { new[] { "Left", "LS" }, new[] { "Right", "LS" }, new[] { "A" }, new[] { "X", "LT" }, new[] { "B", "RT" } };  // same as Controls.PadButtons
        private static readonly Rectangle Panel = new Rectangle(8, 4, 838, 472);  // same crystal frame as settings
        private static readonly string[] ColumnNames = { "Action", "Keyboard", "Controller" };
        private static readonly int[] ColumnX = { 157, 387, 547 }, ColumnW = { 220, 150, 150 };
        private const int RowY = 116;
        private const int RowSpacing = 42;
        private const float IconH = 24;
        private static readonly Rectangle DefaultsButton = new Rectangle(257, 372, 160, 40);
        private static readonly Rectangle BackButton = new Rectangle(437, 372, 160, 40);
        private SpriteFont _font;
        private int DefaultsRow => Names.Length;
        private int BackRow => Names.Length + 1;
        private int _selected;
        private bool _waiting;   // true while it's waiting for you to press the new key
        private string _note;    // why the key you just pressed didn't take

        public KeybindsScreen()
        {
            IsPopup = true;
            TransitionOnTime = TimeSpan.FromSeconds(0.2);
            TransitionOffTime = TimeSpan.FromSeconds(0.2);
        }

        public override void Activate()
        {
            _pixel = new Texture2D(ScreenManager.GraphicsDevice, 1, 1);
            _pixel.SetData(new[] { Color.White });
            _button = ScreenManager.Game.Content.Load<Texture2D>("Images/Menu/button");  // same stone button as the title
            _font = ScreenManager.Game.Content.Load<SpriteFont>("Fonts/SettingsFont");  // same as the settings rows
            _lastMouse = VirtualMouse.GetState();
        }

        private static Rectangle RowRectangle(int row) => new Rectangle(ColumnX[0], RowY + row * RowSpacing, ColumnX[2] + ColumnW[2] - ColumnX[0], 36);

        public override void HandleInput(GameTime gameTime, InputState input)
        {
            var mouse = VirtualMouse.GetState();
            bool click = mouse.LeftButton == ButtonState.Pressed && _lastMouse.LeftButton == ButtonState.Released;
            bool moved = mouse.Position != _lastMouse.Position;
            _lastMouse = mouse;

            // Waiting for a key, the first new key pressed becomes the bind (Esc cancels)
            if (_waiting)
            {
                var pressed = input.CurrentKeyboardState.GetPressedKeys().FirstOrDefault(k => input.LastKeyboardState.IsKeyUp(k));
                if (input.IsNewKeyPress(Keys.Escape) || click) { _waiting = false; _note = null; }
                else if (pressed != Keys.None && Controls.Reserved(pressed) is string use) { _note = $"{Controls.KeyName(pressed)} is for {use}, pick another key"; Sfx.UiBack(); }  // keeps waiting
                else if (pressed != Keys.None)
                {
                    Controls.Bind((PlayerAction)_selected, pressed);
                    _waiting = false; _note = null;
                    Sfx.UiPick();
                }
                return;
            }

            // Defaults and Back sit side by side, so Left/Right hops between them and Up goes back to the list
            int was = _selected;
            bool bottom = _selected >= DefaultsRow;
            if (input.IsNewKeyPress(Keys.Up) || input.IsNewKeyPress(Keys.W)) _selected = bottom ? Names.Length - 1 : Math.Max(_selected - 1, 0);
            else if ((input.IsNewKeyPress(Keys.Down) || input.IsNewKeyPress(Keys.S)) && !bottom) _selected++;
            if (bottom && (input.IsNewKeyPress(Keys.Left) || input.IsNewKeyPress(Keys.A))) _selected = DefaultsRow;
            if (bottom && (input.IsNewKeyPress(Keys.Right) || input.IsNewKeyPress(Keys.D))) _selected = BackRow;
            bool choose = input.IsNewKeyPress(Keys.Enter);
            bool back = input.IsNewKeyPress(Keys.Escape) || input.IsNewButtonPress(Buttons.Back);

            for (int i = 0; i < Names.Length; i++)
            {
                if (!RowRectangle(i).Contains(mouse.Position)) continue;
                if (moved) _selected = i;
                if (click) { _selected = i; choose = true; }
            }
            if (DefaultsButton.Contains(mouse.Position)) { if (moved) _selected = DefaultsRow; if (click) { _selected = DefaultsRow; choose = true; } }
            if (BackButton.Contains(mouse.Position)) { if (moved) _selected = BackRow; if (click) { _selected = BackRow; choose = true; } }

            if (_selected != was) Sfx.UiMove();
            if (choose)
            {
                if (_selected < Names.Length || _selected == DefaultsRow) Sfx.UiPick();
                if (_selected < Names.Length) _waiting = true;
                else if (_selected == DefaultsRow) Controls.ResetToDefaults();
                else back = true;
            }

            if (back)
            {
                SaveSystem.Save();  // binds stick around next time
                Sfx.UiBack();
                ExitScreen();
            }
        }

        public override void Draw(GameTime gameTime)
        {
            var spriteBatch = ScreenManager.SpriteBatch;
            var viewport = ScreenManager.GraphicsDevice.Viewport;
            spriteBatch.Begin(samplerState: SamplerState.PointClamp);

            // Dark over settings, the crystal frame, the title, then gold headers with a line under each (like settings)
            spriteBatch.Draw(_pixel, new Rectangle(0, 0, viewport.Width, viewport.Height), Color.Black * 0.75f * TransitionAlpha);
            Hud.Frame(spriteBatch, Panel, 20, Color.White * TransitionAlpha);
            DrawText("Controls", new Vector2(427 - ScreenManager.TitleFont.MeasureString("Controls").X * 0.425f, 22), Color.Yellow, 0.85f, ScreenManager.TitleFont);
            for (int c = 0; c < ColumnNames.Length; c++)
            {
                DrawText(ColumnNames[c], new Vector2(ColumnX[c] + ColumnW[c] / 2f - _font.MeasureString(ColumnNames[c]).X * 0.25f, 72), Color.Gold, 0.5f, _font);
                spriteBatch.Draw(_pixel, new Rectangle(ColumnX[c], 96, ColumnW[c] - 10, 2), Color.Gold * 0.5f * TransitionAlpha);
            }

            for (int i = 0; i < Names.Length; i++)
            {
                bool selected = i == _selected;
                var row = RowRectangle(i);
                if (selected) spriteBatch.Draw(_pixel, row, (_waiting ? new Color(110, 80, 20) : new Color(30, 90, 60)) * 0.85f * TransitionAlpha);
                DrawText(Names[i], new Vector2(row.X + 12, row.Y + 8), selected ? Color.Yellow : Color.White, 0.48f, _font);
                float mid = row.Center.Y;
                if (selected && _waiting) DrawText("Press a key...", new Vector2(ColumnX[1] + ColumnW[1] / 2f - _font.MeasureString("Press a key...").X * 0.2f, row.Y + 10), Color.Cyan, 0.4f, _font);
                else Hud.KeyCap(spriteBatch, _font, Controls.KeyName(Controls.Bindings[i]), new Vector2(ColumnX[1] + ColumnW[1] / 2f - 5, mid), TransitionAlpha, IconH);

                // Pad buttons as icons with a slash between, centered in their column
                var icons = PadIcons[i];
                float gap = 18, total = icons.Sum(n => Hud.PadKeyWidth(_font, n, IconH)) + gap * (icons.Length - 1);
                float x = ColumnX[2] + ColumnW[2] / 2f - 5 - total / 2;
                for (int k = 0; k < icons.Length; k++)
                {
                    float w = Hud.PadKeyWidth(_font, icons[k], IconH);
                    Hud.PadKey(spriteBatch, _font, icons[k], new Vector2(x + w / 2, mid), TransitionAlpha, IconH);
                    x += w;
                    if (k < icons.Length - 1) { DrawText("/", new Vector2(x + gap / 2 - 3, row.Y + 9), Color.Gray, 0.4f, _font); x += gap; }
                }
            }
            string hint = !_waiting ? "Enter or click a row to change its key" : _note ?? (Controls.UsingPad ? "Press the new key, B cancels" : "Press the new key, Esc cancels");
            DrawText(hint, new Vector2(427 - _font.MeasureString(hint).X * 0.17f, 338), _waiting && _note != null ? Color.Orange : Color.Gray, 0.34f, _font);

            DrawButton(DefaultsButton, "Defaults", _selected == DefaultsRow);
            DrawButton(BackButton, "Back", _selected == BackRow);
            spriteBatch.End();
        }

        private void DrawButton(Rectangle button, string label, bool selected)
        {
            MenuButton.Draw(ScreenManager.SpriteBatch, _button, button, MenuButton.Tint(selected) * TransitionAlpha);
            var size = ScreenManager.MenuFont.MeasureString(label) * 0.5f;
            DrawText(label, new Vector2(button.Center.X - size.X / 2, button.Center.Y - size.Y / 2), selected ? Color.Yellow : Color.White, 0.5f);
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
