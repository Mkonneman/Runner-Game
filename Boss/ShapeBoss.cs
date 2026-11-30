using System;
using System.Collections.Generic;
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
    /// Cave boss drawn with boxes and circles for now (art comes later). Health, getting hit, raging at half and
    /// crumbling are shared here, each boss does its own moves in Think and draws itself in DrawBoss
    /// </summary>
    public abstract class ShapeBoss : IBoss
    {
        public static float Floor = 452f;                        // arena floor top on screen (the arena sets it, the bat's sits higher)
        protected const float Left = 30f, Right = 824f, Ceiling = 40f;
        protected abstract int MaxHp { get; }
        public abstract Color Color { get; }                     // his main color (bar head, sparks)
        public int Hp { get; private set; }
        public Vector2 Pos;                                      // middle of his body
        protected float Radius = 40f;
        public Texture2D Pixel;                                  // white pixel, set by the arena
        public SpriteFont Font;                                  // for the ! warnings
        public Action Landed;                                    // big thud (the arena shakes)
        public SpriteFx Fx;                                      // the arena's effects (cave pit ice, rock spikes)
        public bool Pick;                                        // this swing is the Sacred Pick (set by the arena)
        protected virtual bool NeedsPick => false;               // only the pick hurts him
        protected float T, HitFlash, Bonk, Life, RageT, DieT = -1;
        protected bool Awake;
        protected float Pace => (Enraged ? 1.35f : 1f) * (Settings.Rocky ? 1.25f : 1f);  // raging (or Rocky), everything comes quicker
        private static Texture2D _disc;

        protected ShapeBoss() => Hp = MaxHp;

        public BoundingCircle Body => new(Pos, Radius);
        public float BarFill => Hp / (float)MaxHp;
        public virtual bool Immune => false;
        public virtual bool Hidden => false;
        public bool Dying => DieT >= 0;
        public bool Dead => DieT > 1.4f;
        public bool Enraged => Awake && Hp <= MaxHp / 2;
        public void Wake() => Awake = true;

        public int Smash(Vector2 point, float reach, int damage, Action<Vector2> fistBroken, Func<Vector2, float, bool> inSwing = null)
        {
            Sweep(point, reach, fistBroken, inSwing);
            bool reached = inSwing?.Invoke(Pos, Radius) ?? Vector2.Distance(Pos, point) < reach + Radius;
            if (!Awake || Dying || Hidden || !reached) return -1;
            if (Immune || NeedsPick && !Pick) { Bonk = 0.25f; Sfx.Play("shield_bonk"); return 0; }
            Hp = Math.Max(0, Hp - damage);
            HitFlash = 0.12f;
            Sfx.Play(Hp == 0 ? "golem_die" : "golem_hit", Hp == 0 ? 0.9f : 0.6f);
            if (Hp == 0) { DieT = 0; ClearHazards(); }
            return 1;
        }

        // Breaks anything he threw that the swing reaches
        public abstract void Sweep(Vector2 point, float reach, Action<Vector2> fistBroken, Func<Vector2, float, bool> inSwing = null);
        protected abstract void ClearHazards();

        public void Update(float dt, Runner runner, Action<string> hurt, Action<Vector2> fistBroken, Action shoot, Action laserSound)
        {
            HitFlash -= dt; Bonk -= dt; Life += dt;
            if (Dying) { DieT += dt; return; }
            if (!Awake) return;
            if (Enraged)
            {
                if (RageT == 0) { Sfx.Play("boss_rage", 0.85f, 0f); Landed?.Invoke(); Rumble.Slam(); }  // snaps at half health
                RageT += dt;
            }
            T += dt;
            Think(dt, runner, hurt);
        }
        protected abstract void Think(float dt, Runner runner, Action<string> hurt);

        public void Draw(SpriteBatch spriteBatch, float alpha)
        {
            float fade = Dying ? MathHelper.Clamp(1 - DieT / 1.2f, 0, 1) : 1;
            DrawBoss(spriteBatch, alpha, fade);
        }
        protected abstract void DrawBoss(SpriteBatch sb, float alpha, float fade);

        // Little picture of him for the end of the health bar, false = none (the arena draws a dot)
        public virtual bool DrawIcon(SpriteBatch sb, Vector2 at, float alpha) => false;

        // ---- placeholder shapes
        protected Color Flash(Color c) => HitFlash > 0 ? new Color(255, 150, 150) : Bonk > 0 ? Color.White : Enraged ? Color.Lerp(c, Color.Red, 0.25f + 0.1f * MathF.Sin(Life * 8)) : c;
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
        protected void FloorMark(SpriteBatch sb, float x, float half, float fill, float alpha)
        {
            if (Settings.Rocky) return;
            for (float wx = x - half; wx < x + half; wx += 4)
                sb.Draw(Pixel, new Rectangle((int)wx, (int)Floor - 6, 4, 6), Color.Red * (0.25f + 0.45f * MathHelper.Clamp(fill, 0, 1)) * alpha);
            if (Font != null && (int)(Life * 10) % 2 == 0)
                sb.DrawString(Font, "!", new Vector2(x - 10, Floor - 90), Color.Red * alpha, 0f, Vector2.Zero, 1.4f, SpriteEffects.None, 0f);
        }
        // Straight strip from a to b (vines)
        protected void Line(SpriteBatch sb, Vector2 a, Vector2 b, float thick, Color c)
        {
            var d = b - a;
            sb.Draw(Pixel, a, null, c, MathF.Atan2(d.Y, d.X), new Vector2(0, 0.5f), new Vector2(d.Length() + thick * 0.5f, thick), SpriteEffects.None, 0f);
        }
        protected static bool Touches(BoundingRectangle me, float x, float y, float w, float h) => me.CollidesWith(new BoundingRectangle(x, y, w, h));
    }
}
