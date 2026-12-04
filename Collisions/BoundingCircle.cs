using Microsoft.Xna.Framework;

namespace CollisionExercise.Collisions
{
    /// <summary>
    /// A Struct that represents a bounding circle for collision detection.
    /// </summary>
    public class BoundingCircle
    {
        /// <summary>
        /// The new bounding Circle
        /// </summary>
        public Vector2 Center;
        public float Radius;
        public BoundingCircle(Vector2 center, float radius)
        {
            Center = center;
            Radius = radius;
        }

        /// <summary>
        /// Determines whether this bounding circle intersects with another bounding circle.
        /// </summary>
        public bool CollidesWith(BoundingCircle other)
        {
            return CollisionHelper.Collides(this, other);
        }
        public bool CollidesWith(BoundingRectangle other)
        {
            return CollisionHelper.Collides(this, other);
        }
    }
}
