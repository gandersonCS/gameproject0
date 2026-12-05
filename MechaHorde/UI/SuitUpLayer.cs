using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using CIS580.UI;
using MechaHorde.Audio;

namespace MechaHorde.UI;

/// <summary>
/// The suit-up, played over the lab when a mission launches (in place of a loading screen),
/// like the suit-ups in the Iron Man films, cut to the opening of "Black Rock": the lab goes
/// almost black, and Sara stands in a spotlight in the middle of the screen as a black
/// silhouette (just her hair showing). On the music's beats, the camera moves
/// in on each part of her as her actual suit is put together on her, piece by piece: the legs,
/// the shoulder, the gun (her whole forearm), the chest, and last the helmet, which drops on with
/// one heavy, echoing forge hit on the music's big accent, where the music ends. Each piece comes in to the whir of servos with LEDs glowing
/// under it where it'll go, then connects with a metal hit and the LEDs go out. Then the camera
/// pulls back to show her suited up exactly as she looks in play, and fades out to the mission.
/// </summary>
/// <remarks>
/// <para>
/// The pieces aren't separate art: they're cut, when the layer loads, from the suit's own sprite
/// sheet (her standing, aiming pose), and the silhouette is that same frame in black, so they
/// always match exactly. To suit her up in a different suit, pass that suit's sheet; it only
/// needs the same layout as Space Sara's shooting sheet.
/// </para>
/// <para>
/// Which piece each pixel belongs to is decided by <see cref="PieceAt"/>, by where it is in the
/// 48x48 frame (and, around her head, whether it's the helmet's orange).
/// </para>
/// </remarks>
public class SuitUpLayer : Layer
{
    /// <summary>The suit sheets: with the helmet (the suit) and without (for her hair)</summary>
    public const string DefaultSuit = "Textures/Sprites/Sara/SaraHelmetShooting";
    private const string Unsuited = "Textures/Sprites/Sara/SaraShooting";
    /// <summary>The pose: standing, aiming straight ahead (no muzzle flash)</summary>
    private static readonly Rectangle Pose = new(0, 8 * 48, 48, 48);
    /// <summary>The figure fills this much of the screen's height when the camera is pulled back</summary>
    private const float FigureHeight = 0.8f, FigurePixels = 37;

    private enum PieceKind { Legs, Shoulder, GunForearm, Chest, Helmet }

    /// <summary>
    /// One piece of the suit: when the camera moves in on it, where it comes in from, and the
    /// metal hit it connects with
    /// </summary>
    /// <remarks>
    /// The times (seconds from the start) are when the camera starts moving to it, when its LEDs
    /// come on, when it starts flying in, and when it lands (on a beat of the music)
    /// </remarks>
    private sealed record Piece(PieceKind Kind, double CameraAt, double LedsAt, double FlyAt, double LandsAt,
        Vector2 Focus, float Zoom, Vector2 From, int SplitX, string Hit);

    private const double CameraMove = 0.3;
    private static readonly Color LedColor = new(120, 240, 255), SpotColor = new(255, 236, 210);

    // Short for the legs and shoulder, a little longer for the gun and chest, and a slow build
    // for the helmet, which takes 1.5 s and lands on the music's hit at 5.50 s, where the music ends
    private static readonly Piece[] Pieces =
    {
        new(PieceKind.Legs, 1.00, 1.15, 1.35, 1.65, new Vector2(27, 40), 2.1f, new Vector2(8, 0), 27, "thud2"),
        new(PieceKind.Shoulder, 1.75, 1.85, 1.97, 2.27, new Vector2(24, 19), 3.0f, new Vector2(-9, -5), 0, "clink1"),
        new(PieceKind.GunForearm, 2.37, 2.50, 2.70, 3.07, new Vector2(34, 20), 3.0f, new Vector2(12, 0), 0, "bing1"),
        new(PieceKind.Chest, 3.17, 3.30, 3.50, 3.88, new Vector2(25, 26), 2.2f, new Vector2(10, 0), 25, "bong1"),
        new(PieceKind.Helmet, 4.00, 4.10, 4.30, 5.50, new Vector2(27, 14), 3.0f, new Vector2(0, -30), 0, null),
    };
    /// <summary>The timeline, in seconds: the scene changes, then after the helmet it pulls back to the whole suit</summary>
    private const double FadeIn = 0.6, FigureIn = 0.2, FigureFullyIn = 0.8, PullBack = 5.6, FadeOut = 6.8, Done = 7.5;
    private static readonly Vector2 WholeFigure = new(28, 29);

    private readonly string _suitSheet;
    private readonly Action _onDone;
    private readonly Random _random = new();
    private Texture2D _silhouette, _hair, _vignette, _glow;
    private readonly Texture2D[] _pieces = new Texture2D[Pieces.Length];
    private readonly Texture2D[] _leds = new Texture2D[Pieces.Length];
    private readonly bool[] _moving = new bool[Pieces.Length];
    private readonly bool[] _landed = new bool[Pieces.Length];
    private GameAudio _audio;
    private double _time;
    private bool _done, _started;

    /// <param name="onDone">Called once it has faded to black</param>
    /// <param name="suitSheet">The suit to put on her (its sprite sheet)</param>
    public SuitUpLayer(Action onDone, string suitSheet = DefaultSuit)
    {
        _onDone = onDone;
        _suitSheet = suitSheet;
        IsPopup = true;     // the lab shows through, darkened
        Transition.OnDuration = TimeSpan.Zero;
    }

    /// <summary>
    /// Which piece of the suit a pixel of the 48x48 pose belongs to
    /// </summary>
    private static PieceKind PieceAt(int x, int y, Color color)
    {
        bool orange = color.R > 150 && color.G < 180 && color.B < 60;
        if ((y <= 15 && x >= 21) || (y == 16 && x >= 24) || (y <= 18 && x >= 24 && x <= 31 && orange))
            return PieceKind.Helmet;
        if (y >= 17 && y <= 22 && x >= 30)
            return PieceKind.GunForearm;      // the gun is her whole forearm
        if (y >= 32)
            return PieceKind.Legs;
        if (y >= 16 && y <= 22 && x >= 19 && x <= 29)
            return PieceKind.Shoulder;       // the shoulder plate and upper arm
        return PieceKind.Chest;
    }

    protected override void Load()
    {
        var content = Game.Content;
        _vignette = content.Load<Texture2D>("Textures/SuitUp/vignette");
        _glow = content.Load<Texture2D>("Textures/Title/glow");
        _audio = Game.Services.GetService<GameAudio>();

        // Cut the pieces, the silhouette and her hair out of the pose
        var suit = ReadPose(content.Load<Texture2D>(_suitSheet));
        var unsuited = ReadPose(content.Load<Texture2D>(Unsuited));
        int n = Pose.Width * Pose.Height;
        var silhouette = new Color[n];
        var hair = new Color[n];
        var pieces = new Color[Pieces.Length][];
        for (int i = 0; i < Pieces.Length; i++)
            pieces[i] = new Color[n];
        for (int i = 0; i < n; i++)
        {
            int x = i % Pose.Width, y = i / Pose.Width;
            if (suit[i].A > 0)
            {
                silhouette[i] = new Color(6, 6, 10);
                var kind = PieceAt(x, y, suit[i]);
                pieces[Array.FindIndex(Pieces, p => p.Kind == kind)][i] = suit[i];
            }
            // Her bare head and ponytail (black, but for her hair), until the helmet goes on
            bool head = unsuited[i].A > 0 && x <= 31 && y <= 31 && (suit[i].A == 0 || IsHair(unsuited[i]));
            if (head)
                hair[i] = IsHair(unsuited[i]) ? unsuited[i] : new Color(6, 6, 10);
        }
        _silhouette = MakeTexture(silhouette);
        _hair = MakeTexture(hair);
        for (int i = 0; i < Pieces.Length; i++)
        {
            _pieces[i] = MakeTexture(pieces[i]);
            // The piece's shape in white, for the LEDs glowing where it'll go
            var shape = new Color[n];
            for (int j = 0; j < n; j++)
                if (pieces[i][j].A > 0)
                    shape[j] = Color.White;
            _leds[i] = MakeTexture(shape);
        }

        // These textures were made here, so they're disposed of here too
        Removed += () =>
        {
            _silhouette.Dispose();
            _hair.Dispose();
            foreach (var piece in _pieces)
                piece.Dispose();
            foreach (var led in _leds)
                led.Dispose();
        };

        // The menu music gives way to the suit-up's own (which starts on the first update, so
        // it's in step with the timeline)
        _audio?.FadeOutMusic(0.3);
    }

    private static Color[] ReadPose(Texture2D sheet)
    {
        var pixels = new Color[Pose.Width * Pose.Height];
        sheet.GetData(0, Pose, pixels, 0, pixels.Length);
        return pixels;
    }

    /// <summary>
    /// Sara's blonde hair (her suit is blue-green and grey, her helmet orange)
    /// </summary>
    private static bool IsHair(Color c) => c.A > 0 && c.R > 150 && c.G > 130 && c.B < 140;

    private Texture2D MakeTexture(Color[] pixels)
    {
        var texture = new Texture2D(Game.GraphicsDevice, Pose.Width, Pose.Height);
        texture.SetData(pixels);
        return texture;
    }

    public override void Update(GameTime gameTime)
    {
        if (!_started)
        {
            _started = true;
            _audio?.PlaySuitUpMusic();
        }
        else
        {
            _time += gameTime.ElapsedGameTime.TotalSeconds;
        }

        for (int i = 0; i < Pieces.Length; i++)
        {
            // Servos whir as the piece starts coming in...
            if (!_moving[i] && _time >= Pieces[i].FlyAt)
            {
                _moving[i] = true;
                _audio?.PlaySuitServo();
            }
            // ...and it connects with a metal hit (the helmet with the forge hit)
            if (_landed[i] || _time < Pieces[i].LandsAt)
                continue;
            _landed[i] = true;
            if (Pieces[i].Kind == PieceKind.Helmet)
                _audio?.PlayHelmetForge();
            else
                _audio?.PlaySuitHit(Pieces[i].Hit);
        }

        if (!_done && _time >= Done)
        {
            _done = true;
            _onDone();
        }
    }

    // ------------------------------------------------------------------ the camera

    private static float Ease(double t) { float f = (float)Math.Clamp(t, 0, 1); return f * f * (3 - 2 * f); }

    /// <summary>
    /// What the camera looks at (in pixels of the pose) and how far in it is, now
    /// </summary>
    private (Vector2 Focus, float Zoom) Camera()
    {
        var focus = WholeFigure;
        float zoom = 1;
        foreach (var piece in Pieces)
        {
            float f = Ease((_time - piece.CameraAt) / CameraMove);
            focus = Vector2.Lerp(focus, piece.Focus, f);
            zoom = MathHelper.Lerp(zoom, piece.Zoom, f);
        }
        float back = Ease((_time - PullBack) / 0.45);
        return (Vector2.Lerp(focus, WholeFigure, back), MathHelper.Lerp(zoom, 1, back));
    }

    private double HelmetLands => Pieces[^1].LandsAt;

    // ------------------------------------------------------------------ drawing

    public override void Draw(GameTime gameTime)
    {
        // The lab darkens behind a vignette
        float dark = Ease(_time / FadeIn);
        Stack.FillScreen(Color.Black * (0.94f * dark));
        SpriteBatch.Begin(transformMatrix: UiTransform);
        SpriteBatch.Draw(_vignette, new Rectangle(-40, -40, (int)UiSize.X + 80, (int)UiSize.Y + 80), Color.White * dark);
        SpriteBatch.End();

        var (focus, zoom) = Camera();
        float scale = UiSize.Y * FigureHeight / FigurePixels * zoom;

        // Each piece landing jolts the camera; the helmet most
        var shake = Vector2.Zero;
        for (int i = 0; i < Pieces.Length; i++)
        {
            double since = _time - Pieces[i].LandsAt;
            if (since >= 0 && since < 0.35)
            {
                float amount = (Pieces[i].Kind == PieceKind.Helmet ? 14 : 5) * (float)(1 - since / 0.35);
                shake += new Vector2(Next() * amount, Next() * amount);
            }
        }
        var transform = Matrix.CreateTranslation(-focus.X, -focus.Y, 0) * Matrix.CreateScale(scale, scale, 1)
            * Matrix.CreateTranslation(UiSize.X / 2 + shake.X, UiSize.Y / 2 + shake.Y, 0) * UiTransform;

        // A spotlight on her from above: a soft beam, and a pool of light where she stands
        float figure = Ease((_time - FigureIn) / (FigureFullyIn - FigureIn));
        SpriteBatch.Begin(blendState: BlendState.Additive, transformMatrix: transform);
        var glowCenter = new Vector2(_glow.Width / 2f, _glow.Height / 2f);
        SpriteBatch.Draw(_glow, new Vector2(27, 8), null, SpotColor * (0.22f * figure), 0, glowCenter,
            new Vector2(34f / _glow.Width, 110f / _glow.Height), SpriteEffects.None, 0);
        SpriteBatch.Draw(_glow, new Vector2(27, 47), null, SpotColor * (0.5f * figure), 0, glowCenter,
            new Vector2(40f / _glow.Width, 8f / _glow.Height), SpriteEffects.None, 0);
        SpriteBatch.End();

        // Sara: a black silhouette, with her hair until the helmet goes on
        SpriteBatch.Begin(samplerState: SamplerState.PointClamp, transformMatrix: transform);
        SpriteBatch.Draw(_silhouette, Vector2.Zero, Color.White * figure);
        if (_time < HelmetLands)
            SpriteBatch.Draw(_hair, Vector2.Zero, Color.White * figure);

        SpriteBatch.End();

        // LEDs glowing where each piece will go, until it connects
        SpriteBatch.Begin(blendState: BlendState.Additive, samplerState: SamplerState.PointClamp, transformMatrix: transform);
        for (int i = 0; i < Pieces.Length; i++)
        {
            double since = _time - Pieces[i].LedsAt;
            if (since < 0 || _landed[i])
                continue;
            float on = (float)Math.Clamp(since / 0.15, 0, 1);
            float flicker = 0.75f + 0.25f * MathF.Sin((float)_time * 30 + i);
            SpriteBatch.Draw(_leds[i], Vector2.Zero, LedColor * (0.55f * on * flicker));
        }
        SpriteBatch.End();
        SpriteBatch.Begin(blendState: BlendState.Additive, transformMatrix: transform);
        for (int i = 0; i < Pieces.Length; i++)
        {
            double since = _time - Pieces[i].LedsAt;
            if (since < 0 || _landed[i])
                continue;
            float on = (float)Math.Clamp(since / 0.15, 0, 1);
            SpriteBatch.Draw(_glow, Pieces[i].Focus, null, LedColor * (0.4f * on), 0,
                new Vector2(_glow.Width / 2f, _glow.Height / 2f), 16f / _glow.Width, SpriteEffects.None, 0);
        }
        SpriteBatch.End();

        SpriteBatch.Begin(samplerState: SamplerState.PointClamp, transformMatrix: transform);
        // The suit, each piece flying in (halves from either side for the legs and chest)
        for (int i = 0; i < Pieces.Length; i++)
        {
            var piece = Pieces[i];
            double t = (_time - piece.FlyAt) / (piece.LandsAt - piece.FlyAt);
            if (t < 0)
                continue;
            float p = (float)Math.Clamp(t, 0, 1);
            // Speeding up, then slamming into place (the helmet lowers slowly, then drops)
            float travel = piece.Kind == PieceKind.Helmet ? p * p * p : p * p;
            var offset = piece.From * (1 - travel);
            float alpha = Math.Clamp(p * 3, 0, 1);
            if (piece.SplitX > 0)
            {
                int split = piece.SplitX;
                SpriteBatch.Draw(_pieces[i], new Vector2(-offset.X, offset.Y), new Rectangle(0, 0, split, Pose.Height),
                    Color.White * alpha);
                SpriteBatch.Draw(_pieces[i], new Vector2(split + offset.X, offset.Y),
                    new Rectangle(split, 0, Pose.Width - split, Pose.Height), Color.White * alpha);
            }
            else
            {
                SpriteBatch.Draw(_pieces[i], offset, Color.White * alpha);
            }
        }
        SpriteBatch.End();

        // A white flash over each piece as it locks
        SpriteBatch.Begin(blendState: BlendState.Additive, samplerState: SamplerState.PointClamp, transformMatrix: transform);
        for (int i = 0; i < Pieces.Length; i++)
        {
            double since = _time - Pieces[i].LandsAt;
            if (since >= 0 && since < 0.3)
                SpriteBatch.Draw(_pieces[i], Vector2.Zero, Color.White * (float)(1 - since / 0.3));
        }
        SpriteBatch.End();

        // The helmet's hammer hit flashes the whole screen
        double sinceHelmet = _time - HelmetLands;
        if (sinceHelmet >= 0 && sinceHelmet < 0.5)
            Stack.FillScreen(Color.White * (0.5f * (float)Math.Pow(1 - sinceHelmet / 0.5, 2)));

        // "SUITING UP" while it loads
        SpriteBatch.Begin(transformMatrix: UiTransform);
        string text = _time < HelmetLands ? "SUITING UP" + new string('.', (int)(_time * 2) % 4) : "READY";
        SpriteBatch.DrawString(Theme.TextFont, text, new Vector2(UiSize.X - 360, UiSize.Y - 90),
            Color.White * (0.8f * figure), 0, Vector2.Zero, 0.6f, SpriteEffects.None, 0);
        SpriteBatch.End();

        // Then out to the mission
        float black = Ease((_time - FadeOut) / (Done - 0.1 - FadeOut));
        if (black > 0)
            Stack.FillScreen(Color.Black * black);
    }

    private float Next() => (float)_random.NextDouble() * 2 - 1;
}
