using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Runner_Game
{
    /// <summary>
    /// Blue cave boss. Icicles grow back along the ceiling and drop at random the whole fight.
    /// It takes turns: a swoop at you (then it hangs low catching its breath, that's when you smash it), then frost breath.
    /// At set health marks it stops for a wing gust toward the pits or an icicle rain, and can't be hurt during either. It screeches to start the fight and when it rages
    /// </summary>
    public class Bat : ShapeBoss
    {
        protected override int MaxHp => 26;
        public override Color Color => new(120, 180, 255);
        private enum State { Fly, Warn, Dive, Rest, Climb, Move, Rain, Breath, Gust }
        private State _state = State.Fly, _next;  // its swoop in is the entrance, then it's straight into the fight
        // Health left (of the full bar) where it does the gust or the rain, in order
        private static readonly (float At, State Trick)[] Marks = { (0.8f, State.Gust), (0.6f, State.Rain), (0.4f, State.Gust), (0.2f, State.Rain) };
        private int _mark;
        private int _lastRain = -1;             // icicle rain pattern last time
        private float _aimX;                    // where the swoop bottoms out (follows you while it warns)
        private float _flyFor = 0.8f;
        private bool _diveNext = true;          // takes turns: swoop, trick, swoop...
        private Vector2 _from, _to, _out;      // swoop: start, lowest point (at you), where it pulls out
        private Vector2 _spot;                 // where it flies to for a trick
        private int _dives;                    // raging it swoops twice in a row
        private bool _started;                 // the trick's first frame already ran

        // Ice spike pits in the floor (screen x, width), step in one and you fall like the caves' gaps
        public static readonly (float X, float W)[] Pits = { (0, 96), (768, 96) };  // 3 floor tiles each, flush with the walls (no floor past them), on the tile grid, the gust blows you toward them
        public static bool InPit(float x) => Array.Exists(Pits, p => x >= p.X && x < p.X + p.W);
        // Floor tile for this spot: 11 the gap, 9 / 10 the rounded edge just before / after it, null = plain floor
        public static int? PitTile(float x) => InPit(x) ? 11 : InPit(x + 32) ? 9 : InPit(x - 32) ? 10 : null;

        // ---- Ceiling icicles: 9 spots that grow back after they fall, plus extra ones the icicle rain grows in between
        private sealed class Ice { public float X, Y = Top, Grow, Wait, Vy; public bool Falling, Fast; public int Slot = -1; }
        private readonly List<Ice> _ice = new();
        private const float Top = 22f, IceScale = 0.6f, Gap = 43.75f;
        private static float SlotX(int i) => 80 + i * Gap * 2;
        private float _dropTimer = 1.5f;
        private float IceH => (Icicle?.Height ?? 107) * IceScale;

        // ---- Tricks
        private readonly List<(float X0, float X1, float Age)> _frost = new();  // frozen floor strips (hurt to stand on)
        private float _breathDir, _breathX;                                       // which way the breath goes, where the frozen strip starts
        private const float FrostLife = 3f;
        private float _gustDir;                                                   // which way the wind shoves you
        private readonly List<(Vector2 From, float Born)> _rings = new();         // screech rings rolling out (just for show, Born = Life when screamed)
        private float _screamAt = -9;
        private const float RingSpeed = 300f;
        private float Windup => 0.7f / Pace;

        // ---- Polish: dive afterimages, frost bursts along the breath, dust kicked up by the gust
        private readonly List<Vector2> _trail = new();
        private float _trailTimer, _fxTimer, _frostFxX;
        private bool _skimmed;

        public Bat()
        {
            Pos = SwoopFrom; Radius = 22;  // off screen till its entrance
            for (int i = 0; i < 9; i++) _ice.Add(new Ice { X = SlotX(i), Slot = i, Grow = 1 });
        }

        private void Go(State s) { _state = s; T = 0; _started = false; }

        // Entrance: screeches off screen, shoots in from the top right, swoops low across the room, pulls up to the middle and screams
        private static readonly Vector2 SwoopFrom = new(940, 30), Hover = new(427, 140);
        private const float SwoopTime = 0.9f;
        public override Vector2 Spot => Hover;
        protected override void Entrance(float dt)
        {
            if (EnterT - dt <= 0) Sfx.Play("bat_screech", 0.6f);
            float k = MathHelper.Clamp(EnterT / SwoopTime, 0, 1);
            Pos = Curve(SwoopFrom, new Vector2(600, Floor - 80), Hover, 1 - (1 - k) * (1 - k)) + new Vector2(0, k >= 1 ? 6 * MathF.Sin(Life * 3) : 0);  // fast in, eases into a hover
            if (k < 1 && (_trailTimer -= dt) <= 0) { _trail.Add(Pos); _trailTimer = 0.03f; if (_trail.Count > 6) _trail.RemoveAt(0); }
            if (EnterT - dt < SwoopTime && EnterT >= SwoopTime) { _trail.Clear(); Screech(); }
        }

        protected override void Think(float dt, Runner runner, Action<string> hurt)
        {
            var me = runner.Bounds;
            float px = me.X + me.Width / 2;
            Vector2 Loop() => new(427 + 290 * MathF.Sin(Life * 0.9f * Pace), 125 + 35 * MathF.Sin(Life * 1.8f * Pace));
            // Crossed a health mark: drops whatever it's doing for that trick (skips any it blew past in one hit)
            int crossed = _mark;
            while (crossed < Marks.Length && Hp <= Marks[crossed].At * MaxHp) crossed++;
            if (crossed > _mark && _state is not (State.Move or State.Rain or State.Gust)) { _mark = crossed; _trail.Clear(); StartTrick(Marks[crossed - 1].Trick); }
            bool first = !_started; _started = true;
            switch (_state)
            {
                case State.Fly:  // big lazy figure 8 across the top
                    Pos += (Loop() - Pos) * MathF.Min(1, dt * 6);
                    if (T > _flyFor)
                    {
                        if (_diveNext) { Go(State.Warn); _dives = Enraged ? 2 : 1; }
                        else StartTrick(State.Breath);
                    }
                    break;
                case State.Warn:  // stops dead with a ! and shivers
                    if (first) Fx?.Play(SpriteFx.Kind.Charge, Pos, 1.6f, Color.Red, false, 1.5f, () => Pos);  // red glow gathering on it
                    _aimX = MathHelper.Clamp(px, 80, 774);
                    if (T > 0.6f / Pace) { Go(State.Dive); (_from, _to, _out) = Swoop(); Sfx.Play("bat_screech", 0.5f); }
                    break;
                case State.Dive:  // curve down to you, skims the floor, then levels out on the far side
                {
                    float k = MathHelper.Clamp(T / (0.9f / Pace), 0, 1);
                    Pos = Curve(_from, _to, _out, k);
                    Pos.X = MathHelper.Clamp(Pos.X, 60, 794);
                    if (new CollisionExercise.Collisions.BoundingCircle(Pos, Radius * 0.85f).CollidesWith(me)) Hit(hurt, "hit", Pos.X);
                    if ((_trailTimer -= dt) <= 0) { _trail.Add(Pos); _trailTimer = 0.03f; if (_trail.Count > 6) _trail.RemoveAt(0); }
                    if (first) _skimmed = false;
                    if (!_skimmed && k > 0.5f)  // skims the floor: snow kicked up both ways
                    {
                        _skimmed = true;
                        Fx?.Play(SpriteFx.Kind.Dust, new Vector2(Pos.X - 24, Floor + 4), 2.2f, new Color(200, 235, 255), true);
                        Fx?.Play(SpriteFx.Kind.Dust, new Vector2(Pos.X + 24, Floor + 4), 2.2f, new Color(200, 235, 255));
                    }
                    if (k >= 1) { Go(State.Rest); _trail.Clear(); }
                    break;
                }
                case State.Rest:  // wings droop, hangs low and open
                    Pos.Y = Floor - 49 + 6 * MathF.Sin(Life * 4);
                    if (T > (Enraged ? 1.1f : 1.6f)) { if (--_dives > 0) Go(State.Warn); else Go(State.Climb); }
                    break;
                case State.Climb:
                    Pos += (new Vector2(Loop().X, 125) - Pos) * MathF.Min(1, dt * 4);
                    if (T > 0.8f) { Go(State.Fly); _flyFor = RandomHelper.NextFloat(1.8f, 3f) / Pace; _diveNext = false; }
                    break;
                case State.Move:  // flies over to where the trick happens
                    Pos += (_spot - Pos) * MathF.Min(1, dt * 5);
                    if (T > 0.6f) Go(_next);
                    break;

                case State.Rain:  // screech, the icicles shake loose in a pattern (never the same one twice)
                    if (first)
                    {
                        Sfx.Play("golem_roar", 0.45f);
                        Fx?.Play(SpriteFx.Kind.SparkMedium, Pos + new Vector2(0, 12), 2.4f, Rim);
                        int pattern; do pattern = RandomHelper.Next(0, 3); while (pattern == _lastRain);
                        _lastRain = pattern;
                        // every pattern leaves safe spots at least 2 icicles wide (about 110 px), never just one
                        float safe1 = RandomHelper.NextFloat(160, 360), safe2 = RandomHelper.NextFloat(500, 700);
                        int from = RandomHelper.Next(0, 1) == 0 ? 0 : 16;
                        for (int k = 0; k <= 16; k++)
                        {
                            float x = 80 + k * Gap, wait, near = MathF.Min(MathF.Abs(x - safe1), MathF.Abs(x - safe2));
                            switch (pattern)
                            {
                                case 0: if (near < 70) continue; wait = 1f + 0.04f * near / Gap; break;                     // all but 2 gaps, drops from the gaps outward
                                case 1: if (k % 4 is 1 or 2) continue; wait = 1f + 0.11f * Math.Abs(k - from); break;     // sweeps from one wall to the other, every 4 spots 2 stay up to hide under
                                case 2: wait = 1f + (k % 4 < 2 ? 0 : 1.2f); break;                                          // pairs fall, then the pairs between (stand under one, then move over)
                                default: if (k is >= 7 and <= 9) continue; wait = 1f + 0.1f * Math.Min(k, 16 - k); break;  // closes in from both walls, the middle 3 stay up
                            }
                            var ice = k % 2 == 0 ? _ice.Find(i => i.Slot == k / 2 && !i.Falling) : null;
                            if (ice == null) _ice.Add(ice = new Ice { X = x });
                            ice.Fast = true;
                            ice.Wait = wait / Pace;
                        }
                    }
                    Pos += (_spot - Pos) * MathF.Min(1, dt * 5);
                    if (T > 3.4f / Pace) Rested();
                    break;

                case State.Breath:  // hovers on one side, breathes frost along the floor, the strip stays frozen a bit
                {
                    Pos += (_spot - Pos) * MathF.Min(1, dt * 5);
                    float length = Enraged ? 380 : 300, grow = MathHelper.Clamp((T - Windup) / 0.45f, 0, 1);
                    if (T > Windup && T - dt <= Windup) { Sfx.Play("beam", 0.45f); _frost.Add((_breathX, _breathX, 0)); }
                    if (T > Windup && T < Windup + 0.9f)
                    {
                        float front = _breathX + _breathDir * length * grow;
                        int last = _frost.Count - 1;
                        _frost[last] = (_breathX, front, 0);  // the strip grows with the breath (stays fresh till it stops)
                        if (T - dt <= Windup) _frostFxX = _breathX;
                        if (MathF.Abs(front - _frostFxX) > 40) { _frostFxX = front; if (!InPit(front)) Fx?.Play(SpriteFx.Kind.Ice, new Vector2(front, Floor - 10), 0.9f); }  // crackles as it freezes
                        if (InStrip(px, _breathX, front) && me.Y + me.Height > Floor - 120) Hit(hurt, "frost", _breathX);  // the cloud itself
                    }
                    if (T > Windup + 1.3f) Rested();
                    break;
                }

                case State.Gust:  // beats its wings hard, the wind shoves you out toward the edge (and the pits)
                    Pos += (_spot - Pos) * MathF.Min(1, dt * 5);
                    if (first) _gustDir = px == 427 ? 1 : MathF.Sign(px - 427);
                    if (T > Windup && T - dt <= Windup) Sfx.Play("rocket", 0.35f);
                    if (T > Windup && T < Windup + 2.4f)
                    {
                        _gustDir = MathF.Sign(px - Pos.X) is var d && d != 0 ? d : _gustDir;  // always away from it
                        runner.Position = new Vector2(MathHelper.Clamp(runner.Position.X + _gustDir * (Enraged ? 250 : 200) * dt, runner.MinX, runner.MaxX), runner.Position.Y);
                        if (runner.IsOnGround && (_fxTimer -= dt) <= 0) { _fxTimer = 0.14f; Fx?.Play(SpriteFx.Kind.Dust, new Vector2(px - _gustDir * 10, Floor + 4), 1.6f, new Color(200, 235, 255), _gustDir > 0); }  // skidding
                    }
                    if (T > Windup + 2.7f) Rested();
                    break;

            }

            UpdateIce(dt, px, me, hurt);

            // Frost strips: hurt while you stand on one
            for (int i = _frost.Count - 1; i >= 0; i--)
            {
                var (a, b, age) = _frost[i];
                bool fresh = _state == State.Breath && i == _frost.Count - 1;  // still being breathed
                if (!fresh && (age += dt) > FrostLife) { _frost.RemoveAt(i); continue; }
                _frost[i] = (a, b, age);
                if (runner.IsOnGround && InStrip(px, a, b)) Hit(hurt, "ground", (a + b) / 2);
            }

            // Pits: feet on the floor over one and you drop in (the arena does the fall)
            foreach (var (x, w) in Pits)
                if (runner.IsOnGround && px > x + 6 && px < x + w - 6) Hit(hurt, "pit", x < 427 ? 0 : 854);
        }

        // The swoop from here: start, lowest point (where you are), where it pulls out
        private (Vector2, Vector2, Vector2) Swoop()
        {
            var to = new Vector2(_aimX, Floor - 44);
            return (Pos, to, new Vector2(to.X + (to.X > Pos.X ? 260 : -260), Floor - 64));
        }
        private static Vector2 Curve(Vector2 from, Vector2 to, Vector2 o, float k)
        {
            var mid = 2 * to - (from + o) / 2;  // control point so the curve passes through your spot
            float u = 1 - k;
            return u * u * from + 2 * u * k * mid + k * k * o;
        }

        // Screams a ring out across the room (the intro and the roar into phase two, it doesn't hurt)
        private void Screech()
        {
            _rings.RemoveAll(r => (Life - r.Born) * RingSpeed > 900);
            _rings.Add((Pos + new Vector2(0, 10), Life)); _screamAt = Life;
            Sfx.Play("beam", 0.35f, 0.3f);
            Fx?.Play(SpriteFx.Kind.SparkSmall, Pos + new Vector2(0, 14), 2f, new Color(200, 170, 255));
        }
        protected override void Stomp() => Screech();

        private static bool InStrip(float x, float a, float b) => x > MathF.Min(a, b) && x < MathF.Max(a, b) && !InPit(x);

        // Flies to where the trick happens, then does it
        private void StartTrick(State trick)
        {
            _next = trick;
            switch (_next)
            {
                case State.Rain: _spot = new Vector2(427, 110); break;
                case State.Gust: _spot = new Vector2(427, 170); break;
                case State.Breath:
                    _breathDir = RandomHelper.Next(0, 1) == 0 ? 1 : -1;  // side it breathes from, toward the middle
                    _spot = new Vector2(_breathDir > 0 ? 100 : 754, Floor - 190);
                    _breathX = _spot.X - _breathDir * 30;
                    break;
            }
            Go(State.Move);
        }
        public override bool Open => _state == State.Rest;  // catching its breath, best time to hit it
        protected override float DamageScale => _state == State.Rest || Pos.Y > Floor - 110 ? 1f : 0.5f;  // up high it only takes half, down low by you it's full
        public override bool Immune => _state is State.Gust or State.Rain || _state == State.Move && _next is State.Gust or State.Rain;  // the health mark tricks
        private void Rested() { Go(State.Fly); _flyFor = 0.9f / Pace; _diveNext = true; }

        private void UpdateIce(float dt, float px, CollisionExercise.Collisions.BoundingRectangle me, Action<string> hurt)
        {
            // Every so often a full grown one starts shaking (half the time the one nearest you), not during the rain
            if (_state != State.Rain && (_dropTimer -= dt) <= 0)
            {
                var ready = _ice.FindAll(i => i.Slot >= 0 && i.Grow >= 1 && i.Wait <= 0 && !i.Falling);
                if (ready.Count > 0)
                {
                    ready.Sort((a, b) => MathF.Abs(a.X - px).CompareTo(MathF.Abs(b.X - px)));
                    ready[RandomHelper.Next(0, 1) == 0 ? 0 : RandomHelper.Next(0, ready.Count - 1)].Wait = 0.8f / Pace;
                }
                _dropTimer = (Enraged ? 1.3f : 2f) / Pace * RandomHelper.NextFloat(0.8f, 1.2f);
            }
            var regrow = new List<Ice>();
            for (int i = _ice.Count - 1; i >= 0; i--)
            {
                var ice = _ice[i];
                if (!ice.Falling)
                {
                    ice.Grow = MathF.Min(1, ice.Grow + dt * (ice.Fast ? 4f : 0.28f));  // regrows in about 4 seconds
                    if (ice.Wait > 0 && (ice.Wait -= dt) <= 0)
                    {
                        ice.Falling = true;
                        if (ice.Slot >= 0) { regrow.Add(new Ice { X = ice.X, Slot = ice.Slot, Grow = -0.4f }); ice.Slot = -1; }  // a stub starts growing back right away
                    }
                    continue;
                }
                ice.Vy += 1300 * dt;
                ice.Y += ice.Vy * dt;
                if (Touches(me, ice.X - 10, ice.Y + 16, 20, IceH - 22)) { Hit(hurt, "rock", ice.X); Shatter(ice); _ice.RemoveAt(i); continue; }
                if (ice.Y + IceH * 0.85f >= Floor) { Shatter(ice); _ice.RemoveAt(i); }
            }
            _ice.AddRange(regrow);
        }
        private void Shatter(Ice ice)
        {
            Fx?.Play(SpriteFx.Kind.Ice, new Vector2(ice.X, MathF.Min(ice.Y + IceH * 0.8f, Floor - 10)), 0.7f);
            Sfx.Play("shield_bonk", 0.2f);
        }

        public override void Sweep(Vector2 point, float reach, Action<Vector2> fistBroken, Func<Vector2, float, bool> inSwing = null)
        {
            for (int i = _ice.Count - 1; i >= 0; i--)  // only falling ones: swinging at it up by the ceiling used to burst the hanging ones into rock debris
            {
                var ice = _ice[i];
                var mid = new Vector2(ice.X, ice.Y + IceH * 0.6f);
                if (!ice.Falling || !(inSwing?.Invoke(mid, 14) ?? Vector2.Distance(mid, point) < reach + 14)) continue;
                Shatter(ice);  // breaks as ice, not the rock crash
                _ice.RemoveAt(i);
            }
        }
        protected override void ClearHazards() { _ice.RemoveAll(i => i.Falling || i.Slot < 0); _frost.Clear(); _rings.Clear(); _trail.Clear(); }

        // ---- Look: dark navy ice bat with a black outline, cyan rims, pale belly
        private static readonly Color Ink = new(8, 12, 28), Wing = new(34, 52, 98), WingTop = new(62, 92, 150), Fur = new(70, 104, 168), Belly = new(140, 186, 230), Rim = new(120, 220, 245);

        protected override void DrawBoss(SpriteBatch sb, float alpha, float fade)
        {
            DrawPits(sb, alpha);
            DrawFrost(sb, alpha);
            DrawIce(sb, alpha);
            DrawRings(sb, alpha);
            if (_state == State.Gust && T > Windup && T < Windup + 2.4f) DrawWind(sb, alpha);
            if (_state == State.Breath) DrawBreath(sb, alpha);

            for (int i = 0; i < _trail.Count; i++)  // dive afterimages, fading toward the tail
                Circle(sb, _trail[i], Radius * (0.6f + 0.06f * i), Rim * (0.06f + 0.05f * i) * alpha * fade);
            if (_state == State.Rain && T < 0.45f)  // screech shock ring
                for (float ang = 0; ang < MathHelper.TwoPi; ang += 0.08f)
                    Box(sb, Pos.X + MathF.Cos(ang) * (34 + T * 420), Pos.Y + MathF.Sin(ang) * (34 + T * 420), 3, 3, Rim * (1 - T / 0.45f) * alpha);
            bool resting = _state == State.Rest;
            float flap = resting ? -0.2f : MathF.Sin(Life * (_state is State.Dive or State.Gust ? 30 : 14));  // wings flap fast on the dive and the gust, droop when resting
            bool winding = _state == State.Warn || (_state is State.Rain or State.Breath or State.Gust && T < Windup);
            float shiver = winding ? MathF.Sin(Life * 80) * 3 : 0;
            if (_state == State.Warn && !Settings.Rocky)  // the swoop it's about to do, dotted, following you till it goes
            {
                var (from, to, o) = Swoop();
                for (float k = 0.04f; k < 1; k += 0.04f)
                {
                    var p = Curve(from, to, o, k);
                    Box(sb, p.X - 2, p.Y - 2, 4, 4, Color.Red * (0.35f + 0.3f * MathF.Sin(Life * 20 - k * 12)) * alpha);
                }
                FloorMark(sb, to.X, 30, T / (0.6f / Pace), alpha, false);
            }
            DrawBat(sb, Pos + new Vector2(shiver, 0), flap, alpha * fade);
            if (winding) Warn(sb, Pos - new Vector2(0, Radius + 40), alpha);
            if (resting && !Dying)  // dizzy stars over its head: smash it now
                for (int k = 0; k < 3; k++)
                {
                    float ang = Life * 5 + k * MathHelper.TwoPi / 3;
                    var st = Pos + new Vector2(MathF.Cos(ang) * 18, -Radius - 14 + MathF.Sin(ang) * 6);
                    Box(sb, st.X - 4, st.Y - 1, 9, 3, new Color(255, 240, 140) * alpha); Box(sb, st.X - 1, st.Y - 4, 3, 9, new Color(255, 240, 140) * alpha);
                }
        }

        // Elthen's bat sheet (set by the arena): 5 frames a row in 16x24 cells, rows fly / hurt / death, blown up with sharp pixels
        public Texture2D Art;
        private const int CellW = 16, CellH = 24;
        private const float ArtScale = 6f;  // 96 px across the wings, about the old shape bat
        private void DrawArt(SpriteBatch sb, Vector2 at, float a)
        {
            int row = Dying ? 2 : HitFlash > 0 ? 1 : 0;
            int frame = Dying ? Math.Min(4, (int)(DieT / 0.2f)) : _state == State.Rest ? 3 : (int)(Life * (_state is State.Dive or State.Gust ? 18 : 10)) % 5;
            sb.Draw(Art, at, new Rectangle(frame * CellW, row * CellH, CellW, CellH), Flash(Color.White) * a, 0f, new Vector2(CellW / 2f, 8), ArtScale, SpriteEffects.None, 0f);
        }

        private void DrawBat(SpriteBatch sb, Vector2 at, float flap, float a)
        {
            if (Art != null) { DrawArt(sb, at, a); return; }
            float r = Radius, s = r / 30f;  // drawn for a 30 radius bat, scaled down with it
            bool mouth = Life - _screamAt < 0.4f || _state == State.Breath && T > Windup;
            for (int pass = 0; pass < 2; pass++)  // pass 0 = black outline, pass 1 = colors
            {
                float o = pass == 0 ? 3 : 0;
                for (int side = -1; side <= 1; side += 2)  // each wing: 3 bony fingers with membrane, cyan tips
                    for (int k = 2; k >= 0; k--)
                    {
                        float wx = at.X + side * (r + (6 + k * 17) * s), up = (24 + 14 * flap + k * 4) * s, down = (12 + 16 * flap - k * 2) * s;
                        Spike(sb, wx, at.Y + 4 * s, 24 * s + o * 2, -(up + o), pass == 0 ? Ink * a : Flash(k == 0 ? WingTop : Wing) * a);
                        Spike(sb, wx, at.Y + 4 * s, 24 * s + o * 2, down + o, pass == 0 ? Ink * a : Flash(Wing) * a);
                        if (pass == 1) Spike(sb, wx, at.Y + 4 * s + up - 7 * s, 7 * s, -7 * s, Rim * 0.8f * a);  // frosty tip
                    }
                Spike(sb, at.X - 14 * s, at.Y - r + 8 * s, 13 * s + o * 2, 19 * s + o, pass == 0 ? Ink * a : Flash(Fur) * a);  // ears
                Spike(sb, at.X + 14 * s, at.Y - r + 8 * s, 13 * s + o * 2, 19 * s + o, pass == 0 ? Ink * a : Flash(Fur) * a);
                Circle(sb, at, r + o, pass == 0 ? Ink * a : Flash(Fur) * a);
            }
            Spike(sb, at.X - 14 * s, at.Y - r + 8 * s, 6 * s, 11 * s, Belly * 0.7f * a); Spike(sb, at.X + 14 * s, at.Y - r + 8 * s, 6 * s, 11 * s, Belly * 0.7f * a);  // inner ears
            Circle(sb, at + new Vector2(0, 9) * s, r * 0.62f, Flash(Belly) * a);   // pale belly
            Circle(sb, at + new Vector2(-9, -12) * s, 6 * s, Color.White * 0.25f * a); // shine
            var eye = Enraged ? new Color(255, 60, 60) : new Color(170, 245, 255);
            Box(sb, at.X - 13 * s, at.Y - 9 * s, 8 * s, 7 * s, Ink * a); Box(sb, at.X + 5 * s, at.Y - 9 * s, 8 * s, 7 * s, Ink * a);
            Box(sb, at.X - 12 * s, at.Y - 8 * s, 6 * s, 5 * s, eye * a); Box(sb, at.X + 6 * s, at.Y - 8 * s, 6 * s, 5 * s, eye * a);
            if (mouth) Circle(sb, at + new Vector2(0, 12) * s, 8 * s, Ink * a);  // screaming / breathing
            Spike(sb, at.X - 6 * s, at.Y + 9 * s, 5 * s, -8 * s, Color.White * a); Spike(sb, at.X + 6 * s, at.Y + 9 * s, 5 * s, -8 * s, Color.White * a);  // fangs
        }

        // Pits: the arena lays the cave's gap tiles (rounded edges each side), the same pit ice as the caves sits inside them
        private void DrawPits(SpriteBatch sb, float alpha)
        {
            foreach (var (x, w) in Pits)
                foreach (float s in new[] { x + 21, x + w / 2, x + w - 21 })  // 0.75 scale art is 42 wide: one clump flush with each edge, one in the middle
                    Fx?.DrawLoop(sb, SpriteFx.Kind.PitIce, new Vector2(s, Floor + 28), 0.75f, new Color(140, 195, 255) * alpha, Life * 0.6f + s * 0.0116f);
        }

        private void DrawIce(SpriteBatch sb, float alpha)
        {
            if (Icicle == null) return;
            foreach (var ice in _ice)
            {
                bool shaking = !ice.Falling && ice.Wait > 0;
                if (shaking || ice.Falling) FloorMark(sb, ice.X, 12, ice.Falling ? 0.4f + 0.6f * ice.Y / Floor : 0.25f, alpha, shaking && _state != State.Rain);  // the rain only gets the red bars, a row of ! is a mess
                if (ice.Grow <= 0) continue;
                float jitter = shaking ? MathF.Sin(Life * 70 + ice.X) * 2 : 0;
                var scale = new Vector2(IceScale, IceScale * (ice.Falling ? 1 : ice.Grow));
                var at = new Vector2(ice.X + jitter, ice.Y);
                foreach (var o in new[] { new Vector2(-2, 0), new Vector2(2, 0), new Vector2(0, 2) })  // dark outline so they read as hazards over the painted icicles
                    sb.Draw(Icicle, at + o, null, Ink * alpha, 0f, new Vector2(Icicle.Width / 2f, 0), scale, SpriteEffects.None, 0f);
                sb.Draw(Icicle, at, null, new Color(225, 245, 255) * alpha, 0f, new Vector2(Icicle.Width / 2f, 0), scale, SpriteEffects.None, 0f);
            }
        }

        private void DrawFrost(SpriteBatch sb, float alpha)
        {
            if (_state == State.Breath && T < Windup)  // where it's about to freeze
            {
                float length = Enraged ? 380 : 300, mid = _breathX + _breathDir * length / 2;
                FloorMark(sb, mid, length / 2, T / Windup, alpha);
            }
            if (Fx == null) return;
            const float Tile = 60, Scale = 0.75f;  // the golem's ice wave spikes (80 px grown) laid in a row
            foreach (var (a, b, age) in _frost)
            {
                bool right = b >= a;
                float len = MathF.Abs(b - a), melt = age - (FrostLife - 0.5f);
                for (float d = 0; d < len; d += Tile)
                {
                    float x = a + (right ? d : -d);
                    if (InPit(x + (right ? Tile / 2 : -Tile / 2))) continue;
                    int frame = melt > 0 ? 12 + Math.Min(10, (int)(melt / 0.5f * 11)) : Math.Min(11, (int)((len - d) / Tile * 11));  // grows in with the breath, melts at the end
                    Fx.DrawFrame(sb, SpriteFx.Kind.IceWave, frame, new Vector2(x, Floor + 2), Scale, Color.White * alpha, !right);
                }
            }
        }

        private void DrawBreath(SpriteBatch sb, float alpha)
        {
            var mouth = Pos + new Vector2(0, 10);
            if (T < Windup)  // sucks in cold air
            {
                for (int i = 0; i < 8; i++)
                {
                    float ang = i * MathHelper.TwoPi / 8 + Life, d = 50 * (1 - (Life * 2 + i * 0.13f) % 1);
                    Box(sb, mouth.X + MathF.Cos(ang) * d, mouth.Y + MathF.Sin(ang) * d, 3, 3, new Color(190, 240, 255) * 0.8f * alpha);
                }
                return;
            }
            if (T > Windup + 0.9f) return;
            float length = Enraged ? 380 : 300, grow = MathHelper.Clamp((T - Windup) / 0.45f, 0, 1), front = _breathX + _breathDir * length * grow;
            for (int i = 0; i < 26; i++)  // puffs streaming from the mouth down onto the strip
            {
                float u = (i / 26f + Life * 2.5f) % 1, fx = MathHelper.Lerp(_breathX, front, (i * 0.618f) % 1);
                var p = Vector2.Lerp(mouth, new Vector2(fx, Floor - 8), u);
                float size = 6 + 14 * u;
                Circle(sb, p, size, new Color(190, 235, 255) * 0.35f * alpha);
            }
        }

        private void DrawWind(SpriteBatch sb, float alpha)
        {
            for (int i = 0; i < 18; i++)  // streaks blowing outward from it both ways
            {
                float y = 120 + (i * 53.7f) % (Floor - 130), dir = i % 2 == 0 ? 1 : -1;
                float u = (Life * 1.6f + i * 0.37f) % 1, x = Pos.X + dir * (40 + u * 520);
                Line(sb, new Vector2(x, y), new Vector2(x + dir * (30 + 30 * u), y), 2, new Color(210, 240, 255) * 0.45f * (1 - u) * alpha);
            }
        }

        private void DrawRings(SpriteBatch sb, float alpha)
        {
            foreach (var (from, born) in _rings)
            {
                float age = Life - born, r = 30 + age * RingSpeed, k = MathHelper.Clamp(1 - r / 900, 0, 1);
                if (k <= 0) continue;
                for (float ang = 0; ang < MathHelper.TwoPi; ang += 4f / r)  // dotted ring, cut off at the floor
                {
                    var p = from + new Vector2(MathF.Cos(ang), MathF.Sin(ang)) * r;
                    if (p.Y > Floor || p.Y < 30) continue;
                    Box(sb, p.X - 1, p.Y - 1, 3, 3, new Color(200, 170, 255) * 0.7f * k * alpha);
                }
            }
        }

        // Mini bat on the end of the health bar, dark outline, flashes when hit like the golem's head
        public override bool DrawIcon(SpriteBatch sb, Vector2 at, float alpha)
        {
            if (Art != null) { sb.Draw(Art, at, new Rectangle(0, 0, CellW, CellH), Flash(Color.White) * alpha, 0f, new Vector2(CellW / 2f, 8), 3f, SpriteEffects.None, 0f); return true; }
            for (int side = -1; side <= 1; side += 2)  // wings: two spikes each side
                for (int k = 0; k < 2; k++)
                {
                    float wx = at.X + side * (15 + k * 8);
                    Spike(sb, wx, at.Y + 3, 13, 14 - k * 4, Ink * alpha);
                    Spike(sb, wx, at.Y + 2, 9, 11 - k * 4, Flash(Wing) * alpha);
                }
            Spike(sb, at.X - 7, at.Y - 9, 9, 11, Ink * alpha); Spike(sb, at.X + 7, at.Y - 9, 9, 11, Ink * alpha);
            Spike(sb, at.X - 7, at.Y - 9, 6, 9, Flash(Fur) * alpha); Spike(sb, at.X + 7, at.Y - 9, 6, 9, Flash(Fur) * alpha);  // ears
            Circle(sb, at, 15, Ink * alpha);
            Circle(sb, at, 13, Flash(Fur) * alpha);
            Circle(sb, at + new Vector2(0, 4), 8, Flash(Belly) * alpha);
            var eye = (Enraged ? new Color(255, 60, 60) : new Color(170, 245, 255)) * alpha;
            Box(sb, at.X - 6, at.Y - 4, 4, 4, eye); Box(sb, at.X + 2, at.Y - 4, 4, 4, eye);
            return true;
        }
    }
}
