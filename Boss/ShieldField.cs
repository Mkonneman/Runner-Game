using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;


namespace Runner_Game
{
    /// <summary>
    /// The golem's shield: a soft pulsing glow in his vein cyan with lil specks drifting up off it.
    /// The player's Bubble Shield uses the same one
    /// </summary>
    public class ShieldField
    {
        private const float MoteLife = 0.8f, MotesPerSecond = 30f;
        private readonly List<(Vector2 Pos, float Age)> _motes = new();
        private float _t, _owed;

        public void Update(float dt, bool on, Vector2 center, float radius)
        {
            _t += dt;
            if (on)
            {
                for (_owed += MotesPerSecond * dt; _owed >= 1; _owed--)  // same amount at any frame rate
                {
                    float a = RandomHelper.NextFloat(0, MathHelper.TwoPi);
                    _motes.Add((center + new Vector2(MathF.Cos(a), MathF.Sin(a)) * (radius - 8), 0));
                }
            }
            for (int i = _motes.Count - 1; i >= 0; i--)
            {
                var (p, age) = _motes[i];
                age += dt; p.Y -= 40 * dt;
                if (age > MoteLife) _motes.RemoveAt(i); else _motes[i] = (p, age);
            }
        }

        // glow = the soft particle dot, flash = brighter for a blink when something bonks it
        public void Draw(SpriteBatch spriteBatch, Texture2D glow, Texture2D pixel, bool on, Vector2 center, float radius, bool flash, float alpha)
        {
            if (on && glow != null)
            {
                float r = radius + MathF.Sin(_t * 5) * 3;
                spriteBatch.Draw(glow, center, null, Golem.Vein * (flash ? 0.55f : 0.3f) * alpha, 0f, new Vector2(glow.Width / 2f, glow.Height / 2f), r * 2.4f / glow.Width, SpriteEffects.None, 0f);
            }
            foreach (var (p, age) in _motes)
                spriteBatch.Draw(pixel, new Rectangle((int)p.X - 1, (int)p.Y - 1, 3, 3), Golem.VeinLight * (1 - age / MoteLife) * 0.8f * alpha);
        }
    }
}
