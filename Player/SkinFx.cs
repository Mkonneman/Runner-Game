using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Content;
using Microsoft.Xna.Framework.Graphics;

namespace Runner_Game
{
    /// <summary>
    /// Little particle flair for each skin, scaled by the "Skin effects" setting (0 = off)
    /// Explorer: boot dust, Traveller: red leaves, Thief: purple smoke, Soldier: shell casings on smash/land,
    /// Ninja: afterimages while dashing/jumping, Hazmat: toxic drips, Spacesuit: star twinkles
    /// </summary>
    public class SkinFx
    {
        private struct Bit { public Vector2 Pos, Vel; public float Age, Life, Size, Gravity, Spin; public Color Color; public bool Bounce, Star, Bubble, Follow; public int Sheet; }  // Follow = moves along with him  // Sheet = index into Sheets + 1 (0 = none)

        private static Texture2D _bubbles;  // grey bubble sheet, tinted to the skin's color
        // Extra sprite sheet flair per worn skin (recolors get their own on top of the base skin's): file, frame width, size, per second
        private static readonly (ItemId Skin, string File, int W, float Scale, float PerSecond)[] Sheets = {
            (ItemId.SkinTraveller, "skin_hearts", 48, 1f, 1.2f),
            (ItemId.SkinGoldenExplorer, "skin_coins", 16, 1.6f, 3f),
            (ItemId.SkinRetroExplorer, "skin_trail", 32, 1.4f, 2f),
            (ItemId.SkinRoyalTraveller, "skin_twinkle", 16, 1.6f, 3f),
            (ItemId.SkinGlitchThief, "skin_shock", 44, 1f, 1.2f),
            (ItemId.SkinFrostSoldier, "skin_frost", 24, 1.2f, 2f),
            (ItemId.SkinVoidNinja, "skin_spiral", 48, 0.9f, 0.8f),
            (ItemId.SkinCrimsonNinja, "skin_drips", 48, 1f, 1.2f),
            (ItemId.SkinNegativeSpacesuit, "skin_firework", 64, 0.9f, 0.8f),
        };
        private static Texture2D[] _sheets;
        private const float SheetAlpha = 0.9f, BitAlpha = 0.75f;
        private Vector2? _lastPos;  // where he was last frame, following bits get dragged along by the difference
        private static float Envelope(Bit p) => MathHelper.Clamp(p.Age / (p.Life * 0.15f), 0, 1) * MathHelper.Clamp((p.Life - p.Age) / (p.Life * 0.4f), 0, 1);  // quick fade in, slow fade out  // sheet flair 75%, the little pixel bits a lil more see-through

        public static void Load(ContentManager content)
        {
            _bubbles = content.Load<Texture2D>("Images/Fx/skin_bubbles");
            _sheets = Array.ConvertAll(Sheets, s => content.Load<Texture2D>("Images/Fx/" + s.File));
        }
        private readonly int _sheet;      // which Sheets entry the worn skin has (-1 = none)
        private readonly List<Bit> _bits = new();
        private readonly List<(Vector2 Pos, float Age)> _ghosts = new();  // ninja afterimages
        private readonly ItemId _skin;
        private float _emit;              // carries over fractional particles between frames
        private bool _wasOnGround = true;
        private float _ghostTimer;

        private readonly Color[] _fx;     // recolored skins swap the particle colors for these

        public SkinFx()
        {
            var worn = Shop.Equipped(Slot.Skin) ?? ItemId.SkinExplorer;
            _skin = Shop.Get(worn).BaseSkin ?? worn;
            _fx = Shop.Get(worn).Fx;
            _sheet = Array.FindIndex(Sheets, s => s.Skin == worn);
        }

        private static float Amount => Settings.SkinFxAmount;

        private void Add(Vector2 pos, Vector2 vel, float life, float size, Color color, float gravity = 0, bool bounce = false, bool star = false, bool bubble = false)
            => _bits.Add(new Bit { Pos = pos, Vel = vel, Life = life, Size = size, Color = _fx == null ? color : _fx[RandomHelper.Next(0, _fx.Length - 1)], Gravity = gravity, Bounce = bounce, Star = star, Bubble = bubble, Follow = bubble, Spin = RandomHelper.NextFloat(0, 6) });

        // Spawns this many per second (times the setting), keeps the leftovers so low rates still come out
        private int Rate(float perSecond, float dt)
        {
            _emit += perSecond * Amount * dt;
            int n = (int)_emit; _emit -= n; return n;
        }

        /// <summary>
        /// Call once a frame. floorY = where casings and drips bounce/splat, smashed = he swung this frame
        /// </summary>
        public void Update(float dt, Runner runner, float floorY, bool smashed)
        {
            var b = runner.Bounds;
            var feet = new Vector2(runner.Position.X, b.Bottom);
            var back = new Vector2(b.X + 4, b.Y + b.Height * 0.4f);
            bool onGround = runner.IsOnGround, landed = onGround && !_wasOnGround, jumped = !onGround && _wasOnGround;
            bool dashing = runner.Velocity != Vector2.Zero, running = runner.IsMoving;
            _wasOnGround = onGround;

            if (Amount > 0)
                switch (_skin)
                {
                    case ItemId.SkinExplorer:
                        if (onGround && running) for (int i = Rate(10, dt); i > 0; i--) Add(feet + new Vector2(RandomHelper.NextFloat(-10, 6), 0), new Vector2(RandomHelper.NextFloat(-80, -30), RandomHelper.NextFloat(-30, -5)), 0.5f, 3, new Color(150, 130, 100));
                        if (landed) for (int i = 0; i < 6 * Amount; i++) Add(feet, new Vector2(RandomHelper.NextFloat(-90, 90), RandomHelper.NextFloat(-40, -10)), 0.5f, 3, new Color(150, 130, 100));
                        break;
                    case ItemId.SkinTraveller:
                        if (running) for (int i = Rate(5, dt); i > 0; i--) Add(back, new Vector2(RandomHelper.NextFloat(-120, -60), RandomHelper.NextFloat(-20, 20)), 1.2f, 4, RandomHelper.Next(0, 1) == 0 ? new Color(200, 60, 40) : new Color(230, 120, 40), gravity: 40);
                        break;
                    case ItemId.SkinThief:
                        if (running) for (int i = Rate(14, dt); i > 0; i--) Add(back + new Vector2(0, RandomHelper.NextFloat(-20, 30)), new Vector2(RandomHelper.NextFloat(-70, -30), RandomHelper.NextFloat(-25, -5)), 0.45f, 6, new Color(110, 60, 160));
                        break;
                    case ItemId.SkinSoldier:
                        if (smashed || landed)
                            for (int i = 0; i < 3 * Amount + 0.5f; i++) Add(new Vector2(b.X + b.Width / 2, b.Y + 40), new Vector2(RandomHelper.NextFloat(-160, -40), RandomHelper.NextFloat(-260, -160)), 1.4f, 3, new Color(230, 180, 70), gravity: 900, bounce: true);
                        break;
                    case ItemId.SkinNinja:
                        if ((dashing || !onGround) && (_ghostTimer -= dt) <= 0 && Amount > 0)
                        {
                            _ghosts.Add((runner.Position, 0));
                            _ghostTimer = 0.05f / Amount;
                        }
                        break;
                    case ItemId.SkinHazmat:
                        for (int i = Rate(2.5f, dt); i > 0; i--) Add(new Vector2(RandomHelper.NextFloat(b.X + 6, b.Right - 6), b.Y + RandomHelper.NextFloat(20, b.Height * 0.75f)), new Vector2(0, -14), 18 / 15f, b.Height / 58f, new Color(120, 255, 90), bubble: true);  // bubbles rising off the suit
                        break;
                    case ItemId.SkinSpacesuit:
                        for (int i = Rate(4, dt); i > 0; i--) Add(new Vector2(RandomHelper.NextFloat(b.X - 20, b.Right + 20), RandomHelper.NextFloat(b.Y - 20, b.Bottom)), new Vector2(-60, 0), 0.6f, 5, new Color(200, 230, 255), star: true);
                        break;
                }

            if (_sheet >= 0 && _sheets != null && Amount > 0)  // sheet flair drifting off his body, plays once over its life
            {
                var (_, _, w, scale, perSecond) = Sheets[_sheet];
                float life = _sheets[_sheet].Width / w / 15f;
                for (int i = Rate(perSecond * 2, dt); i > 0; i--)
                    _bits.Add(new Bit { Pos = new Vector2(RandomHelper.NextFloat(b.X - 6, b.Right + 6), b.Y + RandomHelper.NextFloat(0, b.Height * 0.8f)), Vel = new Vector2(RandomHelper.NextFloat(-8, 8), -12), Life = life, Size = 1.15f * scale * b.Height / 58f, Color = Color.White, Sheet = _sheet + 1, Follow = true });
            }

            var moved = _lastPos is Vector2 last ? runner.Position - last : Vector2.Zero;
            _lastPos = runner.Position;
            if (moved.LengthSquared() > 200 * 200) moved = Vector2.Zero;  // teleported (arena walk in), don't fling them
            for (int i = _bits.Count - 1; i >= 0; i--)
            {
                var p = _bits[i];
                if (p.Follow) p.Pos += moved;
                p.Age += dt;
                p.Vel.Y += p.Gravity * dt;
                p.Pos += p.Vel * dt;
                if (p.Bounce && p.Pos.Y > floorY) { p.Pos.Y = floorY; p.Vel.Y *= -0.35f; p.Vel.X *= 0.6f; }  // casings clink, drips splat
                if (p.Age > p.Life) _bits.RemoveAt(i); else _bits[i] = p;
            }
            for (int i = _ghosts.Count - 1; i >= 0; i--)
            {
                _ghosts[i] = (_ghosts[i].Pos - new Vector2(150 * dt, 0), _ghosts[i].Age + dt);  // trail behind him
                if (_ghosts[i].Age > 0.25f) _ghosts.RemoveAt(i);
            }
        }

        /// <summary>
        /// Ninja afterimages, drawn before him so they sit behind
        /// </summary>
        public void DrawBehind(SpriteBatch spriteBatch, Runner runner, float alpha)
        {
            if (_ghosts.Count == 0) return;
            var keepPos = runner.Position; var keepColor = runner.Color;
            foreach (var (pos, age) in _ghosts)
            {
                runner.Position = pos;
                runner.Color = (_fx == null ? new Color(40, 40, 60) : _fx[0]) * (0.5f * (1 - age / 0.25f) * Amount * alpha);
                runner.Draw(new GameTime(), spriteBatch);  // zero time so his animation doesn't skip ahead
            }
            runner.Position = keepPos; runner.Color = keepColor;
        }

        public void Draw(SpriteBatch spriteBatch, Texture2D pixel, float alpha)
        {
            foreach (var p in _bits)
            {
                float fade = (1 - p.Age / p.Life) * alpha * BitAlpha * MathHelper.Clamp(Amount * 1.5f, 0, 1);
                int s = (int)p.Size;
                if (p.Sheet > 0)  // the sheet fades itself
                {
                    var tex = _sheets[p.Sheet - 1]; int w = Sheets[p.Sheet - 1].W;
                    int frame = Math.Min(tex.Width / w - 1, (int)(p.Age * 15));
                    spriteBatch.Draw(tex, p.Pos, new Rectangle(frame * w, 0, w, tex.Height), Color.White * alpha * SheetAlpha * Envelope(p) * MathHelper.Clamp(Amount * 1.5f, 0, 1), 0f, new Vector2(w / 2f, tex.Height / 2f), p.Size, SpriteEffects.None, 0f);
                }
                else if (p.Bubble && _bubbles != null)  // the sheet plays once over its life (it fades itself)
                {
                    int frame = Math.Min(_bubbles.Width / 32 - 1, (int)(p.Age * 15));
                    spriteBatch.Draw(_bubbles, p.Pos, new Rectangle(frame * 32, 0, 32, _bubbles.Height), p.Color * alpha * BitAlpha * Envelope(p) * MathHelper.Clamp(Amount * 1.5f, 0, 1), 0f, new Vector2(16, 47), p.Size, SpriteEffects.None, 0f);
                }
                else if (p.Star)  // little 4 point twinkle that pulses
                {
                    int arm = (int)(s * MathF.Sin(p.Age / p.Life * MathF.PI)) + 1;
                    spriteBatch.Draw(pixel, new Rectangle((int)p.Pos.X - arm, (int)p.Pos.Y, arm * 2 + 1, 1), p.Color * fade);
                    spriteBatch.Draw(pixel, new Rectangle((int)p.Pos.X, (int)p.Pos.Y - arm, 1, arm * 2 + 1), p.Color * fade);
                }
                else spriteBatch.Draw(pixel, new Rectangle((int)p.Pos.X - s / 2, (int)p.Pos.Y - s / 2, s, s), p.Color * fade);
            }
        }
    }
}
