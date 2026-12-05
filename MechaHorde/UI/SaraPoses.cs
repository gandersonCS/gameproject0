using System;
using Microsoft.Xna.Framework;

namespace MechaHorde.UI;

/// <summary>
/// Sara's frames on the "Space Sara" main sheet (48x48 cells; she faces right)
/// </summary>
internal static class SaraPoses
{
    public const string Sheet = "Textures/Sprites/Sara/SaraMain";
    /// <summary>The same sheet with her helmet on (it lacks the run start/stop rows)</summary>
    public const string HelmetSheet = "Textures/Sprites/Sara/SaraHelmetMain";
    /// <summary>Just the helmet, cut from the helmet sheet's four idle frames (one per cell)</summary>
    public const string HelmetPiece = "Textures/Sprites/Sara/SaraHelmetPiece";
    public const int Cell = 48;
    /// <summary>Her feet, at the bottom middle of each cell</summary>
    public static readonly Vector2 Origin = new(24, 48);

    public const int RowIdle = 0, RowRunBegin = 3, RowRunLoop = 4, RowRunStop = 5, RowJumpBegin = 6, RowJumpLoop = 8;
    public const int RunFrames = 10, RunStopFrames = 3, IdleFrames = 4;
    public const float IdleFps = 4.2f, RunStopFps = 12.5f;

    public static Rectangle Frame(int column, int row) => new(column * Cell, row * Cell, Cell, Cell);

    /// <summary>The breathing idle, looping</summary>
    public static Rectangle Idle(double seconds) => Frame((int)(seconds * IdleFps) % IdleFrames, RowIdle);

    /// <summary>The run cycle, driven by distance so her feet don't slide</summary>
    public static Rectangle Walk(float distance, float unitsPerFrame)
        => Frame((int)(distance / unitsPerFrame) % RunFrames, RowRunLoop);

    /// <summary>Coming to a stop, then holding the last frame</summary>
    public static Rectangle Stop(double seconds)
        => Frame(Math.Min((int)(seconds * RunStopFps), RunStopFrames - 1), RowRunStop);
}
