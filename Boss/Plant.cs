using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Runner_Game
{
    /// <summary>
    /// Moss cave boss (placeholder shapes). Rooted on the right, head up high on its stem. Moves: a vine drops off the
    /// ceiling and grabs you (drags you toward its mouth), root spikes punch up in a line, a low whip sweeps the floor,
    /// and a bite if you're standing in front of it. After each one its head flops down, only the Sacred Pick hurts it then
    /// </summary>
    public class Plant : ShapeBoss
    {
        protected override int MaxHp => 24;
        public override Color Color => new(110, 210, 90);
        private enum State { Pick, Grab, Roots, Whip, Bite, Tired, Rise }
        private State _state = State.Pick;
        private const float RootX = 700, HighY = 210, LowY = 395;
        private static readonly Vector2 Up = new(RootX - 30, HighY), Rear = new(RootX + 10, 290), Down = new(RootX - 110, LowY);
        private static readonly float[] Hanging = { 120, 240, 360, 480 };  // vines hanging off the ceiling (arena decor)
        private int _last = -1;
        private float _whipLen;

        // Grab: same mean vine as the caves, curls down over you, lunges at you and holds you while it reels you in
        private int _vine;                     // 0 curling (the tell), 1 lunging, 2 holding, 3 pulling back
        private Vector2 _vineFrom, _vineTip, _vineAim;
        private Runner _held;
        private const float GrabWarn = 0.7f, GrabHold = 0.9f, GrabSpeed = 900f, GrabPull = 260f;
        private static readonly Color VineColor = new(35, 105, 35);

        // Roots: the golem's floor spikes, one after another toward you
        private readonly List<(float X, float Age)> _roots = new();
        private const float RootWarn = 0.55f, RootGap = 115f;
        private static bool RootUp(float age) => age > RootWarn + 0.07f && age < RootWarn + 0.48f;  // same window as the golem's

        // Bite: only when you're close, rears back then snaps its head forward along the floor
        private const float BiteRange = 330f, BiteWarn = 0.5f, BiteSnap = 0.14f;
        private static readonly Vector2 BiteTo = new(RootX - 280, LowY);

        public override bool Immune => _state != State.Tired;  // shielded unless its head is down
        protected override bool NeedsPick => true;

        public Plant() { Pos = Up; Radius = 38; }

        private void Go(State s) { _state = s; T = 0; }

        protected override void Think(float dt, Runner runner, Action<string> hurt)
        {
            var me = runner.Bounds;
            float px = me.X + me.Width / 2;
            var chest = new Vector2(px, me.Y + me.Height * 0.35f);
            switch (_state)
            {
                case State.Pick:  // sways up high, then picks a move it didn't just do
                    Pos = Vector2.Lerp(Pos, Up + new Vector2(14 * MathF.Sin(Life * 2), 0), MathF.Min(1, dt * 5));
                    if (T > 0.7f / Pace)
                    {
                        int move;
                        if (px > RootX - BiteRange && _last != 3 && RandomHelper.Next(0, 4) > 0) move = 3;  // you're right in front of it
                        else do move = RandomHelper.Next(0, 2); while (move == _last);
                        _last = move;
                        if (move == 0) { Go(State.Grab); _vine = 0; _vineFrom = new Vector2(MathHelper.Clamp(px, Left + 40, RootX - 160), Ceiling - 14); _vineTip = _vineFrom; }
                        else if (move == 1) { Go(State.Roots); for (int k = 0; k < 5; k++) _roots.Add((RootX - 90 - k * RootGap, -k * 0.28f / Pace)); }  // negative age = not yet
                        else if (move == 2) { Go(State.Whip); _whipLen = 0; }
                        else Go(State.Bite);
                    }
                    break;
                case State.Grab:
                    switch (_vine)
                    {
                        case 0:  // dangles down over you, drifting after you, then locks on
                            _vineFrom.X = MathHelper.Lerp(_vineFrom.X, MathHelper.Clamp(px, Left + 40, RootX - 160), MathF.Min(1, dt * 2));
                            _vineTip = _vineFrom + new Vector2(0, 40 + 50 * T * Pace / GrabWarn);
                            if (T > GrabWarn / Pace) { _vine = 1; _vineAim = chest; Sfx.Play("slam", 0.4f, 0.3f); }
                            break;
                        case 1:  // shoots at where you were, a lil past it
                            var dir = _vineAim - _vineFrom;
                            _vineTip += dir / MathF.Max(1, dir.Length()) * GrabSpeed * dt;
                            if (runner.Held <= 0 && !Settings.Invincible && Touches(me, _vineTip.X - 8, _vineTip.Y - 8, 16, 16))
                            {
                                // Got him, stuck for a bit (combo's gone), smash the vine to get out early
                                _vine = 2; T = 0; _held = runner;
                                runner.Held = GrabHold;
                                RunStats.Hurt();
                                Sfx.Play("slam", 0.5f, -0.5f);
                                Rumble.Play("vine_grab");
                            }
                            else if (Vector2.Distance(_vineFrom, _vineTip) > dir.Length() + 60) _vine = 3;  // missed
                            break;
                        case 2:  // reels him toward its mouth till his time's up
                            float step = MathHelper.Clamp(RootX - 220 - runner.Position.X, -GrabPull * dt, GrabPull * dt);
                            runner.Position = new Vector2(MathHelper.Clamp(runner.Position.X + step, runner.MinX, runner.MaxX), runner.Position.Y);
                            _vineTip = chest;
                            if (runner.Held <= 0) CutVine();
                            break;
                        case 3:  // pulls back up, then bites if it dragged you close
                            _vineTip = Vector2.Lerp(_vineTip, _vineFrom, MathF.Min(1, dt * 8));
                            if (Vector2.Distance(_vineTip, _vineFrom) < 8) { if (px > RootX - BiteRange) { _last = 3; Go(State.Bite); } else Go(State.Tired); }
                            break;
                    }
                    break;
                case State.Roots:  // spikes punch up in a line toward the left
                    if (_roots.Count == 0) Go(State.Tired);
                    break;
                case State.Whip:  // leans back, then a low vine lashes across the floor and back
                {
                    float lean = 0.6f / Pace;
                    if (T > lean) _whipLen = MathF.Min(RootX - 20, _whipLen + 1300 * dt);
                    if (T > lean && Touches(me, RootX - _whipLen, Floor - 26, _whipLen, 20)) hurt("vine");
                    if (_whipLen >= RootX - 20 && T > lean + 0.7f) Go(State.Tired);
                    break;
                }
                case State.Bite:  // rears back (the tell), then the head snaps forward low
                {
                    float warn = BiteWarn / Pace;
                    if (T < warn) Pos = Vector2.Lerp(Pos, Rear, MathF.Min(1, dt * 8));
                    else if (T < warn + BiteSnap)
                    {
                        if (T - dt < warn) Sfx.Play("slam", 0.5f, 0.5f);
                        Pos = Vector2.Lerp(Rear, BiteTo, (T - warn) / BiteSnap);
                        if (Touches(me, Pos.X - Radius, Pos.Y - Radius, Radius * 2, Radius * 2)) hurt("bite");
                    }
                    else { Pos = BiteTo; if (T > warn + 0.4f) Go(State.Tired); }
                    break;
                }
                case State.Tired:  // head flops down, it's open
                    Pos = Vector2.Lerp(Pos, Down, MathF.Min(1, dt * 6));
                    _whipLen = MathF.Max(0, _whipLen - 1600 * dt);
                    if (T > (Enraged ? 1.4f : 2f)) Go(State.Rise);
                    break;
                case State.Rise:
                    Pos = Vector2.Lerp(Pos, Up, MathF.Min(1, dt * 5));
                    if (T > 0.5f) Go(State.Pick);
                    break;
            }

            for (int i = _roots.Count - 1; i >= 0; i--)
            {
                var (x, age) = _roots[i];
                age += dt;
                if (age > RootWarn + 0.6f) { _roots.RemoveAt(i); continue; }
                if (age - dt < RootWarn && age >= RootWarn) { Fx?.Play(SpriteFx.Kind.Spike, new Vector2(x, Floor + 4), 1.6f, null, false, 1.8f); Sfx.Play("slam", 0.35f, 0.4f); }
                _roots[i] = (x, age);
                if (RootUp(age) && Touches(me, x - 26, Floor - 110, 52, 110)) hurt("vine");
            }
        }

        // Lets go of him and the vine heads back up
        private void CutVine()
        {
            if (_held != null) _held.Held = 0;
            _held = null;
            if (_vine is 1 or 2) _vine = 3;
        }

        // A swing through the grab vine cuts it
        public override void Sweep(Vector2 point, float reach, Action<Vector2> fistBroken, Func<Vector2, float, bool> inSwing = null)
        {
            if (_state == State.Grab && _vine is 1 or 2 && (inSwing?.Invoke(_vineTip, 10) ?? Vector2.Distance(_vineTip, point) < reach + 10)) { fistBroken(_vineTip); CutVine(); }
        }
        protected override void ClearHazards() { _roots.Clear(); _whipLen = 0; CutVine(); }

        protected override void DrawBoss(SpriteBatch sb, float alpha, float fade)
        {
            var vine = new Color(60, 140, 50) * alpha;
            foreach (float h in Hanging) Box(sb, h - 5, Ceiling - 14, 10, 90 + 10 * MathF.Sin(Life + h), vine);  // decor vines
            if (_state == State.Grab && Awake && !Dying)
            {
                if (_vine == 0) FloorMark(sb, _vineFrom.X, 26, T * Pace / GrabWarn, alpha);
                DrawVine(sb, _vineFrom, _vineTip, alpha);
            }
            foreach (var (x, age) in _roots)
                if (age >= 0 && age < RootWarn) FloorMark(sb, x, 26, age / RootWarn, alpha);  // the spike art itself is in the arena's effects
            if (_whipLen > 0) Box(sb, RootX - _whipLen, Floor - 22, _whipLen, 14, new Color(80, 170, 60) * alpha);

            // Stem from the root up to the head in little chunks, leaves on it, head on top with a mouth
            var c = Flash(Color) * alpha * fade;
            var root = new Vector2(RootX, Floor);
            for (float k = 0; k <= 1; k += 0.05f)
            {
                var p = Vector2.Lerp(root, Pos, k) + new Vector2(MathF.Sin(k * MathF.PI) * 40, 0);  // bowed stem
                Box(sb, p.X - 11, p.Y - 6, 22, 12, Color.Lerp(c, Color.Black, 0.3f));
            }
            Box(sb, RootX - 60, Floor - 10, 120, 12, new Color(70, 50, 30) * alpha);  // dirt mound
            for (int s = -1; s <= 1; s += 2) Spike(sb, RootX + s * 26, Floor - 8, 30, 34, Color.Lerp(c, Color.Black, 0.15f));  // leaves at the base
            Circle(sb, Pos, Radius, c);
            for (int k = 0; k < 6; k++)  // petals
            {
                float a = k * MathHelper.TwoPi / 6 + Life * 0.5f;
                Circle(sb, Pos + new Vector2(MathF.Cos(a), MathF.Sin(a)) * (Radius + 6), 12, new Color(230, 90, 140) * alpha * fade);
            }
            Circle(sb, Pos, Radius - 6, c);
            bool open = _state is State.Grab or State.Whip or State.Roots or State.Bite;
            Box(sb, Pos.X - 18, Pos.Y + 2, 36, open ? 14 : 4, new Color(60, 10, 20) * alpha * fade);  // mouth
            if (_state == State.Bite) for (int k = 0; k < 4; k++) Spike(sb, Pos.X - 13 + k * 9, Pos.Y + 2, 6, -6, Color.White * alpha * fade);  // teeth
            Box(sb, Pos.X - 14, Pos.Y - 14, 8, 8, (Enraged ? Color.Red : Color.Black) * alpha * fade);
            Box(sb, Pos.X + 6, Pos.Y - 14, 8, 8, (Enraged ? Color.Red : Color.Black) * alpha * fade);
            bool tell = _state == State.Whip && T < 0.6f / Pace || _state == State.Bite && T < BiteWarn / Pace;
            if (tell) Warn(sb, Pos - new Vector2(0, Radius + 34), alpha);
        }

        // Wiggly vine from the ceiling to its tip, thinner toward the tip (like the cave grab vines)
        private void DrawVine(SpriteBatch sb, Vector2 a, Vector2 b, float alpha)
        {
            var d = b - a; float len = d.Length();
            if (len < 1) return;
            var side = new Vector2(-d.Y, d.X) / len;
            var last = a;
            for (int k = 1; k <= 12; k++)
            {
                float t = k / 12f;
                var p = a + d * t + side * MathF.Sin(t * 9 - Life * 14) * (_vine == 2 ? 3 : 6) * MathF.Sin(MathF.PI * t);
                Line(sb, last, p, 8 * (1 - 0.45f * t), new Color(6, 20, 8) * alpha);
                Line(sb, last, p, 5 * (1 - 0.45f * t), VineColor * alpha);
                last = p;
            }
        }
    }
}
