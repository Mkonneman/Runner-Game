using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Content;
using Microsoft.Xna.Framework.Graphics;

namespace Runner_Game.StateManagement
{
    /// <summary>
    /// The ScreenManager is a component which manages one or more GameScreen instance.
    /// It maintains a stack of screens, calls their Update and Draw methods when
    /// appropriate, and automatically routes input to the topmost screen.
    /// </summary>
    public class ScreenManager : DrawableGameComponent
    {
        private readonly List<GameScreen> _screens = new List<GameScreen>();
        private readonly List<GameScreen> _tmpScreensList = new List<GameScreen>();

        private readonly ContentManager _content;
        private readonly InputState _input = new InputState();

        private bool _isInitialized;

        /// <summary>
        /// A SpriteBatch shared by all GameScreens
        /// </summary>
        public SpriteBatch SpriteBatch { get; private set; }

        /// <summary>
        /// A SpriteFont shared by all GameScreens
        /// </summary>
        public SpriteFont MenuFont { get; private set; }   // Pixelify Sans, for anything you actually read
        public SpriteFont NumberFont { get; private set; } // Pixel Operator Bold, small numbers that need to read clearly (best, gems, leaderboard)
        public SpriteFont SmallFont { get; private set; }  // m5x7, little numbers (leaderboard, gem counter)
        public SpriteFont TitleFont { get; private set; }  // Alagard, titles and buttons (fits the dungeon vibe)
        public SpriteFont BigFont { get; private set; }    // Upheaval, big loud stuff like You Died and the score

        /// <summary>
        /// Constructs a new ScreenManager
        /// </summary>
        public ScreenManager(Game game) : base(game)
        {
            _content = new ContentManager(game.Services, "Content");
        }

        /// <summary>
        /// Initializes the ScreenManager
        /// </summary>
        public override void Initialize()
        {
            base.Initialize();
            _isInitialized = true;
        }

        /// <summary>
        /// Loads content for the ScreenManager and its screens
        /// </summary>
        protected override void LoadContent()
        {
            SpriteBatch = new SpriteBatch(GraphicsDevice);
            Sfx.Load(_content);
            Banner.Load(_content);
            Hud.Load(_content);
            Rarity.Load(_content);
            SkinFx.Load(_content);
            MenuFont = _content.Load<SpriteFont>("Fonts/BodyFont");
            TitleFont = _content.Load<SpriteFont>("Fonts/TitleFont");
            BigFont = _content.Load<SpriteFont>("Fonts/BigFont");
            SmallFont = _content.Load<SpriteFont>("Fonts/SmallFont");
            NumberFont = _content.Load<SpriteFont>("Fonts/LeaderFont");

            // Tell each of the screens to load their content
            foreach (var screen in _screens)
            {
                screen.Activate();
            }
        }

        /// <summary>
        /// Unloads content for the ScreenManager's screens
        /// </summary>
        protected override void UnloadContent()
        {
            foreach (var screen in _screens)
            {
                screen.Unload();
            }
        }

        // Window lost focus: tells the screen on top
        public void FocusLost()
        {
            for (int i = _screens.Count - 1; i >= 0; i--)
                if (_screens[i].ScreenState is ScreenState.TransitionOn or ScreenState.Active) { _screens[i].FocusLost(); return; }
        }

        /// <summary>
        /// Updates all screens managed by the ScreenManager
        /// </summary>
        public override void Update(GameTime gameTime)
        {
            // Read in the keyboard and gamepad
            _input.Update();
            Music.Update((float)gameTime.ElapsedGameTime.TotalSeconds);  // every song switch fades
            Rumble.Update((float)gameTime.ElapsedGameTime.TotalSeconds);

            // Make a copy of the screen list, to avoid confusion if
            // the process of updating a screen adds or removes others
            _tmpScreensList.Clear();
            _tmpScreensList.AddRange(_screens);

            bool otherScreenHasFocus = !Game.IsActive;
            bool coveredByOtherScreen = false;

            while (_tmpScreensList.Count > 0)
            {
                // Pop the topmost screen
                var screen = _tmpScreensList[_tmpScreensList.Count - 1];
                _tmpScreensList.RemoveAt(_tmpScreensList.Count - 1);

                screen.Update(gameTime, otherScreenHasFocus, coveredByOtherScreen);

                if (screen.ScreenState == ScreenState.TransitionOn || screen.ScreenState == ScreenState.Active)
                {
                    // if this is the first active screen, let it handle input
                    if (!otherScreenHasFocus)
                    {
                        screen.HandleInput(gameTime, _input);
                        otherScreenHasFocus = true;
                    }

                    // if this is an active non-popup, all subsequent
                    // screens are covered
                    if (!screen.IsPopup) coveredByOtherScreen = true;
                }
            }
        }

        /// <summary>
        /// Draws the appropriate screens managed by the ScreenManager
        /// </summary>
        public override void Draw(GameTime gameTime)
        {
            foreach (var screen in _screens)
            {
                if (screen.ScreenState == ScreenState.Hidden) continue;

                Screens.MenuButton.Live = screen.IsActive;  // only the screen in focus bounces its buttons
                screen.Draw(gameTime);
            }
            Screens.MenuButton.Live = true;

            // Achievement banner sits above everything
            if (_bannerPixel == null) { _bannerPixel = new Texture2D(GraphicsDevice, 1, 1); _bannerPixel.SetData(new[] { Color.White }); Achievements.Cup = Game.Content.Load<Texture2D>("Images/Menu/trophy"); }
            Achievements.Update((float)gameTime.ElapsedGameTime.TotalSeconds);
            SpriteBatch.Begin(samplerState: SamplerState.PointClamp);
            Iris.Draw(SpriteBatch, _bannerPixel, (float)gameTime.ElapsedGameTime.TotalSeconds);
            Achievements.Draw(SpriteBatch, MenuFont, _bannerPixel);
            SpriteBatch.End();
        }
        private Texture2D _bannerPixel;

        /// <summary>
        /// Adds a screen to the ScreenManager
        /// </summary>
        public void AddScreen(GameScreen screen)
        {
            screen.ScreenManager = this;
            screen.IsExiting = false;

            // If we have a graphics device, tell the screen to load content
            if (_isInitialized) screen.Activate();

            _screens.Add(screen);
        }

        public void RemoveScreen(GameScreen screen)
        {
            // If we have a graphics device, tell the screen to unload its content
            if (_isInitialized) screen.Unload();

            _screens.Remove(screen);
            _tmpScreensList.Remove(screen);
        }

        /// <summary>
        /// Exposes an array holding all the screens managed by the ScreenManager
        /// </summary>
        public GameScreen[] GetScreens()
        {
            return _screens.ToArray();
        }
    }
}
