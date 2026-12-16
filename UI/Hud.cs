using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Runner_Game
{
    /// <summary>
    /// Rounded bars for the HUD (pill shapes with a soft glow), made from a circle and a soft dot built on first use
    /// </summary>
    public static class Hud
    {
        private static Texture2D _circle, _soft;
        private static Texture2D _panel;  // crystal frame art

        public static void Load(Microsoft.Xna.Framework.Content.ContentManager content)
        {
            _panel = content.Load<Texture2D>("Images/Menu/upgrade_panel");
            _keys = content.Load<Texture2D>("Images/HUD/key_prompts");
            var px = new Color[_keys.Width * _keys.Height];  // all white copy of the sheet, drawn around each key as its outline
            _keys.GetData(px);
            for (int i = 0; i < px.Length; i++) px[i] = new Color(px[i].A, px[i].A, px[i].A, px[i].A);
            _keysWhite = new Texture2D(_keys.GraphicsDevice, _keys.Width, _keys.Height);
            _keysWhite.SetData(px);
            _tray = content.Load<Texture2D>("Images/HUD/ability_tray");
            _keyFont = content.Load<SpriteFont>("Fonts/KeyFont");  // plain bold Arial, the pixel fonts mush up this small
        }

        // ---- Stone tray in the top right the ability (left slot) and weapon (right slot) buttons sit in
        private static Texture2D _tray;
        private static SpriteFont _keyFont;  // every key / button prompt uses this one
        public const int TrayIcon = 40;      // buttons in the tray are this big
        public static Vector2 TrayAt(int screenWidth) => new Vector2(screenWidth - (_tray?.Width ?? 138) - 2, 2);  // snug in the top right corner
        public static Vector2 TraySlot(Vector2 tray, int slot) => tray + new Vector2(slot == 0 ? 22 : 78, 22);  // centered in the tray art's two windows
        public static void DrawTray(SpriteBatch spriteBatch, Vector2 tray, float alpha)
        {
            if (_tray != null) spriteBatch.Draw(_tray, tray, new Color(120, 120, 135) * alpha);  // tinted darker so the buttons pop
        }

        // ---- Button icons. Keyboard keys are little square keycaps, pad buttons look like the pad you're holding

        // PlayStation pads get the shapes and L1 / R2 names, everything else gets the Xbox letters
        public static bool PlayStation
        {
            get
            {
                if (Settings.PadUi) return false;  // testing forces the Xbox look
                string name = Microsoft.Xna.Framework.Input.GamePad.GetCapabilities(PlayerIndex.One).DisplayName?.ToUpperInvariant() ?? "";
                return name.Contains("PS3") || name.Contains("PS4") || name.Contains("PS5") || name.Contains("DUAL") || name.Contains("PLAYSTATION") || name.Contains("SONY") || name.Contains("WIRELESS CONTROLLER");
            }
        }

        // Every key and pad button comes off one 16px sheet (NedoKontent Wooden Controls, tinted dark blue)
        private static Texture2D _keys, _keysWhite;
        private static readonly Dictionary<string, Rectangle> KeyArt = new()
        {
            ["Left"] = new(16, 32, 16, 16), ["Right"] = new(32, 32, 16, 16), ["Up"] = new(16, 48, 16, 16), ["Down"] = new(32, 48, 16, 16),
            ["PS_A"] = new(16, 80, 16, 16), ["PS_Y"] = new(32, 80, 16, 16), ["PS_X"] = new(16, 96, 16, 16), ["PS_B"] = new(32, 96, 16, 16),
            ["X"] = new(16, 112, 16, 16), ["Y"] = new(32, 112, 16, 16), ["B"] = new(16, 128, 16, 16), ["A"] = new(32, 128, 16, 16),
            ["L1"] = new(16, 144, 32, 16), ["R1"] = new(16, 160, 32, 16), ["L2"] = new(16, 176, 32, 16), ["R2"] = new(16, 192, 32, 16),
            ["DLeft"] = new(16, 208, 16, 16), ["DRight"] = new(32, 208, 16, 16), ["DUp"] = new(16, 224, 16, 16), ["DDown"] = new(32, 224, 16, 16),
            ["Back"] = new(96, 80, 31, 16), ["Start"] = new(96, 96, 31, 16), ["Space"] = new(96, 112, 31, 16), ["Escape"] = new(96, 128, 31, 16),
            ["Tab"] = new(96, 144, 31, 16), ["Alt"] = new(96, 160, 31, 16), ["Shift"] = new(96, 176, 31, 16),
            ["L3"] = new(193, 208, 13, 16), ["R3"] = new(193, 240, 13, 16),
            ["Blank"] = new(256, 80, 16, 16), ["BlankWide"] = new(176, 80, 31, 16),
        };
        private static Rectangle? KeyboardArt(string label) => label switch
        {
            "Up" or "Down" or "Left" or "Right" => KeyArt[label],
            _ => null,  // the rest are blank keys with the name in white (the sheet's 6px letters were too small to read)
        };
        private static Rectangle? PadArt(string label) => label switch
        {
            "A" or "B" or "X" or "Y" => KeyArt[(PlayStation ? "PS_" : "") + label],
            "LS" or "L3" => KeyArt["L3"], "RS" or "R3" => KeyArt["R3"],  // bumpers, triggers, Start / Back get blank keys with white names
            "Up" or "Down" or "Left" or "Right" => KeyArt["D" + label],
            _ => null,
        };

        // Xbox name -> what this pad calls it
        public static string PadLabel(string label) => !PlayStation ? label : label switch { "LB" => "L1", "RB" => "R1", "LT" => "L2", "RT" => "R2", "Start" => "Options", _ => label };

        private static float KeyTextScale(SpriteFont font, float h) => h * 0.55f / (_keyFont ?? font).MeasureString("A").Y;

        // How wide a button icon is at this height (art keeps its shape, blank keys grow to fit the name)
        private static float ArtWidth(Rectangle? art, string text, SpriteFont font, float h) =>
            art is Rectangle r ? r.Width * h / 16
            : text.Length <= 1 ? h
            : MathF.Max(h * 31 / 16, (_keyFont ?? font).MeasureString(text).X * KeyTextScale(font, h) + h * 0.8f);
        public static float KeyCapWidth(SpriteFont font, string label, float h) => ArtWidth(KeyboardArt(label), label, font, h);
        public static float KeyWidth(SpriteFont font, string label, float h) =>
            !Controls.UsingPad ? KeyCapWidth(font, label, h) : ArtWidth(PadArt(label), PadLabel(label), font, h);

        public static void Key(SpriteBatch spriteBatch, SpriteFont font, string label, Vector2 center, float alpha, float h = 18)
        {
            if (!Controls.UsingPad) KeyCap(spriteBatch, font, label, center, alpha, h);
            else DrawKey(spriteBatch, font, PadArt(label), PadLabel(label), center, alpha, h, Held(label, true));
        }

        // Always the pad's button art, even on keyboard (the controls screen shows both)
        public static void PadKey(SpriteBatch spriteBatch, SpriteFont font, string label, Vector2 center, float alpha, float h = 18) =>
            DrawKey(spriteBatch, font, PadArt(label), PadLabel(label), center, alpha, h, Held(label, true));
        public static float PadKeyWidth(SpriteFont font, string label, float h) => ArtWidth(PadArt(label), PadLabel(label), font, h);

        // Keyboard key
        public static void KeyCap(SpriteBatch spriteBatch, SpriteFont font, string label, Vector2 center, float alpha, float h = 18) =>
            DrawKey(spriteBatch, font, KeyboardArt(label), label, center, alpha, h, Held(label, false));

        // Is that key / pad button down right now (the icon squishes while it is)
        private static bool Held(string label, bool pad)
        {
            if (!pad)
            {
                foreach (var k in Microsoft.Xna.Framework.Input.Keyboard.GetState().GetPressedKeys())
                    if (Controls.KeyName(k) == label || (label == "Esc" && k == Microsoft.Xna.Framework.Input.Keys.Escape)) return true;
                return false;
            }
            var b = label switch
            {
                "A" => Microsoft.Xna.Framework.Input.Buttons.A, "B" => Microsoft.Xna.Framework.Input.Buttons.B, "X" => Microsoft.Xna.Framework.Input.Buttons.X, "Y" => Microsoft.Xna.Framework.Input.Buttons.Y,
                "LB" => Microsoft.Xna.Framework.Input.Buttons.LeftShoulder, "RB" => Microsoft.Xna.Framework.Input.Buttons.RightShoulder,
                "LT" => Microsoft.Xna.Framework.Input.Buttons.LeftTrigger, "RT" => Microsoft.Xna.Framework.Input.Buttons.RightTrigger,
                "Start" => Microsoft.Xna.Framework.Input.Buttons.Start, "Back" => Microsoft.Xna.Framework.Input.Buttons.Back,
                "LS" => Microsoft.Xna.Framework.Input.Buttons.LeftStick, "RS" => Microsoft.Xna.Framework.Input.Buttons.RightStick,
                "Up" => Microsoft.Xna.Framework.Input.Buttons.DPadUp, "Down" => Microsoft.Xna.Framework.Input.Buttons.DPadDown,
                "Left" => Microsoft.Xna.Framework.Input.Buttons.DPadLeft, "Right" => Microsoft.Xna.Framework.Input.Buttons.DPadRight,
                _ => (Microsoft.Xna.Framework.Input.Buttons)0,
            };
            return b != 0 && Microsoft.Xna.Framework.Input.GamePad.GetState(PlayerIndex.One).IsButtonDown(b);
        }

        // Squished to 82% while held, then pops back with a lil overshoot
        private static readonly Dictionary<string, long> _letGo = new();
        private static float Squish(string label, bool held)
        {
            long now = Environment.TickCount64;
            if (held) { _letGo[label] = now; return 0.82f; }
            if (!_letGo.TryGetValue(label, out long at)) return 1f;
            float t = (now - at) / 180f;
            return t >= 1 ? 1f : 0.82f + 0.18f * t + 0.12f * MathF.Sin(t * MathF.PI);
        }

        // Baked art if the sheet has it, otherwise a blank key with the name written on (long ones stretch their middle)
        private static void DrawKey(SpriteBatch spriteBatch, SpriteFont font, Rectangle? art, string text, Vector2 center, float alpha, float h, bool held)
        {
            font = _keyFont ?? font;
            float squish = Squish(text, held);
            float w0 = ArtWidth(art, text, font, h);
            h *= squish;
            float s = h / 16, w = w0 * squish, d = MathF.Max(1, MathF.Round(s));  // outline thickness
            var top = new Vector2(center.X - w / 2, center.Y - h / 2);
            var src = KeyArt["BlankWide"]; const int E = 7;  // wide blank: end caps kept whole, the middle stretches
            var mid = new Rectangle(src.X + E, src.Y, src.Width - E * 2, 16);
            for (int pass = 0; pass < 2; pass++)  // every piece's white outline first, so it never shows over a seam
            {
                var tex = pass == 0 ? _keysWhite : _keys;
                var tint = Color.White * alpha;
                for (int k = pass == 0 ? 0 : 4; k < 5; k++)
                {
                    var o = k switch { 0 => new Vector2(-d, 0), 1 => new Vector2(d, 0), 2 => new Vector2(0, -d), 3 => new Vector2(0, d), _ => Vector2.Zero };
                    if (art is Rectangle r) spriteBatch.Draw(tex, center + o, r, tint, 0f, r.Size.ToVector2() / 2, s, SpriteEffects.None, 0f);
                    else if (text.Length <= 1) spriteBatch.Draw(tex, top + o, KeyArt["Blank"], tint, 0f, Vector2.Zero, s, SpriteEffects.None, 0f);
                    else
                    {
                        spriteBatch.Draw(tex, top + o, new Rectangle(src.X, src.Y, E, 16), tint, 0f, Vector2.Zero, s, SpriteEffects.None, 0f);
                        spriteBatch.Draw(tex, top + o + new Vector2(E * s, 0), mid, tint, 0f, Vector2.Zero, new Vector2((w - E * 2 * s) / mid.Width, s), SpriteEffects.None, 0f);
                        spriteBatch.Draw(tex, top + o + new Vector2(w - E * s, 0), new Rectangle(src.Right - E, src.Y, E, 16), tint, 0f, Vector2.Zero, s, SpriteEffects.None, 0f);
                    }
                }
            }
            if (art != null) return;
            float ts = KeyTextScale(font, h);
            var at = center - font.MeasureString(text) * ts / 2 - new Vector2(0, s * 1.5f);  // sits on the key face, above its shadow
            foreach (var o in new[] { new Vector2(-1, 0), new Vector2(1, 0), new Vector2(0, -1), new Vector2(0, d) })  // dark edge so white reads on the light face
                spriteBatch.DrawString(font, text, at + o, new Color(12, 16, 36) * alpha, 0f, Vector2.Zero, ts, SpriteEffects.None, 0f);
            spriteBatch.DrawString(font, text, at, Color.White * alpha, 0f, Vector2.Zero, ts, SpriteEffects.None, 0f);
        }

        // Splits text into lines no wider than width at this scale (breaks at spaces)
        public static List<string> Wrap(SpriteFont font, string text, float scale, float width)
        {
            var lines = new List<string>();
            string line = "";
            foreach (var word in text.Split(' '))
            {
                string test = line == "" ? word : line + " " + word;
                if (line != "" && font.MeasureString(test).X * scale > width) { lines.Add(line); line = word; }
                else line = test;
            }
            if (line != "") lines.Add(line);
            return lines;
        }

        // A line of text with a button icon in it, like "Hold [A] to crouch", centered on centerTop.X
        public static void KeyLine(SpriteBatch spriteBatch, SpriteFont font, string before, string key, string after, Vector2 centerTop, float scale, Color color, float alpha)
        {
            float lineH = font.MeasureString("A").Y * scale, h = MathF.Max(16, lineH * 0.85f), gap = 6;
            float wb = before == "" ? 0 : font.MeasureString(before).X * scale + gap, wa = after == "" ? 0 : font.MeasureString(after).X * scale + gap;
            float kw = KeyWidth(font, key, h);
            float x = centerTop.X - (wb + kw + wa) / 2;
            void Text(string t, float at)
            {
                spriteBatch.DrawString(font, t, new Vector2(at, centerTop.Y) + new Vector2(2), Color.Black * alpha, 0f, Vector2.Zero, scale, SpriteEffects.None, 0f);
                spriteBatch.DrawString(font, t, new Vector2(at, centerTop.Y), color * alpha, 0f, Vector2.Zero, scale, SpriteEffects.None, 0f);
            }
            if (before != "") Text(before, x);
            Key(spriteBatch, font, key, new Vector2(x + wb + kw / 2, centerTop.Y + lineH / 2), alpha, h);
            if (after != "") Text(after, x + wb + kw + gap);
        }

        /// <summary>
        /// The crystal frame stretched to any size with its corners kept whole (9 slice), border is how thick the edge draws
        /// </summary>
        public static void Frame(SpriteBatch spriteBatch, Rectangle box, int border, Color color) => Frame(spriteBatch, _panel, 18, box, border, color);

        // Same 9 slice for any frame art, B = how thick its edge is in the art
        public static void Frame(SpriteBatch spriteBatch, Texture2D art, int B, Rectangle box, int border, Color color)
        {
            var _panel = art;
            int w = _panel.Width, h = _panel.Height;
            int[] sx = { 0, B, w - B, w }, dx = { box.Left, box.Left + border, box.Right - border, box.Right };
            int[] sy = { 0, B, h - B, h }, dy = { box.Top, box.Top + border, box.Bottom - border, box.Bottom };
            for (int r = 0; r < 3; r++)
                for (int c = 0; c < 3; c++)
                    spriteBatch.Draw(_panel, new Rectangle(dx[c], dy[r], dx[c + 1] - dx[c], dy[r + 1] - dy[r]), new Rectangle(sx[c], sy[r], sx[c + 1] - sx[c], sy[r + 1] - sy[r]), color);
        }

        /// <summary>
        /// Round dot with a black outline (the shop's "equipped" marker)
        /// </summary>


        public static void Dot(SpriteBatch spriteBatch, Vector2 center, float size, Color color)
        {
            Make(spriteBatch.GraphicsDevice);
            int d = (int)size;
            Pill(spriteBatch, new Rectangle((int)center.X - d / 2 - 2, (int)center.Y - d / 2 - 2, d + 4, d + 4), Color.Black * (color.A / 255f));
            Pill(spriteBatch, new Rectangle((int)center.X - d / 2, (int)center.Y - d / 2, d, d), color);
        }

        private static void Make(GraphicsDevice device)
        {
            if (_circle != null) return;
            const int D = 32;
            var hard = new Color[D * D]; var soft = new Color[D * D];
            for (int i = 0; i < hard.Length; i++)
            {
                float d = Vector2.Distance(new Vector2(i % D + 0.5f, i / D + 0.5f), new Vector2(D / 2f)) / (D / 2f);
                hard[i] = Color.White * MathHelper.Clamp((1 - d) * D / 2f, 0, 1);  // crisp edge, 1px of smoothing
                soft[i] = Color.White * MathF.Pow(MathHelper.Clamp(1 - d, 0, 1), 2);
            }
            _circle = new Texture2D(device, D, D); _circle.SetData(hard);
            _soft = new Texture2D(device, D, D); _soft.SetData(soft);

        }

        /// <summary>
        /// Thin vertical scroll bar, dark track and a thumb sized to how much fits (draws nothing when it all fits)
        /// </summary>
        public static void ScrollBar(SpriteBatch spriteBatch, Rectangle track, int first, int visible, int total, Color color, float alpha)
        {
            if (total <= visible) return;
            Make(spriteBatch.GraphicsDevice);
            int thumb = Math.Max(track.Width * 2, track.Height * visible / total);
            int y = track.Y + (track.Height - thumb) * first / (total - visible);
            UpPill(spriteBatch, track, Color.Black * 0.6f * alpha);
            UpPill(spriteBatch, new Rectangle(track.X, y, track.Width, thumb), color * alpha);
        }

        // Pill standing up (round top and bottom)
        private static void UpPill(SpriteBatch spriteBatch, Rectangle r, Color color)
        {
            int half = r.Width / 2;
            spriteBatch.Draw(_circle, new Rectangle(r.X, r.Y, r.Width, half), new Rectangle(0, 0, 32, 16), color);
            spriteBatch.Draw(_circle, new Rectangle(r.X, r.Bottom - half, r.Width, half), new Rectangle(0, 16, 32, 16), color);
            spriteBatch.Draw(_circle, new Rectangle(r.X, r.Y + half, r.Width, r.Height - half * 2), new Rectangle(0, 15, 32, 2), color);
        }

        /// <summary>
        /// A pill (rectangle with round ends) filling r
        /// </summary>
        public static void Pill(SpriteBatch spriteBatch, Rectangle r, Color color)
        {
            Make(spriteBatch.GraphicsDevice);
            if (r.Width <= 0) return;
            int d = r.Height;
            if (r.Width <= d) { spriteBatch.Draw(_circle, new Rectangle(r.X, r.Y, r.Width, d), color); return; }  // too short for a middle, squished dot
            int half = d / 2;
            spriteBatch.Draw(_circle, new Rectangle(r.X, r.Y, half, d), new Rectangle(0, 0, 16, 32), color);                 // left half circle
            spriteBatch.Draw(_circle, new Rectangle(r.Right - half, r.Y, half, d), new Rectangle(16, 0, 16, 32), color);     // right half
            spriteBatch.Draw(_circle, new Rectangle(r.X + half, r.Y, r.Width - half * 2, d), new Rectangle(15, 0, 2, 32), color);  // middle
        }

        /// <summary>
        /// Glowing pill under the open tab (the screen slides center to it), with the keys that flip tabs at its ends
        /// </summary>
        public static void TabPill(SpriteBatch spriteBatch, SpriteFont font, Vector2 center, float width, string left, string right, float alpha)
        {
            var r = new Rectangle((int)(center.X - width / 2), (int)center.Y - 2, (int)width, 4);
            Glow(spriteBatch, center, new Vector2(width + 24, 18), Color.Cyan * 0.35f * alpha);
            Pill(spriteBatch, new Rectangle(r.X - 1, r.Y - 1, r.Width + 2, r.Height + 2), Color.Black * 0.6f * alpha);
            Pill(spriteBatch, r, Color.Lerp(Color.Cyan, Color.White, 0.35f) * alpha);
            Key(spriteBatch, font, left, new Vector2(r.X - 10, center.Y), alpha, 14);
            Key(spriteBatch, font, right, new Vector2(r.Right + 10, center.Y), alpha, 14);
        }

        // Eases a tab pill toward the open tab (snaps there the first frame)
        public static float Slide(float x, float target, float dt) => x < 0 ? target : MathHelper.Lerp(x, target, MathF.Min(1, dt * 14));

        /// <summary>
        /// Glowing rounded bar: dark outline, dim track, glow behind the fill, shine line, pulsing head at the front while it's not full
        /// </summary>
        // ghost = a pale bar of recent damage draining down behind the fill (0 = none)
        public static void Bar(SpriteBatch spriteBatch, Rectangle back, float fill, Color color, float time, float alpha, float ghost = 0)
        {
            Pill(spriteBatch, new Rectangle(back.X - 2, back.Y - 2, back.Width + 4, back.Height + 4), Color.Black * 0.7f * alpha);  // outline
            Pill(spriteBatch, back, color * 0.22f * alpha);
            if (ghost > fill) Pill(spriteBatch, new Rectangle(back.X, back.Y, Math.Max(back.Height, (int)(back.Width * MathHelper.Clamp(ghost, 0, 1))), back.Height), new Color(255, 200, 200) * 0.6f * alpha);
            if (fill <= 0) return;
            int filled = Math.Max(back.Height, (int)(back.Width * MathHelper.Clamp(fill, 0, 1)));
            Glow(spriteBatch, new Vector2(back.X + filled / 2f, back.Center.Y), new Vector2(filled + 18, back.Height * 3), color * 0.35f * alpha);  // soft light behind the fill
            Pill(spriteBatch, new Rectangle(back.X, back.Y, filled, back.Height), color * alpha);
            Pill(spriteBatch, new Rectangle(back.X + 3, back.Y + 2, Math.Max(0, filled - 6), 2), Color.White * 0.35f * alpha);  // shine line
            if (fill < 1) Glow(spriteBatch, new Vector2(back.X + filled - 3, back.Center.Y), new Vector2(26, 26), Color.Lerp(color, Color.White, 0.5f) * (0.7f + 0.3f * MathF.Sin(time * 6)) * alpha);  // bright head
        }

        /// <summary>
        /// HUD number that pops: soft glow in its color behind, drop shadow, black outline, then the text. Returns its size
        /// </summary>
        public static Vector2 PopText(SpriteBatch spriteBatch, SpriteFont font, string text, Vector2 position, Color color, float scale, float alpha)
        {
            var size = font.MeasureString(text) * scale;
            Glow(spriteBatch, position + size / 2, size + new Vector2(28, 14), color * 0.3f * alpha);
            spriteBatch.DrawString(font, text, position + new Vector2(2, 3), Color.Black * 0.6f * alpha, 0f, Vector2.Zero, scale, SpriteEffects.None, 0f);
            for (int ox = -1; ox <= 1; ox++)
                for (int oy = -1; oy <= 1; oy++)
                    if (ox != 0 || oy != 0) spriteBatch.DrawString(font, text, position + new Vector2(ox, oy) * 1.5f, Color.Black * alpha, 0f, Vector2.Zero, scale, SpriteEffects.None, 0f);
            spriteBatch.DrawString(font, text, position, color * alpha, 0f, Vector2.Zero, scale, SpriteEffects.None, 0f);
            return size;
        }

        /// <summary>
        /// Soft glow blob centered on a spot
        /// </summary>
        // The plate under a tray button (slot = the button's top left)
        public static Rectangle TrayBar(Vector2 slot) => new Rectangle((int)slot.X, (int)slot.Y + 52, 40, 8);

        // Charge bar on that plate: one section per charge, ready ones lit, the next one fills left to right as it recharges
        public static void ChargeBar(SpriteBatch spriteBatch, Texture2D pixel, Rectangle bar, int stored, int max, float refill, float alpha)
        {
            if (max < 1) return;
            const int Gap = 3;
            int w = (bar.Width - Gap * (max - 1)) / max;
            var cyan = new Color(63, 208, 255);
            for (int i = 0; i < max; i++)
            {
                var seg = new Rectangle(bar.X + i * (w + Gap), bar.Y, w, bar.Height);
                spriteBatch.Draw(pixel, new Rectangle(seg.X - 1, seg.Y - 1, seg.Width + 2, seg.Height + 2), Color.Black * alpha);  // outline
                spriteBatch.Draw(pixel, seg, new Color(26, 34, 64) * alpha);
                float fill = i < stored ? 1 : i == stored ? MathHelper.Clamp(refill, 0, 1) : 0;
                int filled = (int)(seg.Width * fill);
                if (filled > 0) spriteBatch.Draw(pixel, new Rectangle(seg.X, seg.Y, filled, seg.Height), (i < stored ? cyan : cyan * 0.45f) * alpha);
                if (i < stored) spriteBatch.Draw(pixel, new Rectangle(seg.X + 1, seg.Y + 1, seg.Width - 2, 2), new Color(216, 246, 255) * 0.8f * alpha);  // shine
            }
        }

        // Which key / button to press, centered on a button's top left corner
        public static void CornerKey(SpriteBatch spriteBatch, SpriteFont font, string label, Rectangle button, float alpha, float h = 14) =>
            Key(spriteBatch, font, label, new Vector2(button.X, button.Y), alpha, h);

        public static void Glow(SpriteBatch spriteBatch, Vector2 center, Vector2 size, Color color)
        {
            Make(spriteBatch.GraphicsDevice);
            spriteBatch.Draw(_soft, center, null, color, 0f, new Vector2(16), size / 32f, SpriteEffects.None, 0f);
        }

        // Dark oval on the floor under something in the air (floor = the floor's y there, bottom = its lowest point), wider and darker as it gets close
        public static void DropShadow(SpriteBatch spriteBatch, float x, float floor, float bottom, float width, float alpha)
        {
            float k = 1 - MathHelper.Clamp((floor - bottom) / 480f, 0, 1), w = width * (0.65f + 0.35f * k);
            Glow(spriteBatch, new Vector2(x, floor - 2), new Vector2(w, w * 0.2f), Color.Black * (0.3f + 0.4f * k) * alpha);  // soft edged, so darker than the caves' and still there from way up
        }

        private static Texture2D _darkHole;  // black with a soft see-through circle in the middle
        // Dims everything but a soft oval of light (rw / rh = half its width / height) around light, in a batch that's already begun
        public static void Darkness(SpriteBatch spriteBatch, Texture2D pixel, Vector2 light, float rw, float rh, Color color)
        {
            if (_darkHole == null)
            {
                const int N = 128;
                var data = new Color[N * N];
                for (int y = 0; y < N; y++)
                    for (int x = 0; x < N; x++)
                    {
                        float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(N / 2f)) / (N / 2f);
                        data[y * N + x] = Color.Black * MathHelper.SmoothStep(0, 1, MathHelper.Clamp((d - 0.3f) / 0.7f, 0, 1));
                    }
                _darkHole = new Texture2D(spriteBatch.GraphicsDevice, N, N);
                _darkHole.SetData(data);
            }
            var hole = new Rectangle((int)(light.X - rw), (int)(light.Y - rh), (int)rw * 2, (int)rh * 2);  // stretched into a wide oval
            var screen = new Rectangle(-60, -60, Game1.VirtualWidth + 120, Game1.VirtualHeight + 120);  // extra so shake never shows an edge
            spriteBatch.Draw(_darkHole, hole, color);
            // Plain dark everywhere the circle doesn't reach
            spriteBatch.Draw(pixel, new Rectangle(screen.X, screen.Y, screen.Width, Math.Max(0, hole.Y - screen.Y)), color);
            spriteBatch.Draw(pixel, new Rectangle(screen.X, hole.Bottom, screen.Width, Math.Max(0, screen.Bottom - hole.Bottom)), color);
            spriteBatch.Draw(pixel, new Rectangle(screen.X, hole.Y, Math.Max(0, hole.X - screen.X), hole.Height), color);
            spriteBatch.Draw(pixel, new Rectangle(hole.Right, hole.Y, Math.Max(0, screen.Right - hole.Right), hole.Height), color);
        }
    }
}
