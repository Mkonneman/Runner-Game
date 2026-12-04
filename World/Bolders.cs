using CollisionExercise.Collisions;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Content;
using Microsoft.Xna.Framework.Graphics;
using System;

namespace Runner_Game
{
    /// <summary>
    /// A falling spiked rock, the obstacle you dodge or smash
    /// </summary>
    public class Bolders
    {
        // How fast this rock falls down the screen, picked at random
        private readonly float fallSpeed;

        // Size of the boulder sprite (boulder.png 128x128)
        private const int FRAME_WIDTH = 128;
        private const int FRAME_HEIGHT = 128;

        // Scale (128px art drawn 1:1, a bit bigger the lower it gets)
        private float baseScale = 1f;
        private float scale => baseScale * MathHelper.Lerp(0.85f, 1.05f, MathHelper.Clamp(position.Y / 470f, 0, 1));

        // Rock color variations - the gray sprite gets tinted by one of these
        public static readonly Color[] RockColors =
        {
            Color.White,                 // plain gray stone
            new Color(255, 150, 100),    // lava rock
            new Color(150, 200, 255),    // ice rock
            new Color(170, 230, 140),    // mossy rock
            new Color(200, 160, 255),    // crystal rock
            new Color(210, 180, 130),    // sandstone
        };
        private static readonly Random random = new();
        private Color tint;

        // Lets add tilt to the rock to give it life
        private float rotation;
        private float spinSpeed; 

        // Fell past the bottom, the cave deletes it
        public bool IsOffScreen { get; private set; }

        // Texture and position 
        private Texture2D texture;
        private Vector2 position = new Vector2(427, 475);

        // Position
        public Vector2 Position { get => position; set => position = value; }

        // Tint  
        public Color Tint => tint;

        // Fall speed (the next rock spawned above this one uses it as its max)
        public float FallSpeed => fallSpeed;


        // New rock just above the screen at laneX (the cave picks the spot), never faster than maxSpeed
        public Bolders(float laneX, float maxSpeed = float.MaxValue)
        {
            // Every rock gets its own size and speed (set first, the spawn height below uses scale)
            baseScale = RandomHelper.NextFloat(0.72f, 0.88f);

            // Mostly slow, about 1 in 5 is a fast one
            float speed = RandomHelper.Next(0, 4) == 0 ? RandomHelper.NextFloat(250f, 300f) : RandomHelper.NextFloat(120f, 240f);
            fallSpeed = MathF.Min(speed, maxSpeed);

            // Start just above the screen so it falls into view instead of popping in
            position = new Vector2(laneX, -(FRAME_HEIGHT * scale));

            // Random color tints for the rocks (oooo color...)
            tint = RockColors[random.Next(RockColors.Length)];

            // Random starting tilt and a gentle spin either direction (Its falling!!....)
            rotation = MathHelper.ToRadians(random.Next(-20, 21));
            spinSpeed = MathHelper.ToRadians(random.Next(15, 46)) * (random.Next(2) == 0 ? -1 : 1);
        }

        // Smaller circle for the rock hitting HIM (the old size, so near misses feel fair)
        public BoundingCircle HitBounds => new BoundingCircle(Bounds.Center, FRAME_WIDTH * scale * 0.32f);

        // Big circle for HIM hitting the rock (smash, rockets, lasers), covers the whole body
        public BoundingCircle Bounds
        {
            get
            {
                float height = FRAME_HEIGHT * scale;
                float width = FRAME_WIDTH * scale;
                var center = new Vector2(position.X, position.Y - height / 2f);
                return new BoundingCircle(center, width * 0.42f); // covers the body, only the spike tips stick out
            }
        }

        // Loads the rock art
        public void LoadContent(ContentManager content)
        {
            texture = content.Load<Texture2D>("Images/Gameplay/spike_rock");
        }

        // Falls and spins, flags itself once it's past the bottom
        public void Update(GameTime gameTime, int screenHeight)
        {
            position.Y += fallSpeed * (float)gameTime.ElapsedGameTime.TotalSeconds;
            // Rotation...
            rotation += spinSpeed * (float)gameTime.ElapsedGameTime.TotalSeconds;

            if (position.Y - FRAME_HEIGHT * scale > screenHeight)
            {
                IsOffScreen = true;
            }
        }

        // Draws it spinning around its middle with its tint
        public void Draw(SpriteBatch spriteBatch)
        {
            // We need the rock to rotate in place not from the bottom so it doesnt float away
            var origin = new Vector2(FRAME_WIDTH / 2f, FRAME_HEIGHT / 2f);
            var drawPos = new Vector2(position.X, position.Y - FRAME_HEIGHT * scale / 2f);

            // Rotation angle + Color tint (2 birds one line...)
            spriteBatch.Draw(texture, drawPos, null, tint, rotation, origin, scale, SpriteEffects.None, 0f);
        }
    }
}
