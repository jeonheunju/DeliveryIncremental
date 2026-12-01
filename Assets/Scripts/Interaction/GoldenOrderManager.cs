using System.Collections.Generic;
using OneSecondDelivery.Core;
using OneSecondDelivery.Feedback;
using OneSecondDelivery.Map;
using UnityEngine;
using UnityEngine.UI;

namespace OneSecondDelivery.Interaction
{
    /// <summary>
    /// 20~25초마다 등장하는 '황금 VIP 특급 주문' 관리자.
    /// 마우스로 황금 상자를 드래그해 목적지로 던지거나, 원클릭 특급 발송으로 대량 보상과 피버 게이지를 획득한다.
    /// </summary>
    public sealed class GoldenOrderManager : MonoBehaviour
    {
        public static GoldenOrderManager Instance { get; private set; }

        private readonly Plane _groundPlane = new Plane(Vector3.up, Vector3.zero);

        private GameConfig _config;
        private WorldPhaseMapController _worldMap;
        private Camera _camera;

        private GameObject _activeOrderRoot;
        private Transform _parcelObj;
        private Transform _targetBeacon;
        private LineRenderer _guideLine;
        private Text _worldBannerText;

        private GamePhase _orderPhase;
        private Vector3 _originPos;
        private Vector3 _targetPos;
        private float _spawnCooldownTimer;
        private float _remainingTime;
        private float _totalDuration;
        private bool _hasActiveOrder;
        private bool _isLaunchedInFlight;
        private float _flightElapsed;
        private Vector3 _flightStartPos;

        public bool HasActiveOrder => _hasActiveOrder;
        public float RemainingSeconds => _remainingTime;
        public bool IsDraggingGoldenOrder { get; private set; }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
        }

        public void Initialize(GameConfig config, WorldPhaseMapController worldMap, Camera cam)
        {
            _config = config;
            _worldMap = worldMap;
            _camera = cam != null ? cam : Camera.main;
            _spawnCooldownTimer = 10f; // 첫 플레이 시 10초 뒤 첫 VIP 주문이 빠르게 등장해 재미를 체험하도록 유도

            BuildOrderVisuals();
            HideOrder();

            if (GameManager.Instance != null)
            {
                GameManager.Instance.OnGameReset -= HandleReset;
                GameManager.Instance.OnGameReset += HandleReset;
                GameManager.Instance.OnViewingPhaseChanged -= HandleViewingPhaseChanged;
                GameManager.Instance.OnViewingPhaseChanged += HandleViewingPhaseChanged;
            }
        }

        private void OnDestroy()
        {
            if (GameManager.Instance != null)
            {
                GameManager.Instance.OnGameReset -= HandleReset;
                GameManager.Instance.OnViewingPhaseChanged -= HandleViewingPhaseChanged;
            }
        }

        private void HandleViewingPhaseChanged(GamePhase _)
        {
            if (_hasActiveOrder)
            {
                HideOrder();
                _spawnCooldownTimer = 3.5f;
            }
        }

        private void HandleReset()
        {
            HideOrder();
            _spawnCooldownTimer = 10f;
        }

        private void Update()
        {
            if (_config == null || _worldMap == null || GameManager.Instance == null) return;

            if (GameManager.Instance.IsTitleOpen || GameManager.Instance.IsSkillTreeOpen || GameManager.Instance.IsEndingPlaying)
            {
                IsDraggingGoldenOrder = false;
                return;
            }

            if (!_hasActiveOrder)
            {
                float interval = _config.goldenSpawnInterval / (1f + GameManager.Instance.GoldenVipLevel * 0.45f);
                _spawnCooldownTimer -= Time.deltaTime;
                if (_spawnCooldownTimer <= 0f)
                {
                    _spawnCooldownTimer = interval;
                    TrySpawnGoldenOrder();
                }
                return;
            }

            if (_isLaunchedInFlight)
            {
                UpdateInFlightMissile();
                return;
            }

            _remainingTime -= Time.deltaTime;
            if (_remainingTime <= 0f)
            {
                HideOrder();
                return;
            }

            AnimateIdleOrder();
            HandleOrderInput();
        }

        private void TrySpawnGoldenOrder()
        {
            GamePhase phase = GameManager.Instance.ViewingPhase;
            if (!PickEndpointsForPhase(phase, out Vector3 origin, out Vector3 target))
            {
                return;
            }

            _orderPhase = phase;
            _originPos = origin;
            _targetPos = target;
            _totalDuration = _config.goldenOrderDuration + GameManager.Instance.GoldenVipLevel * 2f;
            _remainingTime = _totalDuration;
            _hasActiveOrder = true;
            _isLaunchedInFlight = false;
            IsDraggingGoldenOrder = false;

            float scale = _config.GetPhaseScale(phase);
            _activeOrderRoot.SetActive(true);
            _parcelObj.position = origin + Vector3.up * (1.2f * scale);
            _parcelObj.localScale = Vector3.one * scale;
            _targetBeacon.position = target + Vector3.up * (0.25f * scale);
            _targetBeacon.localScale = Vector3.one * scale;

            if (_guideLine != null)
            {
                _guideLine.enabled = true;
                _guideLine.widthMultiplier = 0.25f * scale;
                _guideLine.SetPosition(0, origin + Vector3.up * (0.5f * scale));
                _guideLine.SetPosition(1, target + Vector3.up * (0.5f * scale));
            }

            ProceduralAudioManager.Instance?.PlaySweepPop();
            GameManager.Instance.PushToast("★ 황금 VIP 특급 주문 등장! 드래그하거나 클릭해 배송하세요!", _config.phase4GoldColor);
        }

        private bool PickEndpointsForPhase(GamePhase phase, out Vector3 origin, out Vector3 target)
        {
            origin = Vector3.zero;
            target = Vector3.zero;

            if (phase == GamePhase.Neighborhood)
            {
                NeighborhoodMapGenerator map = _worldMap.NeighborhoodMap;
                if (map == null || map.Shops.Count == 0 || map.Destinations.Count == 0) return false;
                ShopNode shop = map.Shops[Random.Range(0, map.Shops.Count)];
                DestinationNode dest = map.Destinations[Random.Range(0, map.Destinations.Count)];
                origin = shop.VisualCenter;
                target = dest.VisualCenter;
                return true;
            }

            IReadOnlyList<MacroHubNode> hubs = _worldMap.GetHubsInPhase(phase);
            var unlocked = new List<MacroHubNode>();
            for (int i = 0; i < hubs.Count; i++)
            {
                if (hubs[i].IsUnlocked) unlocked.Add(hubs[i]);
            }

            if (unlocked.Count < 2) return false;
            int idxA = Random.Range(0, unlocked.Count);
            int idxB = (idxA + Random.Range(1, unlocked.Count)) % unlocked.Count;
            origin = unlocked[idxA].HubPosition;
            target = unlocked[idxB].HubPosition;
            return true;
        }

        private void HandleOrderInput()
        {
            if (_camera == null || InputAdapter.IsPointerOverUI()) return;

            Ray ray = _camera.ScreenPointToRay(InputAdapter.GetMouseScreenPosition());
            if (!_groundPlane.Raycast(ray, out float enter)) return;
            Vector3 cursorPos = ray.GetPoint(enter);
            cursorPos.y = 0f;

            float scale = _config.GetPhaseScale(_orderPhase);
            float grabRadius = 5.2f * scale;

            if (InputAdapter.GetMouseLeftDown())
            {
                Vector3 parcelGround = new Vector3(_parcelObj.position.x, 0f, _parcelObj.position.z);
                if (Vector3.Distance(cursorPos, parcelGround) <= grabRadius)
                {
                    IsDraggingGoldenOrder = true;
                }
            }

            if (IsDraggingGoldenOrder && InputAdapter.GetMouseLeftHeld())
            {
                Vector3 lifted = cursorPos + Vector3.up * (1.8f * scale);
                _parcelObj.position = Vector3.Lerp(_parcelObj.position, lifted, Mathf.Clamp01(Time.deltaTime * 28f));

                if (_guideLine != null)
                {
                    _guideLine.SetPosition(0, _parcelObj.position);
                }

                // 드래그 도중 목적지 반경에 들어가면 즉시 착탄 성공!
                if (Vector3.Distance(cursorPos, _targetPos) <= grabRadius * 1.1f)
                {
                    CompleteGoldenDelivery();
                    return;
                }
            }

            if (IsDraggingGoldenOrder && InputAdapter.GetMouseLeftUp())
            {
                IsDraggingGoldenOrder = false;
                // 클릭만 했거나 목적지 방향으로 던졌으면 초고속 특급 비행으로 자동 발사!
                _isLaunchedInFlight = true;
                _flightElapsed = 0f;
                _flightStartPos = _parcelObj.position;
                ProceduralAudioManager.Instance?.PlayJetWhoosh();
            }
        }

        private void UpdateInFlightMissile()
        {
            _flightElapsed += Time.deltaTime;
            float t = Mathf.Clamp01(_flightElapsed / 0.36f);
            float scale = _config.GetPhaseScale(_orderPhase);

            Vector3 pos = Vector3.Lerp(_flightStartPos, _targetPos + Vector3.up * (0.8f * scale), t);
            pos.y += Mathf.Sin(t * Mathf.PI) * (5.5f * scale);
            _parcelObj.position = pos;
            _parcelObj.Rotate(0f, 540f * Time.deltaTime, 0f, Space.World);

            if (_guideLine != null)
            {
                _guideLine.SetPosition(0, pos);
            }

            if (t >= 1f)
            {
                CompleteGoldenDelivery();
            }
        }

        private void CompleteGoldenDelivery()
        {
            double baseReward = GameManager.Instance.GetPhaseBaseReward(_orderPhase);
            GameManager.Instance.RegisterDelivery(
                _targetPos + Vector3.up * (2.5f * _config.GetPhaseScale(_orderPhase)),
                1,
                baseReward,
                wasBoosted: true,
                isGolden: true,
                _orderPhase);

            float feverCharge = 28f + GameManager.Instance.GoldenVipLevel * 12f;
            FeverAndRushManager.Instance?.AddFeverCharge(feverCharge);

            HideOrder();
            // 다음 VIP 주문은 정산 시점부터 다시 주기를 센다(등장 직후 즉시 재등장 방지)
            _spawnCooldownTimer = _config.goldenSpawnInterval / (1f + GameManager.Instance.GoldenVipLevel * 0.45f);
        }

        private void AnimateIdleOrder()
        {
            float scale = _config.GetPhaseScale(_orderPhase);
            if (!IsDraggingGoldenOrder)
            {
                float hover = Mathf.Sin(Time.time * 5f) * (0.35f * scale);
                _parcelObj.position = _originPos + Vector3.up * (1.5f * scale + hover);
            }
            _parcelObj.Rotate(0f, 110f * Time.deltaTime, 0f, Space.World);

            float beaconPulse = (1f + Mathf.Sin(Time.time * 8f) * 0.16f) * scale;
            _targetBeacon.localScale = new Vector3(beaconPulse, beaconPulse, beaconPulse);

            if (_worldBannerText != null)
            {
                _worldBannerText.text = $"★ VIP 특급 ({_remainingTime:F1}s)";
                _worldBannerText.transform.parent.rotation = _camera.transform.rotation;
            }
        }

        private void HideOrder()
        {
            _hasActiveOrder = false;
            _isLaunchedInFlight = false;
            IsDraggingGoldenOrder = false;
            if (_activeOrderRoot != null) _activeOrderRoot.SetActive(false);
            if (_guideLine != null) _guideLine.enabled = false;
        }

        private void BuildOrderVisuals()
        {
            _activeOrderRoot = new GameObject("GoldenOrderRoot");
            _activeOrderRoot.transform.SetParent(transform, false);

            Material goldMat = ProceduralVisuals.CreateEmissiveMaterial(_config.phase4GoldColor, _config.phase4GoldColor, 2.4f);
            Material cyanMat = ProceduralVisuals.CreateEmissiveMaterial(_config.boostedRouteLineColor, _config.boostedRouteLineColor, 2.2f);

            var box = GameObject.CreatePrimitive(PrimitiveType.Cube);
            box.name = "GoldenParcelCube";
            box.transform.SetParent(_activeOrderRoot.transform, false);
            box.transform.localScale = new Vector3(1.4f, 1.4f, 1.4f);
            Destroy(box.GetComponent<Collider>());
            box.GetComponent<MeshRenderer>().sharedMaterial = goldMat;
            _parcelObj = box.transform;

            // 월드 배너
            var canvasGo = new GameObject("GoldenLabel");
            canvasGo.transform.SetParent(box.transform, false);
            canvasGo.transform.localPosition = new Vector3(0f, 1.9f, 0f);
            canvasGo.transform.localScale = Vector3.one * 0.03f;
            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.sortingOrder = 28;
            canvas.GetComponent<RectTransform>().sizeDelta = new Vector2(260f, 60f);

            var txtGo = new GameObject("Label");
            txtGo.transform.SetParent(canvasGo.transform, false);
            _worldBannerText = txtGo.AddComponent<Text>();
            _worldBannerText.font = ProceduralVisuals.GetUIFont(24);
            _worldBannerText.fontSize = 24;
            _worldBannerText.fontStyle = FontStyle.Bold;
            _worldBannerText.alignment = TextAnchor.MiddleCenter;
            _worldBannerText.color = _config.phase4GoldColor;
            _worldBannerText.horizontalOverflow = HorizontalWrapMode.Overflow;
            var outline = txtGo.AddComponent<Outline>();
            outline.effectColor = Color.black;
            outline.effectDistance = new Vector2(2f, -2f);

            // 목적지 비콘
            var beaconGo = new GameObject("GoldenTargetBeacon");
            beaconGo.transform.SetParent(_activeOrderRoot.transform, false);
            _targetBeacon = beaconGo.transform;

            Texture2D ringTex = ProceduralVisuals.CreateSoftRingTexture(128, 0.55f, 0.95f, 0.25f);
            var ring = GameObject.CreatePrimitive(PrimitiveType.Quad);
            ring.transform.SetParent(beaconGo.transform, false);
            ring.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            ring.transform.localScale = Vector3.one * 3.8f;
            Destroy(ring.GetComponent<Collider>());
            ring.GetComponent<MeshRenderer>().sharedMaterial = ProceduralVisuals.CreateSpriteMaterial(_config.phase4GoldColor, ringTex);

            var pillar = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            pillar.transform.SetParent(beaconGo.transform, false);
            pillar.transform.localPosition = new Vector3(0f, 1.8f, 0f);
            pillar.transform.localScale = new Vector3(0.55f, 1.8f, 0.55f);
            Destroy(pillar.GetComponent<Collider>());
            pillar.GetComponent<MeshRenderer>().sharedMaterial = cyanMat;

            var lineGo = new GameObject("GoldenGuideLine");
            lineGo.transform.SetParent(_activeOrderRoot.transform, false);
            _guideLine = lineGo.AddComponent<LineRenderer>();
            _guideLine.useWorldSpace = true;
            _guideLine.positionCount = 2;
            _guideLine.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _guideLine.material = goldMat;
            _guideLine.enabled = false;
        }
    }
}
