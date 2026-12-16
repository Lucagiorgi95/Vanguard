using Game.Presentation.Art;
using UnityEngine;

namespace Game.Presentation.Battle
{
    /// <summary>
    /// Added at runtime to every pooled enemy model: hit flash and a billboard health bar
    /// (hidden while the enemy is at full health).
    /// </summary>
    public sealed class EnemyView : MonoBehaviour
    {
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

        private Renderer[] _modelRenderers;
        private MaterialPropertyBlock _flashBlock;
        private Transform _barRoot;
        private Transform _barFill;
        private BattleVisuals _visuals;
        private Camera _camera;
        private float _flashRemaining;
        private bool _initialized;
        private Transform _shadow;

        /// <summary>Optional child kept on the ground under flying enemies (null if the model has none).</summary>
        public Transform Shadow => _shadow;

        public void Initialize(BattleVisuals visuals, Camera viewCamera)
        {
            _shadow = transform.Find(visuals.flyerShadowName);
            _camera = viewCamera;
            if (_initialized)
            {
                return;
            }

            _initialized = true;
            _visuals = visuals;
            _modelRenderers = GetComponentsInChildren<Renderer>(true);
            _flashBlock = new MaterialPropertyBlock();
            _flashBlock.SetColor(BaseColorId, visuals.hitFlashColor);
            BuildHealthBar(ModelTop());
        }

        /// <summary>Called when the view is taken from the pool.</summary>
        public void ResetState()
        {
            _flashRemaining = 0f;
            SetFlash(false);
            SetHealth(1f);
        }

        public void Flash()
        {
            _flashRemaining = _visuals.hitFlashDuration;
            SetFlash(true);
        }

        public void SetHealth(float fraction)
        {
            var visible = fraction < 1f && fraction > 0f;
            if (_barRoot.gameObject.activeSelf != visible)
            {
                _barRoot.gameObject.SetActive(visible);
            }

            if (!visible)
            {
                return;
            }

            // Fill anchored on the left edge of the bar.
            var width = _visuals.healthBarSize.x;
            _barFill.localScale = new Vector3(width * fraction, _visuals.healthBarSize.y, _visuals.healthBarSize.y);
            _barFill.localPosition = new Vector3(-width * (1f - fraction) * 0.5f, 0f, -0.001f);
        }

        private void LateUpdate()
        {
            if (_flashRemaining > 0f)
            {
                _flashRemaining -= Time.deltaTime;
                if (_flashRemaining <= 0f)
                {
                    SetFlash(false);
                }
            }

            if (_camera != null && _barRoot.gameObject.activeSelf)
            {
                _barRoot.rotation = _camera.transform.rotation;
            }
        }

        private void SetFlash(bool on)
        {
            foreach (var modelRenderer in _modelRenderers)
            {
                // An empty block restores the material colours.
                modelRenderer.SetPropertyBlock(on ? _flashBlock : null);
            }
        }

        private float ModelTop()
        {
            var top = 0f;
            foreach (var modelRenderer in _modelRenderers)
            {
                top = Mathf.Max(top, modelRenderer.bounds.max.y - transform.position.y);
            }

            return top;
        }

        private void BuildHealthBar(float modelTop)
        {
            _barRoot = new GameObject("HealthBar").transform;
            _barRoot.SetParent(transform, false);
            _barRoot.localPosition = new Vector3(0f, modelTop + _visuals.healthBarMargin, 0f);

            var size = _visuals.healthBarSize;
            CreateBarPart("Back", _visuals.healthBarBack, new Vector3(size.x, size.y, size.y));
            _barFill = CreateBarPart("Fill", _visuals.healthBarFill, new Vector3(size.x, size.y, size.y));
            _barRoot.gameObject.SetActive(false);
        }

        private Transform CreateBarPart(string partName, Material material, Vector3 scale)
        {
            var part = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Destroy(part.GetComponent<Collider>());
            part.name = partName;
            part.transform.SetParent(_barRoot, false);
            part.transform.localScale = scale;
            var partRenderer = part.GetComponent<MeshRenderer>();
            partRenderer.sharedMaterial = material;
            partRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            partRenderer.receiveShadows = false;
            return part.transform;
        }
    }
}
