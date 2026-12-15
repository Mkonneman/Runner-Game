using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Runner_Game
{
    /// <summary>
    /// The plant's roots and vines (its intro name and its whole fight): a wriggly bark vine, thick at its base and thin at its tip,
    /// with a dark outline and a light edge, leaves popping out along it
    /// </summary>
    public static class VineArt
    {
        public static readonly Color Bark = new(70, 45, 25), BarkLight = new(125, 88, 50), Leaf = new(90, 170, 60), LeafLight = new(170, 230, 110), Dry = new(150, 110, 55);
        private const int Bits = 16;
        private static readonly Vector2[] _at = new Vector2[Bits + 1];

        // path(s) = the point s of the way along it (0 its base, 1 its tip), grow = how much of it is out (can overshoot a lil),
        // thick / thin = width at the base / tip, leaves = 0..1 how far its leaves have popped out, dry = 0..1 browned and dead, seed = which side the first leaf goes.
        // body / light = its own colors instead of bark (those get a shaded side too, so a fat one reads round), leafLen = how big its leaves are
        public static void Draw(SpriteBatch sb, Texture2D pixel, Func<float, Vector2> path, float grow, float thick, float thin, float leaves, float dry, float alpha, int seed = 0, Color? body = null, Color? light = null, float leafLen = 11)
        {
            if (grow <= 0 || alpha <= 0 || pixel == null) return;
            float len = 0;
            for (int k = 0; k <= Bits; k++)
            {
                _at[k] = path(grow * k / Bits);
                if (k > 0) len += Vector2.Distance(_at[k - 1], _at[k]);
            }
            var fill = Color.Lerp(body ?? Bark, Dry, dry);
            for (int pass = 0; pass < 4; pass++)  // outline, fill, shaded side, light edge, each all the way along so the joins don't show
                for (int k = 0; k < Bits && (pass != 2 || body != null); k++)
                {
                    float w = MathHelper.Lerp(thick, thin, (float)k / Bits);
                    Vector2 a = _at[k], b = _at[k + 1], d = b - a;
                    var lit = d.LengthSquared() > 0 ? new Vector2(d.Y, -d.X) / d.Length() * w * 0.2f : Vector2.Zero;  // one side catches the light
                    if (pass == 0) BossIntro.Seg(sb, pixel, a, b, w + 3, Color.Black * 0.7f * alpha);
                    else if (pass == 1) BossIntro.Seg(sb, pixel, a, b, w, fill * alpha);
                    else if (pass == 2) BossIntro.Seg(sb, pixel, a - lit * 1.4f, b - lit * 1.4f, w * 0.3f, Color.Lerp(fill, Color.Black, 0.35f) * alpha);
                    else BossIntro.Seg(sb, pixel, a + lit, b + lit, w * 0.35f, Color.Lerp(light ?? BarkLight, Dry, dry * 0.5f) * alpha);
                }
            if (leaves <= 0) return;
            int n = Math.Clamp((int)(len / 50), 1, 6);  // about one every 50px
            for (int j = 0; j < n; j++)  // they pop out one after another up it, alternating sides, pointing out and toward the tip
            {
                float pop = BossIntro.BackOut((leaves - j * 0.5f / n) * 2), s = n == 1 ? 0.5f : 0.25f + 0.55f * j / (n - 1), i = s * Bits;
                if (pop <= 0) continue;
                int k = Math.Min((int)i, Bits - 1);
                var d = _at[k + 1] - _at[k];
                float side = (j + seed) % 2 == 0 ? -1 : 1;
                DrawLeaf(sb, pixel, Vector2.Lerp(_at[k], _at[k + 1], i - k), MathF.Atan2(d.Y, d.X) + side * 1.1f, leafLen * pop, Color.Lerp(Leaf, Dry, dry), alpha);
            }
        }

        // A lil leaf: a fat dash with a lighter middle
        public static void DrawLeaf(SpriteBatch sb, Texture2D pixel, Vector2 at, float rot, float len, Color c, float alpha)
        {
            sb.Draw(pixel, at, null, c * alpha, rot, new Vector2(0, 0.5f), new Vector2(len, len * 0.45f), SpriteEffects.None, 0f);
            sb.Draw(pixel, at, null, Color.Lerp(c, LeafLight, 0.6f) * alpha, rot, new Vector2(0, 0.5f), new Vector2(len * 0.8f, MathF.Max(1, len * 0.12f)), SpriteEffects.None, 0f);
        }
    }
}
