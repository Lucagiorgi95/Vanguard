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

    public struct GameSpeedChanged : IGameEvent
    {
        public float Speed;
        public bool Paused;
    }
}
