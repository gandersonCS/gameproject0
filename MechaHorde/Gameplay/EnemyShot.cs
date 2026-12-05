using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using MechaHorde.Gameplay.Collisions;

namespace MechaHorde.Gameplay;

/// <summary>
/// A laser bolt fired by a ranged robot at the player. It flies in a straight line, slowly
/// enough to dodge, and hurts the player if it touches her. Positions are in level pixels.
/// </summary>
public class EnemyShot
{
    /// <summary>How fast the bolts fly (level pixels per second; Sara runs at 120)</summary>
    public const float Speed = 80f;

    /// <summary>How much health a bolt takes</summary>
    public const int Damage = 1;

    private const float Lifetime = 3f;
    private static readonly Color GlowColor = new(255, 40, 120);
    private static readonly Color CoreColor = new(255, 210, 230);

    public Vector2 Position;
    public Vector2 Velocity;
    public bool IsActive = true;
    private float _age;

    public EnemyShot(Vector2 position, Vector2 target)
    {
        Position = position;
        Vector2 direction = target - position;
        Velocity = direction.LengthSquared() > 0.001f ? Vector2.Normalize(direction) * Speed : new Vector2(Speed, 0);
    }

    /// <summary>The area that hurts the player</summary>
    public BoundingRectangle Bounds => new(Position.X - 1.5f, Position.Y - 1.5f, 3f, 3f);

    public void Update(float dt)
    {
        Position += Velocity * dt;
        _age += dt;
        if (_age > Lifetime || Position.Y > Enemy.GroundY)
            IsActive = false;
    }

    /// <param name="spriteBatch">Begun with the level's transform</param>
    /// <param name="pixel">A 1x1 white texture</param>
    public void Draw(SpriteBatch spriteBatch, Texture2D pixel)
    {
        if (!IsActive)
            return;
        float angle = System.MathF.Atan2(Velocity.Y, Velocity.X);
        // A short glowing streak with a bright core, pulsing so it's easy to spot
        float pulse = 0.8f + 0.2f * System.MathF.Sin(_age * 30f);
        spriteBatch.Draw(pixel, Position, null, GlowColor * pulse, angle, new Vector2(0.5f, 0.5f), new Vector2(6f, 2.5f), SpriteEffects.None, 0f);
        spriteBatch.Draw(pixel, Position, null, CoreColor, angle, new Vector2(0.5f, 0.5f), new Vector2(4f, 1f), SpriteEffects.None, 0f);
    }
}
