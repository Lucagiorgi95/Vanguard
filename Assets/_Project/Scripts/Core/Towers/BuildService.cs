using System;
using System.Collections.Generic;
using Game.Core.Combat;
using Game.Core.Data;
using Game.Core.Events;
using Game.Core.Grid;
using Game.Core.Mathematics;

namespace Game.Core.Towers
{
    /// <summary>A tower on the map.</summary>
    public sealed class Tower
    {
        private readonly UpgradeService _upgrades;

        internal Tower(int id, TowerDefinition definition, int level, GridCoord cell, UpgradeService upgrades)
        {
            _upgrades = upgrades;
            Id = id;
            Definition = definition;
            Level = level;
            Cell = cell;
            Position = new Vec2(cell.X, cell.Y);
            Priority = definition.DefaultPriority;
        }

        public int Id { get; }

        public TowerDefinition Definition { get; }

        /// <summary>1 to config.towers.maxLevel.</summary>
        public int Level { get; internal set; }

        public GridCoord Cell { get; }

        /// <summary>Centre of the cell, in cells.</summary>
        public Vec2 Position { get; }

        /// <summary>Player-selectable target priority.</summary>
        public TargetPriority Priority { get; set; }

        /// <summary>Seconds before the next shot; ready when &lt;= 0.</summary>
        public float Cooldown { get; internal set; }

        /// <summary>Enemy aimed at by the last shot, or -1. Views turn the turret towards it.</summary>
        public int CurrentTargetId { get; internal set; } = -1;

        /// <summary>Data of the current level, as written in towers.json.</summary>
        public TowerLevelDefinition LevelData => Definition.Levels[Level - 1];

        /// <summary>Current stats, upgrades included.</summary>
        public TowerStats Stats => _upgrades.GetStats(Definition, Level);

        public int MaxLevel => Definition.Levels.Count;
    }

    public enum PlacementResult
    {
        Ok = 0,
        OutOfBounds = 1,

        /// <summary>Road, spawn, base or obstacle: towers only go on free ground.</summary>
        NotBuildable = 2,

        /// <summary>Another tower is already there.</summary>
        Occupied = 3,
    }

    public struct TowerPlaced : IGameEvent
    {
        public Tower Tower;
    }

    public struct TowerRemoved : IGameEvent
    {
        public Tower Tower;
    }

    public struct TowerLevelChanged : IGameEvent
    {
        public Tower Tower;
        public int OldLevel;
    }

    /// <summary>Places and removes towers. Towers only go on empty ground cells, one per cell.</summary>
    public sealed class BuildService
    {
        private readonly GridMap _grid;
        private readonly IEventBus _bus;
        private readonly GameData _data;
        private readonly UpgradeService _upgrades;
        private readonly List<Tower> _towers = new List<Tower>();
        private readonly Dictionary<GridCoord, Tower> _byCell = new Dictionary<GridCoord, Tower>();
        private int _nextId = 1;

        public BuildService(GridMap grid, IEventBus bus, GameData data, UpgradeService upgrades)
        {
            _upgrades = upgrades ?? throw new ArgumentNullException(nameof(upgrades));
            _grid = grid ?? throw new ArgumentNullException(nameof(grid));
            _bus = bus ?? throw new ArgumentNullException(nameof(bus));
            _data = data ?? throw new ArgumentNullException(nameof(data));
        }

        public IReadOnlyList<Tower> Towers => _towers;

        public PlacementResult CanPlace(GridCoord cell)
        {
            if (!_grid.InBounds(cell))
            {
                return PlacementResult.OutOfBounds;
            }

            if (_grid.Get(cell) != CellType.Empty)
            {
                return PlacementResult.NotBuildable;
            }

            return _byCell.ContainsKey(cell) ? PlacementResult.Occupied : PlacementResult.Ok;
        }

        public Tower Place(string towerId, int level, GridCoord cell)
        {
            if (!_data.Towers.TryGetValue(towerId, out var definition))
            {
                throw new ArgumentException($"Unknown tower '{towerId}'.", nameof(towerId));
            }

            if (level < 1 || level > definition.Levels.Count)
            {
                throw new ArgumentOutOfRangeException(nameof(level), level, $"Tower '{towerId}' has levels 1..{definition.Levels.Count}.");
            }

            var check = CanPlace(cell);
            if (check != PlacementResult.Ok)
            {
                throw new InvalidOperationException($"Cannot place '{towerId}' at {cell}: {check}.");
            }

            var tower = new Tower(_nextId++, definition, level, cell, _upgrades);
            _towers.Add(tower);
            _byCell.Add(cell, tower);
            _bus.Publish(new TowerPlaced { Tower = tower });
            return tower;
        }

        public bool TryGetTowerAt(GridCoord cell, out Tower tower)
        {
            return _byCell.TryGetValue(cell, out tower);
        }

        /// <summary>Changes a tower's level (merge, Structure card on an existing tower).</summary>
        public void SetLevel(Tower tower, int level)
        {
            if (tower == null || !_towers.Contains(tower))
            {
                throw new ArgumentException("Tower is not on the map.", nameof(tower));
            }

            if (level < 1 || level > tower.MaxLevel)
            {
                throw new ArgumentOutOfRangeException(nameof(level), level, $"Tower '{tower.Definition.Id}' has levels 1..{tower.MaxLevel}.");
            }

            var old = tower.Level;
            if (old == level)
            {
                return;
            }

            tower.Level = level;
            _bus.Publish(new TowerLevelChanged { Tower = tower, OldLevel = old });
        }

        public void Remove(Tower tower)
        {
            if (tower == null || !_towers.Remove(tower))
            {
                return;
            }

            _byCell.Remove(tower.Cell);
            _bus.Publish(new TowerRemoved { Tower = tower });
        }
    }
}
