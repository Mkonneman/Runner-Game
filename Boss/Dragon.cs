using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Runner_Game
{
    /// <summary>
    /// Ember cave boss. Hides in rusty pipes: three in the floor, one in each wall, two in the ceiling. Smoke puffs out of the
    /// one he picks, then he pops out and does that pipe's move: out of a floor pipe he spits fireballs that chase you (smash them),
    /// out of a wall pipe fire bursts shoot across the room from both walls (jump them), out of the ceiling pipe nearest you he pours
    /// fire that sweeps you over to the far side (the last stretch by that wall is always safe), or his neck stretches out of one
    /// pipe into others and back (only the head hurts). After a few moves in a row he's out of breath hanging over the rim,
    /// smash him before he sinks. Empty floor pipes pop out fireballs on their own now and then. Phase two: longer runs, more of that, longer neck trips
    /// </summary>
    public class Dragon : ShapeBoss
    {
        protected override int MaxHp => 26;
        public override Color Color => new(255, 120, 50);
        private enum State { Hide, Warn, Rise, Attack, Tired, Sink }
        private enum Move { Spit, Side, Pour, Snake }
        private State _state = State.Hide;
        private Move _move = Move.Spit, _lastMove = Move.Pour;
        private int _pipe = 1, _shots, _combo;  // combo = moves since his last breather
        private int Combo => Enraged ? 3 : 2;     // moves in a row before he runs out of breath
        private readonly List<int> _bag = new();  // floor pipes he hasn't come out of yet this round, so each gets its turn

        // Pipes: 0-2 floor, 3 left wall, 4 right wall, 5-6 ceiling
        public static readonly float[] Pipes = { 190, 427, 664 };
        private const float PipeH = 76, WallLen = 77, CeilLen = 70;  // mouths sit on the middle of the holes in the pipe art
        private const int Sink = 18;  // the floor pipes stand this far down in the floor (drawn behind it, their rubble's buried)
        private const int FloorCut = 11, WallCut = 73, CeilCut = 86;              // the art's front part (drawn over him) stops at the mouth's lip
        public Texture2D PipeArt;  // floor, wall and ceiling pipe, plain on top, red hot under (the arena sets it)
        private static readonly Rectangle[] PipeSrc = { new(0, 0, 93, 101), new(95, 0, 87, 71), new(184, 0, 88, 101), new(0, 103, 93, 101), new(95, 103, 87, 72), new(184, 103, 88, 103) };
        private static float PipeTop => Floor - PipeH;
        private static float WallY => Floor - 46;
        private static Vector2 Mouth(int p) => p switch { < 3 => new(Pipes[p], PipeTop), 3 => new(WallLen, WallY), 4 => new(854 - WallLen, WallY), 5 => new(170, 20 + CeilLen), _ => new(650, 20 + CeilLen) };
        private static Vector2 Out(int p) => p switch { < 3 => -Vector2.UnitY, 3 => Vector2.UnitX, 4 => -Vector2.UnitX, _ => Vector2.UnitY };
        private static bool CanTire(int p) => p < 5;  // the ceiling ones are out of reach, he just sinks back up

        // Pipe fireballs (empty floor pipes pop these out): steer after you, slower than you run, burn out after a bit, a swing breaks them
        private readonly List<(Vector2 Pos, Vector2 Vel, float Age)> _balls = new();
        private const float BallLife = 3.2f, BallTurn = 2.2f, BallR = 17f;
        private float BallSpeed => 160 * Pace;

        // Spit: his own blue fireballs out of his mouth, bigger, flying in a pattern instead of steering: a fan at you, a quick volley, or lobbed to land around you
        private enum Pattern { Fan, Volley, Lob }
        private Pattern _pattern;
        private readonly List<(Vector2 Pos, Vector2 Vel, float Age, float LandX)> _spit = new();  // LandX = where a lobbed one comes down (NaN = flies straight)
        private const float SpitAt = 0.45f, SpitR = 22f, Gravity = 700f;
        private float SpitSpeed => 250 * Pace;
        private int Spits => _pattern == Pattern.Volley ? (Enraged ? 4 : 2) : Enraged ? 5 : 3;  // fewer in phase one
        private float SpitGap => _pattern == Pattern.Volley ? 0.35f / Pace : 0f;  // the volley comes one after another, the others all at once
        private Vector2 _target;  // your chest, what he aims at

        // Side: fire bursts across the room at knee height, taking turns from his wall and the other one
        private readonly List<(float Head, float Dir)> _bursts = new();
        private const float BurstAt = 0.45f, BurstSpeed = 560f, BurstLen = 110f, ShotWarn = 0.35f;  // slow enough to jump (or swing at, it breaks)
        private int Bursts => Enraged ? 4 : 3;
        private float BurstTime(int k) => BurstAt + k * 0.8f / Pace;
        private int BurstPipe(int k) => k % 2 == 0 ? _pipe : 7 - _pipe;  // 3 <-> 4

        // Pour: fire streams down from the ceiling pipe, its landing spot sweeps from just behind you over to the far side
        private float _pourFrom, _pourTo, _pourAge = -9;  // age < 0 = still warning
        private bool Pouring => _state == State.Attack && _move == Move.Pour;
        private const float PourWarn = 0.7f, Safe = 170f;  // the last 170 px by the far wall never gets fire
        private float PourTime => MathF.Abs(_pourTo - _pourFrom) / (Enraged ? 280 : 240);  // slower than you run (320), so you can always stay ahead of it
        private float PourLand => MathHelper.Lerp(_pourFrom, _pourTo, MathHelper.Clamp(_pourAge / PourTime, 0, 1));
        // The beam: out between his teeth along his face, then bending down onto the floor, narrow at his mouth and spreading as it falls
        private const int PourSegs = 16;
        private static float PourThick(int k) => 0.55f + 0.45f * k / PourSegs;
        private Vector2 PourAt(float t)
        {
            Vector2 a = Jaws(_face), c = new(PourLand, Floor), b = a + _face * Vector2.Distance(a, c) * 0.3f;
            float u = 1 - t;
            return u * u * a + 2 * u * t * b + t * t * c;
        }
        // Between his teeth and his jaw (pixel 14,11.5 of the right facing skull at 4x), where his fire comes out
        private Vector2 Jaws(Vector2 f) => Pos + f * 24 + (f.X >= 0 ? new Vector2(-f.Y, f.X) : new Vector2(f.Y, -f.X)) * 14;

        // Snake: his neck stretches out of his pipe into another (phase two: then underground and out of a third into a fourth), then pulls all the way back
        private readonly List<int> _route = new();
        private readonly List<(Vector2 A, Vector2 B, bool Hidden)> _path = new();  // hidden = underground between two pipes
        private float _snakeS, _snakeTotal;  // how far along the path his head is
        private bool _snakeBack, _snakeHidden;
        private Vector2 _snakeFace = Vector2.UnitX;
        private float SnakeSpeed => 760 * Pace;  // quick, the dotted path warns you first
        private const float TunnelLen = 140f;  // underground counts as this much path, a short beat out of sight
        private bool Snaking => _state == State.Attack && _move == Move.Snake;
        private static Vector2 Front(int p) => Mouth(p) + Out(p) * 50;

        // Every so often an empty floor pipe glows, then pops out a fireball on its own (more often in phase two)
        private int _extraPipe = -1;
        private float _extraT = 1.5f;
        private const float ExtraWarn = 0.5f;

        // Pipes boing when something goes in or out of them, and stay red hot a moment after a fireball comes out
        private readonly float[] _bounce = new float[7], _heat = new float[7];
        private void Bounce(int p) => _bounce[p] = 1;
        private void Tick(float dt) { for (int p = 0; p < 7; p++) { _bounce[p] = MathF.Max(0, _bounce[p] - dt / 0.45f); _heat[p] = MathF.Max(0, _heat[p] - dt * 1.4f); } }
        private Vector2 _face = Vector2.UnitX;                        // which way his snout points

        public Dragon() { Pos = Hole(1); Radius = 30; }

        // Entrance: smoke puffs out of the middle pipe, he rises out of it and roars, then sinks back in when the fight starts
        private const float EnterRise = 0.4f, EnterRoar = 0.7f, EnterRoarEnd = 1.3f;
        public override Vector2 Spot => Peek(1);
        protected override void Entrance(float dt)
        {
            bool Hits(float at) => EnterT - dt < at && EnterT >= at;
            Tick(dt);
            _face = -Vector2.UnitX;  // looking at you over on the left
            if (EnterT < EnterRise && (int)(EnterT / 0.1f) != (int)((EnterT - dt) / 0.1f))
                Fx?.Play(SpriteFx.Kind.Dust, Mouth(1) + new Vector2(RandomHelper.NextFloat(-16, 16), -6), 1.6f, new Color(90, 85, 80));  // smoke out the pipe first
            if (Hits(EnterRise)) { _state = State.Sink; Sfx.Play("golem_rise", 0.5f); Bounce(1); }  // out of hiding (Sink pulls him back in once he wakes)
            if (EnterT < EnterRise) return;
            Pos = Vector2.Lerp(Hole(1), Peek(1), MathHelper.Clamp((EnterT - EnterRise) / 0.22f, 0, 1));
            if (Hits(EnterRoar)) { Sfx.Play("golem_roar", 0.8f); Landed?.Invoke(); Rumble.Slam(); }
            if (EnterT >= EnterRoar && EnterT < EnterRoarEnd)  // roaring: shakes, fire sparks spitting out his mouth
            {
                Pos.X += MathF.Sin(Life * 70) * 3;
                if ((int)(EnterT / 0.08f) != (int)((EnterT - dt) / 0.08f)) Fx?.Play(SpriteFx.Kind.SparkSmall, Jaws(_face) + new Vector2(RandomHelper.NextFloat(-8, 8), RandomHelper.NextFloat(-8, 8)), 1.6f, FireMid);
            }
        }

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
            var chest = new Vector2(px, me.Y + me.Height * 0.4f);
            _target = chest;
            Tick(dt);
            var mouth = Mouth(_pipe);
            float side = MathF.Sign(px - Pos.X) is var s && s != 0 ? s : 1;
            _face = _pipe is 3 or 4 ? Out(_pipe) : new Vector2(side, 0);  // looks at you level (the skull art doesn't tilt well), the wall ones look out across the room
            if (Pouring)  // tips his head halfway down at where the fire lands, eases in with the warning and back out once it's done
            {
                var aim = Vector2.Normalize(new Vector2(PourLand, Floor - 6) - Pos);
                float tilt = MathHelper.Clamp(MathF.Min(_pourAge + PourWarn / Pace, PourTime + 0.3f - _pourAge) / 0.25f, 0, 1);
                _face = Vector2.Normalize(new Vector2(aim.X < 0 ? -1 : 1, 0) * (2 - tilt) + aim * tilt);
            }
            switch (_state)
            {
                case State.Hide:
                    Pos = Hole(_pipe);
                    if (T > 0.9f / Pace) { PickMove(px); Go(State.Warn); }  // a short breather between moves
                    break;
                case State.Warn:  // smoke and a ! out of the pipe he's in (the snake gets longer to read its path)
                    Pos = Hole(_pipe);
                    if (T > (_move == Move.Snake ? 1f : 0.6f) / Pace) { Go(State.Rise); Sfx.Play("golem_rise", 0.5f); Bounce(_pipe); }
                    break;
                case State.Rise:
                    if (_move == Move.Snake) { Go(State.Attack); break; }  // the path starts inside his pipe
                    Pos = Vector2.Lerp(Hole(_pipe), Peek(_pipe), MathHelper.Clamp(T / 0.22f, 0, 1));
                    if (T > 0.22f) { Go(State.Attack); _shots = 0; if (_move == Move.Pour) StartPour(px); }
                    break;
                case State.Attack:
                    if (_move != Move.Snake) Pos = Peek(_pipe);
                    if (Attack(dt))
                    {
                        if (++_combo >= Combo && CanTire(_pipe)) { _combo = 0; Go(State.Tired); }
                        else Go(State.Sink);
                    }
                    break;
                case State.Tired:  // flops over the rim panting, this is the opening
                {
                    var flop = _pipe < 3 ? mouth + new Vector2(0, -18 + 4 * MathF.Sin(Life * 5)) : mouth + Out(_pipe) * 40 + new Vector2(0, 14 + 4 * MathF.Sin(Life * 5));
                    Pos = Vector2.Lerp(Pos, flop, MathF.Min(1, dt * 6));
                    if (T > (Enraged ? 1.8f : 2.5f)) Go(State.Sink);
                    break;
                }
                case State.Sink:
                    Pos = Vector2.Lerp(Pos, Hole(_pipe), MathHelper.Clamp(T / 0.22f, 0, 1));
                    if (T > 0.22f) { Go(State.Hide); Bounce(_pipe); }
                    break;
            }
            if (_state == State.Tired) { _extraPipe = -1; _extraT = 1f; }  // never while he's open to hits
            else if ((_extraT -= dt) <= 0)
            {
                if (_extraPipe >= 0) { FirePipe(_extraPipe); _extraPipe = -1; _extraT = Enraged ? RandomHelper.NextFloat(1.6f, 2.4f) : RandomHelper.NextFloat(2.4f, 3.4f); }
                else if (RandomHelper.Next(0, 2) is var p && p != _pipe && !(_move == Move.Snake && _route.Contains(p))) { _extraPipe = p; _extraT = ExtraWarn / Pace; }
            }
            UpdateHazards(dt, me, chest, hurt);
        }

        // A floor pipe pops out a fireball that turns after you, a wall pipe fires a burst across the room
        private void FirePipe(int p)
        {
            Vector2 m = Mouth(p), o = Out(p);
            Bounce(p); _heat[p] = 1;
            if (p < 3) _balls.Add((m + o * 10, o * 220, 0));
            else _bursts.Add((m.X + o.X * 30, o.X));
            Sfx.Play("rocket", 0.4f); Fx?.Play(p < 3 ? SpriteFx.Kind.SparkSmall : SpriteFx.Kind.Boom, m + o * 20, p < 3 ? 1.6f : 1.2f, FireMid);
        }

        // Next move (never the same twice) and the pipe it comes out of
        private void PickMove(float px)
        {
            var moves = new List<Move> { Move.Spit, Move.Side, Move.Pour, Move.Snake };
            moves.Remove(_lastMove);
            _move = _lastMove = moves[RandomHelper.Next(0, moves.Count - 1)];
            int last = _pipe;
            switch (_move)
            {
                case Move.Side: _pipe = px > 427 ? 3 : 4; break;  // the wall farther from you, so the first burst has room to show up
                case Move.Pour: _pipe = px < 427 ? 5 : 6; break;  // the ceiling pipe on your side, it pushes you across
                case Move.Snake:  // starts from a floor or wall pipe (so he can tire there), then visits 1 more pipe, or 3 in phase two
                    do _pipe = RandomHelper.Next(0, 4); while (_pipe == last);
                    _route.Clear(); _route.Add(_pipe);
                    while (_route.Count < (Enraged ? 4 : 2)) if (RandomHelper.Next(0, 6) is var r && !_route.Contains(r)) _route.Add(r);
                    BuildPath();
                    break;
                default:  // a floor pipe out of the bag, never the one he just used
                    if (_bag.Count == 0) _bag.AddRange(new[] { 0, 1, 2 });
                    int p; do p = _bag[RandomHelper.Next(0, _bag.Count - 1)]; while (p == last && _bag.Count > 1);
                    _bag.Remove(p); _pipe = p;
                    _pattern = (Pattern)RandomHelper.Next(0, 2);
                    break;
            }
        }

        // Lands just behind you on the pipe's side and sweeps to the far side, stopping short of that wall
        private void StartPour(float px)
        {
            float dir = _pipe == 5 ? 1 : -1;
            _pourFrom = MathHelper.Clamp(px - dir * 70, Left + 20, Right - 20);
            _pourTo = dir > 0 ? Right - Safe : Left + Safe;
            _pourAge = -PourWarn / Pace;
            Sfx.Play("golem_roar", 0.45f);
        }

        // Out of each odd pipe in the route and into the next one, underground between the pairs
        private void BuildPath()
        {
            _path.Clear();
            for (int i = 0; i + 1 < _route.Count; i += 2)
            {
                int a = _route[i], b = _route[i + 1];
                if (i > 0) _path.Add((Hole(_route[i - 1]), Hole(a), true));
                _path.Add((Hole(a), Front(a), false));
                _path.Add((Front(a), Front(b), false));
                _path.Add((Front(b), Hole(b), false));
            }
            _snakeTotal = 0;
            foreach (var seg in _path) _snakeTotal += SegLen(seg);
            _snakeS = 0; _snakeBack = false;
        }
        private static float SegLen((Vector2 A, Vector2 B, bool Hidden) seg) => seg.Hidden ? TunnelLen : Vector2.Distance(seg.A, seg.B);

        // Where his head is s px along the path, which way that bit of path runs, and whether it's underground
        private Vector2 SnakeAt(float s, out bool hidden, out Vector2 dir)
        {
            for (int i = 0; i < _path.Count; i++)
            {
                var (a, b, h) = _path[i];
                float len = SegLen(_path[i]);
                if (s <= len || i == _path.Count - 1)
                {
                    hidden = h; dir = a == b ? Vector2.UnitY : Vector2.Normalize(b - a);
                    return Vector2.Lerp(a, b, MathHelper.Clamp(s / len, 0, 1));
                }
                s -= len;
            }
            hidden = true; dir = Vector2.UnitY;
            return Pos;
        }

        // Runs the move, true when it's done
        private bool Attack(float dt)
        {
            var snout = Jaws(_face);
            switch (_move)
            {
                case Move.Spit:
                    if (_shots < Spits && T > SpitAt + _shots * SpitGap)
                    {
                        var aim = _target - snout;
                        aim = aim == Vector2.Zero ? _face : Vector2.Normalize(aim);
                        int n = _pattern == Pattern.Volley ? 1 : Spits;  // the volley's one at a time, aimed fresh each shot
                        for (int k = 0; k < n; k++)
                        {
                            float off = k - (n - 1) / 2f;
                            if (_pattern == Pattern.Lob)  // arcs up and comes down on spots spread out around you
                            {
                                float land = MathHelper.Clamp(_target.X + off * 110, Left + 20, Right - 20), time = 1.1f / Pace, dy = Floor - SpitR - snout.Y;
                                _spit.Add((snout, new Vector2((land - snout.X) / time, dy / time - 0.5f * Gravity * time), 0, land));
                            }
                            else _spit.Add((snout, Vector2.Transform(aim, Matrix.CreateRotationZ(off * 0.3f)) * SpitSpeed, 0, float.NaN));  // fan spreads 0.3 rad apart
                        }
                        _shots += n;
                        Sfx.Play("rocket", 0.45f, -0.3f); Fx?.Play(SpriteFx.Kind.SparkSmall, snout, 2f, SpitMid);
                    }
                    return _shots >= Spits && T > SpitAt + Spits * SpitGap + 0.5f;
                case Move.Side:
                    if (_shots < Bursts && T > BurstTime(_shots)) FirePipe(BurstPipe(_shots++));
                    return _shots == Bursts && T > BurstTime(Bursts - 1) + 0.6f;
                case Move.Snake:  // out along the path, a beat inside the last pipe, then pulls it all back a bit quicker
                    if (!_snakeBack) _snakeBack = (_snakeS += SnakeSpeed * dt) > _snakeTotal + 0.3f * SnakeSpeed;
                    else _snakeS -= SnakeSpeed * 1.2f * dt;
                    Pos = SnakeAt(MathHelper.Clamp(_snakeS, 0, _snakeTotal), out _snakeHidden, out var way);
                    if (MathF.Abs(way.X) > 0.3f) _snakeFace = new Vector2(MathF.Sign(way.X), 0);  // keeps facing the way he went out, even pulling back
                    _face = _snakeFace;
                    foreach (int p in _route) if (_bounce[p] < 0.3f && Vector2.Distance(Pos, Mouth(p)) < 24) Bounce(p);  // pokes through a pipe's mouth
                    return _snakeBack && _snakeS <= 0;
                default:  // Pour
                    if (_pourAge < 0 && _pourAge + dt >= 0) Sfx.Play("rocket", 0.55f);
                    _pourAge += dt;
                    return _pourAge > PourTime + 0.3f;
            }
        }

        private void UpdateHazards(float dt, CollisionExercise.Collisions.BoundingRectangle me, Vector2 chest, Action<string> hurt)
        {
            for (int i = _balls.Count - 1; i >= 0; i--)
            {
                var (b, v, age) = _balls[i];
                if ((age += dt) > BallLife) { Fx?.Play(SpriteFx.Kind.SparkSmall, b, 1.4f, FireOut); _balls.RemoveAt(i); continue; }  // burns out
                var want = chest - b;
                if (want != Vector2.Zero) v = Vector2.Lerp(v, Vector2.Normalize(want) * BallSpeed, MathF.Min(1, dt * BallTurn));
                b += v * dt;
                b.Y = MathF.Min(b.Y, Floor - 14);  // skims the floor, never through it
                if (Touches(me, b.X - BallR * 0.8f, b.Y - BallR * 0.8f, BallR * 1.6f, BallR * 1.6f)) { Hit(hurt, "fire", b.X); _balls.RemoveAt(i); continue; }
                _balls[i] = (b, v, age);
            }
            for (int i = _spit.Count - 1; i >= 0; i--)
            {
                var (b, v, age, land) = _spit[i];
                age += dt;
                if (!float.IsNaN(land)) v.Y += Gravity * dt;
                b += v * dt;
                if (b.Y > Floor - SpitR * 0.6f) { Fx?.Play(SpriteFx.Kind.SparkMedium, new Vector2(b.X, Floor - 10), 1.8f, SpitOut); _spit.RemoveAt(i); continue; }  // splashes on the floor
                if (b.X < -60 || b.X > 914 || b.Y < -100) { _spit.RemoveAt(i); continue; }
                if (Touches(me, b.X - SpitR * 0.8f, b.Y - SpitR * 0.8f, SpitR * 1.6f, SpitR * 1.6f)) { Hit(hurt, "fire", b.X); _spit.RemoveAt(i); continue; }
                _spit[i] = (b, v, age, land);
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
            if (Pouring && _pourAge >= 0 && _pourAge <= PourTime)
            {
                float land = PourLand, dir = MathF.Sign(_pourTo - _pourFrom);
                bool beam = false;  // the whole beam burns, not just where it hits the floor (same curve and taper it's drawn with)
                for (int k = 0; k < PourSegs && !beam; k++) beam = TouchesBeam(me, PourAt(k / (float)PourSegs), PourAt((k + 1f) / PourSegs), 10 * PourThick(k));
                if (beam || Touches(me, land - 26, Floor - 70, 52, 70)) Hit(hurt, "fire", land - dir * 40);  // shoves you on ahead of it
            }
            if (Snaking && !_snakeHidden && Touches(me, Pos.X - 22, Pos.Y - 22, 44, 44)) Hit(hurt, "bite", Pos.X);  // only his head hurts, the neck's safe
        }
        public override void Sweep(Vector2 point, float reach, Action<Vector2> fistBroken, Func<Vector2, float, bool> inSwing = null)
        {
            for (int i = _balls.Count - 1; i >= 0; i--)
                if (inSwing?.Invoke(_balls[i].Pos, BallR) ?? Vector2.Distance(_balls[i].Pos, point) < reach + BallR) { PutOut(_balls[i].Pos, fistBroken); _balls.RemoveAt(i); }
            for (int i = _spit.Count - 1; i >= 0; i--)
                if (inSwing?.Invoke(_spit[i].Pos, SpitR) ?? Vector2.Distance(_spit[i].Pos, point) < reach + SpitR) { PutOut(_spit[i].Pos, fistBroken); _spit.RemoveAt(i); }
            for (int i = _bursts.Count - 1; i >= 0; i--)  // a swing anywhere along a burst puts it out
            {
                var (head, dir) = _bursts[i];
                for (float d = 0; d <= BurstLen; d += BurstLen / 2)
                    if (new Vector2(head - dir * d, WallY) is var at && (inSwing?.Invoke(at, 14) ?? Vector2.Distance(at, point) < reach + 14)) { PutOut(at, fistBroken); _bursts.RemoveAt(i); break; }
            }
        }
        private void PutOut(Vector2 at, Action<Vector2> fistBroken) { fistBroken(at); Fx?.Play(SpriteFx.Kind.SparkMedium, at, 1.8f, FireOut); }  // the arena's break (points, thud) plus a fiery pop
        protected override void ClearHazards() { _balls.Clear(); _spit.Clear(); _bursts.Clear(); _pourAge = -9; _extraPipe = -1; }

        // ---- Look: rusty iron pipes (art), flames in hot oranges
        private static readonly Color Ink = new(18, 10, 10);
        private static readonly Color FireOut = new(255, 80, 20), FireMid = new(255, 160, 40), FireCore = new(255, 235, 150);
        private static readonly Color SpitOut = new(40, 110, 255), SpitMid = new(110, 190, 255), SpitCore = new(225, 245, 255);  // his own fire's blue
        protected override float RageRed => 0.45f;  // redder than the others once he rages

        // Floor pipes go in before the floor tiles so they stand in the floor
        public override void DrawBack(SpriteBatch sb, float alpha)
        {
            if (!Settings.Rocky && _state == State.Attack && _move == Move.Side && _shots < Bursts && BurstTime(_shots) - T is var burst && burst < ShotWarn)
                for (float x = WallLen; x < 854 - WallLen; x += 12)  // dashed line at the height the burst flies, mouth to mouth, behind the pipes and him
                    Box(sb, x, WallY - 1, 7, 3, Color.Red * (0.25f + 0.5f * (1 - burst / ShotWarn)) * alpha);
            for (int p = 0; p < 3; p++) DrawPipeArt(sb, p, alpha, Hot(p), false);
        }

        protected override void DrawBoss(SpriteBatch sb, float alpha, float fade)
        {
            for (int p = 3; p < 7; p++) DrawPipeArt(sb, p, alpha, Hot(p), false);  // walls and ceiling (the floor ones went in behind the floor)
            for (int p = 0; p < 7; p++) PipeWarn(sb, p, alpha);
            if (Pouring && _pourAge >= 0 && _pourAge <= PourTime)  // fire breath out between his teeth bending down onto the floor, layered like the golem's laser (under his skull so it comes out from behind his teeth)
            {
                float w = MathF.Min(1, _pourAge / 0.08f) * MathF.Min(1, (PourTime - _pourAge + 0.12f) / 0.12f) * (1 + 0.12f * MathF.Sin(Life * 45));  // snaps on, wobbles, thins out at the end
                var end = PourAt(1);
                var layers = new[] { (26f, new Color(255, 40, 20, 0) * 0.35f), (14f, new Color(255, 110, 60, 0) * 0.8f), (5f, Color.White) };
                foreach (var (thick, shade) in layers)
                    for (int k = 0; k < PourSegs; k++)
                    {
                        Vector2 from = PourAt(k / (float)PourSegs), d = PourAt((k + 1f) / PourSegs) - from;
                        sb.Draw(Pixel, from, null, shade * alpha, MathF.Atan2(d.Y, d.X), new Vector2(0, 0.5f), new Vector2(d.Length(), thick * w * PourThick(k)), SpriteEffects.None, 0f);
                    }
                foreach (var (thick, shade) in layers) Circle(sb, end, thick * w * PourThick(PourSegs - 1) / 2, shade * alpha);  // round end where it meets the floor, not a flat cut
                if (Glow != null) sb.Draw(Glow, end, null, new Color(255, 120, 80, 0) * alpha, 0f, new Vector2(Glow.Width / 2f, Glow.Height / 2f), new Vector2(6f, 2.4f) * w, SpriteEffects.None, 0f);  // splash of light spread along the floor
                for (int f = -2; f <= 2; f++)  // flames licking up where it hits
                    Spike(sb, end.X + f * 9, Floor + 2, 10, (14 + 9 * MathF.Sin(Life * 26 + f * 2.3f)) * (1 - MathF.Abs(f) * 0.25f) * w, Color.Lerp(FireCore, FireOut, MathF.Abs(f) / 2f) * alpha);
                for (int k = 0; k < 5; k++)  // sparks kicking off where it hits
                {
                    var sp = end + new Vector2(RandomHelper.NextFloat(-18, 18), RandomHelper.NextFloat(-22, 2));
                    Box(sb, sp.X, sp.Y, 3, 3, Color.Lerp(Color.White, FireOut, RandomHelper.NextFloat(0, 1)) * alpha);
                }
            }
            if (!Hidden)  // him over every pipe, then the front of the pipes he's using over him so he goes in and out of those
            {
                if (_state is State.Rise or State.Sink) InPipe(sb, () => DrawDragon(sb, alpha * fade));
                else DrawDragon(sb, alpha * fade);
                for (int p = 0; p < 7; p++) if (p == _pipe || Snaking && _route.Contains(p)) DrawPipeArt(sb, p, alpha, Hot(p), true);
            }
            for (int p = 0; p < 7; p++) if (Warned(p)) Warn(sb, Mouth(p) + Out(p) * 70, alpha);  // the !s over everything

            DrawWarnings(sb, alpha);
            foreach (var (head, dir) in _bursts)
                for (float d = 0; d < BurstLen; d += 12)  // fat at the front, thin at the tail
                {
                    float u = 1 - d / BurstLen, r = 7 + 9 * u + 2 * MathF.Sin(Life * 30 + d);
                    var at = new Vector2(head - dir * d, WallY + 3 * MathF.Sin(Life * 20 + d * 0.1f));
                    Circle(sb, at, r, Color.Lerp(FireOut, FireMid, u) * u * alpha);  // fades out toward the tail
                    Circle(sb, at, r * 0.45f, FireCore * u * alpha);
                }
            foreach (var (head, _) in _bursts) Shadow(sb, new Vector2(head, WallY), 16, alpha);
            foreach (var (b, _, _) in _balls) Shadow(sb, b, BallR, alpha);
            foreach (var (b, _, _, _) in _spit) Shadow(sb, b, SpitR, alpha);
            foreach (var (b, v, age) in _balls)  // puff up as they come out, the pipe ones gutter out at the end
                Ball(sb, b, v, BallR * MathF.Min(1, 0.4f + age / 0.12f), MathHelper.Clamp((BallLife - age) / 0.3f, 0, 1) * alpha, FireOut, FireMid, FireCore, new Color(200, 30, 10));
            foreach (var (b, v, age, land) in _spit)
            {
                if (!float.IsNaN(land)) FloorMark(sb, land, 26, 1, alpha * 0.8f, false);  // where a lobbed one comes down
                Ball(sb, b, v, SpitR * MathF.Min(1, 0.4f + age / 0.12f), alpha, SpitOut, SpitMid, SpitCore, new Color(20, 30, 150));
            }
        }

        // Fireball: heat glow, a flame tail licking off the back, a hot core at the front, embers flicking off
        private void Ball(SpriteBatch sb, Vector2 b, Vector2 v, float r, float a, Color outer, Color mid, Color core, Color tail)
        {
            float flick = 1 + 0.1f * MathF.Sin(Life * 40 + b.X);
            var back = v == Vector2.Zero ? Vector2.UnitY : -Vector2.Normalize(v);
            var side = new Vector2(-back.Y, back.X);
            if (Glow != null) sb.Draw(Glow, b, null, new Color((int)outer.R, outer.G, outer.B, 0) * 0.5f * a, 0f, new Vector2(Glow.Width / 2f, Glow.Height / 2f), r * 5f / Glow.Width, SpriteEffects.None, 0f);  // lights up the cave around it
            for (int t = 7; t >= 1; t--)  // tail: wobbles, thins and cools toward the back
            {
                float k = t / 7f;
                var at = b + back * t * r * 0.5f + side * MathF.Sin(Life * 24 - t * 1.2f + b.X * 0.1f) * 4 * k;
                Circle(sb, at, r * (1 - k * 0.7f) * flick, Color.Lerp(mid, tail, k) * (1 - k * 0.8f) * a);
            }
            Circle(sb, b, r * flick, outer * a);
            Circle(sb, b - back * 2, r * 0.72f, mid * a);
            Circle(sb, b - back * 3.5f, r * 0.42f, core * a);  // white hot toward the front
            for (int e = 0; e < 3; e++)  // embers drifting off behind it
            {
                float ph = (Life * 2.5f + e / 3f + b.X * 0.013f) % 1;
                var at = b + back * (r + ph * 30) + side * MathF.Sin(e * 2.1f + Life * 7) * 10 * ph;
                Box(sb, at.X - 1, at.Y - 1, 3, 3, Color.Lerp(core, outer, ph) * (1 - ph) * a);
            }
        }

        public Texture2D Glow;  // soft round glow for the beam's ends (the golem's, set by the arena)

        // Bone dragon art (set by the arena): the skull facing right, then one neck bone, chained up out of the pipe
        public Texture2D Bones;
        private static readonly Rectangle SkullSrc = new(0, 0, 17, 16), BoneSrc = new(18, 0, 8, 5);
        private const float BoneScale = 4f;

        private void DrawDragon(SpriteBatch sb, float a)
        {
            if (Bones == null) return;
            var tint = Flash(Color.White) * a;
            bool tired = _state == State.Tired;
            var f = tired && _pipe < 3 ? Vector2.Normalize(_face + new Vector2(0, 0.5f)) : _face;  // droops when tired
            var neckFrom = Hole(_pipe) - Out(_pipe) * 20;
            var d = Pos - neckFrom;
            float len = d.Length();
            if (Snaking)  // bones laid along the path behind his head, none underground
            {
                for (float s = 0; s < MathHelper.Clamp(_snakeS, 0, _snakeTotal) - 14; s += 19)
                    if (SnakeAt(s, out bool under, out var way) is var at && !under)
                        sb.Draw(Bones, at, BoneSrc, tint, MathF.Atan2(way.Y, way.X) + MathHelper.PiOver2, new Vector2(4, 2.5f), BoneScale, SpriteEffects.None, 0f);
                if (_snakeHidden) return;
            }
            else if (len > 1)  // bones end to end from inside the pipe up to his skull, the middle sways a lil
            {
                var dir = d / len;
                var side = new Vector2(-dir.Y, dir.X);
                float ang = MathF.Atan2(dir.Y, dir.X) + MathHelper.PiOver2;  // the bone art lies across the neck
                int n = (int)(len / 19) + 1;  // about one bone's height apart so they stack end to end
                for (int i = 0; i < n; i++)
                {
                    float t = i / (float)n;
                    sb.Draw(Bones, neckFrom + d * t + side * MathF.Sin(t * MathF.PI) * 6 * MathF.Sin(Life * 3), BoneSrc, tint, ang, new Vector2(4, 2.5f), BoneScale, SpriteEffects.None, 0f);
                }
            }
            bool flip = f.X < 0;  // the skull art faces right
            sb.Draw(Bones, Pos, SkullSrc, tint, flip ? MathF.Atan2(-f.Y, -f.X) : MathF.Atan2(f.Y, f.X), new Vector2(8.5f, 8), BoneScale, flip ? SpriteEffects.FlipHorizontally : SpriteEffects.None, 0f);
            if (tired && _pipe >= 3 && (int)(Life * 3) % 2 == 0) Circle(sb, Pos + f * 36 + new Vector2(0, -10 - Life * 30 % 20), 6, Color.Gray * 0.6f * a);  // panting smoke (not in the floor pipes, it drifted over the pipe)
        }

        private void PipeWarn(SpriteBatch sb, int p, float alpha)
        {
            var m = Mouth(p);
            if (Warned(p))  // smoke puffing out of the mouth (its ! goes on later, over him)
            {
                var o = Out(p);
                for (int s = 0; s < 3; s++)  // smoke puffing out of the hole
                {
                    float d = (Life * 60 + s * 20) % 50;
                    var side = new Vector2(o.Y, o.X) * (s - 1) * 12;
                    Circle(sb, m + o * (10 + d) + side, 8, Color.Gray * 0.5f * alpha);
                }
            }
        }

        // Smoke and a ! out of a pipe only before something comes out of it: him about to pop out, or an empty floor pipe about to spit
        // (once he's out and attacking, the pipe he's in just glows, or the smoke would puff out over him)
        private bool Warned(int p) => _state == State.Warn && (p == _pipe || _move == Move.Snake && _route.Contains(p)) || p == _extraPipe;
        private bool BurstNext(int p) => _state == State.Attack && _move == Move.Side && _shots < Bursts && BurstPipe(_shots) == p && BurstTime(_shots) - T < 0.5f;
        // How red hot a pipe is: pulses before it fires, stays red hot while it pours, cools off after a fireball
        private float Hot(int p) => MathF.Max(_heat[p], Warned(p) || BurstNext(p) || Pouring && _pourAge < 0 && p == _pipe ? 0.55f + 0.45f * MathF.Sin(Life * 20) : Pouring && p == _pipe ? 1 : 0);

        // The pipe art, front = only the part in front of the mouth's lip (drawn over him)
        private void DrawPipeArt(SpriteBatch sb, int p, float alpha, float hot, bool front)
        {
            if (PipeArt == null) return;
            var m = Mouth(p);
            int type = p < 3 ? 0 : p < 5 ? 1 : 2;
            Vector2 at = p < 3 ? new(m.X, Floor) : p == 3 ? new(0, WallY) : p == 4 ? new(854, WallY) : new(m.X, 0);  // floor line, wall or top: where it stands and boings from
            float wob = MathF.Sin((1 - _bounce[p]) * MathF.PI * 3) * _bounce[p] * 0.18f;  // boing: stretches along the pipe, squashes across, settles
            var scale = type == 1 ? new Vector2(1 + wob, 1 - wob * 0.6f) : new Vector2(1 - wob * 0.6f, 1 + wob);
            for (int h = 0; h < 2 && (h == 0 || hot > 0); h++)  // plain, then the red hot one over it
            {
                var src = PipeSrc[type + h * 3];
                float down = 0;  // floor pipes: how much of this piece is under the floor line
                if (type == 0 && front) src = new Rectangle(src.X, src.Y + FloorCut, src.Width, src.Height - FloorCut - Sink);  // over him, so it stops at the floor (the floor's drawn over the rest)
                else if (type == 0) down = Sink;
                else if (front) src = type == 1 ? new Rectangle(src.X, src.Y, WallCut, src.Height) : new Rectangle(src.X, src.Y, src.Width, CeilCut);
                var origin = type == 0 ? new Vector2(src.Width / 2f, src.Height - down) : type == 2 ? new Vector2(src.Width / 2f, 0) : new Vector2(p == 4 ? src.Width : 0, src.Height / 2f);
                sb.Draw(PipeArt, at, src, Color.White * (h == 0 ? 1 : hot) * alpha, 0f, origin, scale, p == 4 ? SpriteEffects.FlipHorizontally : SpriteEffects.None, 0f);
            }
        }

        // Red floor bar over the whole sweep before the pour, a dashed line across the room before each wall burst, dots where his head will snake
        private void DrawWarnings(SpriteBatch sb, float alpha)
        {
            if (Settings.Rocky) return;
            if (_state == State.Warn && _move == Move.Snake)
                for (int i = 0; i + 1 < _route.Count; i += 2)
                {
                    Vector2 a = Front(_route[i]), b = Front(_route[i + 1]);
                    for (float s = 0, len = Vector2.Distance(a, b); s < len; s += 14) { var at = Vector2.Lerp(a, b, s / len); Box(sb, at.X - 3, at.Y - 3, 6, 6, Color.Red * 0.7f * alpha); }
                }
            if (_state != State.Attack) return;
            if (Pouring && _pourAge < 0)
                FloorMark(sb, (_pourFrom + _pourTo) / 2, MathF.Abs(_pourTo - _pourFrom) / 2 + 26, 1 + _pourAge * Pace / PourWarn, alpha, false);  // the ! is at the pipe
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
            if (Bones != null) { sb.Draw(Bones, at, SkullSrc, Flash(Color.White) * alpha, 0f, new Vector2(8.5f, 8), 2f, SpriteEffects.None, 0f); return true; }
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
