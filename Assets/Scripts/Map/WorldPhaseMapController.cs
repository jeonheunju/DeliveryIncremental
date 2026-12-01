using System.Collections.Generic;
using OneSecondDelivery.Core;
using UnityEngine;

namespace OneSecondDelivery.Map
{
    /// <summary>
    /// 6단계(동네 → 도시 → 수도권 → 전국 → 대륙 → 전세계) 계층 지형과 랜드마크·산맥·강·구름을 3D 공간에 구축하고 LOD 가시성을 제어한다.
    /// </summary>
    public sealed class WorldPhaseMapController : MonoBehaviour
    {
        public static WorldPhaseMapController Instance { get; private set; }

        private readonly Dictionary<GamePhase, List<MacroHubNode>> _hubsByPhase = new Dictionary<GamePhase, List<MacroHubNode>>();
        private readonly Dictionary<int, MacroHubNode> _allHubsById = new Dictionary<int, MacroHubNode>();
        private readonly List<Transform> _globalClouds = new List<Transform>();

        private GameConfig _config;
        private NeighborhoodMapGenerator _neighborhoodMap;
        private GameObject _cityRoot;
        private GameObject _metroRoot;
        private GameObject _nationalRoot;
        private GameObject _continentalRoot;
        private GameObject _globalRoot;

        public NeighborhoodMapGenerator NeighborhoodMap => _neighborhoodMap;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
        }

        public void GenerateAllPhases(GameConfig config)
        {
            _config = config;
            _hubsByPhase.Clear();
            _allHubsById.Clear();
            _globalClouds.Clear();

            _hubsByPhase[GamePhase.City] = new List<MacroHubNode>();
            _hubsByPhase[GamePhase.Metro] = new List<MacroHubNode>();
            _hubsByPhase[GamePhase.National] = new List<MacroHubNode>();
            _hubsByPhase[GamePhase.Continental] = new List<MacroHubNode>();
            _hubsByPhase[GamePhase.Global] = new List<MacroHubNode>();

            var nGo = GameObject.Find("NeighborhoodMap");
            if (nGo == null)
            {
                nGo = new GameObject("NeighborhoodMap");
                nGo.transform.SetParent(transform, false);
            }
            _neighborhoodMap = nGo.GetComponent<NeighborhoodMapGenerator>();
            if (_neighborhoodMap == null) _neighborhoodMap = nGo.AddComponent<NeighborhoodMapGenerator>();
            _neighborhoodMap.Generate(config);

            BuildGlobalOceanFloor();
            BuildCityPhaseLayer();
            BuildMetroPhaseLayer();
            BuildNationalPhaseLayer();
            BuildContinentalPhaseLayer();
            BuildGlobalPhaseLayer();

            ApplyPhaseVisibility(GamePhase.Neighborhood, includeAllForTimelapse: false);
        }

        private void Update()
        {
            if (_globalRoot != null && _globalRoot.activeInHierarchy && _globalClouds.Count > 0)
            {
                for (int i = 0; i < _globalClouds.Count; i++)
                {
                    Transform cloud = _globalClouds[i];
                    if (cloud == null) continue;
                    Vector3 p = cloud.localPosition;
                    p.x += (6.5f + (i % 3) * 2.2f) * Time.deltaTime;
                    if (p.x > 620f) p.x = -620f;
                    cloud.localPosition = p;
                }
            }
        }

        public void ApplyPhaseVisibility(GamePhase viewingPhase, bool includeAllForTimelapse)
        {
            if (includeAllForTimelapse)
            {
                _neighborhoodMap?.SetPhaseVisibility(true);
                if (_cityRoot != null) _cityRoot.SetActive(true);
                if (_metroRoot != null) _metroRoot.SetActive(true);
                if (_nationalRoot != null) _nationalRoot.SetActive(true);
                if (_continentalRoot != null) _continentalRoot.SetActive(true);
                if (_globalRoot != null) _globalRoot.SetActive(true);
                return;
            }

            _neighborhoodMap?.SetPhaseVisibility(viewingPhase == GamePhase.Neighborhood);
            if (_cityRoot != null) _cityRoot.SetActive(viewingPhase == GamePhase.City);
            if (_metroRoot != null) _metroRoot.SetActive(viewingPhase == GamePhase.Metro);
            if (_nationalRoot != null) _nationalRoot.SetActive(viewingPhase == GamePhase.National);
            if (_continentalRoot != null) _continentalRoot.SetActive(viewingPhase == GamePhase.Continental);
            if (_globalRoot != null) _globalRoot.SetActive(viewingPhase == GamePhase.Global);
        }

        public IReadOnlyList<MacroHubNode> GetHubsInPhase(GamePhase phase)
        {
            return _hubsByPhase.TryGetValue(phase, out List<MacroHubNode> list)
                ? list
                : (IReadOnlyList<MacroHubNode>)System.Array.Empty<MacroHubNode>();
        }

        public MacroHubNode GetHubById(int hubId)
        {
            return _allHubsById.TryGetValue(hubId, out MacroHubNode hub) ? hub : null;
        }

        public MacroHubNode FindHubNear(GamePhase phase, Vector3 worldPos, float maxRadius)
        {
            IReadOnlyList<MacroHubNode> list = GetHubsInPhase(phase);
            MacroHubNode best = null;
            float bestSqr = maxRadius * maxRadius;

            for (int i = 0; i < list.Count; i++)
            {
                MacroHubNode hub = list[i];
                Vector3 delta = hub.HubPosition - worldPos;
                delta.y = 0f;
                float sqr = delta.sqrMagnitude;
                if (sqr <= bestSqr)
                {
                    bestSqr = sqr;
                    best = hub;
                }
            }
            return best;
        }

        public void ExportHubState(List<int> unlockedHubIds)
        {
            unlockedHubIds.Clear();
            foreach (var kv in _hubsByPhase)
            {
                List<MacroHubNode> hubs = kv.Value;
                for (int i = 0; i < hubs.Count; i++)
                {
                    if (hubs[i].IsUnlocked) unlockedHubIds.Add(hubs[i].HubId);
                }
            }
        }

        // ─── D-3 거점 특화 상태 저장/복원 ───

        public void ExportHubSpecializations(List<HubSpecializationSaveEntry> output)
        {
            output.Clear();
            foreach (var kv in _hubsByPhase)
            {
                List<MacroHubNode> hubs = kv.Value;
                for (int i = 0; i < hubs.Count; i++)
                {
                    if (hubs[i] != null && hubs[i].Specialization != HubSpecialization.None)
                    {
                        output.Add(new HubSpecializationSaveEntry
                        {
                            hubId = hubs[i].HubId,
                            specialization = (int)hubs[i].Specialization
                        });
                    }
                }
            }
        }

        public void ApplySavedSpecializations(List<HubSpecializationSaveEntry> saved)
        {
            if (saved == null) return;
            for (int i = 0; i < saved.Count; i++)
            {
                MacroHubNode hub = GetHubById(saved[i].hubId);
                if (hub != null) hub.SetSpecialization((HubSpecialization)saved[i].specialization);
            }
        }

        public void ResetAllHubSpecializations()
        {
            foreach (var kv in _hubsByPhase)
            {
                List<MacroHubNode> hubs = kv.Value;
                for (int i = 0; i < hubs.Count; i++)
                {
                    hubs[i]?.ResetSpecialization();
                }
            }
        }

        /// <summary>커서 위치에서 가장 가까운 '특화 선택 가능' 허브를 찾는다.</summary>
        public MacroHubNode FindSpecializableHubNear(GamePhase phase, Vector3 worldPos, float maxRadius)
        {
            IReadOnlyList<MacroHubNode> list = GetHubsInPhase(phase);
            MacroHubNode best = null;
            float bestSqr = maxRadius * maxRadius;
            for (int i = 0; i < list.Count; i++)
            {
                MacroHubNode hub = list[i];
                if (hub == null || !hub.CanChooseSpecialization) continue;
                Vector3 delta = hub.HubPosition - worldPos;
                delta.y = 0f;
                float sqr = delta.sqrMagnitude;
                if (sqr <= bestSqr)
                {
                    bestSqr = sqr;
                    best = hub;
                }
            }
            return best;
        }

        public void ApplySavedState(GamePhase highestPhase, List<int> unlockedHubIds)
        {
            if (unlockedHubIds == null) return;
            var set = new HashSet<int>(unlockedHubIds);
            IReadOnlyList<MacroHubNode> cityHubs = GetHubsInPhase(GamePhase.City);
            for (int i = 0; i < cityHubs.Count; i++)
            {
                if (set.Contains(cityHubs[i].HubId)) cityHubs[i].SetUnlockedImmediate(true);
            }
        }

        public void ResetToInitialState()
        {
            _neighborhoodMap?.ResetAllShopQueues();
            IReadOnlyList<MacroHubNode> cityHubs = GetHubsInPhase(GamePhase.City);
            for (int i = 0; i < cityHubs.Count; i++)
            {
                cityHubs[i].SetUnlockedImmediate(i < 2);
            }
            ResetAllHubSpecializations();
            ApplyPhaseVisibility(GamePhase.Neighborhood, includeAllForTimelapse: false);
        }

        // ─── Layer Builders ───

        private void BuildGlobalOceanFloor()
        {
            var floor = CreateSlab(transform, "WorldOceanBase", new Vector3(0f, -1.4f, 0f), new Vector3(4500f, 1.0f, 4500f),
                ProceduralVisuals.CreateLitMaterial(_config.groundColor, 0.05f, true, MaterialThemeGroup.Ground));
            floor.name = "WorldOceanBase";
        }

        private void BuildCityPhaseLayer()
        {
            _cityRoot = new GameObject("Phase2_CityLayer");
            _cityRoot.transform.SetParent(transform, false);

            Material groundMat = ProceduralVisuals.CreateLitMaterial(_config.groundColor, 0.06f, true, MaterialThemeGroup.Ground);
            Material waterMat = ProceduralVisuals.CreateLitMaterial(_config.waterColor, 0.35f, true, MaterialThemeGroup.Water);
            Material parkMat = ProceduralVisuals.CreateLitMaterial(_config.parkColor, 0.06f, true, MaterialThemeGroup.Park);
            Material roadMat = ProceduralVisuals.CreateLitMaterial(_config.roadColor, 0.05f, true, MaterialThemeGroup.Road);
            Material markMat = ProceduralVisuals.CreateLitMaterial(_config.roadMarkingColor, 0.04f, true, MaterialThemeGroup.RoadMarking);
            Material lampMat = ProceduralVisuals.CreateLitMaterial(new Color(0.95f, 0.92f, 0.82f, 1f), 0.2f, true, MaterialThemeGroup.StreetLamp);

            CreateSlab(_cityRoot.transform, "CityGround", new Vector3(0f, -0.15f, 0f), new Vector3(280f, 0.2f, 220f), groundMat);

            // 굴곡 한강 + 강변 공원 녹지 + 여의도 섬
            var r1 = CreateSlab(_cityRoot.transform, "River_W", new Vector3(-78f, -0.02f, -6f), new Vector3(110f, 0.06f, 13f), waterMat);
            r1.transform.rotation = Quaternion.Euler(0f, 8f, 0f);
            var r2 = CreateSlab(_cityRoot.transform, "River_C", new Vector3(0f, -0.02f, -13f), new Vector3(95f, 0.06f, 15f), waterMat);
            r2.transform.rotation = Quaternion.Euler(0f, -4f, 0f);
            var r3 = CreateSlab(_cityRoot.transform, "River_E", new Vector3(82f, -0.02f, -7f), new Vector3(110f, 0.06f, 13f), waterMat);
            r3.transform.rotation = Quaternion.Euler(0f, 9f, 0f);

            // 여의도 하중도 섬 + 한강공원
            CreateSlab(_cityRoot.transform, "YeouidoIsland", new Vector3(-28f, 0.02f, -13f), new Vector3(24f, 0.08f, 7.5f), groundMat);
            CreateSlab(_cityRoot.transform, "RiversidePark_N", new Vector3(18f, -0.01f, -3f), new Vector3(58f, 0.04f, 4.5f), parkMat);
            CreateSlab(_cityRoot.transform, "RiversidePark_S", new Vector3(-12f, -0.01f, -22f), new Vector3(64f, 0.04f, 4.5f), parkMat);

            // 교량 4개 + 주탑 아치
            float[] bridgeXs = { -45f, -14f, 16f, 48f };
            for (int b = 0; b < bridgeXs.Length; b++)
            {
                float bx = bridgeXs[b];
                CreateSlab(_cityRoot.transform, $"Bridge_{b}", new Vector3(bx, 0.06f, -12f), new Vector3(4.6f, 0.16f, 19f), roadMat);
                CreateSlab(_cityRoot.transform, $"BridgePylonL_{b}", new Vector3(bx - 2.1f, 1.4f, -12f), new Vector3(0.45f, 2.8f, 0.45f), roadMat);
                CreateSlab(_cityRoot.transform, $"BridgePylonR_{b}", new Vector3(bx + 2.1f, 1.4f, -12f), new Vector3(0.45f, 2.8f, 0.45f), roadMat);
                CreateSlab(_cityRoot.transform, $"BridgeTop_{b}", new Vector3(bx, 2.75f, -12f), new Vector3(4.6f, 0.35f, 0.45f), markMat);
            }

            // 순환 & 격자 도심 간선 도로
            CreateSlab(_cityRoot.transform, "CityRingN", new Vector3(0f, -0.03f, 34f), new Vector3(150f, 0.04f, 4.5f), roadMat);
            CreateSlab(_cityRoot.transform, "CityRingS", new Vector3(0f, -0.03f, -36f), new Vector3(150f, 0.04f, 4.5f), roadMat);
            CreateSlab(_cityRoot.transform, "CityRingW", new Vector3(-52f, -0.03f, -1f), new Vector3(4.5f, 0.04f, 86f), roadMat);
            CreateSlab(_cityRoot.transform, "CityRingE", new Vector3(52f, -0.03f, -1f), new Vector3(4.5f, 0.04f, 86f), roadMat);
            CreateSlab(_cityRoot.transform, "CityAxisNS", new Vector3(0f, -0.03f, -1f), new Vector3(4.2f, 0.04f, 96f), roadMat);

            // 7개 구 단위 허브 (2개 시작 활성 + 5개 클릭 건설 슬롯, 밸런스 조정된 건설비)
            var hubSpecs = new (int id, string name, Vector3 pos, bool unlocked, double cost)[]
            {
                (200, "동네 본부", new Vector3(0f, 0f, 6f), true, 0d),
                (201, "성수 허브", new Vector3(44f, 0f, 20f), true, 0d),
                (202, "마포 허브", new Vector3(-46f, 0f, 22f), false, 900d),
                (203, "여의도 허브", new Vector3(-44f, 0f, -28f), false, 1900d),
                (204, "강남 허브", new Vector3(4f, 0f, -34f), false, 3600d),
                (205, "송파 허브", new Vector3(48f, 0f, -30f), false, 7200d),
                (206, "판교 테크허브", new Vector3(20f, 0f, 36f), false, 14000d)
            };

            var rng = new System.Random(2025);
            for (int i = 0; i < hubSpecs.Length; i++)
            {
                var spec = hubSpecs[i];
                CreateMacroHub(GamePhase.City, spec.id, spec.name, spec.pos, spec.unlocked, spec.cost, false, _cityRoot.transform);
                SpawnCitySkylineCluster(_cityRoot.transform, spec.pos, rng, 14, 15f, 2.6f, 2.0f, 8.2f, lampMat);
            }

            // 도시 전역 배경 빌딩 채우기
            SpawnCitySkylineCluster(_cityRoot.transform, new Vector3(-24f, 0f, 18f), rng, 12, 14f, 2.4f, 1.8f, 5.5f, lampMat);
            SpawnCitySkylineCluster(_cityRoot.transform, new Vector3(25f, 0f, -24f), rng, 12, 14f, 2.4f, 1.8f, 6.2f, lampMat);

            // 도시 랜드마크 3종 (남산타워, 여의도 63빌딩, 송파 스파이어)
            BuildNamsanTowerLandmark(_cityRoot.transform, new Vector3(-16f, 0f, 8f), 1.6f);
            BuildSkyscraperLandmark(_cityRoot.transform, new Vector3(-34f, 0f, -15f), 1.4f, _config.phase4GoldColor);
            BuildSkyscraperLandmark(_cityRoot.transform, new Vector3(41f, 0f, -22f), 1.8f, _config.boostedRouteLineColor);
        }

        /// <summary>
        /// Phase 2.5 수도권: 서울 25구를 10허브로 압축한 지도. 한강 + 전철 고가선 + 광화문 광장.
        /// </summary>
        private void BuildMetroPhaseLayer()
        {
            _metroRoot = new GameObject("Phase2_5_MetroLayer");
            _metroRoot.transform.SetParent(transform, false);

            Material groundMat = ProceduralVisuals.CreateLitMaterial(_config.groundColor, 0.06f, true, MaterialThemeGroup.Ground);
            Material waterMat = ProceduralVisuals.CreateLitMaterial(_config.waterColor, 0.35f, true, MaterialThemeGroup.Water);
            Material parkMat = ProceduralVisuals.CreateLitMaterial(_config.parkColor, 0.06f, true, MaterialThemeGroup.Park);
            Material roadMat = ProceduralVisuals.CreateLitMaterial(_config.roadColor, 0.05f, true, MaterialThemeGroup.Road);
            Material railMat = ProceduralVisuals.CreateLitMaterial(_config.metroCyanColor, 0.12f, true, MaterialThemeGroup.RoadMarking);
            Material lampMat = ProceduralVisuals.CreateLitMaterial(new Color(0.95f, 0.92f, 0.82f, 1f), 0.2f, true, MaterialThemeGroup.StreetLamp);

            CreateSlab(_metroRoot.transform, "MetroGround", new Vector3(0f, -0.15f, 4f), new Vector3(190f, 0.2f, 150f), groundMat);

            // 한강 (지도 가운데를 동서로 가로지르는 굵은 물줄기) + 여의도/밤섬
            var river = CreateSlab(_metroRoot.transform, "HanRiver", new Vector3(0f, -0.02f, -1f), new Vector3(180f, 0.07f, 16f), waterMat);
            river.transform.rotation = Quaternion.Euler(0f, 6f, 0f);
            CreateSlab(_metroRoot.transform, "Yeouido", new Vector3(-26f, 0.02f, -1f), new Vector3(20f, 0.09f, 7f), groundMat);
            CreateSlab(_metroRoot.transform, "HanParkNorth", new Vector3(16f, -0.01f, 8f), new Vector3(60f, 0.04f, 5f), parkMat);
            CreateSlab(_metroRoot.transform, "HanParkSouth", new Vector3(-8f, -0.01f, -10f), new Vector3(64f, 0.04f, 5f), parkMat);

            // 순환선 2개 + 방사형 간선 (전철 고가선)
            for (int i = 0; i < 2; i++)
            {
                CreateSlab(_metroRoot.transform, $"MetroRing_{i}", new Vector3(0f, 0.04f + i * 0.02f, 4f),
                    new Vector3(150f - i * 42f, 0.06f, 118f - i * 34f), railMat);
            }
            CreateSlab(_metroRoot.transform, "MetroAxisEW", new Vector3(0f, 0.06f, 4f), new Vector3(176f, 0.07f, 2.4f), railMat);
            CreateSlab(_metroRoot.transform, "MetroAxisNS", new Vector3(0f, 0.06f, 4f), new Vector3(2.4f, 0.07f, 132f), railMat);

            // 10개 구 단위 허브 (모두 개통 상태)
            var metroHubs = new (int id, string name, Vector3 pos)[]
            {
                (500, "종로 허브", new Vector3(0f, 0f, 4f)),
                (501, "강남 허브", new Vector3(38f, 0f, 16f)),
                (502, "영등포 허브", new Vector3(-40f, 0f, 18f)),
                (503, "마포 허브", new Vector3(-38f, 0f, -22f)),
                (504, "송파 허브", new Vector3(4f, 0f, -30f)),
                (505, "노원 허브", new Vector3(42f, 0f, -26f)),
                (506, "강서 허브", new Vector3(18f, 0f, 32f)),
                (507, "관악 허브", new Vector3(-18f, 0f, -2f)),
                (508, "성동 허브", new Vector3(56f, 0f, 2f)),
                (509, "용산 허브", new Vector3(-58f, 0f, -6f))
            };

            var rng = new System.Random(2511);
            for (int i = 0; i < metroHubs.Length; i++)
            {
                var spec = metroHubs[i];
                CreateMacroHub(GamePhase.Metro, spec.id, spec.name, spec.pos, true, 0d, false, _metroRoot.transform);
                SpawnCitySkylineCluster(_metroRoot.transform, spec.pos + new Vector3(6f, 0f, 4f), rng, 10, 12f, 2.2f, 1.6f, 7.4f, lampMat);
            }

            // 수도권 랜드마크 2종: 광화문 광장 + 남산타워
            BuildGatewayLandmark(_metroRoot.transform, new Vector3(-4f, 0f, 16f), 3.2f, _config.metroCyanColor);
            BuildNamsanTowerLandmark(_metroRoot.transform, new Vector3(6f, 0f, -8f), 5.2f, _config.metroCyanColor);
        }

        /// <summary>
        /// Phase 3.5 대륙: 동아시아 12허브. 바다 위 육지 + 국제 철도 간선 + 후지산.
        /// </summary>
        private void BuildContinentalPhaseLayer()
        {
            _continentalRoot = new GameObject("Phase3_5_ContinentalLayer");
            _continentalRoot.transform.SetParent(transform, false);

            Material waterMat = ProceduralVisuals.CreateLitMaterial(_config.waterColor, 0.25f, true, MaterialThemeGroup.Water);
            Material shallowMat = ProceduralVisuals.CreateLitMaterial(_config.shallowWaterColor, 0.20f, true, MaterialThemeGroup.Water);
            Material landMat = ProceduralVisuals.CreateLitMaterial(_config.continentColor, 0.08f, true, MaterialThemeGroup.Continent);
            Material mountainMat = ProceduralVisuals.CreateLitMaterial(_config.mountainColor, 0.08f, true, MaterialThemeGroup.Mountain);
            Material railMat = ProceduralVisuals.CreateLitMaterial(_config.continentalPurpleColor, 0.1f, true, MaterialThemeGroup.RoadMarking);

            CreateSlab(_continentalRoot.transform, "ContinentalOcean", new Vector3(0f, -0.6f, 10f), new Vector3(520f, 0.3f, 420f), waterMat);

            // 대륙 덩어리(동아시아) - 다층 블록
            (Vector3 pos, Vector3 scale, float rotY)[] landBlocks =
            {
                (new Vector3(-6f, -0.15f, 74f), new Vector3(120f, 0.7f, 54f), -4f),
                (new Vector3(10f, -0.15f, 20f), new Vector3(150f, 0.7f, 58f), 3f),
                (new Vector3(26f, -0.15f, -30f), new Vector3(110f, 0.7f, 54f), -6f),
                (new Vector3(-60f, -0.15f, 30f), new Vector3(64f, 0.7f, 60f), 8f),
                (new Vector3(70f, -0.15f, 40f), new Vector3(46f, 0.7f, 44f), 12f),
                (new Vector3(-20f, -0.15f, -78f), new Vector3(70f, 0.7f, 34f), -8f),
                (new Vector3(96f, -0.15f, 12f), new Vector3(18f, 0.65f, 28f), 10f),
                (new Vector3(-96f, -0.15f, 22f), new Vector3(22f, 0.65f, 30f), -10f)
            };

            for (int i = 0; i < landBlocks.Length; i++)
            {
                var b = landBlocks[i];
                var foam = CreateSlab(_continentalRoot.transform, $"ContinentalFoam_{i}", new Vector3(b.pos.x, -0.42f, b.pos.z),
                    new Vector3(b.scale.x + 10f, 0.2f, b.scale.z + 10f), shallowMat);
                foam.transform.rotation = Quaternion.Euler(0f, b.rotY, 0f);
                var land = CreateSlab(_continentalRoot.transform, $"ContinentalLand_{i}", b.pos, b.scale, landMat);
                land.transform.rotation = Quaternion.Euler(0f, b.rotY, 0f);
            }

            // 후지산 + 대륙 산맥
            ProceduralVisuals.CreatePyramidObject("FujiSan", _continentalRoot.transform, new Vector3(58f, 0.3f, 62f), new Vector3(26f, 22f, 26f), mountainMat);
            ProceduralVisuals.CreatePyramidObject("HimalayaRidge", _continentalRoot.transform, new Vector3(-46f, 0.3f, 34f), new Vector3(30f, 16f, 30f), mountainMat);
            ProceduralVisuals.CreatePyramidObject("AltaiRidge", _continentalRoot.transform, new Vector3(8f, 0.3f, 88f), new Vector3(24f, 13f, 24f), mountainMat);

            // 국제 철도 간선 (허브를 잇는 고가 레일)
            CreateSlab(_continentalRoot.transform, "IntlRailEW", new Vector3(0f, 0.02f, 22f), new Vector3(230f, 0.08f, 2.6f), railMat);
            CreateSlab(_continentalRoot.transform, "IntlRailNS", new Vector3(24f, 0.02f, 10f), new Vector3(2.6f, 0.08f, 170f), railMat);

            // 12개 대륙 허브 (좌표는 시뮬레이터와 동일 — 노선 길이/패시브 계산을 맞춘다)
            var continentalHubs = new (int id, string name, Vector3 pos)[]
            {
                (600, "서울 대륙허브", new Vector3(-2f, 0f, 56f)),
                (601, "베이징 허브", new Vector3(-38f, 0f, 48f)),
                (602, "도쿄 허브", new Vector3(54f, 0f, 54f)),
                (603, "상하이 허브", new Vector3(0f, 0f, 12f)),
                (604, "오사카 허브", new Vector3(34f, 0f, -16f)),
                (605, "타이베이 허브", new Vector3(-28f, 0f, -38f)),
                (606, "마닐라 허브", new Vector3(50f, 0f, -48f)),
                (607, "싱가포르 허브", new Vector3(-30f, 0f, -80f)),
                (608, "블라디보스토크 허브", new Vector3(96f, 0f, 20f)),
                (609, "하노이 허브", new Vector3(-96f, 0f, 26f)),
                (610, "울란바토르 허브", new Vector3(18f, 0f, 96f)),
                (611, "홍콩 허브", new Vector3(-70f, 0f, 100f))
            };

            for (int i = 0; i < continentalHubs.Length; i++)
            {
                var spec = continentalHubs[i];
                CreateMacroHub(GamePhase.Continental, spec.id, spec.name, spec.pos, true, 0d, true, _continentalRoot.transform);
            }

            BuildSkyscraperLandmark(_continentalRoot.transform, new Vector3(-2f, 0f, 72f), 11f, _config.continentalPurpleColor);
            BuildBridgeArchLandmark(_continentalRoot.transform, new Vector3(60f, 0f, -30f), 9f, _config.continentalPurpleColor);
        }

        /// <summary>광화문 광장: 기단 + 3층 문루 + 좌우 기둥.</summary>
        private void BuildGatewayLandmark(Transform parent, Vector3 pos, float s, Color accent)
        {
            Material stone = ProceduralVisuals.CreateLitMaterial(new Color(0.92f, 0.90f, 0.86f, 1f), 0.2f);
            Material glow = ProceduralVisuals.CreateEmissiveMaterial(accent, accent, 1.4f);
            var root = new GameObject("Landmark_Gateway");
            root.transform.SetParent(parent, false);
            root.transform.position = pos;
            CreateSlab(root.transform, "Base", new Vector3(0f, 0.45f * s, 0f), new Vector3(4.2f * s, 0.9f * s, 1.6f * s), stone);
            CreateSlab(root.transform, "GateL", new Vector3(-1.3f * s, 1.6f * s, 0f), new Vector3(0.5f * s, 1.4f * s, 0.9f * s), stone);
            CreateSlab(root.transform, "GateR", new Vector3(1.3f * s, 1.6f * s, 0f), new Vector3(0.5f * s, 1.4f * s, 0.9f * s), stone);
            CreateSlab(root.transform, "Roof", new Vector3(0f, 2.45f * s, 0f), new Vector3(4.6f * s, 0.22f * s, 1.9f * s), glow);
        }

        private void BuildNationalPhaseLayer()
        {
            _nationalRoot = new GameObject("Phase3_NationalLayer");
            _nationalRoot.transform.SetParent(transform, false);

            Material waterMat = ProceduralVisuals.CreateLitMaterial(_config.waterColor, 0.25f, true, MaterialThemeGroup.Water);
            Material shallowMat = ProceduralVisuals.CreateLitMaterial(_config.shallowWaterColor, 0.20f, true, MaterialThemeGroup.Water);
            Material landMat = ProceduralVisuals.CreateLitMaterial(_config.continentColor, 0.08f, true, MaterialThemeGroup.Continent);
            Material mountainMat = ProceduralVisuals.CreateLitMaterial(_config.mountainColor, 0.08f, true, MaterialThemeGroup.Mountain);

            CreateSlab(_nationalRoot.transform, "NationalOcean", new Vector3(0f, -0.55f, 0f), new Vector3(1100f, 0.3f, 920f), waterMat);

            // 18개 다층 유기적 한반도 지형 + 얕은 바다 테두리
            (Vector3 pos, Vector3 scale, float rotY)[] landBlocks =
            {
                (new Vector3(-10f, -0.15f, 76f), new Vector3(98f, 0.72f, 44f), -5f),
                (new Vector3(-16f, -0.15f, 52f), new Vector3(108f, 0.72f, 46f), 4f),
                (new Vector3(44f, -0.12f, 68f), new Vector3(64f, 0.78f, 62f), -10f),
                (new Vector3(-2f, -0.15f, 22f), new Vector3(112f, 0.72f, 48f), 3f),
                (new Vector3(48f, -0.12f, 24f), new Vector3(68f, 0.78f, 52f), -8f),
                (new Vector3(-20f, -0.15f, -8f), new Vector3(95f, 0.72f, 46f), 6f),
                (new Vector3(36f, -0.15f, -14f), new Vector3(78f, 0.74f, 52f), -4f),
                (new Vector3(-24f, -0.15f, -44f), new Vector3(74f, 0.72f, 44f), -6f),
                (new Vector3(28f, -0.15f, -48f), new Vector3(84f, 0.74f, 46f), 8f),
                (new Vector3(54f, -0.15f, -52f), new Vector3(46f, 0.72f, 38f), -12f),
                (new Vector3(-34f, -0.15f, -94f), new Vector3(42f, 0.68f, 22f), 12f), // 제주
                (new Vector3(96f, -0.15f, 36f), new Vector3(14f, 0.64f, 14f), 15f),  // 울릉도
                (new Vector3(116f, -0.15f, 30f), new Vector3(8f, 0.62f, 8f), 0f)     // 독도
            };

            for (int i = 0; i < landBlocks.Length; i++)
            {
                var b = landBlocks[i];
                var foam = CreateSlab(_nationalRoot.transform, $"KoreaFoam_{i}", new Vector3(b.pos.x, -0.36f, b.pos.z),
                    new Vector3(b.scale.x + 8f, 0.20f, b.scale.z + 8f), shallowMat);
                foam.transform.rotation = Quaternion.Euler(0f, b.rotY, 0f);

                var land = CreateSlab(_nationalRoot.transform, $"KoreaLand_{i}", b.pos, b.scale, landMat);
                land.transform.rotation = Quaternion.Euler(0f, b.rotY, 0f);
            }

            // 진짜 뾰족한 피라미드 산맥 (태백산맥, 소백산맥, 한라산)
            (Vector3 pos, Vector3 scale)[] mountains =
            {
                (new Vector3(52f, 0.15f, 82f), new Vector3(24f, 14f, 24f)),
                (new Vector3(58f, 0.15f, 56f), new Vector3(28f, 16f, 28f)),
                (new Vector3(56f, 0.15f, 28f), new Vector3(26f, 15f, 26f)),
                (new Vector3(44f, 0.15f, 2f), new Vector3(22f, 12f, 22f)),
                (new Vector3(22f, 0.15f, -18f), new Vector3(24f, 13f, 24f)),
                (new Vector3(4f, 0.15f, -38f), new Vector3(22f, 11f, 22f)),
                (new Vector3(-34f, 0.15f, -94f), new Vector3(18f, 11f, 18f)) // 한라산
            };

            for (int i = 0; i < mountains.Length; i++)
            {
                ProceduralVisuals.CreatePyramidObject($"KoreaPeak_{i}", _nationalRoot.transform, mountains[i].pos, mountains[i].scale, mountainMat);
            }

            // 8개 전국 주요 도시 허브
            var cities = new (int id, string name, Vector3 pos, bool coastal)[]
            {
                (300, "서울 메가허브", new Vector3(-2f, 0f, 68f), false),
                (301, "인천 항만공항", new Vector3(-42f, 0f, 60f), true),
                (302, "강릉 물류기지", new Vector3(64f, 0f, 66f), true),
                (303, "대전 중부허브", new Vector3(0f, 0f, 14f), false),
                (304, "대구 영남허브", new Vector3(40f, 0f, -18f), false),
                (305, "광주 호남허브", new Vector3(-32f, 0f, -44f), false),
                (306, "부산 글로벌항", new Vector3(58f, 0f, -56f), true),
                (307, "제주 국제허브", new Vector3(-34f, 0f, -94f), true)
            };

            for (int i = 0; i < cities.Length; i++)
            {
                var c = cities[i];
                CreateMacroHub(GamePhase.National, c.id, c.name, c.pos, true, 0d, c.coastal, _nationalRoot.transform);
            }

            BuildNamsanTowerLandmark(_nationalRoot.transform, new Vector3(-14f, 0f, 72f), 4.8f);
            BuildBridgeArchLandmark(_nationalRoot.transform, new Vector3(68f, 0f, -64f), 4.5f, _config.phase3RedColor);
        }

        private void BuildGlobalPhaseLayer()
        {
            _globalRoot = new GameObject("Phase4_GlobalLayer");
            _globalRoot.transform.SetParent(transform, false);

            Material oceanMat = ProceduralVisuals.CreateLitMaterial(_config.waterColor, 0.25f, true, MaterialThemeGroup.Water);
            Material shallowMat = ProceduralVisuals.CreateLitMaterial(_config.shallowWaterColor, 0.20f, true, MaterialThemeGroup.Water);
            Material landMat = ProceduralVisuals.CreateLitMaterial(_config.continentColor, 0.08f, true, MaterialThemeGroup.Continent);
            Material gridMat = ProceduralVisuals.CreateLitMaterial(_config.roadMarkingColor, 0.05f, true, MaterialThemeGroup.RoadMarking);
            Material iceMat = ProceduralVisuals.CreateLitMaterial(Color.white, 0.35f, true);

            CreateSlab(_globalRoot.transform, "GlobalOcean", new Vector3(0f, -0.85f, 0f), new Vector3(3200f, 0.5f, 2000f), oceanMat);

            for (int gx = -600; gx <= 600; gx += 150)
            {
                CreateSlab(_globalRoot.transform, $"Lon_{gx}", new Vector3(gx, -0.56f, 0f), new Vector3(2.0f, 0.06f, 1100f), gridMat);
            }
            for (int gz = -400; gz <= 400; gz += 160)
            {
                CreateSlab(_globalRoot.transform, $"Lat_{gz}", new Vector3(0f, -0.56f, gz), new Vector3(1600f, 0.06f, 2.0f), gridMat);
            }

            // 정교한 다층 대륙 실루엣 (태평양-유라시아 중심 투영)
            (Vector3 pos, Vector3 scale, float rotY)[] continents =
            {
                // 한반도 + 동아시아 + 시베리아
                (new Vector3(0f, -0.18f, 4f), new Vector3(34f, 0.9f, 58f), -5f),
                (new Vector3(-75f, -0.22f, 16f), new Vector3(135f, 0.85f, 120f), 8f),
                (new Vector3(-140f, -0.22f, 110f), new Vector3(240f, 0.82f, 95f), -4f),
                (new Vector3(-30f, -0.22f, 125f), new Vector3(145f, 0.82f, 75f), 10f),
                // 일본 열도
                (new Vector3(72f, -0.20f, -6f), new Vector3(26f, 0.85f, 82f), 22f),
                // 동남아 & 인도
                (new Vector3(-115f, -0.22f, -125f), new Vector3(95f, 0.80f, 90f), -12f),
                (new Vector3(-195f, -0.22f, -85f), new Vector3(88f, 0.82f, 110f), 6f),
                (new Vector3(-75f, -0.22f, -195f), new Vector3(95f, 0.75f, 42f), -10f),
                // 오세아니아
                (new Vector3(58f, -0.22f, -260f), new Vector3(140f, 0.80f, 96f), 6f),
                (new Vector3(165f, -0.22f, -295f), new Vector3(36f, 0.78f, 46f), 28f),
                // 중동 + 유럽
                (new Vector3(-255f, -0.22f, -36f), new Vector3(105f, 0.82f, 105f), -8f),
                (new Vector3(-345f, -0.22f, 96f), new Vector3(145f, 0.82f, 110f), 6f),
                (new Vector3(-420f, -0.22f, 148f), new Vector3(44f, 0.82f, 62f), -10f), // 영국
                (new Vector3(-355f, -0.22f, 195f), new Vector3(110f, 0.82f, 65f), 15f), // 스칸디나비아
                // 아프리카
                (new Vector3(-365f, -0.22f, -82f), new Vector3(155f, 0.82f, 110f), -6f),
                (new Vector3(-345f, -0.22f, -185f), new Vector3(105f, 0.82f, 125f), 8f),
                // 북아메리카
                (new Vector3(295f, -0.22f, 140f), new Vector3(195f, 0.82f, 120f), -12f),
                (new Vector3(395f, -0.22f, 95f), new Vector3(175f, 0.82f, 115f), 8f),
                (new Vector3(335f, -0.22f, 10f), new Vector3(72f, 0.80f, 82f), -28f), // 멕시코/중미
                // 남아메리카
                (new Vector3(435f, -0.22f, -110f), new Vector3(135f, 0.82f, 115f), -8f),
                (new Vector3(430f, -0.22f, -230f), new Vector3(74f, 0.82f, 130f), 14f)
            };

            for (int i = 0; i < continents.Length; i++)
            {
                var c = continents[i];
                var rim = CreateSlab(_globalRoot.transform, $"WorldFoam_{i}", new Vector3(c.pos.x, -0.45f, c.pos.z),
                    new Vector3(c.scale.x + 14f, 0.25f, c.scale.z + 14f), shallowMat);
                rim.transform.rotation = Quaternion.Euler(0f, c.rotY, 0f);

                var land = CreateSlab(_globalRoot.transform, $"WorldLand_{i}", c.pos, c.scale, landMat);
                land.transform.rotation = Quaternion.Euler(0f, c.rotY, 0f);
            }

            // 북극 빙하 장식
            CreateSlab(_globalRoot.transform, "ArcticIce1", new Vector3(0f, -0.2f, 275f), new Vector3(680f, 0.55f, 55f), iceMat);
            CreateSlab(_globalRoot.transform, "ArcticIce2", new Vector3(-260f, -0.2f, 255f), new Vector3(240f, 0.55f, 48f), iceMat);

            var globals = new (int id, string name, Vector3 pos, bool coastal)[]
            {
                (400, "SEOUL", new Vector3(0f, 0f, 6f), true),
                (401, "TOKYO", new Vector3(74f, 0f, -10f), true),
                (402, "SHANGHAI", new Vector3(-68f, 0f, -26f), true),
                (403, "SINGAPORE", new Vector3(-115f, 0f, -162f), true),
                (404, "DUBAI", new Vector3(-250f, 0f, -45f), true),
                (405, "LONDON", new Vector3(-415f, 0f, 145f), true),
                (406, "PARIS", new Vector3(-365f, 0f, 102f), false),
                (407, "LA", new Vector3(295f, 0f, 75f), true),
                (408, "NEW YORK", new Vector3(445f, 0f, 118f), true),
                (409, "SYDNEY", new Vector3(95f, 0f, -275f), true)
            };

            for (int i = 0; i < globals.Length; i++)
            {
                var g = globals[i];
                CreateMacroHub(GamePhase.Global, g.id, g.name, g.pos, true, 0d, g.coastal, _globalRoot.transform);
            }

            // 글로벌 랜드마크 6종
            BuildEiffelTowerLandmark(_globalRoot.transform, new Vector3(-365f, 0f, 126f), 14f);
            BuildSkyscraperLandmark(_globalRoot.transform, new Vector3(445f, 0f, 146f), 14f, _config.phase4GoldColor); // NYC
            BuildSkyscraperLandmark(_globalRoot.transform, new Vector3(-250f, 0f, -22f), 17f, _config.boostedRouteLineColor); // Dubai
            BuildNamsanTowerLandmark(_globalRoot.transform, new Vector3(0f, 0f, 28f), 13f); // Seoul
            BuildOperaShellsLandmark(_globalRoot.transform, new Vector3(115f, 0f, -265f), 14f); // Sydney
            BuildNamsanTowerLandmark(_globalRoot.transform, new Vector3(74f, 0f, 12f), 12f, _config.phase3RedColor); // Tokyo

            // 천천히 이동하는 미니 구름 10개
            Material cloudMat = ProceduralVisuals.CreateLitMaterial(new Color(1f, 1f, 1f, 0.92f), 0.1f, true);
            var rng = new System.Random(909);
            for (int c = 0; c < 10; c++)
            {
                var cloudGo = new GameObject($"GlobalCloud_{c}");
                cloudGo.transform.SetParent(_globalRoot.transform, false);
                cloudGo.transform.localPosition = new Vector3(Mathf.Lerp(-550f, 550f, (float)rng.NextDouble()), 68f + c * 4f, Mathf.Lerp(-280f, 240f, (float)rng.NextDouble()));
                CreateSlab(cloudGo.transform, "Puff1", Vector3.zero, new Vector3(36f, 6f, 18f), cloudMat);
                CreateSlab(cloudGo.transform, "Puff2", new Vector3(12f, 4f, 4f), new Vector3(22f, 7f, 14f), cloudMat);
                _globalClouds.Add(cloudGo.transform);
            }
        }

        // ─── 3D 랜드마크 생성기 ───

        private void BuildNamsanTowerLandmark(Transform parent, Vector3 pos, float s, Color? topColor = null)
        {
            Color tip = topColor ?? _config.mintPrimaryColor;
            Material white = ProceduralVisuals.CreateLitMaterial(Color.white, 0.25f);
            Material accent = ProceduralVisuals.CreateEmissiveMaterial(tip, tip, 1.8f);
            var root = new GameObject("Landmark_Tower");
            root.transform.SetParent(parent, false);
            root.transform.position = pos;
            CreateCyl(root.transform, "Shaft", new Vector3(0f, 2.2f * s, 0f), new Vector3(0.32f * s, 2.2f * s, 0.32f * s), white);
            CreateCyl(root.transform, "Deck", new Vector3(0f, 3.6f * s, 0f), new Vector3(0.95f * s, 0.35f * s, 0.95f * s), accent);
            CreateCyl(root.transform, "Spire", new Vector3(0f, 4.7f * s, 0f), new Vector3(0.10f * s, 0.85f * s, 0.10f * s), white);
        }

        private void BuildSkyscraperLandmark(Transform parent, Vector3 pos, float s, Color glowColor)
        {
            Material white = ProceduralVisuals.CreateLitMaterial(Color.white, 0.3f);
            Material glow = ProceduralVisuals.CreateEmissiveMaterial(glowColor, glowColor, 1.6f);
            var root = new GameObject("Landmark_Skyscraper");
            root.transform.SetParent(parent, false);
            root.transform.position = pos;
            CreateSlab(root.transform, "Tier1", new Vector3(0f, 1.8f * s, 0f), new Vector3(1.2f * s, 3.6f * s, 1.2f * s), white);
            CreateSlab(root.transform, "Tier2", new Vector3(0f, 4.1f * s, 0f), new Vector3(0.8f * s, 1.4f * s, 0.8f * s), white);
            ProceduralVisuals.CreatePyramidObject("Spire", root.transform, new Vector3(0f, 4.8f * s, 0f), new Vector3(0.7f * s, 1.6f * s, 0.7f * s), glow);
        }

        private void BuildEiffelTowerLandmark(Transform parent, Vector3 pos, float s)
        {
            Material gold = ProceduralVisuals.CreateLitMaterial(_config.phase4GoldColor, 0.35f);
            var root = new GameObject("Landmark_Eiffel");
            root.transform.SetParent(parent, false);
            root.transform.position = pos;
            ProceduralVisuals.CreatePyramidObject("EiffelBase", root.transform, Vector3.zero, new Vector3(1.6f * s, 4.2f * s, 1.6f * s), gold);
            CreateSlab(root.transform, "Deck1", new Vector3(0f, 1.4f * s, 0f), new Vector3(1.2f * s, 0.25f * s, 1.2f * s), gold);
        }

        private void BuildBridgeArchLandmark(Transform parent, Vector3 pos, float s, Color accent)
        {
            Material mat = ProceduralVisuals.CreateLitMaterial(accent, 0.25f);
            var root = new GameObject("Landmark_Bridge");
            root.transform.SetParent(parent, false);
            root.transform.position = pos;
            CreateSlab(root.transform, "Deck", new Vector3(0f, 0.5f * s, 0f), new Vector3(4.2f * s, 0.2f * s, 0.7f * s), mat);
            CreateSlab(root.transform, "TowerL", new Vector3(-1.2f * s, 1.3f * s, 0f), new Vector3(0.3f * s, 1.8f * s, 0.5f * s), mat);
            CreateSlab(root.transform, "TowerR", new Vector3(1.2f * s, 1.3f * s, 0f), new Vector3(0.3f * s, 1.8f * s, 0.5f * s), mat);
        }

        private void BuildOperaShellsLandmark(Transform parent, Vector3 pos, float s)
        {
            Material white = ProceduralVisuals.CreateLitMaterial(Color.white, 0.35f);
            var root = new GameObject("Landmark_Opera");
            root.transform.SetParent(parent, false);
            root.transform.position = pos;
            for (int i = 0; i < 3; i++)
            {
                ProceduralVisuals.CreatePyramidObject($"Shell_{i}", root.transform, new Vector3((i - 1) * 0.9f * s, 0f, 0f),
                    new Vector3(0.95f * s, (1.4f + i * 0.35f) * s, 1.1f * s), white);
            }
        }

        private void CreateMacroHub(
            GamePhase phase,
            int hubId,
            string hubName,
            Vector3 pos,
            bool unlocked,
            double buildCost,
            bool isCoastal,
            Transform parent)
        {
            var go = new GameObject($"Hub_{phase}_{hubName}");
            go.transform.SetParent(parent, false);
            var hub = go.AddComponent<MacroHubNode>();
            hub.Initialize(hubId, phase, hubName, pos, unlocked, buildCost, isCoastal, _config);
            _hubsByPhase[phase].Add(hub);
            _allHubsById[hubId] = hub;
        }

        private void SpawnCitySkylineCluster(
            Transform parent,
            Vector3 center,
            System.Random rng,
            int count,
            float radius,
            float minW,
            float minH,
            float maxH,
            Material lampMat)
        {
            for (int i = 0; i < count; i++)
            {
                float angle = (float)(rng.NextDouble() * Mathf.PI * 2f);
                float dist = Mathf.Lerp(5.8f, radius, (float)rng.NextDouble());
                Vector3 p = center + new Vector3(Mathf.Cos(angle) * dist, 0f, Mathf.Sin(angle) * dist);
                float w = minW + (float)rng.NextDouble() * 3.4f;
                float d = minW + (float)rng.NextDouble() * 3.4f;
                float h = Mathf.Lerp(minH, maxH, (float)rng.NextDouble());

                int colorIdx = rng.Next(_config.buildingColors.Length);
                MaterialThemeGroup grp = (MaterialThemeGroup)((int)MaterialThemeGroup.Building0 + colorIdx);
                Material bMat = ProceduralVisuals.CreateLitMaterial(_config.buildingColors[colorIdx], 0.08f, true, grp);

                CreateSlab(parent, "CityClusterBldg", new Vector3(p.x, h * 0.5f - 0.05f, p.z), new Vector3(w, h, d), bMat);

                if (h > 4.2f && rng.NextDouble() < 0.45)
                {
                    CreateSlab(parent, "CityClusterBand", new Vector3(p.x, h * 0.72f, p.z), new Vector3(w + 0.1f, 0.25f, d + 0.1f), lampMat);
                }
            }
        }

        private static GameObject CreateSlab(Transform parent, string name, Vector3 pos, Vector3 scale, Material mat)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = scale;
            Destroy(go.GetComponent<Collider>());
            go.GetComponent<MeshRenderer>().sharedMaterial = mat;
            return go;
        }

        private static void CreateCyl(Transform parent, string name, Vector3 pos, Vector3 scale, Material mat)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = scale;
            Destroy(go.GetComponent<Collider>());
            go.GetComponent<MeshRenderer>().sharedMaterial = mat;
        }
    }
}
