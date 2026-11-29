using System.Linq;
using CollisionExercise.Collisions;
using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Audio;
using Microsoft.Xna.Framework.Content;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using Microsoft.Xna.Framework.Media;
using Runner_Game.StateManagement;

namespace Runner_Game.Screens
{
    /// <summary>
    /// The actual game (pushed on top of the title screen)
    /// </summary>
    public partial class GameplayScreen : GameScreen
    {
        private ContentManager _content;

        // The Player
        private Runner _runner;


        // Audio Handling for the game
        private Song _runnerMusic;
        // Each cave's song, blue / ember / moss
        private static readonly string[] CaveSongs = { "court_death", "cave_level_loop", "dripping_dangers" };
        public static string CaveSong(int zone) => "Audio/Music/" + CaveSongs[CaveZones.Kind(Math.Max(0, zone))];  // endless colors use their story cave's song
        private SoundEffect _crashSound;
        private SoundEffect _swingSound;   // whoosh on every hammer swing, hit or miss
        private SoundEffect _laserChargeSound, _laserFireSound, _wallWarningSound;

        // Makes multiple bolders
        private List<Bolders> _bolders = new();

        // Rocks drop anywhere across the screen between these X positions
        private const float RockMinX = 80f;
        private const float RockMaxX = 774f;
        private float _spawnTimer;

        // Crystal spikes stuck in the floor that slide in from the right (jump over them)
        private Texture2D _spikeTexture;
        private Texture2D _wallTexture;
        private Texture2D _hammerTexture, _iceHammerTexture;
        private readonly Flail _flail = new();  // Boomerang Flail, out flying after a throw

        // Dash cooldown icon (top right)
        private Texture2D _dashIcon;
        private Texture2D _smashIcon;

        // How visible the smash range ring is (0 turns it off), set in the settings menu
        private static float SmashRingOpacity => Settings.SmashRingOpacity;

        // F1 shows the hit boxes (for checking unfair hits)

        // The lantern he carries swings as he runs and drops embers (Makes him way easier to see)
        private Texture2D _lanternTexture;
        private Texture2D _glowTexture;
        private SparkParticleSystem _embers;
        private float _lanternTime;
        private Texture2D _pixel;
        private readonly List<(float X, bool IsWall)> _spikes = new();  // X of each obstacle and whether it's a breakable wall or a crystal spike
        private float _spikeTimer = 4f;                   // seconds until the next one
        private const float SpikeSpeed = 260f;            // same as the floor so they look stuck in it
        private const float SpikeBottom = 471f;           // floor line where his feet touch
        private static readonly Rectangle SpikeSource = new Rectangle(27, 0, 74, 80); // top of the crystal (the rest is "in the floor")
        private const float WallWarningDistance = 267f;   // how far off screen walls start (about 0.8s of ! warning at 260px/s)
        private const float WallReach = 80f;              // how close the wall has to be for the smash to hit it
        private float _swipeReach = WallReach;            // the swipe keeps the reach it was swung with
        private float SmashCooldown;                      // seconds between smashes, from the equipped weapon (a missed smash still uses it)

        // Gear from the Gear screen, one weapon, one ability and one armor
        private ItemId? _weapon, _ability, _armor;  // null = nothing in that slot
        private Texture2D _weaponIcon, _abilityIcon;
        private float _abilityCooldown, _abilityCooldownLeft;  // abilities other than Dash keep their own cooldown here (time till the next charge)
        private int _abilityStored = 1, _abilityMax = 1;      // charges ready / how many it holds (maxed Rocket Launcher holds 2)
        private readonly MiniGolem _pet = new();              // Golemite Charm buddy
        private float _bubbleLeft;                        // Bubble Shield is up
        private float _slowLeft;                          // Time Slow is running
        private float _safeTime;                          // can't be touched at all (bubble just popped or Phoenix Heart saved you)
        private bool _revived;                            // Phoenix Heart only works once a run
        private readonly List<float> _quakes = new();     // X of each Quake Hammer shockwave sliding along the floor
        private bool _pounding;                           // Quake Hammer ground pound on its way down
        private readonly List<(Vector2 Pos, float Angle)> _rockets = new();  // rockets and the way they point, flying right (placeholder look till the art is in)
        private const float QuakeSpeed = 520f;
        private const float RocketSpeed = 700f;
        private const int SpikePoints = 25;
        // Gemstones, breakable crystals on the floor (and hanging from the roof in the middle cave)
        private readonly List<(float X, bool Top, Color Tint, float Tip)> _gems = new();  // Tip = how far down a hanging one reaches (bigger gem = lower)
        private float _gemTimer = 10f;
        private const int GemPoints = 75;
        private const float GemDamage = 0.35f;
        private const float GemTipMin = 120f, GemTipMax = 185f;  // how far down a hanging gem reaches (his head gets to ~165 at the top of a jump, so the big ones block a full jump)
        private const float GemBuried = 0.3f;              // this much of the gem is up past the top of the screen so the curved rocky top looks stuck in the roof
        private Texture2D _gemTexture, _diamondTexture;
        private Texture2D[] _gemZones;  // gem spike recolored per cave
        private Gem3D _gem3D;  // the diamond pickups are real 3D gems
        // Diamonds to grab, they come in little patterns
        private readonly List<Vector2> _diamonds = new();
        private readonly List<(Vector2 Pos, float Age)> _coinPops = new();  // pixel +1 that floats up off a grabbed diamond
        private const float CoinPopLife = 0.6f;
        private static readonly string[] PlusOne = { ".....X.", ".X..XX.", "XXX..X.", ".X...X.", "....XXX" };  // 7x5 pixel "+1"
        private float _diamondTimer = 4f;
        private const int DiamondPoints = 10;
        private SoundEffect _pickupSound;
        // Drill cracks whatever is in front of it, it breaks once this hits 1
        private float _drillProgress;
        private (int Kind, int Index) _drillLast = (-1, -1);
        private const float DrillReach = 110f;
        private float _mirrorFlash;                       // the bounced laser shooting right off the Mirror Helm
        private SoundEffect _shockwaveSound, _bubbleSound, _reviveSound, _timeSlowSound;
        private SoundEffectInstance _drillLoop;
        private Texture2D _disc;
        private Texture2D _pickaxeTexture;
        private Texture2D _golemSheet, _turretTexture, _beamTexture;  // ceiling turret fires the laser, golem head is for the no-laser sign                // swung instead of the hammer when the pickaxe is on                          // soft filled circle for the bubble
        private float _fuel, _fuelMax;                    // Drill fuel, empty = overheated till it's full again
        private bool _overheated;
        private bool _hovering;                           // Hover Boots over a hole right now
        private float _reviveGlow;                        // golden glow after the Phoenix Heart kicks in

        // Bar fill + rising pluses on any heal: bar grows to a pale ghost of the new health over 0.4s, flashes, mint + signs float up
        private const float HealFillTime = 0.4f, HealFlashTime = 0.15f, PlusLife = 0.9f;
        private float _healFrom, _healFill, _healFlash;
        private readonly List<(Vector2 Pos, float Age)> _pluses = new();
        // Same thing for damage: the bar drops right away and a pale ghost of the old health drains down to it
        private float _dmgFrom, _dmgFill;
        private float DamageGhost() { float t = 1 - _dmgFill / HealFillTime; return MathHelper.Lerp(_dmgFrom, _health, 1 - (1 - t) * (1 - t)); }
        private static readonly Color Mint = new(150, 255, 200);

        private readonly ShieldField _bubbleField = new();  // Bubble Shield looks like the golem's shield
        private Vector2 RunnerMiddle() => new(_runner.Bounds.X + _runner.Bounds.Width / 2, _runner.Bounds.Y + _runner.Bounds.Height / 2);
        private Vector2 RunnerFeet() => new(_runner.Bounds.X + _runner.Bounds.Width / 2, _runner.Bounds.Y + _runner.Bounds.Height);

        private void Heal(float newHealth, bool glow = true)
        {
            _healFrom = _healFill > 0 ? ShownHealth() : _health;  // a heal mid-fill keeps going from where the bar is
            _health = newHealth;
            _healFill = HealFillTime;
            if (glow) _fx.Play(SpriteFx.Kind.Heal, RunnerFeet(), 1.6f, null, false, 1f, RunnerFeet);
            var middle = new Vector2(_runner.Bounds.X + _runner.Bounds.Width / 2, _runner.Bounds.Y + _runner.Bounds.Height / 2);
            for (int k = 0; k < 8; k++)
            {
                float a = k * MathHelper.TwoPi / 8 + RandomHelper.NextFloat(-0.3f, 0.3f);  // spread evenly around him
                _pluses.Add((middle + new Vector2(MathF.Cos(a) * 40, MathF.Sin(a) * 55), -k * 0.04f));  // little stagger
            }
        }

        // Health the bar shows right now (eases from the old value up to the new one while filling)
        private float ShownHealth()
        {
            float t = 1 - _healFill / HealFillTime;
            return MathHelper.Lerp(_healFrom, _health, 1 - (1 - t) * (1 - t));
        }
        private Vector2 _mirrorFrom;
        private float _mirrorTime, _mirrorAngle;          // how long the bounce beam lasts, and its aim (max level only)
        private float _smashCooldownLeft;
        private bool _smashPressed;                       // set in HandleInput, used in the next Update

        // Swipe drawn when he smashes, an arc that sweeps down in front of him then fades
        private const float SwipeTime = 0.2f;     // how long the swipe lasts
        // ice_hammer.png: handle end at (1, 92), head middle about 107px away at 33 degrees up
        public static readonly Vector2 IceGrip = new(1, 92);
        public const float IceArtAngle = 33f, IceArtLength = 107f;
        private float SwipeLength => _weapon == ItemId.QuakeHammer ? 0.35f : SwipeTime;  // the big swing around him is a lil slower
        private float _swipeLeft;

        // Difficulty ramps up from 0 to 1 over the first RampTime seconds so the start is chill and it gets crazy later
        private const float RampTime = CaveZones.ZoneLength * 3;  // ramps across all 3 caves, peaks at the end of green (blue easy, orange medium, green is the real struggle)
        private float Difficulty => MathHelper.Clamp(_scrollTime / RampTime, 0, 1);
        private float SpawnInterval => MathHelper.Lerp(2.6f, 1.2f, Difficulty);  // seconds between rocks
        private const float WallStartTime = 12f;          // just spikes at first, walls come in after this
        private bool _seenWall;                           // has this run had its first wall yet
        private const float GapStartTime = 20f;           // floor holes stay filled in until this

        // Bool for ending the game
        private bool _isGameOver;

        // Health (walls kill you, spikes take half and rocks take a quarter)
        private const float RockDamage = 0.25f;
        private const float SpikeDamage = 0.5f;
        private float _maxHealth;
        private float _health;
        private float _hurtTime;       // can't be hurt again until this runs out (he blinks)
        private float _flashTime;      // red flash right after a hit
        private float _flashStrength;  // bigger hits flash redder
        private static readonly Color PlayerTint = new Color(185, 205, 255); // a light blue so he matches the cave but still stands out

        // Points from smashing (replaces the run timer)
        private int _score;
        private const int BoulderPoints = 100;            // falling rocks are harder to time
        private const int WallPoints = 50;

        // Paralax Scrolling for the Inside Cave
        private static readonly (string Name, float Speed, float Y, float Shift, Color Tint)[] CaveLayerInfo =
        {
            ("Images/Cave/cave_wall", 30f, 0f, 0f, Color.White * 0.6f),
            ("Images/Cave/cave_pillars", 50f, -40f, 700f, new Color(105, 110, 125)),  // back row, darker and slower
            ("Images/Cave/cave_pillars", 80f, -52f, 0f, Color.White), // pulled up so the ceiling touches the top of the screen
        };
        private Texture2D[] _caveLayers;

        // Zone colored copies (blue, orange, green) of everything that changes color deeper in. Boulders keep their color
        private Texture2D[][] _caveLayerZones;
        private Texture2D[] _floorZones, _wallZones, _spikeZones;

        // The floor is a tilemap now (cut from the old floor art) so it can have gaps in it
        private Tilemap _floor;
        private const float FloorDrawDrop = 4f;           // the tile art sits a few px under where he actually stands
        private const float FloorY = 452f;                // top of the floor tiles, same spot the old floor art sat
        private const int GapTile = 11;
        private bool _falling;                            // fell in a gap, he's a goner
        private float FloorScroll => SpikeSpeed * Travelled(_scrollTime);
        private float _scrollStep;  // how far the world slid this frame, everything that scrolls moves by this  // the world speeds up, so the floor runs ahead of the clock

        // The golem's head pokes down from the ceiling, slides after him with a thin aim line, then ZAP straight down
        private readonly List<(float X, float Time, bool Bounced)> _lasers = new();  // Bounced = it already hit the Mirror Helm
        private float _laserTimer = 30f;                  // first one well into the run
        private const float LaserFollowSpeed = 140f;      // how fast the warning line slides after him (slower than he runs so you can outrun it)
        private const float LaserWarn = 1f;               // how long the warning line shows
        private const float LaserFire = 0.45f;            // how long the beam is on
        private const float LaserWidth = 18f;
        private const float TurretSlide = 0.25f;           // seconds for the turret to drop in and pull back out
        private const int TurretBottom = 40;               // where the beam comes out of the turret art
        private static readonly Rectangle HeadSource = new(36, 23, 30, 20);  // golem head in his first frame (the no-laser sign)

        // The turret's nozzle: it drops out of the roof, fires straight down, then goes back up the way it came
        private Vector2 LaserEye(float x, float time)
        {
            float drop = MathF.Min(1, time / TurretSlide);
            float lift = MathHelper.Clamp((time - LaserWarn - LaserFire) / TurretSlide, 0, 1);
            float hidden = MathF.Max((1 - drop) * (1 - drop), lift * lift);  // eases in so it settles
            return new Vector2(x, TurretBottom - _turretTexture.Height * hidden);
        }
        private const float LaserDamage = 0.5f;

        // How long the cave has been scrolling (stops when he crashes)
        private float _scrollTime;
        // End of the level, obstacles stop, the door slides in and stops in the middle, then he walks in (boss arena goes behind it later)
        private const float EndTime = CaveZones.ZoneLength * 3;
        private const float ClearTime = 7f;               // nothing new spawns this long before the door so the screen is empty
        private const int DoorClearBonus = 500;
        private int _endPhase;                            // 0 running, 1 clearing, 2 door sliding in, 3 walking to it, 4 asking if ready, 5 rumbling, 6 opening, 7 walking in, 8 done
        private const float RumbleTime = 1.4f;            // door + screen shake before it starts opening
        private const float RattleTime = 0.25f;           // last bit of the rumble the door rocks +-6 degrees
        private const float StarLife = 0.6f;
        private readonly List<(Vector2 Pos, Vector2 Vel, float Age)> _stars = new();  // burst when the door flies open
        private const float DoorFrameTime = 0.08f;        // closed, half open, open, it bursts once the shaking stops
        private int _bannerZone = -1;                     // which cave name banner showed last
        private float _scrollSpeed = 1f;                  // slows to 0 as the door rolls into the middle
        private float _doorX, _doorStartX, _endTimer;
        private float _noGapFrom = float.MaxValue;        // floor past here has no holes (so the door area is solid)
        private Texture2D _doorTexture, _floorDecor;
        private static readonly Color[] PitTints = { new(140, 195, 255), new(255, 135, 80), new(140, 230, 110) };  // pit spikes: icy blue, ember red, moss green
        private static readonly Color[] DecorTints = { new(185, 200, 235), new(230, 185, 150), new(170, 215, 160) };  // blue, orange, green caves
        private Texture2D _rocketTexture;                 // foam rocket from the Kenney Blaster Kit (CC0)                   // 6 frames, closed -> lit -> opening -> open
        private float _startScroll;                       // floor scroll the run started at (later caves start further in)

        // Lets add some "Screen" shake
        private float _shakeTime;
        private float _shakeDuration;
        private float _shakeIntensity;
        private Vector2 _shakeOffset;

        // Particle systems
        private DashParticleSystem _dash;
        private RockDustParticleSystem _rockDust;
        private SkinFx _skinFx;          // the equipped skin's particle flair
        private bool _smashedLastFrame;
        private RockDustParticleSystem _hoverDust;  // drawn behind him
        private CrashParticleSystem _crash;
        private readonly SpriteFx _fx = new();  // debris, rock spikes, dust (stuck to the floor)

        public GameplayScreen()
        {
            // Fades in and out over half a second
            TransitionOnTime = TimeSpan.FromSeconds(0.5);
            TransitionOffTime = TimeSpan.FromSeconds(0.5);
        }

        /// <summary>
        /// Starts a screen shake. Intensity is the max pixel offset.
        /// </summary>
        // Break kick, the whole frame shoves 22px and tilts 1.5 degrees toward the hit, then settles (rocks get a smaller one than walls)
        private const float KickTime = 0.35f;
        private float _kickLeft, _kickStrength = 1f;
        private Vector2 _kickDir;
        private void Kick(Vector2 toward, float strength)
        {
            _kickStrength = strength;
            var dir = toward - new Vector2(_runner.Bounds.X + _runner.Bounds.Width / 2, _runner.Bounds.Y + _runner.Bounds.Height / 2);
            _kickDir = dir == Vector2.Zero ? Vector2.UnitX : Vector2.Normalize(dir);
            _kickLeft = KickTime;
        }
        private Matrix KickMatrix(Viewport viewport)
        {
            if (_kickLeft <= 0) return Matrix.Identity;
            float e = MathF.Pow(_kickLeft / KickTime, 3);  // full shove right away, eases back to rest
            var center = new Vector3(viewport.Width / 2f, viewport.Height / 2f, 0);
            e *= _kickStrength * Settings.ShakeAmount;
            return Matrix.CreateTranslation(-center) * Matrix.CreateRotationZ(MathHelper.ToRadians(1.5f) * MathF.Sign(_kickDir.X) * e)
                 * Matrix.CreateTranslation(center + new Vector3(_kickDir * 22f * e, 0));
        }

        private void Shake(float intensity, float duration)
        {
            _shakeIntensity = intensity * Settings.ShakeAmount;
            _shakeDuration = duration;
            _shakeTime = duration;
        }

        private void UpdateShake(float dt)
        {
            if (_shakeTime > 0)
            {
                _shakeTime -= dt;
                float strength = _shakeIntensity * (_shakeTime / _shakeDuration); // fades out
                _shakeOffset = new Vector2(RandomHelper.NextFloat(-1, 1), RandomHelper.NextFloat(-1, 1)) * strength;
            }
            else
            {
                _shakeOffset = Vector2.Zero;
            }
        }

        public override void Activate()
        {
            _content = ScreenManager.Game.Content;

            // Loads the various cave layers
            _caveLayers = Array.ConvertAll(CaveLayerInfo, layer => _content.Load<Texture2D>(layer.Name));

            // Loads the music and sounds for the game
            _crashSound = _content.Load<SoundEffect>("Audio/Sfx/crash");
            _swingSound = _content.Load<SoundEffect>("Audio/Sfx/swing");
            _notReadySound = _content.Load<SoundEffect>("Audio/Sfx/not_ready");
            _laserChargeSound = _content.Load<SoundEffect>("Audio/Sfx/laser_charge");
            _laserFireSound = _content.Load<SoundEffect>("Audio/Sfx/laser4");
            _wallWarningSound = _content.Load<SoundEffect>("Audio/Sfx/wall_alert");
            _shockwaveSound = _content.Load<SoundEffect>("Audio/Sfx/shockwave");
            _pickupSound = _content.Load<SoundEffect>("Audio/Sfx/buy");
            _gemTexture = _content.Load<Texture2D>("Images/Gameplay/gem_spike");
            _diamondTexture = _content.Load<Texture2D>("Images/Gameplay/diamond");
            _gem3D = new Gem3D(ScreenManager.GraphicsDevice);
            _bubbleSound = _content.Load<SoundEffect>("Audio/Sfx/bubble");
            _reviveSound = _content.Load<SoundEffect>("Audio/Sfx/revive");
            _timeSlowSound = _content.Load<SoundEffect>("Audio/Sfx/time_slow");
            _drillLoop = _content.Load<SoundEffect>("Audio/Sfx/drill").CreateInstance();
            _drillLoop.IsLooped = true;
            _drillLoop.Volume = 0.5f;
            // Soft disc, solid in the middle and fading at the edge
            const int D = 64;
            var disc = new Color[D * D];
            for (int i = 0; i < disc.Length; i++)
            {
                float d = Vector2.Distance(new Vector2(i % D, i / D), new Vector2(D / 2f - 0.5f)) / (D / 2f);
                disc[i] = Color.White * MathHelper.Clamp((1 - d) * 4, 0, 1) * (0.5f + 0.5f * d);
            }
            _disc = new Texture2D(ScreenManager.GraphicsDevice, D, D);
            _disc.SetData(disc);
            _spikeTexture = _content.Load<Texture2D>("Images/Gameplay/stalactite");
            _wallTexture = _content.Load<Texture2D>("Images/Gameplay/wall_stone");
            _hammerTexture = _content.Load<Texture2D>("Images/Gameplay/hammer");
            _iceHammerTexture = _content.Load<Texture2D>("Images/Gameplay/ice_hammer");
            _pickaxeTexture = _content.Load<Texture2D>("Images/Gameplay/pickaxe");
            _flail.Load(_content);
            _golemSheet = _content.Load<Texture2D>("Images/Boss/golem_dark");
            _turretTexture = _content.Load<Texture2D>("Images/Gameplay/turret");
            _doorTexture = _content.Load<Texture2D>("Images/Gameplay/door");
            _floorDecor = _content.Load<Texture2D>("Images/Cave/floor_decor");
            _rocketTexture = _content.Load<Texture2D>("Images/Gameplay/rocket");
            LoadHazards();  // icicles, vines, mushrooms (CaveHazards.cs)
            _beamTexture = _content.Load<Texture2D>("Images/Gameplay/beam");
            _lanternTexture = _content.Load<Texture2D>("Images/Gameplay/lantern");
            _glowTexture = _content.Load<Texture2D>("Images/Particles/particle");
            _dashIcon = _content.Load<Texture2D>("Images/HUD/CooldownShiftButton");
            _smashIcon = _content.Load<Texture2D>("Images/HUD/SmashCooldownButton");
            _pixel = new Texture2D(ScreenManager.GraphicsDevice, 1, 1);
            _pixel.SetData(new[] { Color.White });
            _floor = new Tilemap(_content, "Images/Cave/floor_tiles", "Maps/cave_floor.txt");
            FindSwingPit();

            // Made once per launch, the spikes get their blue tint baked in first
            _caveLayerZones = Array.ConvertAll(_caveLayers, layer => CaveZones.Recolor(layer));
            // Back wall gets its own art in the later caves, lava cracks in orange and dripping acid in green (built off the recolored original)
            var walls = (Texture2D[])_caveLayerZones[0].Clone();  // copy, the recolor cache is shared
            walls[1] = _content.Load<Texture2D>("Images/Cave/cave_wall_lava");
            walls[2] = _content.Load<Texture2D>("Images/Cave/cave_wall_acid");
            _caveLayerZones[0] = walls;  // endless colors (3+) keep the recolored original wall
            _floorZones = CaveZones.Recolor(_floor.Tileset);
            _wallZones = CaveZones.Recolor(_wallTexture);
            _spikeZones = CaveZones.Recolor(_spikeTexture, new Color(150, 200, 255));
            _gemZones = CaveZones.Recolor(_gemTexture, new Color(150, 200, 255));  // same blue base so it shifts the same way

            // Fresh player for each run
            _runner = new();
            _runner.LoadContent(_content);


            _scrollTime = Settings.TestStart switch { 1 => CaveZones.ZoneLength, 2 => CaveZones.ZoneLength * 2, 3 => EndTime - ClearTime - 1f, _ => 0 };  // testing start from Settings, normally the blue cave
            if (Settings.CaveEnd && Settings.TestStart <= 2)  // testing: a few seconds before that cave's wall sweeps past (green goes to the door)
                _scrollTime = Settings.TestStart == 2 ? EndTime - ClearTime - 1f : (Settings.TestStart + 1) * CaveZones.ZoneLength - 6f;
            StartAtCheckpoint();
            _startScroll = FloorScroll;

            // Whatever is equipped sets up the run
            _weapon = Shop.Equipped(Slot.Weapon);
            _ability = Shop.Equipped(Slot.Ability);
            _armor = Shop.Equipped(Slot.Armor);
            RunStats.MaxMultiplier = _weapon == ItemId.Hammer && Shop.Trait(ItemId.Hammer) ? 4f : 3f;
            RunStats.Broke = _ability == ItemId.PatchUp && Shop.Trait(ItemId.PatchUp) ? () => { if (!_isGameOver) _health = MathF.Min(_maxHealth, _health + Shop.LifeSteal); } : null;  // life steal
            SmashCooldown = _weapon is ItemId weapon && weapon != ItemId.Drill ? MathF.Abs(Shop.Value(weapon)) : 0f;
            _fuelMax = _fuel = Shop.Value(ItemId.Drill);
            if (_armor == ItemId.MirrorHelm) _laserTimer = 15f;  // lasers come sooner (and more often) when you can bounce them
            _runner.CanDash = _ability == ItemId.Dash;
            _runner.DashCooldown = MathF.Abs(Shop.Value(ItemId.Dash));
            if (_armor == ItemId.SpringBoots) _runner.JumpBoost = Shop.Value(ItemId.SpringBoots);
            Shop.ApplyBoots(_runner);
            _abilityCooldown = _ability switch { ItemId.PatchUp => 25f, ItemId.BubbleShield => Shop.BubbleCooldown, ItemId.TimeSlow => 20f, ItemId.RocketLauncher => MathF.Abs(Shop.Value(ItemId.RocketLauncher)), _ => 1f };
            _abilityStored = _abilityMax = Shop.AbilityCharges(_ability);
            _weaponIcon = _weapon is ItemId held ? _content.Load<Texture2D>("Images/HUD/weapon_" + System.IO.Path.GetFileName(Shop.Get(held).Icon)) : null;  // the weapon you're holding, in the blue frame
            _abilityIcon = _ability == null ? null : _ability == ItemId.Dash ? _dashIcon : _content.Load<Texture2D>("Images/HUD/ability_" + System.IO.Path.GetFileName(Shop.Get(_ability.Value).Icon));  // item art in the same blue frame as the smash button
            if (_weapon == null) _weaponIcon = null;  // empty hands, no smash

            // Full health (more with the Miner's Vest)
            _maxHealth = Shop.MaxHealth(_armor);
            _health = _maxHealth;

            // Particle systems are updated/drawn by this screen instead of Game.Components, this allows the shakes to be applyed
            _dash = new DashParticleSystem(ScreenManager.Game, _runner);
            _dash.Initialize();
            _skinFx = new SkinFx();
            if (MiniGolem.Active) _pet.Load(_content);
            _rockDust = new RockDustParticleSystem(ScreenManager.Game);
            _rockDust.Initialize();
            _hoverDust = new RockDustParticleSystem(ScreenManager.Game) { Size = 0.45f };
            _hoverDust.Initialize();
            _crash = new CrashParticleSystem(ScreenManager.Game, 5);
            _crash.Initialize();
            _fx.Load(_content);
            // Embers float up and back from the lantern as he runs
            _embers = new SparkParticleSystem(ScreenManager.Game, new Color(255, 150, 40), 0.8f, 0.3f, new Vector2(-90, -70), new Vector2(-40, -30));
            _embers.Initialize();

            // Start the music from the beginning
            foreach (var song in CaveSongs) _content.Load<Song>("Audio/Music/" + song);  // all loaded up front so a cave change doesn't hitch
            _runnerMusic = _content.Load<Song>(CaveSong(CaveZones.At(_scrollTime).From));  // a test start in a later cave gets that cave's song
            Music.Play(_runnerMusic, 1.5f);
        }

        public override void Update(GameTime gameTime, bool otherScreenHasFocus, bool coveredByOtherScreen)
        {
            base.Update(gameTime, otherScreenHasFocus, coveredByOtherScreen);

            // Shake and particles keep running so after the crash they can settle
            UpdateShake((float)gameTime.ElapsedGameTime.TotalSeconds);
            _dash.Update(gameTime);
            _rockDust.Update(gameTime);
            _hoverDust.Update(gameTime);
            _crash.Update(gameTime);
            _fx.Update((float)gameTime.ElapsedGameTime.TotalSeconds);
            _embers.Update(gameTime);

            // Only run the game while this screen is on top and the run is going
            if (!IsActive || _isGameOver) return;

            // Nothing moves while the circle is still opening, during the 3 2 1, or for a hit stop
            float frame = (float)gameTime.ElapsedGameTime.TotalSeconds;
            Iris.Center = new Vector2(_runner.Bounds.X + _runner.Bounds.Width / 2, _runner.Bounds.Y + _runner.Bounds.Height / 2);
            Banner.Update(frame);
            if (RunStats.CountingDown(frame) || HitStop.Frozen(frame)) return;
            RunStats.Update(frame, _score);
            int zone = CaveZones.At(_scrollTime).From;
            if (zone != _bannerZone)
            {
                _bannerZone = zone;
                Banner.ShowCave(zone, MathF.Max(0, Iris.Left - 0.2f));  // new cave, drop its name in (the first one waits for the circle to open)
                var song = _content.Load<Song>(CaveSong(zone));
                if (song != _runnerMusic) { _runnerMusic = song; Music.Play(song, 1.5f); }  // new cave, new song (old one fades out first)
                if (_ability != ItemId.PatchUp && _health < _maxHealth) Heal(_maxHealth);  // cave cleared, patched up to full
            }

            // Time Slow halves the world (rocks, spikes, lasers, scrolling) but he still moves full speed
            float realDt = (float)gameTime.ElapsedGameTime.TotalSeconds;
            float dt = realDt * (_slowLeft > 0 ? Shop.SlowFactor : 1f) * Pace;  // the world speeds up over the run
            var worldTime = new GameTime(gameTime.TotalGameTime, TimeSpan.FromSeconds(dt));
            _slowLeft -= realDt;
            _bubbleLeft -= realDt;
            _bubbleField.Update(realDt, _bubbleLeft > 0, RunnerMiddle(), _runner.Bounds.Height * 0.8f);
            _safeTime -= realDt;
            _mirrorFlash -= realDt;
            if (_mirrorFlash > 0)
            {
                // Max level lets you sweep the beam up and down, it keeps wrecking stuff the whole time it's out
                if (Shop.IsMaxed(ItemId.MirrorHelm))
                {
                    // Holding Left tilts it up from flat to 75 degrees, let go and it drops back flat
                    float target = Controls.IsDown(PlayerAction.Left) ? -MathHelper.ToRadians(75) : 0f;
                    _mirrorAngle = MathHelper.Lerp(_mirrorAngle, target, MathF.Min(1, 8f * realDt));
                }
                var body = _runner.Bounds;
                _mirrorFrom = Shop.IsMaxed(ItemId.MirrorHelm) ? new Vector2(body.X + body.Width / 2, body.Y + body.Height * 0.3f) : new Vector2(_mirrorFrom.X, body.Y + 20);  // max level fires from his chest and follows him
                BreakAlong(_mirrorFrom, _mirrorAngle);
            }
            _reviveGlow -= realDt;
            for (int k = _coinPops.Count - 1; k >= 0; k--)
            {
                _coinPops[k] = (_coinPops[k].Pos, _coinPops[k].Age + realDt);
                if (_coinPops[k].Age > CoinPopLife) _coinPops.RemoveAt(k);
            }
            for (int k = _stars.Count - 1; k >= 0; k--)
            {
                var (pos, vel, age) = _stars[k];
                _stars[k] = (pos + vel * realDt, vel * MathF.Pow(0.92f, realDt * 60), age + realDt);  // fast out, slows down (same at any frame rate)
                if (age > StarLife) _stars.RemoveAt(k);
            }
            _kickLeft = MathF.Max(0, _kickLeft - realDt);
            if (_healFill > 0 && (_healFill -= realDt) <= 0) { _healFill = 0; _healFlash = HealFlashTime; }
            _healFlash = MathF.Max(0, _healFlash - realDt);
            _dmgFill = MathF.Max(0, _dmgFill - realDt);
            for (int k = _pluses.Count - 1; k >= 0; k--)
            {
                _pluses[k] = (_pluses[k].Pos, _pluses[k].Age + realDt);
                if (_pluses[k].Age > PlusLife) _pluses.RemoveAt(k);
            }
            // Changing caves fades the old song out, starts the new one, fades it back in
            Music.Duck = _slowLeft > 0 ? 0.35f : 1f;  // music goes quiet and far away during Time Slow

            float scrollWas = FloorScroll;
            if (!_falling) _scrollTime += realDt * (_slowLeft > 0 ? Shop.SlowFactor : 1f) * _scrollSpeed;  // caves last the same real time no matter the speed, falling in a pit freezes it all
            _scrollStep = FloorScroll - scrollWas;
            _fx.Shift(-_scrollStep);
            UpdateSweep();
            UpdateFlags(_falling ? 0 : realDt);
            RunStats.Distance += _scrollStep;
            UpdateEnding(dt);
            if (_isGameOver) return;
            if (_scrollTime >= CaveZones.ZoneLength) Achievements.Unlock("orange");
            if (_scrollTime >= CaveZones.ZoneLength * 2) Achievements.Unlock("green");
            UpdateLantern(realDt);

            _runner.Update(gameTime);
            if (_pounding && (_falling || _swinging || _isGameOver)) _pounding = false;
            if (_pounding && _runner.IsOnGround) { _pounding = false; GroundPound(); }
            Iris.Center = new Vector2(_runner.Bounds.X + _runner.Bounds.Width / 2, _runner.Bounds.Y + _runner.Bounds.Height / 2);  // circle opens on him
            _skinFx.Update(realDt, _runner, FloorY + 22, _smashedLastFrame);
            if (MiniGolem.Active && !_falling) UpdatePet(realDt);
            _smashedLastFrame = false;
            if (_endPhase < 3) UpdateAbility(realDt);
            GearSparkles();

            if (!_falling)
            {
                UpdateSwing(dt);
                TestSpawns();
                Direct(dt);
                if (SweepQuiet) Steer(null);
            }  // cave change coming, hold everything so nothing hides behind the wall

            // Gaps in the floor, step in one while on the ground and down he goes (a dash carries him over though! and Hover Boots just float)
            if (!_falling && _safeTime <= 0 && _armor != ItemId.HoverBoots && !Settings.Invincible && _runner.IsOnGround && !_runner.IsDashing && _floor.TileAtLooping(0, FloorScroll, _runner.Position.X, FloorTile) == GapTile)
            {
                // Phoenix Heart catches him right at the edge, otherwise the world pauses while he drops off screen
                if (_armor == ItemId.PhoenixHeart && !_revived) Crash(new Color(20, 30, 60), DeathCause.Hole);
                else
                {
                    _runner.Fall();
                    _falling = true;
                }
            }
            // Hover Boots, little blue sparks under his feet while he floats over a hole
            _hovering = !_falling && _armor == ItemId.HoverBoots && _runner.IsOnGround && _floor.TileAtLooping(0, FloorScroll, _runner.Position.X, FloorTile) == GapTile;
            _runner.Hovering = _hovering;
            if (_hovering) _hoverDust.PlaceDust(new Vector2(_runner.Position.X + RandomHelper.NextFloat(-8, 8), FloorY), new Color(120, 220, 255));
            if (_falling)
            {
                if (_runner.Position.Y > ScreenManager.GraphicsDevice.Viewport.Height + 150) Crash(new Color(20, 30, 60), DeathCause.Hole);
                return;
            }

            UpdateLasers(dt);
            if (_isGameOver) return;
            UpdateQuakesAndRockets(realDt);

            // Spawn a new bolder at a random X every SpawnInterval seconds
            _spawnTimer += dt;
            if (_spawnTimer >= SpawnInterval)
            {
                _spawnTimer = 0f;
                float x = RandomHelper.NextFloat(RockMinX, RockMaxX);
                SpawnBolder(x);
                _spawns++;

                // Rare double rock (about 1 in 6) on the far side so they never overlap, only once things heat up
                if (Difficulty > 0.35f && RandomHelper.Next(0, 5) == 0)
                    SpawnBolder(x < 427 ? RandomHelper.NextFloat(x + 300, RockMaxX + 60) : RandomHelper.NextFloat(RockMinX - 60, x - 300));
            }

            // Spikes slide in from the right, every 6-9 seconds at the start down to 3-5 later
            _spikeTimer -= dt;
            _hurtTime -= realDt;
            _flashTime -= realDt;
            if (_spikeTimer <= 0)
            {
                // About 1 in 3 is a wall (half of them crystal), walls start further out so the ! warning shows first
                // The first one after WallStartTime is always a wall so you meet one early, then it's random
                bool isWall = _forceWall ?? (Only(Settings.Obstacle.Walls) || !Only(Settings.Obstacle.Spikes) && _scrollTime > WallStartTime && (!_seenWall || RandomHelper.Next(0, 2) == 0));
                bool arc = _arcNext && !isWall;  // combo spike with diamonds arcing over it, starts far enough out that the arc is off screen too
                float x = ScreenManager.GraphicsDevice.Viewport.Width + (isWall ? WallWarningDistance : arc ? 30 + 3 * 38 * Pace : SpikeSource.Width);

                // Never put one over a gap (looks weird), just try again a moment later once the gap has moved past
                float half = (isWall ? _wallTexture.Width : SpikeSource.Width) / 2f;
                if (!Fits(x - half, x + half, isWall ? Lane.Wall : Lane.Floor, isWall ? 200 : 60) || _diamonds.Exists(d => MathF.Abs(d.X - x) < 60 + half)) _spikeTimer = 0.2f;  // room to get past it (walls stay well off holes), not on diamonds
                else
                {
                    _spikes.Add((x, isWall));
                    if (arc) foreach (var (dx, dy) in DiamondArc()) _diamonds.Add(new Vector2(x + (dx - 3 * 38) * Pace, FloorY - 40 + dy));  // stretched to his jump at this speed
                    Spawned();
                    _seenWall |= isWall;
                    if (isWall) { _wallWarningSound.PlaySfx(0.8f, 0f, 0.6f); Rumble.Warning(); }  // beep beep from the right side, same time the ! shows
                    _spikeTimer = RandomHelper.NextFloat(MathHelper.Lerp(6f, 3f, Difficulty), MathHelper.Lerp(9f, 5f, Difficulty));
                }
            }
            // Down or S smashes a wall in reach, then cools down (even on a miss, so timing it takes skill)
            _smashCooldownLeft = MathF.Max(0, _smashCooldownLeft - realDt);
            _swipeLeft = MathF.Max(0, _swipeLeft - realDt);
            bool smash = _smashPressed;
            _smashPressed = false;
            // Drill, hold to keep breaking stuff, burns fuel and overheats when it runs dry
            if (_weapon == ItemId.Drill)
            {
                bool drilling = Controls.IsDown(PlayerAction.Smash) && !_overheated;
                if (drilling)
                {
                    _fuel -= realDt;
                    if (_fuel <= 0) { _fuel = 0; _overheated = true; }
                    UpdateDrill(realDt);
                }
                else
                {
                    _fuel = MathF.Min(_fuelMax, _fuel + realDt * 0.5f);
                    if (_fuel >= _fuelMax) _overheated = false;
                    _drillProgress = MathF.Max(0, _drillProgress - realDt * 1.5f);  // cracks heal if you let go
                }
                if (drilling && _drillLoop.State != SoundState.Playing) { _drillLoop.Volume = Settings.SfxVolume; _drillLoop.Play(); }
                if (!drilling) _drillLoop.Stop();
                smash = false;
            }
            if (smash && _smashCooldownLeft > 0 && _weapon != null && _weapon != ItemId.Drill && _endPhase < 3) NotReady(_weaponIcon);
            if (_smashCooldownLeft == 0 && smash && _weapon != null && _endPhase < 3)
            {
                _smashCooldownLeft = SmashCooldown;
                _smashedLastFrame = true;
                if (_weapon == ItemId.BoomerangFlail)
                {
                    _flail.Throw(1);  // out and back, smashes on the way
                    _swingSound.PlaySfx(0.8f, 0.3f, 0f);
                    Rumble.Play("flail");
                }
                else
                {
                    _swipeLeft = SwipeLength;
                    _swipeReach = SmashReach();
                    _swingSound.PlaySfx(0.8f, RandomHelper.NextFloat(-0.15f, 0.15f), 0f);  // little pitch change so it doesnt get repetitive
                    Rumble.Swing();
                    int scoreBefore = _score;
                    SmashInReach();
                    if (_weapon == ItemId.Hammer && Shop.Momentum > 0)  // Momentum: the combo eats some of the cooldown (more each level, gone at x4 maxed), maxed a whiff ends the combo
                    {
                        if (Shop.Trait(ItemId.Hammer) && _score == scoreBefore) RunStats.Hurt();
                        _smashCooldownLeft = MathF.Max(SwipeLength, SmashCooldown * (1 - Shop.Momentum * (RunStats.Multiplier - 1) / 3f));
                    }
                    if (_weapon == ItemId.QuakeHammer && !_runner.IsOnGround && !_swinging && Shop.Level(ItemId.QuakeHammer) >= 2) { _pounding = true; _runner.Slam(1300f); }
                    if (_weapon == ItemId.QuakeHammer && _runner.IsOnGround)  // shockwave only when his feet are planted
                    {
                        AddQuake();
                        _shockwaveSound.PlaySfx(0.8f, 0f, 0f);
                        Shake(5f, 0.3f);
                        Rumble.Play("quake");
                    }
                }
            }

            // Boomerang Flail out flying, breaks whatever it passes
            if (_flail.Out) { _flail.Update(realDt, _runner.Hand); FlailHits(_flail.Head); }
            if (_runner.IsDashing && _ability == ItemId.Dash && Shop.Level(ItemId.Dash) >= 3) DashBreaks();

            for (int i = _spikes.Count - 1; i >= 0; i--)
            {
                _spikes[i] = (_spikes[i].X - _scrollStep, _spikes[i].IsWall);
                var spikeBounds = SpikeBounds(_spikes[i]);
                if (_safeTime <= 0 && _runner.Bounds.CollidesWith(spikeBounds))
                {
                    // Walls kill outright (unless the bubble eats it), spikes only hurt
                    if (_spikes[i].IsWall)
                    {
                        if (_runner.IsDashing && _ability == ItemId.Dash && Shop.Level(ItemId.Dash) >= 3) { BreakObstacle(i); continue; }  // Battering Ram
                        if (Blocked()) { BreakObstacle(i); continue; }
                        Crash(new Color(70, 96, 170), DeathCause.Wall);
                        return;
                    }
                    float spikeDamage = _armor == ItemId.CrystalPlate ? Shop.Value(ItemId.CrystalPlate) : SpikeDamage;
                    if (_hurtTime <= 0 && spikeDamage > 0)
                    {
                        if (Blocked()) { BreakObstacle(i); continue; }
                        Hurt(spikeDamage, new Color(150, 200, 255), DeathCause.Spike);
                        if (_isGameOver || _safeTime > 0) return;
                    }
                }
                if (_spikes[i].X < -SpikeSource.Width) _spikes.RemoveAt(i);
            }
            UpdateGems(dt);
            if (_isGameOver) return;
            UpdateDiamonds(dt);
            UpdateHazards(dt);
            if (_isGameOver) return;

            int screenHeight = ScreenManager.GraphicsDevice.Viewport.Height;

            // Move every bolder, then remove ones that leave the screen or hit the player.
            for (int i = _bolders.Count - 1; i >= 0; i--)
            {
                _bolders[i].Update(worldTime, screenHeight);

                // Dust kicked off the top of each falling rock, in the rock's color
                // (top of the hit circle, so the dust follows the rock's size)
                if (RandomHelper.Next(0, 1) == 0)
                {
                    var rock = _bolders[i].Bounds;
                    _rockDust.PlaceDust(rock.Center - new Vector2(0, rock.Radius), _bolders[i].Tint);
                }

                if (_hurtTime <= 0 && _safeTime <= 0 && _bolders[i].HitBounds.CollidesWith(_runner.Bounds))
                {
                    var tint = _bolders[i].Tint;
                    if (!Blocked())
                    {
                        Hurt(_armor == ItemId.HazardHat ? Shop.Value(ItemId.HazardHat) : RockDamage, tint, DeathCause.Rock);
                        if (_isGameOver) return; // the rock stays on screen so you can see what got you
                    }

                    // Survived it so the rock breaks on him
                    _crash.PlaceCrash(_bolders[i].Bounds.Center, tint);
                    _bolders.RemoveAt(i);
                    continue;
                }

                var fall = _bolders[i].Bounds;
                if (fall.Center.Y + fall.Radius * 0.7f >= _runner.GroundY - 6 && _floor.TileAtLooping(0, FloorScroll, fall.Center.X, FloorTile) != GapTile)
                {
                    _crash.PlaceCrash(new Vector2(fall.Center.X, _runner.GroundY - 12), _bolders[i].Tint);
                    for (int k = 0; k < 4; k++) _rockDust.PlaceDust(new Vector2(fall.Center.X + RandomHelper.NextFloat(-20, 20), _runner.GroundY - 6), _bolders[i].Tint);
                    _crashSound.PlaySfx(0.3f, 0.3f, 0f);
                    _bolders.RemoveAt(i);
                    continue;
                }

                if (_bolders[i].IsOffScreen)
                {
                    _bolders.RemoveAt(i);
                }
            }
        }

        /// <summary>
        /// Spawns a laser every so often that follows him while it warns, then hurts him if he's in the beam when it fires
        /// </summary>
        private void UpdateLasers(float dt)
        {
            _laserTimer -= dt;
            if (_laserTimer <= 0 && CaveZones.Kind(CaveZones.At(_scrollTime).From) != 1 && _armor != ItemId.MirrorHelm && !Only(Settings.Obstacle.Lasers)) _laserTimer = 1f;  // only the ember cave has him (everywhere with the Mirror Helm)
            if (_laserTimer <= 0)
            {
                _lasers.Add((_runner.Position.X, 0, false));
                _spawns++;
                _laserChargeSound.PlaySfx(0.6f, 0f, 0f);  // whine climbs for the whole warning
                _laserTimer = RandomHelper.NextFloat(MathHelper.Lerp(14f, 7f, Difficulty), MathHelper.Lerp(20f, 11f, Difficulty));  // rare at first, more often later
                _laserTimer *= new[] { 2.5f, 1.6f, 1f }[CaveZones.Kind(CaveZones.At(_scrollTime).From)];  // rare in blue, more in orange, full rate in green
                if (_armor == ItemId.MirrorHelm) _laserTimer *= 0.55f;
            }

            for (int i = _lasers.Count - 1; i >= 0; i--)
            {
                var (x, time, bounced) = _lasers[i];
                if (time < LaserWarn && time + dt >= LaserWarn) { _laserFireSound.PlaySfx(0.8f, 0f, 0f); Rumble.Laser(); }  // ZAP right when it fires
                time += dt;

                // While warning it slides toward him, then locks in place when it fires
                if (time < LaserWarn) x += MathHelper.Clamp(_runner.Position.X - x, -LaserFollowSpeed * dt, LaserFollowSpeed * dt);
                var r = _runner.Bounds;
                bool firing = time >= LaserWarn && time < LaserWarn + LaserFire;
                var eye = LaserEye(x, time);
                float cx = r.X + r.Width / 2, reach = r.Width * 0.4f + LaserWidth / 2;
                bool inBeam = DistToSegment(new Vector2(cx, r.Y + 10), eye, new Vector2(x, FloorY)) < reach
                           || DistToSegment(new Vector2(cx, r.Y + r.Height / 2), eye, new Vector2(x, FloorY)) < reach
                           || DistToSegment(new Vector2(cx, r.Y + r.Height - 6), eye, new Vector2(x, FloorY)) < reach;  // down his middle, head to feet
                if (firing && !bounced && _safeTime <= 0 && inBeam)
                {
                    if (_armor == ItemId.MirrorHelm)
                    {
                        // PING, it bounces off his helmet to the right and wrecks whatever is ahead
                        bounced = true;
                        _mirrorFlash = _mirrorTime = Shop.Value(ItemId.MirrorHelm);
                        _mirrorAngle = 0;
                        _mirrorFrom = new Vector2(x, r.Y + 20);
                    }
                    else if (Blocked()) bounced = true;
                    else
                    {
                        Hurt(LaserDamage, Color.Red, DeathCause.Laser);
                        if (_isGameOver || _safeTime > 0) return;
                    }
                }
                _lasers[i] = (x, time, bounced);
                if (time > LaserWarn + LaserFire + TurretSlide) _lasers.RemoveAt(i);  // gone once the turret has pulled back up
            }
        }

        // Holes only show up once they come in from off screen after GapStartTime, before that they're plain floor (so one never pops open under him)
        private int FloorTile(int column, int id)
        {
            if (id >= 12 && id <= 14) id = SwingLoop(column) ? id switch { 12 => GapTile, 13 => 12, _ => 13 } : 1 + column % 8;  // the swing pit (rounded edges), or plain floor on the loops it's closed
            else if (id >= 15) id -= 3;  // the wide hole's rounded edges
            float runway = Settings.OnlySpawn == Settings.Obstacle.VineSwing ? 1200 : GapStartTime * SpikeSpeed + 800;
            return id >= 9 && (column * Tilemap.TileSize < _startScroll + runway || column * Tilemap.TileSize >= _noGapFrom || NearSweep(column * Tilemap.TileSize)) ? 1 : id;  // counts from where this run started so a test start isnt over a hole
        }

        // True if any floor tile under this spot is a gap or a gap's crumbly edge (spikes slide with the floor so it stays true)
        private bool OverGap(float centerX, float width)
        {
            for (float x = centerX - width / 2 - Tilemap.TileSize; x <= centerX + width / 2 + Tilemap.TileSize; x += Tilemap.TileSize / 2)
                if (_floor.TileAtLooping(0, FloorScroll, x, FloorTile) >= 9) return true;
            return false;
        }

        // Pebbles, grass, bones and roots sitting on the floor, the same spots every time (hashed off the floor column), never near a hole
        private void DrawFloorDecor(Color tint)
        {
            var spriteBatch = ScreenManager.SpriteBatch;
            int first = (int)(FloorScroll / Tilemap.TileSize) - 2, last = first + ScreenManager.GraphicsDevice.Viewport.Width / Tilemap.TileSize + 4;
            for (int c = first; c <= last; c++)
            {
                uint h = (uint)c * 2654435761u; h ^= h >> 13; h *= 0x5bd1e995u; h ^= h >> 15;
                if (h % 3 != 0) continue;  // about one every 3 tiles
                float sx = c * Tilemap.TileSize - FloorScroll + (h >> 8) % 20;
                if (_floor.TileAtLooping(0, FloorScroll, sx - 8, FloorTile) >= 9 || _floor.TileAtLooping(0, FloorScroll, sx + 56, FloorTile) >= 9) continue;
                int id = (int)((h >> 4) % 8);
                var flip = (h >> 20) % 2 == 0 ? SpriteEffects.None : SpriteEffects.FlipHorizontally;
                spriteBatch.Draw(_floorDecor, new Vector2(sx, FloorY + FloorDrawDrop - 24 + (id == 5 ? 9 : 0)), new Rectangle(id * 48, 0, 48, 32), tint * TransitionAlpha, 0f, Vector2.Zero, 1f, flip, 0f);
            }
        }

        // Shadow on the floor under something falling, grows and darkens as it gets close (none over holes)
        private void DropShadow(float x, float bottom, float width)
        {
            if (_floor.TileAtLooping(0, FloorScroll, x, FloorTile) == GapTile) return;
            float ground = _runner.GroundY - 3, k = 1 - MathHelper.Clamp((ground - bottom) / 420f, 0, 1);
            float w = width * (0.45f + 0.55f * k), h = w * 0.18f;
            ScreenManager.SpriteBatch.Draw(_disc, new Vector2(x, ground), null, Color.Black * (0.12f + 0.38f * k) * TransitionAlpha, 0f, new Vector2(_disc.Width / 2f), new Vector2(w / _disc.Width, h / _disc.Height), SpriteEffects.None, 0f);
        }

        // Before the green cave: a sign with the golem's laser crossed out, no lasers past here
        private void DrawNoLaserSign()
        {
            if (_armor == ItemId.MirrorHelm) return;  // he follows you everywhere with the helm on
            int first = Math.Max(2, (int)(ClockAt(FloorScroll / SpikeSpeed) / CaveZones.ZoneLength) - 1);
            for (int z = first; z <= first + 2; z++)
            {
                if (CaveZones.Kind(z) != 2 || (!CaveZones.Endless && z >= CaveZones.Count)) continue;
                float x = ZoneFloor(z) - 200 - FloorScroll;  // stands in the quiet stretch right before the wall
                if (x < -80 || x > ScreenManager.GraphicsDevice.Viewport.Width + 80) continue;
                var sb = ScreenManager.SpriteBatch;
                float ground = _runner.GroundY;
                var board = new Rectangle((int)x - 34, (int)ground - 118, 68, 54);
                sb.Draw(_pixel, new Rectangle((int)x - 3, board.Bottom, 6, (int)ground - board.Bottom + 4), new Color(80, 55, 32) * TransitionAlpha);  // post
                sb.Draw(_pixel, board, new Color(125, 90, 52) * TransitionAlpha);
                sb.Draw(_pixel, new Rectangle(board.X + 3, board.Y + 3, board.Width - 6, board.Height - 6), new Color(70, 48, 28) * TransitionAlpha);
                var c = new Vector2(board.Center.X, board.Center.Y);
                Segment(c + new Vector2(4, -6), c + new Vector2(-10, 14), 3f, new Color(120, 210, 255) * TransitionAlpha);  // his beam
                sb.Draw(_golemSheet, c + new Vector2(6, -6), HeadSource, Color.White * TransitionAlpha, 0f, new Vector2(15, 10), 1.1f, SpriteEffects.FlipHorizontally, 0f);
                var red = new Color(230, 40, 40) * TransitionAlpha;
                const float R = 21;
                for (int k = 0; k < 24; k++)  // the "no" circle
                {
                    float a0 = k * MathHelper.TwoPi / 24, a1 = (k + 1) * MathHelper.TwoPi / 24;
                    Segment(c + R * new Vector2(MathF.Cos(a0), MathF.Sin(a0)), c + R * new Vector2(MathF.Cos(a1), MathF.Sin(a1)), 4f, red);
                }
                Segment(c + R * new Vector2(-0.707f, -0.707f), c + R * new Vector2(0.707f, 0.707f), 4f, red);  // and the slash
            }
        }

        // Soft dark oval on the ground under him, smaller and fainter the higher he goes
        private void DrawShadow(SpriteBatch spriteBatch, float alpha)
        {
            float up = MathHelper.Clamp((_runner.GroundY - _runner.Position.Y) / 300f, 0, 1);
            float x = _runner.Bounds.X + _runner.Bounds.Width / 2, w = 70 * (1 - up * 0.5f), h = 12 * (1 - up * 0.5f);
            spriteBatch.Draw(_disc, new Vector2(x, _runner.GroundY - 3), null, Color.Black * 0.5f * (1 - up * 0.7f) * alpha * TransitionAlpha, 0f, new Vector2(_disc.Width / 2f), new Vector2(w / _disc.Width, h / _disc.Height), SpriteEffects.None, 0f);
        }

        // Where the lantern hangs, clipped to his back hip
        private Vector2 LanternHandle() => new Vector2(_runner.Bounds.X + _runner.Bounds.Width / 2 - 14, _runner.Bounds.Y + 62);

        // The lantern's swing angle (radians), a small bob against his hip
        private float LanternSwing() => 0.12f * MathF.Sin(_lanternTime * 9f);

        /// <summary>
        /// Swings the lantern and moves the embers (a few new ones each second, drifting up and back as he runs)
        /// </summary>
        private void UpdateLantern(float dt)
        {
            _lanternTime += dt;

            // The flame is about 26px below the handle, so embers start there (following the swing)
            var flame = LanternHandle() + new Vector2(-MathF.Sin(LanternSwing()), MathF.Cos(LanternSwing())) * 26;
            if (RandomHelper.Next(0, 3) == 0) _embers.Emit(flame);
        }

        /// <summary>
        /// Uses the equipped ability (Dash is handled by the Runner itself)
        /// </summary>
        private void UpdateAbility(float dt)
        {
            if (_abilityStored < _abilityMax && (_abilityCooldownLeft -= dt) <= 0) { _abilityStored++; _abilityCooldownLeft = _abilityStored < _abilityMax ? _abilityCooldown : 0; }  // refills one at a time
            if (_ability != null && _endPhase < 3 && Controls.IsPressed(PlayerAction.Dash)
                && (_ability == ItemId.Dash ? _runner.DashCooldownLeft > 0 && !_runner.IsDashing : _abilityStored == 0))  // (a dash that just fired isn't "not ready")
                NotReady(_abilityIcon);
            if (_ability == null || _ability == ItemId.Dash || _abilityStored == 0 || !Controls.IsPressed(PlayerAction.Dash)) return;

            switch (_ability)
            {
                case ItemId.PatchUp:
                    if (_health >= _maxHealth) return;  // full already, dont waste it
                    Heal(MathF.Min(_maxHealth, _health + MathF.Abs(Shop.Value(ItemId.PatchUp)) * _maxHealth));
                    Sfx.Play("heal");
                    _swingSound.PlaySfx(0.5f, 0.5f, 0f);
                    break;
                case ItemId.BubbleShield:
                    _bubbleLeft = MathF.Abs(Shop.Value(ItemId.BubbleShield));
                    _bubbleSound.PlaySfx(0.7f, 0f, 0f);
                    break;
                case ItemId.TimeSlow:
                    _slowLeft = MathF.Abs(Shop.Value(ItemId.TimeSlow));
                    _timeSlowSound.PlaySfx(0.8f, 0f, 0f);
                    break;
                case ItemId.RocketLauncher:
                    // Fwoosh, a rocket out of the launcher on his shoulder flies right till it hits something
                    _rockets.Add((_runner.Muzzle, 0f));
                    Sfx.Play("rocket");
                    _runner.ShootTime = Runner.ShootPose;  // pulls the launcher out just for the shot
                    _swingSound.PlaySfx(0.9f, -0.6f, 0f);
                    break;
            }
            _abilityStored--;
            if (_abilityCooldownLeft <= 0) _abilityCooldownLeft = _abilityCooldown;
        }

        /// <summary>
        /// If the bubble is up it pops instead of him getting hit (true = blocked)
        /// </summary>
        // Testing, only the picked obstacle shows up and it comes often
        private static bool Only(Settings.Obstacle o) => Settings.OnlySpawn == o;
        private void TestSpawns()
        {
            var only = Settings.OnlySpawn;
            if (only == Settings.Obstacle.Off || _endPhase != 0) return;
            float Pick(float t, bool on) => on ? MathF.Min(t, 1.5f) : MathF.Max(t, 1f);
            _spawnTimer = Only(Settings.Obstacle.Rocks) ? MathF.Max(_spawnTimer, SpawnInterval - 0.9f) : 0;
            _spikeTimer = Pick(_spikeTimer, Only(Settings.Obstacle.Walls) || Only(Settings.Obstacle.Spikes));
            _laserTimer = Pick(_laserTimer, Only(Settings.Obstacle.Lasers));
            _gemTimer = Pick(_gemTimer, Only(Settings.Obstacle.Crystals));
            _iceTimer = Pick(_iceTimer, Only(Settings.Obstacle.Icicles));
            _vineTimer = Pick(_vineTimer, Only(Settings.Obstacle.Vines));
            _mushTimer = Pick(_mushTimer, Only(Settings.Obstacle.Mushrooms));
        }

        private bool Blocked()
        {
            if (Settings.Invincible) return true;  // testing, whatever hit him just breaks
            if (_bubbleLeft <= 0) return false;
            if (Shop.Trait(ItemId.BubbleShield)) { _safeTime = 0.2f; return true; }  // maxed: untouchable till it runs out
            _bubbleLeft = 0;
            _safeTime = 0.6f;
            _fx.Play(SpriteFx.Kind.ShieldBreak, new Vector2(_runner.Bounds.X + _runner.Bounds.Width / 2, _runner.Bounds.Y + _runner.Bounds.Height / 2), 78 / 20f);
            Shake(5f, 0.2f);
            _crashSound.PlaySfx(0.6f, 0.4f, 0f);
            return true;
        }

        // Breaks a wall or spike for points (smash, quake, rocket, bubble, mirror all use this)
        private void BreakObstacle(int i)
        {
            var spike = _spikes[i];
            _crash.PlaceCrash(new Vector2(spike.X, spike.IsWall ? SpikeBottom - 100 : SpikeBottom - 40), new Color(70, 96, 170));
            _crashSound.PlaySfx();
            Shake(6f, 0.25f);
            _score += Points(spike.IsWall ? WallPoints : SpikePoints);
            if (spike.IsWall) { Achievements.Add("walls"); RunStats.Walls++; Rumble.WallBreak(); Kick(new Vector2(spike.X, SpikeBottom - 100), 1f); }
            else Rumble.RockBreak();
            _spikes.RemoveAt(i);
        }

        // Battering Ram: a maxed dash smashes walls, spikes, crystals, rocks and cave hazards it runs into
        private void DashBreaks()
        {
            var r = _runner.Bounds;
            var ram = new BoundingRectangle(r.X - 4, r.Y - 6, r.Width + 28, r.Height + 12);  // a lil past his front
            for (int i = _spikes.Count - 1; i >= 0; i--) if (SpikeBounds(_spikes[i]).CollidesWith(ram)) BreakObstacle(i);
            for (int g = _gems.Count - 1; g >= 0; g--) if (GemBounds(_gems[g]).CollidesWith(ram)) BreakGem(g);
            for (int b = _bolders.Count - 1; b >= 0; b--) if (_bolders[b].Bounds.CollidesWith(ram)) BreakRock(b);
            for (float y = r.Y; y <= r.Y + r.Height; y += r.Height / 2)
                while (RocketHitsHazard(new Vector2(r.X + r.Width + 10, y))) { }  // icicles, mushrooms, vine tendrils
        }

        // Quake Hammer ground pound landing: everything on the floor around him breaks, then the usual shockwave rolls on
        private void GroundPound()
        {
            float feet = _runner.Bounds.X + _runner.Bounds.Width / 2;
            for (int i = _spikes.Count - 1; i >= 0; i--)
                if (SpikeBounds(_spikes[i]).Right > feet - 160 && SpikeBounds(_spikes[i]).Left < feet + 260) BreakObstacle(i);
            for (int g = _gems.Count - 1; g >= 0; g--)
                if (!_gems[g].Top && _gems[g].X > feet - 160 && _gems[g].X < feet + 260) BreakGem(g);
            for (int b = _bolders.Count - 1; b >= 0; b--)
                if (Vector2.Distance(_bolders[b].Bounds.Center, new Vector2(feet, FloorY)) < 300) BreakRock(b);
            for (float x = feet - 150; x <= feet + 250; x += 50) QuakeHazards(x);
            _fx.Play(SpriteFx.Kind.Ice, new Vector2(feet, IceFloor - 26), 2.4f);  // ice bursts out under him
            AddQuake();
            _shockwaveSound.PlaySfx(1f, -0.35f, 0f);
            Shake(11f, 0.45f);
            Rumble.Play("quake");
        }

        // Quake Hammer wave: ice spikes run forward along the floor (a new ice wave sheet every IceStep of floor it covers)
        private const float IceFloor = SpikeBottom - 2;  // quake ice sits flush on the floor line his feet touch (the tile tops are higher up)
        private static float QuakeHeight => Shop.TallQuake ? 180f : 120f;  // how high off the floor the shockwave reaches
        private static float QuakeTall => Shop.TallQuake ? 1.45f : 1f;      // the ice stretches up to match
        private const float IceScale = 1.5f, IceStep = 80 * IceScale, IceSpeed = 11 * (QuakeSpeed + SpikeSpeed) / IceStep / 15f;  // grows 80px in 11 frames, timed to keep up with the wave
        private float _quakeScrollWas;
        private void AddQuake()
        {
            _quakes.Add(_runner.Bounds.Right);
            _fx.Play(SpriteFx.Kind.IceWave, new Vector2(_runner.Bounds.Right, IceFloor), IceScale, null, false, IceSpeed, null, 0f, QuakeTall);
        }

        private void BreakRock(int b)
        {
            _crash.PlaceCrash(_bolders[b].Bounds.Center, _bolders[b].Tint);
            Achievements.Add("rocks");
            Kick(_bolders[b].Bounds.Center, 0.45f);
            _crashSound.PlaySfx();
            Shake(6f, 0.25f);
            _score += Points(BoulderPoints);
            RunStats.Rocks++;
            Rumble.RockBreak();
            _bolders.RemoveAt(b);
        }

        // Mirror Helm bounce, everything the beam passes through to his right gets wrecked
        private void BreakAlong(Vector2 from, float angle)
        {
            float slope = MathF.Tan(angle);
            float Y(float x) => from.Y + slope * (x - from.X);  // beam height at that x
            BreakHazardsAlong(from, angle);
            for (int b = _bolders.Count - 1; b >= 0; b--)
            {
                var rock = _bolders[b].Bounds;
                if (rock.Center.X > from.X && MathF.Abs(rock.Center.Y - Y(rock.Center.X)) < rock.Radius + 14) BreakRock(b);
            }
            for (int i = _spikes.Count - 1; i >= 0; i--)
            {
                var box = SpikeBounds(_spikes[i]);
                if (_spikes[i].X > from.X && Y(_spikes[i].X) + 14 > box.Y) BreakObstacle(i);
            }
            for (int g = _gems.Count - 1; g >= 0; g--)
            {
                var box = GemBounds(_gems[g]);
                if (_gems[g].X > from.X && Y(_gems[g].X) + 14 > box.Top && Y(_gems[g].X) - 14 < box.Bottom) BreakGem(g);
            }
        }

        /// <summary>
        /// Shockwaves slide right along the floor breaking walls and spikes, rockets fly right and blow up the first wall or rock
        /// </summary>
        private void UpdateQuakesAndRockets(float dt)
        {
            float screenWidth = ScreenManager.GraphicsDevice.Viewport.Width;
            for (int q = _quakes.Count - 1; q >= 0; q--)
            {
                float was = _quakes[q];
                _quakes[q] += QuakeSpeed * dt;
                int step = (int)((_quakes[q] + FloorScroll) / IceStep);  // counted on the floor, it slides under the wave
                if (step != (int)((was + _quakeScrollWas) / IceStep)) _fx.Play(SpriteFx.Kind.IceWave, new Vector2(step * IceStep - FloorScroll, IceFloor), IceScale, null, false, IceSpeed, null, 0f, QuakeTall);
                if (_floor.TileAtLooping(0, FloorScroll, _quakes[q], FloorTile) == GapTile) { _quakes.RemoveAt(q); continue; }  // falls into the hole
                // Rocks low enough to the floor get knocked apart by the wave too
                for (int b = _bolders.Count - 1; b >= 0; b--)
                {
                    var rock = _bolders[b].Bounds;
                    if (MathF.Abs(rock.Center.X - _quakes[q]) < rock.Radius + 10 && rock.Center.Y + rock.Radius > FloorY - QuakeHeight) BreakRock(b);
                }
                for (int i = _spikes.Count - 1; i >= 0; i--)
                {
                    var box = SpikeBounds(_spikes[i]);
                    if (_quakes[q] >= box.X && _quakes[q] <= box.X + box.Width) BreakObstacle(i);
                }
                for (int g = _gems.Count - 1; g >= 0; g--)
                    if (!_gems[g].Top && MathF.Abs(_gems[g].X - _quakes[q]) < 20) BreakGem(g);
                QuakeHazards(_quakes[q]);
                if (_quakes[q] > screenWidth + 40) _quakes.RemoveAt(q);
            }
            _quakeScrollWas = FloorScroll;

            for (int r = _rockets.Count - 1; r >= 0; r--)
            {
                var (rocket, angle) = _rockets[r];
                if (Shop.Level(ItemId.RocketLauncher) >= 2)
                {
                    // Homing, turns its nose toward the closest thing ahead (walls are aimed at the middle), can't turn on a dime
                    var targets = _bolders.Select(b => b.Bounds.Center).Concat(_spikes.Where(s => s.IsWall).Select(s => new Vector2(SpikeBounds(s).X + SpikeBounds(s).Width / 2, SpikeBottom - 100)));
                    var ahead = targets.Where(p => p.X > rocket.X).OrderBy(p => p.X - rocket.X).ToList();
                    float want = ahead.Count > 0 ? MathF.Atan2(ahead[0].Y - rocket.Y, ahead[0].X - rocket.X) : 0f;
                    want = MathHelper.Clamp(want, -1.2f, 1.2f);  // never flips around backwards
                    angle += MathHelper.Clamp(want - angle, -4f * dt, 4f * dt);
                }
                rocket += new Vector2(MathF.Cos(angle), MathF.Sin(angle)) * RocketSpeed * dt;
                _rockets[r] = (rocket, angle);
                _rockDust.PlaceDust(rocket - new Vector2(MathF.Cos(angle), MathF.Sin(angle)) * 28, new Color(170, 160, 150));  // smoke trail
                bool hit = false;
                int wall = _spikes.FindIndex(s => s.IsWall && rocket.X >= SpikeBounds(s).X && rocket.X <= SpikeBounds(s).X + SpikeBounds(s).Width);
                if (wall >= 0) { BreakObstacle(wall); hit = true; }
                int gem = _gems.FindIndex(g => GemBounds(g).CollidesWith(new BoundingRectangle(rocket.X - 4, rocket.Y - 4, 8, 8)));
                if (!hit && gem >= 0) { BreakGem(gem); hit = true; }
                if (!hit) hit = RocketHitsHazard(rocket);
                for (int b = _bolders.Count - 1; b >= 0 && !hit; b--)
                    if (Vector2.Distance(_bolders[b].Bounds.Center, rocket) < _bolders[b].Bounds.Radius + 8) { BreakRock(b); hit = true; }
                if (hit)
                {
                    _fx.Play(SpriteFx.Kind.Boom, rocket, 2f, null, false, 1.7f);  // KABOOM
                    Sfx.Play("rocket_boom", 0.6f);
                    Shake(8f, 0.3f);
                }
                if (hit || rocket.X > screenWidth + 40 || rocket.Y < -40 || rocket.Y > FloorY + 40) _rockets.RemoveAt(r);
            }
        }

        // Top-center of his head, where the smash reaches out from
        private Vector2 SmashPoint() => _weapon == ItemId.QuakeHammer
            ? new Vector2(_runner.Bounds.X + _runner.Bounds.Width / 2 + 10, _runner.Bounds.Y + _runner.Bounds.Height / 3)  // big swing centered on him
            : new Vector2(_runner.Bounds.X + _runner.Bounds.Width / 2 + 30, _runner.Bounds.Y);

        /// <summary>
        /// Breaks the nearest wall in reach and every falling rock in reach, for points
        /// </summary>
        private void SmashInReach()
        {
            float runnerRight = _runner.Bounds.Right;
            SmashHazards();
            int wall = _spikes.FindIndex(s => s.IsWall && InSwing(SpikeBounds(s)));
            if (wall >= 0)
            {
                _crash.PlaceCrash(new Vector2(_spikes[wall].X, SpikeBottom - 100), new Color(70, 96, 170));
                Shake(6f, 0.25f);
                _crashSound.PlaySfx();
                _spikes.RemoveAt(wall);
                _score += Points(WallPoints);
                RunStats.Walls++;
                Rumble.WallBreak();
                Kick(new Vector2(runnerRight + 60, SpikeBottom - 100), 1f);  // wall is just ahead of him
            }

            // The pickaxe chips spikes out of the floor too
            if (_weapon == ItemId.Pickaxe)
                for (int i = _spikes.Count - 1; i >= 0; i--)
                    if (!_spikes[i].IsWall && InSwing(SpikeBounds(_spikes[i]))) BreakObstacle(i);

            // Gems in reach, floor ones like walls, hanging ones by the tip
            for (int g = _gems.Count - 1; g >= 0; g--)
            {
                var box = GemBounds(_gems[g]);
                bool reach = _gems[g].Top
                    ? SmashArea().Hits(new Vector2(_gems[g].X, _gems[g].Tip), 16)
                    : InSwing(box);
                if (reach) BreakGem(g);
            }

            // Also smashes any falling rock right above him
            for (int b = _bolders.Count - 1; b >= 0; b--)
            {
                var rock = _bolders[b].Bounds;
                if (InSmashRange(_bolders[b]))
                {
                    _crash.PlaceCrash(rock.Center, _bolders[b].Tint);
                    Shake(6f, 0.25f);
                    _crashSound.PlaySfx();
                    _bolders.RemoveAt(b);
                    _score += Points(BoulderPoints);
                    RunStats.Rocks++;
                    Rumble.RockBreak();
                    Kick(rock.Center, 0.45f);
                }
            }
        }

        // Boomerang Flail breaks everything it touches and keeps going (rockets stop at the first thing)
        private void FlailHits(Vector2 head)
        {
            var box = new BoundingRectangle(head.X - 18, head.Y - 18, 36, 36);
            for (int i = _spikes.Count - 1; i >= 0; i--)
                if (_spikes[i].IsWall && SpikeBounds(_spikes[i]).CollidesWith(box)) BreakObstacle(i);
            for (int g = _gems.Count - 1; g >= 0; g--)
                if (GemBounds(_gems[g]).CollidesWith(box)) BreakGem(g);
            for (int b = _bolders.Count - 1; b >= 0; b--)
                if (Vector2.Distance(_bolders[b].Bounds.Center, head) < _bolders[b].Bounds.Radius + 18 || (Flail.ChainCuts && _flail.ChainDistance(_bolders[b].Bounds.Center) < _bolders[b].Bounds.Radius)) BreakRock(b);  // maxed, the chain cuts them too
            while (RocketHitsHazard(head)) { }  // icicles, mushrooms and vine tendrils, one at a time
        }

        // A rock can be smashed when its hit circle comes within reach of his head
        private bool InSmashRange(Bolders bolder) => SmashArea().Hits(bolder.Bounds.Center, bolder.Bounds.Radius);

        // The swing's real hit area (the smash ring draws this same shape)
        private Swing SmashArea() => new Swing(_weapon, SmashPoint(), SmashReach(), _runner.GroundY - SmashPoint().Y);
        private bool InSwing(BoundingRectangle b) => SmashArea().Hits(b.Left, b.Top, b.Right, b.Bottom);

        private float SmashReach() => _weapon switch { ItemId.Pickaxe => Shop.PickReach, ItemId.QuakeHammer => 120f, ItemId.Hammer => Shop.HammerReach, _ => WallReach };

        // Golemite Charm buddy: walks beside him, goes after floor gems and low rocks just ahead when its fist is ready
        private void UpdatePet(float dt)
        {
            float me = _runner.Position.X;
            int gem = -1, rock = -1; float best = 260;
            for (int g = 0; g < _gems.Count; g++)
                if (!_gems[g].Top && _gems[g].X > me - 40 && _gems[g].X - me < best) { best = _gems[g].X - me; gem = g; }
            for (int b = 0; b < _bolders.Count; b++)
            {
                var c = _bolders[b].Bounds.Center;
                if (c.X > me - 40 && c.X - me < best && c.Y + _bolders[b].Bounds.Radius > FloorY - 140) { best = c.X - me; rock = b; gem = -1; }
            }
            Vector2? target = rock >= 0 ? _bolders[rock].Bounds.Center : gem >= 0 ? new Vector2(_gems[gem].X, FloorY) : null;
            if (!_pet.Update(dt, new Vector2(_runner.Bounds.X - 22, FloorY + 22), target, _ => FloorY + 22, x => _floor.TileAtLooping(0, FloorScroll, x, FloorTile) == GapTile)) return;
            if (rock >= 0) BreakRock(rock); else if (gem >= 0) BreakGem(gem);
        }

        // Hit box of a gemstone (the thin middle so it feels fair)
        private BoundingRectangle GemBounds((float X, bool Top, Color Tint, float Tip) gem) => gem.Top
            ? new BoundingRectangle(gem.X - gem.Tip * 0.1f, 0, gem.Tip * 0.2f, gem.Tip)  // thin middle, the whole length from the roof to the tip
            : new BoundingRectangle(gem.X - 20, SpikeBottom - 90, 40, 90);  // the middle of the rock pile, a real jump to clear

        // Little sparkles so the power ups pop while they're running
        private void GearSparkles()
        {
            var middle = new Vector2(_runner.Bounds.X + _runner.Bounds.Width / 2, _runner.Bounds.Y + _runner.Bounds.Height / 2);
            float angle = RandomHelper.NextFloat(0, MathHelper.TwoPi);
            var around = middle + new Vector2(MathF.Cos(angle), MathF.Sin(angle));
            if (_slowLeft > 0 && RandomHelper.Next(0, 2) == 0) _hoverDust.PlaceDust(new Vector2(RandomHelper.NextFloat(0, Game1.VirtualWidth), RandomHelper.NextFloat(60, FloorY)), new Color(120, 160, 255));
            if (_reviveGlow > 0) _hoverDust.PlaceDust(middle + (around - middle) * RandomHelper.NextFloat(20, 60), new Color(255, 220, 110));
        }

        /// <summary>
        /// Runs the end of the level, clears obstacles, rolls the door in, then walks him through it
        /// </summary>
        private void UpdateEnding(float dt)
        {
            float width = ScreenManager.GraphicsDevice.Viewport.Width;
            if (_endPhase == 0 && !CaveZones.Endless && _scrollTime >= EndTime - ClearTime)  // endless never reaches the door
            {
                _endPhase = 1;
                _noGapFrom = FloorScroll + width + Tilemap.TileSize * 2;  // only floor that's not on screen yet goes solid
            }
            if (_endPhase == 0) return;

            // Nothing new shows up from here on
            _spawnTimer = 0; _spikeTimer = 99; _laserTimer = 99; _gemTimer = 99; _diamondTimer = 99; _iceTimer = 99; _vineTimer = 99; _mushTimer = 99;

            switch (_endPhase)
            {
                case 1:
                    if (_scrollTime >= EndTime) { _endPhase = 2; _doorX = _doorStartX = width + _doorTexture.Width / 12f; }
                    break;
                case 2:
                    // Slides in with the floor, slowing down (constant braking) so it stops dead center
                    _doorX -= _scrollStep;
                    float left = _doorX - width / 2;
                    _scrollSpeed = MathF.Max(0.06f, MathF.Sqrt(MathHelper.Clamp(left / (_doorStartX - width / 2), 0, 1)));
                    if (left <= 1)
                    {
                        _doorX = width / 2;
                        _scrollSpeed = 0;
                        _endPhase = 3;
                        _runner.AutoWalkTo = _doorX;
                    }
                    break;
                case 3:
                    if (MathF.Abs(_runner.Position.X - _doorX) <= 3)
                    {
                        _endPhase = 4;
                        ScreenManager.AddScreen(new PromptScreen("Something big waits inside...", "Are you ready, or shop first?", "Enter", "Shop first", () => { _endPhase = 5; _endTimer = 0; _shockwaveSound.PlaySfx(0.6f, -0.6f, 0f); }, runMusic: true, thirdLabel: "Gear", third: () => { }));  // low rumble once you say go
                    }
                    break;
                case 5:
                    // Rumble, the door and the whole screen shake before it gives
                    _endTimer += dt;
                    Shake(3f + 4f * _endTimer / RumbleTime, 0.1f);
                    if (RandomHelper.Next(0, 3) == 0) _rockDust.PlaceDust(new Vector2(_doorX + RandomHelper.NextFloat(-120, 120), SpikeBottom - RandomHelper.NextFloat(0, 180)), new Color(120, 110, 100));
                    if (_endTimer > RumbleTime)
                    {
                        _endPhase = 6; _endTimer = 0; Shake(12f, 0.35f); _crashSound.PlaySfx(0.9f, -0.4f, 0f);  // BOOM it flies open
                        var middle = new Vector2(_doorX, FloorY - _doorTexture.Height / 2f);
                        for (int k = 0; k < 14; k++)
                        {
                            float a = k * MathHelper.TwoPi / 14 + RandomHelper.NextFloat(-0.2f, 0.2f);
                            _stars.Add((middle, new Vector2(MathF.Cos(a), MathF.Sin(a)) * RandomHelper.NextFloat(220, 360), 0));
                        }
                    }
                    break;
                case 6:
                    _endTimer += dt;
                    Shake(10f, 0.1f);  // keeps rattling while it opens
                    if (_endTimer > DoorFrameTime * 2f) { _endPhase = 7; _endTimer = 0; }
                    break;
                case 7:
                    _endTimer += dt;
                    if (_endTimer > 1.1f)
                    {
                        // In he goes, down the hallway into the boss arena (gems get paid out at the end of the arena)
                        _endPhase = 8;
                        _score += DoorClearBonus;
                        _isGameOver = true;
                        _dash.IsEmitting = false;
                        _drillLoop.Stop();
                        ExitScreen();
                        ScreenManager.AddScreen(new ArenaScreen(_score));
                    }
                    break;
            }
        }

        private void BreakGem(int g)
        {
            var box = GemBounds(_gems[g]);
            _crash.PlaceCrash(new Vector2(_gems[g].X, box.Top + box.Height / 2), _gems[g].Tint);
            _crashSound.PlaySfx(0.8f, 0.5f, 0f);  // higher pitch, sounds glassy
            Sfx.Play("gem", 0.2f);
            Shake(4f, 0.2f);
            _score += Points(GemPoints);
            RunStats.Gems++;
            _gems.RemoveAt(g);
        }

        /// <summary>
        /// Gemstones slide in like spikes, floor ones anywhere, hanging ones only in the middle cave
        /// </summary>
        private void UpdateGems(float dt)
        {
            float width = ScreenManager.GraphicsDevice.Viewport.Width;
            _gemTimer -= dt;
            if (_gemTimer <= 0)
            {
                // Floor gems come from the spike slot now, this timer only hangs gems from the roof in the middle cave
                bool top = true;
                float tip = RandomHelper.NextFloat(GemTipMin, GemTipMax);  // random size, never huge
                float x = width + GemHalf(tip) + 10;  // starts just off screen
                if (CaveZones.Kind(CaveZones.At(_scrollTime).From) < 1 && !Only(Settings.Obstacle.Crystals)) _gemTimer = 1f;  // orange and green caves only
                else if (!Fits(x - GemHalf(tip), x + GemHalf(tip), GemLane(tip), 40)) _gemTimer = 0.3f;  // not over holes, nothing it would overlap or trap him with
                else
                {
                    _gems.Add((x, top, CaveZones.BarColors[CaveZones.At(_scrollTime).From], tip));  // shards in the cave color
                    Spawned();
                    _gemTimer = RandomHelper.NextFloat(MathHelper.Lerp(5f, 3f, Difficulty), MathHelper.Lerp(8f, 5f, Difficulty));  // orange cave is the hard one, these come often
                }
            }

            for (int g = _gems.Count - 1; g >= 0; g--)
            {
                _gems[g] = (_gems[g].X - _scrollStep, _gems[g].Top, _gems[g].Tint, _gems[g].Tip);
                if (_safeTime <= 0 && _hurtTime <= 0 && _runner.Bounds.CollidesWith(GemBounds(_gems[g])))
                {
                    if (Blocked()) { BreakGem(g); continue; }
                    Hurt(GemDamage, _gems[g].Tint, DeathCause.Crystal);
                    if (_isGameOver || _safeTime > 0) return;
                }
                if (_gems[g].X < -60) _gems.RemoveAt(g);
            }
        }

        /// <summary>
        /// Diamonds show up in a line, a jump arc or a zigzag, grab them for points
        /// </summary>
        private void UpdateDiamonds(float dt)
        {
            float width = ScreenManager.GraphicsDevice.Viewport.Width;
            _diamondTimer -= dt;
            if (_diamondTimer <= 0)
            {
                _diamondTimer = RandomHelper.NextFloat(4f, 7f);  // a lil more often
                // Arcs only go over holes (centered on the hole so following them jumps you over), otherwise a line or zigzag
                float start = width + 30;
                float ground = FloorY - 40;
                bool arc = false;
                bool HoleAt(float sx) => _floor.TileAtLooping(0, FloorScroll, sx, FloorTile) >= 9;  // gap plus its crumbly edges
                for (float ahead = 0; ahead < 700 && !arc; ahead += 4)
                {
                    if (!HoleAt(width + ahead) || (ahead > 0 && HoleAt(width + ahead - 4))) continue;  // start of a hole
                    float end = ahead;
                    while (HoleAt(width + end + 4)) end += 4;
                    float center = width + (ahead + end) / 2;
                    if (center - 3 * 38 >= width + 30) { arc = true; start = center - 3 * 38; }  // middle diamond lands right over the middle
                    else ahead = end;  // too close to center an arc on, skip past it
                }
                if (!arc && HoleAt(width + 60)) { _diamondTimer = 0.5f; return; }  // dont lay floor diamonds into a hole, try again in a sec
                _spawns++;  // lets a combo's diamond step know it showed up
                foreach (var (dx, dy) in arc ? DiamondArc() : DiamondPatterns[RandomHelper.Next(0, DiamondPatterns.Length - 1)])
                {
                    float y = ground + dy;
                    var spot = new BoundingRectangle(start + dx - 20, y - 20, 40, 40);
                    if (_spikes.Exists(sp => SpikeBounds(sp).CollidesWith(spot))) continue;  // never inside a spike or wall, near hanging gems is fine (risky grab)
                    _diamonds.Add(new Vector2(start + dx, y));
                }
            }

            var me = _runner.Bounds;
            for (int d = _diamonds.Count - 1; d >= 0; d--)
            {
                _diamonds[d] -= new Vector2(_scrollStep, 0);
                if (RandomHelper.Next(0, 40) == 0) _hoverDust.PlaceDust(_diamonds[d] + new Vector2(RandomHelper.NextFloat(-8, 8), -6), new Color(220, 250, 255));  // twinkle
                if (me.CollidesWith(new BoundingRectangle(_diamonds[d].X - 10, _diamonds[d].Y - 10, 20, 20)))
                {
                    _score += DiamondPoints;
                    _hoverDust.PlaceDust(_diamonds[d], new Color(150, 240, 255));
                    Sfx.Play("diamond", 0.25f);  // little ding
                    _coinPops.Add((_diamonds[d], 0));
                    Achievements.Add("diamonds");
                    _diamonds.RemoveAt(d);
                }
                else if (_diamonds[d].X < -30) _diamonds.RemoveAt(d);
            }
        }

        // Diamond shapes as offsets from the first one (x along, y up from the floor line), the jump arc is saved for holes
        private static (float, float)[] DiamondArc() => Enumerable.Range(0, 7).Select(k => (k * 38f, -150 * MathF.Sin(MathHelper.Pi * k / 6))).ToArray();
        private static readonly (float, float)[][] DiamondPatterns =
        {
            Enumerable.Range(0, 7).Select(k => (k * 38f, 0f)).ToArray(),                                   // line along the floor
            Enumerable.Range(0, 7).Select(k => (k * 38f, k % 2 == 0 ? 0f : -80f)).ToArray(),               // zigzag, hop hop
            Enumerable.Range(0, 6).Select(k => (k * 38f, -k * 22f)).ToArray(),                             // stairs going up, jump at the end
            Enumerable.Range(0, 10).Select(k => (k % 5 * 38f, k < 5 ? 0f : -45f)).ToArray(),               // two rows stacked
            Enumerable.Range(0, 8).Select(k => (k * 38f, -40 - 35 * MathF.Sin(k * 0.9f))).ToArray(),       // wave
            new (float, float)[] { (0, -40), (38, -80), (38, 0), (76, -120), (76, -40), (114, -80), (114, 0), (152, -40) },  // big diamond shape (heh)
        };

        // Flat band in front of his chest, the drill only gets what's in it (long but thin, so aim matters)
        private BoundingRectangle DrillBand()
        {
            var r = _runner.Bounds;
            return new BoundingRectangle(r.X + r.Width / 2, r.Y + 22, r.Width / 2 + DrillReach, 26);
        }

        // Closest thing in the band, kind 0 = wall, 1 = rock, 2 = gem (crystal spikes are too hard for it)
        private (int Kind, int Index) DrillTarget()
        {
            var band = DrillBand();
            (int, int) best = (-1, -1);
            float bestX = float.MaxValue;
            void Try(int kind, int index, float x, bool hit) { if (hit && x < bestX) { bestX = x; best = (kind, index); } }
            for (int i = 0; i < _spikes.Count; i++) Try(0, i, SpikeBounds(_spikes[i]).Left, _spikes[i].IsWall && band.CollidesWith(SpikeBounds(_spikes[i])));
            for (int b = 0; b < _bolders.Count; b++) Try(1, b, _bolders[b].Bounds.Center.X, band.CollidesWith(_bolders[b].Bounds));
            for (int g = 0; g < _gems.Count; g++) Try(2, g, GemBounds(_gems[g]).Left, band.CollidesWith(GemBounds(_gems[g])));
            return best;
        }

        // Where the cracks go on the target
        private Vector2 DrillPoint((int Kind, int Index) t)
        {
            var band = DrillBand();
            return t.Kind switch
            {
                0 => new Vector2(SpikeBounds(_spikes[t.Index]).Left + 6, band.Y + band.Height / 2),
                1 => _bolders[t.Index].Bounds.Center,
                _ => new Vector2(_gems[t.Index].X, GemBounds(_gems[t.Index]).Top + GemBounds(_gems[t.Index]).Height / 2),
            };
        }

        /// <summary>
        /// Holding the drill on something cracks it more and more till it breaks (walls take the longest)
        /// </summary>
        private void UpdateDrill(float dt)
        {
            DrillHazards();
            var target = DrillTarget();
            if (target != _drillLast) _drillProgress = 0;  // moved onto something new, start over
            _drillLast = target;
            if (target.Kind < 0) return;

            bool maxed = Shop.IsMaxed(ItemId.Drill);
            float time = target.Kind switch { 0 => 0.7f, 1 => 0.3f, _ => 0.4f } * (maxed ? 0.5f : 1f);
            _drillProgress += dt / time;
            if (RandomHelper.Next(0, 2) == 0) _rockDust.PlaceDust(DrillPoint(target), new Color(200, 190, 170));  // grinding dust
            if (_drillProgress < 1) return;

            if (target.Kind == 0) BreakObstacle(target.Index);
            else if (target.Kind == 1) BreakRock(target.Index);
            else BreakGem(target.Index);
            _drillProgress = 0;
            _drillLast = (-1, -1);
        }

        // Jagged cracks spreading from the drill point, more of them and longer as it gets close to breaking
        private void DrawDrillCracks()
        {
            if (_drillProgress <= 0 || _drillLast.Kind < 0) return;
            var target = DrillTarget();
            if (target != _drillLast) return;
            var center = DrillPoint(target);
            int cracks = 2 + (int)(_drillProgress * 5);
            for (int c = 0; c < cracks; c++)
            {
                // same angles every frame so the cracks grow instead of jumping around
                float angle = c * 2.4f + 0.7f;
                var p = center;
                for (int seg = 0; seg < 3; seg++)
                {
                    angle += (c * 7 + seg * 3) % 5 * 0.25f - 0.5f;
                    float length = 6 + 10 * _drillProgress;
                    var next = p + new Vector2(MathF.Cos(angle), MathF.Sin(angle)) * length;
                    var line = next - p;
                    ScreenManager.SpriteBatch.Draw(_pixel, p, null, new Color(20, 15, 10) * 0.9f * TransitionAlpha, MathF.Atan2(line.Y, line.X), new Vector2(0, 0.5f), new Vector2(line.Length(), 2), SpriteEffects.None, 0f);
                    p = next;
                }
            }
        }


        // Circle outline made of small square dots
        private void DrawSwipe()
        {
            // 0 to 1 over the swipe, the arc grows from above his head down to in front of his feet
            float t = 1 - _swipeLeft / SwipeLength;
            float start = -MathHelper.PiOver2;
            bool around = _weapon == ItemId.QuakeHammer;  // the quake is a 180 overhead slam on a wide oval, top of his head down to the floor in front
            float p = MathF.Min(1, t * 2);
            if (around) p *= p;  // speeds up as it comes down so it lands hard
            float end = start + MathHelper.Pi * (around ? 1f : 0.85f) * p;
            float fade = MathF.Min(1, (1 - t) * 2);   // fades out over the second half
            var center = SmashPoint();
            float rx = around ? _swipeReach * 1.3f : _swipeReach, ry = around ? MathHelper.Clamp(_runner.GroundY - center.Y, 40, 140) : _swipeReach;
            Vector2 On(float a) => center + new Vector2(MathF.Cos(a) * rx, MathF.Sin(a) * ry);

            // The hammer swings from his shoulder along the arc (art points up-right, about -56 degrees)
            var shoulder = around ? center : new Vector2(_runner.Bounds.X + _runner.Bounds.Width / 2, _runner.Bounds.Y + 40);
            var tip = On(end);
            float swing = MathF.Atan2(tip.Y - shoulder.Y, tip.X - shoulder.X) + MathHelper.ToRadians(around ? IceArtAngle : 56);
            bool pick = _weapon == ItemId.Pickaxe;
            if (pick)  // holy glow around the Sacred Pick's head
                ScreenManager.SpriteBatch.Draw(_glowTexture, tip, null, new Color(255, 225, 130, 0) * 0.9f * fade * TransitionAlpha, 0f, new Vector2(8), 4.5f + 0.5f * MathF.Sin(_scrollTime * 20), SpriteEffects.None, 0f);
            ScreenManager.SpriteBatch.Draw(pick ? _pickaxeTexture : around ? _iceHammerTexture : _hammerTexture, shoulder, null, Color.White * fade * TransitionAlpha, swing, pick ? new Vector2(9, 90) : around ? IceGrip : new Vector2(6, 92), around ? Vector2.Distance(shoulder, tip) / IceArtLength : 1f, SpriteEffects.None, 0f);  // stretched to reach the oval

            // Thick dots along the arc, thinner and dimmer toward the tail
            for (float a = start; a <= end; a += 0.04f)
            {
                float along = (a - start) / (end - start + 0.001f);
                int size = (int)(4 + 6 * along);
                var dot = On(a);
                ScreenManager.SpriteBatch.Draw(_pixel, new Rectangle((int)dot.X - size / 2, (int)dot.Y - size / 2, size, size), Color.White * along * fade * TransitionAlpha);
            }
        }

        // Thin hollow ring (lots of 2px dots packed so close it reads as a solid line)
        private float _ringAlpha = 1f;  // smash ring fade
        // 1px outline of a hitbox for the Hitboxes setting
        private void DrawBox(BoundingRectangle b, Color color)
        {
            var sb = ScreenManager.SpriteBatch;
            sb.Draw(_pixel, new Rectangle((int)b.X, (int)b.Y, (int)b.Width, 1), color);
            sb.Draw(_pixel, new Rectangle((int)b.X, (int)(b.Y + b.Height) - 1, (int)b.Width, 1), color);
            sb.Draw(_pixel, new Rectangle((int)b.X, (int)b.Y, 1, (int)b.Height), color);
            sb.Draw(_pixel, new Rectangle((int)(b.X + b.Width) - 1, (int)b.Y, 1, (int)b.Height), color);
        }

        private void DrawDottedCircle(Vector2 center, float radius, Color color)
        {
            int steps = Math.Max(48, (int)(radius * 3.2f));  // about 2px apart
            for (int a = 0; a < steps; a++)
            {
                var dot = center + new Vector2(MathF.Cos(a * MathHelper.TwoPi / steps), MathF.Sin(a * MathHelper.TwoPi / steps)) * radius;
                ScreenManager.SpriteBatch.Draw(_pixel, new Rectangle((int)dot.X - 1, (int)dot.Y - 1, 2, 2), color);
            }
        }

        /// <summary>
        /// Draws an ability icon, dim while recharging and refilling from the bottom with the seconds left on it, its key under it when ready
        /// </summary>
        private SoundEffect _notReadySound;
        private readonly Dictionary<Texture2D, Rectangle> _iconRects = new();  // where each HUD icon got drawn, so a press can squash it

        // Pressed while it's still recharging, squash the icon anyway and bonk
        private void NotReady(Texture2D icon)
        {
            if (icon != null && _iconRects.TryGetValue(icon, out var rect)) MenuButton.Trigger(rect);
            _notReadySound.PlaySfx(0.6f, 0f, 0f);
        }

        private readonly Dictionary<float, float> _lastCooldown = new();  // icon x -> cooldown last frame, a jump up means it just got used
        private void DrawCooldownIcon(Texture2D icon, Vector2 position, float cooldownLeft, float cooldown, string key, int stored = -1, int max = 1, float refill = 0)
        {
            if (icon == null) return;  // empty slot
            var full = new Rectangle((int)position.X, (int)position.Y, Hud.TrayIcon, Hud.TrayIcon);
            _iconRects[icon] = full;
            if (_lastCooldown.TryGetValue(position.X, out float before) && cooldownLeft > before + 0.01f) MenuButton.Trigger(full);  // just used, squash it
            _lastCooldown[position.X] = cooldownLeft;
            var squashed = MenuButton.Squash(full, false);
            var spriteBatch = ScreenManager.SpriteBatch;
            var font = ScreenManager.MenuFont;
            float iconScale = Hud.TrayIcon / (float)icon.Width;  // HUD art is 64px, shrunk to fit the tray
            float size = icon.Width * iconScale;

            int fillHeight = (int)(icon.Height * (1 - cooldownLeft / cooldown));
            var fill = new Rectangle(0, icon.Height - fillHeight, icon.Width, fillHeight);
            var squashScale = new Vector2(squashed.Width / (float)icon.Width, squashed.Height / (float)icon.Height);
            spriteBatch.Draw(icon, squashed.Location.ToVector2(), null, Color.White * 0.3f * TransitionAlpha, 0f, Vector2.Zero, squashScale, SpriteEffects.None, 0f);
            spriteBatch.Draw(icon, squashed.Location.ToVector2() + new Vector2(0, fill.Y * squashScale.Y), fill, Color.White * TransitionAlpha, 0f, Vector2.Zero, squashScale, SpriteEffects.None, 0f);
            if (stored < 0) { stored = cooldownLeft <= 0 ? 1 : 0; refill = cooldown > 0 ? 1 - cooldownLeft / cooldown : 1; }  // one charge, just the cooldown
            Hud.ChargeBar(spriteBatch, _pixel, Hud.TrayBar(position), stored, max, refill, TransitionAlpha);
            Hud.CornerKey(spriteBatch, ScreenManager.MenuFont, key, squashed, TransitionAlpha);

            if (cooldownLeft > 0)
            {
                string label = cooldownLeft.ToString("0.0");
                var numbers = ScreenManager.NumberFont;
                Vector2 labelSize = numbers.MeasureString(label) * 0.42f;
                spriteBatch.DrawString(numbers, label, new Vector2(position.X + (size - labelSize.X) / 2, position.Y + (size - labelSize.Y) / 2), Color.White * TransitionAlpha, 0f, Vector2.Zero, 0.42f, SpriteEffects.None, 0f);
            }
        }

        // Where a pillar is drawn, stretched from the top of the screen to the floor
        private Rectangle WallRectangle(float x) => new Rectangle((int)(x - _wallTexture.Width / 2f), 0, _wallTexture.Width, (int)SpikeBottom + 8);

        /// <summary>
        /// Hit box of a ground obstacle (the whole wall, or just the thin middle of a crystal)
        /// </summary>
        private BoundingRectangle SpikeBounds((float X, bool IsWall) spike)
        {
            return spike.IsWall
                ? new BoundingRectangle(WallRectangle(spike.X).X, 0, _wallTexture.Width, SpikeBottom)
                : new BoundingRectangle(spike.X - 24, SpikeBottom - 66, 48, 66);
        }

        /// <summary>
        /// Drops a rock at an X position, unless a rock close beside it is still near the top (so they don't stack)
        /// </summary>
        private void SpawnBolder(float x)
        {
            x = MathHelper.Clamp(x, RockMinX, RockMaxX);
            var ahead = _bolders.FindLast(b => MathF.Abs(b.Position.X - x) < 130);
            if (ahead != null && ahead.Position.Y < 250) return;

            // Never faster than the rock ahead in its path, so it can't catch up and overlap
            var bolder = new Bolders(x, ahead?.FallSpeed ?? float.MaxValue);
            bolder.LoadContent(_content);
            _bolders.Add(bolder);
        }

        /// <summary>
        /// Takes damage (unless still blinking from the last hit) and flashes red by how much it hurt, ending the run at 0
        /// </summary>
        private void Hurt(float damage, Color color, DeathCause cause)
        {
            if (_hurtTime > 0 || Settings.Invincible) return;
            Sfx.Play("hurt", 0.7f);
            RunStats.Hurt();          // combo's gone
            HitStop.Freeze(0.07f);
            _dmgFrom = _dmgFill > 0 ? DamageGhost() : _healFill > 0 ? ShownHealth() : _health;
            _healFill = 0;  // a hit cancels a heal still filling
            _health -= damage;
            _dmgFill = HealFillTime;
            if (_health <= 0.001f)
            {
                Crash(color, cause);
                return;
            }
            _hurtTime = 1f;
            _flashTime = 0.4f;
            _flashStrength = MathHelper.Clamp(damage * 2, 0.3f, 1f);
            Shake(4f + 8f * damage, 0.3f);
            _crashSound.PlaySfx();
        }

        // Points per smash, the combo multiplies them (the Lucky Charm boosts gems instead)
        private static int Points(int points) => RunStats.Points(points);

        /// <summary>
        /// Ends the run with a burst in the color of what hit him, shake, crash sound and music off
        /// </summary>
        private void Crash(Color color, DeathCause cause)
        {
            if (Settings.Invincible) return;
            cause = Blame(cause);  // vines and mushrooms take the credit
            // Phoenix Heart, back up once with some health and a moment to get clear
            if (_armor == ItemId.PhoenixHeart && !_revived)
            {
                _revived = true;
                Heal(MathF.Max(0.05f, _maxHealth * Shop.Value(ItemId.PhoenixHeart)), false);
                _safeTime = 2f;
                _hurtTime = 0;
                _falling = false;
                _runner.Revive();
                _fx.Play(SpriteFx.Kind.LevelUp, RunnerFeet(), 1.5f, null, false, 1f, RunnerFeet);  // second life
                Shake(8f, 0.4f);
                _reviveSound.PlaySfx(0.8f, 0f, 0f);  // aaaaah
                _reviveGlow = 2f;
                _spikes.RemoveAll(s => _runner.Bounds.CollidesWith(SpikeBounds(s)));  // dont come back inside a wall lol
                return;
            }

            _crash.PlaceCrash(_runner.Position - new Vector2(0, 60), color);
            _dash.IsEmitting = false; // Stop the trail when he's hit
            Shake(12f, 0.5f);         // Big shake on crash
            _isGameOver = true;       // End the game
            Rumble.Death();
            _drillLoop.Stop();
            _crashSound.PlaySfx();       // Play Crash sound
            Music.Stop();             // fade the music out
            _health = 0;              // walls kill outright
            _flashTime = 1f;          // stays red while frozen
            _flashStrength = 1f;
            Shop.AddGems(RunStats.GemsFor(_score));
            ScreenManager.AddScreen(new GameOverScreen(this, _score, cause));
        }

        public override void HandleInput(GameTime gameTime, InputState input)
        {
            // Esc / P / Start pauses
            if (!_isGameOver && (input.IsNewKeyOnly(Keys.Escape) || input.IsNewKeyPress(Keys.P) || input.IsNewButtonPress(Buttons.Start)))
            {
                _drillLoop.Stop();
                ScreenManager.AddScreen(new PauseScreen(this));
                return;
            }

            // Smash (Update uses it)
            if (Controls.IsPressed(PlayerAction.Smash)) _smashPressed = true;

        }

        private Texture2D _darkHole;  // black with a soft see-through circle in the middle
        private const float LightRadius = 450f, LightWidth = 820f;  // tall enough for jumps, a bit tighter around him
        private static readonly (float Dark, float Size)[] CaveLight = { (0.45f, 1.3f), (0.6f, 1.15f), (0.74f, 1f) };  // blue, ember, moss

        private void DrawDarkness(SpriteBatch spriteBatch, Vector2 light, Matrix shake)
        {
            if (_darkHole == null)
            {
                const int N = 128;
                var data = new Color[N * N];
                for (int y = 0; y < N; y++)
                    for (int x = 0; x < N; x++)
                    {
                        float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(N / 2f)) / (N / 2f);
                        data[y * N + x] = Color.Black * MathHelper.SmoothStep(0, 1, MathHelper.Clamp((d - 0.3f) / 0.7f, 0, 1));
                    }
                _darkHole = new Texture2D(ScreenManager.GraphicsDevice, N, N);
                _darkHole.SetData(data);
            }
            var (dark, size) = CaveLight[CaveZones.Kind(CaveZones.At(_scrollTime).From)];
            var color = new Color(4, 8, 24) * dark * TransitionAlpha;
            float rw = LightWidth * size, rh = LightRadius * size;
            var hole = new Rectangle((int)(light.X - rw), (int)(light.Y - rh), (int)rw * 2, (int)rh * 2);  // stretched into a wide oval
            var screen = new Rectangle(-60, -60, Game1.VirtualWidth + 120, Game1.VirtualHeight + 120);  // extra so shake never shows an edge
            spriteBatch.Begin(transformMatrix: shake);
            spriteBatch.Draw(_darkHole, hole, color);
            // Plain dark everywhere the circle doesn't reach
            spriteBatch.Draw(_pixel, new Rectangle(screen.X, screen.Y, screen.Width, Math.Max(0, hole.Y - screen.Y)), color);
            spriteBatch.Draw(_pixel, new Rectangle(screen.X, hole.Bottom, screen.Width, Math.Max(0, screen.Bottom - hole.Bottom)), color);
            spriteBatch.Draw(_pixel, new Rectangle(screen.X, hole.Y, Math.Max(0, hole.X - screen.X), hole.Height), color);
            spriteBatch.Draw(_pixel, new Rectangle(hole.Right, hole.Y, Math.Max(0, screen.Right - hole.Right), hole.Height), color);
            spriteBatch.End();
        }

        public override void Draw(GameTime gameTime)
        {
            var spriteBatch = ScreenManager.SpriteBatch;
            var font = ScreenManager.MenuFont;
            var viewport = ScreenManager.GraphicsDevice.Viewport;

            // The world that will get shaked
            var shake = Matrix.CreateTranslation(_shakeOffset.X, _shakeOffset.Y, 0) * KickMatrix(ScreenManager.GraphicsDevice.Viewport);
            spriteBatch.Begin(transformMatrix: shake);

            // Which cave color we're in, during a fade the next color gets drawn over the old one a lil more each frame
            var (zoneFrom, zoneTo, zoneBlend) = CaveZones.At(_scrollTime);
            var zonePasses = zoneBlend > 0 ? new[] { (zoneFrom, 1f), (zoneTo, zoneBlend) } : new[] { (zoneFrom, 1f) };

            // Cave layers scroll left so he looks like he's running deeper in. The screen is still a lil big to allow for shake to look good
            for (int i = 0; i < _caveLayers.Length; i++)
            {
                float offset = (Travelled(_scrollTime) * CaveLayerInfo[i].Speed + CaveLayerInfo[i].Shift) % _caveLayers[i].Width;  // moves with the floor
                foreach (var (zone, weight) in zonePasses)
                {
                    var texture = _caveLayerZones[i][zone];
                    var color = CaveLayerInfo[i].Tint * weight * TransitionAlpha;
                    for (float x = -MathF.Floor(offset) - 16; x < viewport.Width + 16; x += texture.Width)
                    {
                        spriteBatch.Draw(texture, new Vector2(x, CaveLayerInfo[i].Y), color);
                    }
                }
            }

            // The tilemap floor scrolls at the same speed the spikes slide so everything looks stuck to it
            foreach (var (zone, weight) in zonePasses)
            {
                _floor.Tileset = _floorZones[zone];
                _floor.DrawLooping(spriteBatch, 0, FloorScroll, FloorY + FloorDrawDrop, Color.White * weight * TransitionAlpha, viewport.Width, FloorTile);
            }
            var pitTint = Color.Lerp(PitTints[CaveZones.Kind(Math.Max(0, zoneFrom))], PitTints[CaveZones.Kind(Math.Max(0, zoneTo))], zoneBlend) * TransitionAlpha;
            float pitTime = (float)gameTime.TotalGameTime.TotalSeconds;
            for (float x = Tilemap.TileSize / 2 - FloorScroll % Tilemap.TileSize; x < viewport.Width + Tilemap.TileSize; x += Tilemap.TileSize)
            {
                if (_floor.TileAtLooping(0, FloorScroll, x, FloorTile) != GapTile || _floor.TileAtLooping(0, FloorScroll, x) is >= 12 and <= 14) continue;  // (12-14 = the rope swing pit, stays open)
                float column = MathF.Floor((FloorScroll + x) / Tilemap.TileSize) * 0.37f;  // each one a bit out of step
                _fx.DrawLoop(spriteBatch, SpriteFx.Kind.PitIce, new Vector2(x, FloorY + 32), 0.9f, pitTint, pitTime * 0.6f + column);
            }
            DrawNoLaserSign();
            DrawFlags();
            DrawFloorDecor(Color.Lerp(DecorTints[CaveZones.Kind(Math.Max(0, zoneFrom))], DecorTints[CaveZones.Kind(Math.Max(0, zoneTo))], zoneBlend));

            // Turrets dropping out of the roof, a thin blinking aim line while it charges
            foreach (var (x, time, _) in _lasers)
            {
                var eye = LaserEye(x, time);
                if (time < LaserWarn && time > TurretSlide && (int)(time * 12) % 2 == 0)
                    Segment(eye, new Vector2(x, FloorY), 2f, new Color(80, 200, 255) * 0.6f * TransitionAlpha);
                spriteBatch.Draw(_turretTexture, new Vector2(x - _turretTexture.Width / 2f, eye.Y - TurretBottom), Color.White * TransitionAlpha);
                float charge = MathHelper.Clamp(time / LaserWarn, 0, 1);
                if (time < LaserWarn + LaserFire)
                    spriteBatch.Draw(_glowTexture, eye, null, new Color(80, 190, 255) * charge * 0.8f * TransitionAlpha, 0f, new Vector2(8), 0.6f + 1.8f * charge, SpriteEffects.None, 0f);  // eye winds up
            }

            // The end door with the cave wall closing everything off on the far side
            if (_endPhase >= 2)
            {
                int frameWidth = _doorTexture.Width / 6;
                int frame = _endPhase < 6 ? 0 : _endPhase == 6 && _endTimer < DoorFrameTime ? 3 : 5;  // skips the in between frames
                int jitter = _endPhase == 5 ? RandomHelper.Next(-2, 2) : _endPhase == 6 ? RandomHelper.Next(-5, 5) : 0;  // rattles while it rumbles
                // Right before it opens it rocks back and forth on its bottom +-6 degrees
                float rattle = _endPhase == 5 && _endTimer > RumbleTime - RattleTime ? MathHelper.ToRadians(6f) * MathF.Sin((_endTimer - (RumbleTime - RattleTime)) / RattleTime * MathHelper.TwoPi * 3) : 0f;
                spriteBatch.Draw(_doorTexture, new Vector2(_doorX + jitter, FloorY + 10), new Rectangle(frame * frameWidth, 0, frameWidth, _doorTexture.Height),
                    new Color(62, 62, 68) * TransitionAlpha, rattle, new Vector2(frameWidth / 2f, _doorTexture.Height), 1f, SpriteEffects.None, 0f);  // dark grey, the boss is behind it
                // Burst of stars, little 4 point sparkles that shrink as they fade
                foreach (var (pos, _, age) in _stars)
                {
                    float t = age / StarLife;
                    int arm = (int)(10 * (1 - t)) + 2;
                    var c = Color.Lerp(Color.White, new Color(255, 220, 120), t) * (1 - t) * TransitionAlpha;
                    spriteBatch.Draw(_pixel, new Rectangle((int)pos.X - arm, (int)pos.Y - 1, arm * 2, 3), c);
                    spriteBatch.Draw(_pixel, new Rectangle((int)pos.X - 1, (int)pos.Y - arm, 3, arm * 2), c);
                }
            }

            // Draw the ground obstacles, walls and crystals take on the cave color too
            foreach (var spike in _spikes)
            {
                foreach (var (zone, weight) in zonePasses)
                {
                    if (spike.IsWall)
                        spriteBatch.Draw(_wallZones[zone], WallRectangle(spike.X), Color.White * weight * TransitionAlpha);
                    else
                        spriteBatch.Draw(_spikeZones[zone], new Vector2(spike.X - SpikeSource.Width / 2f, SpikeBottom - SpikeSource.Height), SpikeSource, Color.White * weight * TransitionAlpha);
                }
            }

            // Gemstones, floor ones point up, roof ones hang down (flipped)
            foreach (var gem in _gems)
            {
                var box = GemBounds(gem);
                if (gem.Top)
                {
                    // Scaled evenly (no stretching), hangs from the roof down to its tip so bigger ones reach lower
                    int h = (int)(gem.Tip / (1 - GemBuried)), w = h * _gemTexture.Width / _gemTexture.Height;
                    foreach (var (zone, weight) in zonePasses)
                        spriteBatch.Draw(_gemZones[zone], new Rectangle((int)gem.X - w / 2, (int)gem.Tip - h, w, h), null, Color.White * weight * TransitionAlpha, 0f, Vector2.Zero, SpriteEffects.FlipVertically, 0f);
                }
                else
                    foreach (var (zone, weight) in zonePasses)
                        spriteBatch.Draw(_gemZones[zone], new Rectangle((int)gem.X - _gemTexture.Width / 2, (int)SpikeBottom - _gemTexture.Height + 4, _gemTexture.Width, _gemTexture.Height), Color.White * weight * TransitionAlpha);
            }
            DrawHazards();

            // Diamonds are 3D gems that spin and bob, SpriteBatch has to stop while the 3D draws then pick back up
            if (_diamonds.Count > 0)
            {
                spriteBatch.End();
                foreach (var d in _diamonds)
                    _gem3D.Draw(new Vector2(d.X, d.Y + 3 * MathF.Sin(_scrollTime * 5 + d.X * 0.05f)), 11f, _scrollTime * 3 + d.X * 0.02f, shake, TransitionAlpha);
                spriteBatch.Begin(transformMatrix: shake);
            }
            DrawDrillCracks();

            // Blinking red ! at the right edge while a wall is still off screen
            foreach (var spike in _spikes)
            {
                if (spike.IsWall && WallRectangle(spike.X).Left > viewport.Width && (int)(_scrollTime * 10) % 2 == 0)
                {
                    spriteBatch.DrawString(font, "!", new Vector2(viewport.Width - 40, 200), Color.Red * TransitionAlpha, 0f, Vector2.Zero, 2f, SpriteEffects.None, 0f);
                }
            }


            // Rockets, the foam rocket pointing where it flies (the flame glows in the light pass)
            foreach (var (rocket, angle) in _rockets)
            {
                // Rotated to where it's flying, body trails behind the tip
                spriteBatch.Draw(_rocketTexture, rocket, null, Color.White * TransitionAlpha, angle, new Vector2(_rocketTexture.Width, _rocketTexture.Height / 2f), 1.3f, SpriteEffects.None, 0f);
            }

            // Smash swipe in front of him
            if (_swipeLeft > 0) DrawSwipe();
            _flail.Draw(spriteBatch, _pixel, TransitionAlpha);

            // Smash range ring around his head (bright when ready), rocks inside it get a yellow ring
            if (!_isGameOver && SmashRingOpacity > 0 && _weapon != ItemId.BoomerangFlail)  // the flail flies way past any ring
            {
                var head = SmashPoint();
                // Sits at 15% while recharging, then slowly fades up to full once it's ready (all scaled by the ring setting)
                float target = _smashCooldownLeft > 0 ? 0.15f : 1f;
                _ringAlpha = target < _ringAlpha ? target : MathHelper.Min(target, _ringAlpha + (float)gameTime.ElapsedGameTime.TotalSeconds * 1.5f);
                float ready = _ringAlpha * SmashRingOpacity;
                SmashArea().Draw(ScreenManager.SpriteBatch, _pixel, Color.White * ready * TransitionAlpha);  // the swing's actual hit area
            }

            // Hitboxes setting: rock smash circles (yellow when in reach), the smaller circle that hurts you (red), and his box (green)
            // plus everything else: spikes (red) / walls (orange), hanging gems (pink), lasers (red firing, dim warning), diamonds (white), cave hazards
            if (Settings.ShowHitboxes)
            {
                foreach (var spike in _spikes) DrawBox(SpikeBounds(spike), (spike.IsWall ? Color.Orange : Color.Red) * TransitionAlpha);
                foreach (var gem in _gems) DrawBox(GemBounds(gem), Color.HotPink * TransitionAlpha);
                foreach (var (x, time, bounced) in _lasers)
                {
                    bool firing = time >= LaserWarn && time < LaserWarn + LaserFire && !bounced;
                    Segment(LaserEye(x, time), new Vector2(x, FloorY), LaserWidth, (firing ? Color.Red : Color.Red * 0.3f) * 0.5f * TransitionAlpha);
                }
                foreach (var d in _diamonds) DrawBox(new BoundingRectangle(d.X - 10, d.Y - 10, 20, 20), Color.White * TransitionAlpha);
                DrawHazardHitboxes();
                foreach (var bolder in _bolders)
                {
                    DrawDottedCircle(bolder.Bounds.Center, bolder.Bounds.Radius, (InSmashRange(bolder) ? Color.Yellow : Color.White * 0.5f) * TransitionAlpha);
                    DrawDottedCircle(bolder.HitBounds.Center, bolder.HitBounds.Radius, Color.Red * TransitionAlpha);
                }
                var hb = _runner.Bounds;
                DrawDottedCircle(new Vector2(hb.X + hb.Width / 2, hb.Y + hb.Height / 2), 2, Color.Lime);
                spriteBatch.Draw(_pixel, new Rectangle((int)hb.X, (int)hb.Y, (int)hb.Width, 2), Color.Lime); spriteBatch.Draw(_pixel, new Rectangle((int)hb.X, (int)(hb.Y + hb.Height) - 2, (int)hb.Width, 2), Color.Lime);
                spriteBatch.Draw(_pixel, new Rectangle((int)hb.X, (int)hb.Y, 2, (int)hb.Height), Color.Lime); spriteBatch.Draw(_pixel, new Rectangle((int)(hb.X + hb.Width) - 2, (int)hb.Y, 2, (int)hb.Height), Color.Lime);
            }

            // Draw Runner (aka the player)
            // He gets his own batch with PointClamp so his pixel art stays sharp (the rest stays smooth)
            spriteBatch.End();
            _hoverDust.TransformMatrix = shake;
            _hoverDust.Draw(gameTime);
            spriteBatch.Begin(samplerState: SamplerState.PointClamp, transformMatrix: shake);
            _fx.Draw(spriteBatch, TransitionAlpha, true);  // floor effects (rock debris, ice wave, heal) behind him

            // The lantern hangs on his back hip, drawn first so he covers part of it
            float walkIn = _endPhase >= 7 ? MathF.Max(0, 1 - _endTimer) : 1f;  // fades into the tunnel
            spriteBatch.Draw(_lanternTexture, LanternHandle(), null, Color.White * walkIn * TransitionAlpha, LanternSwing(), new Vector2(_lanternTexture.Width / 2f, 0), 1f, SpriteEffects.None, 0f);

            // Red flash after a hit (stronger for bigger hits), then blinks while he can't be hurt
            float hurtRed = _hurtTime > 0 ? MathF.Min(1, _hurtTime * 1.3f) : 0;  // full red on the hit, fades back to normal
            if (_flashTime > 0 && _hurtTime <= 0) _runner.Color = Color.Lerp(PlayerTint, Color.Red, _flashStrength) * TransitionAlpha;
            else if (_hurtTime > 0) _runner.Color = Color.Lerp(PlayerTint, Color.Red, hurtRed) * ((int)(_hurtTime * 10) % 2 == 0 ? 0.35f : 1f) * TransitionAlpha;  // red fading back = damage, the blink = can't be hit yet
            else if (_reviveGlow > 0) _runner.Color = ((int)(_reviveGlow * 8) % 2 == 0 ? new Color(255, 230, 140) : PlayerTint * 0.5f) * TransitionAlpha;  // gold blink after coming back
            else if (_runner.Held > 0 && !_swinging) _runner.Color = Color.Lerp(PlayerTint, VineColor, 0.45f) * TransitionAlpha;  // tangled in a vine
            else if (_safeTime > 0) _runner.Color = PlayerTint * 0.5f * TransitionAlpha;  // See through while untouchable so you know its working
            else if (_mirrorFlash > 0) _runner.Color = Color.Lerp(PlayerTint, new Color(80, 200, 255), _mirrorFlash / _mirrorTime) * TransitionAlpha;  // laser blue soaked up by the Mirror Helm, fades as the beam lets go
            else _runner.Color = PlayerTint * TransitionAlpha;
            _runner.Color *= walkIn;
            if (!_falling && !_swinging && _floor.TileAtLooping(0, FloorScroll, _runner.Position.X, FloorTile) != GapTile) DrawShadow(spriteBatch, walkIn);
            _skinFx.Draw(spriteBatch, _pixel, TransitionAlpha);  // skin particles behind him, a lil see-through
            if (MiniGolem.Active) _pet.Draw(spriteBatch, _runner.Bounds.Height, walkIn * TransitionAlpha);
            _skinFx.DrawBehind(spriteBatch, _runner, walkIn * TransitionAlpha);
            _runner.Draw(_isGameOver || (_endPhase >= 3 && _runner.AutoWalkTo is float stop && MathF.Abs(stop - _runner.Position.X) <= 3) ? new GameTime() : gameTime, spriteBatch); // zero time after a crash (or standing at the door) freezes his animation
            spriteBatch.End();
            spriteBatch.Begin(transformMatrix: shake);

            // Health bar over his head while he's hurt (green to red as it drops, longer with the Tough Heart)
            if (_health < _maxHealth || _healFill > 0 || _healFlash > 0 || _dmgFill > 0)
            {
                int barWidth = (int)(60 * _maxHealth);
                float barAlpha = TransitionAlpha;
                int barX = (int)(_runner.Bounds.X + _runner.Bounds.Width / 2 - barWidth / 2f);
                int barY = (int)_runner.Bounds.Y - 16;
                spriteBatch.Draw(_pixel, new Rectangle(barX - 2, barY - 2, barWidth + 4, 9), Color.Black * 0.7f * barAlpha);
                float shown = _healFill > 0 ? ShownHealth() : _health;
                if (_healFill > 0) spriteBatch.Draw(_pixel, new Rectangle(barX, barY, (int)(barWidth * _health / _maxHealth), 5), Mint * 0.35f * barAlpha);  // pale ghost of where it's filling to
                if (_dmgFill > 0) spriteBatch.Draw(_pixel, new Rectangle(barX, barY, (int)(barWidth * DamageGhost() / _maxHealth), 5), new Color(255, 200, 200) * 0.6f * barAlpha);  // pale ghost draining down
                var barColor = _healFlash > 0 ? Color.White : Color.Lerp(Color.Red, Color.LimeGreen, shown / _maxHealth);
                spriteBatch.Draw(_pixel, new Rectangle(barX, barY, (int)(barWidth * shown / _maxHealth), 5), barColor * barAlpha);
            }

            // +1 popping off grabbed diamonds, rises 36px and fades
            foreach (var (pos, age) in _coinPops)
            {
                float t = age / CoinPopLife;
                var at = pos - new Vector2(10, 36 * t + 8);
                for (int y = 0; y < 5; y++)
                    for (int x = 0; x < 7; x++)
                        if (PlusOne[y][x] == 'X') spriteBatch.Draw(_pixel, new Rectangle((int)at.X + x * 3, (int)at.Y + y * 3, 3, 3), Color.White * (1 - t) * TransitionAlpha);
            }

            // Mint pixel + signs rising 96px off him and fading
            foreach (var (pos, age) in _pluses)
            {
                if (age < 0) continue;
                float t = age / PlusLife;
                var at = pos - new Vector2(0, 96 * t);
                var c = Mint * (1 - t) * TransitionAlpha;
                spriteBatch.Draw(_pixel, new Rectangle((int)at.X - 6, (int)at.Y - 2, 12, 4), c);
                spriteBatch.Draw(_pixel, new Rectangle((int)at.X - 2, (int)at.Y - 6, 4, 12), c);
            }

            foreach (var b in _bolders) DropShadow(b.Bounds.Center.X, b.Bounds.Center.Y + b.Bounds.Radius, b.Bounds.Radius * 2.2f);

            // Dust trails first so the rocks sit in front of them
            spriteBatch.End();
            _rockDust.TransformMatrix = shake;
            _rockDust.Draw(gameTime);
            spriteBatch.Begin(transformMatrix: shake);

            // Draw the bolders
            foreach (var bolder in _bolders)
            {
                bolder.Draw(gameTime, spriteBatch);
            }

            spriteBatch.End();

            // Darkness like the shop: everything dims except a soft circle around his lantern, then the glows below light things back up
            var flame = LanternHandle() + new Vector2(-MathF.Sin(LanternSwing()), MathF.Cos(LanternSwing())) * 26;
            DrawDarkness(spriteBatch, flame, shake);

            // Lantern light, a flickering warm halo around the flame (looks really cool in the dark)
            spriteBatch.Begin(blendState: BlendState.Additive, transformMatrix: shake);
            float flicker = (0.85f + 0.1f * MathF.Sin(_lanternTime * 13) + 0.05f * MathF.Sin(_lanternTime * 29)) * walkIn;
            spriteBatch.Draw(_glowTexture, flame, null, new Color(255, 150, 50) * 0.6f * flicker * TransitionAlpha, 0f, new Vector2(8), 14f, SpriteEffects.None, 0f);
            spriteBatch.Draw(_glowTexture, flame, null, new Color(255, 190, 90) * flicker * TransitionAlpha, 0f, new Vector2(8), 6f, SpriteEffects.None, 0f);
            spriteBatch.Draw(_glowTexture, flame, null, new Color(255, 235, 150) * flicker * TransitionAlpha, 0f, new Vector2(8), 2.5f, SpriteEffects.None, 0f);

            // ZAP, firing lasers are added light so they glow (red outside, white hot in the middle)
            // Bubble Shield, a glowing ring around him (blinks when it's about to run out)
            _bubbleField.Draw(spriteBatch, _glowTexture, _pixel, _bubbleLeft > 0 && (_bubbleLeft > 1 || (int)(_bubbleLeft * 8) % 2 == 0), RunnerMiddle(), _runner.Bounds.Height * 0.8f, false, TransitionAlpha);

            // Phoenix Heart, a golden halo while he's coming back
            if (_reviveGlow > 0)
                spriteBatch.Draw(_glowTexture, new Vector2(_runner.Bounds.X + _runner.Bounds.Width / 2, _runner.Bounds.Y + _runner.Bounds.Height / 2), null, new Color(255, 200, 80) * MathF.Min(1, _reviveGlow) * (0.6f + 0.3f * MathF.Sin(_reviveGlow * 20)) * TransitionAlpha, 0f, new Vector2(8), 10f, SpriteEffects.None, 0f);

            // Hover Boots glow under his feet over a hole
            if (_hovering)
                spriteBatch.Draw(_glowTexture, new Vector2(_runner.Position.X, FloorY), null, new Color(80, 180, 255) * 0.8f * TransitionAlpha, 0f, new Vector2(8), new Vector2(4f, 1.5f), SpriteEffects.None, 0f);

            // Rocket flames
            foreach (var (rocket, angle) in _rockets)
                spriteBatch.Draw(_glowTexture, rocket - new Vector2(MathF.Cos(angle), MathF.Sin(angle)) * 26, null, new Color(255, 150, 40) * TransitionAlpha, 0f, new Vector2(8), 1.6f, SpriteEffects.None, 0f);

            DrawHazardGlow();

            // Mirror Helm bounce, a red beam shooting right from his helmet
            if (_mirrorFlash > 0)
            {
                float h = 14 * MathF.Min(1, _mirrorFlash / 0.35f) + 2;  // thins out at the end
                var length = new Vector2(viewport.Width * 1.5f, 1);
                spriteBatch.Draw(_pixel, _mirrorFrom, null, new Color(80, 200, 255) * 0.5f * TransitionAlpha, _mirrorAngle, new Vector2(0, 0.5f), length * new Vector2(1, h * 2), SpriteEffects.None, 0f);
                spriteBatch.Draw(_pixel, _mirrorFrom, null, new Color(220, 245, 255) * TransitionAlpha, _mirrorAngle, new Vector2(0, 0.5f), length * new Vector2(1, MathF.Max(2, h * 2 / 3)), SpriteEffects.None, 0f);
            }

            foreach (var (x, time, _) in _lasers)
            {
                if (time < LaserWarn || time >= LaserWarn + LaserFire) continue;  // beam only while firing
                float beam = 1 - (time - LaserWarn) / LaserFire;  // thins out as it ends
                int w = (int)(LaserWidth * (0.4f + 0.6f * beam));
                var eye = LaserEye(x, time);
                var hit = new Vector2(x, FloorY) - eye;
                spriteBatch.Draw(_beamTexture, eye, null, Color.White * TransitionAlpha, MathF.Atan2(hit.Y, hit.X) - MathHelper.PiOver2, new Vector2(_beamTexture.Width / 2f, 0),
                    new Vector2(w * 2f / _beamTexture.Width, hit.Length() / _beamTexture.Height), SpriteEffects.None, 0f);  // the beam art stood up, turned to point from the eye to the floor
                spriteBatch.Draw(_glowTexture, new Vector2(x, FloorY), null, new Color(60, 160, 255) * beam * TransitionAlpha, 0f, new Vector2(8), 4f, SpriteEffects.None, 0f);
                spriteBatch.Draw(_glowTexture, eye, null, new Color(120, 210, 255) * beam * TransitionAlpha, 0f, new Vector2(8), 2.5f, SpriteEffects.None, 0f);
                if (RandomHelper.Next(0, 2) == 0) _hoverDust.PlaceDust(new Vector2(x + RandomHelper.NextFloat(-w, w), FloorY), new Color(120, 210, 255));  // splash where it hits
            }
            spriteBatch.End();

            _embers.TransformMatrix = shake;
            _embers.Opacity = TransitionAlpha;
            _embers.Draw(gameTime);

            // Lit by the lantern, draws him again as added light so he pops off the cave (zero time so his animation doesnt run twice)
            if (!(_hurtTime > 0 && (int)(_hurtTime * 10) % 2 == 0) && !(_flashTime > 0 && _hurtTime <= 0))
            {
                spriteBatch.Begin(blendState: BlendState.Additive, samplerState: SamplerState.PointClamp, transformMatrix: shake);
                float red = _hurtTime > 0 ? MathF.Min(1, _hurtTime * 1.3f) : 0;
                _runner.Color = Color.Lerp(new Color(110, 100, 80), new Color(170, 0, 0), red) * walkIn * TransitionAlpha;  // lantern light goes red while hurt
                _runner.Draw(new GameTime(), spriteBatch);
                spriteBatch.End();
            }

            // Partical Stuff
            _dash.TransformMatrix = shake;
            _crash.TransformMatrix = shake;

            _dash.Draw(gameTime);     // Additive on top
            _crash.Draw(gameTime);
            spriteBatch.Begin(samplerState: SamplerState.PointClamp, transformMatrix: shake);
            _fx.Draw(spriteBatch, TransitionAlpha, false);  // hits and booms on top
            spriteBatch.End();

            DrawCaveSweep();

            // Text dosnt need to shake
            spriteBatch.Begin();

            // Time Slow tints everything a lil blue so you can tell it's on
            if (_slowLeft > 0) spriteBatch.Draw(_pixel, new Rectangle(0, 0, viewport.Width, viewport.Height), new Color(40, 80, 160) * 0.18f * TransitionAlpha);

            // Ability and weapon icons in the top right (whatever is equipped)
            bool dash = _ability == ItemId.Dash;
            var tray = Hud.TrayAt(viewport.Width);
            Hud.DrawTray(spriteBatch, tray, TransitionAlpha);
            DrawCooldownIcon(_abilityIcon, Hud.TraySlot(tray, 0), dash ? _runner.DashCooldownLeft : _abilityStored > 0 ? 0 : _abilityCooldownLeft, dash ? _runner.DashCooldown : _abilityCooldown, Controls.Label(PlayerAction.Dash), dash ? _runner.DashStored : _abilityStored, dash ? Runner.DashMax : _abilityMax, dash ? _runner.DashRefill : 1 - _abilityCooldownLeft / _abilityCooldown);
            DrawCooldownIcon(_weaponIcon, Hud.TraySlot(tray, 1), _smashCooldownLeft, SmashCooldown, Controls.Label(PlayerAction.Smash), max: _weapon == ItemId.Drill ? 0 : 1);  // the drill's plate shows fuel instead
            if (_weapon == ItemId.Drill)
            {
                // Fuel bar under the drill, orange while it's overheated
                var bar = Hud.TrayBar(Hud.TraySlot(tray, 1));  // on the plate under it
                spriteBatch.Draw(_pixel, new Rectangle(bar.X - 1, bar.Y - 1, bar.Width + 2, bar.Height + 2), Color.Black * 0.7f * TransitionAlpha);
                spriteBatch.Draw(_pixel, new Rectangle(bar.X, bar.Y, (int)(bar.Width * _fuel / _fuelMax), bar.Height), (_overheated ? Color.OrangeRed : Color.Gold) * TransitionAlpha);
            }
            // Cave progress bar at the top, one rounded chunk per cave color, a glow rides the front of the fill
            {
                const int barWidth = 270, barHeight = 10, gap = 6;
                int barX = viewport.Width / 2 - barWidth / 2, barY = 18;
                int chunk = (barWidth - gap * (CaveZones.Count - 1)) / CaveZones.Count;
                float depth = (CaveZones.Endless ? _scrollTime % (CaveZones.ZoneLength * CaveZones.Count) : _scrollTime) / CaveZones.ZoneLength;  // endless starts the bar over each loop  // 1.5 = halfway through the 2nd cave
                for (int z = 0; z < CaveZones.Count; z++)
                {
                    Hud.Bar(spriteBatch, new Rectangle(barX + z * (chunk + gap), barY, chunk, barHeight), depth - z, CaveZones.BarColors[z], _scrollTime, TransitionAlpha);
                }
            }
            Hud.PopText(spriteBatch, ScreenManager.BigFont, $"Score: {_score}", new Vector2(25, 20), Color.Yellow, 0.7f * RunStats.ScoreScale, TransitionAlpha);  // small enough that 6 digits stay clear of the bar
            // What this run pays out, a spinning 3D gem (drawn after the batch) and the number
            var gemText = RunStats.GemsFor(_score).ToString();
            var gemTextSize = Hud.PopText(spriteBatch, ScreenManager.BigFont, gemText, new Vector2(48, 58), Color.Lerp(Color.Cyan, Color.White, 0.2f), 0.5f, TransitionAlpha);
            var hudGem = new Vector2(34, 58 + gemTextSize.Y * 0.55f);
            RunStats.DrawScorePop(spriteBatch, ScreenManager.BigFont, new Vector2(25, 20) + ScreenManager.BigFont.MeasureString($"Score: {_score}") * 0.7f + new Vector2(10, 0), TransitionAlpha);
            RunStats.DrawCombo(spriteBatch, ScreenManager.BigFont, _pixel, 175, 92, TransitionAlpha);  // under the score and gems
            Banner.Draw(spriteBatch, TransitionAlpha);
            RunStats.DrawCountdown(spriteBatch, ScreenManager.BigFont, TransitionAlpha);


            spriteBatch.End();
            _gem3D.Draw(hudGem, 9, _scrollTime * 2f, Matrix.Identity, TransitionAlpha);
        }
    }
}
