using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Content;
using Microsoft.Xna.Framework.Graphics;

namespace Runner_Game
{
    /// <summary>
    /// Mini Bat and Dragon Head pets, both fly at your shoulder. The bat zips out and grabs diamonds for you,
    /// the dragon skull heals you 1% at a time while you're hurt. Faster / further / quicker heals each level
    /// </summary>
    public class FlyingPet
    {
        public static ItemId? Worn => Shop.IsEquipped(ItemId.BatPet) ? ItemId.BatPet : Shop.IsEquipped(ItemId.DragonPet) ? ItemId.DragonPet : null;
        public static bool IsBat => Worn == ItemId.BatPet;
        public static float Reach => 300 * Shop.Value(ItemId.BatPet);  // how far ahead of you the bat goes for a diamond
        private static float Speed => 650 * Shop.Value(ItemId.BatPet);
        private static float HealEvery => Shop.Value(ItemId.DragonPet);  // seconds per 1% health

        private Texture2D _bat, _skull;
        private Vector2 _pos;
        private bool _placed, _faceLeft;
        public bool Out => _placed && Worn != null && _bat != null;  // flying around (for its shadow)
        public Vector2 Pos => _pos;
        private float _t, _heal, _glow;

        public void Load(ContentManager content)
        {
            _bat = content.Load<Texture2D>("Images/Boss/bat_sprite");  // same sheets as the bosses
            _skull = content.Load<Texture2D>("Images/Boss/dragon_bone");
        }

        /// <summary>
        /// home = the spot by your head it floats back to, target = the diamond it's going for (bat only).
        /// Returns true the frame it grabs it
        /// </summary>
        public bool Update(float dt, Vector2 home, Vector2? target, bool faceLeft)
        {
            if (!_placed) { _pos = home; _placed = true; }
            _t += dt; _glow -= dt;
            var goal = target ?? home + new Vector2(0, 5 * MathF.Sin(_t * 3));  // bobs a lil while it waits
            var d = goal - _pos;
            float step = (target != null ? Speed : MathF.Max(60, d.Length() * 6)) * dt;  // darts at diamonds, eases after you
            _pos += d.Length() <= step ? d : Vector2.Normalize(d) * step;
            _faceLeft = target is Vector2 t ? t.X < _pos.X : faceLeft;
            return target is Vector2 at && Vector2.Distance(_pos, at) < 16;
        }

        // Dragon only: +1% of your max health every few seconds while you're hurt, returns the new health
        public float Heal(float dt, float health, float max)
        {
            if (IsBat || Worn == null || health >= max || (_heal += dt) < HealEvery) return health;
            _heal -= HealEvery; _glow = 0.4f;  // lil flare when it heals
            return MathF.Min(max, health + max * 0.01f);
        }

        // size = how tall the runner is (the caves are 58), the pet scales with him
        public void Draw(SpriteBatch spriteBatch, float size, float alpha)
        {
            if (!_placed || Worn == null || _bat == null) return;
            float s = size / 58f;
            if (IsBat)  // Elthen's sheet: 5 fly frames in 16x24 cells
                spriteBatch.Draw(_bat, _pos, new Rectangle((int)(_t * 12) % 5 * 16, 0, 16, 24), Color.White * alpha, 0f, new Vector2(8, 8), 2f * s, SpriteEffects.None, 0f);
            else
            {
                Hud.Glow(spriteBatch, _pos, new Vector2(48, 42) * s * (1 + 0.08f * MathF.Sin(_t * 4) + MathF.Max(0, _glow)), new Color(255, 120, 50) * (0.3f + MathF.Max(0, _glow)) * alpha);  // embers behind it
                spriteBatch.Draw(_skull, _pos, new Rectangle(0, 0, 17, 16), Color.White * alpha, 0.12f * MathF.Sin(_t * 2), new Vector2(8.5f, 8), 1.6f * s, _faceLeft ? SpriteEffects.FlipHorizontally : SpriteEffects.None, 0f);
            }
        }
    }
}
