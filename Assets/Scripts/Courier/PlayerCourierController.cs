using System.Collections.Generic;
using OneSecondDelivery.Core;
using OneSecondDelivery.Feedback;
using OneSecondDelivery.Interaction;
using OneSecondDelivery.Map;
using OneSecondDelivery.Visuals;
using UnityEngine;
using UnityEngine.UI;

namespace OneSecondDelivery.Courier
{
    /// <summary>
    /// Phase 1(동네)에서 플레이어가 직접 WASD/방향키로 조종하는 에이스 배달원 컨트롤러.
    /// - WASD/화살표: 8방향 직접 이동 + 카메라 부드러운 추적
    /// - Shift: 터보 대시 (순간 폭발 가속 + 이펙트)
    /// - 가게 근처 접근 시 자동 상차 → 빛기둥(비콘) 목적지까지 직접 배달 (수동 보너스 x2.0 + 연속 콤보 + 피버 충전)
    /// - 동네 도로에 주기적으로 등장하는 황금 스피드 코인 픽업
    /// </summary>
    public sealed class PlayerCourierController : MonoBehaviour
    {
        private sealed class StreetCoin
        {
            public GameObject Root;
            public Transform Gem;
            public Vector3 Position;
            public float LifeRemaining;
        }

        public static PlayerCourierController Instance { get; private set; }

        private readonly List<GameObject> _carriedMiniBoxes = new List<GameObject>();
        private readonly List<StreetCoin> _streetCoins = new List<StreetCoin>();
        private readonly List<Vector3> _boostPads = new List<Vector3>();
        private float _boostPadCooldown;

        private GameConfig _config;
        private NeighborhoodMapGenerator _map;
        private CourierManager _courierManager;

        private Transform _riderRoot;
        private VehicleRigHandles _walkRig;
        private VehicleRigHandles _bicycleRig;
        private Transform _parcelAnchor;
        private TrailRenderer _dashTrail;
        private Transform _playerRing;
        private Transform _playerArrow;
        private Transform _overheadBadge;
        private LineRenderer _guideLine;
        private float _stepDustTimer;

        private DestinationNode _targetDestination;
        private ShopNode _baeminPickupShop;
        private int _carriedParcels;
        private int _inFlightParcels;
        private float _pickupCooldown;
        private float _animPhase;
        private bool _isBicycle;

        // 터보 대시 & 스피드 코인 부스트 & 직접 배달 콤보
        private float _dashRemaining;
        private float _dashCooldown;
        private float _coinBoostRemaining;
        private int _manualCombo;
        private float _manualComboTimer;
        private float _coinSpawnTimer = 3.5f;
        private float _carHonkCooldown;

        private Vector3 _currentVelocity;
        private Transform _coinsRoot;

        public bool IsActiveInNeighborhood =>
            _riderRoot != null && _riderRoot.gameObject.activeSelf &&
            GameManager.Instance != null &&
            GameManager.Instance.ViewingPhase == GamePhase.Neighborhood &&
            !GameManager.Instance.IsTitleOpen &&
            !GameManager.Instance.IsSkillTreeOpen &&
            !GameManager.Instance.IsEndingPlaying;

        public Vector3 PlayerPosition => _riderRoot != null ? _riderRoot.position : Vector3.zero;
        public bool HasInputThisFrame { get; private set; }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
        }

        public void Initialize(GameConfig config, NeighborhoodMapGenerator map, CourierManager courierManager)
        {
            _config = config;
            _map = map;
            _courierManager = courierManager;

            BuildPlayerRider();
            BuildCoinsRoot();
            BuildRoadBoostPads();
            ResetPlayerPosition();

            if (GameManager.Instance != null)
            {
                GameManager.Instance.OnSkillPurchased -= HandleSkillPurchased;
                GameManager.Instance.OnSkillPurchased += HandleSkillPurchased;
                GameManager.Instance.OnViewingPhaseChanged -= HandleViewingPhaseChanged;
                GameManager.Instance.OnViewingPhaseChanged += HandleViewingPhaseChanged;
                GameManager.Instance.OnGameReset -= HandleGameReset;
                GameManager.Instance.OnGameReset += HandleGameReset;
            }

            SyncVehicleMode();
            HandleViewingPhaseChanged(GameManager.Instance != null ? GameManager.Instance.ViewingPhase : GamePhase.Neighborhood);
        }

        private void OnDestroy()
        {
            ClearTargetDestination();
            if (GameManager.Instance != null)
            {
                GameManager.Instance.OnSkillPurchased -= HandleSkillPurchased;
                GameManager.Instance.OnViewingPhaseChanged -= HandleViewingPhaseChanged;
                GameManager.Instance.OnGameReset -= HandleGameReset;
            }
        }

        private void HandleSkillPurchased(SkillId id, int level)
        {
            if (id == SkillId.UnlockBicycle)
            {
                SyncVehicleMode();
            }
        }

        private void HandleViewingPhaseChanged(GamePhase viewingPhase)
        {
            bool visible = viewingPhase == GamePhase.Neighborhood;
            if (_riderRoot != null && _riderRoot.gameObject.activeSelf != visible)
            {
                _riderRoot.gameObject.SetActive(visible);
            }
            if (_overheadBadge != null && _overheadBadge.gameObject.activeSelf != visible)
            {
                _overheadBadge.gameObject.SetActive(visible);
            }
            if (_coinsRoot != null && _coinsRoot.gameObject.activeSelf != visible)
            {
                _coinsRoot.gameObject.SetActive(visible);
            }
            if (_guideLine != null && !visible)
            {
                _guideLine.enabled = false;
            }
        }

        private void HandleGameReset()
        {
            ClearTargetDestination();
            _baeminPickupShop = null;
            _carriedParcels = 0;
            _inFlightParcels = 0;
            _manualCombo = 0;
            _manualComboTimer = 0f;
            _dashRemaining = 0f;
            _dashCooldown = 0f;
            _coinBoostRemaining = 0f;
            RefreshCarriedVisuals();
            SyncVehicleMode();
            ResetPlayerPosition();
        }

        private void ResetPlayerPosition()
        {
            if (_riderRoot == null) return;
            // 동네 정중앙 메인 도로에 배치해 게임 시작 즉시 한눈에 보이고 WASD로 바로 조작 가능하게
            Vector3 startPos = new Vector3(0f, 0f, -1.5f);
            if (_map != null && _map.Graph != null && _map.Graph.Nodes.Count > 0)
            {
                RoadNode nearest = _map.Graph.Nodes[0];
                float bestSqr = float.MaxValue;
                for (int i = 0; i < _map.Graph.Nodes.Count; i++)
                {
                    float sqr = _map.Graph.Nodes[i].Position.sqrMagnitude;
                    if (sqr < bestSqr)
                    {
                        bestSqr = sqr;
                        nearest = _map.Graph.Nodes[i];
                    }
                }
                startPos = nearest.Position;
            }
            startPos.y = 0f;
            _riderRoot.position = startPos;
            _riderRoot.rotation = Quaternion.identity;
        }

        private void SyncVehicleMode()
        {
            _isBicycle = GameManager.Instance != null && GameManager.Instance.IsBicycleUnlocked;
            if (_walkRig?.Root != null) _walkRig.Root.SetActive(!_isBicycle);
            if (_bicycleRig?.Root != null) _bicycleRig.Root.SetActive(_isBicycle);
            if (_parcelAnchor != null)
            {
                _parcelAnchor.localPosition = _isBicycle
                    ? new Vector3(0f, 1.08f, -0.34f)
                    : new Vector3(0f, 1.05f, -0.26f);
            }
        }

        private void Update()
        {
            HasInputThisFrame = false;
            if (_config == null || _map == null || GameManager.Instance == null || _riderRoot == null) return;

            if (!IsActiveInNeighborhood)
            {
                if (_guideLine != null) _guideLine.enabled = false;
                return;
            }

            float dt = Time.deltaTime;
            if (_dashRemaining > 0f) _dashRemaining = Mathf.Max(0f, _dashRemaining - dt);
            if (_dashCooldown > 0f) _dashCooldown = Mathf.Max(0f, _dashCooldown - dt);
            if (_coinBoostRemaining > 0f) _coinBoostRemaining = Mathf.Max(0f, _coinBoostRemaining - dt);
            if (_pickupCooldown > 0f) _pickupCooldown = Mathf.Max(0f, _pickupCooldown - dt);
            if (_carHonkCooldown > 0f) _carHonkCooldown = Mathf.Max(0f, _carHonkCooldown - dt);
            if (_boostPadCooldown > 0f) _boostPadCooldown = Mathf.Max(0f, _boostPadCooldown - dt);

            if (_manualComboTimer > 0f)
            {
                _manualComboTimer -= dt;
                if (_manualComboTimer <= 0f) _manualCombo = 0;
            }

            UpdateMovementAndDash(dt);
            UpdateShopPickup();
            UpdateDestinationDelivery();
            UpdateAllyAuraBoost();
            UpdateStreetCoins(dt);
            UpdateVisuals(dt);
        }

        private void UpdateMovementAndDash(float dt)
        {
            Vector2 axis = InputAdapter.GetPanAxis();
            HasInputThisFrame = axis.sqrMagnitude > 0.001f;

            // Shift: 제어 가능한 쾌속 터보 부스트!
            bool shiftPressed = InputAdapter.GetKeyDown(KeyCode.LeftShift) || InputAdapter.GetKeyDown(KeyCode.RightShift);
            if (shiftPressed && _dashCooldown <= 0f)
            {
                _dashRemaining = 0.65f;
                _dashCooldown = 1.60f;
                VfxParticleManager.Instance?.PlayDeliveryBurst(_riderRoot.position, new Color(0.32f, 0.96f, 1f), 0.85f, big: false);
                ProceduralAudioManager.Instance?.PlaySweepPop();
                FloatingTextManager.Instance?.ShowCustomText(
                    _riderRoot.position + Vector3.up * 1.8f,
                    "BOOST!",
                    new Color(0.35f, 0.98f, 1f, 1f),
                    1.15f);
            }

            // 컨트롤하기 딱 좋은 리듬감 있는 속도 (건물/차량 회피가 쾌적하도록)
            float upgradeSpeed = GameManager.Instance != null ? GameManager.Instance.CurrentNeighborhoodMoveSpeed : 3.8f;
            float baseSpeed = Mathf.Clamp(4.6f + (upgradeSpeed - 3.8f) * 0.45f, 4.6f, 7.2f);
            float feverMult = (FeverAndRushManager.Instance != null && FeverAndRushManager.Instance.IsFeverActive)
                ? 1.25f
                : 1f;
            float dashMult = _dashRemaining > 0f ? 1.58f : 1f;
            float coinMult = _coinBoostRemaining > 0f ? 1.32f : 1f;
            float targetSpeed = baseSpeed * feverMult * dashMult * coinMult;

            Vector3 desiredVel = HasInputThisFrame
                ? new Vector3(axis.x, 0f, axis.y).normalized * targetSpeed
                : Vector3.zero;

            float accel = HasInputThisFrame ? 11f : 13f;
            _currentVelocity = Vector3.Lerp(_currentVelocity, desiredVel, Mathf.Clamp01(dt * accel));

            if (_currentVelocity.sqrMagnitude > 0.01f)
            {
                Vector3 nextPos = _riderRoot.position + _currentVelocity * dt;
                Bounds b = _map.MapBounds;
                float padX = b.extents.x + 2.5f;
                float padZ = b.extents.z + 2.5f;
                nextPos.x = Mathf.Clamp(nextPos.x, -padX, padX);
                nextPos.z = Mathf.Clamp(nextPos.z, -padZ, padZ);
                nextPos = ResolveObstacleCollision(nextPos, 0.45f);

                // 도로 위 자동차와 스치면 경적 + 음식 온도 -15% 감소! (차량 회피 긴장감)
                if (TrafficAndPedestrianManager.Instance != null &&
                    TrafficAndPedestrianManager.Instance.TryGetCollidingCar(nextPos, 1.05f, out Vector3 pushDir))
                {
                    nextPos = ResolveObstacleCollision(nextPos + pushDir * 0.45f, 0.45f);
                    if (_carHonkCooldown <= 0f)
                    {
                        _carHonkCooldown = 1.6f;
                        ProceduralAudioManager.Instance?.PlayTruckHorn();
                        CameraRigController.Instance?.AddShake(0.14f, 0.16f);
                        bool spilled = BaeminConnectController.Instance != null && BaeminConnectController.Instance.ApplyCollisionTempPenalty(15f);
                        FloatingTextManager.Instance?.ShowCustomText(
                            nextPos + Vector3.up * 2.0f,
                            spilled ? "빵빵! 음식 흔들림 (-15°C!)" : "빵빵! 차 조심!",
                            new Color(1f, 0.36f, 0.22f, 1f),
                            1.22f);
                    }
                }

                // 도로 위 부스트 패드 통과 시 쾌속 가속 + 보온 보너스!
                if (_boostPadCooldown <= 0f)
                {
                    for (int bp = 0; bp < _boostPads.Count; bp++)
                    {
                        Vector3 d = _boostPads[bp] - nextPos;
                        d.y = 0f;
                        if (d.sqrMagnitude <= 1.85f * 1.85f)
                        {
                            _boostPadCooldown = 1.2f;
                            _coinBoostRemaining = Mathf.Max(_coinBoostRemaining, 2.2f);
                            BaeminConnectController.Instance?.AddTemperatureBonus(8f);
                            ProceduralAudioManager.Instance?.PlaySweepPop();
                            VfxParticleManager.Instance?.PlayDeliveryBurst(_boostPads[bp], new Color(0.20f, 0.96f, 0.86f), 0.9f, big: false);
                            FloatingTextManager.Instance?.ShowCustomText(
                                nextPos + Vector3.up * 1.9f,
                                "⚡ SPEED PAD! (보온 +8°C)",
                                new Color(0.22f, 0.98f, 0.88f, 1f),
                                1.15f);
                            break;
                        }
                    }
                }

                nextPos.y = 0f;
                _riderRoot.position = nextPos;

                Vector3 lookDir = _currentVelocity;
                lookDir.y = 0f;
                if (lookDir.sqrMagnitude > 0.02f)
                {
                    Quaternion targetRot = Quaternion.LookRotation(lookDir.normalized, Vector3.up);
                    _riderRoot.rotation = Quaternion.Slerp(_riderRoot.rotation, targetRot, Mathf.Clamp01(dt * 18f));
                }

                AnimateLocomotion(_currentVelocity.magnitude, dt);
            }
            else
            {
                ResetIdlePose(dt);
            }
        }

        public void AssignBaeminOrder(BaeminConnectController.DispatchOffer offer)
        {
            if (offer == null) return;
            ClearTargetDestination();
            _baeminPickupShop = offer.Shop;
            _targetDestination = offer.Destination;
            if (_carriedParcels > 0 && _targetDestination != null)
            {
                _baeminPickupShop = null;
                _targetDestination.SetPlayerTarget(true);
                BaeminConnectController.Instance?.NotifyActiveOrderPickedUp();
            }
        }

        private Vector3 ResolveObstacleCollision(Vector3 pos, float radius)
        {
            if (_map == null || _map.SolidObstacles == null) return pos;
            IReadOnlyList<Rect> obstacles = _map.SolidObstacles;
            float rSqr = radius * radius;

            for (int iter = 0; iter < 2; iter++)
            {
                for (int i = 0; i < obstacles.Count; i++)
                {
                    Rect rect = obstacles[i];
                    float closestX = Mathf.Clamp(pos.x, rect.xMin, rect.xMax);
                    float closestZ = Mathf.Clamp(pos.z, rect.yMin, rect.yMax);
                    float dx = pos.x - closestX;
                    float dz = pos.z - closestZ;
                    float distSqr = dx * dx + dz * dz;

                    if (distSqr < rSqr)
                    {
                        if (distSqr > 0.00001f)
                        {
                            float dist = Mathf.Sqrt(distSqr);
                            float push = radius - dist;
                            pos.x += (dx / dist) * push;
                            pos.z += (dz / dist) * push;
                        }
                        else
                        {
                            // 완전히 내부로 들어간 경우 가장 가까운 바깥 면으로 밀어냄
                            float left = Mathf.Abs(pos.x - rect.xMin);
                            float right = Mathf.Abs(rect.xMax - pos.x);
                            float bottom = Mathf.Abs(pos.z - rect.yMin);
                            float top = Mathf.Abs(rect.yMax - pos.z);
                            float min = Mathf.Min(Mathf.Min(left, right), Mathf.Min(bottom, top));
                            if (min == left) pos.x = rect.xMin - radius;
                            else if (min == right) pos.x = rect.xMax + radius;
                            else if (min == bottom) pos.z = rect.yMin - radius;
                            else pos.z = rect.yMax + radius;
                        }
                    }
                }
            }
            return pos;
        }

        private void UpdateShopPickup()
        {
            if (_pickupCooldown > 0f) return;

            int maxCap = (GameManager.Instance != null ? GameManager.Instance.CarryCapacity : 1) + 2;
            if (_carriedParcels + _inFlightParcels >= maxCap) return;

            IReadOnlyList<ShopNode> shops = _map.Shops;
            const float pickupRangeSqr = 3.6f * 3.6f;

            for (int i = 0; i < shops.Count; i++)
            {
                ShopNode shop = shops[i];
                if (!shop.HasWaitingParcels) continue;

                Vector3 diff = shop.RoadAnchorPosition - _riderRoot.position;
                diff.y = 0f;
                Vector3 diffCenter = shop.VisualCenter - _riderRoot.position;
                diffCenter.y = 0f;

                if (diff.sqrMagnitude <= pickupRangeSqr || diffCenter.sqrMagnitude <= pickupRangeSqr)
                {
                    Vector3 localOffset = _parcelAnchor != null ? _parcelAnchor.localPosition : new Vector3(0f, 1.05f, -0.26f);
                    _inFlightParcels++;
                    ShopNode pickedShop = shop;
                    if (shop.TryPopParcel(_riderRoot, localOffset, () =>
                        {
                            _inFlightParcels = Mathf.Max(0, _inFlightParcels - 1);
                            _carriedParcels++;
                            RefreshCarriedVisuals();
                            if (_baeminPickupShop != null && pickedShop == _baeminPickupShop)
                            {
                                _baeminPickupShop = null;
                                BaeminConnectController.Instance?.NotifyActiveOrderPickedUp();
                            }
                            EnsureTargetDestination(pickedShop);
                        }))
                    {
                        _pickupCooldown = 0.14f;
                        shop.NotifySweepEffect();
                        ProceduralAudioManager.Instance?.PlaySweepPop();
                        GameManager.Instance?.NotifyOnboardingSweep();
                        break;
                    }
                    else
                    {
                        _inFlightParcels = Mathf.Max(0, _inFlightParcels - 1);
                    }
                }
            }
        }

        private void EnsureTargetDestination(ShopNode fromShop)
        {
            if (_targetDestination != null) return;
            if (_courierManager == null) return;

            _targetDestination = _courierManager.PickDestination(fromShop);
            if (_targetDestination != null)
            {
                _targetDestination.SetPlayerTarget(true);
            }
        }

        private void ClearTargetDestination()
        {
            if (_targetDestination != null)
            {
                _targetDestination.SetPlayerTarget(false);
                _targetDestination = null;
            }
        }

        private void UpdateDestinationDelivery()
        {
            if (_targetDestination == null || _carriedParcels <= 0) return;

            Vector3 diff = _targetDestination.VisualCenter - _riderRoot.position;
            diff.y = 0f;
            Vector3 diffRoad = _targetDestination.RoadAnchorPosition - _riderRoot.position;
            diffRoad.y = 0f;

            const float deliverRangeSqr = 3.4f * 3.4f;
            if (diff.sqrMagnitude > deliverRangeSqr && diffRoad.sqrMagnitude > deliverRangeSqr) return;

            int deliveredCount = _carriedParcels;
            Vector3 popupPos = _targetDestination.VisualCenter + Vector3.up * 1.1f;

            _targetDestination.PlayDeliveryPulse();
            ClearTargetDestination();

            _carriedParcels = 0;
            RefreshCarriedVisuals();

            _manualCombo = Mathf.Min(15, _manualCombo + 1);
            _manualComboTimer = 9.0f;
            double comboMult = 1d + (_manualCombo - 1) * 0.12d;
            double manualBonusMult = 2.0d * comboMult;

            double baseReward = GameManager.Instance.GetPhaseBaseReward(GamePhase.Neighborhood) * manualBonusMult;
            GameManager.Instance.RegisterDelivery(
                popupPos,
                deliveredCount,
                baseReward,
                wasBoosted: true,
                isGolden: _manualCombo >= 5,
                GamePhase.Neighborhood,
                playAudio: true);

            FeverAndRushManager.Instance?.AddFeverCharge(12f + deliveredCount * 2.5f);
            VfxParticleManager.Instance?.PlayDeliveryBurst(popupPos, new Color(1f, 0.84f, 0.20f), 1.15f, big: true);
            CameraRigController.Instance?.AddShake(0.14f, 0.16f);

            if (BaeminConnectController.Instance != null)
            {
                if (BaeminConnectController.Instance.ActiveOrder != null)
                {
                    BaeminConnectController.Instance.NotifyActiveOrderDelivered();
                }
                else
                {
                    BaeminConnectController.Instance.RegisterMissionDelivery();
                }
            }

            string comboTag = _manualCombo >= 2 ? $" ({_manualCombo}연속 콤보!)" : "";
            FloatingTextManager.Instance?.ShowCustomText(
                popupPos + Vector3.up * 1.1f,
                $"직접 배달 성공! x{manualBonusMult:F1}{comboTag}",
                new Color(1f, 0.90f, 0.24f, 1f),
                1.28f);
        }

        private void UpdateAllyAuraBoost()
        {
            if (_courierManager == null) return;
            IReadOnlyList<CourierAgent> allies = _courierManager.ActiveCouriers;
            const float auraSqr = 5.5f * 5.5f;
            float speedMult = GameManager.Instance.AuraSpeedMultiplier;

            for (int i = 0; i < allies.Count; i++)
            {
                Vector3 d = allies[i].transform.position - _riderRoot.position;
                d.y = 0f;
                if (d.sqrMagnitude <= auraSqr)
                {
                    allies[i].ApplyAuraBoost(speedMult);
                }
            }
        }

        private void UpdateStreetCoins(float dt)
        {
            _coinSpawnTimer -= dt;
            if (_coinSpawnTimer <= 0f && _streetCoins.Count < 7)
            {
                _coinSpawnTimer = Random.Range(3.2f, 5.2f);
                SpawnStreetCoin();
            }

            const float collectSqr = 2.15f * 2.15f;
            for (int i = _streetCoins.Count - 1; i >= 0; i--)
            {
                StreetCoin c = _streetCoins[i];
                c.LifeRemaining -= dt;
                if (c.Gem != null)
                {
                    c.Gem.Rotate(0f, 135f * dt, 0f, Space.Self);
                    c.Gem.localPosition = new Vector3(0f, 0.72f + Mathf.Sin(Time.time * 5f + i) * 0.18f, 0f);
                }

                Vector3 d = c.Position - _riderRoot.position;
                d.y = 0f;
                if (d.sqrMagnitude <= collectSqr)
                {
                    _coinBoostRemaining = 2.6f;
                    double bonus = System.Math.Max(15d, GameManager.Instance.GetPhaseBaseReward(GamePhase.Neighborhood) * 2.5d);
                    GameManager.Instance.AddDirectMoney(bonus);
                    FeverAndRushManager.Instance?.AddFeverCharge(8f);
                    VfxParticleManager.Instance?.PlayDeliveryBurst(c.Position, new Color(1f, 0.86f, 0.16f), 1.0f, big: false);
                    ProceduralAudioManager.Instance?.PlayBicycleBell();
                    FloatingTextManager.Instance?.ShowCustomText(
                        c.Position + Vector3.up * 1.4f,
                        $"★ 스피드 코인! +{NumberFormatter.FormatMoney(bonus)}",
                        new Color(1f, 0.88f, 0.18f, 1f),
                        1.22f);

                    Destroy(c.Root);
                    _streetCoins.RemoveAt(i);
                    continue;
                }

                if (c.LifeRemaining <= 0f)
                {
                    Destroy(c.Root);
                    _streetCoins.RemoveAt(i);
                }
            }
        }

        private void SpawnStreetCoin()
        {
            if (_map == null || _map.Graph == null || _map.Graph.Nodes.Count == 0 || _coinsRoot == null) return;

            var nodes = _map.Graph.Nodes;
            RoadNode chosen = nodes[Random.Range(0, nodes.Count)];
            Vector3 pos = chosen.Position;
            pos.y = 0f;

            // 이미 너무 가까운 코인이 있으면 스킵
            for (int i = 0; i < _streetCoins.Count; i++)
            {
                if ((_streetCoins[i].Position - pos).sqrMagnitude < 16f) return;
            }

            var root = new GameObject("StreetSpeedCoin");
            root.transform.SetParent(_coinsRoot, false);
            root.transform.position = pos;

            var gem = new GameObject("CoinGem");
            gem.transform.SetParent(root.transform, false);
            gem.transform.localPosition = new Vector3(0f, 0.72f, 0f);
            gem.transform.localScale = new Vector3(0.70f, 0.85f, 0.70f);
            gem.AddComponent<MeshFilter>().sharedMesh = ProceduralVisuals.GetBeveledDiamondMesh();
            gem.AddComponent<MeshRenderer>().sharedMaterial =
                ProceduralVisuals.CreateEmissiveMaterial(new Color(1f, 0.85f, 0.12f), new Color(1f, 0.74f, 0.06f), 2.3f);

            Texture2D ringTex = ProceduralVisuals.CreateSoftRingTexture(128, 0.70f, 0.94f, 0.2f);
            var ring = GameObject.CreatePrimitive(PrimitiveType.Quad);
            ring.name = "CoinRing";
            ring.transform.SetParent(root.transform, false);
            ring.transform.localPosition = new Vector3(0f, 0.06f, 0f);
            ring.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            ring.transform.localScale = Vector3.one * 1.45f;
            Destroy(ring.GetComponent<Collider>());
            ring.GetComponent<MeshRenderer>().sharedMaterial =
                ProceduralVisuals.CreateSpriteMaterial(new Color(1f, 0.85f, 0.16f, 0.85f), ringTex);

            _streetCoins.Add(new StreetCoin
            {
                Root = root,
                Gem = gem.transform,
                Position = pos,
                LifeRemaining = 18f
            });
        }

        private void UpdateVisuals(float dt)
        {
            bool turbo = _dashRemaining > 0f || _coinBoostRemaining > 0f;
            if (_dashTrail != null)
            {
                _dashTrail.emitting = turbo || _currentVelocity.sqrMagnitude > 4f;
            }

            if (_playerRing != null)
            {
                float pulse = (turbo ? 2.45f : 2.05f) + Mathf.Sin(Time.time * 8f) * 0.16f;
                _playerRing.localScale = new Vector3(pulse, pulse, 1f);
                _playerRing.Rotate(0f, 0f, 45f * dt, Space.Self);
            }

            if (_playerArrow != null)
            {
                _playerArrow.localPosition = new Vector3(0f, 2.35f + Mathf.Sin(Time.time * 7f) * 0.22f, 0f);
                _playerArrow.Rotate(0f, 120f * dt, 0f, Space.Self);
            }

            if (_overheadBadge != null)
            {
                // 48° 원근 카메라에서 캐릭터 머리 바로 위에 딱 붙도록 위치/회전 고정
                _overheadBadge.position = _riderRoot.position + new Vector3(0f, 2.35f, -0.35f);
                _overheadBadge.rotation = Quaternion.Euler(48f, 0f, 0f);
            }

            if (_currentVelocity.sqrMagnitude > 6f)
            {
                _stepDustTimer -= dt;
                if (_stepDustTimer <= 0f)
                {
                    _stepDustTimer = turbo ? 0.08f : 0.20f;
                    Color dustCol = turbo ? new Color(0.32f, 0.96f, 1f) : new Color(1f, 0.96f, 0.85f);
                    VfxParticleManager.Instance?.PlayJetSpark(_riderRoot.position + Vector3.up * 0.15f, dustCol, turbo ? 0.65f : 0.42f);
                }
            }

            if (_guideLine != null)
            {
                bool showDeliveryGuide = _targetDestination != null && _carriedParcels > 0;
                bool showPickupGuide = !showDeliveryGuide && _baeminPickupShop != null;
                bool showGuide = showDeliveryGuide || showPickupGuide;
                _guideLine.enabled = showGuide;
                if (showGuide)
                {
                    _guideLine.positionCount = 2;
                    Vector3 a = _riderRoot.position + Vector3.up * 0.16f;
                    Vector3 b = (showDeliveryGuide ? _targetDestination.VisualCenter : _baeminPickupShop.RoadAnchorPosition) + Vector3.up * 0.16f;
                    _guideLine.SetPosition(0, a);
                    _guideLine.SetPosition(1, b);
                }
            }
        }

        private void AnimateLocomotion(float speed, float dt)
        {
            _animPhase += dt * speed * (_isBicycle ? 4.4f : 5.8f);
            if (!_isBicycle && _walkRig?.BodyPivot != null)
            {
                float bob = Mathf.Abs(Mathf.Sin(_animPhase)) * 0.14f;
                float tilt = Mathf.Sin(_animPhase) * 7f;
                _walkRig.BodyPivot.localPosition = new Vector3(0f, bob, 0f);
                _walkRig.BodyPivot.localRotation = Quaternion.Euler(_dashRemaining > 0f ? 14f : 4f, 0f, tilt);
            }
            else if (_isBicycle && _bicycleRig != null)
            {
                if (_bicycleRig.BodyPivot != null)
                {
                    _bicycleRig.BodyPivot.localRotation = Quaternion.Euler(_dashRemaining > 0f ? 12f : 3f, 0f, Mathf.Sin(_animPhase * 0.6f) * 4.5f);
                }
                float wheelSpin = speed * 220f * dt;
                for (int i = 0; i < _bicycleRig.SpinningWheels.Count; i++)
                {
                    _bicycleRig.SpinningWheels[i].Rotate(wheelSpin, 0f, 0f, Space.Self);
                }
            }
        }

        private void ResetIdlePose(float dt)
        {
            Transform rig = (_isBicycle ? _bicycleRig?.BodyPivot : _walkRig?.BodyPivot);
            if (rig == null) return;
            rig.localPosition = Vector3.Lerp(rig.localPosition, Vector3.zero, Mathf.Clamp01(dt * 12f));
            rig.localRotation = Quaternion.Slerp(rig.localRotation, Quaternion.identity, Mathf.Clamp01(dt * 12f));
        }

        private void RefreshCarriedVisuals()
        {
            for (int i = 0; i < _carriedMiniBoxes.Count; i++)
            {
                _carriedMiniBoxes[i].SetActive(i < _carriedParcels);
            }
        }

        private void BuildPlayerRider()
        {
            var go = new GameObject("PlayerAceRider");
            go.transform.SetParent(transform, false);
            _riderRoot = go.transform;
            _riderRoot.localScale = Vector3.one * 1.48f;

            _walkRig = VehicleMeshFactory.BuildVehicle(VehicleTier.Walk, _riderRoot, _config);
            _bicycleRig = VehicleMeshFactory.BuildVehicle(VehicleTier.Bicycle, _riderRoot, _config);

            // 머리 위 통통 튀는 황금색 아케이드 플레이어 포인터 (다이아몬드)
            var arrowGo = new GameObject("PlayerPointerArrow");
            arrowGo.transform.SetParent(_riderRoot, false);
            arrowGo.transform.localPosition = new Vector3(0f, 2.35f, 0f);
            arrowGo.transform.localScale = new Vector3(0.48f, 0.62f, 0.48f);
            arrowGo.AddComponent<MeshFilter>().sharedMesh = ProceduralVisuals.GetBeveledDiamondMesh();
            arrowGo.AddComponent<MeshRenderer>().sharedMaterial =
                ProceduralVisuals.CreateEmissiveMaterial(new Color(1f, 0.86f, 0.14f), new Color(1f, 0.72f, 0.05f), 2.4f);
            _playerArrow = arrowGo.transform;

            // 플레이어 발밑 빛나는 골드-민트 링
            Texture2D ringTex = ProceduralVisuals.CreateSoftRingTexture(256, 0.72f, 0.95f, 0.16f);
            var ringGo = GameObject.CreatePrimitive(PrimitiveType.Quad);
            ringGo.name = "PlayerGroundRing";
            ringGo.transform.SetParent(_riderRoot, false);
            ringGo.transform.localPosition = new Vector3(0f, 0.06f, 0f);
            ringGo.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            Destroy(ringGo.GetComponent<Collider>());
            ringGo.GetComponent<MeshRenderer>().sharedMaterial =
                ProceduralVisuals.CreateSpriteMaterial(new Color(1f, 0.86f, 0.22f, 0.95f), ringTex);
            _playerRing = ringGo.transform;

            // 플레이어 트레일
            var trailGo = new GameObject("PlayerDashTrail");
            trailGo.transform.SetParent(_riderRoot, false);
            trailGo.transform.localPosition = new Vector3(0f, 0.42f, -0.25f);
            _dashTrail = trailGo.AddComponent<TrailRenderer>();
            _dashTrail.time = 0.34f;
            _dashTrail.startWidth = 0.42f;
            _dashTrail.endWidth = 0.04f;
            _dashTrail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _dashTrail.material = ProceduralVisuals.CreateEmissiveMaterial(new Color(0.28f, 0.98f, 0.90f), new Color(0.22f, 0.95f, 1f), 2.0f);
            _dashTrail.startColor = new Color(0.35f, 1f, 0.92f, 0.92f);
            _dashTrail.endColor = new Color(1f, 0.84f, 0.22f, 0f);
            _dashTrail.emitting = false;

            // 상자 적재 슬롯
            var anchor = new GameObject("PlayerParcelAnchor");
            anchor.transform.SetParent(_riderRoot, false);
            anchor.transform.localPosition = new Vector3(0f, 1.05f, -0.26f);
            _parcelAnchor = anchor.transform;

            Material boxMat = ProceduralVisuals.CreateLitMaterial(new Color(0.95f, 0.72f, 0.32f), 0.18f);
            for (int i = 0; i < 12; i++)
            {
                var box = GameObject.CreatePrimitive(PrimitiveType.Cube);
                box.name = $"PlayerCarriedBox_{i}";
                box.transform.SetParent(anchor.transform, false);
                box.transform.localPosition = new Vector3(((i % 2) - 0.5f) * 0.18f, (i / 2) * 0.16f, 0f);
                box.transform.localScale = new Vector3(0.22f, 0.14f, 0.22f);
                Destroy(box.GetComponent<Collider>());
                box.GetComponent<MeshRenderer>().sharedMaterial = boxMat;
                box.SetActive(false);
                _carriedMiniBoxes.Add(box);
            }

            // 목적지 가이드 라인
            var lineGo = new GameObject("PlayerGuideLine");
            lineGo.transform.SetParent(transform, false);
            _guideLine = lineGo.AddComponent<LineRenderer>();
            _guideLine.useWorldSpace = true;
            _guideLine.widthMultiplier = 0.26f;
            _guideLine.numCapVertices = 4;
            _guideLine.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _guideLine.material = ProceduralVisuals.CreateEmissiveMaterial(new Color(1f, 0.86f, 0.20f), new Color(1f, 0.78f, 0.14f), 1.9f);
            _guideLine.startColor = new Color(0.25f, 1f, 0.88f, 0.92f);
            _guideLine.endColor = new Color(1f, 0.86f, 0.20f, 0.96f);
            _guideLine.enabled = false;

            // 떠다니던 "나" 뱃지 대신 캐릭터 바로 위 황금 다이아몬드 포인터로 깔끔하게 표시
            _overheadBadge = null;
        }

        private void BuildRoadBoostPads()
        {
            _boostPads.Clear();
            if (_map == null || _map.Graph == null || _map.Graph.Nodes.Count == 0 || _coinsRoot == null) return;

            var nodes = _map.Graph.Nodes;
            int step = Mathf.Max(1, nodes.Count / 8);
            Material padMat = ProceduralVisuals.CreateEmissiveMaterial(new Color(0.14f, 0.92f, 0.84f), new Color(0.10f, 0.96f, 0.86f), 2.0f);

            for (int i = step / 2; i < nodes.Count && _boostPads.Count < 8; i += step)
            {
                Vector3 pos = nodes[i].Position;
                pos.y = 0f;
                _boostPads.Add(pos);

                var pad = GameObject.CreatePrimitive(PrimitiveType.Cube);
                pad.name = $"RoadBoostPad_{_boostPads.Count}";
                pad.transform.SetParent(_coinsRoot, false);
                pad.transform.position = new Vector3(pos.x, 0.055f, pos.z);
                pad.transform.localScale = new Vector3(1.55f, 0.02f, 1.55f);
                Destroy(pad.GetComponent<Collider>());
                pad.GetComponent<MeshRenderer>().sharedMaterial = padMat;
            }
        }

        private void BuildCoinsRoot()
        {
            var go = new GameObject("StreetCoinsRoot");
            go.transform.SetParent(transform, false);
            _coinsRoot = go.transform;
        }
    }
}
