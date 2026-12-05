using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using MechaHorde.Gameplay.Collisions;

namespace MechaHorde.Gameplay;

/// <summary>
/// A repair kit (a glowing wrench) that a destroyed robot sometimes drops: it pops up, falls to
/// the ground, and bobs there. Touching it repairs Sara's armor. It blinks before it vanishes
/// if nobody picks it up. Positions are in level pixels.
/// </summary>
public class RepairKit
{
    /// <summary>How much health a kit gives back</summary>
    public const int HealAmount = 3;

    private const float Lifetime = 14f;
    private const float BlinkTime = 3f;
    private const float Gravity = 500f;
    private const float Size = 10f;     // Drawn this many level pixels across
    private const float HoverHeight = 7f;

    private Vector2 _position;      // The middle of the wrench
    private Vector2 _velocity;
    private bool _landed;
    private float _age;

    public RepairKit(Vector2 position)
    {
        _position = position;
        _velocity = new Vector2(RandomHelper.NextFloat(-30f, 30f), -110f);
    }

    public bool IsCollected { get; private set; }
    public bool IsExpired => _age > Lifetime;

    public Vector2 Position => _position;

    private BoundingRectangle Bounds => new(_position.X - Size / 2, _position.Y - Size / 2, Size, Size);

    /// <summary>
    /// Moves the kit; returns true if the player picked it up this frame
    /// </summary>
    public bool Update(float dt, Player player)
    {
        _age += dt;
        if (!_landed)
        {
            _velocity.Y += Gravity * dt;
            _position += _velocity * dt;
            float rest = Enemy.GroundY - HoverHeight;
            if (_position.Y >= rest)
            {
                _position.Y = rest;
                _landed = true;
            }
        }

        if (!IsCollected && !player.IsDead && player.Health < Player.MaxHealth
            && Bounds.CollidesWith(player.Bounds))
        {
            IsCollected = true;
            return true;
        }
        return false;
    }

    /// <summary>The soft blue glow behind the wrench (in an additive batch)</summary>
    public void DrawGlow(SpriteBatch spriteBatch, Texture2D glow)
    {
        float pulse = 0.55f + 0.25f * MathF.Sin(_age * 5f);
        float size = Size * 2.6f;
        spriteBatch.Draw(glow, new Rectangle((int)(DrawPosition.X - size / 2), (int)(DrawPosition.Y - size / 2), (int)size, (int)size),
            new Color(60, 160, 255) * (pulse * Fade));
    }

    /// <summary>The wrench itself</summary>
    public void Draw(SpriteBatch spriteBatch, Texture2D sprite)
    {
        // Blinks for its last few seconds
        if (Fade < 1f && (int)(_age * 8f) % 2 == 0)
            return;
        float scale = Size / sprite.Width;
        float tilt = _landed ? 0.15f * MathF.Sin(_age * 2.5f) : _age * 8f;
        spriteBatch.Draw(sprite, DrawPosition, null, Color.White, tilt,
            new Vector2(sprite.Width / 2f, sprite.Height / 2f), scale, SpriteEffects.None, 0f);
    }

    private Vector2 DrawPosition => _position + new Vector2(0, _landed ? MathF.Sin(_age * 3f) * 1.5f : 0);

    private float Fade => _age > Lifetime - BlinkTime ? 0.5f : 1f;
}
