using System.Collections.Generic;
using OneSecondDelivery.Core;
using OneSecondDelivery.Interaction;
using OneSecondDelivery.Map;
using OneSecondDelivery.Visuals;
using UnityEngine;

namespace OneSecondDelivery.Courier
{
    /// <summary>
    /// Phase 1(동네) 도보/자전거 배달원 에이전트. VehicleMeshFactory 기반 미니어처 모델과 커서 오라·피버 연동.
    /// </summary>
    public sealed class CourierAgent : MonoBehaviour
    {
        public enum AgentState
        {
            Idle,
            MovingToShop,
            Loading,
            MovingToDestination
        }

        private readonly List<Vector3> _waypoints = new List<Vector3>(16);
        private readonly List<GameObject> _carriedMiniBoxes = new List<GameObject>();

        private CourierManager _manager;
        private GameConfig _config;

        private VehicleRigHandles _walkRig;
        private VehicleRigHandles _bicycleRig;
        private Transform _parcelAnchor;

        private LineRenderer _routeLine;
        private TrailRenderer _boostTrail;
        private Transform _boostRing;
        private MeshRenderer _boostRingRenderer;

        private AgentState _state = AgentState.Idle;
        private int _waypointIndex;
        private ShopNode _targetShop;
        private DestinationNode _targetDestination;

        private int _carriedParcels;
        private int _inFlightParcels;
        private float _loadCooldownTimer;
        private float _idleWaitTimer;

        private float _boostGraceTimer;
        private float _boostSpeedMult = 1f;
        private bool _wasEverBoostedOnTrip;
        private float _deliveryTimer;
        private float _deliveryTimeLimit;
        private float _tripStartTime;
        private bool _isBicycle;
        private float _animPhase;

        public AgentState State => _state;
        public bool IsBoosted => _boostGraceTimer > 0f || (FeverAndRushManager.Instance != null && FeverAndRushManager.Instance.IsFeverActive);

        public static CourierAgent Create(Transform parent, CourierManager manager, GameConfig config)
        {
            var go = new GameObject("CourierAgent");
            if (parent != null)
            {
                go.transform.SetParent(parent, false);
            }

            var agent = go.AddComponent<CourierAgent>();
            agent.Initialize(manager, config);
            return agent;
        }

        private void Initialize(CourierManager manager, GameConfig config)
        {
            _manager = manager;
            _config = config;

            _walkRig = VehicleMeshFactory.BuildVehicle(VehicleTier.Walk, transform, config);
            _bicycleRig = VehicleMeshFactory.BuildVehicle(VehicleTier.Bicycle, transform, config);
            BuildCarriedMiniBoxes();
            BuildRouteLine();
            BuildBoostEffects();

            SetBicycleMode(GameManager.Instance != null && GameManager.Instance.IsBicycleUnlocked);
            RefreshCarriedVisuals();
        }

        public void SpawnAt(Vector3 position, bool isBicycle)
        {
            position.y = 0f;
            transform.position = position;
            transform.rotation = Quaternion.identity;

            _state = AgentState.Idle;
            _waypoints.Clear();
            _waypointIndex = 0;
            _targetShop = null;
            ReleaseDestinationReservation();

            _carriedParcels = 0;
            _inFlightParcels = 0;
            _loadCooldownTimer = 0f;
            _idleWaitTimer = 0.08f;
            _boostGraceTimer = 0f;
            _wasEverBoostedOnTrip = false;

            SetBicycleMode(isBicycle);
            RefreshCarriedVisuals();
            UpdateBoostVisuals();
            UpdateRouteLine();
        }

        private void OnDisable()
        {
            ReleaseDestinationReservation();
        }

        public void SetBicycleMode(bool enabled)
        {
            _isBicycle = enabled;
            if (_walkRig?.Root != null) _walkRig.Root.SetActive(!enabled);
            if (_bicycleRig?.Root != null) _bicycleRig.Root.SetActive(enabled);

            if (_parcelAnchor != null)
            {
                _parcelAnchor.localPosition = enabled
                    ? new Vector3(0f, 1.05f, -0.34f)
                    : new Vector3(0f, 1.02f, -0.26f);
            }
        }

        public void OnShortcutUnlocked()
        {
            if (_state == AgentState.MovingToShop && _targetShop != null)
            {
                BuildPathTo(_targetShop.RoadAnchorPosition);
            }
            else if (_state == AgentState.MovingToDestination && _targetDestination != null)
            {
                BuildPathTo(_targetDestination.RoadAnchorPosition);
            }
        }

        public void ApplyAuraBoost(float speedMultiplier)
        {
            _boostGraceTimer = 0.22f;
            _boostSpeedMult = Mathf.Max(1f, speedMultiplier);

            if (_state == AgentState.MovingToDestination || _carriedParcels > 0 || _inFlightParcels > 0)
            {
                _wasEverBoostedOnTrip = true;
            }
        }

        public bool CanAcceptSweepParcel()
        {
            int maxSweepCap = (GameManager.Instance != null ? GameManager.Instance.CarryCapacity : 1) + 3;
            return (_carriedParcels + _inFlightParcels) < maxSweepCap;
        }

        public bool TryAcceptSweepParcel(ShopNode shop)
        {
            if (shop == null || !CanAcceptSweepParcel()) return false;

            Vector3 localOffset = _parcelAnchor != null ? _parcelAnchor.localPosition : new Vector3(0f, 1.0f, -0.25f);
            _inFlightParcels++;
            _wasEverBoostedOnTrip = true;
            _boostGraceTimer = Mathf.Max(_boostGraceTimer, 0.45f);

            bool popped = shop.TryPopParcel(transform, localOffset, () =>
            {
                _inFlightParcels = Mathf.Max(0, _inFlightParcels - 1);
                _carriedParcels++;
                RefreshCarriedVisuals();

                if ((_state == AgentState.Idle || _state == AgentState.MovingToShop) && _carriedParcels > 0)
                {
                    BeginDeliveryTrip(shop);
                }
            });

            if (!popped)
            {
                _inFlightParcels = Mathf.Max(0, _inFlightParcels - 1);
                return false;
            }
            return true;
        }

        private void Update()
        {
            if (_manager == null || _config == null || GameManager.Instance == null)
            {
                return;
            }

            if (_boostGraceTimer > 0f)
            {
                _boostGraceTimer -= Time.deltaTime;
                if (_boostGraceTimer <= 0f)
                {
                    _boostGraceTimer = 0f;
                    _boostSpeedMult = 1f;
                }
            }

            switch (_state)
            {
                case AgentState.Idle:
                    UpdateIdle();
                    break;
                case AgentState.MovingToShop:
                    UpdateMovingToShop();
                    break;
                case AgentState.Loading:
                    UpdateLoading();
                    break;
                case AgentState.MovingToDestination:
                    UpdateMovingToDestination();
                    break;
            }

            UpdateBoostVisuals();
            UpdateRouteLine();
            UpdateMotionBounce();
        }

        private void UpdateMotionBounce()
        {
            bool moving = _state == AgentState.MovingToShop || _state == AgentState.MovingToDestination;
            Transform rig = (_isBicycle ? _bicycleRig?.Root : _walkRig?.Root)?.transform;
            if (rig == null) return;
            if (!moving)
            {
                rig.localPosition = Vector3.Lerp(rig.localPosition, Vector3.zero, Time.deltaTime * 12f);
                rig.localRotation = Quaternion.Slerp(rig.localRotation, Quaternion.identity, Time.deltaTime * 12f);
                return;
            }
            float freq = _boostGraceTimer > 0f ? 18f : 11f;
            float amp = _isBicycle ? 0.035f : 0.07f;
            float bob = Mathf.Abs(Mathf.Sin(Time.time * freq)) * amp;
            float tilt = _boostGraceTimer > 0f ? 11f : 4f;
            rig.localPosition = new Vector3(0f, bob, 0f);
            rig.localRotation = Quaternion.Euler(tilt, 0f, Mathf.Sin(Time.time * freq * 0.5f) * 2.5f);
        }

        private void UpdateIdle()
        {
            _idleWaitTimer -= Time.deltaTime;
            if (_idleWaitTimer > 0f) return;

            if (_carriedParcels > 0)
            {
                BeginDeliveryTrip(_targetShop);
                return;
            }

            ShopNode bestShop = _manager.FindBestShopFor(transform.position);
            if (bestShop != null)
            {
                _targetShop = bestShop;
                BuildPathTo(bestShop.RoadAnchorPosition);
                _state = AgentState.MovingToShop;
            }
            else
            {
                _idleWaitTimer = 0.25f;
            }
        }

        private void UpdateMovingToShop()
        {
            if (_targetShop == null)
            {
                _state = AgentState.Idle;
                return;
            }

            if (!_targetShop.HasWaitingParcels)
            {
                ShopNode better = _manager.FindBestShopFor(transform.position);
                if (better != null && better != _targetShop && better.HasWaitingParcels)
                {
                    _targetShop = better;
                    BuildPathTo(better.RoadAnchorPosition);
                }
            }

            if (MoveAlongPath())
            {
                _state = AgentState.Loading;
                _loadCooldownTimer = 0f;
            }
        }

        private void UpdateLoading()
        {
            if (_targetShop == null)
            {
                _state = AgentState.Idle;
                return;
            }

            int capacity = GameManager.Instance.CarryCapacity;
            if (_loadCooldownTimer > 0f)
            {
                _loadCooldownTimer -= Time.deltaTime * (IsBoosted ? 2f : 1f);
                return;
            }

            if (_carriedParcels + _inFlightParcels < capacity && _targetShop.HasWaitingParcels)
            {
                Vector3 localOffset = _parcelAnchor != null ? _parcelAnchor.localPosition : new Vector3(0f, 1.0f, -0.25f);
                _inFlightParcels++;
                if (_targetShop.TryPopParcel(transform, localOffset, () =>
                    {
                        _inFlightParcels = Mathf.Max(0, _inFlightParcels - 1);
                        _carriedParcels++;
                        RefreshCarriedVisuals();
                    }))
                {
                    _loadCooldownTimer = _config.loadDurationPerBox * 0.7f;
                    return;
                }
                else
                {
                    _inFlightParcels = Mathf.Max(0, _inFlightParcels - 1);
                }
            }

            if (_inFlightParcels > 0) return;

            if (_carriedParcels > 0)
            {
                BeginDeliveryTrip(_targetShop);
            }
            else
            {
                ShopNode otherShop = _manager.FindBestShopFor(transform.position);
                if (otherShop != null && otherShop != _targetShop && otherShop.HasWaitingParcels)
                {
                    _targetShop = otherShop;
                    BuildPathTo(otherShop.RoadAnchorPosition);
                    _state = AgentState.MovingToShop;
                }
                else
                {
                    _loadCooldownTimer = 0.2f;
                }
            }
        }

        private void BeginDeliveryTrip(ShopNode fromShop)
        {
            ReleaseDestinationReservation();
            _targetDestination = _manager.PickDestination(fromShop);
            if (_targetDestination == null)
            {
                _state = AgentState.Idle;
                _idleWaitTimer = 0.25f;
                return;
            }

            _targetDestination.AddReservation();
            _wasEverBoostedOnTrip = _boostGraceTimer > 0f;
            BuildPathTo(_targetDestination.RoadAnchorPosition);

            // 거리 기반 칼배달 목표 제한시간 계산 (도보 기준 시간의 1.25배)
            float pathDist = 0f;
            for (int i = 0; i < _waypoints.Count - 1; i++)
            {
                pathDist += Vector3.Distance(_waypoints[i], _waypoints[i + 1]);
            }
            float baseSpd = Mathf.Max(0.5f, _config != null ? _config.walkSpeed : 2.5f);
            _deliveryTimeLimit = Mathf.Max(6f, (pathDist / baseSpd) * 1.25f);
            _deliveryTimer = _deliveryTimeLimit;
            _tripStartTime = Time.time;

            if (Feedback.FloatingTextManager.Instance != null)
            {
                Feedback.FloatingTextManager.Instance.ShowCustomText(
                    transform.position + Vector3.up * 1.5f,
                    $"배달 시작! ({Mathf.CeilToInt(_deliveryTimeLimit)}초 내 칼배달)",
                    new Color(0.2f, 0.9f, 1f, 1f),
                    1.05f
                );
            }

            _state = AgentState.MovingToDestination;
        }

        private void UpdateMovingToDestination()
        {
            if (_targetDestination == null)
            {
                _state = AgentState.Idle;
                return;
            }

            _deliveryTimer -= Time.deltaTime;

            if (!MoveAlongPath()) return;

            Vector3 popupPos = _targetDestination.VisualCenter + new Vector3(0f, 0.9f, 0f);
            int deliveredCount = Mathf.Max(1, _carriedParcels);
            bool boosted = _boostGraceTimer > 0f || _wasEverBoostedOnTrip;

            _targetDestination.PlayDeliveryPulse();
            ReleaseDestinationReservation();

            _carriedParcels = 0;
            _wasEverBoostedOnTrip = false;
            RefreshCarriedVisuals();

            double baseReward = GameManager.Instance.GetPhaseBaseReward(GamePhase.Neighborhood);
            GameManager.Instance.RegisterDelivery(popupPos, deliveredCount, baseReward, boosted, isGolden: false, GamePhase.Neighborhood);

            // 제한시간 내 배달 여부에 따른 칼배달 팁 보너스 (+50%) 및 평가
            bool onTime = _deliveryTimer > 0f;
            if (onTime)
            {
                double tipReward = System.Math.Max(1d, System.Math.Round(baseReward * 0.5d * deliveredCount));
                GameManager.Instance.AddDirectMoney(tipReward);

                if (Feedback.FloatingTextManager.Instance != null)
                {
                    Feedback.FloatingTextManager.Instance.ShowCustomText(
                        popupPos + new Vector3(0f, 1.3f, 0f),
                        $"칼배달 성공! (+팁 {NumberFormatter.FormatMoney(tipReward)}) ★★★★★",
                        new Color(1f, 0.84f, 0.22f, 1f),
                        1.25f
                    );
                }
                if (Feedback.ProceduralAudioManager.Instance != null)
                {
                    Feedback.ProceduralAudioManager.Instance.PlayBicycleBell();
                }
            }
            else
            {
                if (Feedback.FloatingTextManager.Instance != null)
                {
                    Feedback.FloatingTextManager.Instance.ShowCustomText(
                        popupPos + new Vector3(0f, 1.3f, 0f),
                        "시간 초과... (기본 요금만 정산)",
                        new Color(0.82f, 0.82f, 0.85f, 1f),
                        0.95f
                    );
                }
            }

            // 다음 연계 콜 즉시 탐색 & 자동 배차 (콜 흐름 연계)
            ShopNode nextShop = _manager.FindBestShopFor(transform.position);
            if (nextShop != null && nextShop.HasWaitingParcels)
            {
                _targetShop = nextShop;
                BuildPathTo(nextShop.RoadAnchorPosition);
                _state = AgentState.MovingToShop;

                if (Feedback.FloatingTextManager.Instance != null)
                {
                    Feedback.FloatingTextManager.Instance.ShowCustomText(
                        transform.position + Vector3.up * 1.8f,
                        $"★ 연계 콜 배차: [{nextShop.DisplayName}]!",
                        new Color(0.35f, 1f, 0.45f, 1f),
                        1.2f
                    );
                }
                return;
            }

            _state = AgentState.Idle;
            _idleWaitTimer = 0.04f;
        }

        private void BuildPathTo(Vector3 destination)
        {
            bool ignoreRoads = GameManager.Instance != null && GameManager.Instance.IsShortcutUnlocked;
            List<Vector3> path = _manager.Map.Graph.FindPath(transform.position, destination, ignoreRoads);
            _waypoints.Clear();
            for (int i = 0; i < path.Count; i++)
            {
                _waypoints.Add(path[i]);
            }
            _waypointIndex = _waypoints.Count > 1 ? 1 : 0;
        }

        private bool MoveAlongPath()
        {
            if (_waypoints.Count == 0 || _waypointIndex >= _waypoints.Count) return true;

            float baseSpeed = GameManager.Instance != null ? GameManager.Instance.CurrentNeighborhoodMoveSpeed : _config.walkSpeed;
            float feverSpeed = (FeverAndRushManager.Instance != null && FeverAndRushManager.Instance.IsFeverActive)
                ? _config.feverSpeedMultiplier
                : 1f;
            float speed = baseSpeed * (_boostGraceTimer > 0f ? _boostSpeedMult : 1f) * feverSpeed;

            float remainingMove = speed * Time.deltaTime;
            bool moved = false;

            while (remainingMove > 0f && _waypointIndex < _waypoints.Count)
            {
                Vector3 currentPos = transform.position;
                Vector3 targetPos = _waypoints[_waypointIndex];
                targetPos.y = 0f;

                Vector3 delta = targetPos - currentPos;
                delta.y = 0f;
                float dist = delta.magnitude;

                if (dist <= 0.04f)
                {
                    transform.position = targetPos;
                    _waypointIndex++;
                    continue;
                }

                moved = true;
                Vector3 dir = delta / dist;
                Quaternion targetRot = Quaternion.LookRotation(dir, Vector3.up);
                transform.rotation = Quaternion.Slerp(transform.rotation, targetRot, Mathf.Clamp01(Time.deltaTime * 16f));

                if (dist <= remainingMove)
                {
                    transform.position = targetPos;
                    remainingMove -= dist;
                    _waypointIndex++;
                }
                else
                {
                    transform.position = currentPos + dir * remainingMove;
                    remainingMove = 0f;
                }
            }

            if (moved) AnimateLocomotion(speed);
            return _waypointIndex >= _waypoints.Count;
        }

        private void AnimateLocomotion(float speed)
        {
            _animPhase += Time.deltaTime * speed * (_isBicycle ? 4.2f : 5.5f);

            if (!_isBicycle && _walkRig?.BodyPivot != null)
            {
                float bob = Mathf.Abs(Mathf.Sin(_animPhase)) * 0.12f;
                float tilt = Mathf.Sin(_animPhase) * 6.5f;
                _walkRig.BodyPivot.localPosition = new Vector3(0f, bob, 0f);
                _walkRig.BodyPivot.localRotation = Quaternion.Euler(0f, 0f, tilt);
            }
            else if (_isBicycle && _bicycleRig != null)
            {
                if (_bicycleRig.BodyPivot != null)
                {
                    _bicycleRig.BodyPivot.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(_animPhase * 0.6f) * 4f);
                }

                float wheelSpin = speed * 210f * Time.deltaTime;
                for (int i = 0; i < _bicycleRig.SpinningWheels.Count; i++)
                {
                    _bicycleRig.SpinningWheels[i].Rotate(wheelSpin, 0f, 0f, Space.Self);
                }
            }
        }

        private void ReleaseDestinationReservation()
        {
            if (_targetDestination != null)
            {
                _targetDestination.RemoveReservation();
                _targetDestination = null;
            }
        }

        private void RefreshCarriedVisuals()
        {
            for (int i = 0; i < _carriedMiniBoxes.Count; i++)
            {
                _carriedMiniBoxes[i].SetActive(i < _carriedParcels);
            }
        }

        private void UpdateBoostVisuals()
        {
            bool boosted = IsBoosted;

            if (_boostTrail != null)
            {
                _boostTrail.emitting = boosted && (_state == AgentState.MovingToShop || _state == AgentState.MovingToDestination);
            }

            if (_boostRing != null)
            {
                if (_boostRing.gameObject.activeSelf != boosted)
                {
                    _boostRing.gameObject.SetActive(boosted);
                }
                if (boosted)
                {
                    float pulse = 1.55f + Mathf.Sin(Time.time * 12f) * 0.16f;
                    _boostRing.localScale = new Vector3(pulse, pulse, 1f);
                }
            }
        }

        private void UpdateRouteLine()
        {
            if (_routeLine == null) return;

            bool showLine = _state == AgentState.MovingToDestination && _targetDestination != null;
            if (_routeLine.enabled != showLine)
            {
                _routeLine.enabled = showLine;
            }

            if (!showLine) return;

            int remaining = Mathf.Max(0, _waypoints.Count - _waypointIndex);
            _routeLine.positionCount = 1 + remaining + 1;

            Vector3 startPos = transform.position;
            startPos.y = 0.08f;
            _routeLine.SetPosition(0, startPos);

            int idx = 1;
            for (int i = _waypointIndex; i < _waypoints.Count; i++)
            {
                Vector3 pt = _waypoints[i];
                pt.y = 0.08f;
                _routeLine.SetPosition(idx++, pt);
            }

            Vector3 destPos = _targetDestination.VisualCenter;
            destPos.y = 0.08f;
            _routeLine.SetPosition(idx, destPos);

            bool fever = FeverAndRushManager.Instance != null && FeverAndRushManager.Instance.IsFeverActive;
            Color lineColor = (IsBoosted || fever) ? _config.boostedRouteLineColor : _config.routeLineColor;
            _routeLine.startColor = lineColor;
            _routeLine.endColor = lineColor;
            _routeLine.widthMultiplier = IsBoosted ? 0.30f : 0.22f;
        }

        private void BuildCarriedMiniBoxes()
        {
            var anchor = new GameObject("ParcelAnchor");
            anchor.transform.SetParent(transform, false);
            anchor.transform.localPosition = new Vector3(0f, 1.02f, -0.26f);
            _parcelAnchor = anchor.transform;

            Material boxMat = ProceduralVisuals.CreateLitMaterial(_config.parcelBoxColor, 0.12f);
            for (int i = 0; i < 12; i++)
            {
                var box = GameObject.CreatePrimitive(PrimitiveType.Cube);
                box.name = $"CarriedBox_{i}";
                box.transform.SetParent(anchor.transform, false);
                box.transform.localPosition = new Vector3(((i % 2) - 0.5f) * 0.18f, (i / 2) * 0.16f, 0f);
                box.transform.localScale = new Vector3(0.22f, 0.14f, 0.22f);
                Destroy(box.GetComponent<Collider>());
                box.GetComponent<MeshRenderer>().sharedMaterial = boxMat;
                box.SetActive(false);
                _carriedMiniBoxes.Add(box);
            }
        }

        private void BuildRouteLine()
        {
            var lineGo = new GameObject("RouteLine");
            lineGo.transform.SetParent(transform, false);
            _routeLine = lineGo.AddComponent<LineRenderer>();
            _routeLine.useWorldSpace = true;
            _routeLine.numCapVertices = 4;
            _routeLine.numCornerVertices = 4;
            _routeLine.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _routeLine.receiveShadows = false;
            _routeLine.material = ProceduralVisuals.CreateEmissiveMaterial(_config.routeLineColor, _config.routeLineColor, 1.1f);
            _routeLine.enabled = false;
        }

        private void BuildBoostEffects()
        {
            var trailGo = new GameObject("BoostTrail");
            trailGo.transform.SetParent(transform, false);
            trailGo.transform.localPosition = new Vector3(0f, 0.35f, -0.2f);
            _boostTrail = trailGo.AddComponent<TrailRenderer>();
            _boostTrail.time = 0.32f;
            _boostTrail.startWidth = 0.34f;
            _boostTrail.endWidth = 0.04f;
            _boostTrail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _boostTrail.receiveShadows = false;
            _boostTrail.material = ProceduralVisuals.CreateEmissiveMaterial(_config.boostedRouteLineColor, _config.boostedRouteLineColor, 1.8f);
            _boostTrail.startColor = new Color(_config.boostedRouteLineColor.r, _config.boostedRouteLineColor.g, _config.boostedRouteLineColor.b, 0.90f);
            _boostTrail.endColor = new Color(_config.mintPrimaryColor.r, _config.mintPrimaryColor.g, _config.mintPrimaryColor.b, 0f);
            _boostTrail.emitting = false;

            Texture2D ringTex = ProceduralVisuals.CreateSoftRingTexture(128, 0.72f, 0.94f, 0.22f);
            var ringGo = GameObject.CreatePrimitive(PrimitiveType.Quad);
            ringGo.name = "BoostAuraRing";
            ringGo.transform.SetParent(transform, false);
            ringGo.transform.localPosition = new Vector3(0f, 0.05f, 0f);
            ringGo.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            Destroy(ringGo.GetComponent<Collider>());
            _boostRingRenderer = ringGo.GetComponent<MeshRenderer>();
            _boostRingRenderer.material = ProceduralVisuals.CreateSpriteMaterial(_config.boostedRouteLineColor, ringTex);
            _boostRing = ringGo.transform;
            ringGo.SetActive(false);
        }
    }
}
