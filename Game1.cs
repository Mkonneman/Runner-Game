using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using Microsoft.Xna.Framework.Media;
using Runner_Game.Screens;
using Runner_Game.StateManagement;


namespace Runner_Game;

public class Game1 : Game
{
    private GraphicsDeviceManager _graphics;

    // Runs whichever screen is on top (title, gameplay, ...)
    private ScreenManager _screenManager;

    // The whole game is laid out for 854x480, so it draws to an 854x480 image and gets scaled up to fill the window (1080p!)
    public const string Version = "10.2";  // shown on the title and in crash.txt
    public const int VirtualWidth = 854;
    public const int VirtualHeight = 480;
    private RenderTarget2D _scene;

    // Where the scaled game sits in the window (854x480 is 16:9 so no black bars at 1080p)
    public static Rectangle Letterbox { get; private set; } = new Rectangle(0, 0, VirtualWidth, VirtualHeight);

    private KeyboardState _lastKeyboard;
    private bool _resizing;

    // F3 fps readout (frames last second + the slowest frame, to catch hitches) and a backup cap a hair over the monitor's refresh
    // in case the graphics driver turns vsync off
    private bool _showFps;
    private int _frames, _fps;
    private double _worst, _worstShown, _second;
    private long _capTicks;
    private readonly System.Diagnostics.Stopwatch _frameClock = System.Diagnostics.Stopwatch.StartNew();

    private struct DisplayMode { public uint Format; public int W, H, Refresh; public System.IntPtr Data; }
    [System.Runtime.InteropServices.DllImport("SDL2")] private static extern int SDL_GetWindowDisplayMode(System.IntPtr window, out DisplayMode mode);
    // "SDL2" is the Windows name, Mac and Linux ship SDL under their own file names
    static Game1() => System.Runtime.InteropServices.NativeLibrary.SetDllImportResolver(typeof(Game1).Assembly, (name, assembly, path) =>
        name == "SDL2" && !System.OperatingSystem.IsWindows() && System.Runtime.InteropServices.NativeLibrary.TryLoad(System.OperatingSystem.IsMacOS() ? "libSDL2-2.0.0.dylib" : "libSDL2-2.0.so.0", assembly, path, out var handle) ? handle : System.IntPtr.Zero);

    public Game1()
    {
        _graphics = new GraphicsDeviceManager(this);
        Content.RootDirectory = "Content";
        IsMouseVisible = true;

        // Starts fullscreen at 1080p (borderless so alt tab is quick), F11 swaps to a window
        _graphics.PreferredBackBufferWidth = 1920;
        _graphics.PreferredBackBufferHeight = 1080;
        _graphics.HardwareModeSwitch = false;
        _graphics.IsFullScreen = true;
        // One update per screen refresh (vsync) instead of a fixed 60, a fixed step judders on 75/120/144hz screens
        IsFixedTimeStep = false;
        _graphics.SynchronizeWithVerticalRetrace = true;
        InactiveSleepTime = System.TimeSpan.FromSeconds(1 / 60.0);  // tabbed out: about 60fps (no vsync cap when hidden, it'd hog the GPU), the run is frozen anyway
        Window.AllowUserResizing = true;
        Window.ClientSizeChanged += (s, e) =>
        {
            if (_resizing || _graphics.IsFullScreen || Window.ClientBounds.Width == 0) return;
            _resizing = true;  // ApplyChanges fires this again from inside, without the guard F11 to a window looped till a stack overflow
            _graphics.PreferredBackBufferWidth = Window.ClientBounds.Width;
            _graphics.PreferredBackBufferHeight = Window.ClientBounds.Height;
            _graphics.ApplyChanges();
            _resizing = false;
        };

        // Make the screen manager and register it so it updates and draws itself
        _screenManager = new ScreenManager(this);
        Components.Add(_screenManager);
        Services.AddService(typeof(ScreenManager), _screenManager);
        Deactivated += (s, e) => { if (_smoke == null) _screenManager.FocusLost(); };  // alt tab mid run pauses it (not the smoke test, it runs in the background)
    }

    protected override void Initialize()
    {
        // Every song grabs its sound channel now, before any sound plays: MonoGame gives a song loaded later whatever channel a sound just freed, pitch and all, so the bat's song came in slowed
        foreach (var song in new[] { "title_screen", "level_0", "court_death", "cave_level_loop", "dripping_dangers", "plunder", "tunnel_boss", "cavern_boss_rush", "bloom_of_doom", "final_pixel_clash", "level_cleared", "dust_groove", "minor_motif" })
            Content.Load<Song>("Audio/Music/" + song);

        // The game starts on the title screen
        _screenManager.AddScreen(new TitleScreen());
        _screenManager.AddScreen(new SplashScreen());  // Dbread Studios logo plays over it first

        base.Initialize();
        Shop.Check();
        Shop.Load(0, null, null);  // starter gear, in case there is no save yet
        SaveSystem.Load();  // Gems, gear and settings from last time
        _scene = new RenderTarget2D(GraphicsDevice, VirtualWidth, VirtualHeight, false, SurfaceFormat.Color, DepthFormat.Depth24);  // depth buffer so the 3D gems sort their facets right
        if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "--smoke") > 0) StartSmoke();
    }

    // --smoke: opens every screen, cave and boss fight by itself for a few seconds, then quits. A crash = failed
    // Writes logs/smoke.txt: per step the load, the worst frame after it (and when), the fps, the memory in use and how much of it the window was in the background
    // Frame times are just our update + draw, the vsync wait and the background sleep are left out
    private (string Name, float Wait, System.Func<GameScreen[]> Make)[] _smoke;
    private int _step = -1, _stepFrames, _stepHidden;
    private float _stepT, _stepWorstAt;
    private readonly System.Diagnostics.Stopwatch _work = new();
    private double _stepLoad, _stepWorst;
    private void StartSmoke()
    {
        SaveSystem.Off = true;  // muted, invincible test runs never get saved
        Controls.SelfCheck();  // key binding, save and load logic
        Settings.Invincible = true;  // nothing hurts so every run lasts its whole step
        Settings.MusicVolume = Settings.SfxVolume = Settings.UiVolume = 0;
        _graphics.IsFullScreen = false; _graphics.PreferredBackBufferWidth = 1280; _graphics.PreferredBackBufferHeight = 720; _graphics.ApplyChanges();
        GameScreen[] Cave(int k, bool end = false, bool endless = false) { CaveZones.Story = k; CaveZones.Checkpoint = 0; CaveZones.Endless = endless; Settings.CaveEnd = end; return new GameScreen[] { new GameplayScreen() }; }
        GameScreen[] Over(DeathCause cause) { var run = Cave(0)[0]; return new[] { run, new GameOverScreen(run, 1234, cause) }; }
        _smoke = new (string, float, System.Func<GameScreen[]>)[]
        {
            ("splash", 5, () => new GameScreen[] { new TitleScreen(), new SplashScreen() }),
            ("title", 3, () => new GameScreen[] { new TitleScreen() }),
            ("map", 2, () => new GameScreen[] { new TitleScreen(), new MapScreen() }),
            ("shop", 2, () => new GameScreen[] { new TitleScreen(), new ShopScreen() }),
            ("gear", 2, () => new GameScreen[] { new TitleScreen(), new GearScreen() }),
            ("settings", 2, () => new GameScreen[] { new TitleScreen(), new SettingsScreen() }),
            ("cheats", 2, () => new GameScreen[] { new TitleScreen(), new SettingsScreen(), new SettingsScreen(cheats: true) }),
            ("keybinds", 2, () => new GameScreen[] { new TitleScreen(), new SettingsScreen(), new KeybindsScreen() }),
            ("howtoplay", 2, () => new GameScreen[] { new TitleScreen(), new HowToPlayScreen() }),
            ("howtoplay_caves", 2, () => new GameScreen[] { new TitleScreen(), new HowToPlayScreen(5) }),
            ("achievements", 2, () => new GameScreen[] { new TitleScreen(), new AchievementsScreen() }),
            ("cave_blue", 20, () => Cave(0)),
            ("cave_ember", 20, () => Cave(1)),
            ("cave_moss", 20, () => Cave(2)),
            ("endless", 15, () => Cave(0, endless: true)),
            ("pause", 2, () => { var run = Cave(0)[0]; return new[] { run, new PauseScreen(run) }; }),
            ("game_over", 3, () => Over(DeathCause.Rock)),
            ("cleared", 3, () => Over(DeathCause.Door)),
            ("cave_end_sweep", 14, () => Cave(0, end: true)),
            ("hallway", 10, () => { CaveZones.Story = CaveZones.VoidCave; return new GameScreen[] { new ArenaScreen(0) }; }),  // the void's checkpoints, not the last cave step's
            ("boss_bat", 15, () => new GameScreen[] { new ArenaScreen(0, 0, atBoss: true) }),
            ("boss_dragon", 15, () => new GameScreen[] { new ArenaScreen(0, 1, atBoss: true) }),
            ("boss_plant", 15, () => new GameScreen[] { new ArenaScreen(0, 2, atBoss: true) }),
            ("boss_golem", 15, () => { CaveZones.Story = CaveZones.VoidCave; return new GameScreen[] { new ArenaScreen(0, CaveZones.VoidCave, atBoss: true) { WalkIn = true } }; }),  // walks the last stretch so his intro plays
            ("credits", 6, () => new GameScreen[] { new TitleScreen(), new CreditsScreen() }),
            ("map_new", 2, () => { CaveZones.Reached = new int[CaveZones.Caves]; CaveZones.Beaten = new bool[CaveZones.Caves]; CaveZones.Story = CaveZones.Checkpoint = 0; return new GameScreen[] { new TitleScreen(), new MapScreen() }; }),  // fresh map: dark bosses, locks
            ("map_open", 2, () => { for (int c = 0; c < CaveZones.Reached.Length; c++) { CaveZones.Reached[c] = c == CaveZones.VoidCave ? 2 : 1; CaveZones.Beaten[c] = c < 3; } return new GameScreen[] { new TitleScreen(), new MapScreen() }; }),  // every boss spot showing, all but the golem beaten (last, so no other step sees it)
        };
        var args = System.Environment.GetCommandLineArgs();
        var only = System.Array.FindAll(_smoke, s => System.Array.IndexOf(args, s.Name) > 0);
        if (only.Length > 0) _smoke = only;  // --smoke boss_dragon boss_bat: just those steps
        System.IO.Directory.CreateDirectory("logs");
        System.IO.File.WriteAllText("logs/smoke.txt", "step              load ms  worst ms  at s  fps  MB  bg%\n");
        _step = 0;
        StartSmokeStep();
    }

    private void StartSmokeStep()
    {
        _stepT = 0; _stepFrames = 0; _stepHidden = 0; _stepLoad = -1; _stepWorst = 0; _stepWorstAt = 0;
        foreach (var screen in _screenManager.GetScreens()) _screenManager.RemoveScreen(screen);
        Settings.CaveEnd = false;
        foreach (var screen in _smoke[_step].Make()) _screenManager.AddScreen(screen);
    }

    // Logs the step that just ended and starts the next one, or quits after the last
    private void NextSmokeStep()
    {
        System.IO.File.AppendAllText("logs/smoke.txt", $"{_smoke[_step].Name,-18}{_stepLoad * 1000,7:0}{_stepWorst * 1000,10:0}{_stepWorstAt,6:0.0}{_stepFrames / _stepT,5:0}{System.GC.GetTotalMemory(false) >> 20,4}{100 * _stepHidden / _stepFrames,5}\n");
        if (++_step < _smoke.Length) StartSmokeStep();
        else { System.IO.File.AppendAllText("logs/smoke.txt", $"passed, gc0={System.GC.CollectionCount(0)} gc2={System.GC.CollectionCount(2)}\n"); Exit(); }
    }

    protected override void Update(GameTime gameTime)
    {
        _work.Restart();
        if (_step >= 0 && (_stepT += (float)gameTime.ElapsedGameTime.TotalSeconds) >= _smoke[_step].Wait) NextSmokeStep();
        // F11 flips between fullscreen and a 1280x720 window
        var keyboard = Keyboard.GetState();
        if (keyboard.IsKeyDown(Keys.F11) && _lastKeyboard.IsKeyUp(Keys.F11))
        {
            _graphics.IsFullScreen = !_graphics.IsFullScreen;
            _graphics.PreferredBackBufferWidth = _graphics.IsFullScreen ? 1920 : 1280;
            _graphics.PreferredBackBufferHeight = _graphics.IsFullScreen ? 1080 : 720;
            _graphics.ApplyChanges();
        }
        if (keyboard.IsKeyDown(Keys.F3) && _lastKeyboard.IsKeyUp(Keys.F3)) _showFps = !_showFps;
        _lastKeyboard = keyboard;

        // A long hiccup (dragging the window, alt tab) counts as 1/20s so nothing teleports through a spike
        if (gameTime.ElapsedGameTime.TotalSeconds > 0.05) gameTime.ElapsedGameTime = System.TimeSpan.FromSeconds(0.05);
        base.Update(gameTime);
    }

    protected override void Draw(GameTime gameTime)
    {
        // The ScreenManager draws the screens into the 854x480 image
        GraphicsDevice.SetRenderTarget(_scene);
        GraphicsDevice.Clear(Color.Black);
        base.Draw(gameTime);
        if (_showFps)
        {
            _screenManager.SpriteBatch.Begin();
            _screenManager.SpriteBatch.DrawString(_screenManager.NumberFont, $"{_fps} fps  worst {_worstShown * 1000:0}ms", new Vector2(6, VirtualHeight - 20), Color.Lime);
            _screenManager.SpriteBatch.End();
        }

        // Then that image gets stretched as big as it fits in the window, keeping its shape
        GraphicsDevice.SetRenderTarget(null);
        GraphicsDevice.Clear(Color.Black);
        var window = GraphicsDevice.PresentationParameters.Bounds;
        float scale = MathHelper.Min((float)window.Width / VirtualWidth, (float)window.Height / VirtualHeight);
        int width = (int)(VirtualWidth * scale), height = (int)(VirtualHeight * scale);
        Letterbox = new Rectangle((window.Width - width) / 2, (window.Height - height) / 2, width, height);
        _screenManager.SpriteBatch.Begin(samplerState: SamplerState.PointClamp);
        _screenManager.SpriteBatch.Draw(_scene, Letterbox, Color.White);
        _screenManager.SpriteBatch.End();

        // Screens read the viewport size during Update too, so put it back to 854x480 for them
        GraphicsDevice.Viewport = new Viewport(0, 0, VirtualWidth, VirtualHeight);
    }

    protected override void EndDraw()
    {
        double work = _work.Elapsed.TotalSeconds;
        base.EndDraw();  // vsync waits in here
        // Backup cap: only waits if the frame came in faster than the screen can show (vsync off), sleep most of it then spin the last bit
        if (_capTicks > 0)
            while (_frameClock.ElapsedTicks < _capTicks)
                if (_capTicks - _frameClock.ElapsedTicks > System.Diagnostics.Stopwatch.Frequency / 500) System.Threading.Thread.Sleep(1);
                else System.Threading.Thread.SpinWait(50);
        double frame = _frameClock.Elapsed.TotalSeconds;
        _frameClock.Restart();

        if (_step >= 0)
        {
            _stepFrames++; if (!IsActive) _stepHidden++;
            if (_stepLoad < 0) _stepLoad = work;  // first frame of a step = its load
            else if (work > _stepWorst) { _stepWorst = work; _stepWorstAt = _stepT; }
        }
        _frames++; _second += frame; _worst = System.Math.Max(_worst, frame);
        if (_second < 1) return;
        _fps = _frames; _worstShown = _worst; _frames = 0; _second = 0; _worst = 0;
        // Once a second, re-read the refresh of whatever monitor the window is on (0 = couldn't tell, no cap)
        int refresh;
        try { refresh = SDL_GetWindowDisplayMode(Window.Handle, out var mode) == 0 ? mode.Refresh : 0; }
        catch (System.Exception e) when (e is System.DllNotFoundException or System.EntryPointNotFoundException) { refresh = 0; }  // couldn't reach SDL: no backup cap, vsync still runs
        _capTicks = refresh > 0 ? System.Diagnostics.Stopwatch.Frequency / (refresh + 3) : 0;
    }
}
