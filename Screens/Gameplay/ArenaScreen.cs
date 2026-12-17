using System;
using System.Collections.Generic;
using CollisionExercise.Collisions;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Audio;
using Microsoft.Xna.Framework.Content;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Media;
using Runner_Game.StateManagement;

namespace Runner_Game.Screens
{
    /// <summary>
    /// After the cave, a narrow grey rock passage (about a third of a cave) with boulders rolling in from the right at 3 heights
    /// The hallway floor is flat, crouch under the high boulders. At the end it opens into the arena with rolling hills and the Stone Golem
    /// Same cave art greyed out with the same parallax, the top and bottom of the screen are cut off so the passage is narrow
    /// </summary>
    public class ArenaScreen : GameScreen
    {
        private ContentManager _content;
        private Texture2D _wall, _pillars, _rock, _boulder, _skull, _pixel, _golemArt, _golemRageArt, _weakArrows;

        // His weapon from the run, tap the smash button to swing (holding it crouches, hallway only)
        private Texture2D _hammer, _iceHammer, _pickaxe, _smashIcon;
        private ItemId? _weapon;
        private readonly Flail _flail = new();  // Boomerang Flail, out flying after a throw
        private float _smashCooldown, _smashLeft, _swipeLeft, _swipeReach;
        private const float SwipeTime = 0.2f;
        private Tilemap _floor;
        private static readonly Color CeilingColor = new(24, 16, 36);  // solid rock under the floor (the lair's purple-black)
        private RockDustParticleSystem _dust;
        private Texture2D _disc;  // soft filled circle for the bubble, same one the caves use
        private SkinFx _skinFx;

        // The boss waiting in the arena: the golem past the hallway (the void), or a cave boss in a flat arena
        private readonly Golem _golem = new();
        private IBoss _boss;
        private readonly int _cave;      // which cave's boss (3 = the void, hallway then the golem)
        private float _sweep;            // the cave's wall still leaving the screen (came straight from the cave), NaN once it's gone
        private bool Sweeping => !float.IsNaN(_sweep);
        private readonly bool _swept;    // came straight from the cave (shows the checkpoint)
        private readonly bool _atBoss;   // golem: start at the checkpoint just before the arena
        public bool WalkIn;              // smoke test: walks you on into the arena (nobody's pressing keys)
        private bool Flat => _cave < CaveZones.VoidCave;
        private const float BossStop = HallLength - 900;  // golem checkpoint, the open stretch right before the arena pulls you in
        private const float HallSongSkip = 27f;  // seconds a run takes to reach that checkpoint: 7740px at 320px/s is 24s flat out, plus waiting in dips for boulders
        private bool _stopReached;
        private Color BossColor => _boss is ShapeBoss shape ? shape.Color : Golem.Vein;
        private SoundEffect _laserSound, _thudSound;
        private bool _gotHit;               // for the flawless golem achievement
        private float _fightTime;           // from the boss waking to it going down (Quick Kill), the phase two intro doesn't count
        private bool _arrived;                // done auto running in, now it's his fight
        private bool _rageIntro;              // the second intro (into phase two) already played
        private readonly BossIntro _intro = new();  // name plate, letterbox push in and the bar filling while the boss makes its entrance
        private const int FightCeiling = 26;  // black band across the top in the fight, the HUD sits on it
        private bool _smashed;
        private CrashParticleSystem _crash;  // rock bits when one smashes into him
        private GemBurstParticleSystem _gems;  // diamonds popping out of a beaten boss
        private readonly SpriteFx _fx = new();  // debris, rock spikes, dust
        private SoundEffect _crashSound, _rollSound, _notReadySound;
        private Runner _runner;
        private int _score;

        // Hallway scrolls as he runs, then stops with the arena filling the screen
        private const float HallLength = 864 * 10;     // ~30s of running, a third of a colored cave
        private const float CameraPush = 427f;          // middle of the screen, past this he scrolls the hallway
        private float _scroll;
        private bool InArena => _scroll >= HallLength;

        // The passage is cut down to a band in the middle of the screen, floor about in the middle
        private const float BandTop = 60f, BandBottom = 420f;
        private const float FloorY = 300f;              // top of the floor tiles on flat ground
        private float Ground => _cave <= 1 ? FloorY + 7 : 323f;  // his feet on flat ground: on the rim for the bat and dragon tiles, 23px under the tile top everywhere else (like the caves)
        private const float Half = 58f;                 // half of him, dips go this deep and humps this high
        private const float Ramp = 70f;                 // how long the smooth slope in/out of a dip or hump is
        private readonly List<(float X, float Width, float Depth)> _bumps = new();  // + = dip, - = hump (world x)
        private float _hintTime;

        // Boulders rolling left, Lane 0 = on the floor (jump it or hide), 1 = chest high (hide!), 2 = up high (just don't jump)
        private readonly List<(Vector2 Pos, float Radius, float Speed, float Spin)> _boulders = new();
        private readonly List<Color> _boulderTints = new();  // same rock colors as the caves
        private static readonly (float Height, float Radius, float Speed)[] Lanes = { (30, 30, 380), (100, 34, 330), (205, 34, 300) };
        private float _spawnTimer = 2f, _time, _clearTimer;
        private float _lastCover;  // world x where the last dip (cover) ends
        // Boss bar damage ghost, same as your health: drops right away, a pale bar of the old health drains down to it
        private const float GhostTime = 0.5f;
        private float _ghostFrom, _ghostLeft;
        private float _ghostFill = 1;
        private float BossGhost() { float t = 1 - _ghostLeft / GhostTime; return MathHelper.Lerp(_ghostFrom, _boss.BarFill, 1 - (1 - t) * (1 - t)); }
        private void UpdateBossGhost(float dt)
        {
            if (_boss.BarFill < _ghostFill) { _ghostFrom = _ghostLeft > 0 ? BossGhost() : _ghostFill; _ghostLeft = GhostTime; }  // whichever boss this is (it only ever followed the golem)
            _ghostFill = _boss.BarFill;
            _ghostLeft = MathF.Max(0, _ghostLeft - dt);
        }
        private float Progress => _scroll / HallLength;  // 0 at the start, 1 at the arena

        private float _health = 1f, _hurtTime, _shakeTime;

        // His ability from Gear comes back for the golem fight (dash is handled by Runner)
        private ItemId? _ability;
        private Texture2D _abilityIcon, _rocketTexture, _lantern;  // the cave lantern lights the hallway
        private float _abilityCooldown, _abilityLeft, _bubbleLeft, _slowLeft;
        private int _abilityStored = 1, _abilityMax = 1;  // charges (maxed Rocket Launcher holds 2)
        private readonly MiniGolem _pet = new();          // Mini Golem pet
        private readonly FlyingPet _flyer = new();        // Mini Bat / Dragon Head pet
        private readonly List<(Vector2 Pos, float Angle)> _rockets = new();
        private readonly List<(float X, int Dir)> _quakes = new();  // Quake Hammer shockwaves along the arena floor
        private float _maxHealth = 1f;
        private bool _revived;
        private bool _falling;  // dropped in one of the bat's pits
        private float _ringAlpha;
        private bool _bannerShown;  // Golem's Lair drops in once, at the start of the hallway
        private bool _f3Held;
        private float _mirrorFlash;  // the laser bouncing off the Mirror Helm
        private SoundEffect _bubbleSound;
        private bool Fighting => _arrived && !_golem.Dead;
        private bool _done;
        private float _winT, _winSpark;  // golem's crumbling, sparks fly off him
        private const float KillSlow = 1f;
        private const float VictoryAt = 1.5f, VictoryHold = 5f;  // victory tune starts once the chime rings out, plays 5s before the circle closes (it's 13s long)
        private float _killSlow, _killFlash;  // the killing blow: slow-mo easing back to full speed, a white flash fading off
        private bool _leaving;           // walking off after the win

        public ArenaScreen(int score, int cave = CaveZones.VoidCave, bool atBoss = false, bool swept = false)
        {
            _score = score;
            _cave = cave; _atBoss = atBoss;
            _swept = swept; _sweep = swept ? 0f : float.NaN;
            TransitionOnTime = TimeSpan.FromSeconds(0.6);
            TransitionOffTime = TimeSpan.FromSeconds(0.4);
        }

        public override void Activate()
        {
            _content ??= new ContentManager(ScreenManager.Game.Services, "Content");
            // Boss song from the hallway on (loaded on the game's content so unloading the arena can't pull it out from under the player)
            // cave bosses get their own song, the golem keeps the old one
            string song = _cave switch { 0 => "tunnel_boss", 1 => "cavern_boss_rush", 2 => "bloom_of_doom", _ => "final_pixel_clash" };
            Music.Play(ScreenManager.Game.Content.Load<Song>("Audio/Music/" + song), 1.5f, _atBoss ? HallSongSkip : 0f);  // starting at the golem, his song picks up where a hallway run would have it
            // the golem's lair in the void's purple (the cave bosses swap in their own cave's art below). On the game's content so the recolor cache keeps them
            var lair = ScreenManager.Game.Content;
            if (!Flat)  // golem only, the cave bosses swap in their own cave's art below (recoloring these for nothing was most of the first boss load)
            {
                _wall = CaveZones.RecolorOne(lair.Load<Texture2D>("Images/Arena/cave_wall_grey"), CaveZones.VoidZone);
                _pillars = CaveZones.RecolorOne(lair.Load<Texture2D>("Images/Arena/cave_pillars_grey"), CaveZones.VoidZone);
            }
            _rock = _content.Load<Texture2D>("Images/Gameplay/spike_rock");
            _boulder = _content.Load<Texture2D>("Images/Arena/boulder");
            _skull = _content.Load<Texture2D>("Images/Arena/skull");
            _golemArt = _content.Load<Texture2D>("Images/Boss/golem_dark");  // health bar head, black like him
            _golemRageArt = _content.Load<Texture2D>("Images/Boss/golem_rage_dark");
            _hammer = _content.Load<Texture2D>("Images/Gameplay/hammer");
            _iceHammer = _content.Load<Texture2D>("Images/Gameplay/ice_hammer");  // the Quake Hammer
            _pickaxe = _content.Load<Texture2D>("Images/Gameplay/pickaxe");
            _flail.Load(_content);
            _smashIcon = _content.Load<Texture2D>(_weapon is ItemId held ? "Images/HUD/weapon_" + System.IO.Path.GetFileName(Shop.Get(held).Icon) : "Images/HUD/SmashCooldownButton");  // the weapon you're holding
            _weapon = Shop.Equipped(Slot.Weapon);
            _smashCooldown = _weapon == ItemId.Drill ? 0.4f : _weapon is ItemId w ? MathF.Abs(Shop.Value(w)) : 0f;  // drill is a quick jab in here  // the round one that rolls along the floor
            _floor = new Tilemap(_content, "Images/Arena/floor_tiles_grey", "Maps/cave_floor.txt");
            if (!Flat) _floor.Tileset = CaveZones.RecolorOne(lair.Load<Texture2D>("Images/Arena/floor_tiles_grey"), CaveZones.VoidZone);
            _dust = new RockDustParticleSystem(ScreenManager.Game);
            _dust.Initialize();
            const int D = 64;
            var disc = new Color[D * D];
            for (int i = 0; i < disc.Length; i++)
            {
                float d = Vector2.Distance(new Vector2(i % D, i / D), new Vector2(D / 2f - 0.5f)) / (D / 2f);
                disc[i] = Color.White * MathHelper.Clamp((1 - d) * 4, 0, 1) * (0.5f + 0.5f * d);
            }
            _disc = new Texture2D(ScreenManager.GraphicsDevice, D, D);
            _disc.SetData(disc);
            _skinFx = new SkinFx();
            if (MiniGolem.Active) _pet.Load(_content);
            if (FlyingPet.Worn != null) _flyer.Load(_content);
            _golem.Load(_content);
            _laserSound = _content.Load<SoundEffect>("Audio/Sfx/laser4");
            _thudSound = _content.Load<SoundEffect>("Audio/Sfx/shockwave");
            _crash = new CrashParticleSystem(ScreenManager.Game, 5);
            _crash.Initialize();
            _gems = new GemBurstParticleSystem(ScreenManager.Game, 5);
            _gems.Initialize();
            _fx.Load(_content);
            _crashSound = _content.Load<SoundEffect>("Audio/Sfx/crash");
            _rollSound = _content.Load<SoundEffect>("Audio/Sfx/swing");
            _notReadySound = _content.Load<SoundEffect>("Audio/Sfx/not_ready");
            _weakArrows = _content.Load<Texture2D>("Images/Fx/weak_arrows");
            _pixel = new Texture2D(ScreenManager.GraphicsDevice, 1, 1);
            _pixel.SetData(new[] { Color.White });
            _golem.Pixel = _pixel;
            _golem.Font = ScreenManager.BigFont;
            _golem.RockTexture = _rock;
            _golem.Fx = _fx;  // the cave's falling rocks, not the rolling ones
            _golem.WallTexture = _content.Load<Texture2D>("Images/Gameplay/wall_stone");
            _golem.Landed = () => { Shake(3f, 0.3f); _thudSound.PlaySfx(0.9f, -0.4f, 0f); for (int k = 0; k < 8; k++) _dust.PlaceDust(_golem.Feet + new Vector2(RandomHelper.NextFloat(-120, 120), -4), new Color(150, 140, 130)); };
            _ability = Shop.Equipped(Slot.Ability);
            _maxHealth = _health = Shop.MaxHealth;
            _golem.Mirror = Shop.IsEquipped(ItemId.MirrorHelm);
            RunStats.MaxMultiplier = _weapon == ItemId.Hammer && Shop.Trait(ItemId.Hammer) ? 4f : 3f;
            RunStats.Broke = _ability == ItemId.PatchUp && Shop.Trait(ItemId.PatchUp) ? () => { if (!_done) _health = MathF.Min(_maxHealth, _health + Shop.LifeSteal); } : null;  // life steal
            _golem.Reflected = () => { _fx.Play(SpriteFx.Kind.SparkMedium, new Vector2(_runner.Position.X, _runner.Bounds.Y + 12), 1.5f, Golem.VeinLight); _mirrorFlash = 0.35f; };  // sparks off the helm, the boss doesn't feel it
            _golem.Popped = where => { _fx.Play(SpriteFx.Kind.SparkMedium, where, 2f); _thudSound.PlaySfx(0.4f, 0.5f, 0f); _score += RunStats.Points(50); };
            _golem.FloorAt = sx => Ground + Stepped(_scroll + sx);  // follows the hills
            _golem.Knock = dir => _runner.Knock(dir * 650);
            _golem.Blown = () => { _fx.Play(SpriteFx.Kind.SparkSmall, new Vector2(_runner.Position.X, _runner.Bounds.Y + _runner.Bounds.Height / 2), 2f); Rumble.Play("flail"); };  // whoosh, no damage
            _golem.Glow = _content.Load<Texture2D>("Images/Particles/particle");
            _boss = _cave switch { 0 => new Bat(), 1 => new Dragon(), 2 => new Plant(), _ => _golem };
            if (_boss is ShapeBoss shape)
            {
                shape.Pixel = _pixel; shape.Font = ScreenManager.BigFont; shape.Fx = _fx; shape.Dust = _dust;
                shape.Icicle = _content.Load<Texture2D>("Images/Gameplay/icicle");
                ShapeBoss.Floor = FloorY + ArenaDrop;
                ShapeBoss.Ground = Ground + ArenaDrop;  // his feet, same as the runner's GroundY on the flat arena floor
                shape.Landed = () => { Shake(3.5f, 0.3f); _thudSound.PlaySfx(0.9f, -0.4f, 0f); };
                shape.Knock = fromX => { if (_hurtTime >= 1f) _runner.Knock((_runner.Position.X < fromX ? -1 : 1) * 650); };  // only when the hit actually landed, same shove as the golem
                if (shape is Dragon dragon) { dragon.PipeArt = _content.Load<Texture2D>("Images/Boss/dragon_pipes"); dragon.Bones = _content.Load<Texture2D>("Images/Boss/dragon_bone"); dragon.Glow = _content.Load<Texture2D>("Images/Particles/particle"); }
                if (shape is Bat bat) bat.Art = _content.Load<Texture2D>("Images/Boss/bat_sprite");
                if (shape is Plant plant) { plant.Thorns = _content.Load<Texture2D>("Images/Boss/plant_thorns"); plant.Vines = _content.Load<Texture2D>("Images/Gameplay/vines"); plant.Head = _content.Load<Texture2D>("Images/Boss/plant_head"); }
                // Fights in its own cave's colors: the same recolored wall and pillars the cave just used
                var shared = ScreenManager.Game.Content;  // the caves' copies, already recolored and cached
                _wall = CaveZones.Recolor(shared.Load<Texture2D>("Images/Cave/cave_wall"))[_cave];
                _pillars = CaveZones.Recolor(shared.Load<Texture2D>("Images/Cave/cave_pillars"))[_cave];
                _floor.Tileset = _cave == 2 ? shared.Load<Texture2D>("Images/Cave/floor_moss") : _content.Load<Texture2D>("Images/Arena/floor_" + (_cave == 0 ? "bat" : "dragon"));  // bat and dragon get their own side-view tiles
            }
            _abilityCooldown = _ability switch { ItemId.PatchUp => 25f, ItemId.BubbleShield => Shop.BubbleCooldown, ItemId.TimeSlow => 20f, ItemId.RocketLauncher => MathF.Abs(Shop.Value(ItemId.RocketLauncher)), _ => 1f };
            _abilityStored = _abilityMax = Shop.AbilityCharges(_ability);
            _abilityIcon = _ability == null ? null : _ability == ItemId.Dash ? _content.Load<Texture2D>("Images/HUD/CooldownShiftButton") : _content.Load<Texture2D>("Images/HUD/ability_" + System.IO.Path.GetFileName(Shop.Get(_ability.Value).Icon));
            _rocketTexture = _content.Load<Texture2D>("Images/Gameplay/rocket");
            _lantern = _content.Load<Texture2D>("Images/Gameplay/lantern");
            _bubbleSound = _content.Load<SoundEffect>("Audio/Sfx/bubble");

            _runner = new Runner();
            _runner.LoadContent(_content);
            _runner.GroundY = Ground;
            _runner.IdleWhenStill = true;
            _runner.Position = new Vector2(120, Ground);
            _runner.CanDash = Shop.Equipped(Slot.Ability) == ItemId.Dash;
            _runner.DashCooldown = MathF.Abs(Shop.Value(ItemId.Dash));
            if (Shop.IsEquipped(ItemId.SpringBoots)) _runner.JumpBoost = Shop.Value(ItemId.SpringBoots);
            Shop.ApplyBoots(_runner);

            // Arena hills, a little different every run
            _hillHeight = Flat ? 0 : RandomHelper.NextFloat(40, 64);  // cave bosses fight on flat ground
            if (Flat) { _scroll = HallLength; _runner.Position = new Vector2(180, Ground + ArenaDrop); _runner.Scale = 3f; }  // no hallway, already standing on the left (clear of the bat's pits)
            else if (_atBoss) _scroll = BossStop;
            _hillLength = RandomHelper.NextFloat(300, 400);

            // Dips and humps along the hallway, a little random so every run is different (mostly dips since those are the cover)
            for (float x = 700; x < HallLength - 1000; x += RandomHelper.NextFloat(420, 760))
            {
                float width = RandomHelper.NextFloat(130, 220);
                bool dip = RandomHelper.Next(0, 3) != 0;
                _bumps.Add((x, width, dip ? Half : -Half * 0.7f));
                if (dip) _lastCover = x + width;
                x += width;
            }
        }

        public override void Unload() => _content.Unload();

        // How far the floor is pushed down (+) or up (-) at a world x, smoothstep ramps so there are no sharp corners
        private float FloorOffset(float worldX)
        {
            foreach (var (x, width, depth) in _bumps)
            {
                if (worldX < x - Ramp || worldX > x + width + Ramp) continue;
                float t = worldX < x ? (worldX - (x - Ramp)) / Ramp : worldX > x + width ? (x + width + Ramp - worldX) / Ramp : 1f;
                return depth * t * t * (3 - 2 * t) + ArenaDrop * Opening(worldX);
            }
            return ArenaDrop * Opening(worldX);
        }

        // Blocky version of the floor, each tile column sits flat and snaps to 16px steps (staircase dips instead of smooth ramps)
        // Hallway as is, the arena floor rolls in smooth hills (flat at the entrance so he lands clean)
        private float Stepped(float worldX)
        {
            float x = worldX - HallLength - 128;
            if (x <= 0) return FloorOffset(worldX);
            return ArenaDrop - _hillHeight * (0.5f - 0.5f * MathF.Cos(x / _hillLength * MathHelper.TwoPi));
        }
        private float _hillHeight, _hillLength;

        // 0 in the narrow passage, 1 in the arena, the floor drops back down to cave height over the last stretch
        private const float OpenLength = 600f;
        // The cave lantern on his back hip (shrinks with him), and how dark the hallway is around it: lit up once the arena opens
        private float LanternScale => _runner.Scale / 4f;
        private Vector2 LanternHandle() => new(_runner.Bounds.X + _runner.Bounds.Width / 2 - 14 * LanternScale * (_runner.FlipToFacing ? _runner.Facing : 1), _runner.Bounds.Y + _runner.Bounds.Height * 0.53f);
        private float LanternSwing => 0.12f * MathF.Sin(_time * 9f);
        private float HallDark => Flat ? 0 : 0.55f * (1 - Opening(_runner.Position.X + _scroll));

        private static float Opening(float worldX)
        {
            float t = MathHelper.Clamp((worldX - (HallLength - OpenLength)) / OpenLength, 0, 1);
            return t * t * (3 - 2 * t);
        }
        private Color UnderFloor => _cave switch { 0 => new Color(8, 16, 32), 1 => new Color(30, 16, 12), 2 => new Color(12, 22, 16), _ => CeilingColor };  // ground under the floor tiles, in the cave's colors
        private const float ArenaDrop = 152f;  // passage floor (300) down to the cave floor (452)

        // Where the swing reaches out from (top-center of his head, or his middle for the big quake swing)
        private Vector2 SmashPoint() => _weapon == ItemId.QuakeHammer
            ? new Vector2(_runner.Bounds.X + _runner.Bounds.Width / 2 + 10 * _runner.Facing, _runner.Bounds.Y + _runner.Bounds.Height / 3)
            : new Vector2(_runner.Bounds.X + _runner.Bounds.Width / 2 + 30 * _runner.Facing, _runner.Bounds.Y);

        // Same swing as the caves, the weapon sweeps along a dotted arc
        // Spinning gold target on the boss while it's stunned (hit it now)
        // Weak spot: the 4 arrow pieces (Pixel UI pack) at his corners, pulsing in and out
        private void DrawTarget(SpriteBatch spriteBatch, Vector2 at, float r, float time)
        {
            r += 12 + 3 * MathF.Sin(time * 6);
            for (int k = 0; k < 4; k++)  // top left, top right, bottom left, bottom right
                spriteBatch.Draw(_weakArrows, at + new Vector2(k % 2 == 0 ? -r : r, k < 2 ? -r : r), new Rectangle(k * 11, 0, 11, 11), Color.White * TransitionAlpha, 0f, new Vector2(5.5f), 2f, SpriteEffects.None, 0f);
        }

        private void DrawSwipe(SpriteBatch spriteBatch)
        {
            float t = 1 - _swipeLeft / (_weapon == ItemId.QuakeHammer ? 0.35f : SwipeTime), start = -MathHelper.PiOver2;
            bool around = _weapon == ItemId.QuakeHammer, pick = _weapon == ItemId.Pickaxe;  // quake: hard 180 slam on a wide oval in front
            float p = MathF.Min(1, t * 2);
            if (around) p *= p;  // speeds up as it comes down
            float end = start + MathHelper.Pi * (around ? 1f : 0.85f) * p, fade = MathF.Min(1, (1 - t) * 2);
            var center = SmashPoint();
            float rx = around ? _swipeReach * 1.3f : _swipeReach, ry = around ? MathHelper.Clamp(_runner.GroundY - center.Y, 40, 140) : _swipeReach;
            var shoulder = around ? center : new Vector2(_runner.Bounds.X + _runner.Bounds.Width / 2, _runner.Bounds.Y + 40);
            int f = _runner.Facing;  // swings the way he's facing, everything mirrored when he's turned left
            var tip = center + new Vector2(f * MathF.Cos(end) * rx, MathF.Sin(end) * ry);
            var tex = pick ? _pickaxe : around ? _iceHammer : _hammer;
            var grip = pick ? new Vector2(9, 90) : around ? GameplayScreen.IceGrip : new Vector2(6, 92);
            float swing = MathF.Atan2(tip.Y - shoulder.Y, f * (tip.X - shoulder.X)) + MathHelper.ToRadians(around ? GameplayScreen.IceArtAngle : 56);
            if (f < 0) { swing = -swing; grip.X = tex.Width - grip.X; }
            if (pick && _golem.Glow != null)  // holy glow around the Sacred Pick's head
                spriteBatch.Draw(_golem.Glow, tip, null, new Color(255, 225, 130, 0) * 0.9f * fade * TransitionAlpha, 0f, new Vector2(8), 4.5f + 0.5f * MathF.Sin(_time * 20), SpriteEffects.None, 0f);
            spriteBatch.Draw(tex, shoulder, null, Color.White * fade * TransitionAlpha, swing, grip, around ? Vector2.Distance(shoulder, tip) / (around ? GameplayScreen.IceArtLength : 92f) : 1f, f < 0 ? SpriteEffects.FlipHorizontally : SpriteEffects.None, 0f);
            for (float a = start; a <= end; a += 0.04f)
            {
                float along = (a - start) / (end - start + 0.001f);
                int size = (int)(4 + 6 * along);
                var dot = center + new Vector2(f * MathF.Cos(a) * rx, MathF.Sin(a) * ry);
                spriteBatch.Draw(_pixel, new Rectangle((int)dot.X - size / 2, (int)dot.Y - size / 2, size, size), Color.White * along * fade * TransitionAlpha);
            }
        }

        // None of the cave map's deadly holes in here
        private static int FloorTile(int column, int id) => id == 0 ? 0 : GameplayScreen.Plain(column);

        public override void Update(GameTime gameTime, bool otherScreenHasFocus, bool coveredByOtherScreen)
        {
            base.Update(gameTime, otherScreenHasFocus, false);
            if (coveredByOtherScreen || otherScreenHasFocus || _done) return;  // otherScreenHasFocus = paused
            float dt = (float)gameTime.ElapsedGameTime.TotalSeconds;

            // Frozen while the circle opens, during the 3 2 1, or for a hit stop
            Iris.Center = new Vector2(_runner.Bounds.X + _runner.Bounds.Width / 2, _runner.Bounds.Y + _runner.Bounds.Height / 2);
            Banner.Update(dt);
            if (Sweeping && (_sweep -= dt * GameplayScreen.SweepSpeed) < -(Game1.VirtualWidth / 2f + GameplayScreen.SweepWidth / 2f + 80)) _sweep = float.NaN;
            if (Iris.Active || Sweeping || RunStats.CountingDown(dt) || HitStop.Frozen(dt)) return;
            if (_killSlow > 0) { _killFlash -= dt * 2.5f; _killSlow -= dt; dt *= MathHelper.Lerp(1f, 0.3f, MathHelper.Clamp(_killSlow / KillSlow, 0, 1)); }  // after the kill freeze, 30% speed easing back
            RunStats.Update(dt, _score);
            _intro.Update(dt);
            if (_intro.JustSlammed) { Sfx.Play("slam", 0.55f, 0.3f); Shake(3f, 0.25f); }  // the boss's name slams down
            if (_intro.Released) _boss.Wake();
            if (_intro.Released && !_boss.Dead) _fightTime += dt;
            if (!_rageIntro && _boss.Roaring)  // phase two (every boss): the camera pushes in on it again while it roars, you're held still till it lets go
            {
                _rageIntro = true;
                _intro.Start(ScreenManager.TitleFont, null, Color.Red, _boss.Body.Center);  // no name this time, just the bar refilling
            }
            if (_intro.JustLanded && !Flat)  // golem out of nowhere hits the floor: shake, thud, dust thrown out along the floor and smoke rolling up
            {
                _golem.Landed?.Invoke(); Sfx.Play("slam", 0.9f, -0.5f); Rumble.Slam();
                _dust.Cloud(_golem.Feet, new Color(150, 140, 130), 55, 60, new Vector2(480, 140), 2.6f);
                _dust.Cloud(_golem.Feet, new Color(80, 78, 86), 35, 50, new Vector2(180, 340), 3f);
            }
            if (!_bannerShown) { _bannerShown = true; ShowAreaName(); }

            // Floor follows the dips and humps, on the ground he sticks to it so slopes are smooth instead of little falls
            _runner.MinX = _boss is Bat ? 24 : 60; _runner.MaxX = _boss is Bat ? 830 : _boss is Plant ? Plant.Front : 794;  // the bat's pits run right up to the walls, the plant's base walls you off
            _runner.GroundY = Ground + Stepped(_runner.Position.X + _scroll);
            _runner.Scale = MathHelper.Lerp(4f, 3f, Opening(_runner.Position.X + _scroll));  // smaller in the big room
            if (_runner.IsOnGround) _runner.Position = new Vector2(_runner.Position.X, _runner.GroundY);
            bool inFight = Opening(_runner.Position.X + _scroll) > 0.99f;
            _runner.Crouching = !inFight && _runner.IsOnGround && Controls.IsDown(PlayerAction.Smash);  // Down by default, hallway only (Down swings in the fight)
            _runner.FlipToFacing = _arrived;
            _runner.CanDash = _ability == ItemId.Dash;
            if (!_arrived && InArena)  // the room's lined up (cave bosses start that way): the intro plays and the boss wakes when it lets go
            {
                _arrived = true;
                _intro.Start(ScreenManager.TitleFont, CaveZones.Bosses[_cave], BossColor, _boss is ShapeBoss shape ? shape.Spot : _golem.Body.Center + new Vector2(0, _golem.Sky),
                    _boss is ShapeBoss ? 0.3f : 0.6f, _boss is ShapeBoss ? null : new Vector2(427, 280), _boss switch { Bat => BossIntro.Look.Frost, Plant => BossIntro.Look.Roots, Golem => BossIntro.Look.Stone, _ => BossIntro.Look.Fire });  // pushes in where the golem will land (harder, sliding him toward the middle)
                (_boss as ShapeBoss)?.Enter();
            }
            _runner.AutoWalkTo = _arrived && !_intro.Released || _leaving ? _runner.Position.X : WalkIn && !_arrived ? 9999 : null;  // stands still where he is for the intro and after the win, no walking in or out
            if (!Flat) _golem.Feet = new Vector2(HallLength - _scroll + _golem.X, Ground + Stepped(_scroll + _golem.X));  // stands on whatever step he's on
            if (!Flat && !_stopReached && _scroll >= BossStop) { _stopReached = true; CaveZones.Reach(2); if (!_atBoss) Banner.Show("Checkpoint!", Color.Gold, Color.Black); }

            // Smash, breaks every rock in reach in front of him
            _smashLeft = MathF.Max(0, _smashLeft - dt);
            _swipeLeft = MathF.Max(0, _swipeLeft - dt);
            if (_swipeLeft > 0 && _weapon is ItemId w)  // swing's still out, walls sliding into it still break
            {
                var p = SmashPoint();
                var live = new Swing(w, p, _swipeReach, _runner.GroundY - p.Y, _runner.Facing);
                _boss.Sweep(p, _swipeReach, FistBroken, (q, pad) => live.Hits(q, pad));
            }
            bool inPit = Opening(_runner.Position.X + _scroll) > 0.99f;  // weapon only comes back down in the arena pit
            if (inPit && _weapon != null && _smashLeft > 0 && Controls.IsPressed(PlayerAction.Smash))
            {
                MenuButton.Trigger(SmashRect);  // still squashes, but bonk
                _notReadySound.PlaySfx(0.6f, 0f, 0f);
            }
            if (inPit && _weapon == ItemId.BoomerangFlail && _smashLeft == 0 && Controls.IsPressed(PlayerAction.Smash))
            {
                // Thrown the way he faces, hits stuff as it flies (below)
                _smashLeft = _smashCooldown;
                _smashed = true;
                MenuButton.Trigger(SmashRect);
                _flail.Throw(_runner.Facing);
                _rollSound.PlaySfx(0.8f, 0.3f, 0f);
                Rumble.Play("flail");
            }
            if (inPit && _weapon != null && _smashLeft == 0 && Controls.IsPressed(PlayerAction.Smash))
            {
                _smashLeft = _smashCooldown;
                _smashed = true;
                MenuButton.Trigger(SmashRect);  // squash the HUD icon
                _swipeLeft = _weapon == ItemId.QuakeHammer ? 0.35f : SwipeTime;
                _swipeReach = _weapon switch { ItemId.Pickaxe => Shop.PickReach, ItemId.QuakeHammer => 120f, ItemId.Hammer => Shop.HammerReach, _ => 80f };
                _rollSound.PlaySfx(0.8f, RandomHelper.NextFloat(-0.15f, 0.15f), 0f);
                Rumble.Swing();
                var point = SmashPoint();
                var area = new Swing(_weapon, point, _swipeReach, _runner.GroundY - point.Y, _runner.Facing);  // same shape the ring shows
                int scoreBefore = _score;
                for (int b = _boulders.Count - 1; b >= 0; b--)
                {
                    if (!area.Hits(_boulders[b].Pos, _boulders[b].Radius)) continue;
                    BreakBoulder(b);
                }

                if (_weapon == ItemId.QuakeHammer && _runner.IsOnGround)  // shockwave only when his feet are planted, runs the way he faces
                {
                    float qx = _runner.Position.X + _runner.Facing * 20;
                    _quakes.Add((qx, _runner.Facing));
                    IceAt(qx, _runner.Facing);
                    _thudSound.PlaySfx(0.8f, 0f, 0f);
                    Shake(3.5f, 0.3f);
                }

                // The golem, hammers do 1, the Quake Hammer does 2, armor just clinks
                int golemHit = _boss.Smash(point, _swipeReach, _weapon == ItemId.QuakeHammer ? 2 : 1, FistBroken, (p, pad) => area.Hits(p, pad));
                GolemHit(golemHit);
                if (_weapon == ItemId.Hammer && Shop.Momentum > 0)  // Momentum, same as the caves (hitting him or anything he threw counts)
                {
                    if (Shop.Trait(ItemId.Hammer) && golemHit != 1 && _score == scoreBefore) RunStats.Hurt();
                    _smashLeft = MathF.Max(SwipeTime, _smashCooldown * (1 - Shop.Momentum * (RunStats.Multiplier - 1) / 3f));
                }
            }

            // Boomerang Flail out flying, breaks rocks and fists it passes and bonks the golem once a throw
            if (_flail.Out)
            {
                _flail.Update(dt, _runner.Hand);
                for (int b = _boulders.Count - 1; b >= 0; b--)
                    if (Vector2.Distance(_boulders[b].Pos, _flail.Head) < _boulders[b].Radius + 18 || (Flail.ChainCuts && _flail.ChainDistance(_boulders[b].Pos) < _boulders[b].Radius)) BreakBoulder(b);  // maxed, the chain cuts them too
                if (InArena && !_flail.HitBoss)
                {
                    int hit = _boss.Smash(_flail.Head, 18, 1, FistBroken);
                    if (hit >= 0) { _flail.HitBoss = true; GolemHit(hit); }
                }
            }
            _runner.Update(gameTime);
            Iris.Center = new Vector2(_runner.Bounds.X + _runner.Bounds.Width / 2, _runner.Bounds.Y + _runner.Bounds.Height / 2);  // circle opens on him
            if (_falling) { if (_runner.Position.Y > ScreenManager.GraphicsDevice.Viewport.Height + 150) End(DeathCause.Hole); return; }  // everything holds while he drops off screen, like the caves
            if (Fighting) UpdateAbility(dt);
            float bossDt = _slowLeft > 0 ? dt * Shop.SlowFactor : dt;  // time slow drags the golem down
            if (InArena) _boss.Update(bossDt, _runner, kind => HurtPlayer(BossColor, kind), FistBroken, () => _rollSound.PlaySfx(0.8f, -0.6f, 0f), () => _laserSound.PlaySfx(0.7f, -0.2f, 0f));
            if (_done) return;
            _skinFx.Update(dt, _runner, _runner.GroundY, _smashed);
            if (MiniGolem.Active && !_done)  // buddy runs over and punches the boss when its fist is ready
            {
                int side = _runner.Position.X < _boss.Body.Center.X ? -1 : 1;
                var body = _boss.Body;
                bool low = body.Center.Y + body.Radius > Ground + ArenaDrop - 90;  // only what it can reach from the floor (the bat up by the ceiling took hits before)
                Vector2? boss = InArena && Fighting && !_boss.Hidden && low ? new Vector2(body.Center.X + side * body.Radius * 0.7f, 0) : null;
                if (_pet.Update(dt, new Vector2(_runner.Position.X - _runner.Facing * 30, 0), boss, x => Ground + Stepped(_scroll + x)))
                    GolemHit(_boss.Smash(_boss.Body.Center, _boss.Body.Radius, MiniGolem.Damage, FistBroken));
            }
            if (FlyingPet.Worn != null)  // flies at his shoulder (no diamonds in here), the dragon keeps healing
            {
                _flyer.Update(dt, new Vector2(_runner.Position.X - _runner.Facing * 30, _runner.Bounds.Y - 10), null, _runner.Facing < 0);
                _health = _flyer.Heal(dt, _health, _maxHealth);
            }
            _smashed = false;
            _dust.Update(gameTime);
            _crash.Update(gameTime);
            _gems.Update(gameTime);
            _fx.Update(dt);

            // In the hallway he pushes the camera, running past the middle scrolls it instead (stops once the arena lines up)
            if (!InArena && _runner.Position.X > CameraPush)
            {
                float push = MathF.Min(_runner.Position.X - CameraPush, HallLength - _scroll);
                _scroll += push;
                RunStats.Distance += push;
                _runner.Position -= new Vector2(push, 0);
                for (int b = 0; b < _boulders.Count; b++) _boulders[b] = (_boulders[b].Pos - new Vector2(push, 0), _boulders[b].Radius, _boulders[b].Speed, _boulders[b].Spin);  // they move with the floor too
                _fx.Shift(-push);
            }

            _hurtTime -= dt; _shakeTime -= dt; _mirrorFlash -= dt; _kickLeft = MathF.Max(0, _kickLeft - dt);
            if (Microsoft.Xna.Framework.Input.Keyboard.GetState().IsKeyDown(Microsoft.Xna.Framework.Input.Keys.F3) && !_f3Held) Settings.ShowHitboxes = !Settings.ShowHitboxes;
            _f3Held = Microsoft.Xna.Framework.Input.Keyboard.GetState().IsKeyDown(Microsoft.Xna.Framework.Input.Keys.F3);

            _time += dt;
            _hintTime -= dt;
            UpdateBossGhost(dt);

            // Boulders roll in from the right, faster and more often the closer you get (none once the arena is in view)
            _spawnTimer -= dt;
            if (_spawnTimer <= 0 && _scroll + CameraPush < _lastCover)  // past the last dip it's a breather to the arena
            {
                var (height, radius, speed) = Lanes[RandomHelper.Next(0, Lanes.Length - 1)];
                float rush = 1 + Progress * 0.4f;
                _boulders.Add((new Vector2(ScreenManager.GraphicsDevice.Viewport.Width + radius + 10, Ground - height), radius, speed * rush, 0));
                _boulderTints.Add(Bolders.RockColors[RandomHelper.Next(0, Bolders.RockColors.Length - 1)]);
                _rollSound.PlaySfx(0.35f, -0.8f, 0.7f);
                _spawnTimer = RandomHelper.NextFloat(MathHelper.Lerp(1.8f, 0.9f, Progress), MathHelper.Lerp(2.4f, 1.3f, Progress));
            }

            for (int b = _boulders.Count - 1; b >= 0; b--)
            {
                var (pos, radius, speed, spin) = _boulders[b];
                pos.X -= speed * dt;
                spin -= speed * dt / radius;  // rolls, not slides
                if (radius < 32) pos.Y = Ground - radius - 10 + Stepped(pos.X + _scroll);  // floor ones follow the ground (rolling a bit high so a crouch clears it), up humps and down into dips
                _boulders[b] = (pos, radius, speed, spin);
                if (RandomHelper.Next(0, 1) == 0) _dust.PlaceDust(pos + new Vector2(radius, 0), _boulderTints[b]);  // trails off the back (right side, middle)
                if (pos.X < -radius - 20) { _boulders.RemoveAt(b); _boulderTints.RemoveAt(b); continue; }
                if (_hurtTime <= 0 && !Settings.Invincible && new BoundingCircle(pos, radius * (radius < 32 ? 0.85f : 1f)).CollidesWith(_runner.Bounds))
                {
                    _health -= (Shop.IsEquipped(ItemId.HazardHat) ? Shop.Value(ItemId.HazardHat) * 1.36f : 0.34f) * Shop.DamageTaken;  // hat softens rocks like the caves
                    _hurtTime = 1f; _gotHit = true;
                    Sfx.Play("hurt", 0.7f);
                    RunStats.Hurt();
                    HitStop.Freeze(0.07f);
                    Shake(3.5f, 0.3f);
                    _crashSound.PlaySfx(0.8f, 0f, 0f);
                    _fx.Play(SpriteFx.Kind.Hit, pos, radius / 20f);
                    _boulders.RemoveAt(b); _boulderTints.RemoveAt(b);
                    if (_health <= 0.001f) { End(DeathCause.Rock); return; }
                }
            }

            // Boss is down: a big freeze on the kill, the chime then the victory tune, sparks bursting off it and the screen shaking
            if (InArena && !Flat) Achievements.Unlock("arena");
            if (_boss.Dying)
            {
                if (_winT == 0) { HitStop.Freeze(0.3f); _killSlow = KillSlow; _killFlash = 1; Shake(7f, 0.6f); Kick(_boss.Body.Center, 1.5f); Rumble.Death(); Music.Cut(); Sfx.Play("win_chime", 0.8f, 0f); }  // music cuts out, win chime
                if (_winT < VictoryAt && _winT + dt >= VictoryAt) Music.Play(ScreenManager.Game.Content.Load<Song>("Audio/Music/level_cleared"), 0.05f);  // victory tune once the chime rings out
                _winT += dt;
                if (_winT < 2.4f)
                {
                    if (_shakeTime <= 0) Shake(1.5f, 0.1f);  // low rumble while he crumbles
                    if ((_winSpark -= dt) <= 0)
                    {
                        _winSpark = 0.11f;
                        float a = RandomHelper.NextFloat(0, MathHelper.TwoPi), r = RandomHelper.NextFloat(0, _boss.Body.Radius);
                        var at = _boss.Body.Center + new Vector2(MathF.Cos(a), MathF.Sin(a)) * r;
                        _gems.PlaceCrash(at, Color.White);
                        _crashSound.PlaySfx(0.35f, RandomHelper.NextFloat(-0.3f, 0.3f), 0f);
                    }
                }
            }
            if (_boss.Dead && !_leaving && (_clearTimer += dt) > 0.8f)
            {
                if (!Flat)
                {
                    Achievements.Unlock("golem");
                    Achievements.Add("golems");
                    if (!_gotHit) Achievements.Unlock("flawless");
                }
                else Achievements.Unlock(_cave switch { 0 => "bat", 1 => "dragon", _ => "plant" });
                if (_fightTime < 60) Achievements.Unlock("quick_kill");
                _score += Flat ? 1000 : 2000;
                _leaving = true;
            }
            if (_leaving)
            {
                if (_winT > VictoryAt + VictoryHold) { Iris.Close(); Music.Stop(Iris.CloseTime); }  // the victory tune plays a while, then the circle shuts on him and it fades with it
                if (Iris.Closed && !_done) Win();
            }
        }

        // Golem attacks land here (same damage as a boulder, then the blink so it can't double hit)
        // Bubble sized off him (78 in the caves where he's 58 tall) so it fits however big he's drawn
        private readonly ShieldField _bubbleField = new();  // same field as the golem's shield
        private Vector2 BubbleMiddle() => new(_runner.Bounds.X + _runner.Bounds.Width / 2, _runner.Bounds.Y + _runner.Bounds.Height / 2);
        private float BubbleRadius() => _runner.Bounds.Height * 78f / 58f;
        // One piece of the quake's ice wave, tipped to the floor under it so it hugs the hills
        private void IceAt(float x, int dir)
        {
            float a = dir > 0 ? x : x - IceStep, slope = MathF.Atan2(Stepped(_scroll + a + IceStep) - Stepped(_scroll + a), IceStep);
            _fx.Play(SpriteFx.Kind.IceWave, new Vector2(x, Ground + Stepped(_scroll + x) + 2), IceScale, null, dir < 0, IceSpeed, null, slope, Shop.TallQuake ? 1.45f : 1f);
        }
        private Vector2 RunnerFeet() => new(_runner.Bounds.X + _runner.Bounds.Width / 2, _runner.Bounds.Y + _runner.Bounds.Height);
        private const float IceScale = 1.3f, IceStep = 80 * IceScale, IceSpeed = 11 * 500 / IceStep / 15f;  // quake ice keeps up with the 500px/s wave

        private void BreakBoulder(int b)
        {
            var (pos, radius, _, _) = _boulders[b];
            if (radius < 32) _fx.Play(SpriteFx.Kind.Debris, new Vector2(pos.X, Ground + Stepped(_scroll + pos.X) + 2), radius / 26f, Color.Lerp(_boulderTints[b], Color.White, 0.4f));  // floor ones burst on the floor
            _fx.Play(SpriteFx.Kind.Hit, pos, radius / 20f);
            _crashSound.PlaySfx(0.6f, 0f, 0f);
            _score += RunStats.Points(50);
            RunStats.Rocks++;
            Rumble.RockBreak();
            Kick(_boulders[b].Pos, 0.45f);  // small one like cave rocks
            _boulders.RemoveAt(b); _boulderTints.RemoveAt(b);
        }

        // What a smash on the golem does, 1 hit, 0 bonked off his shield, -1 missed
        private void GolemHit(int hit)
        {
            if (hit == 1)
            {
                _crashSound.PlaySfx(0.8f, -0.3f, 0f);
                Shake(3f, 0.2f);
                Kick(_boss.Body.Center, 0.6f);
                _score += RunStats.Points(100);
                HitStop.Freeze(0.055f);  // a bit longer than a rock, he's the big one
            }
            else if (hit == 0) _notReadySound.PlaySfx(0.7f, -0.4f, 0f);
        }

        private void HurtPlayer(Color tint, string kind = "hit")
        {
            if (kind == "pit" && !_done && !Settings.Invincible) { _runner.Fall(); _falling = true; return; }  // the bat's pits: down he goes, same as a gap in the caves
            if (_hurtTime > 0 || _done || Settings.Invincible) return;
            if (kind == "ground" && Shop.IsEquipped(ItemId.HoverBoots)) return;  // floats over the shockwaves
            Sfx.Play("hurt", 0.7f);
            if (_bubbleLeft > 0 && Shop.Trait(ItemId.BubbleShield)) return;  // maxed bubble: untouchable till it runs out
            if (_bubbleLeft > 0)  // bubble pops instead
            {
                _bubbleLeft = 0; _hurtTime = 0.6f;
                _fx.Play(SpriteFx.Kind.ShieldBreak, BubbleMiddle(), BubbleRadius() / 20f);
                _crashSound.PlaySfx(0.6f, 0.4f, 0f);
                return;
            }
            // Same armor perks as the caves (cave rock hit is 0.25 of health, a spike 0.5, golem hits are a bit harder at 0.34)
            float damage = 0.34f;
            if (kind == "rock" && Shop.IsEquipped(ItemId.HazardHat)) damage = Shop.Value(ItemId.HazardHat) * 1.36f;
            if (kind == "ground" && Shop.IsEquipped(ItemId.CrystalPlate)) damage = Shop.Value(ItemId.CrystalPlate) * 0.68f;
            if (Shop.IsEquipped(ItemId.GolemiteCharm)) damage *= Shop.Value(ItemId.GolemiteCharm);  // mini golem upgrades take a lil off boss hits
            if (damage <= 0) return;
            _health -= damage * Shop.DamageTaken;
            _hurtTime = 1f; _gotHit = true;
            RunStats.Hurt();  // combo is gone
            HitStop.Freeze(0.07f);
            Shake(3.5f, 0.3f);
            _crashSound.PlaySfx(0.8f, 0f, 0f);
            var mid = new Vector2(_runner.Position.X, _runner.Bounds.Y + _runner.Bounds.Height / 2);
            if (kind == "laser") _fx.Play(SpriteFx.Kind.SparkMedium, mid, 1.6f, new Color(255, 120, 90));
            else if (kind == "ground") _fx.Play(SpriteFx.Kind.Ice, mid, 1.4f);
            else _crash.PlaceCrash(mid, tint);  // fists, rocks, walls, spikes
            if (_health <= 0.001f && Shop.IsEquipped(ItemId.PhoenixHeart) && !_revived)  // comes back once, like the caves
            {
                _revived = true; _hurtTime = 1.5f;
                _fx.Play(SpriteFx.Kind.LevelUp, RunnerFeet(), 1.5f * _runner.Bounds.Height / 58f, null, false, 1f, RunnerFeet);  // second life
                _health = MathF.Max(0.05f, _maxHealth * Shop.Value(ItemId.PhoenixHeart));
                return;
            }
            if (_health <= 0.001f) End(kind == "laser" ? DeathCause.Laser : _cave switch { 0 => DeathCause.Bat, 1 => DeathCause.Dragon, 2 => DeathCause.Plant, _ => DeathCause.Golem });
        }

        // Same abilities as the caves, but aimed at the golem
        private void UpdateAbility(float dt)
        {
            if (_abilityStored < _abilityMax && (_abilityLeft -= dt) <= 0) { _abilityStored++; _abilityLeft = _abilityStored < _abilityMax ? _abilityCooldown : 0; }  // refills one at a time
            _bubbleLeft -= dt; _slowLeft -= dt;
            _bubbleField.Update(dt, _bubbleLeft > 0, BubbleMiddle(), _runner.Bounds.Height * 0.8f);
            for (int r = _rockets.Count - 1; r >= 0; r--)
            {
                var (pos, angle) = _rockets[r];
                if (Shop.Level(ItemId.RocketLauncher) >= 2)  // homing, turns toward the golem
                {
                    float want = MathF.Atan2(_boss.Body.Center.Y - pos.Y, _boss.Body.Center.X - pos.X);
                    float diff = MathF.Atan2(MathF.Sin(want - angle), MathF.Cos(want - angle));
                    angle += MathHelper.Clamp(diff, -4f * dt, 4f * dt);
                }
                pos += new Vector2(MathF.Cos(angle), MathF.Sin(angle)) * 700 * dt;
                _rockets[r] = (pos, angle);
                _dust.PlaceDust(pos - new Vector2(MathF.Cos(angle), MathF.Sin(angle)) * 28, new Color(170, 160, 150));  // smoke trail
                int hit = _boss.Smash(pos, 12, 1, FistBroken);  // a plain swing's worth (was 2, too strong on the bosses)
                if (hit >= 0 || pos.X < -40 || pos.X > 900 || pos.Y < -40 || pos.Y > 500)
                {
                    if (hit >= 0) { Sfx.Play("rocket_boom", 0.6f); _fx.Play(SpriteFx.Kind.Boom, pos, 2f, null, false, 1.7f); _crashSound.PlaySfx(0.9f, -0.2f, 0f); Shake(3.5f, 0.2f); if (hit == 1) { _score += RunStats.Points(150); Kick(pos, 0.7f); } }
                    _rockets.RemoveAt(r);
                }
            }
            for (int q = _quakes.Count - 1; q >= 0; q--)
            {
                var (x, dir) = _quakes[q];
                float was = x;
                x += dir * 500 * dt;
                int from = (int)MathF.Floor(was / IceStep), to = (int)MathF.Floor(x / IceStep);
                if (from != to)  // ice spikes run along behind the wave, a new sheet each IceStep
                {
                    float bx = MathF.Max(from, to) * IceStep;
                    IceAt(bx, dir);
                }
                _quakes[q] = (x, dir);
                var body = _boss.Body;
                if (MathF.Abs(x - body.Center.X) < 30 && body.Center.Y + body.Radius > Ground + ArenaDrop - 90)  // rolls into him (not a flier up high)
                {
                    int hit = _boss.Smash(body.Center, 1, 1, FistBroken);
                    if (hit == 1) { _fx.Play(SpriteFx.Kind.Ice, new Vector2(x, Ground + Stepped(_scroll + x) - 20), 1.8f); _score += RunStats.Points(100); Kick(body.Center, 0.7f); }
                    _quakes.RemoveAt(q); continue;
                }
                if (x < -40 || x > 900) _quakes.RemoveAt(q);
            }
            if (_ability == null || _ability == ItemId.Dash || !Controls.IsPressed(PlayerAction.Dash)) return;
            MenuButton.Trigger(AbilityRect);
            if (_abilityStored == 0) { _notReadySound.PlaySfx(0.6f, 0f, 0f); return; }
            switch (_ability)
            {
                case ItemId.PatchUp:
                    if (_health >= _maxHealth) return;
                    _health = MathF.Min(_maxHealth, _health + MathF.Abs(Shop.Value(ItemId.PatchUp)) * _maxHealth);
                    Sfx.Play("heal");
                    _fx.Play(SpriteFx.Kind.Heal, RunnerFeet(), 1.6f, null, false, 1f, RunnerFeet);
                    break;
                case ItemId.BubbleShield:
                    _bubbleLeft = MathF.Abs(Shop.Value(ItemId.BubbleShield));
                    _bubbleSound.PlaySfx(0.7f, 0f, 0f);
                    break;
                case ItemId.TimeSlow:
                    _slowLeft = MathF.Abs(Shop.Value(ItemId.TimeSlow));
                    break;
                case ItemId.RocketLauncher:
                    _rockets.Add((_runner.Muzzle, _runner.Facing > 0 ? 0f : MathF.PI));
                    Sfx.Play("rocket");
                    _runner.ShootTime = Runner.ShootPose;
                    _rollSound.PlaySfx(0.9f, -0.6f, 0f);
                    break;
            }
            _abilityStored--;
            if (_abilityLeft <= 0) _abilityLeft = _abilityCooldown;
        }
        private Vector2 Tray => Hud.TrayAt(ScreenManager.GraphicsDevice.Viewport.Width);
        private Rectangle TrayRect(int i) => new Rectangle((int)Hud.TraySlot(Tray, i).X, (int)Hud.TraySlot(Tray, i).Y, Hud.TrayIcon, Hud.TrayIcon);
        private Rectangle AbilityRect => TrayRect(0);
        private Rectangle SmashRect => TrayRect(1);

        private void FistBroken(Vector2 where)
        {
            _crash.PlaceCrash(where, new Color(150, 140, 130));
            _thudSound.PlaySfx(0.6f, 0.3f, 0f);
            _score += RunStats.Points(50);
            Rumble.RockBreak();
        }

        public override void FocusLost() { if (!_done) ScreenManager.AddScreen(new PauseScreen(this)); }  // tabbed out mid fight

        // Esc / P / Start pauses
        public override void HandleInput(GameTime gameTime, InputState input)
        {
            if (!_done && (input.IsNewKeyOnly(Microsoft.Xna.Framework.Input.Keys.Escape) || input.IsNewKeyPress(Microsoft.Xna.Framework.Input.Keys.P) || input.IsNewButtonPress(Microsoft.Xna.Framework.Input.Buttons.Start)))
                ScreenManager.AddScreen(new PauseScreen(this));
        }

        private void ShowAreaName()
        {
            if (!Flat && !_atBoss) Banner.ShowLair();  // boss names come from the intro's name plate
            if (_swept) Banner.Show("Checkpoint!", Color.Gold, Color.Black, after: true);  // came from the cave, this spot's on the map now
        }

        // Beat him: pay out, save the run, and it's back to the title (the circle opens on him there)
        private void Win()
        {
            _done = true;
            int gems = RunStats.GemsFor(_score);
            Shop.AddGems(gems);
            GameOverScreen.RecordRun(_score, DeathCause.Door);
            if (Settings.TestStart == 0)  // boss down: next cave unlocks and the map points at it
            {
                CaveZones.Beaten[_cave] = true;
                if (CaveZones.AllOpen()) Achievements.Unlock("cartographer");
                CaveZones.Story = Math.Min(_cave + 1, CaveZones.VoidCave);
                CaveZones.Checkpoint = 0;
            }
            SaveSystem.Save();
            TitleScreen.ReopenNext(map: true);
            ExitScreen();
            if (!Flat) ScreenManager.AddScreen(new CreditsScreen());  // golem's the last boss, credits roll before the title comes back
        }

        private void End(DeathCause cause)
        {
            _done = true;
            if (cause != DeathCause.Door) Rumble.Death();
            Shop.AddGems(RunStats.GemsFor(_score));
            ScreenManager.AddScreen(new GameOverScreen(this, _score, cause));
        }

        // Break kick from the caves, the frame shoves and tilts toward the hit then settles
        private const float KickTime = 0.35f;
        private float _kickLeft, _kickStrength = 1f;
        private Vector2 _kickDir;
        // Shake that fades out over its time, scaled by the Screen Shake setting
        private float _shakePower, _shakeLength = 1f;
        private void Shake(float power, float time) { _shakePower = power; _shakeTime = _shakeLength = time; }

        private void Kick(Vector2 toward, float strength)
        {
            _kickStrength = strength;
            var dir = toward - BubbleMiddle();
            _kickDir = dir == Vector2.Zero ? Vector2.UnitX : Vector2.Normalize(dir);
            _kickLeft = KickTime;
        }
        private Matrix KickMatrix(Viewport viewport)
        {
            if (_kickLeft <= 0) return Matrix.Identity;
            float e = MathF.Pow(_kickLeft / KickTime, 3) * _kickStrength * Settings.ShakeAmount;
            var center = new Vector3(viewport.Width / 2f, viewport.Height / 2f, 0);
            return Matrix.CreateTranslation(-center) * Matrix.CreateRotationZ(MathHelper.ToRadians(1.5f) * MathF.Sign(_kickDir.X) * e)
                 * Matrix.CreateTranslation(center + new Vector3(_kickDir * 22f * e, 0));
        }

        public override void Draw(GameTime gameTime)
        {
            var spriteBatch = ScreenManager.SpriteBatch;
            var viewport = ScreenManager.GraphicsDevice.Viewport;
            float jolt = _shakeTime > 0 ? _shakePower * _shakeTime / _shakeLength * Settings.ShakeAmount : 0;
            var shake = Matrix.CreateTranslation(RandomHelper.NextFloat(-jolt, jolt), RandomHelper.NextFloat(-jolt, jolt), 0) * KickMatrix(viewport) * _intro.Zoom();
            spriteBatch.Begin(samplerState: SamplerState.PointClamp, transformMatrix: shake);

            // Grey cave layers with the same parallax as the caves (back wall slow, pillars faster), raised with the floor
            float wallOffset = _scroll * 30f / 260f % _wall.Width, pillarOffset = _scroll * 80f / 260f % _pillars.Width;
            float lift = FloorY - 452f;  // the cave art is drawn for a floor at 452
            spriteBatch.Draw(_pixel, new Rectangle(0, 0, viewport.Width, viewport.Height), CeilingColor * TransitionAlpha);
            for (float x = -wallOffset; x < viewport.Width; x += _wall.Width)
                spriteBatch.Draw(_wall, new Rectangle((int)x, (int)(lift + 60), _wall.Width, viewport.Height - (int)(lift + 60)), Color.White * 0.6f * TransitionAlpha);  // stretched down to the bottom
            for (float x = -pillarOffset; x < viewport.Width; x += _pillars.Width)
                spriteBatch.Draw(_pillars, new Rectangle((int)x, (int)(lift + 60), _pillars.Width, viewport.Height - (int)(lift + 60)), Color.White * TransitionAlpha);

            // No separate lair art, the grey cave just keeps going into the arena
            if (_cave == 0)  // bat arena: a few faint snowflakes drifting down behind everything
            {
                float t = (float)gameTime.TotalGameTime.TotalSeconds;
                for (int i = 0; i < 40; i++)
                {
                    float x = (i * 197.3f + 12 * MathF.Sin(t * 0.7f + i)) % viewport.Width, y = (i * 83.7f + t * (14 + i * 7 % 18)) % ShapeBoss.Floor;
                    int size = i % 3 == 0 ? 2 : 1;
                    spriteBatch.Draw(_pixel, new Rectangle((int)x, (int)y, size, size), Color.White * 0.3f * TransitionAlpha);
                }
            }

            (_boss as ShapeBoss)?.DrawBack(spriteBatch, TransitionAlpha);
            // Floor tiles in thin slices, each slice moved up/down with the floor so the slopes are smooth
            const int Slice = 4;
            for (int sx = 0; sx < viewport.Width; sx += Slice)
            {
                float worldX = sx + _scroll, y = FloorY + Stepped(worldX);
                int id = _boss is Bat && Bat.PitTile(sx) is int pit ? pit : _floor.TileAtLooping(0, _scroll, sx, FloorTile);  // the cave's pit tiles: gap with rounded edges each side
                int inTile = (int)(worldX % Tilemap.TileSize) / Slice * Slice;
                spriteBatch.Draw(_floor.Tileset, new Vector2(sx, y), new Rectangle(id * Tilemap.TileSize + inTile, 0, Slice, Tilemap.TileSize), Color.White * TransitionAlpha);
                spriteBatch.Draw(_pixel, new Rectangle(sx, (int)y + Tilemap.TileSize, Slice, viewport.Height), (id == 11 ? new Color(2, 5, 10) : UnderFloor) * TransitionAlpha);  // the pit keeps going down dark
            }


            _fx.Draw(spriteBatch, TransitionAlpha, true);  // floor effects behind him and the golem
            // Shadows under the boulders, rockets and the flying pet (the bosses draw their own)
            foreach (var (pos, radius, _, _) in _boulders) Hud.DropShadow(spriteBatch, pos.X, Ground + Stepped(pos.X + _scroll), pos.Y + radius, radius * 2.2f, TransitionAlpha);
            foreach (var (pos, angle) in _rockets) Hud.DropShadow(spriteBatch, pos.X - MathF.Cos(angle) * _rocketTexture.Width * 0.65f, Ground + Stepped(pos.X + _scroll), pos.Y + 6, 44, TransitionAlpha);  // pos is the nose
            if (_flyer.Out) Hud.DropShadow(spriteBatch, _flyer.Pos.X, Ground + Stepped(_flyer.Pos.X + _scroll), _flyer.Pos.Y + 12, 34, TransitionAlpha);
            ShapeBoss.View = shake;
            _golem.Sky = _intro.Sky;  // up out of sight till he drops in
            if (Flat || HallLength - _scroll + _golem.X < viewport.Width + 200) _boss.Draw(spriteBatch, TransitionAlpha);

            // Him (blinks while he can't get hurt again)
            _skinFx.Draw(spriteBatch, _pixel, TransitionAlpha);  // skin particles behind him, a lil see-through
            if (MiniGolem.Active) _pet.Draw(spriteBatch, _runner.Bounds.Height, TransitionAlpha, _disc);
            if (FlyingPet.Worn != null) _flyer.Draw(spriteBatch, _runner.Bounds.Height, TransitionAlpha);
            if (!Flat) spriteBatch.Draw(_lantern, LanternHandle(), null, Color.White * TransitionAlpha, LanternSwing, new Vector2(_lantern.Width / 2f, 0), LanternScale, SpriteEffects.None, 0f);  // drawn first so he covers part of it
            if (_hurtTime <= 0 || Settings.CalmFlash || (int)(_hurtTime * 10) % 2 == 0)  // reduce flashing: no blink, a steady fade instead
            {
                float up = MathHelper.Clamp((_runner.GroundY - _runner.Position.Y) / 300f, 0, 1), sw = 56 * (1 - up * 0.5f), sh = 10 * (1 - up * 0.5f);
                spriteBatch.Draw(_disc, new Vector2(_runner.Bounds.X + _runner.Bounds.Width / 2, _runner.GroundY - 3), null, Color.Black * 0.5f * (1 - up * 0.7f) * TransitionAlpha, 0f, new Vector2(_disc.Width / 2f), new Vector2(sw / _disc.Width, sh / _disc.Height), SpriteEffects.None, 0f);  // his shadow, shrinks as he jumps
                _skinFx.DrawBehind(spriteBatch, _runner, TransitionAlpha);
                _runner.Color = (_mirrorFlash > 0 ? new Color(120, 210, 255) : Color.White) * (Settings.CalmFlash && _hurtTime > 0 ? 0.6f : 1f) * TransitionAlpha;  // laser blue while the helm is bouncing it
                _runner.Draw(_done ? new GameTime() : gameTime, spriteBatch);
            }

            // Health bar over his head while he's hurt, same as the caves (green to red, longer with the Miner's Vest)
            if (_health < _maxHealth && _health > 0)
            {
                int hbW = (int)(60 * _maxHealth), hbX = (int)(_runner.Bounds.X + _runner.Bounds.Width / 2 - hbW / 2f), hbY = (int)_runner.Bounds.Y - 16;
                spriteBatch.Draw(_pixel, new Rectangle(hbX - 2, hbY - 2, hbW + 4, 9), Color.Black * 0.7f * (1 - _intro.In) * TransitionAlpha);
                spriteBatch.Draw(_pixel, new Rectangle(hbX, hbY, (int)(hbW * _health / _maxHealth), 5), Color.Lerp(Color.Red, Color.LimeGreen, _health / _maxHealth) * (1 - _intro.In) * TransitionAlpha);
            }
            foreach (var (pos, angle) in _rockets)  // same look as the caves, nose first
                spriteBatch.Draw(_rocketTexture, pos, null, Color.White * TransitionAlpha, angle, new Vector2(_rocketTexture.Width, _rocketTexture.Height / 2f), 1.3f, SpriteEffects.None, 0f);

            // Smash range ring around his head like the caves (dim while recharging, fades up when ready)
            if (Fighting && _weapon != null && _weapon != ItemId.BoomerangFlail && Settings.SmashRingOpacity > 0 && !Settings.Rocky)
            {
                float target = _smashLeft > 0 ? 0.15f : 1f;
                _ringAlpha = target < _ringAlpha ? target : MathHelper.Min(target, _ringAlpha + (float)gameTime.ElapsedGameTime.TotalSeconds * 1.5f);
                var head = SmashPoint();
                float reach = _weapon switch { ItemId.Pickaxe => Shop.PickReach, ItemId.QuakeHammer => 120f, ItemId.Hammer => Shop.HammerReach, _ => 80f };
                new Swing(_weapon, head, reach, _runner.GroundY - head.Y, _runner.Facing).Draw(spriteBatch, _pixel, Color.White * _ringAlpha * Settings.SmashRingOpacity * TransitionAlpha);  // the swing's actual hit area
            }
            if (_golem.ShowHitboxes)  // his own hitbox in green
            {
                var hb = _runner.Bounds;
                spriteBatch.Draw(_pixel, new Rectangle((int)hb.X, (int)hb.Y, (int)hb.Width, 2), Color.Lime); spriteBatch.Draw(_pixel, new Rectangle((int)hb.X, (int)(hb.Y + hb.Height) - 2, (int)hb.Width, 2), Color.Lime);
                spriteBatch.Draw(_pixel, new Rectangle((int)hb.X, (int)hb.Y, 2, (int)hb.Height), Color.Lime); spriteBatch.Draw(_pixel, new Rectangle((int)(hb.X + hb.Width) - 2, (int)hb.Y, 2, (int)hb.Height), Color.Lime);
            }
            _bubbleField.Draw(spriteBatch, _golem.Glow, _pixel, _bubbleLeft > 0 && (_bubbleLeft > 1 || (int)(_bubbleLeft * 8) % 2 == 0), BubbleMiddle(), _runner.Bounds.Height * 0.8f, false, TransitionAlpha);  // blinks when it's about to run out

            // Boulders, the boulder sprite spun as they roll (the high ones too)
            for (int b = 0; b < _boulders.Count; b++)
            {
                var (pos, radius, _, spin) = _boulders[b];
                spriteBatch.Draw(_boulder, pos, null, _boulderTints[b] * TransitionAlpha, spin, new Vector2(_boulder.Width / 2f, _boulder.Height / 2f), radius * 2 / _boulder.Width, SpriteEffects.None, 0f);
            }
            _fx.Draw(spriteBatch, TransitionAlpha, false);  // hits and booms on top
            if (InArena && Fighting && !_boss.Dying && !_boss.Roaring && _boss is ShapeBoss { Open: true } && (_boss is not Plant || _weapon == ItemId.Pickaxe))  // only while it's stunned
                DrawTarget(spriteBatch, _boss.Body.Center, _boss.Body.Radius, (float)gameTime.TotalGameTime.TotalSeconds);
            if (_swipeLeft > 0) DrawSwipe(spriteBatch);
            _flail.Draw(spriteBatch, _pixel, TransitionAlpha);
            spriteBatch.End();
            _dust.TransformMatrix = shake;
            _dust.Draw(gameTime);
            _crash.TransformMatrix = shake;
            _crash.Draw(gameTime);
            _gems.TransformMatrix = shake;
            _gems.Draw(gameTime);

            // Hallway: dark but for his lantern like the caves, lifting as the arena opens up
            float dark = HallDark;
            if (dark > 0.01f)
            {
                var flame = LanternHandle() + new Vector2(-MathF.Sin(LanternSwing), MathF.Cos(LanternSwing)) * 26 * LanternScale;
                spriteBatch.Begin(transformMatrix: shake);
                Hud.Darkness(spriteBatch, _pixel, flame, GameplayScreen.LightWidth * 1.15f, GameplayScreen.LightRadius * 1.15f, new Color(4, 8, 24) * dark * TransitionAlpha);
                spriteBatch.End();
                spriteBatch.Begin(blendState: BlendState.Additive, transformMatrix: shake);  // warm flickering halo around the flame
                float glow = (0.85f + 0.1f * MathF.Sin(_time * 13) + 0.05f * MathF.Sin(_time * 29)) * dark / 0.55f * TransitionAlpha;
                spriteBatch.Draw(_golem.Glow, flame, null, new Color(255, 150, 50) * 0.6f * glow, 0f, new Vector2(8), 14f, SpriteEffects.None, 0f);
                spriteBatch.Draw(_golem.Glow, flame, null, new Color(255, 190, 90) * glow, 0f, new Vector2(8), 6f, SpriteEffects.None, 0f);
                spriteBatch.Draw(_golem.Glow, flame, null, new Color(255, 235, 150) * glow, 0f, new Vector2(8), 2.5f, SpriteEffects.None, 0f);
                spriteBatch.End();
            }

            // Cut the top and bottom off so the passage is a narrow band (HUD sits on the top bar)
            spriteBatch.Begin();
            // Ceiling and floor bars in thin slices that ramp open with the floor, rock tiles (flipped) along the ceiling edge
            for (int sx = 0; sx < viewport.Width; sx += 4)
            {
                float open = Opening(sx + _scroll);
                int top = (int)MathHelper.Lerp(BandTop, FightCeiling, open), bottom = (int)MathHelper.Lerp(BandBottom, viewport.Height, open);
                spriteBatch.Draw(_pixel, new Rectangle(sx, 0, 4, top), Color.Black * TransitionAlpha);
                {
                    int id = _floor.TileAtLooping(0, _scroll, sx, FloorTile);
                    int inTile = (int)((sx + _scroll) % Tilemap.TileSize) / 4 * 4;
                    spriteBatch.Draw(_floor.Tileset, new Vector2(sx, top - Tilemap.TileSize + 8), new Rectangle(id * Tilemap.TileSize + inTile, 0, 4, Tilemap.TileSize), new Color(85, 85, 92) * TransitionAlpha, 0f, Vector2.Zero, 1f, SpriteEffects.FlipVertically, 0f);  // darker than the floor so they don't match
                }
                spriteBatch.Draw(_pixel, new Rectangle(sx, bottom, 4, viewport.Height - bottom), Color.Black * TransitionAlpha);
            }
            spriteBatch.End();

            // HUD, score, health and how close the arena is
            spriteBatch.Begin();
            if (_killFlash > 0) spriteBatch.Draw(_pixel, new Rectangle(0, 0, viewport.Width, viewport.Height), Color.White * _killFlash * (Settings.CalmFlash ? 0.15f : 0.7f) * TransitionAlpha);  // kill flash over the room, under the HUD
            float hud = (1 - _intro.In) * TransitionAlpha;  // the rest of the HUD's gone while an intro plays, fades back as it pulls out
            var big = ScreenManager.BigFont;
            // no score or gems in the hall and boss fight, nothing to look at but him
            if (!InArena) RunStats.DrawCombo(spriteBatch, big, _pixel, 175, 20, hud);  // top left like the caves (no score here), hidden for the boss fight
            bool showSmash = _weapon != null && Opening(_runner.Position.X + _scroll) > 0.99f;
            if (showSmash || Fighting && _abilityIcon != null) Hud.DrawTray(spriteBatch, Tray, hud);
            if (showSmash)  // shows up once the weapon is back
            {
                var iconPos = SmashRect.Location.ToVector2();
                float iconScale = Hud.TrayIcon / (float)_smashIcon.Width, ready = _smashCooldown > 0 ? 1 - _smashLeft / _smashCooldown : 1;
                int fillH = (int)(_smashIcon.Height * ready);
                var sq = MenuButton.Squash(SmashRect, false);
                var sqScale = new Vector2(sq.Width / (float)_smashIcon.Width, sq.Height / (float)_smashIcon.Height);
                spriteBatch.Draw(_smashIcon, sq.Location.ToVector2(), null, Color.White * 0.3f * hud, 0f, Vector2.Zero, sqScale, SpriteEffects.None, 0f);
                spriteBatch.Draw(_smashIcon, sq.Location.ToVector2() + new Vector2(0, (_smashIcon.Height - fillH) * sqScale.Y), new Rectangle(0, _smashIcon.Height - fillH, _smashIcon.Width, fillH), Color.White * hud, 0f, Vector2.Zero, sqScale, SpriteEffects.None, 0f);
                Hud.ChargeBar(spriteBatch, _pixel, Hud.TrayBar(iconPos), ready >= 1 ? 1 : 0, 1, ready, hud);
                Hud.CornerKey(spriteBatch, ScreenManager.MenuFont, Controls.Label(PlayerAction.Smash), sq, hud);
            }

            if (Fighting && _abilityIcon != null)
            {
                float ready = _ability == ItemId.Dash ? (_runner.DashCooldown > 0 ? 1 - _runner.DashCooldownLeft / _runner.DashCooldown : 1) : _abilityStored > 0 ? 1 : 1 - _abilityLeft / _abilityCooldown;
                var sq = MenuButton.Squash(AbilityRect, false);
                int fillH = (int)(_abilityIcon.Height * ready);
                var sc = new Vector2(sq.Width / (float)_abilityIcon.Width, sq.Height / (float)_abilityIcon.Height);
                spriteBatch.Draw(_abilityIcon, sq.Location.ToVector2(), null, Color.White * 0.3f * hud, 0f, Vector2.Zero, sc, SpriteEffects.None, 0f);
                spriteBatch.Draw(_abilityIcon, sq.Location.ToVector2() + new Vector2(0, (_abilityIcon.Height - fillH) * sc.Y), new Rectangle(0, _abilityIcon.Height - fillH, _abilityIcon.Width, fillH), Color.White * hud, 0f, Vector2.Zero, sc, SpriteEffects.None, 0f);
                bool dash = _ability == ItemId.Dash;
                Hud.ChargeBar(spriteBatch, _pixel, Hud.TrayBar(AbilityRect.Location.ToVector2()), dash ? _runner.DashStored : _abilityStored, dash ? Runner.DashMax : _abilityMax, dash ? _runner.DashRefill : 1 - _abilityLeft / _abilityCooldown, hud);
                Hud.CornerKey(spriteBatch, ScreenManager.MenuFont, Controls.Label(PlayerAction.Dash), sq, hud);
            }

            // Crouch hint along the bottom for the first half of the hallway, fades out as you pass the middle
            _hintTime = InArena ? 0 : MathHelper.Clamp((0.5f - Progress) / 0.1f, 0, 1);
            if (_hintTime > 0 && !Settings.Rocky)
            {
                float fade = _hintTime * 0.8f;
                Hud.KeyLine(spriteBatch, ScreenManager.MenuFont, "Hold", Controls.Label(PlayerAction.Smash), "to crouch", new Vector2(viewport.Width / 2, viewport.Height - 44), 0.45f, Color.White, fade * hud);
            }
            _intro.DrawBars(spriteBatch, _pixel, FightCeiling + 8, TransitionAlpha);  // letterbox over everything but the boss bar and its name plate (+8 = the ceiling rock tiles hang that far down)
            // How far to the arena, a bar across the top
            // Rounded bar with a glow, how close the arena is, then the golem's health once you're in
            // Boss fight: a fat health bar with his head on the end
            float barOpen = InArena ? _intro.BarOpen : 1;  // the boss bar's hidden till the intro pops it open (beside the boss, then it flies up here)
            var barHome = new Rectangle(viewport.Width / 2 - (InArena ? 180 : 135), InArena ? 20 : 12, InArena ? 320 : 270, InArena ? 20 : 10);
            var barRect = InArena ? _intro.BarRect(barHome) : barHome;
            float boing = InArena ? _intro.BarBounce : 1;  // springs tall when the intro's fill tops out
            int barW = (int)(barRect.Width * barOpen), barH = (int)(barRect.Height * boing), barX = barRect.X, barY = barRect.Y - (barH - barRect.Height) / 2;  // opens out from its left end
            float barFill = InArena ? _intro.BarFill(_boss.BarFill) : Progress;
            bool immune = InArena && (_boss.Immune || _boss.Roaring) && _intro.In <= 0;  // not during an intro
            var barColor = InArena ? (immune ? Golem.Vein : Color.Lerp(Color.Red, Color.LimeGreen, barFill)) : new Color(110, 190, 110);  // green to red like yours, cyan while shielded
            if (barOpen > 0) Hud.Bar(spriteBatch, new Rectangle(barX, barY, barW, barH), barFill, barColor, (float)gameTime.TotalGameTime.TotalSeconds, TransitionAlpha, InArena ? _intro.BarLead(BossGhost()) : 0);
            if (InArena && _intro.Tip > 0 && barFill > 0)  // cream tip on the front of the fill as it flows in
                spriteBatch.Draw(_pixel, new Rectangle(barX + Math.Max(barH, (int)(barW * barFill)) - 6, barY + 2, 5, barH - 4), BossIntro.Cream * _intro.Tip * TransitionAlpha);
            if (immune && barOpen >= 1)  // can't be hurt right now: white glow over the bar and it says so
            {
                float pulse = 0.45f + 0.15f * MathF.Sin((float)gameTime.TotalGameTime.TotalSeconds * 6);
                Hud.Glow(spriteBatch, new Vector2(barX + barW / 2f, barY + barH / 2f), new Vector2(barW + 30, barH * 2.6f), Color.White * pulse * TransitionAlpha);
                var size = ScreenManager.MenuFont.MeasureString("IMMUNE") * 0.42f;
                Hud.PopText(spriteBatch, ScreenManager.MenuFont, "IMMUNE", new Vector2(barX + barW / 2f, barY + barH / 2f + 1) - size / 2, Color.White, 0.42f, TransitionAlpha);
            }
            if (InArena && Flat && barOpen >= 1)  // placeholder head: a dot in the boss's color
            {
                var head = new Rectangle(barX + barW + 14, barY + barH / 2 - 16, 32, 32);
                Hud.Glow(spriteBatch, head.Center.ToVector2(), new Vector2(80, 64), barColor * 0.35f * TransitionAlpha);
                if (_boss is not ShapeBoss icon || !icon.DrawIcon(spriteBatch, head.Center.ToVector2(), TransitionAlpha))
                {
                    Hud.Pill(spriteBatch, new Rectangle(head.X - 2, head.Y - 2, head.Width + 4, head.Height + 4), Color.Black * 0.8f * TransitionAlpha);
                    Hud.Pill(spriteBatch, head, (_boss.Immune ? Golem.VeinLight : BossColor) * TransitionAlpha);
                }
            }
            else if (InArena && barOpen >= 1)
            {
                // his head and shoulders cut out of frame 0, flinches when hit, glows blue while he can't be hurt
                var head = new Rectangle(36, 23, 30, 20);
                var at = new Vector2(barX + barW + 10, (int)(barY + barH / 2f - 24));
                var tint = _boss.Immune ? Golem.VeinLight : Color.White;
                Hud.Glow(spriteBatch, at + new Vector2(33, 24), new Vector2(90, 70), barColor * 0.35f * TransitionAlpha);
                spriteBatch.End();
                spriteBatch.Begin(samplerState: SamplerState.PointClamp);  // pixel art stays sharp (the HUD batch smooths)
                foreach (var o in new[] { new Vector2(-2, 0), new Vector2(2, 0), new Vector2(0, -2), new Vector2(0, 2) })  // dark outline so he pops off the cave
                    spriteBatch.Draw(_golem.Enraged ? _golemRageArt : _golemArt, at + o, head, Color.Black * 0.8f * TransitionAlpha, 0f, Vector2.Zero, 2f, SpriteEffects.FlipHorizontally, 0f);
                spriteBatch.Draw(_golem.Enraged ? _golemRageArt : _golemArt, at, head, tint * TransitionAlpha, 0f, Vector2.Zero, 2f, SpriteEffects.FlipHorizontally, 0f);
                spriteBatch.End();
                spriteBatch.Begin();
            }
            else if (!InArena) spriteBatch.Draw(_skull, new Vector2(barX + barW + 6, barY + 5 - 10.5f), null, Color.White * TransitionAlpha, 0f, Vector2.Zero, 3f, SpriteEffects.None, 0f);  // the lair
            _intro.DrawName(spriteBatch, _pixel, TransitionAlpha);
            Banner.Draw(spriteBatch, hud);
            RunStats.DrawCountdown(spriteBatch, big, TransitionAlpha);
            spriteBatch.End();
            if (Sweeping) GameplayScreen.DrawSweepWall(spriteBatch, _pixel, _golem.WallTexture, _sweep, 1f);  // over everything, it covered the cave (does its own Begin/End)
        }
    }
}
