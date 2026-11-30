using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using Runner_Game.Screens;
using Runner_Game.StateManagement;


namespace Runner_Game;

public class Game1 : Game
{
    private GraphicsDeviceManager _graphics;

    // Runs whichever screen is on top (title, gameplay, ...)
    private ScreenManager _screenManager;

    // The whole game is laid out for 854x480, so it draws to an 854x480 image and gets scaled up to fill the window (1080p!)
    public const int VirtualWidth = 854;
    public const int VirtualHeight = 480;
    private RenderTarget2D _scene;

    // Where the scaled game sits in the window (854x480 is 16:9 so no black bars at 1080p)
    public static Rectangle Letterbox { get; private set; } = new Rectangle(0, 0, VirtualWidth, VirtualHeight);

    private KeyboardState _lastKeyboard;

    // F3 fps readout (frames last second + the slowest frame, to catch hitches) and a backup cap a hair over the monitor's refresh
    // in case the graphics driver turns vsync off
    private bool _showFps;
    private int _frames, _fps;
    private double _worst, _worstShown, _second;
    private long _capTicks;
    private readonly System.Diagnostics.Stopwatch _frameClock = System.Diagnostics.Stopwatch.StartNew();

    private struct DisplayMode { public uint Format; public int W, H, Refresh; public System.IntPtr Data; }
    [System.Runtime.InteropServices.DllImport("SDL2")] private static extern int SDL_GetWindowDisplayMode(System.IntPtr window, out DisplayMode mode);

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
            if (_graphics.IsFullScreen || Window.ClientBounds.Width == 0) return;
            _graphics.PreferredBackBufferWidth = Window.ClientBounds.Width;
            _graphics.PreferredBackBufferHeight = Window.ClientBounds.Height;
            _graphics.ApplyChanges();
        };

        // Make the screen manager and register it so it updates and draws itself
        _screenManager = new ScreenManager(this);
        Components.Add(_screenManager);
        Services.AddService(typeof(ScreenManager), _screenManager);
    }

    protected override void Initialize()
    {
        // The game starts on the title screen
        _screenManager.AddScreen(new TitleScreen());

        base.Initialize();
        Shop.Check();
        Shop.Load(0, null, null);  // starter gear, in case there is no save yet
        SaveSystem.Load();  // Gems, gear and settings from last time
        _scene = new RenderTarget2D(GraphicsDevice, VirtualWidth, VirtualHeight, false, SurfaceFormat.Color, DepthFormat.Depth24);  // depth buffer so the 3D gems sort their facets right
    }

    private readonly System.Diagnostics.Stopwatch _phase = new();  // shortcut: temp, splits a slow frame into update / draw / present
    private double _updateMs, _drawMs;

    protected override void Update(GameTime gameTime)
    {
        _phase.Restart();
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
        _updateMs = _phase.Elapsed.TotalMilliseconds;
    }

    protected override void Draw(GameTime gameTime)
    {
        _phase.Restart();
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

        // Screens read the viewport size during Update too, so put it back to 854x480 for them (Sneaky but it works)
        GraphicsDevice.Viewport = new Viewport(0, 0, VirtualWidth, VirtualHeight);
    }

    protected override void EndDraw()
    {
        _drawMs = _phase.Elapsed.TotalMilliseconds;
        _phase.Restart();
        base.EndDraw();  // vsync waits in here
        double presentMs = _phase.Elapsed.TotalMilliseconds;
        // Backup cap: only waits if the frame came in faster than the screen can show (vsync off), sleep most of it then spin the last bit
        if (_capTicks > 0)
            while (_frameClock.ElapsedTicks < _capTicks)
                if (_capTicks - _frameClock.ElapsedTicks > System.Diagnostics.Stopwatch.Frequency / 500) System.Threading.Thread.Sleep(1);
                else System.Threading.Thread.SpinWait(50);
        double frame = _frameClock.Elapsed.TotalSeconds;
        _frameClock.Restart();

        // shortcut: temp hitch log for the map lag, delete once found
        if (frame > 0.04 && _screenManager.GetScreens().Length > 0)
            System.IO.File.AppendAllText("hitches.txt", $"{System.DateTime.Now:HH:mm:ss.fff}  {frame * 1000:0}ms (update {_updateMs:0} draw {_drawMs:0} present {presentMs:0})  top={_screenManager.GetScreens()[^1].GetType().Name}  gc0={System.GC.CollectionCount(0)} gc2={System.GC.CollectionCount(2)}  active={IsActive}\n");
        _frames++; _second += frame; _worst = System.Math.Max(_worst, frame);
        if (_second < 1) return;
        _fps = _frames; _worstShown = _worst; _frames = 0; _second = 0; _worst = 0;
        // Once a second, re-read the refresh of whatever monitor the window is on (0 = couldn't tell, no cap)
        int refresh = SDL_GetWindowDisplayMode(Window.Handle, out var mode) == 0 ? mode.Refresh : 0;
        _capTicks = refresh > 0 ? System.Diagnostics.Stopwatch.Frequency / (refresh + 3) : 0;
    }
}
