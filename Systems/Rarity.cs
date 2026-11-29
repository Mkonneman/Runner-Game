using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Content;
using Microsoft.Xna.Framework.Graphics;

namespace Runner_Game
{
    /// <summary>
    /// Item rarity, Grey -> Blue -> Purple -> Yellow -> Red. Upgrades climb to purple, red is only for the legendary stuff
    /// Also draws the soft glow + floating sparkles behind items and names in that color
    /// </summary>
    public static class Rarity
    {
        public static readonly Color[] Colors = { new(170, 170, 175), new(70, 150, 255), new(175, 90, 255), new(255, 215, 60), new(255, 60, 50) };

        public static int Tier(ItemId id) => TierAt(id, Shop.Level(id));

        // Red is saved for the best loot: homing rockets and the tilting Mirror Helm beam
        private static bool Legendary(ItemId id) => id == ItemId.RocketLauncher || id == ItemId.MirrorHelm || id == ItemId.Pickaxe;  // the Sacred Pick too

        // Tier at a given level (0 = not owned shows the base)
        // Upgradable gear climbs from grey / blue up to purple at max (legendary: purple -> yellow -> red)
        // One-level things (skins, the drill...) keep a color from their price, topping out at yellow
        public static int TierAt(ItemId id, int level)
        {
            var item = Shop.Get(id);
            if (item.MaxLevel <= 1)
                return Legendary(id) ? 4 : item.Price == 0 ? 0 : item.Price <= 60 ? 1 : item.Price <= 250 ? 2 : 3;
            int from = Legendary(id) ? 2 : item.Price == 0 ? 0 : item.Price < 300 ? 1 : 2, to = Legendary(id) ? 4 : item.Price >= 300 ? 3 : 2;  // pricey stuff starts purple and tops out yellow
            if (level >= item.MaxLevel) return to;
            return from + (to - from) * Math.Max(0, level - 1) / (item.MaxLevel - 1);  // only the last level reaches the top color
        }

        public static Color Of(ItemId id) => Colors[Tier(id)];

        private static Texture2D _glow, _dot;
        private static float Time => Environment.TickCount64 / 1000f;

        // Soft round glow behind an item, pulses a little
        public static void DrawGlow(SpriteBatch spriteBatch, Rectangle area, Color color, float alpha)
        {
            _glow ??= MakeGlow(spriteBatch.GraphicsDevice);
            float pulse = 0.75f + 0.25f * MathF.Sin(Time * 3f + area.X * 0.05f);
            var grow = (int)(area.Width * 0.35f);
            spriteBatch.Draw(_glow, new Rectangle(area.X - grow, area.Y - grow, area.Width + grow * 2, area.Height + grow * 2), color * 0.7f * pulse * alpha);
        }

        private static Texture2D _sparkle;  // PixelBurst pickup_sparkle (greyscale, so it takes the rarity color)
        public static void Load(ContentManager content) => _sparkle = content.Load<Texture2D>("Images/Fx/rarity_sparkle");

        // Twinkling stars over an area, square tiles across it (frame from the clock so any screen can just call it)
        public static void DrawSparks(SpriteBatch spriteBatch, Rectangle area, Color color, float alpha, int count = 6)
        {
            if (_sparkle != null)
            {
                int size = Math.Min(area.Width, area.Height), tiles = Math.Max(1, area.Width / size), frame = (int)(Time * 12);
                for (int k = 0; k < tiles; k++)
                {
                    var at = new Rectangle(area.X + k * area.Width / tiles + (area.Width / tiles - size) / 2, area.Y + (area.Height - size) / 2, size, size);
                    spriteBatch.Draw(_sparkle, at, new Rectangle(((frame + k * 5 + area.X) % 12 + 12) % 12 * 64, 0, 64, 64), Color.Lerp(color, Color.White, 0.3f) * 0.55f * alpha);
                }
                return;
            }
            _dot ??= MakeDot(spriteBatch.GraphicsDevice);
            for (int k = 0; k < count; k++)
            {
                float seed = k * 12.9898f + area.X * 0.017f + area.Y * 0.031f;
                float rand = Frac(MathF.Sin(seed) * 43758.55f);
                float phase = Frac(Time * (0.45f + rand * 0.4f) + rand * 7f);  // 0 -> 1 as it rises
                float x = area.X + Frac(rand * 9.1f + MathF.Floor(Time * 0.45f + rand * 7f) * 0.37f) * area.Width;  // new x each loop
                float y = area.Bottom - phase * (area.Height + 10);
                int size = rand > 0.6f ? 3 : 2;
                spriteBatch.Draw(_dot, new Rectangle((int)x, (int)y, size, size), Color.Lerp(color, Color.White, 0.4f) * MathF.Sin(phase * MathF.PI) * alpha);
            }
        }

        private static float Frac(float v) => v - MathF.Floor(v);

        private static Texture2D MakeGlow(GraphicsDevice device)
        {
            const int N = 32;
            var data = new Color[N * N];
            for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(N / 2f)) / (N / 2f);
                    float a = MathF.Pow(MathHelper.Clamp(1 - d, 0, 1), 2);
                    data[y * N + x] = Color.White * a;  // premultiplied
                }
            var texture = new Texture2D(device, N, N);
            texture.SetData(data);
            return texture;
        }

        private static Texture2D MakeDot(GraphicsDevice device)
        {
            var texture = new Texture2D(device, 1, 1);
            texture.SetData(new[] { Color.White });
            return texture;
        }
    }
}
