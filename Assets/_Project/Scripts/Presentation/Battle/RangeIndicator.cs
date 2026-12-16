using Game.Presentation.Art;
using UnityEngine;

namespace Game.Presentation.Battle
{
    /// <summary>A flat circle (LineRenderer) showing a tower's range while placing or selecting it.</summary>
    public sealed class RangeIndicator
    {
        private readonly LineRenderer _line;
        private readonly BattleVisuals _visuals;
        private float _radius = -1f;

        public RangeIndicator(BattleVisuals visuals, Transform parent)
        {
            _visuals = visuals;
            var go = new GameObject("RangeIndicator");
            go.transform.SetParent(parent, false);
            _line = go.AddComponent<LineRenderer>();
            _line.loop = true;
            _line.useWorldSpace = false;
            _line.sharedMaterial = visuals.rangeLine;
            _line.widthMultiplier = visuals.rangeLineWidth;
            _line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _line.receiveShadows = false;
            _line.positionCount = visuals.rangeLineSegments;
            go.SetActive(false);
        }

        public void Show(Vector3 center, float radiusInCells)
        {
            var radius = radiusInCells * WorldMapping.CellSize;
            if (!Mathf.Approximately(radius, _radius))
            {
                _radius = radius;
                var segments = _line.positionCount;
                for (var i = 0; i < segments; i++)
                {
                    var angle = i * Mathf.PI * 2f / segments;
                    _line.SetPosition(i, new Vector3(Mathf.Cos(angle) * radius, 0f, Mathf.Sin(angle) * radius));
                }
            }

            _line.transform.position = center + Vector3.up * _visuals.rangeLineHeight;
            _line.gameObject.SetActive(true);
        }

        public void Hide()
        {
            _line.gameObject.SetActive(false);
        }
    }
}
