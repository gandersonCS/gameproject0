using System.Collections.Generic;
using CIS580.Flow;
using CIS580.Input;
using MechaHorde.Audio;
using MechaHorde.Campaign;
using MechaHorde.Input;
using MechaHorde.UI;

namespace MechaHorde.States;

/// <summary>
/// The lab, as the campaign's home base (one player) or the multiplayer lobby (players join
/// from the pods). Players walk between the stations or pods to the deploy console, which
/// launches the mission; the suit-up plays, then the mission loads.
/// </summary>
public sealed class LabState : AppState
{
    private readonly LabMode _mode;
    private readonly InputSource _campaignPlayer;
    private readonly Mission _mission;

    /// <summary>
    /// The campaign's lab, for the player who chose the campaign, with the mission they picked
    /// </summary>
    public static LabState Campaign(InputSource player, Mission mission) => new(LabMode.Campaign, player, mission);

    /// <summary>
    /// The multiplayer lab, which anyone can join from the pods
    /// </summary>
    public static LabState Multiplayer() => new(LabMode.Multiplayer, null, Missions.All[0]);

    private LabState(LabMode mode, InputSource campaignPlayer, Mission mission)
    {
        _mode = mode;
        _campaignPlayer = campaignPlayer;
        _mission = mission;
    }

    protected override void Enter()
    {
        var controls = Game.Services.GetService<GameControls>();
        IReadOnlyList<InputSource> players;
        if (_mode == LabMode.Campaign)
        {
            // Only the campaign player plays, and the menus listen only to them
            players = new[] { _campaignPlayer };
            ListenTo(players);
        }
        else
        {
            // Each gamepad and each half of the keyboard can join; the menus (mission select,
            // going back) listen to every device
            players = controls.LobbyCandidates();
            ListenTo(controls.AllDevices());
        }

        // The menu music carries on into the lab
        Game.Services.GetService<GameAudio>().PlayMenuMusic();
        Show(new LabLayer(_mode, players, _mission, onDeploy: Deploy,
            onBackToMenu: () => Flow.Change(new MainMenuState(showTitle: false))));
    }

    /// <summary>
    /// Deploys to a mission once the suit-up has played (for now every mission is the city: the
    /// game as it already plays). When the mission is over, the players come back to the lab.
    /// </summary>
    private void Deploy(Mission mission, IReadOnlyList<InputSource> players)
    {
        var mode = _mode;
        var campaignPlayer = _campaignPlayer;
        AppState BackToLab() => mode == LabMode.Campaign ? Campaign(campaignPlayer, mission) : Multiplayer();
        Flow.Change(new LoadingState(new InGameState(players, mission, BackToLab)));
    }
}
