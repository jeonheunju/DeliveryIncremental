using System;
using OneSecondDelivery.Core;
using OneSecondDelivery.Courier;
using OneSecondDelivery.Feedback;
using OneSecondDelivery.Map;
using OneSecondDelivery.Visuals;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace OneSecondDelivery.Interaction
{
    /// <summary>
    /// 6단계 심리스 줌아웃, WASD/우클릭 패닝, Phase 전환 애니메이션 및 14.5초 타임랩스 엔딩 카메라를 제어한다.
    /// </summary>
    public sealed class CameraRigController : MonoBehaviour
    {
        public static CameraRigController Instance { get; private set; }

        private Camera _camera;
        private GameConfig _config;
        private Vector3 _focusPoint;
        private Vector3 _targetFocusPoint;
        private float _targetDistance;
        private float _currentDistance;
        private float _zoomSmoothSpeed = 5.5f;

        private float _shakeTimer;
        private float _shakeDuration;
        private float _shakeIntensity;

        private float _slowMoRestoreTimer;
        private bool _isTimelapsePlaying;
        private float _timelapseElapsed;
        private const float TimelapseDuration = 14.5f;
        private Action _onTimelapseComplete;

        public Camera TargetCamera => _camera;
        public float CurrentDistance => _currentDistance;
        public bool IsTimelapsePlaying => _isTimelapsePlaying;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
        }

        public void Initialize(Camera targetCamera, GameConfig config, Vector3 focusPoint)
        {
            _camera = targetCamera != null ? targetCamera : Camera.main;
            _config = config;
            _focusPoint = focusPoint;
            _focusPoint.y = 0f;
            _targetFocusPoint = _focusPoint;

            _targetDistance = config.GetPhaseDistance(GamePhase.Neighborhood);
            _currentDistance = _targetDistance;

            if (_camera != null)
            {
                _camera.orthographic = false;
                _camera.fieldOfView = config.cameraFov;
                _camera.nearClipPlane = 0.5f;
                _camera.farClipPlane = config.cameraFarClip;
                _camera.backgroundColor = config.groundColor;
                _camera.clearFlags = CameraClearFlags.SolidColor;
                ApplyTransformImmediate(Vector3.zero);
            }

            ApplyShadowDistanceForPhase(GamePhase.Neighborhood);

            if (GameManager.Instance != null)
            {
                GameManager.Instance.OnViewingPhaseChanged -= HandleViewingPhaseChanged;
                GameManager.Instance.OnViewingPhaseChanged += HandleViewingPhaseChanged;
                GameManager.Instance.OnPhaseUnlocked -= HandlePhaseUnlocked;
                GameManager.Instance.OnPhaseUnlocked += HandlePhaseUnlocked;
                GameManager.Instance.OnEndingTriggered -= HandleEndingTriggered;
                GameManager.Instance.OnEndingTriggered += HandleEndingTriggered;
            }
        }

        private void OnDestroy()
        {
            if (GameManager.Instance != null)
            {
                GameManager.Instance.OnViewingPhaseChanged -= HandleViewingPhaseChanged;
                GameManager.Instance.OnPhaseUnlocked -= HandlePhaseUnlocked;
                GameManager.Instance.OnEndingTriggered -= HandleEndingTriggered;
            }
        }

        public void SetTargetDistance(float distance, float smoothSpeed = 4.5f)
        {
            if (_config == null) return;
            _targetDistance = distance;
            _zoomSmoothSpeed = Mathf.Max(1f, smoothSpeed);
        }

        public void AddShake(float intensity, float duration)
        {
            _shakeIntensity = Mathf.Max(_shakeIntensity, intensity);
            _shakeDuration = Mathf.Max(0.05f, duration);
            _shakeTimer = _shakeDuration;
        }

        public void StartEndingTimelapse(Action onComplete)
        {
            _isTimelapsePlaying = true;
            _timelapseElapsed = 0f;
            _onTimelapseComplete = onComplete;
            _focusPoint = Vector3.zero;
            _targetFocusPoint = Vector3.zero;
            _currentDistance = _config.GetPhaseDistance(GamePhase.Neighborhood) * 0.9f;

            GameManager.Instance?.SetEndingPlaying(true);
            WorldPhaseMapController.Instance?.ApplyPhaseVisibility(GamePhase.Global, includeAllForTimelapse: true);
            ProceduralAudioManager.Instance?.PlayZoomOutSwoosh();
        }

        private void HandleEndingTriggered()
        {
            StartEndingTimelapse(null);
        }

        private void HandlePhaseUnlocked(GamePhase newPhase)
        {
            if (_isTimelapsePlaying) return;

            // 심리스 줌아웃 하이라이트 연출: 짧은 슬로우모션 + 거대 파동 + 줌아웃 사운드
            Time.timeScale = 0.40f;
            _slowMoRestoreTimer = 0.42f;
            ProceduralAudioManager.Instance?.PlayZoomOutSwoosh();
            VfxParticleManager.Instance?.PlayZoomOutRipple(
                Vector3.zero,
                _config.GetPhaseDistance(newPhase) * 0.48f,
                _config.GetPhaseAccentColor(newPhase));
            AddShake(0.35f * Mathf.Sqrt(_config.GetPhaseScale(newPhase)), 0.35f);
        }

        private void HandleViewingPhaseChanged(GamePhase viewingPhase)
        {
            if (_config == null || _isTimelapsePlaying) return;

            WorldPhaseMapController.Instance?.ApplyPhaseVisibility(viewingPhase, includeAllForTimelapse: false);
            _targetFocusPoint = Vector3.zero;
            SetTargetDistance(_config.GetPhaseDistance(viewingPhase), 4.2f);
            ApplyShadowDistanceForPhase(viewingPhase);
        }

        private static void ApplyShadowDistanceForPhase(GamePhase phase)
        {
            float dist = phase switch
            {
                GamePhase.Neighborhood => 110f,
                GamePhase.City => 320f,
                GamePhase.Metro => 520f,
                GamePhase.National => 750f,
                GamePhase.Continental => 1250f,
                GamePhase.Global => 1900f,
                _ => 260f
            };

            RenderPipelineAsset asset = QualitySettings.renderPipeline != null
                ? QualitySettings.renderPipeline
                : GraphicsSettings.currentRenderPipeline;
            if (asset is UniversalRenderPipelineAsset urp)
            {
                urp.shadowDistance = dist;
            }
        }

        private void Update()
        {
            if (_config == null || GameManager.Instance == null) return;

            if (_slowMoRestoreTimer > 0f && !GameManager.Instance.IsSkillTreeOpen && !_isTimelapsePlaying)
            {
                _slowMoRestoreTimer -= Time.unscaledDeltaTime;
                if (_slowMoRestoreTimer <= 0f)
                {
                    Time.timeScale = 1f;
                }
            }

            if (_isTimelapsePlaying)
            {
                UpdateEndingTimelapse();
                return;
            }

            if (GameManager.Instance.IsTitleOpen || GameManager.Instance.IsSkillTreeOpen)
            {
                return;
            }

            // 숫자키 1~6으로 해금된 Phase 즉시 시점 전환
            if (InputAdapter.GetKeyDown(KeyCode.Alpha1)) GameManager.Instance.SetViewingPhase(GamePhase.Neighborhood);
            if (InputAdapter.GetKeyDown(KeyCode.Alpha2)) GameManager.Instance.SetViewingPhase(GamePhase.City);
            if (InputAdapter.GetKeyDown(KeyCode.Alpha3)) GameManager.Instance.SetViewingPhase(GamePhase.Metro);
            if (InputAdapter.GetKeyDown(KeyCode.Alpha4)) GameManager.Instance.SetViewingPhase(GamePhase.National);
            if (InputAdapter.GetKeyDown(KeyCode.Alpha5)) GameManager.Instance.SetViewingPhase(GamePhase.Continental);
            if (InputAdapter.GetKeyDown(KeyCode.Alpha6)) GameManager.Instance.SetViewingPhase(GamePhase.Global);

            HandlePanAndZoomInput();
        }

        private void HandlePanAndZoomInput()
        {
            GamePhase phase = GameManager.Instance.ViewingPhase;
            float baseDist = _config.GetPhaseDistance(phase);
            float minDist = baseDist * 0.58f;
            float maxDist = baseDist * 1.42f;

            if (!InputAdapter.IsPointerOverUI())
            {
                float scroll = InputAdapter.GetMouseScrollDeltaY();
                if (Mathf.Abs(scroll) > 0.001f)
                {
                    _targetDistance = Mathf.Clamp(_targetDistance * (1f - scroll * _config.zoomStep), minDist, maxDist);
                    _zoomSmoothSpeed = 9f;
                }
            }

            // Phase 1(동네)에서는 넓은 오픈 타운을 누비는 WASD 라이더를 카메라가 부드럽게 추적한다.
            PlayerCourierController player = PlayerCourierController.Instance;
            bool followPlayer = phase == GamePhase.Neighborhood && player != null && player.IsActiveInNeighborhood;

            if (followPlayer)
            {
                Vector3 desiredFocus = player.PlayerPosition;
                desiredFocus.y = 0f;
                _targetFocusPoint = Vector3.Lerp(_targetFocusPoint, desiredFocus, Mathf.Clamp01(Time.unscaledDeltaTime * 8.5f));
            }
            else
            {
                // Phase 2 이상 광역 뷰에서는 WASD / 화살표로 카메라 패닝
                float panSpeed = _currentDistance * 0.85f;
                Vector2 panAxis = InputAdapter.GetPanAxis();
                if (panAxis.sqrMagnitude > 0.001f)
                {
                    _targetFocusPoint += new Vector3(panAxis.x, 0f, panAxis.y) * (panSpeed * Time.unscaledDeltaTime);
                }
            }

            // 우클릭은 '자석 블랙홀' 스킬과 겹치므로, 블랙홀 보유 시에는 중클릭/휠로만 패닝한다.
            bool blackholeOwned = GameManager.Instance != null && GameManager.Instance.MagneticBlackholeLevel > 0;
            bool dragPan = !followPlayer && (InputAdapter.GetMouseMiddleHeld() || (!blackholeOwned && InputAdapter.GetMouseRightHeld()));
            if (dragPan)
            {
                Vector2 delta = InputAdapter.GetMouseDelta();
                float dragSens = _currentDistance * 0.0014f;
                _targetFocusPoint -= new Vector3(delta.x, 0f, delta.y) * dragSens;
            }

            float maxPan = phase == GamePhase.Neighborhood ? 75f : baseDist * 0.65f;
            _targetFocusPoint.x = Mathf.Clamp(_targetFocusPoint.x, -maxPan, maxPan);
            _targetFocusPoint.z = Mathf.Clamp(_targetFocusPoint.z, -maxPan, maxPan);
            _targetFocusPoint.y = 0f;
        }

        private void UpdateEndingTimelapse()
        {
            _timelapseElapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(_timelapseElapsed / TimelapseDuration);
            float smooth = t * t * (3f - 2f * t);

            float minDist = _config.GetPhaseDistance(GamePhase.Neighborhood) * 0.9f;
            float maxDist = _config.GetPhaseDistance(GamePhase.Global) * 1.12f;
            // 로그 스케일 보간으로 동네→도시→전국→전세계가 일정한 체감 속도로 줌아웃됨
            _currentDistance = Mathf.Exp(Mathf.Lerp(Mathf.Log(minDist), Mathf.Log(maxDist), smooth));
            _targetDistance = _currentDistance;
            _focusPoint = Vector3.zero;

            if (t >= 1f)
            {
                _isTimelapsePlaying = false;
                GameManager.Instance?.SetEndingPlaying(false);
                WorldPhaseMapController.Instance?.ApplyPhaseVisibility(GamePhase.Global, includeAllForTimelapse: false);
                _onTimelapseComplete?.Invoke();
                _onTimelapseComplete = null;
            }
        }

        private void LateUpdate()
        {
            if (_camera == null || _config == null) return;

            if (!_isTimelapsePlaying)
            {
                float dt = Time.unscaledDeltaTime;
                _currentDistance = Mathf.Lerp(_currentDistance, _targetDistance, Mathf.Clamp01(dt * _zoomSmoothSpeed));
                _focusPoint = Vector3.Lerp(_focusPoint, _targetFocusPoint, Mathf.Clamp01(dt * 10f));
            }

            Vector3 shakeOffset = Vector3.zero;
            if (_shakeTimer > 0f)
            {
                _shakeTimer -= Time.unscaledDeltaTime;
                float decay = Mathf.Clamp01(_shakeTimer / _shakeDuration);
                Vector2 rnd = UnityEngine.Random.insideUnitCircle * (_shakeIntensity * decay);
                shakeOffset = _camera.transform.right * rnd.x + _camera.transform.up * rnd.y;
                if (_shakeTimer <= 0f) _shakeIntensity = 0f;
            }

            ApplyTransformImmediate(shakeOffset);
        }

        private void ApplyTransformImmediate(Vector3 shakeOffset)
        {
            Quaternion rot = Quaternion.Euler(_config.cameraTiltX, 0f, 0f);
            Vector3 forward = rot * Vector3.forward;
            _camera.transform.rotation = rot;
            _camera.transform.position = _focusPoint - forward * _currentDistance + shakeOffset;
        }
    }
}
