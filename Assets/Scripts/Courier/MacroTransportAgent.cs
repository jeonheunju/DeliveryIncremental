using System.Collections.Generic;
using OneSecondDelivery.Core;
using OneSecondDelivery.Feedback;
using OneSecondDelivery.Interaction;
using OneSecondDelivery.Map;
using OneSecondDelivery.Visuals;
using UnityEngine;

namespace OneSecondDelivery.Courier
{
    /// <summary>
    /// Phase 2~4 매크로 노선(도로·철도·해로·항공·궤도로켓)을 운행하는 통합 운송 에이전트.
    /// 트럭 보조 드론, 화물열차 다중 객차 추종, 항공기 3D 포물선 비행, 궤도 로켓 투하를 모두 지원한다.
    /// </summary>
    public sealed class MacroTransportAgent : MonoBehaviour
    {
        private readonly List<GameObject> _trainCars = new List<GameObject>();
        private readonly List<Vector3> _breadCrumbs = new List<Vector3>(128);

        private GameConfig _config;
        private RouteLineVisual _route;
        private VehicleTier _tier;
        private VehicleRigHandles _rig;
        private TrailRenderer _trail;
        private Transform _boostRing;

        private float _progressT;
        private bool _forwardDir = true;
        private int _carriedParcels;
        private float _waitTimer;
        private float _droneAssistTimer;
        private float _greenWaveTimer = 5f;
        private float _hyperloopCooldown;
        private float _boostTimer;
        private float _boostSpeedMult = 1f;
        private float _boostRevMult = 1f;
        private bool _boostedOnLeg;

        public GamePhase Phase => _route != null ? _route.Phase : GamePhase.City;
        public VehicleTier Tier => _tier;
        public RouteLineVisual Route => _route;

        /// <summary>이 차량이 한 번에 싣는 최대 택배 수.</summary>
        public int CargoCapacity => GetCarryCapacityForTier();

        /// <summary>왕복 1회에 걸리는 시간(초). 숨은 단계 패시브 수익 추정에 사용.</summary>
        public float RoundTripSeconds
        {
            get
            {
                if (_route == null) return 1f;
                float length = Mathf.Max(10f, _route.TotalLength);
                float speed = Mathf.Max(1f, ComputeWorldSpeed());
                return (2f * length) / speed + 0.24f;
            }
        }
        public bool IsBoosted => _boostTimer > 0f || (FeverAndRushManager.Instance != null && FeverAndRushManager.Instance.IsFeverActive);

        public static MacroTransportAgent Create(Transform parent, RouteLineVisual route, VehicleTier tier, GameConfig config, float initialT)
        {
            var go = new GameObject($"MacroAgent_{tier}");
            if (parent != null)
            {
                go.transform.SetParent(parent, false);
            }

            var agent = go.AddComponent<MacroTransportAgent>();
            agent.Initialize(route, tier, config, initialT);
            return agent;
        }

        private void Initialize(RouteLineVisual route, VehicleTier tier, GameConfig config, float initialT)
        {
            _route = route;
            _tier = tier;
            _config = config;
            _progressT = Mathf.Clamp01(initialT);
            _forwardDir = initialT < 0.5f;

            float phaseScale = config.GetPhaseScale(route.Phase);
            float modelScale = GetModelScaleForTier(tier, phaseScale);

            _rig = VehicleMeshFactory.BuildVehicle(tier, transform, config);
            if (_rig.Root != null)
            {
                _rig.Root.transform.localScale = Vector3.one * modelScale;
            }

            BuildTrail(phaseScale);
            BuildBoostRing(phaseScale);

            if (tier == VehicleTier.Train)
            {
                SyncTrainCars();
            }

            PickupFromHub(_forwardDir ? route.HubA : route.HubB);
            UpdatePoseImmediate();
            TryHyperloopJump();
        }

        public void SyncTrainCars()
        {
            if (_tier != VehicleTier.Train || _config == null || GameManager.Instance == null) return;

            int desiredCars = GameManager.Instance.TrainCarCount;
            float modelScale = GetModelScaleForTier(VehicleTier.Train, _config.GetPhaseScale(_route.Phase));

            while (_trainCars.Count < desiredCars)
            {
                GameObject car = VehicleMeshFactory.BuildTrainCar(transform.parent, _config, _trainCars.Count);
                car.transform.localScale = Vector3.one * modelScale;
                _trainCars.Add(car);
            }
        }

        public void ApplyBoost(float speedMultiplier, float revenueMultiplier)
        {
            _boostTimer = 0.25f;
            _boostSpeedMult = Mathf.Max(_boostSpeedMult, speedMultiplier);
            _boostRevMult = Mathf.Max(_boostRevMult, revenueMultiplier);
            _boostedOnLeg = true;
        }

        private void OnDestroy()
        {
            for (int i = 0; i < _trainCars.Count; i++)
            {
                if (_trainCars[i] != null)
                {
                    Destroy(_trainCars[i]);
                }
            }
            _trainCars.Clear();
        }

        private void Update()
        {
            if (_hyperloopCooldown > 0f) _hyperloopCooldown -= Time.deltaTime;

            if (_route == null || _config == null || GameManager.Instance == null || GameManager.Instance.IsTitleOpen)
            {
                return;
            }

            if (_boostTimer > 0f)
            {
                _boostTimer -= Time.deltaTime;
                if (_boostTimer <= 0f)
                {
                    _boostTimer = 0f;
                    _boostSpeedMult = 1f;
                    _boostRevMult = 1f;
                }
            }

            UpdateGreenWave();

            if (_waitTimer > 0f)
            {
                _waitTimer -= Time.deltaTime;
                return;
            }

            float routeLen = Mathf.Max(10f, _route.TotalLength);
            float speed = ComputeWorldSpeed();
            float deltaT = (speed * Time.deltaTime) / routeLen;

            if (_forwardDir)
            {
                _progressT += deltaT;
                if (_progressT >= 1f)
                {
                    _progressT = 1f;
                    ArriveAtHub(_route.HubB, _route.HubA);
                }
            }
            else
            {
                _progressT -= deltaT;
                if (_progressT <= 0f)
                {
                    _progressT = 0f;
                    ArriveAtHub(_route.HubA, _route.HubB);
                }
            }

            UpdatePoseImmediate();
            UpdateTierAnimations(speed);
            UpdateBoostEffects();
        }

        private float ComputeWorldSpeed()
        {
            if (_config == null || _route == null || GameManager.Instance == null) return 0f;

            float scale = _config.GetPhaseScale(_route.Phase);
            float baseSpeed = _tier switch
            {
                VehicleTier.Bicycle => 8.5f * scale,
                VehicleTier.EBike => 12.0f * scale,
                VehicleTier.Motorcycle => 17.0f * scale,
                VehicleTier.Truck => 14.0f * scale,
                VehicleTier.Trailer => 15.5f * scale,
                VehicleTier.Train => 22.0f * scale * (GameManager.Instance.HasKtxExpress ? 1.85f : 1f),
                VehicleTier.Ship => 12.5f * scale,
                VehicleTier.Plane => 29.0f * scale,
                VehicleTier.OrbitalRocket => 75.0f * scale,
                VehicleTier.MetroVan => 19.0f * scale,
                VehicleTier.MetroRail => 24.0f * scale,
                VehicleTier.IntlTrain => 26.0f * scale,
                VehicleTier.CoastalShip => 14.0f * scale,
                _ => 11.0f * scale
            };

            baseSpeed *= GameManager.Instance.GetVehicleSpeedMultiplier(_tier);
            // 내수 거점: 이 허브에 연결된 노선 +25% 속도
            baseSpeed *= Mathf.Max((float)_route.HubA.RouteSpeedMultiplier, (float)_route.HubB.RouteSpeedMultiplier);

            if (_route.Phase == GamePhase.City && GameManager.Instance.HasIgnoreTrafficLights)
            {
                baseSpeed *= 1.45f;
            }

            float feverMult = (FeverAndRushManager.Instance != null && FeverAndRushManager.Instance.IsFeverActive)
                ? _config.feverSpeedMultiplier
                : 1f;
            float boostMult = _boostTimer > 0f ? _boostSpeedMult : 1f;

            return baseSpeed * feverMult * boostMult;
        }

        private int GetCarryCapacityForTier()
        {
            int baseCap = _tier switch
            {
                VehicleTier.Bicycle => 1,
                VehicleTier.EBike => 2,
                VehicleTier.Motorcycle => 3,
                VehicleTier.Truck => 5,
                VehicleTier.Trailer => 7,
                VehicleTier.Train => 6 + GameManager.Instance.TrainCarCount * 2,
                VehicleTier.Ship => 12,
                VehicleTier.Plane => 8,
                VehicleTier.OrbitalRocket => 18,
                VehicleTier.MetroVan => 6,
                VehicleTier.MetroRail => 10,
                VehicleTier.IntlTrain => 14,
                VehicleTier.CoastalShip => 16,
                _ => 3
            };
            int cap = baseCap + GameManager.Instance.GetVehicleBonusCapacity(_tier);
            // C-2 물량 왕 / C-3 적재 각인
            cap = Mathf.Max(1, Mathf.RoundToInt(cap * (float)GameManager.Instance.VolumeMultiplier
                * (1f + (float)(_config.engravingCapacityPerLevel * GameManager.Instance.GetEngravingLevel(EngravingId.Capacity)))));
            return cap;
        }

        private void PickupFromHub(MacroHubNode hub)
        {
            if (hub == null)
            {
                _carriedParcels = 0;
                return;
            }

            int cap = GetCarryCapacityForTier();
            _carriedParcels = hub.TakeParcels(cap);
            _boostedOnLeg = _boostTimer > 0f;
            // 환적 거점: 도착 대기 -20%
            if (hub.WaitReduction > 0f)
            {
                _waitTimer = Mathf.Max(0f, _waitTimer - _waitTimer * hub.WaitReduction);
            }
        }

        /// <summary>
        /// 신호등 그린웨이브 해킹: 도시 노선에서 6초마다 2초간 차량이 2배속으로 질주한다.
        /// </summary>
        private void UpdateGreenWave()
        {
            if (_route.Phase != GamePhase.City || GameManager.Instance == null || !GameManager.Instance.HasTrafficHack)
            {
                return;
            }

            _greenWaveTimer -= Time.deltaTime;
            if (_greenWaveTimer > 0f || _waitTimer > 0f) return;

            _greenWaveTimer = 6f;
            _boostTimer = Mathf.Max(_boostTimer, 2f);
            _boostSpeedMult = Mathf.Max(_boostSpeedMult, 2f);
            _boostRevMult = Mathf.Max(_boostRevMult, 1.15f);
            _boostedOnLeg = true;
        }

        /// <summary>
        /// 도심 지하 하이퍼루프: 30% 확률로 이 구간을 0.2초 만에 직통 배송한다.
        /// </summary>
        private void TryHyperloopJump()
        {
            if (_route == null || GameManager.Instance == null || !GameManager.Instance.HasUndergroundHyperloop) return;
            if (_carriedParcels <= 0 || _hyperloopCooldown > 0f) return;
            if (Random.value >= 0.30f) return;

            _hyperloopCooldown = 6f;
            _progressT = _forwardDir ? 0.995f : 0.005f;
            VfxParticleManager.Instance?.PlayDeliveryBurst(
                transform.position,
                _config.boostedRouteLineColor,
                _config.GetPhaseScale(_route.Phase) * 0.6f,
                big: false);
        }

        private void ArriveAtHub(MacroHubNode arrivedHub, MacroHubNode prevHub)
        {
            if (_carriedParcels <= 0)
            {
                // 허브에 물량이 없어 빈 차로 도착: 정산 없이 곧바로 다음 구간 출발
                _forwardDir = !_forwardDir;
                _waitTimer = 0.12f;
                PickupFromHub(arrivedHub);
                return;
            }

            double baseReward = GameManager.Instance.GetPhaseBaseReward(_route.Phase)
                              * GameManager.Instance.GetVehicleRevenueMultiplier(_tier)
                              * GameManager.Instance.GetHubPriceMultiplier(arrivedHub.HubId);
            if (_tier == VehicleTier.Bicycle)
            {
                baseReward *= 0.45d;
            }
            else if (_tier == VehicleTier.Train && GameManager.Instance.HasKtxExpress)
            {
                baseReward *= 1.85d;
            }
            else if (_tier == VehicleTier.OrbitalRocket)
            {
                baseReward = _config.rocketBaseReward * GameManager.Instance.GlobalPriceMultiplier;
            }

            Vector3 popupPos = arrivedHub.HubPosition + Vector3.up * (2.2f * _config.GetPhaseScale(_route.Phase));
            bool boosted = IsBoosted || _boostedOnLeg;

            if (_tier == VehicleTier.OrbitalRocket)
            {
                VfxParticleManager.Instance?.PlayRocketImpact(arrivedHub.HubPosition, _config.GetPhaseScale(_route.Phase));
                ProceduralAudioManager.Instance?.PlayRocketLaunch();
                FloatingTextManager.Instance?.ShowCustomText(
                    popupPos + Vector3.up * (1.8f * _config.GetPhaseScale(_route.Phase)),
                    "ORBITAL DROP!",
                    _config.phase4GoldColor,
                    1.35f);
            }

            GameManager.Instance.RegisterDelivery(popupPos, _carriedParcels, baseReward, boosted, isGolden: false, _route.Phase);

            // Phase 2 논스톱 연쇄 드랍 스킬
            if (_route.Phase == GamePhase.City && GameManager.Instance.HasChainDrop && Random.value < 0.40f)
            {
                double bonus = baseReward * Mathf.Max(1, _carriedParcels / 2);
                GameManager.Instance.AddDirectMoney(bonus);
                FloatingTextManager.Instance?.ShowCustomText(
                    popupPos + new Vector3(1.5f, 1.5f, 0f) * _config.GetPhaseScale(_route.Phase),
                    $"연쇄 드랍 +{NumberFormatter.FormatMoney(bonus)}",
                    _config.phase2OrangeColor,
                    0.95f);
            }

            _forwardDir = !_forwardDir;
            bool skipWait = _route.Phase == GamePhase.National && GameManager.Instance.AutoConveyorLevel > 0;
            _waitTimer = skipWait ? 0f : 0.12f;
            PickupFromHub(arrivedHub);
            TryHyperloopJump();
        }

        private void UpdatePoseImmediate()
        {
            if (_tier == VehicleTier.OrbitalRocket)
            {
                UpdateRocketTrajectory();
                return;
            }

            float flightHeight = _tier == VehicleTier.Plane
                ? Mathf.Clamp(_route.TotalLength * 0.16f, 22f, 145f)
                : 0f;

            float evalT = _progressT;
            _route.Evaluate(evalT, flightHeight, out Vector3 worldPos, out Vector3 forward, out Vector3 groundPos);
            if (!_forwardDir) forward = -forward;

            transform.position = worldPos;
            if (forward.sqrMagnitude > 0.0001f)
            {
                transform.rotation = Quaternion.LookRotation(forward, Vector3.up);
            }

            if (_rig?.GroundShadow != null)
            {
                _rig.GroundShadow.position = groundPos + Vector3.up * 0.12f;
                _rig.GroundShadow.rotation = Quaternion.Euler(90f, 0f, 0f);
            }

            if (_tier == VehicleTier.Train)
            {
                RecordAndPositionTrainCars(worldPos);
            }
        }

        private void UpdateRocketTrajectory()
        {
            float legT = _forwardDir ? _progressT : (1f - _progressT);
            Vector3 pA = _route.HubA.HubPosition;
            Vector3 pB = _route.HubB.HubPosition;
            Vector3 start = _forwardDir ? pA : pB;
            Vector3 end = _forwardDir ? pB : pA;

            float orbitHeight = 230f;
            Vector3 pos;
            Vector3 upDir = Vector3.up;

            if (legT < 0.25f)
            {
                float k = legT / 0.25f;
                pos = start + Vector3.up * (orbitHeight * (k * k));
                upDir = Vector3.up;
            }
            else if (legT < 0.75f)
            {
                float k = (legT - 0.25f) / 0.50f;
                pos = Vector3.Lerp(start, end, k) + Vector3.up * (orbitHeight + Mathf.Sin(k * Mathf.PI) * 70f);
                Vector3 horiz = (end - start).normalized;
                upDir = Vector3.Slerp(horiz, Vector3.down, k).normalized;
            }
            else
            {
                float k = (legT - 0.75f) / 0.25f;
                pos = end + Vector3.up * (orbitHeight * (1f - k * k));
                upDir = Vector3.down;
            }

            transform.position = pos;
            transform.rotation = Quaternion.FromToRotation(Vector3.up, upDir);

            if (_rig?.FlameCone != null)
            {
                float flicker = 0.85f + Mathf.Sin(Time.time * 45f) * 0.25f;
                _rig.FlameCone.localScale = new Vector3(0.55f, 1.45f * flicker, 0.55f);
            }
        }

        private void RecordAndPositionTrainCars(Vector3 locoPos)
        {
            if (_breadCrumbs.Count == 0 || Vector3.Distance(_breadCrumbs[0], locoPos) > 1.2f)
            {
                _breadCrumbs.Insert(0, locoPos);
                if (_breadCrumbs.Count > 120)
                {
                    _breadCrumbs.RemoveAt(_breadCrumbs.Count - 1);
                }
            }

            float spacing = 2.8f * _config.GetPhaseScale(_route.Phase);
            for (int c = 0; c < _trainCars.Count; c++)
            {
                GameObject car = _trainCars[c];
                if (car == null) continue;
                bool visible = transform.parent != null && transform.parent.gameObject.activeInHierarchy;
                if (car.activeSelf != visible) car.SetActive(visible);

                float targetDist = spacing * (c + 1);
                Vector3 pos = SampleBreadCrumb(targetDist, out Vector3 dir);
                car.transform.position = pos;
                if (dir.sqrMagnitude > 0.001f)
                {
                    car.transform.rotation = Quaternion.LookRotation(dir, Vector3.up);
                }
            }
        }

        private Vector3 SampleBreadCrumb(float targetDist, out Vector3 forwardDir)
        {
            forwardDir = transform.forward;
            if (_breadCrumbs.Count < 2)
            {
                return transform.position - transform.forward * targetDist;
            }

            float accum = 0f;
            for (int i = 0; i < _breadCrumbs.Count - 1; i++)
            {
                Vector3 a = _breadCrumbs[i];
                Vector3 b = _breadCrumbs[i + 1];
                float seg = Vector3.Distance(a, b);
                if (accum + seg >= targetDist && seg > 0.001f)
                {
                    float frac = (targetDist - accum) / seg;
                    forwardDir = (a - b).normalized;
                    return Vector3.Lerp(a, b, frac);
                }
                accum += seg;
            }

            Vector3 tail = _breadCrumbs[_breadCrumbs.Count - 1];
            Vector3 prev = _breadCrumbs[_breadCrumbs.Count - 2];
            forwardDir = (prev - tail).normalized;
            return tail;
        }

        private void UpdateTierAnimations(float speed)
        {
            if (_rig == null) return;

            for (int i = 0; i < _rig.SpinningWheels.Count; i++)
            {
                _rig.SpinningWheels[i].Rotate(speed * 35f * Time.deltaTime, 0f, 0f, Space.Self);
            }

            // 트럭 보조 드론 편대 비행
            if (_tier == VehicleTier.Truck && _rig.Drones.Count > 0)
            {
                bool dronesEnabled = GameManager.Instance.HasDroneAssist;
                for (int d = 0; d < _rig.Drones.Count; d++)
                {
                    if (_rig.Drones[d].gameObject.activeSelf != dronesEnabled)
                    {
                        _rig.Drones[d].gameObject.SetActive(dronesEnabled);
                    }

                    if (dronesEnabled)
                    {
                        float t = Time.time * 3.2f + d * Mathf.PI;
                        _rig.Drones[d].localPosition = new Vector3(Mathf.Cos(t) * 1.15f, 1.65f + Mathf.Sin(t * 2f) * 0.25f, Mathf.Sin(t) * 0.85f);
                        _rig.DroneRotors[d].Rotate(0f, 900f * Time.deltaTime, 0f, Space.Self);
                    }
                }

                if (dronesEnabled)
                {
                    _droneAssistTimer += Time.deltaTime;
                    if (_droneAssistTimer >= 2.8f)
                    {
                        _droneAssistTimer = 0f;
                        double droneReward = GameManager.Instance.GetPhaseBaseReward(_route.Phase) * 1.25d;
                        GameManager.Instance.RegisterDelivery(
                            transform.position + Vector3.up * 3f,
                            1,
                            droneReward,
                            IsBoosted,
                            isGolden: false,
                            _route.Phase,
                            playAudio: false);
                    }
                }
            }
        }

        private void UpdateBoostEffects()
        {
            bool ktx = _tier == VehicleTier.Train && GameManager.Instance.HasKtxExpress;
            bool showTrail = IsBoosted || ktx || _tier == VehicleTier.Plane || _tier == VehicleTier.OrbitalRocket;

            if (_trail != null)
            {
                _trail.emitting = showTrail;
                if (ktx && !IsBoosted)
                {
                    _trail.startColor = _config.phase3RedColor;
                }
                else
                {
                    _trail.startColor = _config.boostedRouteLineColor;
                }
            }

            if (_boostRing != null)
            {
                bool showRing = IsBoosted && _tier != VehicleTier.OrbitalRocket;
                if (_boostRing.gameObject.activeSelf != showRing)
                {
                    _boostRing.gameObject.SetActive(showRing);
                }
            }
        }

        private void BuildTrail(float phaseScale)
        {
            var tGo = new GameObject("AgentTrail");
            tGo.transform.SetParent(transform, false);
            tGo.transform.localPosition = new Vector3(0f, 0.35f * phaseScale, 0f);
            _trail = tGo.AddComponent<TrailRenderer>();
            _trail.time = _tier == VehicleTier.Plane ? 0.85f : 0.38f;
            _trail.startWidth = 0.42f * phaseScale;
            _trail.endWidth = 0.04f * phaseScale;
            _trail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _trail.receiveShadows = false;
            _trail.material = ProceduralVisuals.CreateEmissiveMaterial(_config.boostedRouteLineColor, _config.boostedRouteLineColor, 1.8f);
            _trail.endColor = new Color(_config.boostedRouteLineColor.r, _config.boostedRouteLineColor.g, _config.boostedRouteLineColor.b, 0f);
            _trail.emitting = false;
        }

        private void BuildBoostRing(float phaseScale)
        {
            Texture2D ringTex = ProceduralVisuals.CreateSoftRingTexture(128, 0.72f, 0.94f, 0.22f);
            var ringGo = GameObject.CreatePrimitive(PrimitiveType.Quad);
            ringGo.name = "MacroBoostRing";
            ringGo.transform.SetParent(transform, false);
            ringGo.transform.localPosition = new Vector3(0f, 0.12f * phaseScale, 0f);
            ringGo.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            ringGo.transform.localScale = Vector3.one * (2.6f * phaseScale);
            Destroy(ringGo.GetComponent<Collider>());
            ringGo.GetComponent<MeshRenderer>().sharedMaterial = ProceduralVisuals.CreateSpriteMaterial(_config.boostedRouteLineColor, ringTex);
            _boostRing = ringGo.transform;
            ringGo.SetActive(false);
        }

        private static float GetModelScaleForTier(VehicleTier tier, float phaseScale)
        {
            return tier switch
            {
                VehicleTier.Bicycle => phaseScale * 1.05f,
                VehicleTier.EBike => phaseScale * 1.15f,
                VehicleTier.Motorcycle => phaseScale * 1.25f,
                VehicleTier.Truck => phaseScale * 1.35f,
                VehicleTier.Trailer => phaseScale * 1.25f,
                VehicleTier.Train => phaseScale * 1.35f,
                VehicleTier.Ship => phaseScale * 1.45f,
                VehicleTier.Plane => phaseScale * 1.55f,
                VehicleTier.OrbitalRocket => phaseScale * 1.95f,
                VehicleTier.MetroVan => phaseScale * 1.30f,
                VehicleTier.MetroRail => phaseScale * 1.35f,
                VehicleTier.IntlTrain => phaseScale * 1.40f,
                VehicleTier.CoastalShip => phaseScale * 1.45f,
                _ => phaseScale
            };
        }
    }
}
