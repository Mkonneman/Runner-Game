using System;
using Microsoft.Xna.Framework;

namespace Runner_Game.StateManagement
{
    /// <summary>
    /// A screen is a single layer of game content that has
    /// its own update and draw logic and can be combined
    /// with other layers to create complex menus or game
    /// experiences
    /// </summary>
    public abstract class GameScreen
    {
        /// <summary>
        /// Indicates if this screen is a popup (the screen under it stays drawn)
        /// </summary>
        public bool IsPopup { get; protected set; }

        /// <summary>
        /// The amount of time taken for this screen to transition on
        /// </summary>
        protected TimeSpan TransitionOnTime { get; set; } = TimeSpan.Zero;

        /// <summary>
        /// The amount of time taken for this screen to transition off
        /// </summary>
        protected TimeSpan TransitionOffTime { get; set; } = TimeSpan.Zero;

        /// <summary>
        /// The screen's position in the transition
        /// </summary>
        protected float TransitionPosition { get; set; } = 1;

        /// <summary>
        /// The alpha value based on the current transition position
        /// </summary>
        public float TransitionAlpha => 1f - TransitionPosition;

        /// <summary>
        /// The current state of the screen
        /// </summary>
        public ScreenState ScreenState { get; set; } = ScreenState.TransitionOn;

        /// <summary>
        /// Indicates the screen is exiting for good (not just covered up), it removes itself once its fade finishes
        /// </summary>
        public bool IsExiting { get; protected internal set; }

        /// <summary>
        /// Indicates if this screen is active
        /// </summary>
        public bool IsActive => !_otherScreenHasFocus && (
            ScreenState == ScreenState.TransitionOn ||
            ScreenState == ScreenState.Active);

        private bool _otherScreenHasFocus;

        /// <summary>
        /// The ScreenManager in charge of this screen
        /// </summary>
        public ScreenManager ScreenManager { get; internal set; }

        /// <summary>
        /// Gets the index of the player who is currently controlling this screen,
        /// or null if it is accepting input from any player.
        /// </summary>
        public PlayerIndex? ControllingPlayer { protected get; set; }

        /// <summary>
        /// Activates the screen.  Called when the screen is added to the screen manager
        /// or the game returns from being paused.
        /// </summary>
        public virtual void Activate() { }

        /// <summary>
        /// Deactivates the screen.  Called when the screen is removed from the screen manager
        /// or when the game is paused.
        /// </summary>
        public virtual void Deactivate() { }

        // The game window lost focus while this screen was on top (the runs pause themselves)
        public virtual void FocusLost() { }

        /// <summary>
        /// Unloads content for the screen. Called when the screen is removed from the screen manager
        /// </summary>
        public virtual void Unload() { }

        /// <summary>
        /// Updates the screen. Unlike HandleInput, this method is called regardless of whether the screen
        /// is active, hidden, or in the middle of a transition.
        /// </summary>
        public virtual void Update(GameTime gameTime, bool otherScreenHasFocus, bool coveredByOtherScreen)
        {
            _otherScreenHasFocus = otherScreenHasFocus;

            if (IsExiting)
            {
                // If the screen is going away forever, it should transition off
                ScreenState = ScreenState.TransitionOff;

                if (!UpdateTransitionPosition(gameTime, TransitionOffTime, 1))
                    ScreenManager.RemoveScreen(this);
            }
            else if (coveredByOtherScreen)
            {
                // if the screen is covered by another, it should transition off
                ScreenState = UpdateTransitionPosition(gameTime, TransitionOffTime, 1)
                    ? ScreenState.TransitionOff
                    : ScreenState.Hidden;
            }
            else
            {
                // Otherwise the screen should transition on and become active.
                ScreenState = UpdateTransitionPosition(gameTime, TransitionOnTime, -1)
                    ? ScreenState.TransitionOn
                    : ScreenState.Active;
            }
        }

        /// <summary>
        /// Updates the TransitionPosition property based on the time
        /// </summary>
        private bool UpdateTransitionPosition(GameTime gameTime, TimeSpan time, int direction)
        {
            // How much should we move by?
            float transitionDelta = (time == TimeSpan.Zero)
                ? 1
                : (float)(gameTime.ElapsedGameTime.TotalMilliseconds / time.TotalMilliseconds);

            // Update the transition time
            TransitionPosition += transitionDelta * direction;

            // Did we reach the end of the transition?
            // (The textbook has ">= 0" for the second check, which ends a fade-off instantly. It should be ">= 1")
            if (direction < 0 && TransitionPosition <= 0 || direction > 0 && TransitionPosition >= 1)
            {
                TransitionPosition = MathHelper.Clamp(TransitionPosition, 0, 1);
                return false;
            }

            // if not, we are still transitioning
            return true;
        }

        /// <summary>
        /// Handles input for this screen.  Only called when the screen is active,
        /// and not when another screen has taken focus.
        /// </summary>
        public virtual void HandleInput(GameTime gameTime, InputState input) { }

        /// <summary>
        /// Draws the GameScreen.  Only called with the screen is active, and not
        /// when another screen has taken the focus.
        /// </summary>
        public virtual void Draw(GameTime gameTime) { }

        /// <summary>
        /// Tells the screen to exit, giving it time to fade off first
        /// </summary>
        public void ExitScreen()
        {
            if (TransitionOffTime == TimeSpan.Zero)
                ScreenManager.RemoveScreen(this);    // If the screen has a zero transition time, remove it immediately
            else
                IsExiting = true;    // Otherwise flag that it should transition off and then exit.
        }
    }
}
