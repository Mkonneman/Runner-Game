using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Content;
using Microsoft.Xna.Framework.Graphics;

namespace Runner_Game
{
    /// <summary>
    /// Golemite Charm pet: a tiny golem that walks at your side, runs over to punch stuff when its fist is ready
    /// (rocks and gems in the caves, the boss in the arena), then comes back. Hits harder / more often each level
    /// </summary>
    public class MiniGolem
    {
        private const int Cell = 100, RowIdle = 0, RowPunch = 4, RowWalk = 6;  // same sheet as the big guy
        private const float Speed = 520f, PunchTime = 0.3f, Delay = 0.25f;  // reacts to where you went this long ago

        public static bool Active => Shop.IsEquipped(ItemId.GolemiteCharm);
        public static float Cooldown => Shop.Level(ItemId.GolemiteCharm) switch { >= 3 => 3.5f, 2 => 4f, _ => 5f };
        public static int Damage => Shop.Level(ItemId.GolemiteCharm) >= 3 ? 2 : 1;  // to the boss

        private Texture2D _sheet;
        private Vector2 _pos;
        private float _t, _cool = 1.5f, _punch, _ground;
        private bool _faceLeft, _moving, _placed;
        private float _hover;  // 0 on the floor, 1 floating over a hole
        private readonly Queue<(float T, Vector2 Home)> _trail = new();
        public bool Ready => _cool <= 0 && _punch <= 0;

        public void Load(ContentManager content) => _sheet = content.Load<Texture2D>("Images/Boss/golem");  // the normal grey golem

        /// <summary>
        /// home = the spot beside you it walks back to, target = what it's going for (null = nothing in range).
        /// Returns true the frame its fist lands on the target
        /// </summary>
        public bool Update(float dt, Vector2 home, Vector2? target, Func<float, float> floorAt, Func<float, bool> holeAt = null)
        {
            if (!_placed) { _pos = home; _placed = true; }
            _t += dt; _cool -= dt; _punch -= dt;
            _trail.Enqueue((_t, home));
            while (_trail.Count > 1 && _trail.Peek().T < _t - Delay) _trail.Dequeue();
            bool attacking = Ready && target is Vector2;
            var goal = attacking ? target.Value : _trail.Peek().Home;  // home is where you were a moment ago
            float dx = goal.X - _pos.X;
            _moving = MathF.Abs(dx) > 4;
            float step = attacking ? Speed * dt : MathF.Max(80f, MathF.Abs(dx) * 6f) * dt;  // charges at stuff, eases after you
            if (_moving) { _pos.X += MathF.Sign(dx) * MathF.Min(MathF.Abs(dx), step); _faceLeft = dx < 0; }
            _hover = MathHelper.Clamp(_hover + (holeAt?.Invoke(_pos.X) == true ? 4 : -4) * dt, 0, 1);
            _ground = floorAt(_pos.X);
            _pos.Y = _ground - 6 - 2.5f * MathF.Sin(_t * 3) - _hover * (14 + 3 * MathF.Sin(_t * 5));  // floats over holes with a lil bob
            if (Ready && target is Vector2 t && MathF.Abs(t.X - _pos.X) < 30)
            {
                _faceLeft = t.X < _pos.X;
                _punch = PunchTime; _cool = Cooldown;
                Sfx.Play("golem_hit", 0.25f);  // lil thump
                return true;
            }
            return false;
        }

        public void Draw(SpriteBatch spriteBatch, float runnerHeight, float alpha, Texture2D shadow = null)
        {
            if (_sheet == null || !_placed) return;
            if (shadow != null)  // little shadow on the floor, fades out while it floats over a hole
                spriteBatch.Draw(shadow, new Vector2(_pos.X, _ground - 2), null, Color.Black * 0.45f * (1 - _hover) * alpha, 0f, new Vector2(shadow.Width / 2f), new Vector2(17f / shadow.Width, 4f / shadow.Height), SpriteEffects.None, 0f);
            int row, frame;
            if (_punch > 0) { row = RowPunch; frame = Math.Min(6, 3 + (int)((PunchTime - _punch) / 0.05f)); }
            else if (_moving) { row = RowWalk; frame = (int)(_t / 0.07f) % 10; }
            else { row = RowIdle; frame = (int)(_t / 0.15f) % 4; }
            float scale = runnerHeight * 0.264f / 46f;  // the art is 46px tall, about a quarter of your height
            spriteBatch.Draw(_sheet, _pos, new Rectangle(frame * Cell, row * Cell, Cell, Cell), Color.White * alpha, 0f, new Vector2(50, 70), scale,
                _faceLeft ? SpriteEffects.FlipHorizontally : SpriteEffects.None, 0f);
        }
    }
}
