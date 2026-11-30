using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Content;
using Microsoft.Xna.Framework.Graphics;

namespace Runner_Game
{
    /// <summary>
    /// Area name banner that drops in from the top when you reach a new cave, bounces a little, floats, then drifts up and fades
    /// </summary>
    public static class Banner
    {

        private const float DropTime = 0.5f, HoldTime = 1.1f, FadeTime = 0.45f, RestY = 62f, Scale = 0.7f;
        private static string _text;     // the area's name written out in its color
        private static Color _textColor, _edge;
        private static SpriteFont _font;
        private static float _t = 99f;

        public static void Load(ContentManager content)
        {
            _font = content.Load<SpriteFont>("Fonts/TitleFont");
        }

        // The golem's lair when the hallway starts, black like him with a cyan edge
        public static void ShowLair() { _text = "Golem's Lair"; _textColor = new Color(28, 28, 36); _edge = Golem.Vein; _t = 0; }

        // Any text in a color (boss names, checkpoints)
        // after = wait for the one showing now to finish first
        public static void Show(string text, Color color, Color edge, bool after = false)
        {
            if (after && _text != null && _t < Total) { _queued = (text, color, edge); return; }
            _text = text; _textColor = color; _edge = edge; _t = 0;
        }
        private static (string, Color, Color)? _queued;
        private static float Total => DropTime + HoldTime + FadeTime;

        // A cave's sign, its name in its color
        public static void ShowCave(int zone, float delay = 0)
        {
            _text = CaveZones.Names[zone]; _textColor = CaveZones.BarColors[zone]; _edge = Color.Black; _t = -delay;  // negative time = still waiting to drop
        }
        public static void Update(float dt)
        {
            _t += dt;
            if (_t > Total && _queued is var (text, color, edge)) { _queued = null; Show(text, color, edge); }
        }

        public static void Draw(SpriteBatch spriteBatch, float alpha)
        {
            if (_text == null || _t < 0 || _t > DropTime + HoldTime + FadeTime) return;
            float y = RestY - 180 * MathF.Exp(-7f * _t) * MathF.Cos(_t * MathHelper.TwoPi * 1.4f);  // springs down from off screen
            y += 4 * MathF.Sin(MathF.Max(0, _t - DropTime) * 3f);  // bobs gently while it hangs there
            float gone = MathHelper.Clamp((_t - DropTime - HoldTime) / FadeTime, 0, 1);
            y -= 24 * gone * gone;  // floats up as it fades
            float fade = alpha * (1 - gone);
            var textSize = _font.MeasureString(_text);
            var at = new Vector2(Game1.VirtualWidth / 2f - textSize.X / 2, y + 20);
            for (int ox = -3; ox <= 3; ox += 3)
                for (int oy = -3; oy <= 3; oy += 3)
                    if (ox != 0 || oy != 0) spriteBatch.DrawString(_font, _text, at + new Vector2(ox, oy), _edge * fade);
            spriteBatch.DrawString(_font, _text, at, _textColor * fade);
        }
    }
}
