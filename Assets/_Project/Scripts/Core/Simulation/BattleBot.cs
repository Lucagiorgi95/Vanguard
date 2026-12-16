using System;
using System.Collections.Generic;
using Game.Core.Abilities;
using Game.Core.Battle;
using Game.Core.Cards;
using Game.Core.Combat;
using Game.Core.Data;
using Game.Core.Grid;
using Game.Core.Mathematics;
using Game.Core.Paths;
using Game.Core.Towers;

namespace Game.Core.Simulation
{
    /// <summary>
    /// A simple, deterministic player for balance simulations and unattended runs (-devAutoPlay).
    /// It plays like an average player: picks the most useful card of each offer (one anti-air tower early), places towers where they
    /// cover the most road, upgrades its best towers, merges equal towers and uses abilities when they pay off.
    /// It never rerolls and never calls waves early.
    /// </summary>
    public sealed class BattleBot
    {
        // Card preferences (higher = taken first).
        private const int MegaScore = 100;
        private const int AntiAirScore = 80;
        private const int NewTowerScore = 70;
        private const int TowerUpgradeScore = 55;
        private const int UsefulUpgradeScore = 45;
        private const int PathScore = 35;
        private const int ExtraTowerScore = 30;
        private const int UselessScore = 0;

        /// <summary>Distinct tower types the bot wants before it starts levelling them up.</summary>
        private const int WantedTowerTypes = 3;

        /// <summary>Towers of one type placed before further cards of that type upgrade instead.</summary>
        private const int TowersPerType = 2;

        // Abilities.
        private const int NovaMinEnemies = 6;
        private const int BoostMinEnemies = 6;
        private const int BoostMinTowers = 2;
        private const int AreaMinEnemies = 3;

        /// <summary>Offers and placements resolved in one call at most (a level-up can chain several offers).</summary>
        private const int MaxCardActionsPerCall = 8;

        private readonly BattleSession _session;

        public BattleBot(BattleSession session)
        {
            _session = session ?? throw new ArgumentNullException(nameof(session));
        }

        /// <summary>Call once per frame or step, before <see cref="BattleSession.Tick"/>.</summary>
        public void Act()
        {
            if (_session.IsOver)
            {
                return;
            }

            UseAbilities();
            var cards = _session.Cards;
            for (var i = 0; i < MaxCardActionsPerCall && (cards.HasOffer || cards.PlacingCard != null); i++)
            {
                if (cards.HasOffer)
                {
                    cards.Choose(BestOfferIndex());
                }

                if (cards.PlacingCard != null)
                {
                    PlaceCard(cards.PlacingCard);
                }
            }

            if (!cards.HasOffer && cards.PlacingCard == null && cards.Reserve.Count > 0)
            {
                cards.TakeFromReserve(0);
            }

            MergeTowers();
        }

        private int BestOfferIndex()
        {
            var offer = _session.Cards.CurrentOffer;
            var best = 0;
            var bestScore = int.MinValue;
            for (var i = 0; i < offer.Count; i++)
            {
                var score = Score(offer[i]);
                if (score > bestScore)
                {
                    best = i;
                    bestScore = score;
                }
            }

            return best;
        }

        private int Score(CardDefinition card)
        {
            switch (card.Type)
            {
                case CardType.Mega:
                    return MegaScore;
                case CardType.Structure:
                    if (HitsAir(_session.Data.Towers[card.Tower]) && !HasAntiAir())
                    {
                        return AntiAirScore;
                    }

                    var owned = CountTowers(card.Tower);
                    if (owned == 0)
                    {
                        return DistinctTowerTypes() < WantedTowerTypes ? NewTowerScore : ExtraTowerScore;
                    }

                    return owned < TowersPerType || UpgradeTarget(card) != null ? TowerUpgradeScore : ExtraTowerScore;
                case CardType.Upgrade:
                    foreach (var tower in _session.Build.Towers)
                    {
                        if (UpgradeService.Applies(card.Upgrade, tower.Definition))
                        {
                            return UsefulUpgradeScore;
                        }
                    }

                    return UselessScore;
                case CardType.Path:
                    return PathScore;
                default:
                    return UselessScore;
            }
        }

        private void PlaceCard(CardDefinition card)
        {
            var cards = _session.Cards;
            if (card.Type == CardType.Path)
            {
                var plan = BestPathPlan(card);
                if (plan == null || !cards.PlayPath(plan))
                {
                    cards.StashPlacingCard();
                }

                return;
            }

            if (card.Type == CardType.Structure && CountTowers(card.Tower) >= TowersPerType)
            {
                var target = UpgradeTarget(card);
                if (target != null && cards.Play(target.Cell) != CardPlayResult.Invalid)
                {
                    return;
                }
            }

            var cell = BestCell(_session.Data.Towers[card.Tower]);
            if (cell.HasValue)
            {
                cards.Play(cell.Value);
            }
            else if (!cards.StashPlacingCard())
            {
                // No free cell and no reserve: level up any tower the card accepts.
                foreach (var tower in _session.Build.Towers)
                {
                    if (cards.CheckPlay(tower.Cell) != CardPlayResult.Invalid)
                    {
                        cards.Play(tower.Cell);
                        return;
                    }
                }
            }
        }

        /// <summary>The highest-level tower of the card's type that can still go up.</summary>
        private Tower UpgradeTarget(CardDefinition card)
        {
            Tower best = null;
            foreach (var tower in _session.Build.Towers)
            {
                if (tower.Definition.Id == card.Tower && tower.Level < tower.MaxLevel && (best == null || tower.Level > best.Level))
                {
                    best = tower;
                }
            }

            return best;
        }

        /// <summary>The free cell whose range covers the most road (ties: the first, scanning from the base side).</summary>
        private GridCoord? BestCell(TowerDefinition tower)
        {
            var grid = _session.Grid;
            var range = tower.Levels[0].Range;
            var reach = (int)Math.Ceiling(range);
            GridCoord? best = null;
            var bestScore = 0;
            for (var y = 0; y < grid.Height; y++)
            {
                for (var x = 0; x < grid.Width; x++)
                {
                    var cell = new GridCoord(x, y);
                    if (_session.Build.CanPlace(cell) != PlacementResult.Ok)
                    {
                        continue;
                    }

                    var score = 0;
                    for (var dy = -reach; dy <= reach; dy++)
                    {
                        for (var dx = -reach; dx <= reach; dx++)
                        {
                            var other = new GridCoord(x + dx, y + dy);
                            if (dx * dx + dy * dy <= range * range && grid.InBounds(other) && grid.IsWalkable(other))
                            {
                                score++;
                            }
                        }
                    }

                    if (score > bestScore)
                    {
                        best = cell;
                        bestScore = score;
                    }
                }
            }

            return best;
        }

        private PathPlan BestPathPlan(CardDefinition card)
        {
            PathPlan best = null;
            foreach (var plan in _session.Paths.FindPlacements(card))
            {
                if (best == null || plan.LengthGain > best.LengthGain)
                {
                    best = plan;
                }
            }

            return best;
        }

        /// <summary>Merges any two equal towers (the source goes into the target, freeing a cell).</summary>
        private void MergeTowers()
        {
            var towers = _session.Build.Towers;
            for (var i = 0; i < towers.Count; i++)
            {
                for (var j = i + 1; j < towers.Count; j++)
                {
                    if (MergeService.CanMerge(towers[j], towers[i]))
                    {
                        _session.Merge.Merge(towers[j], towers[i]);
                        return;
                    }
                }
            }
        }

        private void UseAbilities()
        {
            var abilities = _session.Abilities;
            for (var slot = 0; slot < abilities.Slots.Count; slot++)
            {
                if (!abilities.CanUse(slot))
                {
                    continue;
                }

                var definition = abilities.Slots[slot].Definition;
                switch (definition.Kind)
                {
                    case AbilityKind.AreaDamage:
                        if (TryFindCluster(definition, out var point))
                        {
                            _session.UseAbility(slot, point);
                        }

                        break;
                    case AbilityKind.Nova:
                        if (_session.Enemies.AliveCount >= NovaMinEnemies || BossAlive())
                        {
                            _session.UseAbility(slot, default);
                        }

                        break;
                    case AbilityKind.TowerBoost:
                        if (_session.Enemies.AliveCount >= BoostMinEnemies && _session.Build.Towers.Count >= BoostMinTowers)
                        {
                            _session.UseAbility(slot, default);
                        }

                        break;
                    case AbilityKind.RepairBase:
                        if (_session.Base.Max - _session.Base.Current >= definition.Heal)
                        {
                            _session.UseAbility(slot, default);
                        }

                        break;
                }
            }
        }

        /// <summary>The enemy position with the most enemies within the ability radius (a boss counts as many).</summary>
        private bool TryFindCluster(AbilityDefinition ability, out Vec2 point)
        {
            point = default;
            var best = 0;
            var enemies = _session.Enemies.Active;
            foreach (var center in enemies)
            {
                if (!center.IsAlive || !TargetSelector.CanTarget(ability.Targets, center))
                {
                    continue;
                }

                var count = 0;
                foreach (var other in enemies)
                {
                    if (other.IsAlive && TargetSelector.CanTarget(ability.Targets, other) && TargetSelector.IsInRange(center.Position, ability.Radius, other))
                    {
                        count += other.IsBoss ? AreaMinEnemies : 1;
                    }
                }

                if (count > best)
                {
                    best = count;
                    point = center.Position;
                }
            }

            return best >= AreaMinEnemies;
        }

        private static bool HitsAir(TowerDefinition tower)
        {
            return tower.Targets != TargetLayer.Ground;
        }

        /// <summary>Whether any placed tower can hit flying enemies (an average player takes one early).</summary>
        private bool HasAntiAir()
        {
            foreach (var tower in _session.Build.Towers)
            {
                if (HitsAir(tower.Definition))
                {
                    return true;
                }
            }

            return false;
        }

        private bool BossAlive()
        {
            foreach (var enemy in _session.Enemies.Active)
            {
                if (enemy.IsAlive && enemy.IsBoss)
                {
                    return true;
                }
            }

            return false;
        }

        private int CountTowers(string towerId)
        {
            var count = 0;
            foreach (var tower in _session.Build.Towers)
            {
                if (tower.Definition.Id == towerId)
                {
                    count++;
                }
            }

            return count;
        }

        private int DistinctTowerTypes()
        {
            var types = new HashSet<string>();
            foreach (var tower in _session.Build.Towers)
            {
                types.Add(tower.Definition.Id);
            }

            return types.Count;
        }
    }
}
