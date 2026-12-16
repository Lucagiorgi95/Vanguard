using Game.Core.Events;
using Game.Core.Towers;

namespace Game.Presentation.Battle
{
    /// <summary>The player clicked a tower: UI shows its details.</summary>
    public struct TowerSelected : IGameEvent
    {
        public Tower Tower;
    }

    public struct TowerSelectionCleared : IGameEvent
    {
    }

    /// <summary>Placement mode started or ended (the HUD swaps its hint line).</summary>
    public struct PlacementModeChanged : IGameEvent
    {
        public bool Active;
    }

    public struct GameSpeedChanged : IGameEvent
    {
        public float Speed;
        public bool Paused;
    }
}
