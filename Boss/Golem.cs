using System;
using System.Collections.Generic;
using CollisionExercise.Collisions;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Content;
using Microsoft.Xna.Framework.Graphics;

namespace Runner_Game
{
    /// <summary>
    /// The Mecha-stone Golem boss at the end of the arena. Sheet is 10x10 cells of 100px and faces right
    /// Attacks: swipes (with a ! warning) when you get close, walks over, jumps at you, fist shot, an eye laser that sweeps in
    /// from the left or right, and two shielded phases (curled armor / crystal glow) where cave rocks rain from the ceiling
    /// </summary>
    public class Golem : IBoss
    {
        private enum State { Waiting, Idle, Walk, Windup, Swipe, Shoot, Laser, Armor, Glow, Jump, Pound, Walls, Tornado, Spikes, Roar, Dying }

        // Sheet rows
        private const int RowIdle = 0, RowGlow = 1, RowShoot = 2, RowArmor = 3, RowPunch = 4, RowLaser = 5, RowWalk = 6, RowDie = 7;
        private const int Cell = 100;
        public const float Scale = 3.5f;
        public const int MaxHp = 46, RageHp = 21;  // two bars: 25 for the first phase, 21 once he rages
        private const float RoarTime = 2.4f;
        private static readonly float[] RoarStomps = { 0.35f, 1.05f, 1.75f };
        private static readonly int[] ShieldHp = { 38, 29, 10 };  // bunkers up twice in the first phase, once in the second

        // Each phase has its own full bar, and it fills back up while he roars
        public float BarFill => _state == State.Roar ? MathHelper.Clamp((_t - 0.3f) / 1.5f, 0, 1)
            : Hp > RageHp ? (Hp - RageHp) / (float)(MaxHp - RageHp) : Hp / (float)RageHp;
        private bool Untouchable => Immune || _state == State.Roar;
        public bool Roaring => _state == State.Roar;

        // Attack bag: random, but each move gets 2 goes at most until they've all had theirs, and one left out a while is up next
        private static readonly State[] Moves = { State.Shoot, State.Pound, State.Spikes, State.Jump, State.Laser, State.Walls, State.Tornado };
        private static readonly int[] MoveWeight = { 3, 2, 2, 4, 2, 2, 2 };
        private readonly int[] _uses = new int[7], _since = new int[7];
        private const int MaxUses = 2, Starved = 6;  // picks without a move before it jumps the queue
        private State PickMove()
        {
            if (Array.TrueForAll(_uses, u => u >= MaxUses)) Array.Clear(_uses);
            int pick = -1;
            for (int i = 0; i < Moves.Length; i++)
                if (_uses[i] < MaxUses && _since[i] >= Starved && (pick < 0 || _since[i] > _since[pick])) pick = i;
            if (pick < 0)
            {
                int total = 0;
                for (int i = 0; i < Moves.Length; i++) if (_uses[i] < MaxUses) total += MoveWeight[i];
                int r = RandomHelper.Next(0, total - 1);  // Next includes the max
                for (int i = 0; i < Moves.Length && pick < 0; i++) if (_uses[i] < MaxUses && (r -= MoveWeight[i]) < 0) pick = i;
            }
            for (int i = 0; i < Moves.Length; i++) _since[i]++;
            _uses[pick]++; _since[pick] = 0;
            return Moves[pick];
        }

        // Raging, every warning is 0.3s shorter (never under 0.2s). Locked in when a move starts so one mid wind-up doesn't skip its hit
        private bool _quick;
        private float Quick(float t) => _quick ? MathF.Max(0.2f, t - 0.3f) : t;
        private float WallSlam => Quick(0.6f);
        private float WallWarn => Quick(1.1f);
        private float TornadoThrow => Quick(0.6f);
        private float SpikeSlam => Quick(0.45f);
        private float SpikeWarn => Quick(0.55f);
        private float WindupTime => Quick(0.6f);
        private float ThrowAt => Quick(0.95f);   // the rock throw holds its wind-up this long
        private float BeamWarn => Quick(0.75f);
        private float LaserCharge => Quick(0.7f);
        private float SlamAt(int k) => Quick(0.55f) + k * Quick(1.35f);  // ground pound: each slam a good while after the last
        private int _slams = 1;                  // 1 normally, 2-3 raging

        private Texture2D _sheet, _fist;
        private Texture2D _aura, _rageAura;  // outline + soft glow for every frame so he pops off the dark arena
        private static readonly float[] GlowFrame = { 0, 0.3f, 0.6f, 1, 1, 1, 0.6f, 0.25f };  // how lit his veins are in each glow frame
        private Texture2D _rageSheet;  // same sheet hue shifted purple

        // Rage: at half health his stone goes purple, he picks moves faster and throws 3 fists at once
        public bool Enraged => _state != State.Waiting && Hp <= RageHp;
        private float _rageT;  // seconds since he snapped, fades the purple in
        public Texture2D RockTexture, Pixel;   // set by the arena (the cave's falling rock, and a white pixel)
        public Texture2D WallTexture;          // cave wall, for the wall attack

        // Wall attack: he slams and stone walls burst out of the floor, then slide at you (jump them or smash them)
        private readonly List<(float X, int Dir, float Age)> _walls = new();
        private const float WallH = 480f, WallHalf = 36f, WallRise = 0.35f;  // full height like the cave walls, smash them or get hit
        private const float WallDelay = 1.2f, WallGap = 1.7f, TeleportScale = 4.5f;  // first wall once he's gone, then one every WallGap
        private int _wallFar = 1;  // which edge is far from you (the first one comes from there)
        private int WallDir(int k) => k % 2 == 0 ? _wallFar : -_wallFar;  // alternates edges
        private float WallSpot(int k) => WallDir(k) > 0 ? 30 : 824;          // the edge it comes in from
        private float _back;  // when he started blinking back in after the walls (0 = still gone)
        // Fades out at the slam and stays gone while his walls are out, then fades back in
        private float Seen => _state != State.Walls || _t < WallSlam + 0.1f ? 1
            : _back > 0 ? MathHelper.Clamp((_t - _back - 0.2f) / 0.3f, 0, 1) : MathHelper.Clamp(1 - (_t - WallSlam - 0.1f) / 0.25f, 0, 1);
        public bool Hidden => Seen < 0.5f;

        // Tornado move: one spins off his arm and drifts after you, smash it or get knocked
        private readonly List<(Vector2 Pos, float Vx, float Age)> _tornados = new();
        private const float TornadoLife = 4.5f, TornadoScale = 1.5f;
        private static BoundingRectangle TornadoBox(Vector2 p) => new(p.X - 25, p.Y - 100, 50, 100);
        private float _windCd;  // a breather between tornado shoves

        private const float IceScale = 1.3f, IceStep = 80 * IceScale, IceSpeed = 11 * WaveSpeed / IceStep / 15f;  // pound waves wear the ice wave, timed to keep up

        // One piece of the ice wave starting at x, growing the way the wave goes, tipped to match the floor under it so it hugs the hills
        private void IceAt(float x, int dir)
        {
            float a = dir > 0 ? x : x - IceStep, slope = MathF.Atan2(Floor(a + IceStep) - Floor(a), IceStep);
            Fx?.Play(SpriteFx.Kind.IceWave, new Vector2(x, Floor(x) + 2), IceScale, null, dir < 0, IceSpeed, null, slope);
        }

        private readonly List<(float X, float Age)> _spikeSpots = new();
        private const float SpikeScale = 1.6f, SpikeSpeed = 1.8f;  // short warning, the spike snaps up and back down
        private BoundingRectangle SpikeBox(float x) => new(x - 26, Floor(x) - 110, 52, 110);
        private bool SpikeUp(float age) => age > SpikeWarn + 0.07f && age < SpikeWarn + 0.48f;  // while the rock is out of the floor (sped up sheet)
        private float _touchCd;  // bumping into him hurts, this keeps it from hitting every frame
        private float _touchArm, _armDelay = 0.6f;  // how long he's been able to hurt on touch, and how long that takes to kick in (longer after a jump)
        public SpriteFont Font;                // for the ! warning
        public SpriteFx Fx;                    // the arena's effects, set by the arena
        private int _shownHp = MaxHp;          // last Hp we burst sparks for
        public Action Landed;                  // he hit the floor after a jump or a pound (the arena shakes the screen)
        public Action<int> Knock;             // his swing landed, push the player this way
        public bool Mirror;                    // Mirror Helm on, his laser bounces back into him
        public bool FistsReturn;               // Golemite Charm maxed, fists you break fly back into him
        private readonly List<Vector2> _returning = new();
        public Action Reflected;               // the laser hit the helm and bounced
        public Action Blown;                  // a tornado shoved you
        public Action<Vector2> Popped;         // you broke up a tornado (no rock bits, it's wind)

        // Ground pound shockwaves sliding along the floor both ways (x, direction), jump over them like the Quake Hammer's
        private readonly List<(float X, int Dir)> _waves = new();
        private const float WaveSpeed = 380f;
        private float _reflectTimer;

        // His own laser bounced off the Mirror Helm: chips him, or just bonks off the shield while he's bunkered
        private void Reflect()
        {
            Reflected?.Invoke();
            if (Untouchable) { _bonk = 0.25f; Sfx.Play("shield_bonk"); }
            else if (Hp > 1) { Hp--; _hitFlash = 0.12f; }
        }

        // Winding up an attack (the red ! blinks and his body lights up)
        private bool Telegraphing => _state == State.Windup || (_state == State.Walls && _t < WallSlam) || (_state == State.Spikes && _t < SpikeSlam)
            || (_state == State.Tornado && !_fired) || (_state == State.Shoot && !_fired) || (_state == State.Laser && !_fired) || (_state == State.Pound && _t < SlamAt(0));
        private readonly List<(Vector2 Pos, float Age, float Spin, Color Color, float Size)> _chunks = new();
        private Texture2D _shard;  // same rock shard the crash particles use  // rock bits kicked up by the shockwaves
        private readonly ShieldField _field = new();  // blue field + specks while he's shielded

        // His vein colors straight off the sprite, every golem effect uses these
        public static readonly Color Vein = new(40, 204, 223), VeinLight = new(138, 235, 241), RageVein = new(152, 223, 0);
        private float _life;  // total time awake, for the idle vein pulse
        public Texture2D Glow;
        private const float ChunkLife = 0.4f;  // quick fade
        public bool ShowHitboxes => Settings.ShowHitboxes;
        private State _state = State.Waiting;
        private float _t;
        private float _hitFlash, _bonk;  // bonk = something hit the shield
        private bool _fired;
        private State _last;
        private bool _faceLeft = true;
        public int Hp { get; private set; } = MaxHp;

        public float X = 720f;                 // where it stands in the arena (screen x, the arena doesn't scroll)
        public Vector2 Feet;                   // on screen, set by the arena every frame (plus the jump height)
        private float _jumpFrom, _jumpTo, _hop;
        public bool Dead => _state == State.Dying && _t > 2.2f;
        private static readonly int[] DieBottom = { 70, 70, 70, 70, 71, 73, 76, 83, 92, 93, 93, 94, 93, 93 };  // lowest pixel of each crumble frame (standing is 70)
        public bool Dying => _state == State.Dying;
        public bool Immune => (_state == State.Armor || _state == State.Glow) && _t > 0.3f && _t < RockTime + 0.5f;
        private const float RockTime = 3.4f;   // how long the rock rain lasts

        // Close enough and he swipes (unless he's busy with another move)
        private const float SwipeRange = 150f;
        private const float LingerTime = 1.2f;  // seconds up close before he bothers swiping
        private float _closeTime;
        private int _shields;                   // how many health thresholds he's shielded at so far
        private float _push;                    // slide from getting hit
        private float _wanderX = 600;           // spot he strolls to between moves
        private bool _strolling;
        private const float SwipeHalfW = 28 * Scale, SwipeH = 38 * Scale;  // cone: full width at the floor, 30% of it at the top  // the swing's reach box, in front of him

        // Fist projectiles (position, going left?)
        private readonly List<(Vector2 Pos, Vector2 Vel)> _fists = new();
        private const float FistSpeed = 340f;
        private Vector2 _aim;
        private float SwipeX => Feet.X + (_faceLeft ? -1 : 1) * 32 * Scale;
        private static float ConeHalf(float heightUp) => SwipeHalfW * MathHelper.Lerp(1f, 0.3f, MathHelper.Clamp(heightUp / SwipeH, 0, 1));

        // Laser storm (instead of rocks in some shield phases), beams straight down at random spots, they don't chase you
        private bool _storm;
        private readonly List<(float X, float Age)> _beams = new();
        private const float BeamOn = 0.3f;
        private Vector2 Hand => Drawn + new Vector2((_faceLeft ? -42 : 42) * Scale, -33 * Scale);  // tip of the stretched arm, pixel (92,37) of the shoot frame

        // Eye laser, comes in at an angle out of his one eye and sweeps across the floor
        private const float LaserTime = 1.1f, Fx_Fps = 15f;
        private bool LaserOn => _state == State.Laser && _t > LaserCharge && _t < LaserCharge + LaserTime;
        private bool _laserFromRight;
        private float _laserAngle;
        private Vector2 Eye => Feet + new Vector2((_faceLeft ? -1.5f : 1.5f) * Scale, -37 * Scale - _hop);  // the cyan crystal, pixel (51,33) of the frame

        // Falling cave rocks (pos, speed, tint, warning time before it drops, spin)
        private struct Rock { public Vector2 Pos; public float Speed, Warn, Spin; public Color Color; }
        private readonly List<Rock> _rocks = new();
        private float _rockTimer;
        private const float RockSize = 64f;
        private float _floorY;
        public Func<float, float> FloorAt;      // ground height at a screen x (the arena has hills)
        private float Floor(float x) => FloorAt?.Invoke(x) ?? _floorY;

        public void Load(ContentManager content)
        {
            _sheet = content.Load<Texture2D>("Images/Boss/golem_dark");  // black stone, glowing veins
            _rageSheet = content.Load<Texture2D>("Images/Boss/golem_rage_dark");
            _aura = content.Load<Texture2D>("Images/Boss/golem_aura");
            _rageAura = content.Load<Texture2D>("Images/Boss/golem_rage_aura");
            _fist = content.Load<Texture2D>("Images/Boss/golem_fist_dark");
            _shard = content.Load<Texture2D>("Images/Particles/shard");
        }

        private Vector2 Drawn => Feet - new Vector2(0, _hop);
        public BoundingCircle Body => new(Drawn - new Vector2(0, 23 * Scale), 22 * Scale);
        public float Front => Feet.X - 24 * Scale;

        public void Wake() { if (_state == State.Waiting) Go(State.Idle); }

        private void Go(State s)
        {
            _last = _state; _state = s; _t = 0; _fired = false; _back = 0;
            _quick = Enraged || Settings.Rocky;  // Rocky: raging speed from the start
            if (s == State.Pound) _slams = Enraged ? RandomHelper.Next(2, 3) : 1;  // raging he slams 2 or 3 times
            if (s == State.Idle) _wanderX = RandomHelper.NextFloat(140, 760);  // somewhere new to stroll to
            if (s == State.Windup) Sfx.Play("golem_grind", 0.5f);   // stone scraping as the arm goes back
            if (s == State.Walls) Sfx.Play("golem_rise", 0.6f);
            if (s == State.Dying) { _push = 0; Sfx.Play("golem_crumble", 0.85f, 0f); }  // crumbles right where he stands
        }

        private static bool Hits(BoundingRectangle r, Vector2 p, float pad) =>
            p.X > r.X - pad && p.X < r.X + r.Width + pad && p.Y > r.Y - pad && p.Y < r.Y + r.Height + pad;

        public void Update(float dt, Runner runner, Action<string> hurt, Action<Vector2> fistBroken, Action shoot, Action laserSound)
        {
            _t += dt;
            _hitFlash -= dt; _bonk -= dt;
            if (Hp < _shownHp && Fx != null)  // took damage (any source), big hit flash with sparks popping around it
            {
                Fx.Play(SpriteFx.Kind.Critical, Body.Center, 2.2f);
                for (int k = 0; k < 3; k++)
                    Fx.Play(k == 0 ? SpriteFx.Kind.SparkMedium : SpriteFx.Kind.SparkSmall, Body.Center + new Vector2(RandomHelper.NextFloat(-1, 1), RandomHelper.NextFloat(-1, 1)) * Body.Radius * 0.6f, 2f, null, false, RandomHelper.NextFloat(0.8f, 1.2f));
            }
            _shownHp = Hp;

            // Broken fists heading home, a hit when they land (never the last one, like the mirror)
            for (int i = _returning.Count - 1; i >= 0; i--)
            {
                var home = Body.Center - _returning[i];
                if (home.Length() < Body.Radius || Dying)
                {
                    _returning.RemoveAt(i);
                    if (Dying) continue;
                    if (Untouchable) { _bonk = 0.25f; Sfx.Play("shield_bonk"); }
                    else if (Hp > 1) { Hp--; _hitFlash = 0.12f; Sfx.Play("golem_hit", 0.6f); }
                    continue;
                }
                _returning[i] += Vector2.Normalize(home) * 650 * dt;
            }
            if (Enraged)
            {
                if (_rageT == 0)  // he snaps: everything out is gone, big stomp, a roar and his bar fills back up
                {
                    Go(State.Roar); _fists.Clear(); _rocks.Clear(); _waves.Clear(); _beams.Clear(); _walls.Clear(); _tornados.Clear(); _spikeSpots.Clear();
                    _shields = Math.Max(_shields, 2);  // skip a first phase shield he never got to
                    Landed?.Invoke(); Sfx.Play("slam", 0.9f, -0.5f); Sfx.Play("boss_rage", 0.85f, 0f); Rumble.Slam();
                }
                _rageT += dt;
            }
            _floorY = Feet.Y;
            float rage = 1 - Hp / (float)MaxHp;
            var me = runner.Bounds;
            float playerX = me.X + me.Width / 2, gap = playerX - Feet.X;
            bool close = MathF.Abs(gap) < SwipeRange;
            _closeTime = close ? _closeTime + dt : 0;  // how long you've been hanging around in his face
            bool lingering = _closeTime > LingerTime;

            if (_state != State.Dying && _state != State.Swipe) _faceLeft = gap < 0;  // always squared up to you (the swing itself commits)
            if ((_state == State.Walk || _state == State.Idle && _strolling) && (int)(_t / 0.45f) != (int)((_t - dt) / 0.45f)) Sfx.Play("golem_step", 0.3f, 0.15f);  // two stomps per walk cycle
            switch (_state)
            {
                case State.Idle:
                    // Wanders around while he thinks, keeps him on the move
                    _strolling = MathF.Abs(_wanderX - X) > 12;
                    if (_strolling) X += MathF.Sign(_wanderX - X) * MathHelper.Lerp(110, 170, rage) * dt;
                    _faceLeft = gap < 0;
                    if (lingering && _t > 0.25f) { Go(State.Windup); _closeTime = 0; break; }  // stuck around too long, swipe
                    if (_t > MathHelper.Lerp(1.1f, 0.45f, rage) * (Enraged ? 0.75f : 1f))  // even less thinking time when raging
                    {
                        // Shield only when his health drops past 75%, 50% and 25% (once each), otherwise a normal move
                        bool shieldDue = _shields < ShieldHp.Length && Hp <= ShieldHp[_shields];
                        State next = shieldDue ? State.Armor : MathF.Abs(gap) > 220 && RandomHelper.Next(0, 12) == 0 ? State.Walk : PickMove();  // a stroll over now and then, outside the bag
                        if (shieldDue) _shields++;
                        Go(next);
                        if (next == State.Armor || next == State.Glow) _storm = RandomHelper.Next(0, 2) == 0;  // a third of the time it's lasers instead of rocks
                        if (next == State.Laser) { _laserFromRight = gap > 0; _faceLeft = !_laserFromRight; Sfx.Play("golem_charge", 0.5f); Fx?.Play(SpriteFx.Kind.Charge, Eye, 1.6f, null, false, 18 / Fx_Fps / LaserCharge, () => Eye); }  // blue charge gathers in his eye, one loop over the charge time  // always out toward the side you're on
                        if (next == State.Jump) { _jumpFrom = X; _jumpTo = MathHelper.Clamp(playerX, 120, 760); _faceLeft = gap < 0; }
                    }
                    break;

                case State.Walk:  // stomps over until he's in swiping range
                    _faceLeft = gap < 0;
                    X += MathF.Sign(gap) * MathHelper.Lerp(90, 160, rage) * dt;
                    if (close) Go(State.Idle);  // got there, back to picking a move
                    else if (_t > 3f) Go(State.Idle);
                    break;

                case State.Windup:  // arm goes back with a ! over his head, then the swipe
                    if (_t > WindupTime * MathHelper.Lerp(1f, 0.7f, rage)) Go(State.Swipe);
                    break;

                case State.Swipe:
                    if (!_fired && _t > 0.08f)
                    {
                        _fired = true;
                        // Lowest bit of him inside the cone's height is where it's widest, check there
                        float low = MathF.Min(me.Y + me.Height, Feet.Y);
                        if (me.Y + me.Height > Feet.Y - SwipeH && MathF.Abs(playerX - SwipeX) < ConeHalf(Feet.Y - low) + me.Width / 2) { hurt("hit"); Knock?.Invoke(_faceLeft ? -1 : 1); }  // and sends you flying
                        shoot();
                    }
                    if (_t > 0.45f) Go(State.Idle);
                    break;

                case State.Jump:  // squat, big arc to where you were standing, slam
                    float air = MathHelper.Clamp((_t - 0.2f) / 0.65f, 0, 1);
                    X = MathHelper.Lerp(_jumpFrom, _jumpTo, air);
                    _hop = MathF.Sin(air * MathF.PI) * 250;  // high enough to run under
                    if (!_fired && air >= 1)
                    {
                        _fired = true; _hop = 0;
                        Landed?.Invoke();
                        if (runner.IsOnGround && MathF.Abs(playerX - Feet.X) < 140) hurt("ground");  // right under him
                    }
                    if (_t > 1.15f) Go(State.Idle);
                    break;

                case State.Pound:  // raises up, slams both fists, shockwaves run out both ways (2-3 times when he's raging)
                    for (int k = 0; k < _slams; k++)
                        if (_t - dt < SlamAt(k) && _t >= SlamAt(k))
                        {
                            Landed?.Invoke();
                            Sfx.Play("slam", 0.7f);
                            _waves.Add((Feet.X - 40, -1)); _waves.Add((Feet.X + 40, 1));
                            IceAt(Feet.X - 40, -1); IceAt(Feet.X + 40, 1);
                        }
                    if (_t > SlamAt(_slams - 1) + 0.3f) Go(State.Idle);
                    break;

                case State.Walls:  // arm up, slam, he blinks out, then 2 (3 raging) walls slide in from the arena edges
                    int walls = Enraged ? 3 : 2;
                    if (_t - dt < WallSlam && _t >= WallSlam) { _wallFar = playerX < 427 ? -1 : 1; Sfx.Play("golem_teleport", 0.6f); Fx?.Play(SpriteFx.Kind.TeleportOut, Feet, TeleportScale, null, false, 1.3f, () => Feet); }  // slams and blinks out
                    for (int k = 0; k < walls; k++)
                    {
                        float at = WallSlam + WallDelay + k * WallGap;
                        if (_t - dt < at && _t >= at)
                        {
                            _walls.Add((WallSpot(k), WallDir(k), 0));
                            Sfx.Play("slam", 0.4f, 0.3f);
                        }
                    }
                    float spawned = WallSlam + WallDelay + (walls - 1) * WallGap;
                    if (_back == 0 && _t > spawned + 0.4f && (_walls.Count == 0 || _t > spawned + 4f))  // walls are gone, blinks back in on the far side from you
                    {
                        _back = _t;
                        X = playerX < 427 ? RandomHelper.NextFloat(560, 760) : RandomHelper.NextFloat(140, 300);
                        Fx?.Play(SpriteFx.Kind.TeleportIn, Feet, TeleportScale, null, false, 1.3f, () => Feet); Sfx.Play("golem_teleport", 0.45f);
                    }
                    if (_back > 0 && _t > _back + 0.6f) Go(State.Idle);
                    break;

                case State.Spikes:
                    if (_t - dt < SpikeSlam && _t >= SpikeSlam)
                    {
                        Landed?.Invoke();
                        Sfx.Play("slam", 0.7f);
                        int count = Enraged ? 5 : 3;  // one right under you, the rest spread out either side, a beat apart
                        for (int k = 0; k < count; k++)
                            _spikeSpots.Add((MathHelper.Clamp(playerX + (k + 1) / 2 * 140 * (k % 2 == 0 ? 1 : -1), 40, 814), -k * 0.1f));
                    }
                    if (_t > SpikeSlam + 0.4f) Go(State.Idle);
                    break;

                case State.Tornado:  // arm swings and a tornado spins off it toward you
                    if (!_fired && _t > TornadoThrow)
                    {
                        _fired = true;
                        float tx = Feet.X + (_faceLeft ? -80 : 80);
                        _tornados.Add((new Vector2(tx, Floor(tx)), (_faceLeft ? -1 : 1) * 120f, 0));
                        Sfx.Play("golem_grind", 0.5f, 0.4f);
                    }
                    if (_t > TornadoThrow + 0.45f) Go(State.Idle);
                    break;

                case State.Shoot:
                    if (!_fired && _t < ThrowAt - 0.25f) _aim = new Vector2(playerX, me.Y + me.Height * 0.6f);  // aim line follows you, then locks right before the throw
                    if (!_fired && _t > ThrowAt)
                    {
                        var aim = _aim - Hand;
                        var vel = Vector2.Normalize(aim) * FistSpeed * (1 + rage * 0.5f);
                        _fists.Add((Hand, vel)); _fired = true; shoot();
                        if (Enraged) foreach (float spread in new[] { -0.3f, 0.3f }) _fists.Add((Hand, Vector2.Transform(vel, Matrix.CreateRotationZ(spread))));  // raging, a fan of 3
                    }
                    if (_t > ThrowAt + 0.35f) Go(State.Idle);
                    break;

                case State.Laser:
                    // Starts steep near his feet on the firing side and sweeps out flatter toward the wall
                    float sweep = MathHelper.Clamp((_t - LaserCharge) / LaserTime, 0, 1);
                    float down = MathHelper.Lerp(MathHelper.ToRadians(60), MathHelper.ToRadians(10), sweep);
                    _laserAngle = _laserFromRight ? down : MathF.PI - down;
                    if (!_fired && _t > LaserCharge) { _fired = true; laserSound(); }
                    if (LaserOn)
                    {
                        var dir = new Vector2(MathF.Cos(_laserAngle), MathF.Sin(_laserAngle));
                        var to = new Vector2(playerX, me.Y + me.Height / 2) - Eye;
                        float along = Vector2.Dot(to, dir), off = MathF.Abs(to.X * dir.Y - to.Y * dir.X);
                        if (along > 0 && off < me.Width / 2 + 8)
                        {
                            if (!Mirror) hurt("laser");
                            else if ((_reflectTimer -= dt) <= 0) { _reflectTimer = 0.3f; Reflect(); }  // bounces back into him
                        }
                    }
                    if (_t > LaserCharge + LaserTime + 0.2f) Go(State.Idle);
                    break;

                case State.Roar:  // stomps in place a few times, then it's phase two
                    foreach (float s in RoarStomps)
                        if (_t - dt < s && _t >= s) { Landed?.Invoke(); Sfx.Play("slam", 0.7f, -0.3f); Rumble.Slam(); }
                    if (_t > RoarTime) Go(State.Idle);
                    break;

                case State.Armor:
                case State.Glow:
                    if (_storm)
                    {
                        if (_t > 0.4f && _t < RockTime && (_rockTimer -= dt) <= 0)
                        {
                            _beams.Add((RandomHelper.NextFloat(40, 814), 0));  // anywhere, not aimed at you
                            _rockTimer = MathHelper.Lerp(0.45f, 0.3f, rage);  // a bit more room between beams
                        }
                    }
                    else if (_t > 0.4f && _t < RockTime && (_rockTimer -= dt) <= 0)
                    {
                        // Every other one lands right where you're standing so you have to keep moving
                        float x = RandomHelper.Next(0, 2) == 0 ? playerX + RandomHelper.NextFloat(-30, 30) : RandomHelper.NextFloat(40, 814);  // a third aimed at you
                        _rocks.Add(new Rock { Pos = new Vector2(x, -RockSize), Warn = Quick(0.85f), Color = Bolders.RockColors[RandomHelper.Next(0, Bolders.RockColors.Length - 1)], Spin = RandomHelper.NextFloat(0, 6) });
                        _rockTimer = MathHelper.Lerp(0.6f, 0.38f, rage);
                    }
                    if (_t > RockTime + 0.8f) Go(State.Idle);
                    break;
            }
            if (_state != State.Jump) _hop = 0;

            // Running into him hurts and bumps you back off him
            _touchCd -= dt;
            _life += dt;
            _windCd -= dt;
            bool canTouch = _state != State.Waiting && _state != State.Dying && _state != State.Jump && !Untouchable && !Hidden;  // the jump has its own landing hit
            if (canTouch) _touchArm += dt;
            else { _touchArm = 0; _armDelay = _state == State.Jump ? 1.5f : 0.6f; }  // a breather to get off him after he lands
            if (_touchArm >= _armDelay && _touchCd <= 0 && Body.CollidesWith(me))
            {
                _touchCd = 0.5f;
                hurt("hit");
                Knock?.Invoke(playerX < Body.Center.X ? -1 : 1);
            }

            for (int i = _walls.Count - 1; i >= 0; i--)
            {
                var (wx, dir, age) = _walls[i];
                age += dt;
                if (age > WallRise) wx += dir * (Enraged ? 270 : 220) * dt;
                _walls[i] = (wx, dir, age);
                if (age > WallRise && WallBox(wx, age).CollidesWith(me)) { hurt("hit"); Knock?.Invoke(dir); fistBroken(new Vector2(wx, Floor(wx) - 60)); _walls.RemoveAt(i); continue; }  // only hurts once it's all the way up
                if (wx < -60 || wx > 914) _walls.RemoveAt(i);
            }
            X = MathHelper.Clamp(X + _push * dt, 90, 770);
            _push *= MathF.Pow(0.03f, dt);

            for (int i = _fists.Count - 1; i >= 0; i--)
            {
                var (p, v) = _fists[i];
                p += v * dt;
                _fists[i] = (p, v);
                if (p.Y > Floor(p.X) - 20) { fistBroken(new Vector2(p.X, Floor(p.X) - 20)); _fists.RemoveAt(i); continue; }  // smashes on the floor
                if (FistBox(p).CollidesWith(me)) { hurt("hit"); _fists.RemoveAt(i); continue; }
                if (p.X < -80 || p.X > 934) _fists.RemoveAt(i);
            }

            for (int i = _spikeSpots.Count - 1; i >= 0; i--)
            {
                var (sx, age) = _spikeSpots[i];
                age += dt;
                _spikeSpots[i] = (sx, age);
                if (age - dt < SpikeWarn && age >= SpikeWarn) { Fx?.Play(SpriteFx.Kind.Spike, new Vector2(sx, Floor(sx) + 4), SpikeScale, null, false, SpikeSpeed); Sfx.Play("slam", 0.35f, 0.4f); }
                if (SpikeUp(age) && SpikeBox(sx).CollidesWith(me)) hurt("hit");
                if (age > SpikeWarn + 0.7f) _spikeSpots.RemoveAt(i);
            }

            for (int i = _tornados.Count - 1; i >= 0; i--)  // steers after you (overshoots and swings back), gone after a few seconds
            {
                var (p, vx, age) = _tornados[i];
                age += dt;
                float top = MathHelper.Lerp(170, 240, rage);
                vx = MathHelper.Clamp(vx + MathF.Sign(playerX - p.X) * 260 * dt, -top, top);
                p.X += vx * dt; p.Y = Floor(p.X);
                _tornados[i] = (p, vx, age);
                if (_windCd <= 0 && TornadoBox(p).CollidesWith(me)) { _windCd = 0.8f; Knock?.Invoke(vx < 0 ? -1 : 1); Blown?.Invoke(); }  // just blows you around
                if (age > TornadoLife) _tornados.RemoveAt(i);
            }

            for (int i = _waves.Count - 1; i >= 0; i--)
            {
                var (x, dir) = _waves[i];
                float was = x;
                x += dir * WaveSpeed * dt;
                int from = (int)MathF.Floor(was / IceStep), to = (int)MathF.Floor(x / IceStep);
                if (from != to) IceAt(MathF.Max(from, to) * IceStep, dir);  // ice runs along behind the wave
                _waves[i] = (x, dir);
                if (runner.IsOnGround && MathF.Abs(x - playerX) < 22) { hurt("ground"); _waves.RemoveAt(i); continue; }
                if (x < -40 || x > 900) _waves.RemoveAt(i);
            }

            for (int i = _beams.Count - 1; i >= 0; i--)
            {
                var (bx, age) = _beams[i];
                age += dt;
                if (age - dt < BeamWarn && age >= BeamWarn) Sfx.Play("beam", 0.35f, 0.2f);  // zap when it turns on
                _beams[i] = (bx, age);
                if (age > BeamWarn && age < BeamWarn + BeamOn && MathF.Abs(playerX - bx) < 8 + me.Width / 2)
                {
                    if (!Mirror) hurt("laser");
                    else if ((_reflectTimer -= dt) <= 0) { _reflectTimer = 0.3f; Reflect(); }
                }
                if (age > BeamWarn + BeamOn) _beams.RemoveAt(i);
            }
            for (int i = _chunks.Count - 1; i >= 0; i--)
            {
                var c = _chunks[i];
                c.Age += dt; c.Pos.Y -= 30 * dt; c.Spin += dt;
                if (c.Age > ChunkLife) _chunks.RemoveAt(i); else _chunks[i] = c;
            }
            _field.Update(dt, Immune, Body.Center, Body.Radius + 22);

            for (int i = _rocks.Count - 1; i >= 0; i--)
            {
                var r = _rocks[i];
                if ((r.Warn -= dt) <= 0) { r.Speed += 1400 * dt; r.Pos.Y += r.Speed * dt; r.Spin += 4 * dt; }
                if (Hits(me, r.Pos, RockSize * 0.15f)) { hurt("rock"); fistBroken(r.Pos); _rocks.RemoveAt(i); continue; }
                if (r.Pos.Y > Floor(r.Pos.X) - RockSize * 0.3f) { fistBroken(new Vector2(r.Pos.X, Floor(r.Pos.X) - 10)); _rocks.RemoveAt(i); continue; }
                _rocks[i] = r;
            }
        }

        /// <summary>
        /// Breaks walls and pops tornados the swing touches. Call it every frame the swing is out so stuff sliding in still breaks
        /// </summary>
        public void Sweep(Vector2 point, float reach, Action<Vector2> fistBroken, Func<Vector2, float, bool> inSwing = null)
        {
            bool In(BoundingRectangle box, float pad)  // closest bit of the box to the swing
            {
                var near = new Vector2(MathHelper.Clamp(point.X, box.Left, box.Right), MathHelper.Clamp(point.Y, box.Top, box.Bottom));
                return inSwing?.Invoke(near, pad) ?? Vector2.Distance(near, point) < reach + pad;
            }
            for (int i = _walls.Count - 1; i >= 0; i--)
            {
                var box = WallBox(_walls[i].X, _walls[i].Age);
                if (box.Height > 0 && In(box, 20)) { fistBroken(new Vector2(_walls[i].X, box.Top + box.Height / 2)); _walls.RemoveAt(i); }
            }
            for (int i = _tornados.Count - 1; i >= 0; i--)
                if (In(TornadoBox(_tornados[i].Pos), 20)) { Popped?.Invoke(_tornados[i].Pos - new Vector2(0, 50)); _tornados.RemoveAt(i); }
        }

        private static BoundingRectangle FistBox(Vector2 p) => new(p.X - 30, p.Y - 15, 60, 30);  // a bit smaller than the fist art so near misses don't count
        private BoundingRectangle WallBox(float x, float age)
        {
            float h = WallH * MathHelper.Clamp(age / WallRise, 0, 1);
            return new(x - WallHalf, Floor(x) - h, WallHalf * 2, h);
        }

        /// <summary>
        /// A smash from point with this reach, breaks fists and rocks in the way and hurts the golem. Returns 1 hit, 0 shielded, -1 missed
        /// </summary>
        public int Smash(Vector2 point, float reach, int damage, Action<Vector2> fistBroken, Func<Vector2, float, bool> inSwing = null)
        {
            bool In(Vector2 p, float pad) => inSwing?.Invoke(p, pad) ?? Vector2.Distance(p, point) < reach + pad;  // the swing's shape, or a plain circle
            for (int i = _fists.Count - 1; i >= 0; i--)
                if (In(_fists[i].Pos, 30)) { fistBroken(_fists[i].Pos); if (FistsReturn) _returning.Add(_fists[i].Pos); _fists.RemoveAt(i); }
            for (int i = _rocks.Count - 1; i >= 0; i--)
                if (_rocks[i].Warn <= 0 && In(_rocks[i].Pos, RockSize / 2)) { fistBroken(_rocks[i].Pos); _rocks.RemoveAt(i); }
            Sweep(point, reach, fistBroken, inSwing);
            if (_state == State.Waiting || Dying || Hidden || !In(Body.Center, Body.Radius)) return -1;
            if (Untouchable) { _bonk = 0.25f; Sfx.Play("shield_bonk"); return 0; }
            Hp = Math.Max(Hp > RageHp ? RageHp : 0, Hp - damage);  // the first bar can't spill into the second
            if (_state != State.Jump) _push = MathF.Sign(Body.Center.X - point.X + 0.01f) * 260 * damage;  // shoved away from the hit
            _hitFlash = 0.12f;
            Sfx.Play(Hp == 0 ? "golem_die" : "golem_hit", Hp == 0 ? 0.9f : 0.6f);
            if (Hp == 0) { Go(State.Dying); _fists.Clear(); _rocks.Clear(); _waves.Clear(); _beams.Clear(); _walls.Clear(); _tornados.Clear(); _spikeSpots.Clear(); }
            return 1;
        }

        public void Draw(SpriteBatch spriteBatch, float alpha)
        {
            int row, frame;
            switch (_state)
            {
                case State.Walk: row = RowWalk; frame = (int)(_t / 0.09f) % 10; break;
                case State.Windup: row = RowPunch; frame = Math.Min(3, (int)(_t / (WindupTime / 4))); break;
                case State.Swipe: row = RowPunch; frame = Math.Min(6, 4 + (int)(_t / 0.07f)); break;
                case State.Shoot: row = RowShoot; frame = _t < ThrowAt ? Math.Min(2, (int)(_t / 0.08f)) : Math.Min(8, 3 + (int)((_t - ThrowAt) / 0.05f)); break;  // holds the wind-up, then the arm shoots out
                case State.Laser: row = RowLaser; frame = Math.Min(6, (int)(_t / 0.1f)); break;
                case State.Pound: { int k = 0; while (k < _slams - 1 && _t > SlamAt(k) + 0.25f) k++; bool slamming = MathF.Abs(_t - SlamAt(k)) < 0.25f; float raise = k == 0 ? _t : _t - SlamAt(k - 1) - 0.25f; row = RowPunch; frame = slamming ? 6 : Math.Min(3, (int)(raise / 0.1f)); break; }  // arm up, slam, arm up again
                case State.Spikes: row = RowPunch; frame = _t < SpikeSlam ? Math.Min(3, (int)(_t / 0.12f)) : _t < SpikeSlam + 0.25f ? 6 : 3; break;  // arm up, slam
                case State.Tornado: row = RowPunch; frame = _t < TornadoThrow ? Math.Min(3, (int)(_t / 0.15f)) : Math.Min(6, 4 + (int)((_t - TornadoThrow) / 0.07f)); break;
                case State.Walls: row = RowPunch; frame = _t < WallSlam ? Math.Min(3, (int)(_t / 0.12f)) : _t < WallSlam + 0.25f ? 6 : 3; break;  // arm up, slam, arm stays up while they come out
                case State.Jump: row = RowArmor; frame = _t < 0.2f || _t > 0.85f ? 2 : 4; break;  // tucks a bit in the air
                case State.Armor:
                    row = RowArmor;
                    frame = Math.Clamp(_t < 0.4f ? (int)(_t / 0.05f) : _t < RockTime + 0.4f ? 7 : 7 - (int)((_t - RockTime - 0.4f) / 0.05f), 0, 7); break;
                case State.Glow:
                    row = RowGlow;
                    frame = _t < 0.4f ? (int)(_t / 0.1f) : _t < RockTime + 0.4f ? 3 + (int)(_t / 0.12f) % 3 : Math.Min(7, 6 + (int)((_t - RockTime - 0.4f) / 0.15f)); break;
                case State.Roar:  // veins flare up and flicker hot the whole roar
                    row = RowGlow;
                    frame = _t < 0.4f ? (int)(_t / 0.1f) : _t < RoarTime - 0.3f ? 3 + (int)(_t / 0.07f) % 3 : Math.Min(7, 6 + (int)((_t - RoarTime + 0.3f) / 0.15f)); break;
                case State.Dying:
                    int d = Math.Min(13, (int)(_t / 0.1f));
                    row = RowDie + d / 10; frame = d % 10; break;
                default: if (_state == State.Idle && _strolling) { row = RowWalk; frame = (int)(_t / 0.09f) % 10; } else { float pulse = _life % (Enraged ? 2.2f : 3.5f); if (pulse < 0.88f) { row = RowGlow; frame = Math.Min(7, (int)(pulse / 0.11f)); } else { row = RowIdle; frame = (int)(_t / 0.15f) % 4; } } break;  // veins pulse every few seconds
            }
            float hot = MathHelper.Clamp((_touchArm - _armDelay + 0.4f) / 0.4f, 0, 1);  // goes red as touching him starts to hurt
            var color = _hitFlash > 0 ? new Color(255, 160, 160) : Immune ? VeinLight : Color.Lerp(Color.White, new Color(255, 130, 120), hot * (0.75f + 0.25f * MathF.Sin(_t * 7)));
            float rageIn = MathHelper.Clamp(_rageT / 1.2f, 0, 1);  // purple creeps in over the roar
            if (rageIn > 0 && Glow != null)  // purple haze pulsing behind him
                spriteBatch.Draw(Glow, Body.Center, null, new Color(150, 80, 255) * (0.3f + 0.12f * MathF.Sin(_rageT * 6)) * rageIn * alpha * Seen, 0f, new Vector2(Glow.Width / 2f, Glow.Height / 2f), Body.Radius * 3.2f / Glow.Width, SpriteEffects.None, 0f);
            var source = new Rectangle(frame * Cell, row * Cell, Cell, Cell);
            var flip = _faceLeft ? SpriteEffects.FlipHorizontally : SpriteEffects.None;
            var at = Drawn - new Vector2(0, _state == State.Dying ? (DieBottom[Math.Min(13, (int)(_t / 0.1f))] - 70) * Scale : 0);  // feet stay on the floor while he falls apart
            if (_state == State.Roar && _t < RoarTime - 0.3f) at.X += MathF.Sin(_t * 70) * 3;  // shaking with rage
            // Aura: soft outline + glow, brighter when his veins light up or he's shielded, fades as he crumbles
            float lit = Untouchable ? 1 : row == RowGlow ? GlowFrame[Math.Min(7, frame)] : 0;
            float weak = 1 - BarFill, sputter = 1 - weak * 0.5f * (0.5f + 0.5f * MathF.Sin(_life * (6 + 14 * weak)));  // power sputters as he loses health
            float aura = MathHelper.Lerp(0.55f, 0.85f, lit) * sputter * alpha * Seen * (_state == State.Dying ? MathHelper.Clamp(1 - _t / 1.2f, 0, 1) : 1);
            spriteBatch.Draw(_aura, at, source, Vein * aura * (1 - rageIn), 0f, new Vector2(50, 70), Scale, flip, 0f);
            if (rageIn > 0) spriteBatch.Draw(_rageAura, at, source, RageVein * aura * rageIn, 0f, new Vector2(50, 70), Scale, flip, 0f);
            spriteBatch.Draw(_sheet, at, source, color * alpha * Seen * (1 - rageIn), 0f, new Vector2(50, 70), Scale, flip, 0f);
            if (rageIn > 0) spriteBatch.Draw(_rageSheet, at, source, color * alpha * Seen * rageIn, 0f, new Vector2(50, 70), Scale, flip, 0f);
            if (Telegraphing)  // the whole stone glows in his vein color while he winds up
            {
                float charge = (0.25f + 0.15f * MathF.Sin(_t * 20)) * alpha * Seen;
                spriteBatch.Draw(rageIn > 0.5f ? _rageAura : _aura, at, source, (rageIn > 0.5f ? RageVein : Vein) * charge, 0f, new Vector2(50, 70), Scale, flip, 0f);
            }
            foreach (var (p, _, age) in _tornados)
                Fx?.DrawLoop(spriteBatch, SpriteFx.Kind.Tornado, p, TornadoScale, Color.White * alpha * MathHelper.Clamp((TornadoLife - age) * 3, 0, 1), age);  // cross fades to the purple sheet

            // Shielded: a pulsing field so it's obvious hits won't land (brighter for a blink when something bonks it)
            _field.Draw(spriteBatch, Glow, Pixel, Immune, Body.Center, Body.Radius + 22, _bonk > 0, alpha);

            if (ShowHitboxes)  // F3 in the arena: body (yellow), swipe reach (red), fists (orange), laser line (cyan), falling rocks (white)
            {
                void Box(Rectangle r, Color c) { spriteBatch.Draw(Pixel, new Rectangle(r.X, r.Y, r.Width, 2), c); spriteBatch.Draw(Pixel, new Rectangle(r.X, r.Bottom - 2, r.Width, 2), c); spriteBatch.Draw(Pixel, new Rectangle(r.X, r.Y, 2, r.Height), c); spriteBatch.Draw(Pixel, new Rectangle(r.Right - 2, r.Y, 2, r.Height), c); }
                var b = Body;
                for (float a = 0; a < MathHelper.TwoPi; a += 0.05f)
                    spriteBatch.Draw(Pixel, new Rectangle((int)(b.Center.X + MathF.Cos(a) * b.Radius), (int)(b.Center.Y + MathF.Sin(a) * b.Radius), 2, 2), Color.Yellow);
                float reachX = Feet.X + (_faceLeft ? -1 : 1) * 32 * Scale;
                var cone = Color.Red * (_state == State.Windup || _state == State.Swipe ? 1f : 0.35f);
                for (int h = 0; h < SwipeH; h += 2)  // cone outline
                {
                    float w = ConeHalf(h);
                    spriteBatch.Draw(Pixel, new Rectangle((int)(SwipeX - w), (int)(Feet.Y - h), 2, 2), cone);
                    spriteBatch.Draw(Pixel, new Rectangle((int)(SwipeX + w), (int)(Feet.Y - h), 2, 2), cone);
                }
                spriteBatch.Draw(Pixel, new Rectangle((int)(SwipeX - ConeHalf(SwipeH)), (int)(Feet.Y - SwipeH), (int)(ConeHalf(SwipeH) * 2), 2), cone);
                foreach (var (bx, age) in _beams) if (age > BeamWarn) Box(new Rectangle((int)bx - 12, 0, 24, (int)Floor(bx)), Color.Cyan);
                foreach (var (p, _) in _fists) { var f = FistBox(p); Box(new Rectangle((int)f.X, (int)f.Y, (int)f.Width, (int)f.Height), Color.Orange); }
                foreach (var r in _rocks) if (r.Warn <= 0) Box(new Rectangle((int)(r.Pos.X - RockSize * 0.15f), (int)(r.Pos.Y - RockSize * 0.15f), (int)(RockSize * 0.3f), (int)(RockSize * 0.3f)), Color.White);
                foreach (var (x, _) in _waves) Box(new Rectangle((int)x - 22, (int)Floor(x) - 24, 44, 24), Color.Orange);
                foreach (var (x, _, age) in _walls) { var w = WallBox(x, age); Box(new Rectangle((int)w.X, (int)w.Y, (int)w.Width, (int)w.Height), Color.Orange); }
                foreach (var (x, age) in _spikeSpots) if (SpikeUp(age)) { var s = SpikeBox(x); Box(new Rectangle((int)s.X, (int)s.Y, (int)s.Width, (int)s.Height), Color.Orange); }
                foreach (var (p, _, _) in _tornados) { var t = TornadoBox(p); Box(new Rectangle((int)t.X, (int)t.Y, (int)t.Width, (int)t.Height), Color.Orange); }
                if (LaserOn)
                    for (int k = 0; k < 120; k++)
                        spriteBatch.Draw(Pixel, new Rectangle((int)(Eye.X + MathF.Cos(_laserAngle) * k * 8), (int)(Eye.Y + MathF.Sin(_laserAngle) * k * 8), 3, 3), Color.Cyan);
            }

            if (_state == State.Windup)  // where the swing will land, a red patch that fills in as he winds up
            {
                float fill = MathHelper.Clamp(_t / (WindupTime * 0.7f), 0, 1);
                for (int h = 0; h < SwipeH; h += 4)  // the cone in thin strips
                {
                    float w = ConeHalf(h);
                    spriteBatch.Draw(Pixel, new Rectangle((int)(SwipeX - w), (int)(Feet.Y - h - 4), (int)(w * 2), 4), Color.Red * 0.12f * alpha);
                }
                spriteBatch.Draw(Pixel, new Rectangle((int)(SwipeX - SwipeHalfW), (int)Feet.Y - 6, (int)(SwipeHalfW * 2 * fill), 6), Color.Red * 0.6f * alpha);  // floor bar fills up, swing at full
            }
            foreach (var (bx, age) in _beams)
            {
                if (age < BeamWarn)  // thin blinking line where it's about to hit
                {
                    if ((int)(age * 14) % 2 == 0) spriteBatch.Draw(Pixel, new Rectangle((int)bx - 1, 0, 3, (int)Floor(bx)), VeinLight * 0.45f * alpha);
                    continue;
                }
                float on = (age - BeamWarn) / BeamOn, w = 24 * MathF.Sin(on * MathF.PI) + 4;  // swells then thins out
                spriteBatch.Draw(Pixel, new Rectangle((int)(bx - w / 2), 0, (int)w, (int)Floor(bx)), Vein * 0.85f * alpha);  // all the way down to the floor
                spriteBatch.Draw(Pixel, new Rectangle((int)(bx - w / 6), 0, (int)(w / 3) + 1, (int)Floor(bx)), Color.White * alpha);
            }
            // Jump: red patch where he'll come down (same reach as the landing hurt), fills in as he drops
            if (_state == State.Jump && !_fired && !Settings.Rocky)
            {
                float fill = MathHelper.Clamp(_t / 0.85f, 0, 1);
                for (float x = _jumpTo - 140; x < _jumpTo + 140; x += 4)
                    spriteBatch.Draw(Pixel, new Rectangle((int)x, (int)Floor(x) - 6, 4, 6), Color.Red * (0.25f + 0.45f * fill) * alpha);
                if ((int)(_t * 10) % 2 == 0 && Font != null)
                    spriteBatch.DrawString(Font, "!", new Vector2(_jumpTo - 10, Floor(_jumpTo) - 90), Color.Red * alpha, 0f, Vector2.Zero, 1.4f, SpriteEffects.None, 0f);
            }
            // Pound: ! over his head and the whole floor lights up red before each slam (the shockwaves cover it all)
            if (_state == State.Pound && !Settings.Rocky)
            {
                int n = 0; while (n < _slams - 1 && _t > SlamAt(n)) n++;
                float until = SlamAt(n) - _t, lead = Quick(0.55f);
                if (until > 0 && until < lead)
                {
                    if ((int)(_t * 10) % 2 == 0 && Font != null)
                        spriteBatch.DrawString(Font, "!", Drawn + new Vector2(-12, -62 * Scale), Color.Red * alpha, 0f, Vector2.Zero, 1.6f, SpriteEffects.None, 0f);
                    for (float x = 0; x < 854; x += 4)
                        spriteBatch.Draw(Pixel, new Rectangle((int)x, (int)Floor(x) - 5, 4, 5), Color.Red * (lead - until) * alpha);
                }
            }
            if (_state == State.Shoot && !_fired && !Settings.Rocky)
            {
                var dir = _aim - Hand; float len = dir.Length(); dir /= MathF.Max(1, len);
                for (float d = 30; d < len; d += 18)
                    spriteBatch.Draw(Pixel, new Rectangle((int)(Hand.X + dir.X * d) - 2, (int)(Hand.Y + dir.Y * d) - 2, 4, 4), Color.Red * 0.6f * MathF.Min(1, _t / ThrowAt) * alpha);
                Warn(_aim.X, 36, MathF.Min(1, _t / ThrowAt), _t);  // same red bar + ! as his other attacks, where it's headed
            }

            // ! warning over his head before a swipe or the wall slam, same blinking red as the wall warning
            if (Telegraphing && !Settings.Rocky && _state != State.Laser && _state != State.Pound && (int)(_t * 10) % 2 == 0 && Font != null)
                spriteBatch.DrawString(Font, "!", Drawn + new Vector2(-12, -62 * Scale), Color.Red * alpha, 0f, Vector2.Zero, 1.6f, SpriteEffects.None, 0f);

            // Laser: light gathers in his eye, then a straight beam shoots out of it and scorches the floor where it lands
            if (_state == State.Laser && _t < LaserCharge + LaserTime && Glow != null)
            {
                var glowMid = new Vector2(Glow.Width / 2f, Glow.Height / 2f);
                if (_t < LaserCharge)
                {
                    float c = _t / LaserCharge, flicker = 1 + 0.15f * MathF.Sin(_t * 50);
                    spriteBatch.Draw(Glow, Eye, null, new Color(80, 190, 255, 0) * 0.9f * alpha, 0f, glowMid, (1 + 4 * c) * flicker, SpriteEffects.None, 0f);
                    spriteBatch.Draw(Glow, Eye, null, new Color(255, 255, 255, 0) * alpha, 0f, glowMid, (0.4f + 1.6f * c) * flicker, SpriteEffects.None, 0f);
                }
                else
                {
                    var dir = new Vector2(MathF.Cos(_laserAngle), MathF.Sin(_laserAngle));
                    float len = 0;
                    while (len < 1400) { var p = Eye + dir * len; if (p.Y > Floor(p.X) - 6 || p.X < -30 || p.X > 884) break; len += 4; }
                    float on = (_t - LaserCharge) / LaserTime;
                    float w = MathHelper.Clamp(MathF.Min(on / 0.08f, (1 - on) / 0.12f), 0, 1) * (1 + 0.12f * MathF.Sin(_t * 45));  // snaps on, wobbles, thins out at the end
                    var end = Eye + dir * len;
                    foreach (var (thick, shade) in new[] { (26f, new Color(40, 140, 255, 0) * 0.35f), (14f, new Color(90, 200, 255, 0) * 0.8f), (5f, Color.White) })
                        spriteBatch.Draw(Pixel, Eye, null, shade * alpha, _laserAngle, new Vector2(0, 0.5f), new Vector2(len, thick * w), SpriteEffects.None, 0f);
                    spriteBatch.Draw(Glow, Eye, null, new Color(120, 220, 255, 0) * alpha, 0f, glowMid, 3.2f * w, SpriteEffects.None, 0f);  // eye flare
                    spriteBatch.Draw(Glow, end, null, new Color(120, 220, 255, 0) * alpha, 0f, glowMid, 4f * w, SpriteEffects.None, 0f);   // hot spot on the floor
                    for (int k = 0; k < 5; k++)  // sparks kicking off where it hits
                    {
                        var s = end + new Vector2(RandomHelper.NextFloat(-18, 18), RandomHelper.NextFloat(-22, 2));
                        spriteBatch.Draw(Pixel, new Rectangle((int)s.X, (int)s.Y, 3, 3), Color.Lerp(Color.White, Vein, RandomHelper.NextFloat(0, 1)) * alpha);
                    }
                }
            }
            // Summoned walls, the top of the cave wall rising out of the floor
            foreach (var (x, _, age) in _walls)
            {
                if (WallTexture == null) break;
                var box = WallBox(x, age);
                const float S = 1f;  // full size cave wall
                int srcH = Math.Min(WallTexture.Height, (int)(box.Height / S));
                spriteBatch.Draw(WallTexture, new Vector2(box.X - 1, box.Y), new Rectangle(0, 0, WallTexture.Width, srcH), new Color(190, 185, 180) * alpha, 0f, Vector2.Zero, new Vector2((WallHalf * 2 + 2) / WallTexture.Width, S), SpriteEffects.None, 0f);
            }
            // Spike spots, walls about to come up, tornado path: the same red floor bar + blinking ! as his other attacks
            void Warn(float x, float half, float fill, float blink)
            {
                if (Settings.Rocky) return;
                for (float wx = x - half; wx < x + half; wx += 4)
                    spriteBatch.Draw(Pixel, new Rectangle((int)wx, (int)Floor(wx) - 6, 4, 6), Color.Red * (0.25f + 0.45f * fill) * alpha);
                if ((int)(blink * 10) % 2 == 0 && Font != null)
                    spriteBatch.DrawString(Font, "!", new Vector2(x - 10, Floor(x) - 90), Color.Red * alpha, 0f, Vector2.Zero, 1.4f, SpriteEffects.None, 0f);
            }
            foreach (var (x, age) in _spikeSpots)
                if (age > 0 && age < SpikeWarn) Warn(x, 26, age / SpikeWarn, age);
            if (_state == State.Walls)
                for (int k = 0; k < (Enraged ? 3 : 2); k++)
                {
                    float until = WallSlam + WallDelay + k * WallGap - _t;
                    if (until > 0 && until < WallWarn) Warn(WallSpot(k), WallHalf, 1 - until / WallWarn, _t);
                }
            if (_state == State.Tornado && !_fired)
            {
                float tx = Feet.X + (_faceLeft ? -80 : 80);
                Warn(tx + (_faceLeft ? -60 : 60), 90, _t / TornadoThrow, _t);  // the way it'll come out
            }
            void Shadow(float x, float y, float size)  // dark oval on the floor, bigger and darker as it gets close
            {
                if (Glow == null) return;
                float k = 1 - MathHelper.Clamp((Floor(x) - y) / 420f, 0, 1), w = size * (0.5f + 0.6f * k);
                spriteBatch.Draw(Glow, new Vector2(x, Floor(x) - 2), null, Color.Black * (0.15f + 0.4f * k) * alpha, 0f, new Vector2(Glow.Width / 2f, Glow.Height / 2f), new Vector2(w / Glow.Width, w * 0.2f / Glow.Height), SpriteEffects.None, 0f);
            }
            foreach (var r in _rocks) if (r.Warn <= 0) Shadow(r.Pos.X, r.Pos.Y + RockSize / 2, RockSize * 1.2f);
            foreach (var (p, _) in _fists) Shadow(p.X, p.Y + 20, 70);
            foreach (var (p, v) in _fists)
                spriteBatch.Draw(_fist, p, null, Color.White * alpha, MathF.Atan2(v.Y, v.X), new Vector2(77, 37), 3f, SpriteEffects.None, 0f);
            foreach (var p in _returning)  // sent back, warm tint so you can tell they're yours
                spriteBatch.Draw(_fist, p, null, new Color(255, 215, 150) * alpha, MathF.Atan2(Body.Center.Y - p.Y, Body.Center.X - p.X), new Vector2(77, 37), 3f, SpriteEffects.None, 0f);

            // Rocks: the red floor bar + ! where it lands, then the cave rock comes down
            foreach (var r in _rocks)
            {
                Warn(r.Pos.X, 30, 1 - MathF.Max(r.Warn, 0) / 0.85f, r.Warn > 0 ? r.Warn : _t);
                if (r.Warn > 0) continue;
                spriteBatch.Draw(RockTexture, r.Pos, null, r.Color * alpha, r.Spin, new Vector2(RockTexture.Width / 2f, RockTexture.Height / 2f), RockSize / RockTexture.Width, SpriteEffects.None, 0f);
            }
        }
    }
}
