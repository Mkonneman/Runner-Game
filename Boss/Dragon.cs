using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Runner_Game
{
    /// <summary>
    /// Ember cave boss (placeholder shapes). Hides in rusty pipes: three in the floor, one in each wall, two in the ceiling.
    /// Smoke puffs out of the one he picks, then he pops out and does a move: a fire wave along the floor, flame jets
    /// blasting up out of the other floor pipes, a pipe flamethrower that sweeps across you, fire bursts across the room
    /// from a wall pipe, or fire drips from the ceiling. After a move he's out of breath hanging over the rim, smash him before he sinks
    /// </summary>
    public class Dragon : ShapeBoss
    {
        protected override int MaxHp => 22;
        public override Color Color => new(255, 120, 50);
        private enum State { Hide, Warn, Rise, Attack, Tired, Sink }
        private enum Move { Sweep, Jets, Flame, Side, Drip }
        private State _state = State.Hide;
        private Move _move = Move.Sweep, _lastMove = Move.Drip;
        private int _pipe = 1, _shots, _ceil = 5;
        private readonly List<int> _bag = new();  // floor pipes he hasn't come out of yet this round, so each gets its turn
        private float _shotTimer;

        // Pipes: 0-2 floor, 3 left wall, 4 right wall, 5-6 ceiling
        public static readonly float[] Pipes = { 190, 427, 664 };
        private const float PipeW = 60, PipeH = 90, WallLen = 77, CeilLen = 70;  // mouths sit on the middle of the holes in the pipe art
        private const int FloorCut = 11, WallCut = 73, CeilCut = 86;              // the art's front part (drawn over him) stops at the mouth's lip
        public Texture2D PipeArt;  // floor, wall and ceiling pipe, plain on top, red hot under (the arena sets it)
        private static readonly Rectangle[] PipeSrc = { new(0, 0, 93, 101), new(95, 0, 87, 71), new(184, 0, 88, 101), new(0, 103, 93, 101), new(95, 103, 87, 72), new(184, 103, 88, 103) };
        private static float PipeTop => Floor - PipeH;
        private static float WallY => Floor - 46;
        private static Vector2 Mouth(int p) => p switch { < 3 => new(Pipes[p], PipeTop), 3 => new(WallLen, WallY), 4 => new(854 - WallLen, WallY), 5 => new(170, 20 + CeilLen), _ => new(650, 20 + CeilLen) };
        private static Vector2 Out(int p) => p switch { < 3 => -Vector2.UnitY, 3 => Vector2.UnitX, 4 => -Vector2.UnitX, _ => Vector2.UnitY };
        private static bool CanTire(int p) => p < 5;  // the ceiling ones are out of reach, he just sinks back up

        private const float Gravity = 900f, FireLife = 0.7f, FireHalf = 26f;
        private readonly List<Vector2> _balls = new(), _ballVel = new();       // drips from the ceiling pipes
        private readonly List<(float X, float Age)> _fires = new();            // burning patches on the floor
        private readonly List<(float X, float Dir)> _waves = new();            // fire waves rolling along the floor
        private readonly List<(float Head, float Dir)> _bursts = new();        // fire bursts flying across from a wall pipe
        private const float WaveSpeed = 380f, BurstSpeed = 950f, BurstLen = 110f;
        private const float WaveAt = 0.45f, BurstAt = 0.45f, ShotWarn = 0.35f;  // first wave / burst after he's out, the floor warning shows this long before each
        // Pipe fire, age < 0 = still warning (the pipe glows and smokes with a ! at its mouth)
        private readonly List<(int Pipe, float Age)> _jets = new();                          // flame jet up out of a floor pipe, spills down its sides
        private readonly List<(int Pipe, float Age, float From, float To)> _streams = new();  // flamethrower arcing out of a floor pipe, its landing spot sweeps From -> To
        private const float JetWarn = 0.8f, StreamWarn = 0.7f;
        private float JetTime => Enraged ? 1.3f : 0.9f;      // 2nd phase: jets last longer and come out wider
        private float JetWide => Enraged ? 1.3f : 1f;
        private float StreamTime => Enraged ? 1.6f : 1.2f;   // 2nd phase: two pipes at once, sweeping wider
        private Vector2 _face = Vector2.UnitX;                                  // which way his snout points

        public Dragon() { Pos = Hole(1); Radius = 30; }

        public override bool Hidden => _state is State.Hide or State.Warn;
        public override bool Immune => _state is State.Rise or State.Attack;  // only out of breath can he be hurt
        public override bool Open => _state == State.Tired;

        private void Go(State s) { _state = s; T = 0; }
        private static Vector2 Hole(int p) => Mouth(p) - Out(p) * 40;         // tucked inside
        private static Vector2 Peek(int p) => Mouth(p) + Out(p) * (p < 3 ? 70 : 48);  // all the way out

        protected override void Think(float dt, Runner runner, Action<string> hurt)
        {
            var me = runner.Bounds;
            float px = me.X + me.Width / 2;
            var mouth = Mouth(_pipe);
            float side = MathF.Sign(px - Pos.X) is var s && s != 0 ? s : 1;
            _face = _pipe switch { < 3 => _move == Move.Sweep ? Vector2.Normalize(new Vector2(side, 0.6f)) : new Vector2(side, 0), 3 or 4 => Out(_pipe), _ => Vector2.Normalize(new Vector2(side * 0.7f, 1)) };
            switch (_state)
            {
                case State.Hide:
                    Pos = Hole(_pipe);
                    if (T > 1.6f / Pace) { PickMove(px); Go(State.Warn); }  // a breather between moves
                    break;
                case State.Warn:  // smoke and a ! out of the pipe he's in
                    Pos = Hole(_pipe);
                    if (T > 0.8f / Pace) { Go(State.Rise); Sfx.Play("golem_rise", 0.5f); }
                    break;
                case State.Rise:
                    Pos = Vector2.Lerp(Hole(_pipe), Peek(_pipe), MathHelper.Clamp(T / 0.3f, 0, 1));
                    if (T > 0.3f) { Go(State.Attack); _shots = 0; _shotTimer = 0.15f; }
                    break;
                case State.Attack:
                    Pos = Peek(_pipe);
                    if (Attack(dt, px, mouth)) { if (CanTire(_pipe)) Go(State.Tired); else Go(State.Sink); }
                    break;
                case State.Tired:  // flops over the rim panting, this is the opening
                {
                    var flop = _pipe < 3 ? mouth + new Vector2(0, -18 + 4 * MathF.Sin(Life * 5)) : mouth + Out(_pipe) * 40 + new Vector2(0, 14 + 4 * MathF.Sin(Life * 5));
                    Pos = Vector2.Lerp(Pos, flop, MathF.Min(1, dt * 6));
                    if (T > (Enraged ? 1.8f : 2.5f)) Go(State.Sink);
                    break;
                }
                case State.Sink:
                    Pos = Vector2.Lerp(Pos, Hole(_pipe), MathHelper.Clamp(T / 0.3f, 0, 1));
                    if (T > 0.3f) Go(State.Hide);
                    break;
            }
            UpdateHazards(dt, me, hurt);
        }

        // Next move (never the same twice) and the pipe it comes out of
        private void PickMove(float px)
        {
            var moves = new List<Move> { Move.Sweep, Move.Jets, Move.Flame, Move.Side, Move.Drip };
            moves.Remove(_lastMove);
            _move = _lastMove = moves[RandomHelper.Next(0, moves.Count - 1)];
            int last = _pipe;
            switch (_move)
            {
                case Move.Side: _pipe = px > 427 ? 3 : 4; break;   // the wall farther from you, so the burst has room to show up
                case Move.Drip: _pipe = _ceil = _ceil == 5 ? 6 : 5; break;  // takes turns
                default:  // a floor pipe out of the bag, never the one he just used
                    if (_bag.Count == 0) _bag.AddRange(new[] { 0, 1, 2 });
                    int p; do p = _bag[RandomHelper.Next(0, _bag.Count - 1)]; while (p == last && _bag.Count > 1);
                    _bag.Remove(p); _pipe = p;
                    break;
            }
        }

        // Runs the move, true when it's done
        private bool Attack(float dt, float px, Vector2 mouth)
        {
            var snout = Pos + _face * 34;
            switch (_move)
            {
                case Move.Sweep:  // spits fire waves that roll along the floor toward you, jump them
                {
                    int n = Enraged ? 3 : 2;
                    if (_shots < n && T > WaveAt + _shots * 0.55f / Pace) { _shots++; _waves.Add((mouth.X + _face.X * 40, MathF.Sign(_face.X))); Sfx.Play("rocket", 0.35f); }
                    return _shots == n && T > WaveAt + n * 0.55f / Pace + 0.3f;
                }
                case Move.Jets:  // roars, the other floor pipes blast fire up out of their mouths one after another (2nd phase: both at once, twice)
                    if (_shots == 0)
                    {
                        _shots = 1; Sfx.Play("golem_roar", 0.5f);
                        int k = 0;
                        foreach (int p in RandomHelper.Next(0, 1) == 0 ? new[] { 0, 1, 2 } : new[] { 2, 1, 0 })
                        {
                            if (p == _pipe) continue;
                            if (Enraged) { _jets.Add((p, -JetWarn / Pace)); _jets.Add((p, -JetWarn / Pace - JetTime - 0.4f)); }
                            else _jets.Add((p, -JetWarn / Pace - 0.45f * k++));
                        }
                    }
                    return _jets.Count == 0 && T > 0.5f;
                case Move.Flame:  // the floor pipe nearest you aims and blows a fire stream that sweeps across where you stand (2nd phase: both other pipes)
                    if (_shots == 0)
                    {
                        _shots = 1; Sfx.Play("golem_roar", 0.45f);
                        var others = new List<int> { 0, 1, 2 };
                        others.Remove(_pipe);
                        others.Sort((a, b) => MathF.Abs(Pipes[a] - px).CompareTo(MathF.Abs(Pipes[b] - px)));
                        for (int k = 0; k < (Enraged ? 2 : 1); k++)
                        {
                            float sweep = Enraged ? 170 : 100, aim = MathHelper.Clamp(px, Left + 30, Right - 30);
                            float dir = MathF.Sign(aim - Pipes[others[k]]) is var d && d != 0 ? d : 1;  // starts on the pipe's side of you, sweeps past you
                            _streams.Add((others[k], -StreamWarn / Pace, aim - dir * sweep, aim + dir * sweep));
                        }
                    }
                    return _streams.Count == 0 && T > 0.5f;
                case Move.Side:  // fire bursts shoot across the room at about knee height, jump them
                {
                    int n = Enraged ? 3 : 2;
                    if (_shots < n && T > BurstAt + _shots * 0.6f / Pace) { _shots++; _bursts.Add((mouth.X + Out(_pipe).X * 30, Out(_pipe).X)); Sfx.Play("rocket", 0.4f); Fx?.Play(SpriteFx.Kind.Boom, mouth + Out(_pipe) * 20, 1.2f, FireMid); }
                    return _shots == n && T > BurstAt + n * 0.6f / Pace + 0.4f;
                }
                default:  // Drip: molten globs dribble out of the ceiling pipe and splash down around you
                    if ((_shotTimer -= dt) <= 0 && _shots < (Enraged ? 7 : 5))
                    {
                        _shots++; _shotTimer = 0.22f / Pace;
                        float target = MathHelper.Clamp(px + RandomHelper.NextFloat(-170, 170), 50, 804), vy = 120, drop = Floor - 8 - snout.Y;
                        float t = (-vy + MathF.Sqrt(vy * vy + 2 * Gravity * drop)) / Gravity;
                        _balls.Add(snout); _ballVel.Add(new Vector2((target - snout.X) / t, vy));
                    }
                    return _shots == (Enraged ? 7 : 5) && T > 1f;
            }
        }

        private void UpdateHazards(float dt, CollisionExercise.Collisions.BoundingRectangle me, Action<string> hurt)
        {
            for (int i = _balls.Count - 1; i >= 0; i--)
            {
                _ballVel[i] += new Vector2(0, Gravity * dt);
                _balls[i] += _ballVel[i] * dt;
                if (Touches(me, _balls[i].X - 11, _balls[i].Y - 11, 22, 22)) { Hit(hurt, "fire", _balls[i].X); RemoveBall(i); continue; }
                if (_balls[i].Y < Floor - 8) continue;
                _fires.Add((_balls[i].X, 0)); RemoveBall(i);
            }
            for (int i = _fires.Count - 1; i >= 0; i--)
            {
                var (fx, age) = _fires[i];
                if ((age += dt) > FireLife) { _fires.RemoveAt(i); continue; }
                _fires[i] = (fx, age);
                if (age > 0.1f && Touches(me, fx - FireHalf, Floor - 26, FireHalf * 2, 30)) Hit(hurt, "fire", fx);
            }
            for (int i = _waves.Count - 1; i >= 0; i--)
            {
                var (x, dir) = _waves[i];
                x += dir * WaveSpeed * dt;
                if (x < Left - 40 || x > Right + 40) { _waves.RemoveAt(i); continue; }
                _waves[i] = (x, dir);
                if (Touches(me, x - 16, Floor - 30, 32, 30)) Hit(hurt, "fire", x - dir * 40);  // shoved along with it
            }
            for (int i = _bursts.Count - 1; i >= 0; i--)
            {
                var (head, dir) = _bursts[i];
                head += dir * BurstSpeed * dt;
                float tail = head - dir * BurstLen;
                if (dir > 0 ? tail > 900 : tail < -50) { _bursts.RemoveAt(i); continue; }
                _bursts[i] = (head, dir);
                if (Touches(me, MathF.Min(head, tail), WallY - 13, BurstLen, 26)) Hit(hurt, "fire", tail);
            }
            for (int i = _jets.Count - 1; i >= 0; i--)
            {
                var (p, age) = _jets[i];
                if (age < 0 && age + dt >= 0) { Sfx.Play("rocket_boom", 0.4f); Fx?.Play(SpriteFx.Kind.Boom, Mouth(p) - new Vector2(0, 12), 1.8f * JetWide, FireMid); }
                if ((age += dt) > JetTime) { _jets.RemoveAt(i); continue; }
                _jets[i] = (p, age);
                if (age < 0) continue;
                float x = Pipes[p], half = 26 * JetWide;
                if (Touches(me, x - half, Ceiling, half * 2, PipeTop - Ceiling)) Hit(hurt, "fire", x);  // the jet itself, above the mouth
                if (age > 0.15f && Touches(me, x - PipeW / 2 - 40 * JetWide, Floor - 40, PipeW + 80 * JetWide, 40)) Hit(hurt, "fire", x);  // fire poured down its sides, pooling at the base
            }
            for (int i = _streams.Count - 1; i >= 0; i--)
            {
                var (p, age, from, to) = _streams[i];
                if (age < 0 && age + dt >= 0) { Sfx.Play("rocket", 0.55f); Fx?.Play(SpriteFx.Kind.Boom, Mouth(p) - new Vector2(0, 8), 1.3f, FireMid); }
                if ((age += dt) > StreamTime) { _streams.RemoveAt(i); continue; }
                _streams[i] = (p, age, from, to);
                if (age >= 0 && Touches(me, Land(from, to, age) - 26, Floor - 70, 52, 70)) Hit(hurt, "fire", Mouth(p).X);  // where it splashes down, shoves you away from its pipe
            }
        }
        private void RemoveBall(int i) { _balls.RemoveAt(i); _ballVel.RemoveAt(i); }
        private float Land(float from, float to, float age) => MathHelper.Clamp(MathHelper.Lerp(from, to, MathHelper.Clamp(age / StreamTime, 0, 1)), Left, Right);
        // The stream's arc from the pipe mouth up and over onto the floor, u 0 = mouth, 1 = landing
        private static Vector2 Arc(int p, float land, float u)
        {
            Vector2 a = Mouth(p) - new Vector2(0, 6), b = new(land, Floor - 6), c = new((a.X + b.X) / 2, MathF.Min(a.Y, b.Y) - 110);
            return (1 - u) * (1 - u) * a + 2 * u * (1 - u) * c + u * u * b;
        }

        public override void Sweep(Vector2 point, float reach, Action<Vector2> fistBroken, Func<Vector2, float, bool> inSwing = null)
        {
            for (int i = _balls.Count - 1; i >= 0; i--)
            {
                if (inSwing?.Invoke(_balls[i], 12) ?? Vector2.Distance(_balls[i], point) < reach + 12) { fistBroken(_balls[i]); RemoveBall(i); }
            }
        }
        protected override void ClearHazards() { _balls.Clear(); _ballVel.Clear(); _fires.Clear(); _waves.Clear(); _bursts.Clear(); _jets.Clear(); _streams.Clear(); }

        // ---- Look: rusty iron pipes (art), flames in hot oranges
        private static readonly Color Ink = new(18, 10, 10);
        private static readonly Color FireOut = new(255, 80, 20), FireMid = new(255, 160, 40), FireCore = new(255, 235, 150);

        protected override void DrawBoss(SpriteBatch sb, float alpha, float fade)
        {
            foreach (var (fx, age) in _fires) Flames(sb, fx, Floor + 2, 1 - age / FireLife, alpha);

            for (int p = 0; p < 7; p++) DrawPipe(sb, p, alpha);
            if (!Hidden)  // him, then the front of his pipe over him so he's coming up out of the hole
            {
                if (_state is State.Rise or State.Sink) InPipe(sb, () => DrawDragon(sb, alpha * fade));
                else DrawDragon(sb, alpha * fade);
                DrawPipeArt(sb, _pipe, alpha, Hot(_pipe), true);
            }

            DrawWarnings(sb, alpha);
            foreach (var (p, age) in _jets)
            {
                if (age < 0) continue;  // warned in DrawWarnings
                float x = Pipes[p], k = MathF.Min(1, age / 0.15f) * MathF.Min(1, (JetTime - age) / 0.2f);  // blasts out, dies down
                for (float y = PipeTop - 4; y > Ceiling - 20; y -= 12)  // the jet, a cone that widens as it climbs
                {
                    float up = (PipeTop - y) / (PipeTop - Ceiling), w = (16 + 16 * up + 5 * MathF.Sin(Life * 25 + y * 0.1f)) * JetWide * k;
                    Circle(sb, new Vector2(x + 4 * MathF.Sin(Life * 18 + y * 0.05f), y), w, FireOut * 0.85f * alpha);
                    Circle(sb, new Vector2(x, y), w * 0.6f, FireMid * alpha);
                    Circle(sb, new Vector2(x, y), w * 0.3f, FireCore * alpha);
                }
                Circle(sb, new Vector2(x, PipeTop - 4), 34 * JetWide * k, FireMid * 0.9f * alpha);  // flare at the mouth
                for (int side = -1; side <= 1; side += 2)  // spill pouring over the rim and down the outside of the pipe
                {
                    for (int j = 0; j < 5; j++)
                    {
                        float u = (Life * 2.2f + j * 0.2f) % 1;
                        Circle(sb, new Vector2(x + side * (PipeW / 2 + 6 + 8 * u), MathHelper.Lerp(PipeTop - 2, Floor - 8, u)), (9 + 5 * u) * k, Color.Lerp(FireMid, FireOut, u) * alpha);
                    }
                    Flames(sb, x + side * (PipeW / 2 + 22 * JetWide), Floor + 2, 1.1f * JetWide * MathF.Min(1, age / 0.2f) * k, alpha);
                }
            }
            foreach (var (p, age, from, to) in _streams)
            {
                if (age < 0) { FloorMark(sb, (from + to) / 2, MathF.Abs(to - from) / 2 + 26, 1 + age / StreamWarn, alpha, false); continue; }  // where the sweep will land, the ! is at the pipe
                float land = Land(from, to, age), k = MathF.Min(1, age / 0.12f) * MathF.Min(1, (StreamTime - age) / 0.15f);
                for (int j = 0; j < 22; j++)  // blobs flowing out along the arc, swelling as they fly
                {
                    float u = (j / 22f + Life * 2.8f) % 1;
                    var at = Arc(p, land, u);
                    float r = (7 + 10 * u) * k;
                    Circle(sb, at, r, Color.Lerp(FireMid, FireOut, u) * alpha);
                    Circle(sb, at, r * 0.45f, FireCore * alpha);
                }
                Circle(sb, Mouth(p) - new Vector2(0, 6), 18 * k, FireCore * alpha);
                Flames(sb, land, Floor + 2, 1.4f * k, alpha);  // splash where it hits
            }
            foreach (var (x, dir) in _waves) Flames(sb, x, Floor + 2, 1.3f, alpha);
            foreach (var (head, dir) in _bursts)
                for (float d = 0; d < BurstLen; d += 12)  // fat at the front, thin at the tail
                {
                    float u = 1 - d / BurstLen, r = 7 + 9 * u + 2 * MathF.Sin(Life * 30 + d);
                    var at = new Vector2(head - dir * d, WallY + 3 * MathF.Sin(Life * 20 + d * 0.1f));
                    Circle(sb, at, r, Color.Lerp(FireOut, FireMid, u) * u * alpha);  // fades out toward the tail
                    Circle(sb, at, r * 0.45f, FireCore * u * alpha);
                }

            for (int i = 0; i < _balls.Count; i++)  // where each one comes down (solves its arc for the floor)
            {
                var (b, v) = (_balls[i], _ballVel[i]);
                float t = (-v.Y + MathF.Sqrt(MathF.Max(0, v.Y * v.Y + 2 * Gravity * (Floor - 8 - b.Y)))) / Gravity;
                FloorMark(sb, b.X + v.X * t, FireHalf, 1 - t / 0.9f, alpha, false);
            }
            for (int i = 0; i < _balls.Count; i++)
            {
                float r = 12, flick = 1 + 0.12f * MathF.Sin(Life * 40 + i);
                Circle(sb, _balls[i], (r + 2) * flick, Ink * 0.6f * alpha);
                Circle(sb, _balls[i], r * flick, FireOut * alpha);
                Circle(sb, _balls[i], r * 0.6f, FireMid * alpha);
                Circle(sb, _balls[i] - new Vector2(r * 0.15f), r * 0.3f, FireCore * alpha);
            }
        }

        // Little flame tongues standing on the floor, k = how big
        private void Flames(SpriteBatch sb, float x, float y, float k, float alpha)
        {
            for (int f = -2; f <= 2; f++)
                Spike(sb, x + f * 10, y, 12, (16 + 10 * MathF.Sin(Life * 20 + f * 2 + x)) * k + 4, Color.Lerp(FireCore, FireOut, MathF.Abs(f) / 2f) * alpha);
        }

        private void DrawDragon(SpriteBatch sb, float a)
        {
            var c = Flash(Color);
            bool tired = _state == State.Tired;
            var f = tired && _pipe < 3 ? Vector2.Normalize(_face + new Vector2(0, 0.5f)) : _face;
            var up = f.X >= 0 ? new Vector2(f.Y, -f.X) : new Vector2(-f.Y, f.X);  // "up" from his head's point of view
            var neckFrom = Hole(_pipe) - Out(_pipe) * 20;
            for (int pass = 0; pass < 2; pass++)  // black outline, then color
            {
                float o = pass == 0 ? 3 : 0;
                Color Pick(Color col) => pass == 0 ? Ink * a : col * a;
                Line(sb, neckFrom, Pos, 28 + o * 2, Pick(Color.Lerp(c, Color.Black, 0.25f)));
                for (int h = -1; h <= 1; h += 2)  // horns sweeping back
                    Line(sb, Pos + up * 16 - f * 4 + h * f * 6, Pos + up * 34 - f * 20 + h * f * 4, 7 + o, Pick(new Color(255, 230, 170)));
                Circle(sb, Pos, Radius + o, Pick(c));
                Line(sb, Pos, Pos + f * 40, 20 + o * 2, Pick(c));                                       // snout
            }
            Circle(sb, Pos - up * 8 + f * 2, Radius * 0.6f, Color.Lerp(c, new Color(120, 30, 10), 0.35f) * a);  // shade under the head
            Circle(sb, Pos + up * 12 - f * 6, 7, Color.White * 0.3f * a);                                   // shine
            Line(sb, Pos + f * 6 - up * 9, Pos + f * 38 - up * 7, 6, new Color(255, 200, 120) * a);     // jaw
            for (int k = 1; k <= 3; k++)  // spikes down the back of his neck
            {
                var n = Vector2.Lerp(Pos, neckFrom, k * 0.22f) + up * 13 - f * 10;
                Line(sb, n, n + up * 9 - f * 6, 6, new Color(255, 230, 170) * a);
            }
            Line(sb, neckFrom, Pos - up * 6, 10, new Color(255, 190, 110) * 0.8f * a);                    // belly scales down the neck
            Box(sb, Pos.X + f.X * 38 + up.X * 4 - 2, Pos.Y + f.Y * 38 + up.Y * 4 - 2, 4, 4, Ink * a);    // nostril
            var eye = Pos + up * 9 + f * 8;
            Box(sb, eye.X - 5, eye.Y - (tired ? 2 : 5), 10, tired ? 4 : 10, Ink * a);                     // eye (squints when tired)
            if (!tired) Box(sb, eye.X - 2 + f.X * 2, eye.Y - 3, 4, 4, (Enraged ? new Color(255, 60, 40) : new Color(255, 240, 160)) * a);
            if (tired && (int)(Life * 3) % 2 == 0) Circle(sb, Pos + f * 44 + new Vector2(0, -10 - Life * 30 % 20), 6, Color.Gray * 0.6f * a);  // panting smoke
            if (_state == State.Attack) Circle(sb, Pos + f * 44, 9 + 3 * MathF.Sin(Life * 30), FireMid * a);   // fire in his mouth
        }

        private void DrawPipe(SpriteBatch sb, int p, float alpha)
        {
            bool warn = Warned(p);
            var m = Mouth(p);
            DrawPipeArt(sb, p, alpha, Hot(p), false);
            if (warn)  // smoke and a ! out of the mouth (him about to pop out, or fire about to come out)
            {
                var o = Out(p);
                for (int s = 0; s < 3; s++)  // smoke puffing out of the hole
                {
                    float d = (Life * 60 + s * 20) % 50;
                    var side = new Vector2(o.Y, o.X) * (s - 1) * 12;
                    Circle(sb, m + o * (10 + d) + side, 8, Color.Gray * 0.5f * alpha);
                }
                Warn(sb, m + o * 70, alpha);
            }
        }

        private bool Warned(int p) => _state == State.Warn && p == _pipe || _jets.Exists(j => j.Age < 0 && j.Pipe == p) || _streams.Exists(f => f.Age < 0 && f.Pipe == p);
        // How red hot a pipe is: pulses before it fires, stays red hot while it does
        private float Hot(int p) => Warned(p) ? 0.55f + 0.45f * MathF.Sin(Life * 20) : _jets.Exists(j => j.Age >= 0 && j.Pipe == p) || _streams.Exists(f => f.Age >= 0 && f.Pipe == p) ? 1 : 0;

        // The pipe art, front = only the part in front of the mouth's lip (drawn over him)
        private void DrawPipeArt(SpriteBatch sb, int p, float alpha, float hot, bool front)
        {
            if (PipeArt == null) return;
            var m = Mouth(p);
            int type = p < 3 ? 0 : p < 5 ? 1 : 2;
            Vector2 at = p < 3 ? new(m.X, Floor + 4) : p == 3 ? new(0, WallY) : p == 4 ? new(854, WallY) : new(m.X, 0);  // stands on the floor, hangs off a wall or the top
            for (int h = 0; h < 2 && (h == 0 || hot > 0); h++)  // plain, then the red hot one over it
            {
                var src = PipeSrc[type + h * 3];
                if (front) src = type == 0 ? new Rectangle(src.X, src.Y + FloorCut, src.Width, src.Height - FloorCut) : type == 1 ? new Rectangle(src.X, src.Y, WallCut, src.Height) : new Rectangle(src.X, src.Y, src.Width, CeilCut);
                var origin = type == 0 ? new Vector2(src.Width / 2f, src.Height) : type == 2 ? new Vector2(src.Width / 2f, 0) : new Vector2(p == 4 ? src.Width : 0, src.Height / 2f);
                sb.Draw(PipeArt, at, src, Color.White * (h == 0 ? 1 : hot) * alpha, 0f, origin, 1f, p == 4 ? SpriteEffects.FlipHorizontally : SpriteEffects.None, 0f);
            }
        }

        // Red floor bars before fire comes out: where the jets blast up and spill, and ahead of each fire wave and wall burst
        private void DrawWarnings(SpriteBatch sb, float alpha)
        {
            foreach (var (p, age) in _jets)
            {
                if (age >= 0 || age < -JetWarn / Pace) continue;  // the later ones in line stay quiet till they're next
                float x = Pipes[p], fill = 1 + age * Pace / JetWarn;
                FloorMark(sb, x, PipeW / 2 + 40 * JetWide, fill, alpha, false);
                if (!Settings.Rocky)
                    for (float y = PipeTop - 14; y > Ceiling; y -= 14)  // dashed edges of the column it blasts up
                        for (int s = -1; s <= 1; s += 2) Box(sb, x + s * 26 * JetWide - 1, y, 3, 7, Color.Red * (0.2f + 0.4f * fill) * alpha);
            }
            if (_state != State.Attack || Settings.Rocky) return;
            int n = Enraged ? 3 : 2;
            if (_move == Move.Sweep && _shots < n && WaveAt + _shots * 0.55f / Pace - T is var wave && wave < ShotWarn)
                FloorMark(sb, Mouth(_pipe).X + MathF.Sign(_face.X) * 150, 110, 1 - wave / ShotWarn, alpha, false);  // where the wave rolls out
            if (_move == Move.Side && _shots < n && BurstAt + _shots * 0.6f / Pace - T is var burst && burst < ShotWarn)
                for (float x = 0; x < 854; x += 12)  // dashed line across the room at the height it flies
                    Box(sb, x, WallY - 1, 7, 3, Color.Red * (0.25f + 0.5f * (1 - burst / ShotWarn)) * alpha);
        }

        // Draws him cut off at his pipe's mouth while he slides in or out, so his snout and horns don't poke through the pipe's sides
        private static readonly RasterizerState Clip = new() { ScissorTestEnable = true };
        private void InPipe(SpriteBatch sb, Action draw)
        {
            Vector2 m = Mouth(_pipe), o = Out(_pipe);
            float x0 = o.X > 0 ? m.X - 4 : -1000, x1 = o.X < 0 ? m.X + 4 : 2000, y0 = o.Y > 0 ? m.Y - 4 : -1000, y1 = o.Y < 0 ? m.Y + 4 : 2000;  // everything past the mouth (the rim covers the cut)
            Vector2 a = Vector2.Transform(new Vector2(x0, y0), View), b = Vector2.Transform(new Vector2(x1, y1), View);
            var gd = sb.GraphicsDevice;
            var old = gd.ScissorRectangle;
            sb.End();
            gd.ScissorRectangle = Rectangle.Intersect(new Rectangle((int)a.X, (int)a.Y, (int)(b.X - a.X), (int)(b.Y - a.Y)), gd.Viewport.Bounds);
            sb.Begin(samplerState: SamplerState.PointClamp, rasterizerState: Clip, transformMatrix: View);
            draw();
            sb.End();
            gd.ScissorRectangle = old;
            sb.Begin(samplerState: SamplerState.PointClamp, transformMatrix: View);  // back to the arena's batch
        }

        // Mini dragon head on the end of the health bar
        public override bool DrawIcon(SpriteBatch sb, Vector2 at, float alpha)
        {
            var c = Flash(Color) * alpha;
            for (int pass = 0; pass < 2; pass++)
            {
                float o = pass == 0 ? 2 : 0;
                Color Pick(Color col) => pass == 0 ? Ink * alpha : col;
                Line(sb, at + new Vector2(-4, -8), at + new Vector2(-12, -20), 5 + o, Pick(new Color(255, 230, 170) * alpha));  // horns
                Line(sb, at + new Vector2(3, -9), at + new Vector2(-3, -21), 5 + o, Pick(new Color(255, 230, 170) * alpha));
                Circle(sb, at, 13 + o, Pick(c));
                Line(sb, at, at + new Vector2(18, 2), 11 + o * 2, Pick(c));
            }
            Box(sb, at.X + 1, at.Y - 6, 5, 5, Ink * alpha);
            Box(sb, at.X + 2, at.Y - 5, 2, 2, (Enraged ? new Color(255, 60, 40) : new Color(255, 240, 160)) * alpha);
            return true;
        }
    }
}
