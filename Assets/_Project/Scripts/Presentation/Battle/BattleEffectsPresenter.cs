using System;
using System.Collections.Generic;
using Game.Core.Abilities;
using Game.Core.Battle;
using Game.Core.Combat;
using Game.Core.Data;
using Game.Core.Events;
using Game.Core.Towers;
using Game.Presentation.Art;
using TMPro;
using UnityEngine;
using UnityEngine.Pool;

namespace Game.Presentation.Battle
{
    /// <summary>
    /// Game-feel effects driven by combat events: floating damage numbers (pooled 3D TextMeshPro),
    /// impact and death particles (pooled ParticleSystems). Poison/burn ticks are summed per enemy
    /// and shown periodically instead of one number per frame. Abilities get bursts on what they hit
    /// (area: a large one at the chosen point), boosted towers an arrow, the base its healed HP.
    /// </summary>
    public sealed class BattleEffectsPresenter : IDisposable
    {
        private const int NumberPoolCapacity = 32;
        private const int NumberPoolMax = 256;
        private const int VfxPoolCapacity = 16;
        private const int VfxPoolMax = 128;

        private readonly BattleVisuals _visuals;
        private readonly Camera _camera;
        private readonly Transform _root;
        private readonly ObjectPool<TextMeshPro> _numberPool;
        private readonly ObjectPool<ParticleSystem> _impactPool;
        private readonly ObjectPool<ParticleSystem> _deathPool;
        private readonly List<FloatingNumber> _numbers = new List<FloatingNumber>();
        private readonly List<(ParticleSystem System, ObjectPool<ParticleSystem> Pool)> _playing =
            new List<(ParticleSystem, ObjectPool<ParticleSystem>)>();
        private readonly Dictionary<int, DotAccumulator> _dot = new Dictionary<int, DotAccumulator>();
        private readonly List<int> _dotFlushed = new List<int>();
        private readonly IDisposable[] _subscriptions;
        private readonly Vector3 _basePosition;
        private readonly ObjectPool<LineRenderer> _chainPool;
        private readonly List<(LineRenderer Line, float Age)> _chains = new List<(LineRenderer, float)>();

        public BattleEffectsPresenter(IEventBus bus, BattleVisuals visuals, Camera viewCamera, Transform root, Vector3 basePosition)
        {
            _basePosition = basePosition;
            _visuals = visuals;
            _camera = viewCamera;
            _root = root;
            _numberPool = new ObjectPool<TextMeshPro>(
                CreateNumber,
                number => number.gameObject.SetActive(true),
                number => number.gameObject.SetActive(false),
                number =>
                {
                    if (number != null)
                    {
                        UnityEngine.Object.Destroy(number.gameObject);
                    }
                },
                Application.isEditor,
                NumberPoolCapacity,
                NumberPoolMax);
            _impactPool = CreateVfxPool(visuals.impactVfx);
            _deathPool = CreateVfxPool(visuals.deathVfx);
            _chainPool = new ObjectPool<LineRenderer>(
                CreateChainLine,
                line => line.gameObject.SetActive(true),
                line => line.gameObject.SetActive(false),
                line =>
                {
                    if (line != null)
                    {
                        UnityEngine.Object.Destroy(line.gameObject);
                    }
                },
                Application.isEditor,
                VfxPoolCapacity,
                VfxPoolMax);
            _subscriptions = new[]
            {
                bus.Subscribe<EnemyDamaged>(OnEnemyDamaged),
                bus.Subscribe<EnemyKilled>(OnEnemyKilled),
                bus.Subscribe<EnemyRemoved>(e => _dot.Remove(e.EnemyId)),
                bus.Subscribe<ProjectileImpact>(OnProjectileImpact),
                bus.Subscribe<TowerLevelChanged>(OnTowerLevelChanged),
                bus.Subscribe<AbilityUsed>(OnAbilityUsed),
                bus.Subscribe<ChainLightning>(OnChainLightning),
                bus.Subscribe<EnemyHealed>(e => ShowText("+" + Mathf.RoundToInt(e.Amount), WorldMapping.ToWorld(e.Position) + Vector3.up * _visuals.damageNumberSpawnHeight, _visuals.healNumberColor, 1f)),
            };
        }

        /// <summary>Animates numbers and recycles finished particles. Uses unscaled time: effects stay readable at x3.</summary>
        public void Tick(float deltaTime, bool simulationRunning)
        {
            if (simulationRunning)
            {
                FlushDamageOverTime(deltaTime);
            }

            var cameraRotation = _camera != null ? _camera.transform.rotation : Quaternion.identity;
            for (var i = _numbers.Count - 1; i >= 0; i--)
            {
                var number = _numbers[i];
                number.Age += deltaTime;
                var t = number.Age / _visuals.damageNumberLifetime;
                if (t >= 1f)
                {
                    _numberPool.Release(number.Text);
                    _numbers.RemoveAt(i);
                    continue;
                }

                var transform = number.Text.transform;
                transform.position = number.Origin + Vector3.up * (_visuals.damageNumberRise * EaseOut(t));
                transform.rotation = cameraRotation;
                var color = number.Color;
                color.a = 1f - t * t;
                number.Text.color = color;
            }

            for (var i = _chains.Count - 1; i >= 0; i--)
            {
                var (line, age) = _chains[i];
                age += deltaTime;
                if (age >= _visuals.chainLifetime)
                {
                    _chainPool.Release(line);
                    _chains.RemoveAt(i);
                }
                else
                {
                    _chains[i] = (line, age);
                }
            }

            for (var i = _playing.Count - 1; i >= 0; i--)
            {
                var (system, pool) = _playing[i];
                if (!system.IsAlive(true))
                {
                    pool.Release(system);
                    _playing.RemoveAt(i);
                }
            }
        }

        public void Dispose()
        {
            foreach (var subscription in _subscriptions)
            {
                subscription.Dispose();
            }

            _numberPool.Clear();
            _impactPool?.Clear();
            _deathPool?.Clear();
            _chainPool.Clear();
        }

        private static float EaseOut(float t)
        {
            return 1f - (1f - t) * (1f - t);
        }

        private void OnEnemyDamaged(EnemyDamaged e)
        {
            if (e.IsDamageOverTime)
            {
                if (!_dot.TryGetValue(e.EnemyId, out var accumulator))
                {
                    accumulator = new DotAccumulator();
                    _dot.Add(e.EnemyId, accumulator);
                }

                accumulator.Amount += e.Amount;
                accumulator.Position = e.Position;
                return;
            }

            var color = e.IsCritical ? _visuals.criticalNumberColor : _visuals.damageNumberColor;
            var scale = e.IsCritical ? _visuals.criticalNumberScale : 1f;
            ShowNumber(e.Amount, WorldMapping.ToWorld(e.Position), color, scale, e.IsCritical);
        }

        private void OnEnemyKilled(EnemyKilled e)
        {
            Play(_deathPool, WorldMapping.ToWorld(e.Position), 1f);
        }

        private void OnProjectileImpact(ProjectileImpact e)
        {
            var scale = e.SplashRadius > 0f ? e.SplashRadius * 2f * WorldMapping.CellSize : _visuals.singleTargetImpactScale;
            var position = WorldMapping.ToWorld(e.Position);
            position.y = e.InAir ? _visuals.flyerHeight : _visuals.projectileHeight;
            Play(_impactPool, position, scale);
        }

        private void OnAbilityUsed(AbilityUsed e)
        {
            var ability = e.Card.Ability;
            switch (ability.Kind)
            {
                case AbilityKind.AreaDamage:
                    Play(_impactPool, WorldMapping.ToWorld(e.Target) + Vector3.up * _visuals.projectileHeight,
                        ability.Radius * _visuals.abilityAreaVfxScalePerCell);
                    PlayOnEach(e.Positions, _visuals.abilityHitVfxScale);
                    break;
                case AbilityKind.Nova:
                    PlayOnEach(e.Positions, _visuals.abilityHitVfxScale);
                    break;
                case AbilityKind.TowerBoost:
                    foreach (var position in e.Positions)
                    {
                        var world = WorldMapping.ToWorld(position);
                        Play(_impactPool, world + Vector3.up * _visuals.projectileHeight, _visuals.levelUpVfxScale);
                        ShowText(_visuals.boostText, world + Vector3.up * _visuals.abilityTextHeight, _visuals.boostTextColor, _visuals.abilityTextScale);
                    }

                    break;
                case AbilityKind.RepairBase:
                    Play(_impactPool, _basePosition + Vector3.up * _visuals.projectileHeight, _visuals.levelUpVfxScale);
                    ShowText("+" + e.Healed, _basePosition + Vector3.up * _visuals.abilityTextHeight, _visuals.healTextColor, _visuals.abilityTextScale);
                    break;
            }
        }

        private void OnChainLightning(ChainLightning e)
        {
            var line = _chainPool.Get();
            var height = e.InAir ? _visuals.flyerHeight : _visuals.projectileHeight;
            line.positionCount = e.Points.Count;
            for (var i = 0; i < e.Points.Count; i++)
            {
                line.SetPosition(i, WorldMapping.ToWorld(e.Points[i]) + Vector3.up * height);
            }

            _chains.Add((line, 0f));
        }

        private LineRenderer CreateChainLine()
        {
            var go = new GameObject("ChainLightning");
            go.transform.SetParent(_root, false);
            var line = go.AddComponent<LineRenderer>();
            line.useWorldSpace = true;
            line.sharedMaterial = _visuals.chainLine;
            line.widthMultiplier = _visuals.chainLineWidth;
            line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            line.receiveShadows = false;
            return line;
        }

        private void PlayOnEach(IReadOnlyList<Game.Core.Mathematics.Vec2> positions, float scale)
        {
            foreach (var position in positions)
            {
                Play(_impactPool, WorldMapping.ToWorld(position) + Vector3.up * _visuals.projectileHeight, scale);
            }
        }

        private void OnTowerLevelChanged(TowerLevelChanged e)
        {
            var position = WorldMapping.ToWorld(e.Tower.Cell);
            Play(_impactPool, position + Vector3.up * _visuals.projectileHeight, _visuals.levelUpVfxScale);
            ShowText("Lv " + e.Tower.Level, position + Vector3.up * _visuals.levelUpTextHeight, _visuals.levelUpTextColor, _visuals.levelUpTextScale);
        }

        private void FlushDamageOverTime(float deltaTime)
        {
            _dotFlushed.Clear();
            foreach (var pair in _dot)
            {
                var accumulator = pair.Value;
                accumulator.Timer += deltaTime;
                if (accumulator.Timer < _visuals.damageOverTimeNumberInterval)
                {
                    continue;
                }

                ShowNumber(accumulator.Amount, WorldMapping.ToWorld(accumulator.Position), _visuals.damageOverTimeColor, 1f, false);
                _dotFlushed.Add(pair.Key);
            }

            foreach (var id in _dotFlushed)
            {
                _dot.Remove(id);
            }
        }

        private void ShowNumber(float amount, Vector3 position, Color color, float scale, bool critical)
        {
            var shown = Mathf.Max(1, Mathf.RoundToInt(amount));
            ShowText(critical ? shown + "!" : shown.ToString(), position + Vector3.up * _visuals.damageNumberSpawnHeight, color, scale);
        }

        private void ShowText(string content, Vector3 origin, Color color, float scale)
        {
            var text = _numberPool.Get();
            text.text = content;
            text.fontSize = _visuals.damageNumberFontSize * scale;
            text.color = color;
            text.transform.position = origin;
            _numbers.Add(new FloatingNumber { Text = text, Origin = origin, Color = color });
        }

        private TextMeshPro CreateNumber()
        {
            var go = new GameObject("DamageNumber");
            go.transform.SetParent(_root, false);
            var text = go.AddComponent<TextMeshPro>();
            text.alignment = TextAlignmentOptions.Center;
            text.fontStyle = FontStyles.Bold;
            text.outlineWidth = 0.25f;
            text.outlineColor = Color.black;
            text.textWrappingMode = TextWrappingModes.NoWrap;
            text.rectTransform.sizeDelta = new Vector2(4f, 1f);
            return text;
        }

        private ObjectPool<ParticleSystem> CreateVfxPool(GameObject prefab)
        {
            if (prefab == null || prefab.GetComponent<ParticleSystem>() == null)
            {
                return null;
            }

            return new ObjectPool<ParticleSystem>(
                () => UnityEngine.Object.Instantiate(prefab, _root).GetComponent<ParticleSystem>(),
                system => system.gameObject.SetActive(true),
                system =>
                {
                    system.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                    system.gameObject.SetActive(false);
                },
                system =>
                {
                    if (system != null)
                    {
                        UnityEngine.Object.Destroy(system.gameObject);
                    }
                },
                Application.isEditor,
                VfxPoolCapacity,
                VfxPoolMax);
        }

        private void Play(ObjectPool<ParticleSystem> pool, Vector3 position, float scale)
        {
            if (pool == null)
            {
                return;
            }

            var system = pool.Get();
            system.transform.position = position;
            system.transform.localScale = Vector3.one * scale;
            system.Play(true);
            _playing.Add((system, pool));
        }

        private sealed class FloatingNumber
        {
            public TextMeshPro Text;
            public Vector3 Origin;
            public Color Color;
            public float Age;
        }

        private sealed class DotAccumulator
        {
            public float Amount;
            public Game.Core.Mathematics.Vec2 Position;
            public float Timer;
        }
    }
}
