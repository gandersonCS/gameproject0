using CIS580.Flow;
using CIS580.Input;
using MechaHorde.Audio;
using MechaHorde.Campaign;
using MechaHorde.UI;

namespace MechaHorde.States;

/// <summary>
/// The lab: the campaign's home base, entered after picking a mission. Sara walks between the
/// upgrade stations (and, later, buys permanent upgrades there), then launches the mission from
/// the deploy console, suiting up on the way out.
/// </summary>
/// <remarks>
/// Only the player who chose the campaign plays here, and the menus listen only to them.
/// </remarks>
public sealed class LabState : AppState
{
    private readonly InputSource _player;
    private readonly Mission _mission;

    /// <param name="player">The player who chose the campaign, with all their devices</param>
    /// <param name="mission">The mission they picked</param>
    public LabState(InputSource player, Mission mission)
    {
        _player = player;
        _mission = mission;
    }

    protected override void Enter()
    {
        ListenTo(new[] { _player });
        // The menu music carries on into the lab
        Game.Services.GetService<GameAudio>().PlayMenuMusic();
        Show(new LabLayer(_player, _mission, onDeploy: Deploy,
            onBackToMenu: () => Flow.Change(new MainMenuState(showTitle: false))));
    }

    /// <summary>
    /// Deploys to a mission. For now there's just the first, the city: the game as it already plays.
    /// </summary>
    private void Deploy(Mission mission)
    {
        if (mission.Number == 1)
            Flow.Change(new LoadingState(new InGameState(new[] { _player })));
    }
}
