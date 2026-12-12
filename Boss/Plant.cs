using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Runner_Game
{
    /// <summary>
    /// Moss cave boss. Rooted on the right, head up high on its stem. Moves: a vine drops off the
    /// ceiling and grabs you (drags you toward its mouth), a low whip sweeps the floor,
    /// the hanging vines slam down, a bite if you're standing in front of it, and (2nd phase) seeds that sprout thorn bushes.
    /// After each one its head flops down, that's when it can be hit
    /// </summary>
    public class Plant : ShapeBoss
    {
        protected override int MaxHp => 30;
        protected override int PhaseHp => 13;       // first bar 17, second 13
        protected override float CalmPace => 1.15f;  // first phase moves quicker
        public override Color Color => new(110, 210, 90);
        private enum State { Pick, Grab, Whip, Bite, Tired, Rise, Seeds, Drop }
        private State _state = State.Pick;
        private const float RootX = 700, HighY = 210, LowY = 395;
        public const float Front = RootX - 60;  // front of its vine base, you can't walk past it (behind it nothing reached you)
        private static readonly Vector2 Up = new(RootX - 30, HighY), Rear = new(RootX + 10, 290), Down = new(RootX - 110, LowY);
        private static readonly float[] Hanging = { 120, 240, 360, 480 };  // vines hanging off the ceiling (arena decor)
        private int _last = -1;
        private float _whipLen;
        private int _combo = 1, _lashes;   // moves left before it tires (it chains a follow-up), whip lashes left
        private float _tiredFor = 2f;      // how long its head stays down this time
        private bool _quick;               // follow-up: barely a pause before the next move

        // Grab: same mean vine as the caves, curls down over you, lunges at you and holds you while it reels you in
        private int _vine;                     // 0 curling (the tell), 1 lunging, 2 holding, 3 pulling back
        private Vector2 _vineFrom, _vineTip, _vineAim;
        private Runner _held;
        private const float GrabWarn = 0.55f, GrabHold = 0.9f, GrabSpeed = 1150f, GrabPull = 260f;
        private static readonly Color VineColor = new(35, 105, 35);

        // Bite: only when you're close, rears back then snaps its head forward along the floor
        private const float BiteRange = 380f, BiteWarn = 0.4f, BiteSnap = 0.14f;
        private static readonly Vector2 BiteTo = new(RootX - 280, LowY);

        // Seeds (2nd phase only): spits seeds that land around you, each sprouts a thorn bush for a couple seconds
        private readonly List<(Vector2 Pos, Vector2 Vel)> _seeds = new();
        private readonly List<(float X, float Age)> _bushes = new();
        private int _spat;
        private const float SeedGravity = 900f, SeedFlight = 0.75f, BushLife = 2f, SeedWarn = 0.4f;
        public Texture2D Thorns;  // seed and thorn bush art (the arena sets it)
        public Texture2D Vines;   // the caves' vine art, wrapped round its base (the arena sets it)
        public Texture2D Head;    // flower head animation strip (the arena sets it)
        private static readonly Rectangle SeedSrc = new(0, 0, 13, 19), Sprout1 = new(15, 0, 40, 16), Sprout2 = new(57, 0, 43, 28), BushSrc = new(102, 0, 58, 34);

        // Drop: the vines hanging off the ceiling shake, then slam down to the floor (the 2 nearest you, raging all 4)
        private readonly List<(int Vine, float Age)> _drops = new();
        private const float DropWarn = 0.6f;
        private static float DropDown(float age) => age < DropWarn ? 0 : age < DropWarn + 0.1f ? (age - DropWarn) / 0.1f : age < DropWarn + 0.45f ? 1 : MathF.Max(0, 1 - (age - DropWarn - 0.45f) / 0.2f);  // 0 hanging, 1 on the floor

        public override bool Immune => _state != State.Tired;  // shielded unless its head is down
        public override bool Open => _state == State.Tired;

        public Plant() { Pos = Up + new Vector2(0, 600); Radius = 38; }  // under the floor till its entrance

        // Entrance: the ground rumbles and its roots push up, then it bursts out and its head shoots up the stem
        private float _roots;  // 0..1 how far up its roots have pushed
        private const float BurstAt = 0.35f, RiseTime = 0.45f;
        private static readonly Color Dirt = new(150, 120, 80), DirtDark = new(95, 75, 50);
        public override Vector2 Spot => Up;
        protected override void Entrance(float dt)
        {
            _roots = MathHelper.Clamp(EnterT / BurstAt, 0, 1);
            bool tick = (int)(EnterT / 0.04f) != (int)((EnterT - dt) / 0.04f);
            if (EnterT < BurstAt && tick) Dust?.Cloud(new Vector2(Up.X, Floor), Dirt, 3, 60, new Vector2(70, 110), 1.5f);  // dirt puffing up where it's coming
            if (EnterT - dt < BurstAt && EnterT >= BurstAt)  // breaks out, dirt flying both ways
            {
                Landed?.Invoke(); Sfx.Play("golem_rise", 0.7f); Rumble.Slam();
                Dust?.Cloud(new Vector2(Up.X, Floor), Dirt, 50, 50, new Vector2(420, 380), 2.6f);
                Dust?.Cloud(new Vector2(Up.X, Floor), DirtDark, 30, 90, new Vector2(260, 220), 2.2f);
                Fx?.Play(SpriteFx.Kind.Debris, new Vector2(Up.X, Floor), 2f);
            }
            else if (EnterT > BurstAt && EnterT < BurstAt + RiseTime && tick) Dust?.Cloud(new Vector2(Up.X, Floor), Dirt, 3, 50, new Vector2(150, 200), 1.8f);  // keeps spraying as the stem shoots up
            float k = MathHelper.Clamp((EnterT - BurstAt) / RiseTime, 0, 1) - 1;
            float rise = 1 + 2.70158f * k * k * k + 1.70158f * k * k;  // shoots up past its spot a lil, then settles
            Pos = Vector2.Lerp(new Vector2(Up.X, Floor + 100), Up, rise) + new Vector2(14 * MathF.Sin(Life * 2), 0);
        }

        private void Go(State s) { _state = s; T = 0; }
        // Move's over: straight into a follow-up if it has one left, otherwise its head flops down
        private void Done() { if (--_combo > 0) { _quick = true; Go(State.Pick); } else { _tiredFor = Enraged ? 1.4f : 2f; Go(State.Tired); } }

        protected override void Think(float dt, Runner runner, Action<string> hurt)
        {
            var me = runner.Bounds;
            float px = me.X + me.Width / 2;
            var chest = new Vector2(px, me.Y + me.Height * 0.35f);
            switch (_state)
            {
                case State.Pick:  // sways up high, then picks a move it didn't just do
                    Pos = Vector2.Lerp(Pos, Up + new Vector2(14 * MathF.Sin(Life * 2), 0), MathF.Min(1, dt * 5));
                    if (T > (_quick ? 0.25f : 0.45f) / Pace)
                    {
                        _quick = false;
                        int move;
                        if (px > RootX - BiteRange && _last != 3 && RandomHelper.Next(0, 4) > 0) move = 3;  // you're right in front of it
                        else
                        {
                            int[] pool = Enraged ? new[] { 0, 2, 4, 5 } : new[] { 0, 2, 5 };  // 4 = seeds, 2nd phase only
                            do move = pool[RandomHelper.Next(0, pool.Length - 1)]; while (move == _last);
                        }
                        _last = move;
                        if (move == 0) { Go(State.Grab); _vine = 0; _vineFrom = new Vector2(MathHelper.Clamp(px, Left + 40, RootX - 160), Ceiling - 14); _vineTip = _vineFrom; }
                        else if (move == 2) { Go(State.Whip); _whipLen = 0; _lashes = Enraged ? 2 : 1; }
                        else if (move == 4) { Go(State.Seeds); _spat = 0; }
                        else if (move == 5)
                        {
                            Go(State.Drop);
                            var near = new List<int> { 0, 1, 2, 3 };
                            near.Sort((a, b) => MathF.Abs(Hanging[a] - px).CompareTo(MathF.Abs(Hanging[b] - px)));
                            for (int k = 0; k < (Enraged ? 4 : 2); k++) _drops.Add((near[k], -k * 0.3f / Pace));  // nearest first, one after another
                        }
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
                            if (Vector2.Distance(_vineTip, _vineFrom) < 8) { if (px > RootX - BiteRange) { _last = 3; Go(State.Bite); } else Done(); }
                            break;
                    }
                    break;
                case State.Whip:  // leans back (pulling the last lash in), then a low vine lashes across the floor, raging it lashes twice
                {
                    float lean = 0.45f / Pace;
                    if (T < lean) { _whipLen = MathF.Max(0, _whipLen - 2600 * dt); break; }
                    _whipLen = MathF.Min(RootX - 20, _whipLen + 1300 * dt);
                    if (Touches(me, RootX - _whipLen, Floor - 26, _whipLen, 20)) Hit(hurt, "vine", RootX);
                    if (_whipLen >= RootX - 20 && T > lean + 0.6f) { if (--_lashes > 0) T = 0; else Done(); }
                    break;
                }
                case State.Bite:  // rears back (the tell), then the head snaps forward low
                {
                    float warn = BiteWarn / Pace;
                    if (T < warn) Pos = Vector2.Lerp(Pos, Rear, MathF.Min(1, dt * 8));
                    else if (T < warn + 0.25f)  // snaps forward then chomps where it lands (head frames 7 and 8)
                    {
                        if (T - dt < warn) Sfx.Play("plant_bite", 0.6f);
                        Pos = Vector2.Lerp(Rear, BiteTo, MathF.Min(1, (T - warn) / BiteSnap));
                        if (Touches(me, Pos.X - 66, Pos.Y - 50, 106, 105)) Hit(hurt, "bite", RootX);  // the open mouth as it's drawn (the head art is way bigger than its body circle)
                    }
                    else { Pos = BiteTo; if (T > warn + 0.4f) Done(); }
                    break;
                }
                case State.Seeds:  // rears back, then spits 3 seeds: one at you, one each side
                {
                    float warn = SeedWarn / Pace;
                    Pos = Vector2.Lerp(Pos, Rear, MathF.Min(1, dt * 6));
                    if (_spat < 3 && T > warn + _spat * 0.18f)
                    {
                        var from = Pos + new Vector2(-20, 8);
                        float target = MathHelper.Clamp(px + (_spat - 1) * 110 + RandomHelper.NextFloat(-25, 25), Left + 30, RootX - 120);
                        _seeds.Add((from, new Vector2((target - from.X) / SeedFlight, (Floor - 6 - from.Y - 0.5f * SeedGravity * SeedFlight * SeedFlight) / SeedFlight)));
                        if (_spat++ == 0) Sfx.Play("plant_bite", 0.45f, 0.3f);  // growls with the first one
                        Sfx.Play("rocket", 0.3f, 0.6f);
                    }
                    if (_spat == 3 && _seeds.Count == 0 && T > warn + 1f) Done();
                    break;
                }
                case State.Drop:
                    Pos = Vector2.Lerp(Pos, Up + new Vector2(14 * MathF.Sin(Life * 2), 0), MathF.Min(1, dt * 5));
                    if (_drops.Count == 0) Done();
                    break;
                case State.Tired:  // head flops down, it's open
                    Pos = Vector2.Lerp(Pos, Down, MathF.Min(1, dt * 6));
                    if (T > _tiredFor) Go(State.Rise);
                    break;
                case State.Rise:
                    Pos = Vector2.Lerp(Pos, Up, MathF.Min(1, dt * 5));
                    if (T > 0.5f) { Go(State.Pick); _combo = Enraged || RandomHelper.Next(0, 1) == 0 ? 2 : 1; }  // raging it always chains two moves
                    break;
            }

            if (_state != State.Whip) _whipLen = MathF.Max(0, _whipLen - 4000 * dt);  // snaps back in right after a lash
            UpdateSeeds(dt, me, hurt);
            for (int i = _drops.Count - 1; i >= 0; i--)
            {
                var (v, age) = _drops[i];
                age += dt;
                if (age > DropWarn + 0.7f) { _drops.RemoveAt(i); continue; }
                float x = Hanging[v];
                if (age - dt < DropWarn + 0.1f && age >= DropWarn + 0.1f) { Fx?.Play(SpriteFx.Kind.Dust, new Vector2(x, Floor + 4), 1.8f, new Color(120, 200, 90)); Sfx.Play("slam", 0.45f, 0.2f); }
                _drops[i] = (v, age);
                if (DropDown(age) > 0.8f && Touches(me, x - 10, Ceiling, 20, Floor - Ceiling)) Hit(hurt, "vine", x);
            }
        }

        private void UpdateSeeds(float dt, CollisionExercise.Collisions.BoundingRectangle me, Action<string> hurt)
        {
            for (int i = _seeds.Count - 1; i >= 0; i--)
            {
                var (p, v) = _seeds[i];
                v.Y += SeedGravity * dt; p += v * dt;
                if (p.Y < Floor - 6) { _seeds[i] = (p, v); continue; }
                _seeds.RemoveAt(i);  // lands and sprouts
                _bushes.Add((p.X, 0));
                Fx?.Play(SpriteFx.Kind.Dust, new Vector2(p.X, Floor + 4), 1.4f, new Color(120, 200, 90));
                Sfx.Play("slam", 0.3f, 0.6f);
            }
            for (int i = _bushes.Count - 1; i >= 0; i--)
            {
                var (x, age) = _bushes[i];
                if ((age += dt) > BushLife) { _bushes.RemoveAt(i); continue; }
                _bushes[i] = (x, age);
                if (age > 0.15f && Touches(me, x - 24, Floor - 30, 48, 30)) Hit(hurt, "vine", x);
            }
        }

        // Lets go of him and the vine heads back up
        private void CutVine()
        {
            if (_held != null) _held.Held = 0;
            _held = null;
            if (_vine is 1 or 2) _vine = 3;
        }

        // A swing through the grab vine cuts it, seeds and thorn bushes it hits break
        public override void Sweep(Vector2 point, float reach, Action<Vector2> fistBroken, Func<Vector2, float, bool> inSwing = null)
        {
            bool Reached(Vector2 at, float r) => inSwing?.Invoke(at, r) ?? Vector2.Distance(at, point) < reach + r;
            if (_state == State.Grab && _vine is 1 or 2 && Reached(_vineTip, 10)) { fistBroken(_vineTip); CutVine(); }
            for (int i = _seeds.Count - 1; i >= 0; i--)
                if (Reached(_seeds[i].Pos, 10)) { fistBroken(_seeds[i].Pos); _seeds.RemoveAt(i); }
            for (int i = _bushes.Count - 1; i >= 0; i--)
                if (Reached(new Vector2(_bushes[i].X, Floor - 15), 20)) { fistBroken(new Vector2(_bushes[i].X, Floor - 15)); _bushes.RemoveAt(i); }
        }
        protected override void ClearHazards() { _seeds.Clear(); _bushes.Clear(); _drops.Clear(); _whipLen = 0; CutVine(); }

        protected override void DrawBoss(SpriteBatch sb, float alpha, float fade)
        {
            var vine = new Color(60, 140, 50) * alpha;
            for (int v = 0; v < Hanging.Length; v++)  // hanging vines, the ones dropping shake, then slam down to the floor
            {
                int d = _drops.FindIndex(o => o.Vine == v);
                float age = d >= 0 ? _drops[d].Age : -1, rest = 90 + 10 * MathF.Sin(Life + Hanging[v]);
                float len = MathHelper.Lerp(rest, Floor - Ceiling + 14, d >= 0 ? DropDown(age) : 0), x = Hanging[v] + (age >= 0 && age < DropWarn ? MathF.Sin(Life * 60) * 2 : 0);
                if (age >= 0 && age < DropWarn) FloorMark(sb, Hanging[v], 16, age / DropWarn, alpha);
                Box(sb, x - 7, Ceiling - 14, 14, len + 2, new Color(6, 20, 8) * alpha);
                Box(sb, x - 5, Ceiling - 14, 10, len, vine);
            }
            if (_state == State.Grab && Awake && !Dying)
            {
                if (_vine == 0) FloorMark(sb, _vineFrom.X, 26, T * Pace / GrabWarn, alpha);
                DrawVine(sb, _vineFrom, _vineTip, alpha);
            }
            if (_state == State.Whip && T < 0.45f / Pace) FloorMark(sb, (20 + RootX) / 2, (RootX - 20) / 2, T / (0.45f / Pace), alpha);  // the whole floor it'll sweep, jump it
            if (_whipLen > 0) { Box(sb, RootX - _whipLen, Floor - 24, _whipLen, 18, new Color(6, 20, 8) * alpha); Box(sb, RootX - _whipLen, Floor - 22, _whipLen, 14, new Color(80, 170, 60) * alpha); }
            foreach (var (p, v) in _seeds)  // red bar where each one lands, then the seed spinning
            {
                float t = (-v.Y + MathF.Sqrt(MathF.Max(0, v.Y * v.Y + 2 * SeedGravity * (Floor - 6 - p.Y)))) / SeedGravity;
                FloorMark(sb, p.X + v.X * t, 24, 1 - t / SeedFlight, alpha, false);
                if (Thorns != null) sb.Draw(Thorns, p, SeedSrc, Color.White * alpha, Life * 9, SeedSrc.Size.ToVector2() / 2, 1f, SpriteEffects.None, 0f);
            }
            if (Thorns != null)
                foreach (var (x, age) in _bushes)  // thorn bush: sprouts up in 2 frames, shrinks away at the end
                {
                    var src = age < 0.06f ? Sprout1 : age < 0.12f ? Sprout2 : BushSrc;
                    float k = MathHelper.Clamp((BushLife - age) / 0.25f, 0, 1);
                    sb.Draw(Thorns, new Vector2(x, Floor + 3), src, Color.White * alpha, 0f, new Vector2(src.Width / 2f, src.Height), new Vector2(1, k), SpriteEffects.None, 0f);
                }

            // Stem from the root up to the head in little chunks, leaves on it, head on top with a mouth
            var c = Flash(Color) * alpha * fade;
            var root = new Vector2(RootX, Floor);
            for (float k = 0; k <= 1; k += 0.05f)
            {
                var p = Vector2.Lerp(root, Pos, k) + new Vector2(MathF.Sin(k * MathF.PI) * 40, 0);  // bowed stem
                if (p.Y < Floor - 6) Box(sb, p.X - 11, p.Y - 6, 22, 12, Color.Lerp(c, Color.Black, 0.3f));  // none under the floor (coming up out of it)
            }
            float roots = Awake ? 1 : _roots;
            if (Vines != null && roots > 0)  // the caves' hanging vines flipped over: rocks on the floor, vines climbing the stem (push up out of the ground in its entrance)
                sb.Draw(Vines, new Vector2(RootX, Floor + 6), null, Color.White * alpha * fade, 0f, new Vector2(Vines.Width / 2f, Vines.Height), new Vector2(0.8f, 0.8f * roots), SpriteEffects.FlipVertically, 0f);
            int headH = (int)MathHelper.Clamp((Floor - (Pos.Y - HeadCell * 1.5f)) / 3, 0, HeadCell);  // cut off at the floor while it's coming up
            if (Head != null && headH > 0) sb.Draw(Head, Pos, new Rectangle(HeadSrc(HeadFrame()).X, 0, HeadCell, headH), Flash(Color.White) * alpha * fade, 0f, new Vector2(HeadCell / 2f), 3f, SpriteEffects.None, 0f);
            bool tell = _state == State.Whip && T < 0.45f / Pace || _state == State.Bite && T < BiteWarn / Pace || _state == State.Seeds && T < SeedWarn / Pace;
            if (tell) Warn(sb, Pos - new Vector2(0, Radius + 34), alpha);
        }

        // Mini flower head on the end of the health bar, flashes when hit like the others
        public override bool DrawIcon(SpriteBatch sb, Vector2 at, float alpha)
        {
            if (Head == null) return false;
            sb.Draw(Head, at, HeadSrc(Enraged ? 16 : 0), Flash(Color.White) * alpha, 0f, new Vector2(HeadCell / 2f), 1f, SpriteEffects.None, 0f);
            return true;
        }

        // Head frames in plant_head.png (60 px cells, centered on the green bulb): 0-3 idle, 4-5 mouth open, 6-9 bite, 10-12 spit, 13 hurt, 14-15 dizzy, 16-18 raging
        private const int HeadCell = 60;
        private static Rectangle HeadSrc(int frame) => new(frame * HeadCell, 0, HeadCell, HeadCell);
        private int HeadFrame()
        {
            int Loop(int from, int count, float fps) => from + (int)(Life * fps) % count;
            if (Dying) return 15;
            if (HitFlash > 0) return 13;
            float warn = BiteWarn / Pace;
            return _state switch
            {
                State.Tired => Loop(14, 2, 3),
                State.Grab or State.Whip or State.Drop => Loop(4, 2, 6),
                State.Bite => T < warn ? 6 : T < warn + BiteSnap ? 7 : T < warn + 0.25f ? 8 : 9,  // rears back, snaps wide open, grins
                State.Seeds => T < SeedWarn / Pace ? 10 : _spat < 3 ? 11 : 12,                   // cheeks puff up, spits, deflates
                _ => Enraged ? Loop(16, 3, 4) : Loop(0, 4, 5),
            };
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
