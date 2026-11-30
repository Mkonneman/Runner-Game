using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Runner_Game
{
    /// <summary>
    /// Blue cave boss (placeholder shapes). Loops around the top of the arena dropping icicles, then a ! and it swoops
    /// down at you. After the swoop it hangs low catching its breath, that's when you smash it. Ice spike pits in the floor
    /// </summary>
    public class Bat : ShapeBoss
    {
        protected override int MaxHp => 20;
        public override Color Color => new(120, 180, 255);
        private enum State { Fly, Warn, Dive, Rest, Climb }
        private State _state = State.Fly;
        private float _flyFor = 3f, _dropTimer = 1f;
        private Vector2 _from, _to, _out;      // swoop: start, lowest point (at you), where it pulls out
        private int _dives;                    // raging it swoops twice in a row

        // Ice spike pits in the floor (screen x, width), land in one and it hurts and pops you out
        public static readonly (float X, float W)[] Pits = { (128, 64), (672, 64) };  // 2 floor tiles each, on the tile grid (the arena's scroll is a multiple of 32), long middle, short ledges
        public static bool InPit(float x) => Array.Exists(Pits, p => x >= p.X && x < p.X + p.W);
        private readonly List<Vector2> _icicles = new();
        private readonly List<float> _icicleVy = new();

        public Bat() { Pos = new Vector2(600, 130); Radius = 30; }

        private void Go(State s) { _state = s; T = 0; }

        protected override void Think(float dt, Runner runner, Action<string> hurt)
        {
            var me = runner.Bounds;
            float px = me.X + me.Width / 2;
            switch (_state)
            {
                case State.Fly:  // big lazy figure 8 across the top
                    Pos = new Vector2(427 + 290 * MathF.Sin(Life * 0.9f * Pace), 125 + 35 * MathF.Sin(Life * 1.8f * Pace));
                    if ((_dropTimer -= dt) <= 0)
                    {
                        _icicles.Add(Pos + new Vector2(0, Radius)); _icicleVy.Add(0);
                        _dropTimer = (Enraged ? 0.7f : 1.1f) * RandomHelper.NextFloat(0.8f, 1.2f);
                    }
                    if (T > _flyFor) { Go(State.Warn); _dives = Enraged ? 2 : 1; }
                    break;
                case State.Warn:  // stops dead with a ! and shivers
                    if (T > 0.6f / Pace) { Go(State.Dive); _from = Pos; _to = new Vector2(MathHelper.Clamp(px, 80, 774), Floor - 52); _out = new Vector2(_to.X + (_to.X > Pos.X ? 260 : -260), Floor - 72); }
                    break;
                case State.Dive:  // curve down to you, skims the floor, then levels out on the far side
                {
                    float k = MathHelper.Clamp(T / (0.9f / Pace), 0, 1), u = 1 - k;
                    var mid = 2 * _to - (_from + _out) / 2;  // control point so the curve passes through your spot
                    Pos = u * u * _from + 2 * u * k * mid + k * k * _out;
                    Pos.X = MathHelper.Clamp(Pos.X, 60, 794);
                    if (new CollisionExercise.Collisions.BoundingCircle(Pos, Radius * 0.85f).CollidesWith(me)) hurt("hit");
                    if (k >= 1) Go(State.Rest);
                    break;
                }
                case State.Rest:  // wings droop, hangs low and open
                    Pos.Y = Floor - 57 + 6 * MathF.Sin(Life * 4);
                    if (T > (Enraged ? 1.1f : 1.6f)) { if (--_dives > 0) Go(State.Warn); else Go(State.Climb); }
                    break;
                case State.Climb:
                    Pos += (new Vector2(427 + 290 * MathF.Sin(Life * 0.9f * Pace), 125) - Pos) * MathF.Min(1, dt * 4);
                    if (T > 0.8f) { Go(State.Fly); _flyFor = RandomHelper.NextFloat(2.5f, 4f) / Pace; }
                    break;
            }

            // Icicles fall, shatter on the floor
            for (int i = _icicles.Count - 1; i >= 0; i--)
            {
                _icicleVy[i] += 1100 * dt;
                _icicles[i] += new Vector2(0, _icicleVy[i] * dt);
                if (Touches(me, _icicles[i].X - 8, _icicles[i].Y - 26, 16, 30)) { hurt("rock"); _icicles.RemoveAt(i); _icicleVy.RemoveAt(i); continue; }
                if (_icicles[i].Y > Floor) { _icicles.RemoveAt(i); _icicleVy.RemoveAt(i); Sfx.Play("shield_bonk", 0.25f); }
            }

            // Spike pits: feet on the floor over one hurts and bounces you back out
            foreach (var (x, w) in Pits)
                if (runner.IsOnGround && px > x + 6 && px < x + w - 6) { hurt("pit"); runner.Bounce(0.75f); }
        }

        public override void Sweep(Vector2 point, float reach, Action<Vector2> fistBroken, Func<Vector2, float, bool> inSwing = null)
        {
            for (int i = _icicles.Count - 1; i >= 0; i--)
                if (inSwing?.Invoke(_icicles[i], 14) ?? Vector2.Distance(_icicles[i], point) < reach + 14) { fistBroken(_icicles[i]); _icicles.RemoveAt(i); _icicleVy.RemoveAt(i); }
        }
        protected override void ClearHazards() { _icicles.Clear(); _icicleVy.Clear(); }

        protected override void DrawBoss(SpriteBatch sb, float alpha, float fade)
        {
            // Pits: the floor's gap tiles (drawn by the arena) with the cave pit ice packed in tight
            foreach (var (x, w) in Pits)
            {
                for (float s = x + 20; s <= x + w - 20; s += 12) Fx?.DrawLoop(sb, SpriteFx.Kind.PitIce, new Vector2(s, Floor + 28), 0.7f, new Color(140, 195, 255) * alpha, Life * 0.6f + s * 0.0116f);  // small enough to stay inside the gap
            }
            foreach (var ice in _icicles)
            {
                FloorMark(sb, ice.X, 14, ice.Y / Floor, alpha);
                Spike(sb, ice.X, ice.Y - 26, 14, -26, new Color(190, 230, 255) * alpha);  // pointing down
            }

            var c = Flash(Color) * alpha * fade;
            bool resting = _state == State.Rest;
            float flap = resting ? -0.2f : MathF.Sin(Life * (_state == State.Dive ? 30 : 14));  // wings flap fast on the dive, droop when resting
            float shiver = _state == State.Warn ? MathF.Sin(Life * 80) * 3 : 0;
            var at = Pos + new Vector2(shiver, 0);
            for (int side = -1; side <= 1; side += 2)  // each wing: a fan of 3 spikes
                for (int k = 0; k < 3; k++)
                {
                    float wx = at.X + side * (Radius + 8 + k * 16);
                    Spike(sb, wx, at.Y + 4, 22, -(22 + 14 * flap) - k * 4, Color.Lerp(c, Color.Black, 0.35f));
                    Spike(sb, wx, at.Y + 4, 22, 14 + 18 * flap, Color.Lerp(c, Color.Black, 0.2f));
                }
            Circle(sb, at, Radius, c);
            Spike(sb, at.X - 14, at.Y - Radius + 6, 12, 18, c); Spike(sb, at.X + 14, at.Y - Radius + 6, 12, 18, c);  // ears
            Box(sb, at.X - 12, at.Y - 8, 7, 7, (Enraged ? Color.Red : Color.White) * alpha * fade);                    // eyes
            Box(sb, at.X + 5, at.Y - 8, 7, 7, (Enraged ? Color.Red : Color.White) * alpha * fade);
            Spike(sb, at.X - 6, at.Y + 10, 5, -8, Color.White * alpha * fade); Spike(sb, at.X + 6, at.Y + 10, 5, -8, Color.White * alpha * fade);  // fangs
            if (_state == State.Warn) Warn(sb, at - new Vector2(0, Radius + 34), alpha);
        }

        // Mini bat on the end of the health bar, dark outline, flashes when hit like the golem's head
        public override bool DrawIcon(SpriteBatch sb, Vector2 at, float alpha)
        {
            var c = Flash(Color) * alpha;
            for (int side = -1; side <= 1; side += 2)  // wings: two spikes each side
                for (int k = 0; k < 2; k++)
                {
                    float wx = at.X + side * (15 + k * 8);
                    Spike(sb, wx, at.Y + 3, 13, 14 - k * 4, Color.Black * 0.8f * alpha);
                    Spike(sb, wx, at.Y + 2, 9, 11 - k * 4, Color.Lerp(c, Color.Black, 0.35f));
                }
            Circle(sb, at, 15, Color.Black * 0.8f * alpha);
            Circle(sb, at, 13, c);
            Spike(sb, at.X - 7, at.Y - 9, 7, 9, c); Spike(sb, at.X + 7, at.Y - 9, 7, 9, c);  // ears
            var eye = (Enraged ? Color.Red : Color.White) * alpha;
            Box(sb, at.X - 6, at.Y - 4, 4, 4, eye); Box(sb, at.X + 2, at.Y - 4, 4, 4, eye);
            return true;
        }
    }
}
