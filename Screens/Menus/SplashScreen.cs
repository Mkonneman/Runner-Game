using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using Runner_Game.StateManagement;

namespace Runner_Game.Screens
{
    /// <summary>
    /// Dbread Studios logo before the title: grey D slams in, turns into the red D, the loaf pops out from behind it,
    /// "bread" wipes in and STUDIOS pops letter by letter. Any button skips. Same timing as shots/dbread/dbread_intro.mp4
    /// </summary>
    public class SplashScreen : GameScreen
    {
        // Pieces on Images/Splash/dbread.png, numbers printed by shots/dbread/export_game.py
        private static readonly Rectangle DGrey = new(0, 0, 294, 203), DGreyShadow = new(296, 0, 336, 245);
        private static readonly Rectangle DRed = new(0, 247, 211, 153), DRedShadow = new(213, 247, 253, 195);
        private static readonly Rectangle Loaf = new(0, 444, 311, 203), LoafShadow = new(0, 649, 353, 245);
        private static readonly Rectangle Text = new(355, 649, 278, 106), TextShadow = new(0, 896, 320, 148);
        private static readonly Rectangle[] Letter = { new(322, 896, 27, 52), new(351, 896, 25, 52), new(378, 896, 27, 52), new(407, 896, 27, 52), new(436, 896, 19, 52), new(457, 896, 27, 52), new(486, 896, 27, 52) };
        private static readonly Vector2[] LetterAt = { new(423.6f, 397.1f), new(456.6f, 397.1f), new(489.6f, 397.1f), new(523.6f, 397.1f), new(553.6f, 397.1f), new(583.6f, 397.1f), new(617.6f, 397.1f) };
        private static readonly Vector2 DAt = new(306.3f, 293.6f), LoafAt = new(465.2f, 164.0f), Anchor = new(369.8f, 241.5f), TextAt = new(513.2f, 322.2f);
        private static readonly Vector2 ShadowOff = new(2.2f, 3.7f), Mid = new(427, 240);
        private const float GreyH = 203.5f, RedH = 152.7f, F = 854f / 1280, K = 1.1f * F;  // F: video px to game px, K: logo px to game px

        // Timeline, seconds
        private const float TFall = 0.15f, THit = 0.5f, TFlip0 = 1.35f, TFlip1 = 1.8f, TLoaf0 = 1.8f, TLoaf1 = 2.25f;
        private const float TText0 = 2.2f, TText1 = 2.75f, TStud = 2.7f, TShine0 = 3.15f, TShine1 = 3.5f, TFade = 4.1f, Length = 4.6f;
        private static readonly Color Lavender = new(229, 232, 251);

        // Shine only lands on the logo: wipe the screen's alpha, the art writes its own, then the band adds light scaled by it
        private static readonly BlendState AlphaOnly = new() { ColorWriteChannels = ColorWriteChannels.Alpha, AlphaSourceBlend = Blend.One, AlphaDestinationBlend = Blend.Zero, ColorSourceBlend = Blend.One, ColorDestinationBlend = Blend.Zero };
        private static readonly BlendState OnArt = new() { ColorSourceBlend = Blend.DestinationAlpha, ColorDestinationBlend = Blend.One, AlphaSourceBlend = Blend.Zero, AlphaDestinationBlend = Blend.One };

        private Texture2D _sheet, _pixel, _grad, _disc, _band;
        private MouseState _lastMouse;
        private float _t;
        private bool _slammed, _boomed;
        private readonly (float Angle, float Speed, float Size, Color Color)[] _crumbs = new (float, float, float, Color)[14];

        public SplashScreen()
        {
            TransitionOnTime = TimeSpan.Zero;
            TransitionOffTime = TimeSpan.FromSeconds(0.3);
            Color[] brown = { new(196, 150, 104), new(168, 118, 74), new(222, 184, 140) };
            for (int i = 0; i < _crumbs.Length; i++)
                _crumbs[i] = (RandomHelper.NextFloat(-0.9f, 0.5f), RandomHelper.NextFloat(380, 760) * F, RandomHelper.NextFloat(5, 10) * K, brown[RandomHelper.Next(0, brown.Length - 1)]);
        }

        public override void Activate()
        {
            var g = ScreenManager.GraphicsDevice;
            _sheet = ScreenManager.Game.Content.Load<Texture2D>("Images/Splash/dbread");
            _pixel = new Texture2D(g, 1, 1); _pixel.SetData(new[] { Color.White });
            // icon backdrop: white, rose, green top to bottom
            (float At, Color C)[] stops = { (0f, new(252, 250, 252)), (0.22f, new(240, 214, 222)), (0.5f, new(208, 99, 127)), (0.78f, new(36, 146, 108)), (1f, new(24, 112, 84)) };
            var grad = new Color[480];
            for (int y = 0; y < 480; y++)
            {
                float f = y / 479f; int s = 0;
                while (s < stops.Length - 2 && f > stops[s + 1].At) s++;
                grad[y] = Color.Lerp(stops[s].C, stops[s + 1].C, (f - stops[s].At) / (stops[s + 1].At - stops[s].At));
            }
            _grad = new Texture2D(g, 1, 480); _grad.SetData(grad);
            // soft edged disc (lavender wipe, crumbs) and a soft band (shine), premultiplied white
            var disc = new Color[128 * 128];
            for (int i = 0; i < disc.Length; i++)
            {
                float d = Vector2.Distance(new Vector2(i % 128 + 0.5f, i / 128 + 0.5f), new Vector2(64));
                disc[i] = Color.White * MathHelper.Clamp(63 - d, 0, 1);
            }
            _disc = new Texture2D(g, 128, 128); _disc.SetData(disc);
            var band = new Color[64];
            for (int i = 0; i < 64; i++) band[i] = Color.White * MathF.Exp(-MathF.Pow((i - 31.5f) / 12f, 2) / 2);
            _band = new Texture2D(g, 64, 1); _band.SetData(band);
            _lastMouse = VirtualMouse.GetState();
        }

        public override void Update(GameTime gameTime, bool otherScreenHasFocus, bool coveredByOtherScreen)
        {
            base.Update(gameTime, otherScreenHasFocus, coveredByOtherScreen);
            if (IsExiting) return;
            _t += (float)gameTime.ElapsedGameTime.TotalSeconds;
            if (!_slammed && _t >= THit) { _slammed = true; Sfx.Play("dbread_slam", 0.9f, 0f); }
            if (!_boomed && _t >= (TFlip0 + TFlip1) / 2) { _boomed = true; Sfx.Play("dbread_boom", 0.9f, 0f); }
            if (_t >= Length) ExitScreen();
        }

        public override void HandleInput(GameTime gameTime, InputState input)
        {
            var mouse = VirtualMouse.GetState();
            bool click = mouse.LeftButton == ButtonState.Pressed && _lastMouse.LeftButton == ButtonState.Released;
            _lastMouse = mouse;
            if (!IsExiting && (click || input.IsNewKeyPress(Keys.Escape) || input.IsNewKeyPress(Keys.Enter) || input.IsNewKeyPress(Keys.Space) || input.IsNewButtonPress(Buttons.Start)))
                ExitScreen();
        }

        private static float Span(float t, float a, float b) => MathHelper.Clamp((t - a) / (b - a), 0, 1);
        private static float In3(float u) => u * u * u;
        private static float Out3(float u) => 1 - MathF.Pow(1 - u, 3);
        private static float InOut3(float u) => u < 0.5f ? 4 * u * u * u : 1 - MathF.Pow(-2 * u + 2, 3) / 2;
        private static float BackOut(float u) => 1 + 3.4f * MathF.Pow(u - 1, 3) + 2.4f * MathF.Pow(u - 1, 2);

        private Vector2 ShakeAt(float t)
        {
            var o = Vector2.Zero;
            foreach (var (t0, power, length) in new[] { (THit, 16f, 0.35f), (TLoaf0 + 0.12f, 5f, 0.2f) })
            {
                float v = t - t0;
                if (v >= 0 && v < length) o += new Vector2(MathF.Sin(v * 91), MathF.Cos(v * 77)) * power * F * MathF.Pow(1 - v / length, 2);
            }
            return o;
        }

        public override void Draw(GameTime gameTime)
        {
            var sb = ScreenManager.SpriteBatch;
            float t = _t;
            var sh = ShakeAt(t);
            var shake = Matrix.CreateTranslation(sh.X, sh.Y, 0);
            float flip = Span(t, TFlip0, TFlip1), move = InOut3(flip);

            // backdrop, lavender circle wiping out from the D, slam ring
            sb.Begin(blendState: BlendState.AlphaBlend, samplerState: SamplerState.LinearClamp);
            if (t < THit) sb.Draw(_pixel, new Rectangle(0, 0, 854, 480), Color.Black);
            else sb.Draw(_grad, new Rectangle(0, 0, 854, 480), Color.White);
            float wipe = Span(t, (TFlip0 + TFlip1) / 2, TFlip1 + 0.35f);
            if (wipe > 0) sb.Draw(_disc, DAt + sh, null, Lavender, 0f, new Vector2(64), In3(wipe) * 1000f / 63f, SpriteEffects.None, 0f);
            float ring = Span(t, THit, THit + 0.5f);
            if (ring > 0 && ring < 1)
            {
                float r = (120 + 900 * MathF.Pow(ring, 0.6f)) * F, w = Math.Max(1, 22 * (1 - ring) * F);
                for (int i = 0; i < 96; i++)  // ring out of short bars
                {
                    float a = i * MathHelper.TwoPi / 96;
                    sb.Draw(_pixel, Mid + new Vector2(MathF.Cos(a), MathF.Sin(a)) * r, null, Color.White * (0.86f * (1 - ring)), a + MathHelper.PiOver2, new Vector2(0.5f), new Vector2(r * MathHelper.TwoPi / 96 + 1, w), SpriteEffects.None, 0f);
                }
            }
            sb.End();

            // shadows first (so the shine skips them), then clear alpha, then the art
            sb.Begin(blendState: BlendState.AlphaBlend, samplerState: SamplerState.LinearClamp, transformMatrix: shake);
            DrawLogo(sb, t, flip, move, true);
            sb.End();
            sb.Begin(blendState: AlphaOnly);
            sb.Draw(_pixel, new Rectangle(0, 0, 854, 480), Color.Transparent);
            sb.End();
            sb.Begin(blendState: BlendState.AlphaBlend, samplerState: SamplerState.LinearClamp, transformMatrix: shake);
            DrawLogo(sb, t, flip, move, false);
            sb.End();

            float shine = t > TFlip0 - 0.5f && t < TFlip0 - 0.1f ? (-420 + 840 * Span(t, TFlip0 - 0.5f, TFlip0 - 0.1f)) * F + Mid.X + Mid.Y * 0.5f  // glint on the grey D
                        : t > TShine0 && t < TShine1 ? (300 + 1100 * InOut3(Span(t, TShine0, TShine1))) * F : float.NaN;  // sweep over the whole logo
            if (!float.IsNaN(shine))
            {
                // band along x + y/2 = shine, leaning like the video's
                sb.Begin(blendState: OnArt, samplerState: SamplerState.LinearClamp);
                float strength = t < TShine0 ? 0.8f : 0.5f, sigma = (t < TShine0 ? 26 : 30) * F / 1.118f;  // the video's band, measured across it
                sb.Draw(_band, new Vector2(shine - Mid.Y * 0.5f, Mid.Y), null, Color.White * strength, MathF.Atan(0.5f), new Vector2(32, 0.5f), new Vector2(sigma / 12f, 1200), SpriteEffects.None, 0f);
                sb.End();
            }
            sb.Begin(blendState: AlphaOnly);  // put alpha back or the scene blends dark onto the window
            sb.Draw(_pixel, new Rectangle(0, 0, 854, 480), Color.Black);
            sb.End();

            sb.Begin();
            float flash = t >= THit ? 0.85f * (1 - Span(t, THit, THit + 0.3f)) : 0;
            if (flash > 0) sb.Draw(_pixel, new Rectangle(0, 0, 854, 480), Color.White * flash * (Settings.CalmFlash ? 0.2f : 1f));  // reduce flashing: faint
            float fade = Math.Max(Span(t, TFade, Length), 1 - TransitionAlpha);  // also covers a skip
            if (fade > 0) sb.Draw(_pixel, new Rectangle(0, 0, 854, 480), Color.Black * fade);
            sb.End();
        }

        // One pass of the logo, its shadows or its art
        private void DrawLogo(SpriteBatch sb, float t, float flip, float move, bool shadows)
        {
            void Piece(Rectangle src, Rectangle shadow, Vector2 at, Vector2 scale, float rot = 0, float alpha = 1)
            {
                if (alpha <= 0 || scale.X == 0) return;
                var r = shadows ? shadow : src;
                var fx = scale.X < 0 ? SpriteEffects.FlipHorizontally : SpriteEffects.None;
                sb.Draw(_sheet, at + (shadows ? ShadowOff * Math.Abs(scale.Y) : Vector2.Zero), r, Color.White * alpha, rot, r.Size.ToVector2() / 2, new Vector2(Math.Abs(scale.X), scale.Y), fx, 0f);
            }

            // loaf grows out from behind the D's top bar
            if (t >= TLoaf0)
            {
                float u = Span(t, TLoaf0, TLoaf1), s = BackOut(u), rot = MathHelper.ToRadians(20) * (1 - Out3(u));
                var at = Anchor + Vector2.Transform((LoafAt - Anchor) * s, Matrix.CreateRotationZ(rot));
                Piece(Loaf, LoafShadow, at, new Vector2(s), rot);
            }

            // D: falls in grey, squashes on the hit, turns over red and slides into its spot
            if (t >= TFall)
            {
                float u = Span(t, TFall, THit);
                float height = t < THit ? GreyH * (1 + 1.4f * (1 - In3(u))) : MathHelper.Lerp(GreyH, RedH, move);
                var at = Vector2.Lerp(Mid, DAt, move);
                var squash = Vector2.One;
                if (t >= THit)
                {
                    float v = t - THit, wob = MathF.Exp(-9 * v) * MathF.Cos(26 * v), breathe = 1 + 0.012f * MathF.Sin(v * 6) * (1 - flip);
                    squash = new Vector2(1 + 0.12f * wob, 1 - 0.14f * wob) * breathe;
                }
                bool red = flip >= 0.5f;
                float k = height / (red ? DRed.Height : DGrey.Height), turn = MathF.Abs(MathF.Cos(MathHelper.Pi * flip));
                float rot = t < THit ? MathHelper.ToRadians(14) * (1 - In3(u)) : 0;
                Piece(red ? DRed : DGrey, red ? DRedShadow : DGreyShadow, at, new Vector2(k * squash.X * turn, k * squash.Y), rot, MathHelper.Clamp(u * 4, 0, 1));
            }

            // crumbs off the loaf
            float c = t - (TLoaf0 + 0.1f);
            if (!shadows && c >= 0 && c < 0.9f)
                foreach (var (angle, speed, size, color) in _crumbs)
                {
                    var p = Anchor + new Vector2(90, -70) * K + new Vector2(MathF.Cos(angle - 0.9f), MathF.Sin(angle - 0.9f)) * speed * c + new Vector2(0, 1600 * F * c * c / 2);
                    float r = size * (1 - c / 0.9f) + 1;
                    sb.Draw(_disc, p, null, new Color(20, 16, 20), 0f, new Vector2(64), (r + 1.5f) / 63f, SpriteEffects.None, 0f);
                    sb.Draw(_disc, p, null, color, 0f, new Vector2(64), r / 63f, SpriteEffects.None, 0f);
                }

            // "bread" wipes in left to right on a slant, in 4px tiles
            if (t >= TText0)
            {
                float u = Out3(Span(t, TText0, TText1));
                var topLeft = TextAt + new Vector2(-26 * F * (1 - u), 0) - Text.Size.ToVector2() / 2;
                if (shadows) Piece(Text, TextShadow, TextAt + new Vector2(-26 * F * (1 - u), 0), Vector2.One, 0, u);
                else
                {
                    float reveal = -60 * K + (Text.Width + 120 * K) * u, soft = 34 * K;
                    for (int y = 0; y < Text.Height; y += 4)
                        for (int x = 0; x < Text.Width; x += 4)
                        {
                            float m = MathHelper.Clamp((reveal - (x + 2 - 0.35f * (y + 2 - Text.Height / 2f))) / soft, 0, 1);
                            if (m <= 0) continue;
                            var src = new Rectangle(Text.X + x, Text.Y + y, Math.Min(4, Text.Width - x), Math.Min(4, Text.Height - y));
                            sb.Draw(_sheet, topLeft + new Vector2(x, y), src, Color.White * m);
                        }
                }
            }

            // STUDIOS, one letter after another
            if (!shadows)
                for (int i = 0; i < Letter.Length; i++)
                {
                    float u = Span(t, TStud + 0.055f * i, TStud + 0.055f * i + 0.28f);
                    if (u > 0) sb.Draw(_sheet, LetterAt[i], Letter[i], Color.White * Math.Min(1, u * 3), 0f, Letter[i].Size.ToVector2() / 2, BackOut(u), SpriteEffects.None, 0f);
                }
        }
    }
}
