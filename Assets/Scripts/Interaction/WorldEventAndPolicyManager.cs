using OneSecondDelivery.Core;
using OneSecondDelivery.Feedback;
using OneSecondDelivery.Map;
using OneSecondDelivery.Visuals;
using UnityEngine;

namespace OneSecondDelivery.Interaction
{
    /// <summary>
    /// v2.0 대규모 신규 컨텐츠: 돌발 현장 이벤트(교통체증 돌파 / 네온 보급 링)를 3D 월드에 생성하고
    /// 커서 스윕/클릭으로 클리어 시 대량 보상과 피버 게이지를 지급한다.
    /// </summary>
    public sealed class WorldEventAndPolicyManager : MonoBehaviour
    {
        public enum WorldEventKind
        {
            None = 0,
            TrafficJamBuster = 1,
            FeverSupplyRing = 2
        }

        public static WorldEventAndPolicyManager Instance { get; private set; }

        private readonly Plane _groundPlane = new Plane(Vector3.up, Vector3.zero);
        private GameConfig _config;
        private Camera _camera;

        private GameObject _eventRoot;
        private Transform _ringTransform;
        private Transform _coreTransform;
        private MeshRenderer _ringRenderer;
        private MeshRenderer _coreRenderer;

        private WorldEventKind _activeKind = WorldEventKind.None;
        private Vector3 _eventPos;
        private float _spawnCooldown = 18f;
        private float _remainingTime;
        private int _hitsRemaining;

        public bool HasActiveEvent => _activeKind != WorldEventKind.None;
        public WorldEventKind ActiveKind => _activeKind;
        public float RemainingSeconds => _remainingTime;
        public int HitsRemaining => _hitsRemaining;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
        }

        public void Initialize(GameConfig config, Camera mainCam)
        {
            _config = config;
            _camera = mainCam != null ? mainCam : Camera.main;
            BuildVisuals();
            HideEvent();

            if (GameManager.Instance != null)
            {
                GameManager.Instance.OnGameReset -= HandleReset;
                GameManager.Instance.OnGameReset += HandleReset;
            }
        }

        private void OnDestroy()
        {
            if (GameManager.Instance != null)
            {
                GameManager.Instance.OnGameReset -= HandleReset;
            }
        }

        private void HandleReset()
        {
            HideEvent();
            _spawnCooldown = 18f;
        }

        private void BuildVisuals()
        {
            _eventRoot = new GameObject("WorldEventBeacon");
            _eventRoot.transform.SetParent(transform, false);

            var ring = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            ring.name = "EventRing";
            ring.transform.SetParent(_eventRoot.transform, false);
            ring.transform.localScale = new Vector3(4.5f, 0.04f, 4.5f);
            Destroy(ring.GetComponent<Collider>());
            _ringTransform = ring.transform;
            _ringRenderer = ring.GetComponent<MeshRenderer>();

            var core = GameObject.CreatePrimitive(PrimitiveType.Cube);
            core.name = "EventCore";
            core.transform.SetParent(_eventRoot.transform, false);
            core.transform.localPosition = new Vector3(0f, 1.4f, 0f);
            core.transform.localScale = new Vector3(1.1f, 1.1f, 1.1f);
            Destroy(core.GetComponent<Collider>());
            _coreTransform = core.transform;
            _coreRenderer = core.GetComponent<MeshRenderer>();
        }

        private void HideEvent()
        {
            _activeKind = WorldEventKind.None;
            if (_eventRoot != null) _eventRoot.SetActive(false);
        }

        private void Update()
        {
            if (_config == null || GameManager.Instance == null || _camera == null) return;
            if (GameManager.Instance.IsTitleOpen || GameManager.Instance.IsSkillTreeOpen || GameManager.Instance.IsEndingPlaying) return;

            if (!HasActiveEvent)
            {
                _spawnCooldown -= Time.deltaTime;
                if (_spawnCooldown <= 0f)
                {
                    _spawnCooldown = Random.Range(22f, 34f);
                    SpawnRandomEvent();
                }
                return;
            }

            _remainingTime -= Time.deltaTime;
            if (_remainingTime <= 0f)
            {
                HideEvent();
                return;
            }

            float scale = _config.GetPhaseScale(GameManager.Instance.ViewingPhase);
            _eventRoot.transform.localScale = Vector3.one * scale;
            if (_coreTransform != null)
            {
                _coreTransform.Rotate(0f, Time.deltaTime * 110f, Time.deltaTime * 45f);
                _coreTransform.localPosition = new Vector3(0f, 1.4f + Mathf.Sin(Time.time * 4f) * 0.28f, 0f);
            }

            CheckCursorHit(scale);
        }

        private void SpawnRandomEvent()
        {
            GamePhase phase = GameManager.Instance.ViewingPhase;
            float spread = 12f * _config.GetPhaseScale(phase);

            // 현재 보고 있는 단계의 '해금된 허브' 옆에 띄운다. 월드 원점 기준으로만 뽑으면
            // Phase 3/4에서 허브와 무관한 화면 밖 좌표에 생겨 아무도 못 본다.
            var anchors = new System.Collections.Generic.List<Vector3>();
            if (WorldPhaseMapController.Instance != null)
            {
                var hubs = WorldPhaseMapController.Instance.GetHubsInPhase(phase);
                for (int i = 0; i < hubs.Count; i++)
                {
                    if (hubs[i] != null && hubs[i].IsUnlocked) anchors.Add(hubs[i].HubPosition);
                }
            }

            Vector3 center = anchors.Count > 0
                ? anchors[Random.Range(0, anchors.Count)]
                : Vector3.zero;
            float jitter = anchors.Count > 0 ? 6.5f * _config.GetPhaseScale(phase) : spread;
            _eventPos = new Vector3(center.x + Random.Range(-jitter, jitter), 0f, center.z + Random.Range(-jitter * 0.7f, jitter * 0.7f));
            _eventRoot.transform.position = _eventPos;

            bool isTraffic = Random.value < 0.55f;
            _activeKind = isTraffic ? WorldEventKind.TrafficJamBuster : WorldEventKind.FeverSupplyRing;
            _remainingTime = 13f;
            _hitsRemaining = isTraffic ? 4 : 1;

            Color c = isTraffic ? _config.warningRedColor : _config.boostedRouteLineColor;
            if (_ringRenderer != null) _ringRenderer.sharedMaterial = ProceduralVisuals.CreateEmissiveMaterial(c, c, 1.5f);
            if (_coreRenderer != null) _coreRenderer.sharedMaterial = ProceduralVisuals.CreateEmissiveMaterial(c, c, 2.0f);

            _eventRoot.SetActive(true);
            string msg = isTraffic
                ? "[돌발: 교통체증!] 빨간 경고 구역을 클릭/스윕해 길을 뚫으세요!"
                : "[돌발: 네온 보급 링!] 커서를 대서 피버 +25% & 보너스 획득!";
            GameManager.Instance.PushToast(msg, c);
        }

        private void CheckCursorHit(float scale)
        {
            if (InputAdapter.IsPointerOverUI()) return;

            Ray ray = _camera.ScreenPointToRay(InputAdapter.GetMouseScreenPosition());
            if (!_groundPlane.Raycast(ray, out float enter)) return;
            Vector3 cursor = ray.GetPoint(enter);
            cursor.y = 0f;

            float hitRadius = 3.2f * scale;
            if ((cursor - _eventPos).sqrMagnitude > hitRadius * hitRadius) return;

            if (_activeKind == WorldEventKind.FeverSupplyRing || InputAdapter.GetMouseLeftDown())
            {
                _hitsRemaining--;
                ProceduralAudioManager.Instance?.PlaySweepPop();
                VfxParticleManager.Instance?.PlayDeliveryBurst(_eventPos, _config.boostedRouteLineColor, scale, true);

                if (_hitsRemaining <= 0)
                {
                    CompleteEvent();
                }
            }
        }

        private void CompleteEvent()
        {
            GamePhase phase = GameManager.Instance.ViewingPhase;
            double bonus = GameManager.Instance.GetPhaseBaseReward(phase) * (_activeKind == WorldEventKind.TrafficJamBuster ? 16d : 10d);
            if (_activeKind == WorldEventKind.FeverSupplyRing)
            {
                FeverAndRushManager.Instance?.AddFeverCharge(25f);
            }

            GameManager.Instance.RecordEventCleared(bonus);
            // v3.0: 돌발 이벤트 완수도 Phase 계약(스윕/정산)과 계약 사다리 진행에 기여한다.
            GameManager.Instance.NotifySweep(3);
            GameManager.Instance.RegisterDelivery(
                _eventPos + Vector3.up * 1.2f,
                1,
                GameManager.Instance.GetPhaseBaseReward(phase) * 0.5d,
                wasBoosted: true,
                isGolden: false,
                phase,
                playAudio: false);
            GameManager.Instance.PushToast($"돌발 임무 완수! +{NumberFormatter.FormatMoney(bonus)}", _config.phase4GoldColor);
            HideEvent();
        }
    }
}
