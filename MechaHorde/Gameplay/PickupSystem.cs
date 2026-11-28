using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Content;
using Microsoft.Xna.Framework.Graphics;

namespace MechaHorde.Gameplay;

/// <summary>
/// The Scraplight pickups: drops them from robots as they're shot and destroyed, moves them,
/// adds them to the player's <see cref="Scraplight"/> when collected, and draws them as 3D models.
/// </summary>
/// <remarks>
/// <para>
/// The models (in <c>MechaHorde.Content/Assets/Models/</c>) are each centred on their origin
/// with their largest side 2 units long, so a model is drawn <see cref="Pickup.Size"/> level
/// pixels across by scaling it by half that.
/// </para>
/// <para>
/// The level is 2D, drawn in level pixels with Y pointing down. The models are drawn with an
/// orthographic projection that maps level pixels to the same place on screen as the
/// SpriteBatch's level transform, so they sit in the level exactly like the sprites do.
/// </para>
/// <para>
/// The glow is drawn as sprites, not 3D: before the models, a soft round halo texture is drawn
/// behind each pickup with additive blending (so it brightens what's behind it, like light).
/// Layering a few halos of different sizes and strengths gives a blurry bloom.
/// </para>
/// </remarks>
public class PickupSystem
{
    /// <summary>Chance that a bullet hit knocks a piece of scrap off a robot</summary>
    private const float ScrapOnHitChance = 0.2f;

    // The lights: a warm key light from the upper left (the red dusk) and a cool rim light from
    // behind on the right, so the metal catches highlights on both sides. The models are lit in
    // screen space, where Y points down, so a light shining downwards has a positive Y.
    private static readonly Vector3 KeyLightDirection = Vector3.Normalize(new Vector3(0.6f, 0.5f, -0.6f));
    private static readonly Vector3 KeyLightColor = new(1.0f, 0.75f, 0.65f);
    private static readonly Vector3 RimLightDirection = Vector3.Normalize(new Vector3(-0.7f, 0.2f, 0.7f));
    private static readonly Vector3 RimLightColor = new(0.35f, 0.45f, 0.8f);
    private static readonly Vector3 AmbientColor = new(0.25f, 0.16f, 0.18f);

    /// <summary>The color of the untextured metal scrap (the gear and propeller)</summary>
    private static readonly Vector3 MetalColor = new(0.72f, 0.7f, 0.68f);

    /// <summary>
    /// The scrap parts: each has a model (in Models/) and, if it's textured, a texture of the
    /// same name (in Textures/Pickups/). Untextured parts are drawn as bare metal. A dropped
    /// piece of scrap is one of these at random; they're all worth 1.
    /// </summary>
    private static readonly (string Name, bool Textured)[] ScrapStyles =
    {
        ("scrap_gear", false),
        ("scrap_propeller", false),
        ("scrap_battery", true),
        ("scrap_energy_cell", true),
        ("scrap_stabilizer", true),
        ("scrap_plug", true),
        ("scrap_ram", true),
        ("scrap_board_a", true),
        ("scrap_board_b", true),
        ("scrap_board_c", true),
        ("scrap_board_d", true),
        ("scrap_connector", true),
        ("scrap_riser", true),
        ("scrap_header", true),
        ("scrap_transistor", true),
        ("scrap_fuse", true),
        ("scrap_chip", true),
        ("scrap_chip_long", true),
        ("scrap_pcie_card", true),
    };

    /// <summary>
    /// The sparks' looks: each is a glowing box from the Block Pack, with its model (in
    /// Models/), its texture (in Textures/Pickups/, the same name), and the color it glows.
    /// A dropped spark is one of these at random.
    /// </summary>
    private static readonly (string Name, Vector3 Glow)[] SparkStyles =
    {
        ("spark_block", new Vector3(0.2f, 1f, 0.3f)),   // green
        ("spark_hip", new Vector3(1f, 0.25f, 1f)),      // magenta
        ("spark_kick", new Vector3(1f, 0.55f, 0.1f)),   // orange
        ("spark_bomb", new Vector3(1f, 0.15f, 0.1f)),   // red
        ("spark_nuke", new Vector3(1f, 0.2f, 0.15f)),   // red
        ("spark_orb", new Vector3(0.6f, 0.3f, 1f)),     // purple
    };

    private readonly List<Pickup> _pickups = new();
    private readonly GraphicsDevice _graphics;

    private Model[] _scrap;
    private Texture2D[] _scrapTextures;
    private Model[] _sparks;
    private Texture2D[] _sparkTextures;
    private Texture2D _halo;

    /// <param name="graphics">The graphics device (for drawing the models)</param>
    /// <param name="wallet">Where collected Scraplight goes</param>
    public PickupSystem(GraphicsDevice graphics, Scraplight wallet)
    {
        _graphics = graphics;
        Wallet = wallet;
    }

    /// <summary>The player's Scraplight</summary>
    public Scraplight Wallet { get; }

    /// <summary>The pickups in the level</summary>
    public IReadOnlyList<Pickup> Pickups => _pickups;

    public void LoadContent(ContentManager content)
    {
        _scrap = new Model[ScrapStyles.Length];
        _scrapTextures = new Texture2D[ScrapStyles.Length];
        for (int i = 0; i < ScrapStyles.Length; i++)
        {
            _scrap[i] = content.Load<Model>("Models/" + ScrapStyles[i].Name);
            if (ScrapStyles[i].Textured)
                _scrapTextures[i] = content.Load<Texture2D>("Textures/Pickups/" + ScrapStyles[i].Name);
            SetUpLighting(_scrap[i], _scrapTextures[i], isSpark: false);
        }

        _sparks = new Model[SparkStyles.Length];
        _sparkTextures = new Texture2D[SparkStyles.Length];
        for (int i = 0; i < SparkStyles.Length; i++)
        {
            _sparks[i] = content.Load<Model>("Models/" + SparkStyles[i].Name);
            _sparkTextures[i] = content.Load<Texture2D>("Textures/Pickups/" + SparkStyles[i].Name);
            SetUpLighting(_sparks[i], _sparkTextures[i], isSpark: true);
        }

        _halo = CreateHalo(_graphics);
    }

    public void Unload() => _halo?.Dispose();

    /// <summary>
    /// A robot was shot: sometimes a piece of scrap flies off it
    /// </summary>
    public void OnEnemyDamaged(Enemy enemy)
    {
        if (enemy.IsAlive && RandomHelper.NextFloat() < ScrapOnHitChance)
            Drop(PickupKind.Scrap, enemy, 1, RandomHelper.Next(ScrapStyles.Length));
    }

    /// <summary>
    /// A robot was destroyed: it bursts into a pile of scrap (one part per point), and
    /// sometimes drops a spark. Sparks only ever come from destroyed robots.
    /// </summary>
    public void OnEnemyDestroyed(Enemy enemy)
    {
        // How many parts the pile has (min and max, inclusive), and the chance of a spark
        (int min, int max, float sparkChance) = enemy.EnemyType switch
        {
            Enemy.Type.drone => (1, 2, 0.04f),
            Enemy.Type.ranged => (2, 3, 0.10f),
            Enemy.Type.medium => (3, 4, 0.08f),
            Enemy.Type.heavy => (5, 7, 0.5f),
            _ => (1, 2, 0.05f)
        };
        int scrap = RandomHelper.Next(min, max + 1);

        for (int i = 0; i < scrap; i++)
            Drop(PickupKind.Scrap, enemy, scrap, RandomHelper.Next(ScrapStyles.Length));
        if (RandomHelper.NextFloat() < sparkChance)
            Drop(PickupKind.Spark, enemy, 1, RandomHelper.Next(SparkStyles.Length));
    }

    /// <summary>
    /// Moves the pickups, and collects those that reach the player
    /// </summary>
    public void Update(GameTime gameTime, Player player)
    {
        float dt = (float)gameTime.ElapsedGameTime.TotalSeconds;
        for (int i = _pickups.Count - 1; i >= 0; i--)
        {
            var pickup = _pickups[i];
            if (pickup.Update(dt, player.Center))
                Wallet.Collect(pickup.Kind);
            if (pickup.IsCollected || pickup.IsExpired)
                _pickups.RemoveAt(i);
        }
    }

    /// <summary>
    /// Removes every pickup (e.g. when a new game starts)
    /// </summary>
    public void Clear() => _pickups.Clear();

    /// <summary>
    /// Draws the soft round halos behind the pickups (call inside an additive SpriteBatch with
    /// the level's transform, before the models).
    /// </summary>
    /// <remarks>
    /// Scrap gets a white "pick me up" glow: a wide faint haze with a brighter blur around the
    /// part, shimmering slowly. Sparks get an arc-reactor glow in their own color: a wide haze,
    /// a strong colored bloom, and a near-white hot core, all beating like a heart.
    /// </remarks>
    public void DrawGlow(SpriteBatch spriteBatch)
    {
        foreach (var pickup in _pickups)
        {
            if (!pickup.IsVisible)
                continue;
            var center = pickup.Position + new Vector2(0, pickup.Bob);

            if (pickup.Kind == PickupKind.Spark)
            {
                var color = SparkStyles[pickup.Style].Glow;
                float beat = Heartbeat(pickup.Age);
                Halo(spriteBatch, center, pickup.Size * 10f, color, 0.3f + 0.15f * beat);
                Halo(spriteBatch, center, pickup.Size * 4.5f, color, 0.85f + 0.15f * beat);
                Halo(spriteBatch, center, pickup.Size * 2.2f, Vector3.Lerp(color, Vector3.One, 0.7f), 0.8f + 0.2f * beat);
            }
            else
            {
                float shimmer = Shimmer(pickup);
                Halo(spriteBatch, center, pickup.Size * 5.5f, Vector3.One, 0.18f + 0.06f * shimmer);
                Halo(spriteBatch, center, pickup.Size * 2.6f, Vector3.One, 0.38f + 0.12f * shimmer);
            }
        }
    }

    /// <summary>
    /// Draws the pickups' 3D models (call between SpriteBatches, not inside one)
    /// </summary>
    /// <param name="levelScale">How many screen pixels a level pixel covers</param>
    /// <param name="levelOffset">Where level (0, 0) is on screen</param>
    public void DrawModels(float levelScale, Vector2 levelOffset)
    {
        if (_pickups.Count == 0)
            return;

        // Level pixels to screen pixels, as the SpriteBatch's level transform does. Z is scaled
        // too (unlike the SpriteBatch's), so the models keep their depth for lighting and the depth test.
        Matrix levelToScreen = Matrix.CreateScale(levelScale) * Matrix.CreateTranslation(levelOffset.X, levelOffset.Y, 0f);

        var viewport = _graphics.Viewport;

        // Screen pixels to clip space, with Y pointing down like the SpriteBatch. The depth range
        // only has to hold the models, which are at most a few level pixels deep.
        float depth = 64f * levelScale;
        var projection = Matrix.CreateOrthographicOffCenter(0, viewport.Width, viewport.Height, 0, -depth, depth);

        // SpriteBatch leaves its own states set; the models need depth testing. The flips between
        // the model's space and the screen's make the triangles' winding hard to reason about;
        // the models are closed, so drawing both sides with depth testing looks the same.
        _graphics.Clear(ClearOptions.DepthBuffer, Color.Transparent, 1f, 0);
        _graphics.BlendState = BlendState.Opaque;
        _graphics.DepthStencilState = DepthStencilState.Default;
        _graphics.RasterizerState = RasterizerState.CullNone;
        _graphics.SamplerStates[0] = SamplerState.LinearWrap;

        foreach (var pickup in _pickups)
        {
            if (!pickup.IsVisible)
                continue;

            Model model;
            Vector3 emissive;
            if (pickup.Kind == PickupKind.Spark)
            {
                model = _sparks[pickup.Style];
                // Arc reactor: lit from inside, so it glows brightly whatever light falls on it
                emissive = SparkStyles[pickup.Style].Glow * (0.7f + 0.3f * Heartbeat(pickup.Age));
            }
            else
            {
                model = _scrap[pickup.Style];
                // Polished scrap: a little light of its own, with a slow shimmer
                emissive = new Vector3(0.16f + 0.1f * Shimmer(pickup));
            }

            foreach (var mesh in model.Meshes)
                foreach (var effect in mesh.Effects)
                    if (effect is BasicEffect basic)
                        basic.EmissiveColor = emissive;

            model.Draw(World(pickup, levelToScreen), Matrix.Identity, projection);
        }

        // Put back what SpriteBatch expects to find (it sets these itself on Begin, but other
        // drawing this frame might not)
        _graphics.DepthStencilState = DepthStencilState.None;
        _graphics.RasterizerState = RasterizerState.CullCounterClockwise;
        _graphics.BlendState = BlendState.AlphaBlend;
        _graphics.SamplerStates[0] = SamplerState.LinearClamp;
    }

    /// <summary>
    /// Where a pickup's model is drawn on screen
    /// </summary>
    private static Matrix World(Pickup pickup, Matrix levelToScreen)
    {
        // The model is 2 units across, so half its size scales it to Size level pixels.
        // Y is flipped: the level's Y points down, the model's up.
        float half = pickup.Size / 2f;
        return pickup.Rotation
            * Matrix.CreateScale(half, -half, half)
            * Matrix.CreateTranslation(pickup.Position.X, pickup.Position.Y + pickup.Bob, 0f)
            * levelToScreen;
    }

    /// <summary>
    /// Draws one halo: the soft round glow texture, centred, tinted, <paramref name="size"/> level pixels across
    /// </summary>
    private void Halo(SpriteBatch spriteBatch, Vector2 center, float size, Vector3 color, float strength) =>
        spriteBatch.Draw(_halo, center, null, new Color(color) * strength, 0f,
            new Vector2(_halo.Width / 2f, _halo.Height / 2f), size / _halo.Width, SpriteEffects.None, 0f);

    /// <summary>
    /// A heartbeat: two quick pulses, then a rest (0 to 1), for the sparks
    /// </summary>
    private static float Heartbeat(float time)
    {
        float t = time * 1.2f % 1f;
        float beat = MathF.Exp(-MathF.Pow((t - 0.1f) / 0.05f, 2f)) + 0.6f * MathF.Exp(-MathF.Pow((t - 0.3f) / 0.05f, 2f));
        return MathF.Min(1f, beat);
    }

    /// <summary>
    /// A slow shimmer (0 to 1) for scrap, out of step from piece to piece
    /// </summary>
    private static float Shimmer(Pickup pickup) => 0.5f + 0.5f * MathF.Sin(pickup.Age * 4f + pickup.Position.X);

    /// <summary>
    /// Lights every part of a model. Textured models show their texture; untextured scrap is bare metal.
    /// </summary>
    private static void SetUpLighting(Model model, Texture2D texture, bool isSpark)
    {
        foreach (var mesh in model.Meshes)
            foreach (var effect in mesh.Effects)
                if (effect is BasicEffect basic)
                    SetUpLighting(basic, texture, isSpark);
    }

    private static void SetUpLighting(BasicEffect effect, Texture2D texture, bool isSpark)
    {
        effect.LightingEnabled = true;
        effect.PreferPerPixelLighting = true;
        effect.AmbientLightColor = isSpark ? AmbientColor * 2.5f : AmbientColor * 1.5f;

        effect.DirectionalLight0.Enabled = true;
        effect.DirectionalLight0.Direction = KeyLightDirection;
        effect.DirectionalLight0.DiffuseColor = KeyLightColor;
        effect.DirectionalLight0.SpecularColor = KeyLightColor;

        effect.DirectionalLight1.Enabled = true;
        effect.DirectionalLight1.Direction = RimLightDirection;
        effect.DirectionalLight1.DiffuseColor = RimLightColor;
        effect.DirectionalLight1.SpecularColor = RimLightColor;

        effect.DirectionalLight2.Enabled = false;

        effect.TextureEnabled = texture != null;
        effect.Texture = texture;
        effect.DiffuseColor = texture != null ? Vector3.One : MetalColor;
        // Sharp, bright highlights, so the parts glint as they spin
        effect.SpecularColor = new Vector3(isSpark ? 0.5f : 0.9f);
        effect.SpecularPower = 24f;
        effect.EmissiveColor = Vector3.Zero;
    }

    /// <summary>
    /// Throws a pickup out of an enemy: upwards and to a side, more spread out the more are dropped
    /// </summary>
    private void Drop(PickupKind kind, Enemy enemy, int count, int style)
    {
        var bounds = enemy.Bounds;
        var from = new Vector2(bounds.X + bounds.Width / 2f, bounds.Y + bounds.Height / 2f);
        float spread = 25f + 8f * Math.Min(count, 5);
        var velocity = new Vector2(RandomHelper.NextFloat(-spread, spread), RandomHelper.NextFloat(-110f, -60f));
        _pickups.Add(new Pickup(kind, from, velocity, style));
    }

    /// <summary>
    /// A soft round halo: white, brightest in the middle and fading smoothly to nothing at the
    /// edge with a Gaussian (bell curve) falloff, like a blurred dot of light. It's tinted and
    /// sized when drawn.
    /// </summary>
    private static Texture2D CreateHalo(GraphicsDevice graphics)
    {
        const int size = 128;
        var data = new Color[size * size];
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float dx = (x + 0.5f) / size * 2f - 1f;
                float dy = (y + 0.5f) / size * 2f - 1f;
                float d2 = dx * dx + dy * dy;
                // Gaussian falloff, nudged down so it reaches exactly 0 at the edge (no visible rim)
                float edge = MathF.Exp(-4f);
                float a = MathF.Max(0f, (MathF.Exp(-4f * d2) - edge) / (1f - edge));
                // Premultiplied white (what SpriteBatch expects)
                data[y * size + x] = Color.White * a;
            }
        }
        var texture = new Texture2D(graphics, size, size);
        texture.SetData(data);
        return texture;
    }
}
