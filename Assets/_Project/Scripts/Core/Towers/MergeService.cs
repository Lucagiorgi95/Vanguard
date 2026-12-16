using System;
using Game.Core.Events;
using Game.Core.Grid;

namespace Game.Core.Towers
{
    public struct TowersMerged : IGameEvent
    {
        /// <summary>The tower that stays and gains a level.</summary>
        public Tower Target;

        /// <summary>Cell of the tower that was absorbed (already removed).</summary>
        public GridCoord SourceCell;
    }

    /// <summary>
    /// Fusion: two towers of the same type and level become one tower of the next level,
    /// on the target's cell. The source tower is removed and its cell becomes free.
    /// </summary>
    public sealed class MergeService
    {
        private readonly BuildService _build;
        private readonly IEventBus _bus;

        public MergeService(BuildService build, IEventBus bus)
        {
            _build = build ?? throw new ArgumentNullException(nameof(build));
            _bus = bus ?? throw new ArgumentNullException(nameof(bus));
        }

        public static bool CanMerge(Tower source, Tower target)
        {
            return source != null
                   && target != null
                   && source != target
                   && source.Definition.Id == target.Definition.Id
                   && source.Level == target.Level
                   && target.Level < target.MaxLevel;
        }

        /// <summary>Returns true if a tower of the same type as <paramref name="tower"/> could merge with it.</summary>
        public bool HasPartner(Tower tower)
        {
            foreach (var other in _build.Towers)
            {
                if (CanMerge(other, tower))
                {
                    return true;
                }
            }

            return false;
        }

        public void Merge(Tower source, Tower target)
        {
            if (!CanMerge(source, target))
            {
                throw new InvalidOperationException("These towers cannot be merged.");
            }

            var sourceCell = source.Cell;
            _build.Remove(source);
            _build.SetLevel(target, target.Level + 1);
            _bus.Publish(new TowersMerged { Target = target, SourceCell = sourceCell });
        }
    }
}
