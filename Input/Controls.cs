using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;

namespace Runner_Game
{
    /// <summary>
    /// Everything the player can do in a run (append new ones at the end so old saves still line up)
    /// </summary>
    public enum PlayerAction { Left, Right, Jump, Dash, Smash, Heal }

    /// <summary>
    /// Rebindable keys plus controller buttons for every action, the Runner and GameplayScreen both ask this instead of the keyboard
    /// </summary>
    public static class Controls
    {
        public static readonly Keys[] DefaultKeys = { Keys.Left, Keys.Right, Keys.Up, Keys.LeftShift, Keys.Down, Keys.H };
        private static readonly Keys[] OldDefaultKeys = { Keys.A, Keys.D, Keys.Space, Keys.LeftShift, Keys.S, Keys.H };  // what the first version had

        // The key picked in the Controls menu for each action
        public static Keys[] Bindings { get; private set; } = (Keys[])DefaultKeys.Clone();


        // Controller buttons (not rebindable)
        private static readonly Buttons[][] PadButtons =
        {
            new[] { Buttons.DPadLeft, Buttons.LeftThumbstickLeft },
            new[] { Buttons.DPadRight, Buttons.LeftThumbstickRight },
            new[] { Buttons.A },
            new[] { Buttons.X, Buttons.LeftTrigger },
            new[] { Buttons.B, Buttons.RightTrigger },
            new[] { Buttons.Y },
        };
        private static readonly string[] PadNames = { "Left", "Right", "A", "X", "B", "Y" };

        private static KeyboardState _keyboard, _lastKeyboard;
        private static GamePadState _pad, _lastPad;
        private static Point _lastMousePosition;

        /// <summary>
        /// Reads the keyboard and controller once a frame (InputState calls this)
        /// </summary>
        public static void Update()
        {
            _lastKeyboard = _keyboard;
            _lastPad = _pad;
            _keyboard = Keyboard.GetState();
            _pad = GamePad.GetState(PlayerIndex.One);

            // Whatever got touched last wins, so the button prompts flip back and forth (oooh fancy)
            bool padTouched = _pad.IsConnected && (_pad.Buttons != default(GamePadButtons) || _pad.DPad != default(GamePadDPad)
                || _pad.ThumbSticks.Left.Length() > 0.3f || _pad.ThumbSticks.Right.Length() > 0.3f || _pad.Triggers.Left > 0.3f || _pad.Triggers.Right > 0.3f);
            var mouse = Mouse.GetState();
            bool mouseTouched = mouse.Position != _lastMousePosition || mouse.LeftButton == ButtonState.Pressed;
            _lastMousePosition = mouse.Position;
            // The two item slots show the triggers until X / B get used, then flip back on a trigger press
            if (_pad.IsButtonDown(Buttons.X) || _pad.IsButtonDown(Buttons.B)) _faceSlots = true;
            else if (_pad.Triggers.Left > 0.3f || _pad.Triggers.Right > 0.3f) _faceSlots = false;
            if (padTouched) _usingPad = true;
            else if (_keyboard.GetPressedKeyCount() > 0 || mouseTouched || !_pad.IsConnected) _usingPad = false;
        }

        // True when the controller was the last thing used (prompts show Xbox buttons)
        public static bool UsingPad => _usingPad || Settings.PadUi;
        private static bool _usingPad, _faceSlots;

        /// <summary>
        /// True while the action is held
        /// </summary>
        public static bool IsDown(PlayerAction action) => Held(action, _keyboard, _pad);

        /// <summary>
        /// True only on the frame the action gets pressed
        /// </summary>
        public static bool IsPressed(PlayerAction action) => Held(action, _keyboard, _pad) && !Held(action, _lastKeyboard, _lastPad);

        private static bool Held(PlayerAction action, KeyboardState keyboard, GamePadState pad)
        {
            int i = (int)action;
            if (keyboard.IsKeyDown(Bindings[i])) return true;
            foreach (var button in PadButtons[i])
                if (pad.IsButtonDown(button)) return true;
            return false;
        }

        // Keys the game already uses mid run, binding one would pause / toggle stuff every time you pressed it
        public static string Reserved(Keys key) => key switch { Keys.Escape or Keys.P => "pause", Keys.F3 => "the fps counter", Keys.F11 => "fullscreen", _ => null };

        /// <summary>
        /// Binds a key, if another action already had it they just swap (no doubled up keys)
        /// </summary>
        public static void Bind(PlayerAction action, Keys key)
        {
            if (key == Keys.None || Reserved(key) != null) return;
            int other = Array.IndexOf(Bindings, key);
            if (other >= 0) Bindings[other] = Bindings[(int)action];
            Bindings[(int)action] = key;
        }

        public static void ResetToDefaults() => Bindings = (Keys[])DefaultKeys.Clone();

        /// <summary>
        /// Loads saved key names, anything missing or broken stays default
        /// </summary>
        public static void Load(string[] names)
        {
            ResetToDefaults();
            if (names == null) return;
            for (int i = 0; i < Math.Min(names.Length, Bindings.Length); i++)
                if (Enum.TryParse(names[i], out Keys key) && Enum.IsDefined(key) && key != Keys.None && Reserved(key) == null) Bindings[i] = key;
            // Saves from before the arrow key defaults just get the new defaults, same for a messed up save with one key on two actions
            if (Bindings.AsSpan().SequenceEqual(OldDefaultKeys) || Array.Exists(Bindings, k => Array.IndexOf(Bindings, k) != Array.LastIndexOf(Bindings, k))) ResetToDefaults();
        }

        public static string[] Save() => Array.ConvertAll(Bindings, k => k.ToString());

        // Quick test of binding, saving and loading (the smoke test runs it, throws if anything's off). Puts your keys back after
        public static void SelfCheck()
        {
            var keep = Bindings;
            static void Check(bool ok, string what) { if (!ok) throw new InvalidOperationException("Controls check failed: " + what); }
            static Keys Key(PlayerAction a) => Bindings[(int)a];
            try
            {
                ResetToDefaults();
                Bind(PlayerAction.Jump, Keys.Down);  // Smash had Down, they swap
                Check(Key(PlayerAction.Jump) == Keys.Down && Key(PlayerAction.Smash) == Keys.Up, "swap");
                foreach (var k in new[] { Keys.P, Keys.F3, Keys.F11, Keys.Escape, Keys.None }) Bind(PlayerAction.Jump, k);
                Check(Key(PlayerAction.Jump) == Keys.Down, "reserved keys");
                Bind(PlayerAction.Dash, Keys.Space);
                var saved = Save();
                Load(saved);
                Check(Key(PlayerAction.Dash) == Keys.Space && Key(PlayerAction.Jump) == Keys.Down && Key(PlayerAction.Smash) == Keys.Up, "save / load");
                Load(new[] { "Left", "Left", "Up", "LeftShift", "Down", "H" });
                Check(Bindings.AsSpan().SequenceEqual(DefaultKeys), "doubled key save");
                Load(new[] { "999", "P", "Banana" });
                Check(Bindings.AsSpan().SequenceEqual(DefaultKeys), "junk save");
                Load(Array.ConvertAll(OldDefaultKeys, k => k.ToString()));
                Check(Bindings.AsSpan().SequenceEqual(DefaultKeys), "old defaults");
                Load(null);
                Check(Bindings.AsSpan().SequenceEqual(DefaultKeys), "no save");
                Check(KeyName(Keys.OemOpenBrackets) == "[" && KeyName(Keys.NumPad4) == "Num 4" && KeyName(Keys.LeftShift) == "Shift" && KeyName(Keys.D1) == "1" && KeyName(Keys.Q) == "Q", "key names");
            }
            finally { Bindings = keep; }
        }

        /// <summary>
        /// Short name for the HUD, shows the controller button when one is plugged in
        /// </summary>
        public static string Label(PlayerAction action) => !UsingPad ? KeyName(Bindings[(int)action])
            : _faceSlots || (int)action is not (3 or 4) ? PadNames[(int)action] : (int)action == 3 ? "LT" : "RT";

        // LeftShift -> Shift, D1 -> 1, OemComma -> , etc (oooh much nicer to read, and the long ones fit on a key cap)
        public static string KeyName(Keys key)
        {
            string symbol = key switch
            {
                Keys.OemComma => ",", Keys.OemPeriod => ".", Keys.OemQuestion => "/", Keys.OemSemicolon => ";", Keys.OemQuotes => "'",
                Keys.OemOpenBrackets => "[", Keys.OemCloseBrackets => "]", Keys.OemPipe or Keys.OemBackslash => "\\", Keys.OemMinus => "-", Keys.OemPlus => "=", Keys.OemTilde => "`",
                Keys.Back => "Bksp", Keys.CapsLock => "Caps", Keys.PageUp => "PgUp", Keys.PageDown => "PgDn", Keys.Insert => "Ins", Keys.Delete => "Del",
                Keys.Multiply => "Num *", Keys.Add => "Num +", Keys.Subtract => "Num -", Keys.Divide => "Num /", Keys.Decimal => "Num .",
                >= Keys.NumPad0 and <= Keys.NumPad9 => "Num " + (key - Keys.NumPad0),
                _ => null,
            };
            if (symbol != null) return symbol;
            string name = key.ToString();
            if (name.StartsWith("Left") && name.Length > 4) name = name[4..];
            else if (name.StartsWith("Right") && name.Length > 5) name = name[5..];
            if (name.Length == 2 && name[0] == 'D' && char.IsDigit(name[1])) name = name[1..];
            return name;
        }
    }
}
