using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Runner_Game
{
    /// <summary>
    /// The start of a boss fight: black bars slide in while the camera pushes in on the boss, its name plate pops in and gets a
    /// gold underline, the health bar pops open empty and fills in 3 chunks. Each boss makes its own entrance meanwhile, the golem
    /// drops out of the sky. Once it's all pushed in it holds 2s, then lets go, that's when the boss wakes up
    /// </summary>
    public class BossIntro
    {
        public const float Slide = 0.48f, Release = Slide + 2f;  // bars, zoom and plate slide in this fast, hold 2s, then let go
        private const float Bars = 34f, Push = 0.3f;          // 34px letterbox (past the ceiling), 30% zoom
        private const float Underline = 0.42f;                // gold line draws in once the plate lands
        private const float Pop = 0.3f, Fill = 0.9f;          // health bar pops open, then fills in 3 chunks
        public const float FallAt = 0.2f, Land = 0.55f, SkyHigh = 900f;  // golem: drops out of the sky and hits the floor at 0.55s
        public const float PlateY = 104f;                     // middle of the name plate, just under the top letterbox
        private const float TextScale = 0.8f;
        public static readonly Color Cream = new(255, 244, 214);

        private float _t = -1;  // -1 = hasn't started
        private string _name;
        private Color _color;
        private SpriteFont _font;
        private Vector2 _focus; // where the camera pushes in (where the boss ends up)
        private Vector2 _to;    // where on screen that spot slides to as it pushes in (the golem gets pulled toward the middle)
        private float _push;
        private float _plateY;

        public bool Started => _t >= 0;
        public bool Released => _t >= Release;  // boss wakes, fight's on
        public bool JustLanded { get; private set; }  // the golem hit the floor this frame
        // How high the golem still is, way up out of sight till the intro then falling faster and faster
        public float Sky => _t < FallAt ? SkyHigh : _t < Land ? SkyHigh * (1 - MathF.Pow((_t - FallAt) / (Land - FallAt), 2)) : 0;

        // focus = where the boss ends up after its entrance, plateY = where its name goes (lower if the boss is up there)
        // push = how far it zooms in, to = where on screen the boss slides to (null = stays put)
        public void Start(SpriteFont font, string name, Color color, Vector2 focus, float plateY = PlateY, float push = Push, Vector2? to = null)
        {
            _t = 0; _font = font; _name = name; _color = color; _focus = focus; _plateY = plateY; _push = push; _to = to ?? focus;
        }

        public void Update(float dt)
        {
            JustLanded = _t >= 0 && _t < Land && _t + dt >= Land;
            if (_t >= 0) _t += dt;
        }

        private static float EaseOut(float x) { x = MathHelper.Clamp(x, 0, 1); return 1 - (1 - x) * (1 - x) * (1 - x); }
        private static float EaseIn(float x) { x = MathHelper.Clamp(x, 0, 1); return x * x * x; }

        // 0..1 how far the bars and the zoom are in
        public float In => _t < 0 ? 0 : _t < Release ? EaseOut(_t / Slide) : 1 - EaseOut((_t - Release) / Slide);

        // Pushes the camera in on the boss's spot, scaled about it so it stays put while the room grows around it
        public Matrix Zoom()
        {
            float z = 1 + _push * In;
            var screen = new Vector2(Game1.VirtualWidth, Game1.VirtualHeight);
            var at = Vector2.Clamp(Vector2.Lerp(_focus, _to, In), screen - (screen - _focus) * z, _focus * z);  // slides over, but never past the room's edges
            return Matrix.CreateTranslation(-_focus.X, -_focus.Y, 0) * Matrix.CreateScale(z, z, 1) * Matrix.CreateTranslation(at.X, at.Y, 0);
        }

        // Health bar: how open it is (overshoots a lil so it pops), how full it's allowed to look yet, and the cream tip's strength
        public float BarOpen => _t < 0 ? 0 : _t >= Pop ? 1 : 1 + 2.70158f * MathF.Pow(_t / Pop - 1, 3) + 1.70158f * MathF.Pow(_t / Pop - 1, 2);
        public float BarFill(float real)
        {
            float f = _t < 0 ? 0 : (_t - Pop) / Fill * 3;  // 0..3 chunks
            if (f >= 3) return real;
            if (f <= 0) return 0;
            int k = (int)f;
            return MathF.Min(real, (k + EaseOut((f - k) / 0.6f)) / 3);  // each chunk shoots in then holds a beat
        }
        public float Tip => _t < Pop ? 0 : 1 - MathHelper.Clamp((_t - Pop - Fill) / 0.45f, 0, 1);

        // Letterbox: the top one comes down from the top edge over the ceiling and its rock tiles (ceiling = their bottom edge), the bottom one up from the edge
        public void DrawBars(SpriteBatch spriteBatch, Texture2D pixel, int ceiling, float alpha)
        {
            int h = (int)MathF.Round(Bars * In);
            if (h <= 0) return;
            spriteBatch.Draw(pixel, new Rectangle(0, 0, Game1.VirtualWidth, (int)MathF.Round((ceiling + Bars) * In)), Color.Black * alpha);
            spriteBatch.Draw(pixel, new Rectangle(0, Game1.VirtualHeight - h, Game1.VirtualWidth, h), Color.Black * alpha);
        }

        // Name plate pops into frame (overshoots then settles), the gold underline draws across, then it shrinks a lil and fades when it all lets go
        public void DrawPlate(SpriteBatch spriteBatch, Texture2D pixel, float alpha)
        {
            if (_t < 0 || _t > Release + Slide || _font == null) return;
            float p = MathF.Min(0, _t / Slide - 1), gone = MathHelper.Clamp((_t - Release) / Slide, 0, 1);
            float scale = _t < Release ? 1 + 3.5f * p * p * p + 2.5f * p * p : 1 - 0.12f * EaseOut(gone);  // pops ~20% past full size
            float fade = alpha * (1 - EaseIn(MathHelper.Clamp((gone - 0.35f) / 0.65f, 0, 1)));  // shrinks first, then fades
            if (scale < 0.02f) return;
            var text = _font.MeasureString(_name) * TextScale * scale;
            var size = new Vector2(text.X + 44 * scale, text.Y + 16 * scale);
            var plate = new Rectangle((int)(Game1.VirtualWidth / 2f - size.X / 2), (int)(_plateY - size.Y / 2), (int)size.X, (int)size.Y);
            Hud.Pill(spriteBatch, new Rectangle(plate.X - 2, plate.Y - 2, plate.Width + 4, plate.Height + 4), _color * 0.6f * fade);  // thin edge in the boss's color
            Hud.Pill(spriteBatch, plate, new Color(8, 10, 18) * 0.9f * fade);
            var at = new Vector2(plate.X + 22 * scale, plate.Y + 6 * scale);
            foreach (var o in new[] { new Vector2(-2, 0), new Vector2(2, 0), new Vector2(0, -2), new Vector2(0, 2) })
                spriteBatch.DrawString(_font, _name, at + o, Color.Black * fade, 0f, Vector2.Zero, TextScale * scale, SpriteEffects.None, 0f);
            spriteBatch.DrawString(_font, _name, at, _color * fade, 0f, Vector2.Zero, TextScale * scale, SpriteEffects.None, 0f);
            float line = EaseOut((_t - Slide) / Underline);
            if (line > 0) spriteBatch.Draw(pixel, new Rectangle((int)at.X, (int)(at.Y + text.Y + 1), (int)(text.X * line), 3), Color.Gold * fade);
        }
    }
}
