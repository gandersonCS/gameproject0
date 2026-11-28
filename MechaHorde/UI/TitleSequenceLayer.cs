using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using CIS580.Input;
using CIS580.UI;

namespace MechaHorde.UI;

/// <summary>
/// The opening credits and the title screen: Sara, in black silhouette, standing on the open
/// ramp of her ship, watching robots swarm and bomb her home planet. "Press any button" sends
/// her back into the dark of the ship, and the screen fades through black to the lab
/// (<see cref="ShipLabLayer"/>, beneath this one), where the main menu appears.
/// </summary>
/// <remarks>
/// <para>
/// Everything is timed by the shared <see cref="TitleSequence"/> (see <see cref="TitleTimeline"/>).
/// The layer manages its own fades, so its transition is instant; the main menu state closes
/// it once the lab is showing.
/// </para>
/// <para>
/// The scene is laid out on a 1920x1080 canvas (the size of the ship art) and scaled to cover
/// the screen. The space battle is simulated just for show: robots spiral in toward the planet
/// firing, the planet fires back, and fires and explosions break out across its surface.
/// </para>
/// </remarks>
public class TitleSequenceLayer : Layer
{
    // The scene canvas, in scene units (the ship art is 1920x1080)
    private const float SceneWidth = 1920, SceneHeight = 1080;

    private static readonly Vector2 PlanetCenter = new(1460, 600);
    private const float PlanetRadius = 300;
    /// <summary>The planet art is 3000 px square; the planet is a circle of radius 1340 in its middle</summary>
    private const float PlanetArtRadius = 1340, PlanetArtCenter = 1500;

    /// <summary>Where Sara stands, on the ramp's edge</summary>
    private static readonly Vector2 SaraFeet = new(704, 818);
    /// <summary>The ship art is 8x pixel art, so Sara is drawn at 8x too</summary>
    private const float SaraScale = 8;
    private const float WalkAwaySpeed = 260;
    private const float WalkUnitsPerFrame = 26;

    private static readonly Color SpaceTop = new(10, 4, 14), SpaceBottom = new(92, 14, 26);
    private static readonly Color Silhouette = new(2, 1, 3);
    private static readonly Color RimLight = new(150, 34, 40);
    private static readonly Color RobotShade = new(22, 8, 12);
    private static readonly Color EnemyFire = new(255, 90, 50), DefenseFire = new(90, 205, 255);
    private static readonly Color FireGlow = new(255, 120, 40);

    private static readonly Buttons[] PadButtons =
    {
        Buttons.A, Buttons.B, Buttons.X, Buttons.Y, Buttons.Start, Buttons.Back,
        Buttons.LeftShoulder, Buttons.RightShoulder, Buttons.LeftTrigger, Buttons.RightTrigger,
        Buttons.LeftStick, Buttons.RightStick,
        Buttons.DPadUp, Buttons.DPadDown, Buttons.DPadLeft, Buttons.DPadRight, Buttons.BigButton,
    };

    private readonly TitleSequence _sequence;
    private readonly Random _random = new(580);

    private Texture2D _bay, _glow, _planet, _sara, _gunner, _securiBot, _logo, _credit;

    private struct Star { public Vector2 Position; public float Size, Brightness, Phase; }
    private sealed class Robot
    {
        public float Angle, Radius, AngularSpeed, DiveSpeed, Scale, Bob, FireTimer;
        public int Kind;
        public Vector2 Position;
        public bool InFront;
    }
    private sealed class Bolt
    {
        public Vector2 From, To;
        public float Age, Life;
        public Color Color;
        public Robot Target;    // for the planet's shots: the robot it destroys
        public float BlastSize;
    }
    private sealed class Blast { public Vector2 Position; public float Age, Life, Size; public Color Color; }
    private struct Fire { public Vector2 Offset; public float Size, Phase; }

    private readonly Star[] _stars = new Star[320];
    private readonly List<Robot> _robots = new();
    private readonly List<Bolt> _bolts = new();
    private readonly List<Blast> _blasts = new();
    private readonly Fire[] _fires = new Fire[16];
    private float _defenseTimer, _bigBlastTimer, _battleTime;

    public TitleSequenceLayer(TitleSequence sequence)
    {
        _sequence = sequence;
        IsPopup = true;     // the lab stays drawn beneath, ready for the fade
        Transition.OnDuration = TimeSpan.Zero;
        Transition.OffDuration = TimeSpan.Zero;
    }

    protected override void Load()
    {
        var content = Game.Content;
        _bay = content.Load<Texture2D>("Textures/Title/ship_bay");
        _glow = content.Load<Texture2D>("Textures/Title/glow");
        _planet = content.Load<Texture2D>("Textures/Menu/planet1");
        _sara = content.Load<Texture2D>(SaraPoses.Sheet);
        _gunner = content.Load<Texture2D>("Textures/Sprites/Enemies/RobotGunner");
        _securiBot = content.Load<Texture2D>("Textures/Sprites/Enemies/SecuriBot");
        _logo = content.Load<Texture2D>("Textures/Title/logo");
        _credit = content.Load<Texture2D>("Textures/Title/credit_gheran");

        for (int i = 0; i < _stars.Length; i++)
        {
            _stars[i] = new Star
            {
                Position = new Vector2(Next(0, SceneWidth), Next(0, SceneHeight * 0.85f)),
                Size = _random.NextDouble() < 0.12 ? 3 : 2,
                Brightness = Next(0.25f, 1f),
                Phase = Next(0, MathHelper.TwoPi),
            };
        }
        for (int i = 0; i < _fires.Length; i++)
            _fires[i] = new Fire { Offset = RandomOnFace(0.92f), Size = Next(18, 46), Phase = Next(0, 100) };
        for (int i = 0; i < 46; i++)
            _robots.Add(SpawnRobot(Next(PlanetRadius + 40, PlanetRadius + 520)));

        // Run the battle for a while first, so it's already raging when the scene fades up
        for (int i = 0; i < 300; i++)
            Simulate(1 / 30f);
    }

    public override void Update(GameTime gameTime)
    {
        Simulate(Math.Min(0.1f, (float)gameTime.ElapsedGameTime.TotalSeconds));
    }

    public override void HandleInput(GameTime gameTime)
    {
        if (AnyButtonPressed() && _sequence.Press())
            Theme.Sounds.Play(UiSound.Confirm);
    }

    /// <summary>
    /// True if any key, mouse button or gamepad button was pressed this frame (except F11,
    /// which switches fullscreen)
    /// </summary>
    private bool AnyButtonPressed()
    {
        var now = Input.Current;
        var before = Input.Previous;

        foreach (var key in now.Keyboard.GetPressedKeys())
            if (key != Keys.F11 && before.Keyboard.IsKeyUp(key))
                return true;

        if (Clicked(now.Mouse.LeftButton, before.Mouse.LeftButton)
            || Clicked(now.Mouse.RightButton, before.Mouse.RightButton)
            || Clicked(now.Mouse.MiddleButton, before.Mouse.MiddleButton))
            return true;

        for (int i = 0; i < InputState.MaxGamePads; i++)
        {
            var pad = now.GamePad(i);
            if (!pad.IsConnected)
                continue;
            var was = before.GamePad(i);
            foreach (var button in PadButtons)
                if (pad.IsButtonDown(button) && was.IsButtonUp(button))
                    return true;
        }
        return false;
    }

    private static bool Clicked(ButtonState now, ButtonState before)
        => now == ButtonState.Pressed && before == ButtonState.Released;

    // ------------------------------------------------------------------ the battle

    private void Simulate(float dt)
    {
        _battleTime += dt;

        // Robots spiral in on a tilted orbit, firing at the planet; those that reach it crash
        // in and are replaced by new arrivals from far out
        for (int i = 0; i < _robots.Count; i++)
        {
            var robot = _robots[i];
            robot.Angle += robot.AngularSpeed * dt;
            robot.Radius -= robot.DiveSpeed * dt;
            robot.Bob += dt;
            float s = MathF.Sin(robot.Angle);
            robot.Position = PlanetCenter + new Vector2(MathF.Cos(robot.Angle) * robot.Radius,
                s * robot.Radius * 0.42f + MathF.Sin(robot.Bob * 2.3f) * 6);
            robot.InFront = s > 0 || Vector2.Distance(robot.Position, PlanetCenter) > PlanetRadius;

            if (robot.Radius < PlanetRadius * 0.95f)
            {
                if (robot.InFront)
                    AddBlast(robot.Position, Next(70, 120), FireGlow, 0.9f);
                _robots[i] = SpawnRobot(Next(PlanetRadius + 380, PlanetRadius + 600));
                continue;
            }

            robot.FireTimer -= dt;
            if (robot.FireTimer <= 0)
            {
                robot.FireTimer = Next(0.6f, 2.4f);
                if (robot.InFront)
                {
                    var target = PlanetCenter + RandomOnFace(0.9f) * PlanetRadius;
                    _bolts.Add(new Bolt
                    {
                        From = robot.Position, To = target, Life = Vector2.Distance(robot.Position, target) / 900f,
                        Color = EnemyFire, BlastSize = Next(26, 60),
                    });
                }
            }
        }

        // The planet shoots back, now and then knocking a robot out of the sky
        _defenseTimer -= dt;
        if (_defenseTimer <= 0)
        {
            _defenseTimer = Next(0.25f, 0.9f);
            var target = _robots[_random.Next(_robots.Count)];
            if (target.InFront)
            {
                var from = PlanetCenter + RandomOnFace(0.85f) * PlanetRadius;
                _bolts.Add(new Bolt
                {
                    From = from, To = target.Position, Life = Vector2.Distance(from, target.Position) / 1300f,
                    Color = DefenseFire, Target = target, BlastSize = Next(40, 70),
                });
            }
        }

        // Every few seconds, something big goes up on the surface
        _bigBlastTimer -= dt;
        if (_bigBlastTimer <= 0)
        {
            _bigBlastTimer = Next(1.6f, 3.2f);
            AddBlast(PlanetCenter + RandomOnFace(0.8f) * PlanetRadius, Next(140, 230), FireGlow, 1.6f);
        }

        for (int i = _bolts.Count - 1; i >= 0; i--)
        {
            var bolt = _bolts[i];
            bolt.Age += dt;
            if (bolt.Age < bolt.Life)
                continue;
            if (bolt.Target != null)
            {
                int index = _robots.IndexOf(bolt.Target);
                if (index >= 0)
                {
                    AddBlast(bolt.Target.Position, bolt.BlastSize, new Color(255, 200, 120), 0.6f);
                    _robots[index] = SpawnRobot(Next(PlanetRadius + 380, PlanetRadius + 600));
                }
            }
            else
            {
                AddBlast(bolt.To, bolt.BlastSize, FireGlow, 0.7f);
            }
            _bolts.RemoveAt(i);
        }

        for (int i = _blasts.Count - 1; i >= 0; i--)
        {
            _blasts[i].Age += dt;
            if (_blasts[i].Age >= _blasts[i].Life)
                _blasts.RemoveAt(i);
        }
    }

    private Robot SpawnRobot(float radius) => new()
    {
        Angle = Next(0, MathHelper.TwoPi),
        Radius = radius,
        AngularSpeed = Next(0.12f, 0.35f) * (_random.Next(5) == 0 ? -1 : 1),
        DiveSpeed = Next(6, 22),
        Scale = Next(0.6f, 1.1f),
        Bob = Next(0, 10),
        FireTimer = Next(0, 2),
        Kind = _random.Next(3) == 0 ? 1 : 0,
    };

    private void AddBlast(Vector2 position, float size, Color color, float life)
        => _blasts.Add(new Blast { Position = position, Size = size, Color = color, Life = life });

    /// <summary>
    /// A random point on the planet's visible face, as an offset from its centre in planet radii
    /// </summary>
    private Vector2 RandomOnFace(float maxRadius)
    {
        float angle = Next(0, MathHelper.TwoPi);
        float r = MathF.Sqrt((float)_random.NextDouble()) * maxRadius;
        return new Vector2(MathF.Cos(angle) * r, MathF.Sin(angle) * r);
    }

    private float Next(float min, float max) => min + (float)_random.NextDouble() * (max - min);

    // ------------------------------------------------------------------ drawing

    public override void Draw(GameTime gameTime)
    {
        double t = _sequence.Time;
        double w = _sequence.SincePress;

        // After the scene has gone to black: just the black, lifting to reveal the lab beneath
        if (w >= TitleTimeline.SceneGone)
        {
            float black = 1 - TitleSequence.Ramp(w, TitleTimeline.LabIn, TitleTimeline.LabFullyIn);
            if (black > 0)
                Stack.FillScreen(Color.Black * black);
            return;
        }

        Stack.FillScreen(Color.Black);

        // The scene, unless it's still all black for the credits
        if (t >= TitleTimeline.SceneIn)
        {
            // The camera slowly pushes in; the ship (nearer) more than the planet (far away)
            float push = TitleSequence.Smooth(TitleSequence.Ramp(t, TitleTimeline.SceneIn, TitleTimeline.CameraPushEnds));
            DrawSpace(SceneTransform(1.03f - 0.03f * push));
            DrawShip(SceneTransform(1.08f - 0.08f * push), t, w);

            float fadeIn = TitleSequence.Ramp(t, TitleTimeline.SceneIn, TitleTimeline.SceneFullyIn);
            float fadeOut = w >= 0 ? TitleSequence.Ramp(w, TitleTimeline.SceneOut, TitleTimeline.SceneGone) : 0;
            float black = 1 - fadeIn * (1 - fadeOut);
            if (black > 0)
                Stack.FillScreen(Color.Black * black);

            DrawTitleText(t, w);
        }

        DrawCredits(t);
    }

    /// <summary>
    /// The transform from the 1920x1080 scene to the screen: scaled to cover it, centred, then
    /// zoomed about the centre
    /// </summary>
    private Matrix SceneTransform(float zoom)
    {
        float cover = Math.Max(UiSize.X / SceneWidth, UiSize.Y / SceneHeight) * zoom;
        return Matrix.CreateTranslation(-SceneWidth / 2, -SceneHeight / 2, 0)
            * Matrix.CreateScale(cover, cover, 1)
            * Matrix.CreateTranslation(UiSize.X / 2, UiSize.Y / 2, 0)
            * UiTransform;
    }

    /// <summary>
    /// The red-black sky, stars, the planet and the battle around it
    /// </summary>
    private void DrawSpace(Matrix transform)
    {
        var blank = Stack.BlankTexture;
        float time = _battleTime;

        SpriteBatch.Begin(transformMatrix: transform);
        // The same dusk palette as the menus: near black at the top, deep red at the bottom
        const int bands = 40;
        float band = SceneHeight / bands;
        for (int i = 0; i < bands; i++)
        {
            float f = i / (bands - 1f);
            SpriteBatch.Draw(blank, new Rectangle(-40, (int)(i * band), (int)SceneWidth + 80, (int)band + 2),
                Color.Lerp(SpaceTop, SpaceBottom, f * f));
        }
        foreach (var star in _stars)
        {
            float twinkle = 0.65f + 0.35f * MathF.Sin(time * 2.1f + star.Phase);
            SpriteBatch.Draw(blank, new Rectangle((int)star.Position.X, (int)star.Position.Y, (int)star.Size, (int)star.Size),
                Color.White * (star.Brightness * twinkle));
        }
        // Robots on the far side of their orbits, behind the planet
        foreach (var robot in _robots)
            if (!robot.InFront)
                DrawRobot(robot, 0.7f);
        SpriteBatch.End();

        // A red haze around the planet, as if its sky is burning
        SpriteBatch.Begin(blendState: BlendState.Additive, transformMatrix: transform);
        DrawGlow(PlanetCenter, PlanetRadius * 3.0f, new Color(120, 20, 24) * 0.35f);
        SpriteBatch.End();

        SpriteBatch.Begin(transformMatrix: transform);
        float planetScale = PlanetRadius / PlanetArtRadius;
        SpriteBatch.Draw(_planet, PlanetCenter, null, Color.White, 0, new Vector2(PlanetArtCenter),
            planetScale, SpriteEffects.None, 0);
        foreach (var robot in _robots)
            if (robot.InFront)
                DrawRobot(robot, 1f);
        SpriteBatch.End();

        // Everything that glows: fires on the surface, bolts, explosions, the robots' eyes
        SpriteBatch.Begin(blendState: BlendState.Additive, transformMatrix: transform);
        foreach (var fire in _fires)
        {
            float flicker = 0.6f + 0.4f * MathF.Sin(time * 9 + fire.Phase) * MathF.Sin(time * 3.7f + fire.Phase * 2);
            DrawGlow(PlanetCenter + fire.Offset * PlanetRadius, fire.Size * (0.8f + 0.3f * flicker), FireGlow * (0.55f * flicker));
        }
        foreach (var robot in _robots)
            if (robot.InFront)
                DrawGlow(robot.Position + new Vector2(0, -4 * robot.Scale), 14 * robot.Scale, new Color(255, 40, 40) * 0.8f);
        foreach (var bolt in _bolts)
            DrawBolt(bolt);
        foreach (var blast in _blasts)
        {
            float f = blast.Age / blast.Life;
            float size = blast.Size * (0.4f + 0.9f * MathF.Sqrt(f));
            DrawGlow(blast.Position, size, blast.Color * (1 - f));
            DrawGlow(blast.Position, size * 0.35f, Color.White * (1 - f) * (1 - f));
        }
        SpriteBatch.End();
    }

    private void DrawRobot(Robot robot, float brightness)
    {
        bool movingLeft = MathF.Sin(robot.Angle) * robot.AngularSpeed > 0;
        var effects = movingLeft ? SpriteEffects.FlipHorizontally : SpriteEffects.None;
        float depth = robot.InFront ? 1f : 0.7f;
        var color = Color.Lerp(Color.Black, RobotShade, brightness);
        if (robot.Kind == 0)
        {
            // A flying gunner, alternating its two hover frames
            int frame = 3 + (int)(robot.Bob * 8) % 2;
            var source = new Rectangle(frame * 64, 0, 64, 64);
            SpriteBatch.Draw(_gunner, robot.Position, source, color, 0, new Vector2(32, 32),
                0.55f * robot.Scale * depth, effects, 0);
        }
        else
        {
            var source = new Rectangle(((int)(robot.Bob * 6) % 5) * 13, 0, 13, 29);
            SpriteBatch.Draw(_securiBot, robot.Position, source, color, 0, new Vector2(6.5f, 14.5f),
                1.3f * robot.Scale * depth, effects, 0);
        }
    }

    private void DrawGlow(Vector2 center, float diameter, Color color)
    {
        SpriteBatch.Draw(_glow, center, null, color, 0, new Vector2(_glow.Width / 2f, _glow.Height / 2f),
            diameter / _glow.Width, SpriteEffects.None, 0);
    }

    /// <summary>
    /// A bolt is a short streak travelling from its shooter to its target
    /// </summary>
    private void DrawBolt(Bolt bolt)
    {
        var direction = bolt.To - bolt.From;
        float length = direction.Length();
        if (length < 1)
            return;
        direction /= length;
        float f = bolt.Age / bolt.Life;
        var head = bolt.From + direction * (length * f);
        float streak = Math.Min(70, length * f);
        float angle = MathF.Atan2(direction.Y, direction.X);
        SpriteBatch.Draw(Stack.BlankTexture, head, null, bolt.Color, angle, new Vector2(1, 0.5f),
            new Vector2(streak, 3), SpriteEffects.None, 0);
        DrawGlow(head, 22, bolt.Color * 0.8f);
    }

    /// <summary>
    /// The black inside of the ship, and Sara on the ramp
    /// </summary>
    private void DrawShip(Matrix transform, double t, double w)
    {
        SpriteBatch.Begin(samplerState: SamplerState.PointClamp, transformMatrix: transform);
        SpriteBatch.Draw(_bay, Vector2.Zero, Color.White);

        // Sara: idle and looking out until the press, then she turns and walks back into the dark
        var feet = SaraFeet;
        var effects = SpriteEffects.None;
        Rectangle frame;
        if (w < TitleTimeline.TurnAround)
        {
            frame = SaraPoses.Idle(t);
        }
        else
        {
            effects = SpriteEffects.FlipHorizontally;
            float walked = (float)Math.Max(0, w - TitleTimeline.WalkAwayStart) * WalkAwaySpeed;
            feet.X -= walked;
            frame = w < TitleTimeline.WalkAwayStart
                ? SaraPoses.Frame(0, SaraPoses.RowRunBegin)
                : SaraPoses.Walk(walked, WalkUnitsPerFrame);
        }

        // A red rim of light from the burning planet, which she loses as she walks into the ship
        float rim = Math.Clamp((feet.X - 480) / 180, 0, 1);
        if (rim > 0)
            SpriteBatch.Draw(_sara, feet + new Vector2(4, -2), frame, RimLight * rim, 0, SaraPoses.Origin,
                SaraScale, effects, 0);
        SpriteBatch.Draw(_sara, feet, frame, Silhouette, 0, SaraPoses.Origin, SaraScale, effects, 0);
        SpriteBatch.End();
    }

    /// <summary>
    /// The logo, and the "press any button" prompt beneath it
    /// </summary>
    private void DrawTitleText(double t, double w)
    {
        float leaving = w >= 0 ? 1 - TitleSequence.Ramp(w, 0, TitleTimeline.TextGone) : 1;
        float logo = TitleSequence.Smooth(TitleSequence.Ramp(t, TitleTimeline.LogoIn, TitleTimeline.LogoFullyIn)) * leaving;
        float prompt = TitleSequence.Ramp(t, TitleTimeline.PromptAt, TitleTimeline.PromptAt + 0.6) * leaving;
        if (logo <= 0 && prompt <= 0)
            return;

        SpriteBatch.Begin(transformMatrix: UiTransform);
        if (logo > 0)
        {
            float rise = (1 - logo) * 30;
            DrawCentered(_logo, new Vector2(UiSize.X / 2, UiSize.Y - 190 + rise), 0.85f, Color.White * logo);
        }
        if (prompt > 0)
        {
            float pulse = 0.55f + 0.45f * MathF.Sin((float)(t - TitleTimeline.PromptAt) * 3.2f);
            DrawSpaced(Theme.TextFont, "PRESS ANY BUTTON", new Vector2(UiSize.X / 2, UiSize.Y - 80), 0.8f, 8,
                Theme.TextColor * (prompt * pulse));
        }
        SpriteBatch.End();
    }

    /// <summary>
    /// "A game by Gheran" (the name is Ethnocentric, pre-rendered), over black while the drums play
    /// </summary>
    private void DrawCredits(double t)
    {
        float alpha = TitleSequence.Ramp(t, TitleTimeline.CreditsIn, TitleTimeline.CreditsFullyIn)
            * (1 - TitleSequence.Ramp(t, TitleTimeline.CreditsOut, TitleTimeline.CreditsGone));
        if (alpha <= 0)
            return;

        var center = UiSize / 2;
        float drift = (float)(t - TitleTimeline.CreditsIn) * -4;   // a slow upward drift
        SpriteBatch.Begin(transformMatrix: UiTransform);
        DrawSpaced(Theme.TextFont, "A GAME BY", center + new Vector2(0, -70 + drift), 0.7f, 10,
            new Color(170, 150, 155) * alpha);
        DrawCentered(_credit, center + new Vector2(0, 10 + drift), 0.8f, Color.White * alpha);
        SpriteBatch.Draw(Stack.BlankTexture, new Rectangle((int)center.X - 170, (int)(center.Y + 70 + drift), 340, 2),
            Color.Gold * (alpha * 0.8f));
        SpriteBatch.End();
    }

    private void DrawCentered(Texture2D texture, Vector2 center, float scale, Color color)
        => SpriteBatch.Draw(texture, center, null, color, 0, new Vector2(texture.Width / 2f, texture.Height / 2f),
            scale, SpriteEffects.None, 0);

    /// <summary>
    /// Draws text centred on a point, with extra space between the letters
    /// </summary>
    private void DrawSpaced(SpriteFont font, string text, Vector2 center, float scale, float spacing, Color color)
    {
        float width = -spacing;
        foreach (char c in text)
            width += font.MeasureString(c.ToString()).X * scale + spacing;
        var position = new Vector2(center.X - width / 2, center.Y - font.LineSpacing * scale / 2);
        foreach (char c in text)
        {
            var s = c.ToString();
            SpriteBatch.DrawString(font, s, position, color, 0, Vector2.Zero, scale, SpriteEffects.None, 0);
            position.X += font.MeasureString(s).X * scale + spacing;
        }
    }
}
