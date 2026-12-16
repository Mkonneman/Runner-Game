using System;
using CollisionExercise.Collisions;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Runner_Game
{
    /// <summary>
    /// What the arena needs from a boss (the golem and the cave bosses all fit this)
    /// </summary>
    public interface IBoss
    {
        BoundingCircle Body { get; }
        float BarFill { get; }
        bool Immune { get; }
        bool Roaring { get; }  // between the two bars, can't be hurt
        bool Hidden { get; }
        bool Dying { get; }
        bool Dead { get; }
        bool Enraged { get; }
        void Wake();
        int Smash(Vector2 point, float reach, int damage, Action<Vector2> fistBroken, Func<Vector2, float, bool> inSwing = null);
        void Sweep(Vector2 point, float reach, Action<Vector2> fistBroken, Func<Vector2, float, bool> inSwing = null);
        void Update(float dt, Runner runner, Action<string> hurt, Action<Vector2> fistBroken, Action shoot, Action laserSound);
        void Draw(SpriteBatch spriteBatch, float alpha);
    }

    /// <summary>
    /// The three cave bosses (bat, dragon, plant). Health, getting hit, raging at half and
    /// crumbling are shared here, each boss does its own moves in Think and draws itself in DrawBoss
    /// </summary>
    public abstract class ShapeBoss : IBoss
    {
        public static float Floor = 452f;                        // arena floor top on screen (the arena sets it, the bat's sits higher)
        public static float Ground = 459f;                       // where your feet stand, a bit under the tile top (shadows go here)
        protected const float Left = 30f, Right = 824f, Ceiling = 40f;
        protected abstract int MaxHp { get; }
        public abstract Color Color { get; }                     // his main color (bar head, sparks)
        public int Hp { get; private set; }
        public Vector2 Pos;                                      // middle of his body
        protected float Radius = 40f;
        public Texture2D Pixel;                                  // white pixel, set by the arena
        public SpriteFont Font;                                  // for the ! warnings
        public Action Landed;                                    // big thud (the arena shakes)
        public Action<float> Knock;                              // shoves you away from this x if the hit landed (same shove as the golem's)
        public SpriteFx Fx;                                      // the arena's effects (cave pit ice, rock spikes)
        public RockDustParticleSystem Dust;                      // the arena's rock dust (big clouds in the entrances)
        public Texture2D Icicle;                                 // the caves' icicle art (the bat's ceiling)
        protected virtual float DamageScale => 1f;               // how much of a hit counts right now (the bat up high only takes half)
        private float _chip;                                      // leftover bits of part hits, they add up into whole ones
        protected float T, HitFlash, Bonk, Life, RageT, DieT = -1;
        protected bool Awake;
        protected virtual float CalmPace => 1f;                  // first phase speed (the plant's a bit quicker)
        protected float Pace => (Enraged ? 1.35f : CalmPace) * (Settings.Rocky ? 1.25f : 1f);  // raging (or Rocky), everything comes quicker
        private static Texture2D _disc;

        protected ShapeBoss() => Hp = MaxHp;

        public BoundingCircle Body => new(Pos, Radius);
        // Two bars like the golem: half his health each, the first can't spill into the second, and he roars in between
        private const float RoarTime = 2.4f;
        private static readonly float[] RoarStomps = { 0.35f, 1.05f, 1.75f };
        protected virtual int PhaseHp => MaxHp / 2;  // the second bar's size (the plant's first bar is bigger)
        private float _roarT = -1;  // -1 = not roaring
        public bool Roaring => _roarT >= 0;
        public float BarFill => Roaring ? MathHelper.Clamp((_roarT - 0.3f) / 1.5f, 0, 1) : Hp > PhaseHp ? (Hp - PhaseHp) / (float)(MaxHp - PhaseHp) : Hp / (float)PhaseHp;
        public virtual bool Open => false;                       // wide open right now (the arena's target gets bigger)
        public static Matrix View = Matrix.Identity;             // the arena's camera shake, for anything that clips itself
        public virtual bool Immune => false;
        public virtual bool Hidden => false;
        public bool Dying => DieT >= 0;
        public bool Dead => DieT > 1.4f;
        public bool Enraged => Awake && Hp <= PhaseHp;
        public void Wake() => Awake = true;
        // Its entrance while the arena's intro plays, before it wakes up
        protected float EnterT = -1;  // seconds into it, -1 = hasn't started
        public void Enter() => EnterT = 0;
        protected virtual void Entrance(float dt) { }
        public virtual Vector2 Spot => Pos;  // where it ends up after the entrance (the intro's camera pushes in on it)

        public int Smash(Vector2 point, float reach, int damage, Action<Vector2> fistBroken, Func<Vector2, float, bool> inSwing = null)
        {
            Sweep(point, reach, fistBroken, inSwing);
            bool reached = inSwing?.Invoke(Pos, Radius) ?? Vector2.Distance(Pos, point) < reach + Radius;
            if (!Awake || Dying || Hidden || !reached) return -1;
            if (Immune || Roaring) { Bonk = 0.25f; Sfx.Play("shield_bonk"); return 0; }
            float dealt = damage * DamageScale + _chip;
            _chip = dealt - (int)dealt;
            Hp = Math.Max(Hp > PhaseHp ? PhaseHp : 0, Hp - (int)dealt);
            HitFlash = 0.12f;
            Sfx.Play(Hp == 0 ? "golem_die" : "golem_hit", Hp == 0 ? 0.9f : 0.6f);
            if (Hp == 0) { DieT = 0; ClearHazards(); }
            return 1;
        }

        // Breaks anything he threw that the swing reaches
        public abstract void Sweep(Vector2 point, float reach, Action<Vector2> fistBroken, Func<Vector2, float, bool> inSwing = null);
        protected abstract void ClearHazards();

        private int _shownHp = -1;
        public void Update(float dt, Runner runner, Action<string> hurt, Action<Vector2> fistBroken, Action shoot, Action laserSound)
        {
            HitFlash -= dt; Bonk -= dt; Life += dt;
            if (_shownHp >= 0 && Hp < _shownHp && Fx != null)  // took damage (any source): the golem's big hit flash with sparks popping around it
            {
                Fx.Play(SpriteFx.Kind.Critical, Pos, 1.8f);
                for (int k = 0; k < 3; k++)
                    Fx.Play(k == 0 ? SpriteFx.Kind.SparkMedium : SpriteFx.Kind.SparkSmall, Pos + new Vector2(RandomHelper.NextFloat(-1, 1), RandomHelper.NextFloat(-1, 1)) * Radius * 0.6f, 2f, null, false, RandomHelper.NextFloat(0.8f, 1.2f));
            }
            _shownHp = Hp;
            if (Dying) { DieT += dt; return; }
            if (!Awake) { if (EnterT >= 0) { EnterT += dt; Entrance(dt); } return; }
            if (Enraged)
            {
                if (RageT == 0) { Sfx.Play("boss_rage", 0.85f, 0f); _roarT = 0; ClearHazards(); }  // snaps at half health: roars while the bar fills back up
                RageT += dt;
            }
            if (Roaring)  // stomps like the golem, frozen mid-move till it's done
            {
                foreach (float s in RoarStomps)
                    if (_roarT < s && _roarT + dt >= s) { Landed?.Invoke(); Sfx.Play("slam", 0.7f, -0.3f); Rumble.Slam(); Fx?.Play(SpriteFx.Kind.SparkMedium, Pos, 2.4f, Color.Red); Stomp(); }
                if ((_roarT += dt) > RoarTime) _roarT = -1;
                return;
            }
            T += dt;
            Think(dt, runner, hurt);
        }
        protected abstract void Think(float dt, Runner runner, Action<string> hurt);
        protected virtual void Stomp() { }  // each stomp of the roar into phase two
        // Hurts you and knocks you back away from x, like the golem's hits
        protected void Hit(Action<string> hurt, string kind, float fromX) { hurt(kind); Knock?.Invoke(fromX); }

        public void Draw(SpriteBatch spriteBatch, float alpha)
        {
            float fade = Dying ? MathHelper.Clamp(1 - DieT / 1.2f, 0, 1) : 1;
            var keep = Pos;
            if (Roaring) Pos.X += MathF.Sin(Life * 70) * 3;  // shakes while he roars
            DrawBoss(spriteBatch, alpha, fade);
            Pos = keep;
        }
        protected abstract void DrawBoss(SpriteBatch sb, float alpha, float fade);
        public virtual void DrawBack(SpriteBatch sb, float alpha) { }  // anything that goes behind the floor tiles (the dragon's floor pipes)

        // Little picture of him for the end of the health bar, false = none (the arena draws a dot)
        public virtual bool DrawIcon(SpriteBatch sb, Vector2 at, float alpha) => false;

        // ---- drawing helpers (flash tint, boxes, circles, spikes, lines)
        protected virtual float RageRed => 0.25f;  // how red it goes raging
        protected Color Flash(Color c) => HitFlash > 0 ? new Color(255, 150, 150) : Bonk > 0 ? (Settings.CalmFlash ? Color.Lerp(c, Color.White, 0.4f) : Color.White) : Enraged ? Color.Lerp(c, Color.Red, RageRed + 0.1f * MathF.Sin(Life * 8)) : c;
        // Shadow on the floor under something in the air (r = its radius), none where there's no floor
        protected void Shadow(SpriteBatch sb, Vector2 at, float r, float alpha) { if (Solid(at.X)) Hud.DropShadow(sb, at.X, Ground, at.Y + r, r * 2.2f, alpha); }
        protected virtual bool Solid(float x) => true;  // the bat's pits aren't
        protected void Box(SpriteBatch sb, float x, float y, float w, float h, Color c) => sb.Draw(Pixel, new Rectangle((int)x, (int)y, (int)MathF.Max(1, w), (int)MathF.Max(1, h)), c);
        protected void Circle(SpriteBatch sb, Vector2 center, float r, Color c)
        {
            if (_disc == null)
            {
                const int D = 64;
                var data = new Color[D * D];
                for (int i = 0; i < data.Length; i++) data[i] = Color.White * MathHelper.Clamp(D / 2f - Vector2.Distance(new Vector2(i % D + 0.5f, i / D + 0.5f), new Vector2(D / 2f)), 0, 1);
                _disc = new Texture2D(sb.GraphicsDevice, D, D);
                _disc.SetData(data);
            }
            sb.Draw(_disc, center, null, c, 0f, new Vector2(32), r / 32f, SpriteEffects.None, 0f);
        }
        // Triangle standing on (x, baseY), h > 0 points up, h < 0 points down
        protected void Spike(SpriteBatch sb, float x, float baseY, float w, float h, Color c)
        {
            int n = (int)MathF.Abs(h);
            for (int i = 0; i < n; i++)
            {
                float rw = w * (1 - i / (float)n);
                sb.Draw(Pixel, new Rectangle((int)(x - rw / 2), (int)(baseY - MathF.Sign(h) * i), (int)MathF.Max(1, rw), 1), c);
            }
        }
        // Same warnings as the golem: blinking red ! over his head before a move (none on Rocky)
        protected void Warn(SpriteBatch sb, Vector2 at, float alpha)
        {
            if (Font == null || Settings.Rocky || (int)(Life * 10) % 2 != 0) return;
            var size = Font.MeasureString("!") * 1.6f;
            sb.DrawString(Font, "!", at - size / 2, Color.Red * alpha, 0f, Vector2.Zero, 1.6f, SpriteEffects.None, 0f);
        }
        // and the red floor bar (fills in as it gets close) with a blinking ! where something's coming up or down
        protected void FloorMark(SpriteBatch sb, float x, float half, float fill, float alpha, bool bang = true)
        {
            if (Settings.Rocky) return;
            for (float wx = x - half; wx < x + half; wx += 4)
                sb.Draw(Pixel, new Rectangle((int)wx, (int)Floor - 6, 4, 6), Color.Red * (0.25f + 0.45f * MathHelper.Clamp(fill, 0, 1)) * alpha);
            if (bang && Font != null && (int)(Life * 10) % 2 == 0)
                sb.DrawString(Font, "!", new Vector2(x - 10, Floor - 90), Color.Red * alpha, 0f, Vector2.Zero, 1.4f, SpriteEffects.None, 0f);
        }
        // Straight strip from a to b (vines)
        protected void Line(SpriteBatch sb, Vector2 a, Vector2 b, float thick, Color c)
        {
            var d = b - a;
            sb.Draw(Pixel, a, null, c, MathF.Atan2(d.Y, d.X), new Vector2(0, 0.5f), new Vector2(d.Length() + thick * 0.5f, thick), SpriteEffects.None, 0f);
        }
        protected static bool Touches(BoundingRectangle me, float x, float y, float w, float h) => me.CollidesWith(new BoundingRectangle(x, y, w, h));
        // A beam from a to b, half = how far it reaches either side of its middle line, checked every few px along it
        protected static bool TouchesBeam(BoundingRectangle me, Vector2 a, Vector2 b, float half)
        {
            float len = Vector2.Distance(a, b);
            for (float s = 0; s <= len; s += 6)
            {
                var p = Vector2.Lerp(a, b, len > 0 ? s / len : 0);
                if (p.X > me.Left - half && p.X < me.Right + half && p.Y > me.Top - half && p.Y < me.Top + me.Height + half) return true;
            }
            return false;
        }
    }
}
