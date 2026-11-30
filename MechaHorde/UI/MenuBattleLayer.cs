using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using CIS580.UI;

namespace MechaHorde.UI;

/// <summary>
/// The main menu's backdrop, in the style of Transformers: Fall of Cybertron's menu: Sara's home
/// planet fills the left of the screen, a huge slowly turning curve with the sun flaring off its
/// edge, against a dark red sky, while hordes of robots
/// swarm around it, firing down on it. The planet fires back, and fires and explosions break out
/// across its surface.
/// </summary>
/// <remarks>
/// <para>
/// The planet is two textures (see Tools/MenuArt/make_menu_planet.py): its surface, lit all
/// over, which turns, and its night side, which doesn't, so it looks like the planet spins
/// under the sun's light rather than the whole picture rotating.
/// </para>
/// <para>
/// Everything is laid out relative to the planet (in planet radii from its centre), and the
/// planet is sized to the screen's height, so it looks the same at any resolution. The battle
/// is simulated just for show.
/// </para>
/// </remarks>
public class MenuBattleLayer : Layer
{
    private static readonly Color SkyTop = new(10, 4, 14), SkyBottom = new(110, 18, 30);
    private static readonly Color RobotShade = new(24, 8, 12);
    private static readonly Color EnemyFire = new(255, 90, 50), DefenseFire = new(90, 205, 255);
    private static readonly Color FireGlow = new(255, 120, 40);

    /// <summary>The planet's centre (as a fraction of the screen) and radius (as a fraction of its height)</summary>
    private const float PlanetX = 0.10f, PlanetY = 0.75f, PlanetSize = 0.95f;
    /// <summary>The night side is turned so the planet's lit edge faces the sun, off to the right</summary>
    private const float ShadowTurn = MathHelper.Pi;
    /// <summary>Where on the planet's edge the sun flares (radians; 0 is straight right)</summary>
    private const float SunAngle = -0.2f;
    /// <summary>The planet texture is 2048 px; the planet's edge is at 0.98 of its half-width</summary>
    private const float PlanetArtRadius = 1024 * 0.98f;
    /// <summary>One turn every four minutes</summary>
    private const float SpinSpeed = MathHelper.TwoPi / 240f;
    /// <summary>The robots' orbits are squashed (seen from slightly above) and tilted</summary>
    private const float OrbitSquash = 0.34f, OrbitTilt = -0.22f;

    private readonly Random _random = new(2012);
    private Texture2D _surface, _shadow, _glow, _gunner, _securiBot;

    private struct Star { public Vector2 Position; public float Size, Brightness, Phase; }
    private sealed class Robot
    {
        public float Angle, Radius, AngularSpeed, DiveSpeed, Scale, Bob, FireTimer;
        public int Kind;
        public Vector2 Position;    // in planet radii from its centre
        public bool InFront;
    }
    private sealed class Bolt
    {
        public Vector2 From, To;   // in planet radii from its centre
        public float Age, Life, BlastSize;
        public Color Color;
        public Robot Target;       // for the planet's shots: the robot it destroys
    }
    private sealed class Blast { public Vector2 Position; public float Age, Life, Size; public Color Color; }
    private struct Fire { public float Angle, Distance, Size, Phase; }

    private readonly Star[] _stars = new Star[360];
    private readonly List<Robot> _robots = new();
    private readonly List<Bolt> _bolts = new();
    private readonly List<Blast> _blasts = new();
    private readonly Fire[] _fires = new Fire[18];
    private float _time, _spin, _defenseTimer, _bigBlastTimer;

    public MenuBattleLayer()
    {
        IsBackdrop = true;
        InputMode = InputMode.None;
        // Fades up from black as the menu music starts
        Transition.OnDuration = TimeSpan.FromSeconds(1.5);
    }

    protected override void Load()
    {
        var content = Game.Content;
        _surface = content.Load<Texture2D>("Textures/Menu/menu_planet");
        _shadow = content.Load<Texture2D>("Textures/Menu/menu_planet_shadow");
        _glow = content.Load<Texture2D>("Textures/Title/glow");
        _gunner = content.Load<Texture2D>("Textures/Sprites/Enemies/RobotGunner");
        _securiBot = content.Load<Texture2D>("Textures/Sprites/Enemies/SecuriBot");

        for (int i = 0; i < _stars.Length; i++)
        {
            _stars[i] = new Star
            {
                Position = new Vector2(Next(0, 1), Next(0, 1)),
                Size = _random.NextDouble() < 0.12 ? 3 : 2,
                Brightness = Next(0.2f, 1f),
                Phase = Next(0, MathHelper.TwoPi),
            };
        }
        for (int i = 0; i < _fires.Length; i++)
        {
            _fires[i] = new Fire
            {
                Angle = Next(0, MathHelper.TwoPi),
                Distance = MathF.Sqrt(Next(0, 1)) * 0.9f,
                Size = Next(0.05f, 0.14f),
                Phase = Next(0, 100),
            };
        }
        for (int i = 0; i < 70; i++)
            _robots.Add(SpawnRobot(Next(1.05f, 1.6f)));

        // Run the battle for a while first, so it's already raging when the menu fades up
        for (int i = 0; i < 300; i++)
            Simulate(1 / 30f);
    }

    public override void Update(GameTime gameTime)
    {
        Simulate(Math.Min(0.1f, (float)gameTime.ElapsedGameTime.TotalSeconds));
    }

    // ------------------------------------------------------------------ the battle

    private void Simulate(float dt)
    {
        _time += dt;
        _spin += SpinSpeed * dt;

        // Robots spiral in, firing down on the planet; those that reach it crash in and are
        // replaced by new arrivals from far out
        for (int i = 0; i < _robots.Count; i++)
        {
            var robot = _robots[i];
            robot.Angle += robot.AngularSpeed * dt;
            robot.Radius -= robot.DiveSpeed * dt;
            robot.Bob += dt;
            robot.Position = OrbitPosition(robot.Angle, robot.Radius) + new Vector2(0, MathF.Sin(robot.Bob * 2.3f) * 0.01f);
            robot.InFront = MathF.Sin(robot.Angle) > 0 || robot.Position.Length() > 1;

            if (robot.Radius < 0.97f)
            {
                if (robot.InFront)
                    AddBlast(robot.Position, Next(0.18f, 0.3f), FireGlow, 0.9f);
                _robots[i] = SpawnRobot(Next(1.45f, 1.7f));
                continue;
            }

            robot.FireTimer -= dt;
            if (robot.FireTimer <= 0)
            {
                robot.FireTimer = Next(0.6f, 2.4f);
                if (robot.InFront)
                {
                    var target = RandomOnFace(0.92f);
                    _bolts.Add(new Bolt
                    {
                        From = robot.Position, To = target, Life = Vector2.Distance(robot.Position, target) / 2.4f,
                        Color = EnemyFire, BlastSize = Next(0.07f, 0.16f),
                    });
                }
            }
        }

        // The planet shoots back, now and then knocking a robot out of the sky
        _defenseTimer -= dt;
        if (_defenseTimer <= 0)
        {
            _defenseTimer = Next(0.2f, 0.7f);
            var target = _robots[_random.Next(_robots.Count)];
            if (target.InFront)
            {
                var from = RandomOnFace(0.85f);
                _bolts.Add(new Bolt
                {
                    From = from, To = target.Position, Life = Vector2.Distance(from, target.Position) / 3.4f,
                    Color = DefenseFire, Target = target, BlastSize = Next(0.1f, 0.18f),
                });
            }
        }

        // Every few seconds, something big goes up on the surface
        _bigBlastTimer -= dt;
        if (_bigBlastTimer <= 0)
        {
            _bigBlastTimer = Next(1.4f, 3f);
            AddBlast(RandomOnFace(0.8f), Next(0.35f, 0.6f), FireGlow, 1.6f);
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
                    _robots[index] = SpawnRobot(Next(1.45f, 1.7f));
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

    /// <summary>
    /// Where a point on the robots' (squashed, tilted) orbits is, in planet radii from its centre
    /// </summary>
    private static Vector2 OrbitPosition(float angle, float radius)
    {
        var flat = new Vector2(MathF.Cos(angle) * radius, MathF.Sin(angle) * radius * OrbitSquash);
        float c = MathF.Cos(OrbitTilt), s = MathF.Sin(OrbitTilt);
        return new Vector2(flat.X * c - flat.Y * s, flat.X * s + flat.Y * c);
    }

    private Robot SpawnRobot(float radius) => new()
    {
        Angle = Next(0, MathHelper.TwoPi),
        Radius = radius,
        AngularSpeed = Next(0.1f, 0.3f) * (_random.Next(5) == 0 ? -1 : 1),
        DiveSpeed = Next(0.02f, 0.07f),
        Scale = Next(0.6f, 1.1f),
        Bob = Next(0, 10),
        FireTimer = Next(0, 2),
        Kind = _random.Next(3) == 0 ? 1 : 0,
    };

    private void AddBlast(Vector2 position, float size, Color color, float life)
        => _blasts.Add(new Blast { Position = position, Size = size, Color = color, Life = life });

    /// <summary>
    /// A random point on the planet's face, in planet radii from its centre
    /// </summary>
    private Vector2 RandomOnFace(float maxRadius)
    {
        float angle = Next(0, MathHelper.TwoPi);
        float r = MathF.Sqrt((float)_random.NextDouble()) * maxRadius;
        return new Vector2(MathF.Cos(angle) * r, MathF.Sin(angle) * r);
    }

    private float Next(float min, float max) => min + (float)_random.NextDouble() * (max - min);

    // ------------------------------------------------------------------ drawing

    /// <summary>The planet's centre on screen (in UI units), drifting very slowly</summary>
    private Vector2 Center => new(
        UiSize.X * PlanetX + MathF.Sin(_time * 0.05f) * 18,
        UiSize.Y * PlanetY + MathF.Sin(_time * 0.037f) * 10);

    /// <summary>The planet's radius on screen (in UI units), breathing in and out very slightly</summary>
    private float Radius => UiSize.Y * PlanetSize * (1 + 0.015f * MathF.Sin(_time * 0.03f));

    public override void Draw(GameTime gameTime)
    {
        float brightness = Transition.Alpha;
        var center = Center;
        float radius = Radius;
        float robotScale = radius / 560f;
        Vector2 ToScreen(Vector2 p) => center + p * radius;
        var blank = Stack.BlankTexture;

        SpriteBatch.Begin(transformMatrix: UiTransform);
        // The dusk sky: near black at the top, deep red at the bottom
        const int bands = 48;
        float band = UiSize.Y / bands;
        for (int i = 0; i < bands; i++)
        {
            float f = i / (bands - 1f);
            SpriteBatch.Draw(blank, new Rectangle(0, (int)(i * band), (int)UiSize.X + 1, (int)band + 2),
                Color.Lerp(SkyTop, SkyBottom, f * f) * brightness);
        }
        foreach (var star in _stars)
        {
            float twinkle = 0.65f + 0.35f * MathF.Sin(_time * 2.1f + star.Phase);
            SpriteBatch.Draw(blank, new Rectangle((int)(star.Position.X * UiSize.X), (int)(star.Position.Y * UiSize.Y),
                (int)star.Size, (int)star.Size), Color.White * (star.Brightness * twinkle * brightness));
        }
        // Robots on the far side of their orbits, behind the planet
        foreach (var robot in _robots)
            if (!robot.InFront)
                DrawRobot(robot, ToScreen(robot.Position), robotScale * 0.75f, 0.6f * brightness);
        SpriteBatch.End();

        // A red haze around the planet, as if its sky is burning
        SpriteBatch.Begin(blendState: BlendState.Additive, transformMatrix: UiTransform);
        DrawGlow(center, radius * 3.2f, new Color(130, 22, 26) * (0.4f * brightness));
        SpriteBatch.End();

        // The planet: its surface turns under its (unturning) night side
        SpriteBatch.Begin(transformMatrix: UiTransform);
        float planetScale = radius / PlanetArtRadius;
        var planetOrigin = new Vector2(_surface.Width / 2f, _surface.Height / 2f);
        var tint = new Color(brightness, brightness, brightness);
        SpriteBatch.Draw(_surface, center, null, tint, _spin, planetOrigin, planetScale, SpriteEffects.None, 0);
        SpriteBatch.Draw(_shadow, center, null, Color.White * brightness, ShadowTurn, planetOrigin, planetScale, SpriteEffects.None, 0);
        foreach (var robot in _robots)
            if (robot.InFront)
                DrawRobot(robot, ToScreen(robot.Position), robotScale, brightness);
        SpriteBatch.End();

        // Everything that glows: fires on the surface (turning with it), the robots' eyes,
        // bolts, and explosions
        SpriteBatch.Begin(blendState: BlendState.Additive, transformMatrix: UiTransform);
        // The sun, flaring off the planet's edge
        var sun = center + new Vector2(MathF.Cos(SunAngle), MathF.Sin(SunAngle)) * radius * 1.005f;
        float sunPulse = 1 + 0.04f * MathF.Sin(_time * 0.7f);
        DrawGlow(sun, 900 * sunPulse, new Color(255, 170, 110) * (0.35f * brightness));
        DrawGlow(sun, 260 * sunPulse, new Color(255, 235, 200) * (0.9f * brightness));
        SpriteBatch.Draw(_glow, sun, null, new Color(255, 220, 180) * (0.5f * brightness), 0,
            new Vector2(_glow.Width / 2f, _glow.Height / 2f), new Vector2(1400f / _glow.Width, 26f / _glow.Height),
            SpriteEffects.None, 0);
        foreach (var fire in _fires)
        {
            float flicker = 0.6f + 0.4f * MathF.Sin(_time * 9 + fire.Phase) * MathF.Sin(_time * 3.7f + fire.Phase * 2);
            float angle = fire.Angle + _spin;
            var at = ToScreen(new Vector2(MathF.Cos(angle), MathF.Sin(angle)) * fire.Distance);
            DrawGlow(at, fire.Size * radius * 0.6f * (0.8f + 0.3f * flicker), FireGlow * (0.55f * flicker * brightness));
        }
        foreach (var robot in _robots)
            if (robot.InFront)
                DrawGlow(ToScreen(robot.Position) + new Vector2(0, -4 * robot.Scale * robotScale),
                    14 * robot.Scale * robotScale, new Color(255, 40, 40) * (0.8f * brightness));
        foreach (var bolt in _bolts)
            DrawBolt(bolt, ToScreen(bolt.From), ToScreen(bolt.To), robotScale, brightness);
        foreach (var blast in _blasts)
        {
            float f = blast.Age / blast.Life;
            float size = blast.Size * radius * 0.5f * (0.4f + 0.9f * MathF.Sqrt(f));
            var at = ToScreen(blast.Position);
            DrawGlow(at, size, blast.Color * ((1 - f) * brightness));
            DrawGlow(at, size * 0.35f, Color.White * ((1 - f) * (1 - f) * brightness));
        }
        SpriteBatch.End();
    }

    private void DrawRobot(Robot robot, Vector2 position, float scale, float brightness)
    {
        bool movingLeft = MathF.Sin(robot.Angle) * robot.AngularSpeed > 0;
        var effects = movingLeft ? SpriteEffects.FlipHorizontally : SpriteEffects.None;
        var color = Color.Lerp(Color.Black, RobotShade, brightness) * Transition.Alpha;
        if (robot.Kind == 0)
        {
            // A flying gunner, alternating its two hover frames
            int frame = 3 + (int)(robot.Bob * 8) % 2;
            SpriteBatch.Draw(_gunner, position, new Rectangle(frame * 64, 0, 64, 64), color, 0, new Vector2(32, 32),
                0.55f * robot.Scale * scale, effects, 0);
        }
        else
        {
            var source = new Rectangle(((int)(robot.Bob * 6) % 5) * 13, 0, 13, 29);
            SpriteBatch.Draw(_securiBot, position, source, color, 0, new Vector2(6.5f, 14.5f),
                1.3f * robot.Scale * scale, effects, 0);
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
    private void DrawBolt(Bolt bolt, Vector2 from, Vector2 to, float scale, float brightness)
    {
        var direction = to - from;
        float length = direction.Length();
        if (length < 1)
            return;
        direction /= length;
        float f = bolt.Age / bolt.Life;
        var head = from + direction * (length * f);
        float streak = Math.Min(70 * scale, length * f);
        float angle = MathF.Atan2(direction.Y, direction.X);
        SpriteBatch.Draw(Stack.BlankTexture, head, null, bolt.Color * brightness, angle, new Vector2(1, 0.5f),
            new Vector2(streak, 3 * scale), SpriteEffects.None, 0);
        DrawGlow(head, 22 * scale, bolt.Color * (0.8f * brightness));
    }
}
