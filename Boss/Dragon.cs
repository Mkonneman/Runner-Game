using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Runner_Game
{
    /// <summary>
    /// Ember cave boss (placeholder shapes). Hides in one of three pipes, smoke puffs out of the one he picks, then he pops up
    /// and lobs fireballs at you (they leave fire on the floor). Then he's out of breath hanging over the rim, smash him before he sinks
    /// </summary>
    public class Dragon : ShapeBoss
    {
        protected override int MaxHp => 22;
        public override Color Color => new(255, 120, 50);
        private enum State { Hide, Warn, Rise, Breathe, Tired, Sink }
        private State _state = State.Hide;
        private int _pipe = 1, _shots;
        private float _shotTimer;

        public static readonly float[] Pipes = { 190, 427, 664 };
        private const float PipeW = 64, PipeH = 90;
        private static float PipeTop => Floor - PipeH;
        private const float Gravity = 900f, FireLife = 1.4f, FireHalf = 26f;
        private readonly List<Vector2> _balls = new(), _ballVel = new();
        private readonly List<(float X, float Age)> _fires = new();  // burning patches on the floor

        public Dragon() { Pos = new Vector2(Pipes[1], PipeTop + 60); Radius = 30; }

        public override bool Hidden => _state is State.Hide or State.Warn;
        public override bool Immune => _state is State.Rise or State.Breathe;  // only out of breath can he be hurt

        private void Go(State s) { _state = s; T = 0; }

        protected override void Think(float dt, Runner runner, Action<string> hurt)
        {
            var me = runner.Bounds;
            float px = me.X + me.Width / 2, x = Pipes[_pipe];
            switch (_state)
            {
                case State.Hide:
                    Pos = new Vector2(x, PipeTop + 60);
                    if (T > 0.9f / Pace)
                    {
                        int next; do next = RandomHelper.Next(0, Pipes.Length - 1); while (next == _pipe && RandomHelper.Next(0, 2) > 0);  // usually a different pipe
                        _pipe = next; Go(State.Warn);
                    }
                    break;
                case State.Warn:  // smoke and a ! over the pipe he's in
                    Pos = new Vector2(x, PipeTop + 60);
                    if (T > 0.8f / Pace) { Go(State.Rise); Sfx.Play("golem_rise", 0.5f); }
                    break;
                case State.Rise:
                    Pos = new Vector2(x, MathHelper.Lerp(PipeTop + 60, PipeTop - 70, MathHelper.Clamp(T / 0.3f, 0, 1)));
                    if (T > 0.3f) { Go(State.Breathe); _shots = Enraged ? 5 : 3; _shotTimer = 0.15f; }
                    break;
                case State.Breathe:  // lobs fireballs that land around you
                    if ((_shotTimer -= dt) <= 0 && _shots > 0)
                    {
                        _shots--; _shotTimer = 0.32f / Pace;
                        float target = MathHelper.Clamp(px + RandomHelper.NextFloat(-90, 90), 40, 814), flight = 0.9f;
                        var from = Pos + new Vector2(MathF.Sign(target - Pos.X) * 26, 4);
                        _balls.Add(from);
                        _ballVel.Add(new Vector2((target - from.X) / flight, (Floor - 8 - from.Y - 0.5f * Gravity * flight * flight) / flight));
                        Sfx.Play("rocket", 0.35f);
                    }
                    if (_shots == 0 && T > 0.5f) Go(State.Tired);
                    break;
                case State.Tired:  // flops over the rim panting, this is the opening
                    Pos = new Vector2(x, MathHelper.Lerp(Pos.Y, PipeTop - 18 + 4 * MathF.Sin(Life * 5), MathF.Min(1, dt * 6)));
                    if (T > (Enraged ? 1.8f : 2.5f)) Go(State.Sink);
                    break;
                case State.Sink:
                    Pos = new Vector2(x, MathHelper.Lerp(PipeTop - 18, PipeTop + 60, MathHelper.Clamp(T / 0.3f, 0, 1)));
                    if (T > 0.3f) Go(State.Hide);
                    break;
            }

            for (int i = _balls.Count - 1; i >= 0; i--)
            {
                _ballVel[i] += new Vector2(0, Gravity * dt);
                _balls[i] += _ballVel[i] * dt;
                if (Touches(me, _balls[i].X - 11, _balls[i].Y - 11, 22, 22)) { hurt("fire"); _balls.RemoveAt(i); _ballVel.RemoveAt(i); continue; }
                if (_balls[i].Y >= Floor - 8) { _fires.Add((_balls[i].X, 0)); _balls.RemoveAt(i); _ballVel.RemoveAt(i); }
            }
            for (int i = _fires.Count - 1; i >= 0; i--)
            {
                var (fx, age) = _fires[i];
                if ((age += dt) > FireLife) { _fires.RemoveAt(i); continue; }
                _fires[i] = (fx, age);
                if (age > 0.1f && Touches(me, fx - FireHalf, Floor - 26, FireHalf * 2, 30)) hurt("fire");
            }
        }

        public override void Sweep(Vector2 point, float reach, Action<Vector2> fistBroken, Func<Vector2, float, bool> inSwing = null)
        {
            for (int i = _balls.Count - 1; i >= 0; i--)
                if (inSwing?.Invoke(_balls[i], 12) ?? Vector2.Distance(_balls[i], point) < reach + 12) { fistBroken(_balls[i]); _balls.RemoveAt(i); _ballVel.RemoveAt(i); }
        }
        protected override void ClearHazards() { _balls.Clear(); _ballVel.Clear(); _fires.Clear(); }

        protected override void DrawBoss(SpriteBatch sb, float alpha, float fade)
        {
            foreach (var (fx, age) in _fires)  // flickering flame tongues
            {
                float k = 1 - age / FireLife;
                for (int f = -2; f <= 2; f++)
                    Spike(sb, fx + f * 10, Floor + 2, 12, (16 + 10 * MathF.Sin(Life * 20 + f * 2 + fx)) * k + 4, Color.Lerp(new Color(255, 220, 80), new Color(255, 70, 20), (f + 2) / 4f) * alpha);
            }

            // Him: neck down into the pipe, round head, snout toward you (the pipe drawn after hides the bottom)
            if (!Hidden)
            {
                var c = Flash(Color) * alpha * fade;
                bool tired = _state == State.Tired;
                Box(sb, Pos.X - 14, Pos.Y, 28, PipeTop + 40 - Pos.Y, Color.Lerp(c, Color.Black, 0.25f));
                Circle(sb, Pos, Radius, c);
                Box(sb, Pos.X - 8, Pos.Y + (tired ? 6 : -4), 40, 18, c);                        // snout
                Spike(sb, Pos.X - 16, Pos.Y - Radius + 8, 12, 20, new Color(255, 230, 160) * alpha * fade);  // horns
                Spike(sb, Pos.X + 8, Pos.Y - Radius + 8, 12, 20, new Color(255, 230, 160) * alpha * fade);
                Box(sb, Pos.X + 2, Pos.Y - 10, 8, tired ? 3 : 8, Color.Black * alpha * fade);    // eye (squints when tired)
                if (tired && (int)(Life * 3) % 2 == 0) Circle(sb, Pos + new Vector2(36, -14 - (Life * 30 % 20)), 6, Color.Gray * 0.6f * alpha);  // panting smoke
                if (_state == State.Breathe) Circle(sb, Pos + new Vector2(32, 8), 9 + 3 * MathF.Sin(Life * 30), new Color(255, 200, 80) * alpha);  // fire in his mouth
            }

            for (int p = 0; p < Pipes.Length; p++)
            {
                bool warn = _state == State.Warn && p == _pipe;
                var pipe = warn ? Color.Lerp(new Color(70, 64, 64), new Color(255, 120, 40), 0.4f + 0.3f * MathF.Sin(Life * 20)) : new Color(70, 64, 64);
                Box(sb, Pipes[p] - PipeW / 2, PipeTop, PipeW, PipeH, pipe * alpha);
                Box(sb, Pipes[p] - PipeW / 2 - 6, PipeTop - 4, PipeW + 12, 16, Color.Lerp(pipe, Color.White, 0.15f) * alpha);  // rim
                Box(sb, Pipes[p] - PipeW / 2 + 6, PipeTop + 14, 6, PipeH - 14, Color.White * 0.12f * alpha);                     // shine
                if (warn)
                {
                    for (int s = 0; s < 3; s++) Circle(sb, new Vector2(Pipes[p] + (s - 1) * 14, PipeTop - 10 - (Life * 60 + s * 20) % 50), 8, Color.Gray * 0.5f * alpha);
                    Warn(sb, new Vector2(Pipes[p], PipeTop - 70), alpha);
                }
            }
            for (int i = 0; i < _balls.Count; i++)  // where each one comes down (solves its arc for the floor)
            {
                var (b, v) = (_balls[i], _ballVel[i]);
                float t = (-v.Y + MathF.Sqrt(MathF.Max(0, v.Y * v.Y + 2 * Gravity * (Floor - 8 - b.Y)))) / Gravity;
                FloorMark(sb, b.X + v.X * t, FireHalf, 1 - t / 0.9f, alpha);
            }
            foreach (var ball in _balls)
            {
                Circle(sb, ball, 13, new Color(255, 90, 20) * alpha);
                Circle(sb, ball, 7, new Color(255, 230, 120) * alpha);
            }
        }
    }
}
