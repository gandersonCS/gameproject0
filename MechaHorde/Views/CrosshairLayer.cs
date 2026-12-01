using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using CIS580.UI;

namespace MechaHorde.Views;

/// <summary>
/// The crosshair Sara aims with during play, drawn at the mouse in place of the pointer. It
/// kicks out a little and brightens each time she fires. It only shows while the game is being
/// played (not under the pause menu, and never in the menus), when the isPlaying check says so;
/// the rest of the time the normal pointer is back.
/// </summary>
/// <remarks>
/// The crosshair is circle-5 from the Crosshairs Pack by fluxord (CC-BY-SA 3.0).
/// </remarks>
public class CrosshairLayer : Layer
{
    /// <summary>How big the crosshair is on screen, in UI units</summary>
    private const float Size = 64;
    private static readonly Color Tint = new(140, 255, 250);

    private readonly Func<bool> _isPlaying;
    private Texture2D _crosshair;
    private float _kick;

    /// <param name="isPlaying">Whether the game is being played right now (so the crosshair shows)</param>
    public CrosshairLayer(Func<bool> isPlaying)
    {
        _isPlaying = isPlaying;
        IsPopup = true;
        InputMode = InputMode.None;
    }

    protected override void Load()
    {
        _crosshair = Game.Content.Load<Texture2D>("Textures/Crosshair/circle_5");
        // Bring the pointer back once the game is over
        var game = Game;
        Removed += () => game.IsMouseVisible = true;
    }

    /// <summary>
    /// Kicks the crosshair out (when Sara fires)
    /// </summary>
    public void Kick() => _kick = 1f;

    public override void Update(GameTime gameTime)
    {
        _kick = Math.Max(0, _kick - (float)gameTime.ElapsedGameTime.TotalSeconds * 8);
        // The system pointer is hidden while the crosshair stands in for it
        Game.IsMouseVisible = !_isPlaying();
    }

    public override void Draw(GameTime gameTime)
    {
        if (!_isPlaying())
            return;
        var at = Stack.ScreenToUi(Input.Current.Mouse.Position);
        float size = Size * (1 + 0.2f * _kick);
        var color = Color.Lerp(Tint, Color.White, _kick) * Transition.Alpha;
        SpriteBatch.Begin(transformMatrix: UiTransform);
        SpriteBatch.Draw(_crosshair, new Rectangle((int)(at.X - size / 2), (int)(at.Y - size / 2), (int)size, (int)size), color);
        SpriteBatch.End();
    }
}
