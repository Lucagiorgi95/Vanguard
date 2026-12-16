using Game.Core.Data;
using Game.Presentation.Input;
using UnityEngine;

namespace Game.Presentation.CameraControl
{
    /// <summary>
    /// Tilted strategy camera. The rig (this transform) sits on the ground at the focus point and holds
    /// pitch + yaw; the camera is a child pulled back by the zoom distance.
    /// Pan: WASD/arrows, screen edges, middle-mouse drag. Zoom: wheel. Rotation: Q/E.
    /// Runs on unscaled time so it keeps working while the game is paused (card choice, M3).
    /// </summary>
    public sealed class BattleCameraController : MonoBehaviour
    {
        // Below this the wheel reading is treated as noise.
        private const float ScrollDeadZone = 0.01f;

        [SerializeField]
        private Camera targetCamera;

        private CameraConfig _config;
        private GameInputActions _input;
        private Vector2 _boundsMin;
        private Vector2 _boundsMax;
        private Vector3 _focus;
        private float _yaw;
        private float _distance;
        private float _shakeStrength;
        private float _shakeTime;
        private float _shakeDuration;
        private float _targetDistance;

        // The pointer reads (0,0) until the mouse first moves over the window, which would look like
        // "cursor in the bottom-left corner" and scroll the camera away on its own.
        private bool _pointerSeen;

        public Camera TargetCamera => targetCamera;

        /// <param name="boundsMin">Lowest focus point (world X, Z) before padding.</param>
        /// <param name="boundsMax">Highest focus point (world X, Z) before padding.</param>
        public void Configure(CameraConfig config, GameInputActions input, Vector3 focus, Vector2 boundsMin, Vector2 boundsMax)
        {
            _config = config;
            _input = input;
            _boundsMin = boundsMin - Vector2.one * config.BoundsPadding;
            _boundsMax = boundsMax + Vector2.one * config.BoundsPadding;
            _yaw = config.InitialYawDeg;
            var towardCamera = Quaternion.Euler(0f, _yaw, 0f) * Vector3.back;
            _focus = focus + towardCamera * config.InitialFocusBackOffset;
            _distance = config.InitialZoom;
            _targetDistance = config.InitialZoom;
            _pointerSeen = false;

            // In full screen keep the cursor inside the game so edge panning works on multi-monitor setups.
            if (config.EdgePanEnabled && Screen.fullScreen && !Application.isEditor)
            {
                Cursor.lockState = CursorLockMode.Confined;
            }

            ApplyTransform();
        }

        private void OnDestroy()
        {
            if (Cursor.lockState == CursorLockMode.Confined)
            {
                Cursor.lockState = CursorLockMode.None;
            }
        }

        /// <summary>
        /// Shakes the view for <paramref name="duration"/> seconds (bosses). The offset fades out linearly; a stronger
        /// shake replaces a weaker one. Uses unscaled time, so it also plays during pause.
        /// </summary>
        public void Shake(float strength, float duration)
        {
            if (strength < _shakeStrength * RemainingShake())
            {
                return;
            }

            _shakeStrength = strength;
            _shakeDuration = Mathf.Max(duration, Mathf.Epsilon);
            _shakeTime = _shakeDuration;
        }

        private float RemainingShake()
        {
            return _shakeTime > 0f ? _shakeTime / _shakeDuration : 0f;
        }

        private void LateUpdate()
        {
            if (_config == null || targetCamera == null)
            {
                return;
            }

            var deltaTime = Time.unscaledDeltaTime;
            UpdateRotation(deltaTime);
            UpdateZoom(deltaTime);
            UpdatePan(deltaTime);
            ApplyTransform();
            if (_shakeTime > 0f)
            {
                _shakeTime -= deltaTime;
                var offset = Random.insideUnitSphere * (_shakeStrength * RemainingShake());
                targetCamera.transform.localPosition += offset;
            }
        }

        private void UpdateRotation(float deltaTime)
        {
            _yaw += _input.Rotate.ReadValue<float>() * _config.RotateSpeedDeg * deltaTime;
        }

        private void UpdateZoom(float deltaTime)
        {
            // One step per wheel notch whatever the device's scroll scale.
            var scroll = _input.Zoom.ReadValue<float>();
            if (Mathf.Abs(scroll) > ScrollDeadZone)
            {
                _targetDistance = Mathf.Clamp(_targetDistance - Mathf.Sign(scroll) * _config.ZoomStep, _config.ZoomMin, _config.ZoomMax);
            }

            // Frame-rate independent exponential smoothing.
            var blend = 1f - Mathf.Exp(-_config.ZoomSmoothing * deltaTime);
            _distance = Mathf.Lerp(_distance, _targetDistance, blend);
        }

        private void UpdatePan(float deltaTime)
        {
            var yawRotation = Quaternion.Euler(0f, _yaw, 0f);
            var right = yawRotation * Vector3.right;
            var forward = yawRotation * Vector3.forward;

            var dragging = _input.DragPan.IsPressed();
            var move = _input.Pan.ReadValue<Vector2>();
            if (!dragging)
            {
                move += EdgePanDirection();
            }

            move = Vector2.ClampMagnitude(move, 1f);

            // Panning feels the same at every zoom level: faster when zoomed out.
            var zoomFactor = _distance / _config.InitialZoom;
            _focus += (right * move.x + forward * move.y) * (_config.PanSpeed * zoomFactor * deltaTime);

            if (dragging)
            {
                var delta = _input.PointerDelta.ReadValue<Vector2>();
                _focus -= (right * delta.x + forward * delta.y) * (_config.DragPanSensitivity * _distance);
            }

            _focus.x = Mathf.Clamp(_focus.x, _boundsMin.x, _boundsMax.x);
            _focus.z = Mathf.Clamp(_focus.z, _boundsMin.y, _boundsMax.y);
        }

        private Vector2 EdgePanDirection()
        {
            if (!_config.EdgePanEnabled || !Application.isFocused)
            {
                return Vector2.zero;
            }

            if (!_pointerSeen)
            {
                _pointerSeen = _input.PointerDelta.ReadValue<Vector2>() != Vector2.zero;
                if (!_pointerSeen)
                {
                    return Vector2.zero;
                }
            }

            var pointer = _input.PointerPosition.ReadValue<Vector2>();
            var width = Screen.width;
            var height = Screen.height;
            var insideWindow = pointer.x >= 0f && pointer.y >= 0f && pointer.x <= width && pointer.y <= height;
            if (!insideWindow)
            {
                return Vector2.zero;
            }

            var margin = _config.EdgePanMarginPx;
            var direction = Vector2.zero;
            if (pointer.x <= margin)
            {
                direction.x = -1f;
            }
            else if (pointer.x >= width - margin)
            {
                direction.x = 1f;
            }

            if (pointer.y <= margin)
            {
                direction.y = -1f;
            }
            else if (pointer.y >= height - margin)
            {
                direction.y = 1f;
            }

            return direction;
        }

        private void ApplyTransform()
        {
            transform.SetPositionAndRotation(_focus, Quaternion.Euler(_config.PitchDeg, _yaw, 0f));
            targetCamera.transform.localPosition = new Vector3(0f, 0f, -_distance);
            targetCamera.transform.localRotation = Quaternion.identity;
        }
    }
}
