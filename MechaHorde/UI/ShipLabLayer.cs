using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using CIS580.UI;
using MechaHorde.Audio;

namespace MechaHorde.UI;

/// <summary>
/// The lab aboard Sara's ship: the main menu's backdrop. Its big window looks out on the red
/// sky and drifting planet of the <see cref="BackgroundLayer"/> beneath it, and Sara stands to
/// the right of the menu.
/// </summary>
/// <remarks>
/// <para>
/// After the title screen, Sara walks out of the dark doorway on the right, stepping into the
/// light as she comes, and stops in her spot (timed by <see cref="TitleTimeline"/>). Without the
/// title sequence (e.g. coming back from a game) she is already standing there.
/// </para>
/// <para>
/// When the campaign starts, she suits up (<see cref="SuitUp"/>), like the suit-up before each
/// mission in the Iron Man 2 game: as the menu slides away her helmet drops onto her head, and
/// it locks on with one heavy, echoing hammer hit, a flash and a jolt. The hit rings out as the
/// lab fades to black.
/// </para>
/// </remarks>
public class ShipLabLayer : Layer
{
    // The lab art is 1920x1080 (320x180 pixel art at 6x); positions are in its pixels
    private const float SceneWidth = 1920, SceneHeight = 1080;
    private const float SaraScale = 6;
    /// <summary>In the dark doorway, and her spot in front of the holo-table</summary>
    private static readonly Vector2 Doorway = new(1722, 905), Spot = new(1440, 985);
    private const float WalkUnitsPerFrame = 26;

    /// <summary>The helmet starts dropping, and lands (with the hammer hit), in seconds from the start of the suit-up</summary>
    private const double DropStart = 0.45, ClangAt = 0.8;
    /// <summary>How high above her head the helmet drops from, in sprite pixels</summary>
    private const float DropHeight = 40;
    /// <summary>The hit rings out, then the lab fades to black</summary>
    private const double FadeToBlack = 2.6, SuitUpLength = 3.5;

    private readonly TitleSequence _intro;
    private readonly Random _random = new();
    private Texture2D _lab, _sara, _helmet, _helmetPiece, _glow;
    private GameAudio _audio;
    private double _time;
    private double? _suitUp;     // seconds since the suit-up started, or null
    private bool _clanged;

    /// <summary>
    /// True once the suit-up has finished and the screen is black
    /// </summary>
    public bool SuitUpFinished => _suitUp >= SuitUpLength;

    /// <summary>
    /// Starts Sara suiting up
    /// </summary>
    public void SuitUp()
    {
        if (_suitUp != null)
            return;
        _suitUp = 0;
        _clanged = false;
        _audio?.PlaySuitUpShot();
        _audio?.FadeOutMusic(ClangAt - 0.1);
    }

    /// <param name="intro">
    /// The title sequence Sara walks in after, or null if she should already be standing in the lab
    /// </param>
    public ShipLabLayer(TitleSequence intro = null)
    {
        _intro = intro;
        IsBackdrop = true;
        InputMode = InputMode.None;
        Transition.OnDuration = TimeSpan.FromSeconds(0.4);
    }

    protected override void Load()
    {
        _lab = Game.Content.Load<Texture2D>("Textures/Title/lab");
        _sara = Game.Content.Load<Texture2D>(SaraPoses.Sheet);
        _helmet = Game.Content.Load<Texture2D>(SaraPoses.HelmetSheet);
        _helmetPiece = Game.Content.Load<Texture2D>(SaraPoses.HelmetPiece);
        _glow = Game.Content.Load<Texture2D>("Textures/Title/glow");
        _audio = Game.Services.GetService<GameAudio>();
    }

    public override void Update(GameTime gameTime)
    {
        double dt = gameTime.ElapsedGameTime.TotalSeconds;
        _time += dt;
        if (_suitUp == null)
            return;

        _suitUp += dt;
        if (!_clanged && _suitUp >= ClangAt)
        {
            _clanged = true;
            _audio?.PlayHelmetClang();
        }
    }

    public override void Draw(GameTime gameTime)
    {
        float alpha = Transition.Alpha;
        float cover = Math.Max(UiSize.X / SceneWidth, UiSize.Y / SceneHeight);
        // The hammer hit jolts the camera
        var shake = Vector2.Zero;
        double sinceClang = (_suitUp ?? 0) - ClangAt;
        if (sinceClang >= 0 && sinceClang < 0.45)
        {
            float amount = 16 * (float)(1 - sinceClang / 0.45);
            shake = new Vector2(Next() * amount, Next() * amount * 0.6f);
        }

        var transform = Matrix.CreateTranslation(-SceneWidth / 2 + shake.X, -SceneHeight / 2 + shake.Y, 0)
            * Matrix.CreateScale(cover, cover, 1)
            * Matrix.CreateTranslation(UiSize.X / 2, UiSize.Y / 2, 0)
            * UiTransform;

        SpriteBatch.Begin(samplerState: SamplerState.PointClamp, transformMatrix: transform);
        SpriteBatch.Draw(_lab, Vector2.Zero, Color.White * alpha);
        DrawSara(alpha);
        SpriteBatch.End();

        if (_suitUp is double suit)
        {
            // A flare off the helmet, and a white flash, as it locks on
            if (sinceClang >= 0 && sinceClang < 0.6)
            {
                float f = (float)(1 - sinceClang / 0.6);
                SpriteBatch.Begin(blendState: BlendState.Additive, transformMatrix: transform);
                var visor = Spot + new Vector2(2, -32) * SaraScale;
                SpriteBatch.Draw(_glow, visor, null, new Color(255, 190, 120) * f, 0,
                    new Vector2(_glow.Width / 2f), (60 + 220 * (1 - f)) / _glow.Width, SpriteEffects.None, 0);
                SpriteBatch.End();
                Stack.FillScreen(Color.White * (0.45f * f * f));
            }
            float black = TitleSequence.Ramp(suit, FadeToBlack, SuitUpLength - 0.1);
            if (black > 0)
                Stack.FillScreen(Color.Black * black);
        }
    }

    private float Next() => (float)_random.NextDouble() * 2 - 1;

    /// <summary>
    /// Sara walking in from the doorway, coming to a stop, or standing (facing the menu)
    /// </summary>
    private void DrawSara(float alpha)
    {
        var effects = SpriteEffects.FlipHorizontally;
        double sincePress = _intro?.SincePress ?? double.MaxValue;
        if (sincePress < TitleTimeline.LabWalkStart)
            return;     // still in the dark of the doorway

        Vector2 feet;
        Rectangle frame;
        float light = 1;
        if (sincePress < TitleTimeline.LabWalkEnd)
        {
            float f = TitleSequence.Ramp(sincePress, TitleTimeline.LabWalkStart, TitleTimeline.LabWalkEnd);
            feet = Vector2.Lerp(Doorway, Spot, f);
            frame = SaraPoses.Walk(Vector2.Distance(Doorway, feet), WalkUnitsPerFrame);
            // She comes out of the shadow into the lab's light
            light = TitleSequence.Smooth(Math.Clamp(f * 1.6f, 0, 1));
        }
        else
        {
            feet = Spot;
            double standing = sincePress == double.MaxValue ? double.MaxValue : sincePress - TitleTimeline.LabWalkEnd;
            frame = standing < SaraPoses.RunStopFrames / SaraPoses.RunStopFps
                ? SaraPoses.Stop(standing)
                : SaraPoses.Idle(_time);
        }

        var tint = Color.Lerp(new Color(4, 4, 8), Color.White, light) * alpha;
        if (_clanged)
        {
            // Suited up: the helmet frame, with her hair tucked away
            SpriteBatch.Draw(_helmet, feet, frame, tint, 0, SaraPoses.Origin, SaraScale, effects, 0);
            return;
        }
        SpriteBatch.Draw(_sara, feet, frame, tint, 0, SaraPoses.Origin, SaraScale, effects, 0);
        if (_suitUp is double suit && suit >= DropStart && frame.Y == 0)
        {
            // The helmet dropping onto her head, speeding up as it falls (the piece sheet has
            // just the helmet, one cell per idle frame)
            float p = TitleSequence.Ramp(suit, DropStart, ClangAt);
            float height = DropHeight * (1 - p * p);
            var piece = new Rectangle(frame.X, 0, SaraPoses.Cell, SaraPoses.Cell);
            SpriteBatch.Draw(_helmetPiece, feet, piece, tint * TitleSequence.Ramp(suit, DropStart, DropStart + 0.08), 0,
                SaraPoses.Origin + new Vector2(0, height), SaraScale, effects, 0);
        }
    }
}
