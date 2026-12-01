using System.Collections.Generic;
using OneSecondDelivery.Core;
using OneSecondDelivery.Feedback;
using OneSecondDelivery.Interaction;
using OneSecondDelivery.Map;
using UnityEngine;

namespace OneSecondDelivery.Courier
{
    /// <summary>
    /// Phase 2~6(도시·수도권·전국·대륙·세계) 노선 건설, 마우스 드래그 노선 연결, 매크로 운송 에이전트 스폰 및 비가시 Phase 패시브 DPS 계산을 총괄한다.
    /// </summary>
    public sealed class RouteNetworkController : MonoBehaviour
    {
        public static RouteNetworkController Instance { get; private set; }

        private sealed class PhaseNetwork
        {
            public GamePhase Phase;
            public Transform Root;
            public readonly List<RouteLineVisual> Routes = new List<RouteLineVisual>();
            public readonly List<MacroTransportAgent> Agents = new List<MacroTransportAgent>();
            public bool StarterBuilt;
        }

        private readonly Dictionary<GamePhase, PhaseNetwork> _networks = new Dictionary<GamePhase, PhaseNetwork>();
        private readonly Plane _groundPlane = new Plane(Vector3.up, Vector3.zero);

        private GameConfig _config;
        private WorldPhaseMapController _map;
        private Camera _camera;

        // 마우스 드래그 노선 연결용 상태
        private MacroHubNode _dragStartHub;
        private MacroHubNode _dragHoverTargetHub;
        private LineRenderer _dragPreviewLine;
        private bool _isDraggingRoute;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
        }

        public void Initialize(GameConfig config, WorldPhaseMapController map, Camera targetCamera)
        {
            _config = config;
            _map = map;
            _camera = targetCamera != null ? targetCamera : Camera.main;

            ClearAllNetworks();
            BuildDragPreviewLine();

            if (GameManager.Instance != null)
            {
                GameManager.Instance.OnPhaseUnlocked -= HandlePhaseUnlocked;
                GameManager.Instance.OnPhaseUnlocked += HandlePhaseUnlocked;
                GameManager.Instance.OnSkillPurchased -= HandleSkillPurchased;
                GameManager.Instance.OnSkillPurchased += HandleSkillPurchased;
                GameManager.Instance.OnViewingPhaseChanged -= HandleViewingPhaseChanged;
                GameManager.Instance.OnViewingPhaseChanged += HandleViewingPhaseChanged;
                GameManager.Instance.OnGameReset -= HandleGameReset;
                GameManager.Instance.OnGameReset += HandleGameReset;
            }
        }

        private void OnDestroy()
        {
            if (GameManager.Instance != null)
            {
                GameManager.Instance.OnPhaseUnlocked -= HandlePhaseUnlocked;
                GameManager.Instance.OnSkillPurchased -= HandleSkillPurchased;
                GameManager.Instance.OnViewingPhaseChanged -= HandleViewingPhaseChanged;
                GameManager.Instance.OnGameReset -= HandleGameReset;
            }
        }

        public IReadOnlyList<MacroTransportAgent> GetAgentsInPhase(GamePhase phase)
        {
            return _networks.TryGetValue(phase, out PhaseNetwork net)
                ? net.Agents
                : (IReadOnlyList<MacroTransportAgent>)System.Array.Empty<MacroTransportAgent>();
        }

        public int GetRouteCount(GamePhase phase)
        {
            return _networks.TryGetValue(phase, out PhaseNetwork net) ? net.Routes.Count : 0;
        }

        private void Update()
        {
            if (_config == null || _map == null || GameManager.Instance == null || GameManager.Instance.IsTitleOpen || GameManager.Instance.IsSkillTreeOpen)
            {
                CancelRouteDrag();
                return;
            }

            UpdatePassiveHiddenPhaseDps();
            HandleMacroInteractionInput();
        }

        private void HandleMacroInteractionInput()
        {
            GamePhase viewing = GameManager.Instance.ViewingPhase;
            if (viewing == GamePhase.Neighborhood)
            {
                CancelRouteDrag();
                return;
            }

            if (GoldenOrderManager.Instance != null && GoldenOrderManager.Instance.IsDraggingGoldenOrder)
            {
                CancelRouteDrag();
                return;
            }

            if (!TryGetCursorGroundPos(out Vector3 cursorWorld))
            {
                return;
            }

            float snapRadius = 5.5f * _config.GetPhaseScale(viewing);

            if (InputAdapter.GetMouseLeftDown() && !InputAdapter.IsPointerOverUI())
            {
                MacroHubNode hitHub = _map.FindHubNear(viewing, cursorWorld, snapRadius);
                if (hitHub != null)
                {
                    if (!hitHub.IsUnlocked)
                    {
                        if (hitHub.TryBuildWithMoney())
                        {
                            AutoConnectNewlyBuiltCityHub(hitHub);
                            GameManager.Instance?.NotifyHubConnected(newlyBuilt: true);
                        }
                        else
                        {
                            GameManager.Instance.PushToast($"{hitHub.HubName} 건설 자금이 부족합니다 ({NumberFormatter.FormatMoney(hitHub.BuildCost)})", _config.warningRedColor);
                        }
                        return;
                    }

                    // Phase 2~4 활성 허브에서 드래그 시작 → 노선 연결 준비
                    _dragStartHub = hitHub;
                    _isDraggingRoute = true;
                    _dragStartHub.SetRouteHighlight(true);
                }
            }

            if (_isDraggingRoute && InputAdapter.GetMouseLeftHeld())
            {
                MacroHubNode candidate = _map.FindHubNear(viewing, cursorWorld, snapRadius);
                if (candidate != null && (!candidate.IsUnlocked || candidate == _dragStartHub))
                {
                    candidate = null;
                }

                if (_dragHoverTargetHub != candidate)
                {
                    if (_dragHoverTargetHub != null) _dragHoverTargetHub.SetRouteHighlight(false);
                    _dragHoverTargetHub = candidate;
                    if (_dragHoverTargetHub != null) _dragHoverTargetHub.SetRouteHighlight(true);
                }

                UpdateDragPreviewLine(_dragStartHub.HubPosition, _dragHoverTargetHub != null ? _dragHoverTargetHub.HubPosition : cursorWorld, viewing);
            }

            if (_isDraggingRoute && InputAdapter.GetMouseLeftUp())
            {
                if (_dragStartHub != null && _dragHoverTargetHub != null && _dragHoverTargetHub != _dragStartHub)
                {
                    TryCreateUserRoute(viewing, _dragStartHub, _dragHoverTargetHub);
                }
                CancelRouteDrag();
            }
        }

        private void TryCreateUserRoute(GamePhase phase, MacroHubNode a, MacroHubNode b)
        {
            if (HasRouteBetween(phase, a, b))
            {
                GameManager.Instance.PushToast($"{a.HubName} ↔ {b.HubName} 노선은 이미 연결되어 있습니다.", _config.charcoalColor);
                return;
            }

            MacroRouteKind kind = DetermineRouteKind(phase, a, b);
            CreateRouteAndSpawnAgents(phase, a, b, kind);
            ProceduralAudioManager.Instance?.PlayRouteSnap();
            GameManager.Instance.PushToast($"신규 노선 개통: {a.HubName} ↔ {b.HubName}!", _config.GetPhaseAccentColor(phase));
        }

        private void AutoConnectNewlyBuiltCityHub(MacroHubNode newHub)
        {
            IReadOnlyList<MacroHubNode> cityHubs = _map.GetHubsInPhase(GamePhase.City);
            var unlockedOthers = new List<MacroHubNode>();
            for (int i = 0; i < cityHubs.Count; i++)
            {
                if (cityHubs[i] != newHub && cityHubs[i].IsUnlocked)
                {
                    unlockedOthers.Add(cityHubs[i]);
                }
            }

            unlockedOthers.Sort((x, y) =>
                Vector3.SqrMagnitude(x.HubPosition - newHub.HubPosition)
                .CompareTo(Vector3.SqrMagnitude(y.HubPosition - newHub.HubPosition)));

            int links = Mathf.Min(2, unlockedOthers.Count);
            for (int i = 0; i < links; i++)
            {
                if (!HasRouteBetween(GamePhase.City, newHub, unlockedOthers[i]))
                {
                    CreateRouteAndSpawnAgents(GamePhase.City, newHub, unlockedOthers[i], MacroRouteKind.CityRoad);
                }
            }
        }

        private void HandlePhaseUnlocked(GamePhase phase)
        {
            EnsureStarterRoutesForPhase(phase);
            HandleViewingPhaseChanged(GameManager.Instance.ViewingPhase);
        }

        private void EnsureStarterRoutesForPhase(GamePhase phase)
        {
            if (phase == GamePhase.Neighborhood) return;
            PhaseNetwork net = GetOrCreateNetwork(phase);
            if (net.StarterBuilt) return;
            net.StarterBuilt = true;

            if (phase == GamePhase.City)
            {
                CreateRouteByHubIds(GamePhase.City, 200, 201, MacroRouteKind.CityRoad);
            }
            else if (phase == GamePhase.Metro)
            {
                CreateRouteByHubIds(GamePhase.Metro, 500, 501, MacroRouteKind.MetroRailLine);
                CreateRouteByHubIds(GamePhase.Metro, 500, 502, MacroRouteKind.MetroRailLine);
                CreateRouteByHubIds(GamePhase.Metro, 500, 503, MacroRouteKind.MetroRoad);
            }
            else if (phase == GamePhase.National)
            {
                CreateRouteByHubIds(GamePhase.National, 300, 303, MacroRouteKind.NationalRail);
                CreateRouteByHubIds(GamePhase.National, 303, 306, MacroRouteKind.NationalRail);
                CreateRouteByHubIds(GamePhase.National, 300, 301, MacroRouteKind.NationalRail);
            }
            else if (phase == GamePhase.Continental)
            {
                CreateRouteByHubIds(GamePhase.Continental, 600, 601, MacroRouteKind.ContinentalRail);
                CreateRouteByHubIds(GamePhase.Continental, 600, 602, MacroRouteKind.ContinentalRail);
                CreateRouteByHubIds(GamePhase.Continental, 600, 607, MacroRouteKind.CoastalSea);
                // 특허 7 [대륙 항로 인가]: 대륙 노선 4개 자동 개설
                if (GameManager.Instance != null && GameManager.Instance.HasRebirthPerk(RebirthPerkId.ContinentalCharter))
                {
                    CreateRouteByHubIds(GamePhase.Continental, 602, 604, MacroRouteKind.ContinentalRail);
                    CreateRouteByHubIds(GamePhase.Continental, 601, 610, MacroRouteKind.ContinentalRail);
                    CreateRouteByHubIds(GamePhase.Continental, 603, 605, MacroRouteKind.ContinentalRail);
                    CreateRouteByHubIds(GamePhase.Continental, 603, 606, MacroRouteKind.CoastalSea);
                }
            }
            else if (phase == GamePhase.Global)
            {
                CreateRouteByHubIds(GamePhase.Global, 400, 401, MacroRouteKind.GlobalSea);
                CreateRouteByHubIds(GamePhase.Global, 400, 402, MacroRouteKind.GlobalSea);
                CreateRouteByHubIds(GamePhase.Global, 400, 407, MacroRouteKind.GlobalAir);
            }
        }

        private void CreateRouteByHubIds(GamePhase phase, int idA, int idB, MacroRouteKind kind)
        {
            MacroHubNode a = _map.GetHubById(idA);
            MacroHubNode b = _map.GetHubById(idB);
            if (a != null && b != null && !HasRouteBetween(phase, a, b))
            {
                CreateRouteAndSpawnAgents(phase, a, b, kind);
            }
        }

        private void CreateRouteAndSpawnAgents(GamePhase phase, MacroHubNode a, MacroHubNode b, MacroRouteKind kind)
        {
            PhaseNetwork net = GetOrCreateNetwork(phase);

            var routeGo = new GameObject($"Route_{a.HubName}_{b.HubName}");
            routeGo.transform.SetParent(net.Root, false);
            var route = routeGo.AddComponent<RouteLineVisual>();
            route.Initialize(a, b, phase, kind, _config);
            net.Routes.Add(route);

            SpawnUnlockedFleetsOnRoute(net, route);
        }

        private void SpawnUnlockedFleetsOnRoute(PhaseNetwork net, RouteLineVisual route)
        {
            GameManager gm = GameManager.Instance;
            if (gm == null) return;

            if (net.Phase == GamePhase.City)
            {
                int fleetCount = 1 + gm.GetSkillLevel(SkillId.CityFleetExpand) + gm.GetVehicleFleetBonus(VehicleTier.EBike);
                if (gm.GetSkillLevel(SkillId.UnlockEBike) > 0)
                {
                    EnsureRouteAgentTier(net, route, VehicleTier.EBike, fleetCount);
                }
                else
                {
                    EnsureRouteAgentTier(net, route, VehicleTier.Bicycle, fleetCount);
                }

                if (gm.GetSkillLevel(SkillId.UnlockMotorcycle) > 0) EnsureRouteAgentTier(net, route, VehicleTier.Motorcycle, fleetCount);
                if (gm.GetSkillLevel(SkillId.UnlockTruck) > 0) EnsureRouteAgentTier(net, route, VehicleTier.Truck, Mathf.Max(1, fleetCount - 1));
            }
            else if (net.Phase == GamePhase.Metro)
            {
                int fleet = Mathf.Max(1, Mathf.RoundToInt((1 + gm.GetSkillLevel(SkillId.MetroFleet)) * (float)gm.VolumeMultiplier));
                fleet += gm.GetVehicleFleetBonus(VehicleTier.MetroVan);
                EnsureRouteAgentTier(net, route, VehicleTier.MetroVan, fleet);
                if (gm.GetSkillLevel(SkillId.UnlockMetroRail) > 0)
                {
                    EnsureRouteAgentTier(net, route, VehicleTier.MetroRail, Mathf.Max(1, fleet - 1) + gm.GetVehicleFleetBonus(VehicleTier.MetroRail));
                }
            }
            else if (net.Phase == GamePhase.National)
            {
                if (gm.GetSkillLevel(SkillId.UnlockTrailer) > 0)
                {
                    EnsureRouteAgentTier(net, route, VehicleTier.Trailer, 1 + gm.GetVehicleFleetBonus(VehicleTier.Trailer));
                }
                else
                {
                    EnsureRouteAgentTier(net, route, VehicleTier.Truck, 1 + gm.GetVehicleFleetBonus(VehicleTier.Truck));
                }

                if (gm.GetSkillLevel(SkillId.UnlockTrain) > 0)
                {
                    EnsureRouteAgentTier(net, route, VehicleTier.Train, 1 + gm.GetVehicleFleetBonus(VehicleTier.Train));
                }
            }
            else if (net.Phase == GamePhase.Continental)
            {
                int fleet = Mathf.Max(1, Mathf.RoundToInt((1 + gm.GetSkillLevel(SkillId.ContinentalFleet)) * (float)gm.VolumeMultiplier));
                fleet += gm.GetVehicleFleetBonus(VehicleTier.IntlTrain);
                EnsureRouteAgentTier(net, route, VehicleTier.IntlTrain, fleet);
                if (gm.GetSkillLevel(SkillId.UnlockCoastalShip) > 0)
                {
                    EnsureRouteAgentTier(net, route, VehicleTier.CoastalShip, Mathf.Max(1, fleet - 1) + gm.GetVehicleFleetBonus(VehicleTier.CoastalShip));
                }
            }
            else if (net.Phase == GamePhase.Global)
            {
                int shipCount = (gm.GetSkillLevel(SkillId.UnlockShip) > 0 ? 1 : 0) + gm.GetSkillLevel(SkillId.GlobalFleetExpand);
                EnsureRouteAgentTier(net, route, VehicleTier.Ship, Mathf.Max(1, shipCount));
                if (gm.GetSkillLevel(SkillId.UnlockPlane) > 0) EnsureRouteAgentTier(net, route, VehicleTier.Plane, 1 + gm.GetSkillLevel(SkillId.GlobalFleetExpand));
                if (gm.GetSkillLevel(SkillId.UnlockOrbitalRocket) > 0) EnsureRouteAgentTier(net, route, VehicleTier.OrbitalRocket, 1);
            }
        }

        private void EnsureRouteAgentTier(PhaseNetwork net, RouteLineVisual route, VehicleTier tier, int targetPerRoute)
        {
            int existing = 0;
            for (int i = 0; i < net.Agents.Count; i++)
            {
                MacroTransportAgent ag = net.Agents[i];
                if (ag != null && ag.Tier == tier && ag.Route == route)
                {
                    existing++;
                }
            }

            for (int i = existing; i < targetPerRoute; i++)
            {
                float initialT = (float)i / Mathf.Max(1, targetPerRoute) * 0.7f + Random.Range(0.05f, 0.25f);
                MacroTransportAgent agent = MacroTransportAgent.Create(net.Root, route, tier, _config, Mathf.Repeat(initialT, 1f));
                agent.name = $"Macro_{tier}_{route.HubA.HubId}_{route.HubB.HubId}_{i}";
                net.Agents.Add(agent);
            }
        }

        private void RefreshAllNetworksFromSkills()
        {
            foreach (var kv in _networks)
            {
                PhaseNetwork net = kv.Value;
                for (int r = 0; r < net.Routes.Count; r++)
                {
                    SpawnUnlockedFleetsOnRoute(net, net.Routes[r]);
                }

                for (int a = 0; a < net.Agents.Count; a++)
                {
                    if (net.Agents[a] != null && net.Agents[a].Tier == VehicleTier.Train)
                    {
                        net.Agents[a].SyncTrainCars();
                    }
                }
            }
        }

        private void HandleSkillPurchased(SkillId id, int level)
        {
            RefreshAllNetworksFromSkills();
        }

        private void HandleViewingPhaseChanged(GamePhase viewingPhase)
        {
            bool timelapse = GameManager.Instance != null && GameManager.Instance.IsEndingPlaying;
            foreach (var kv in _networks)
            {
                bool active = timelapse || kv.Key == viewingPhase;
                if (kv.Value.Root != null && kv.Value.Root.gameObject.activeSelf != active)
                {
                    kv.Value.Root.gameObject.SetActive(active);
                }
            }
        }

        private void UpdatePassiveHiddenPhaseDps()
        {
            GameManager gm = GameManager.Instance;
            if (gm == null || gm.IsEndingPlaying)
            {
                gm?.SetPassiveHiddenPhaseDps(0d);
                return;
            }

            double passive = 0d;
            if (gm.ViewingPhase != GamePhase.Neighborhood && CourierManager.Instance != null)
            {
                passive += CourierManager.Instance.EstimateNeighborhoodPassiveDps();
            }

            foreach (var kv in _networks)
            {
                GamePhase phase = kv.Key;
                if ((int)phase > (int)gm.HighestUnlockedPhase || phase == gm.ViewingPhase)
                {
                    continue;
                }

                PhaseNetwork net = kv.Value;
                if (net.Agents.Count == 0 || net.Routes.Count == 0) continue;

                // 숨은 단계의 실제 처리량(적재량 ÷ 왕복시간)과 허브 공급량 중 작은 값을 쓴다.
                // (구버전은 차량 1대당 "기본단가 x 계수"를 그대로 더해, 노선 길이/적재량과 무관한
                //  가짜 수치가 되어 숨은 단계 수익이 실플레이와 크게 어긋났다)
                double baseReward = gm.GetPhaseBaseReward(phase);
                double supplyPerSecond = GetHubSupplyPerSecond(phase);
                int hubCount = Mathf.Max(1, _map.GetHubsInPhase(phase).Count);
                double totalSupply = supplyPerSecond * hubCount; // 단계 전체 허브가 초당 공급하는 택배 수

                // 차량 편대의 총 처리량(적재량 ÷ 왕복시간)과 허브 공급량 중 작은 쪽만 수익이 된다.
                // 노선을 아무리 많이 그어도 공급 이상은 나오지 않는다.
                double totalCapacity = 0d;
                double weightedRevenue = 0d;
                for (int a = 0; a < net.Agents.Count; a++)
                {
                    MacroTransportAgent ag = net.Agents[a];
                    if (ag == null || ag.Route == null) continue;
                    double perSecond = ag.CargoCapacity / Mathf.Max(0.2f, ag.RoundTripSeconds);
                    totalCapacity += perSecond;
                    weightedRevenue += perSecond * gm.GetVehicleRevenueMultiplier(ag.Tier);
                }

                if (totalCapacity <= 0d) continue;
                double avgRevenue = weightedRevenue / totalCapacity;
                double throughput2 = System.Math.Min(totalCapacity, totalSupply);
                passive += throughput2 * baseReward * avgRevenue;
            }

            // C-2 특화 루트: 자동화 제국 x1.6 / 손맛 장인 x0.85
            passive *= gm.RouteAutomationMultiplier;
            gm.SetPassiveHiddenPhaseDps(passive);
        }

        private static double GetHubSupplyPerSecond(GamePhase phase)
        {
            GameConfig cfg = GameManager.Instance != null ? GameManager.Instance.Config : null;
            float interval = phase switch
            {
                GamePhase.City => 1.65f,
                GamePhase.Metro => cfg != null ? cfg.metroHubSpawnInterval : 1.50f,
                GamePhase.National => 1.35f,
                GamePhase.Continental => cfg != null ? cfg.continentalHubSpawnInterval : 1.25f,
                GamePhase.Global => 1.10f,
                _ => 1.65f
            };
            float batch = phase switch
            {
                GamePhase.City => 1f,
                GamePhase.Metro => cfg != null ? cfg.metroHubSpawnBatch : 1.5f,
                GamePhase.National => 2f,
                GamePhase.Continental => cfg != null ? cfg.continentalHubSpawnBatch : 2.5f,
                GamePhase.Global => 3f,
                _ => 1f
            };
            GameManager gm = GameManager.Instance;
            double orderMult = gm != null ? gm.OrderSpawnMultiplier : 1d;
            double supplyMult = gm != null ? gm.GetPhaseSupplyMultiplier(phase) : 1d;
            return (batch / interval) * orderMult * supplyMult;
        }

        private bool HasRouteBetween(GamePhase phase, MacroHubNode a, MacroHubNode b)
        {
            if (!_networks.TryGetValue(phase, out PhaseNetwork net)) return false;
            for (int i = 0; i < net.Routes.Count; i++)
            {
                RouteLineVisual r = net.Routes[i];
                if ((r.HubA == a && r.HubB == b) || (r.HubA == b && r.HubB == a))
                {
                    return true;
                }
            }
            return false;
        }

        private static MacroRouteKind DetermineRouteKind(GamePhase phase, MacroHubNode a, MacroHubNode b)
        {
            if (phase == GamePhase.City) return MacroRouteKind.CityRoad;
            if (phase == GamePhase.Metro)
            {
                return (Vector3.Distance(a.HubPosition, b.HubPosition) > 45f)
                    ? MacroRouteKind.MetroRailLine
                    : MacroRouteKind.MetroRoad;
            }
            if (phase == GamePhase.National) return MacroRouteKind.NationalRail;
            if (phase == GamePhase.Continental)
            {
                return (a.IsCoastalPort && b.IsCoastalPort && Vector3.Distance(a.HubPosition, b.HubPosition) < 90f)
                    ? MacroRouteKind.CoastalSea
                    : MacroRouteKind.ContinentalRail;
            }
            return (a.IsCoastalPort && b.IsCoastalPort && Vector3.Distance(a.HubPosition, b.HubPosition) < 420f)
                ? MacroRouteKind.GlobalSea
                : MacroRouteKind.GlobalAir;
        }

        private PhaseNetwork GetOrCreateNetwork(GamePhase phase)
        {
            if (_networks.TryGetValue(phase, out PhaseNetwork net)) return net;
            var root = new GameObject($"RouteNetwork_{phase}");
            root.transform.SetParent(transform, false);
            net = new PhaseNetwork { Phase = phase, Root = root.transform };
            _networks[phase] = net;
            return net;
        }

        private void ClearAllNetworks()
        {
            foreach (var kv in _networks)
            {
                if (kv.Value.Root != null) Destroy(kv.Value.Root.gameObject);
            }
            _networks.Clear();
        }

        private void HandleGameReset()
        {
            ClearAllNetworks();
            CancelRouteDrag();
        }

        public void ExportRoutes(List<MacroRouteSaveEntry> output)
        {
            output.Clear();
            foreach (var kv in _networks)
            {
                for (int i = 0; i < kv.Value.Routes.Count; i++)
                {
                    RouteLineVisual r = kv.Value.Routes[i];
                    output.Add(new MacroRouteSaveEntry
                    {
                        phase = (int)kv.Key,
                        fromHubId = r.HubA.HubId,
                        toHubId = r.HubB.HubId
                    });
                }
            }
        }

        public void ApplySavedRoutes(List<MacroRouteSaveEntry> savedRoutes, GamePhase highestPhase)
        {
            ClearAllNetworks();
            for (int p = 1; p <= (int)highestPhase; p++)
            {
                GetOrCreateNetwork((GamePhase)p).StarterBuilt = true;
            }

            if (savedRoutes != null && savedRoutes.Count > 0)
            {
                for (int i = 0; i < savedRoutes.Count; i++)
                {
                    MacroRouteSaveEntry entry = savedRoutes[i];
                    GamePhase phase = (GamePhase)entry.phase;
                    MacroHubNode a = _map.GetHubById(entry.fromHubId);
                    MacroHubNode b = _map.GetHubById(entry.toHubId);
                    if (a != null && b != null && a.IsUnlocked && b.IsUnlocked && !HasRouteBetween(phase, a, b))
                    {
                        CreateRouteAndSpawnAgents(phase, a, b, DetermineRouteKind(phase, a, b));
                    }
                }
            }
            else
            {
                for (int p = 1; p <= (int)highestPhase; p++)
                {
                    GetOrCreateNetwork((GamePhase)p).StarterBuilt = false;
                    EnsureStarterRoutesForPhase((GamePhase)p);
                }
            }

            RefreshAllNetworksFromSkills();
        }

        private bool TryGetCursorGroundPos(out Vector3 worldPos)
        {
            worldPos = Vector3.zero;
            if (_camera == null) _camera = Camera.main;
            if (_camera == null) return false;

            Ray ray = _camera.ScreenPointToRay(InputAdapter.GetMouseScreenPosition());
            if (_groundPlane.Raycast(ray, out float enter))
            {
                worldPos = ray.GetPoint(enter);
                worldPos.y = 0f;
                return true;
            }
            return false;
        }

        private void BuildDragPreviewLine()
        {
            if (_dragPreviewLine != null) return;
            var go = new GameObject("DragRoutePreview");
            go.transform.SetParent(transform, false);
            _dragPreviewLine = go.AddComponent<LineRenderer>();
            _dragPreviewLine.useWorldSpace = true;
            _dragPreviewLine.positionCount = 2;
            _dragPreviewLine.numCapVertices = 4;
            _dragPreviewLine.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _dragPreviewLine.material = ProceduralVisuals.CreateEmissiveMaterial(_config.boostedRouteLineColor, _config.boostedRouteLineColor, 2.0f);
            _dragPreviewLine.enabled = false;
        }

        private void UpdateDragPreviewLine(Vector3 from, Vector3 to, GamePhase phase)
        {
            if (_dragPreviewLine == null) return;
            _dragPreviewLine.enabled = true;
            float scale = _config.GetPhaseScale(phase);
            _dragPreviewLine.widthMultiplier = 0.40f * scale;
            _dragPreviewLine.SetPosition(0, new Vector3(from.x, 0.25f, from.z));
            _dragPreviewLine.SetPosition(1, new Vector3(to.x, 0.25f, to.z));
        }

        private void CancelRouteDrag()
        {
            _isDraggingRoute = false;
            if (_dragStartHub != null)
            {
                _dragStartHub.SetRouteHighlight(false);
                _dragStartHub = null;
            }
            if (_dragHoverTargetHub != null)
            {
                _dragHoverTargetHub.SetRouteHighlight(false);
                _dragHoverTargetHub = null;
            }
            if (_dragPreviewLine != null)
            {
                _dragPreviewLine.enabled = false;
            }
        }
    }
}
