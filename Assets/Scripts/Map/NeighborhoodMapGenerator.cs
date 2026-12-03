using System.Collections.Generic;
using OneSecondDelivery.Core;
using UnityEngine;
using UnityEngine.UI;

namespace OneSecondDelivery.Map
{
    /// <summary>
    /// Phase 1 (동네) 화이트/웜 그레이 2.5D 미니어처 동네 맵.
    /// 고밀도 L자·계단형 건축, 도로명 바닥 텍스트, 가게별 고유 어닝/쇼윈도, 공원 연못/데크, 외곽 실루엣 확장 도시를 생성한다.
    /// </summary>
    public sealed class NeighborhoodMapGenerator : MonoBehaviour
    {
        private readonly List<ShopNode> _shops = new List<ShopNode>();
        private readonly List<DestinationNode> _destinations = new List<DestinationNode>();
        private readonly List<Rect> _solidObstacles = new List<Rect>();
        private readonly List<Rect> _sidewalkLoops = new List<Rect>();

        private Transform _mapRoot;
        private GameObject _detailVisualsRoot;
        private Transform _hubRipple;
        private MeshRenderer _hubRippleRenderer;
        private Color _hubColor;

        public RoadGraph Graph { get; private set; }
        public IReadOnlyList<ShopNode> Shops => _shops;
        public IReadOnlyList<DestinationNode> Destinations => _destinations;
        public IReadOnlyList<Rect> SolidObstacles => _solidObstacles;
        public IReadOnlyList<Rect> SidewalkLoops => _sidewalkLoops;
        public ObjectPool<ParcelBox> ParcelPool { get; private set; }
        public Bounds MapBounds { get; private set; }

        public void Generate(GameConfig config)
        {
            if (_mapRoot != null) Destroy(_mapRoot.gameObject);

            _shops.Clear();
            _destinations.Clear();
            _solidObstacles.Clear();
            _sidewalkLoops.Clear();
            Graph = new RoadGraph();

            _mapRoot = new GameObject("NeighborhoodMapRoot").transform;
            _mapRoot.SetParent(transform, false);

            _detailVisualsRoot = new GameObject("NeighborhoodDetails");
            _detailVisualsRoot.transform.SetParent(_mapRoot, false);

            var poolRoot = new GameObject("ParcelBoxPool").transform;
            poolRoot.SetParent(_detailVisualsRoot.transform, false);
            ParcelPool = new ObjectPool<ParcelBox>(() => ParcelBox.Create(poolRoot, config), poolRoot, 80);

            var rng = new System.Random(config.mapSeed);

            int cols = Mathf.Max(4, config.gridCols);
            int rows = Mathf.Max(4, config.gridRows);
            int mainCol = Mathf.Clamp(cols / 2, 2, cols - 3);
            int mainRow = Mathf.Clamp(rows / 2, 2, rows - 3);

            float[] xCoords = BuildAxisCoordinates(cols, config.cellWidth, out float totalWidth);
            float[] zCoords = BuildAxisCoordinates(rows, config.cellDepth, out float totalDepth);
            MapBounds = new Bounds(Vector3.zero, new Vector3(totalWidth, 4f, totalDepth));

            CreateNeighborhoodPlazaBase(config, totalWidth, totalDepth);
            BuildRoadNetwork(config, cols, rows, mainCol, mainRow, xCoords, zCoords, totalWidth, totalDepth);

            var shopBlocks = new List<Vector2Int>
            {
                new Vector2Int(Mathf.Clamp(mainCol - 1, 1, cols - 2), Mathf.Clamp(mainRow, 1, rows - 2)),
                new Vector2Int(Mathf.Clamp(mainCol + 1, 1, cols - 2), Mathf.Clamp(mainRow - 1, 1, rows - 2)),
                new Vector2Int(Mathf.Clamp(mainCol, 1, cols - 2), Mathf.Clamp(mainRow + 1, 1, rows - 2)),
                new Vector2Int(Mathf.Clamp(mainCol - 2, 1, cols - 2), Mathf.Clamp(mainRow - 1, 1, rows - 2)),
                new Vector2Int(Mathf.Clamp(mainCol + 2, 1, cols - 2), Mathf.Clamp(mainRow + 2, 1, rows - 2)),
                new Vector2Int(Mathf.Clamp(mainCol - 3, 1, cols - 2), Mathf.Clamp(mainRow + 2, 1, rows - 2)),
                new Vector2Int(Mathf.Clamp(mainCol + 3, 1, cols - 2), Mathf.Clamp(mainRow - 2, 1, rows - 2)),
                new Vector2Int(Mathf.Clamp(mainCol - 3, 1, cols - 2), Mathf.Clamp(mainRow - 2, 1, rows - 2))
            };

            Color[] shopAwningColors =
            {
                config.phase2OrangeColor,
                config.phase3RedColor,
                config.mintPrimaryColor,
                config.phase4BlueColor,
                new Color(0.95f, 0.34f, 0.36f),
                new Color(0.96f, 0.56f, 0.68f),
                new Color(0.14f, 0.48f, 0.78f),
                new Color(0.68f, 0.38f, 0.88f)
            };

            var shopBlockSet = new HashSet<Vector2Int>(shopBlocks);
            var reservedShopZones = new List<Rect>();

            for (int i = 0; i < shopBlocks.Count; i++)
            {
                Vector2Int blk = shopBlocks[i];
                string shopName = config.shopNames != null && i < config.shopNames.Length
                    ? config.shopNames[i]
                    : $"가게 {i + 1}";

                CreateShopInBlock(i, shopName, shopAwningColors[i % shopAwningColors.Length], blk, xCoords, zCoords, mainCol, mainRow, config, reservedShopZones);
            }

            CreateCityBlocksAndParks(config, rng, cols, rows, mainCol, mainRow, xCoords, zCoords, reservedShopZones);
            CreateOuterNeighborhoodSilhouette(config, rng, totalWidth, totalDepth);
            CreateDestinations(config, cols, rows, mainCol, mainRow, xCoords, zCoords, shopBlockSet);
            CreateHubLocationPin(config, xCoords[mainCol], zCoords[Mathf.Min(rows - 2, mainRow + 2)]);
        }

        public void SetPhaseVisibility(bool active)
        {
            if (_mapRoot != null && _mapRoot.gameObject.activeSelf != active)
            {
                _mapRoot.gameObject.SetActive(active);
            }
        }

        public void ResetAllShopQueues()
        {
            for (int i = 0; i < _shops.Count; i++)
            {
                _shops[i].ResetQueue();
            }
        }

        private void Update()
        {
            if (_hubRipple == null || _hubRippleRenderer == null) return;

            float t = Mathf.Repeat(Time.time * 0.65f, 1f);
            float scale = Mathf.Lerp(1.1f, 3.8f, t);
            _hubRipple.localScale = new Vector3(scale, scale, 1f);

            Color c = _hubColor;
            c.a = Mathf.Lerp(0.45f, 0f, t);
            _hubRippleRenderer.material.color = c;
        }

        private static float[] BuildAxisCoordinates(int count, float step, out float totalSpan)
        {
            var coords = new float[count];
            totalSpan = (count - 1) * step;
            float half = totalSpan * 0.5f;
            for (int i = 0; i < count; i++) coords[i] = -half + i * step;
            return coords;
        }

        private void CreateNeighborhoodPlazaBase(GameConfig config, float width, float depth)
        {
            var basePlate = GameObject.CreatePrimitive(PrimitiveType.Cube);
            basePlate.name = "NeighborhoodBasePlate";
            basePlate.transform.SetParent(_detailVisualsRoot.transform, false);
            basePlate.transform.position = new Vector3(0f, -0.05f, 0f);
            basePlate.transform.localScale = new Vector3(width + 58f, 0.1f, depth + 44f);
            Destroy(basePlate.GetComponent<Collider>());
            basePlate.GetComponent<MeshRenderer>().sharedMaterial =
                ProceduralVisuals.CreateLitMaterial(config.groundColor, 0.06f, true, MaterialThemeGroup.Ground);
        }

        private void BuildRoadNetwork(
            GameConfig config,
            int cols,
            int rows,
            int mainCol,
            int mainRow,
            float[] xCoords,
            float[] zCoords,
            float totalWidth,
            float totalDepth)
        {
            var roadsRoot = new GameObject("Roads").transform;
            roadsRoot.SetParent(_detailVisualsRoot.transform, false);
            Material roadMat = ProceduralVisuals.CreateLitMaterial(config.roadColor, 0.05f, true, MaterialThemeGroup.Road);
            Material markingMat = ProceduralVisuals.CreateLitMaterial(config.roadMarkingColor, 0.04f, true, MaterialThemeGroup.RoadMarking);

            var gridNodes = new RoadNode[cols, rows];
            for (int c = 0; c < cols; c++)
            {
                for (int r = 0; r < rows; r++)
                {
                    bool isMain = c == mainCol || r == mainRow;
                    gridNodes[c, r] = Graph.AddNode(new Vector3(xCoords[c], 0f, zCoords[r]), isMain);
                }
            }

            for (int c = 0; c < cols; c++)
            {
                for (int r = 0; r < rows; r++)
                {
                    if (c + 1 < cols) Graph.ConnectBidirectional(gridNodes[c, r], gridNodes[c + 1, r]);
                    if (r + 1 < rows) Graph.ConnectBidirectional(gridNodes[c, r], gridNodes[c, r + 1]);
                }
            }

            float extraMargin = 32f;
            for (int c = 0; c < cols; c++)
            {
                bool isMain = c == mainCol;
                float width = isMain ? config.mainAvenueWidth : config.alleyWidth;
                CreateRoadStrip(roadsRoot, $"Road_V_{c}", new Vector3(xCoords[c], 0.031f, 0f), new Vector3(width, 0.022f, totalDepth + extraMargin), roadMat);

                if (isMain)
                {
                    for (float z = -totalDepth * 0.5f - 6f; z <= totalDepth * 0.5f + 6f; z += 2.6f)
                    {
                        CreateRoadStrip(roadsRoot, $"Dash_V_{z:F1}", new Vector3(xCoords[c], 0.048f, z), new Vector3(0.14f, 0.006f, 1.15f), markingMat);
                    }
                }
            }

            for (int r = 0; r < rows; r++)
            {
                bool isMain = r == mainRow;
                float width = isMain ? config.mainAvenueWidth : config.alleyWidth;
                CreateRoadStrip(roadsRoot, $"Road_H_{r}", new Vector3(0f, 0.036f, zCoords[r]), new Vector3(totalWidth + extraMargin, 0.022f, width), roadMat);

                if (isMain)
                {
                    for (float x = -totalWidth * 0.5f - 8f; x <= totalWidth * 0.5f + 8f; x += 2.6f)
                    {
                        CreateRoadStrip(roadsRoot, $"Dash_H_{x:F1}", new Vector3(x, 0.052f, zCoords[r]), new Vector3(1.15f, 0.006f, 0.14f), markingMat);
                    }
                }
            }

            // 횡단보도 + 도로명 바닥 텍스트 (art_reference.jpg 느낌)
            for (int s = -2; s <= 2; s++)
            {
                CreateRoadStrip(roadsRoot, $"Crosswalk_A_{s}",
                    new Vector3(xCoords[mainCol] + s * 0.44f, 0.050f, zCoords[mainRow] + 1.65f),
                    new Vector3(0.20f, 0.006f, 0.80f), markingMat);
                CreateRoadStrip(roadsRoot, $"Crosswalk_B_{s}",
                    new Vector3(xCoords[mainCol] + 1.65f, 0.050f, zCoords[mainRow] + s * 0.44f),
                    new Vector3(0.80f, 0.006f, 0.20f), markingMat);
            }

            CreateRoadNameLabel(roadsRoot, "잔다리로", new Vector3(xCoords[mainCol] - 0.55f, 0.056f, zCoords[mainRow] - 5.5f), vertical: true);
            CreateRoadNameLabel(roadsRoot, "배달로 9길", new Vector3(xCoords[Mathf.Max(0, mainCol - 2)], 0.056f, zCoords[Mathf.Min(rows - 1, 2)] + 4.0f), vertical: true);
            CreateRoadNameLabel(roadsRoot, "로켓대로", new Vector3(xCoords[mainCol] - 8.5f, 0.056f, zCoords[mainRow] + 0.55f), vertical: false);
            CreateRoadNameLabel(roadsRoot, "번개길 5길", new Vector3(xCoords[Mathf.Min(cols - 1, mainCol + 1)], 0.056f, zCoords[Mathf.Min(rows - 1, 3)] - 3.6f), vertical: true);
        }

        private static void CreateRoadNameLabel(Transform parent, string roadName, Vector3 pos, bool vertical)
        {
            var go = new GameObject($"RoadLabel_{roadName}");
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            go.transform.rotation = Quaternion.Euler(90f, vertical ? -90f : 0f, 0f);
            go.transform.localScale = Vector3.one * 0.024f;

            var canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.sortingOrder = 2;
            canvas.GetComponent<RectTransform>().sizeDelta = new Vector2(220f, 46f);

            var txtGo = new GameObject("Text");
            txtGo.transform.SetParent(go.transform, false);
            var txt = txtGo.AddComponent<Text>();
            txt.font = ProceduralVisuals.GetUIFont(22);
            txt.fontSize = 22;
            txt.fontStyle = FontStyle.Bold;
            txt.alignment = TextAnchor.MiddleCenter;
            txt.color = new Color(0.95f, 0.97f, 1f, 0.88f);
            txt.text = roadName;
            txt.horizontalOverflow = HorizontalWrapMode.Overflow;
            var r = txtGo.GetComponent<RectTransform>();
            r.anchorMin = Vector2.zero;
            r.anchorMax = Vector2.one;
            r.offsetMin = Vector2.zero;
            r.offsetMax = Vector2.zero;
        }

        private static void CreateRoadStrip(Transform parent, string name, Vector3 pos, Vector3 scale, Material mat)
        {
            var strip = GameObject.CreatePrimitive(PrimitiveType.Cube);
            strip.name = name;
            strip.transform.SetParent(parent, false);
            strip.transform.position = pos;
            strip.transform.localScale = scale;
            Destroy(strip.GetComponent<Collider>());
            strip.GetComponent<MeshRenderer>().sharedMaterial = mat;
        }

        private void CreateShopInBlock(
            int shopIndex,
            string shopName,
            Color awningColor,
            Vector2Int block,
            float[] xCoords,
            float[] zCoords,
            int mainCol,
            int mainRow,
            GameConfig config,
            List<Rect> reservedZones)
        {
            Rect blockRect = GetBuildableBlockRect(block.x, block.y, xCoords, zCoords, mainCol, mainRow, config);
            Vector3 buildingCenter = new Vector3(blockRect.center.x - 0.8f, 0f, blockRect.yMin + 1.35f);
            Vector3 roadAnchor = new Vector3(buildingCenter.x, 0f, zCoords[block.y] + GetRoadHalfWidth(block.y == mainRow, config) * 0.5f);
            Vector3 stackOrigin = new Vector3(buildingCenter.x + 1.25f, 0f, buildingCenter.z - 0.25f);

            reservedZones.Add(new Rect(blockRect.xMin, blockRect.yMin, blockRect.width, 3.2f));
            _solidObstacles.Add(new Rect(buildingCenter.x - 1.18f, buildingCenter.z - 1.02f, 2.36f, 2.04f));

            var shopGo = new GameObject($"Shop_{shopName}");
            shopGo.transform.SetParent(_detailVisualsRoot.transform, false);

            // 1. 하단 보도 베이스 블록 (상가 기초 바닥)
            var baseSlab = GameObject.CreatePrimitive(PrimitiveType.Cube);
            baseSlab.name = "ShopFoundation";
            baseSlab.transform.SetParent(shopGo.transform, false);
            baseSlab.transform.position = new Vector3(buildingCenter.x, 0.06f, buildingCenter.z - 0.12f);
            baseSlab.transform.localScale = new Vector3(2.45f, 0.12f, 2.30f);
            Destroy(baseSlab.GetComponent<Collider>());
            baseSlab.GetComponent<MeshRenderer>().sharedMaterial =
                ProceduralVisuals.CreateLitMaterial(new Color(0.32f, 0.34f, 0.38f), 0.18f, true, MaterialThemeGroup.Building0);

            // 2. 상점 메인 건물 본체 (가게별 시그니처 컬러 외벽 + 상단 컬러 지붕 테두리)
            Color[] shopWallColors =
            {
                new Color(1.00f, 0.88f, 0.42f), // 0: 바삭치킨 - 골든 옐로우
                new Color(1.00f, 0.93f, 0.84f), // 1: 화덕피자 - 따뜻한 크림
                new Color(0.74f, 0.96f, 0.90f), // 2: 달콤카페 - 산뜻한 민트 크림
                new Color(0.82f, 0.92f, 1.00f)  // 3: 번개마트 - 밝은 스카이 화이트
            };
            Color[] shopStripeColors =
            {
                new Color(0.96f, 0.30f, 0.14f), // 0: 바삭치킨 - 레드 오렌지
                new Color(0.18f, 0.68f, 0.34f), // 1: 화덕피자 - 이탈리안 그린
                new Color(0.36f, 0.24f, 0.18f), // 2: 달콤카페 - 에스프레소 브라운
                new Color(1.00f, 0.86f, 0.14f)  // 3: 번개마트 - 일렉트릭 옐로우
            };
            Color wallCol = shopWallColors[shopIndex % shopWallColors.Length];
            Color stripeCol = shopStripeColors[shopIndex % shopStripeColors.Length];

            var bldg = GameObject.CreatePrimitive(PrimitiveType.Cube);
            bldg.name = "ShopBuilding";
            bldg.transform.SetParent(shopGo.transform, false);
            bldg.transform.position = new Vector3(buildingCenter.x, 0.96f, buildingCenter.z);
            bldg.transform.localScale = new Vector3(2.26f, 1.84f, 1.94f);
            Destroy(bldg.GetComponent<Collider>());
            bldg.GetComponent<MeshRenderer>().sharedMaterial =
                ProceduralVisuals.CreateLitMaterial(wallCol, 0.18f, true);

            // 상점 지붕 컬러 띠 (멀리서도 건물 구분이 확실하도록)
            var roofBand = GameObject.CreatePrimitive(PrimitiveType.Cube);
            roofBand.name = "ShopRoofBand";
            roofBand.transform.SetParent(shopGo.transform, false);
            roofBand.transform.position = new Vector3(buildingCenter.x, 1.92f, buildingCenter.z);
            roofBand.transform.localScale = new Vector3(2.40f, 0.20f, 2.08f);
            Destroy(roofBand.GetComponent<Collider>());
            roofBand.GetComponent<MeshRenderer>().sharedMaterial =
                ProceduralVisuals.CreateLitMaterial(awningColor, 0.24f, true);

            // 3. 전면 돌출 경사 줄무늬 어닝 (차양막) + 컬러 마감 트림
            var awning = GameObject.CreatePrimitive(PrimitiveType.Cube);
            awning.name = "ShopAwning";
            awning.transform.SetParent(shopGo.transform, false);
            awning.transform.position = new Vector3(buildingCenter.x, 1.72f, buildingCenter.z - 0.68f);
            awning.transform.rotation = Quaternion.Euler(18f, 0f, 0f);
            awning.transform.localScale = new Vector3(2.40f, 0.15f, 1.28f);
            Destroy(awning.GetComponent<Collider>());
            awning.GetComponent<MeshRenderer>().sharedMaterial = ProceduralVisuals.CreateLitMaterial(awningColor, 0.22f, true);

            // 어닝 줄무늬 3개
            for (int st = -1; st <= 1; st++)
            {
                var stripe = GameObject.CreatePrimitive(PrimitiveType.Cube);
                stripe.name = $"AwningStripe_{st + 1}";
                stripe.transform.SetParent(shopGo.transform, false);
                stripe.transform.position = new Vector3(buildingCenter.x + st * 0.72f, 1.74f, buildingCenter.z - 0.68f);
                stripe.transform.rotation = Quaternion.Euler(18f, 0f, 0f);
                stripe.transform.localScale = new Vector3(0.32f, 0.16f, 1.29f);
                Destroy(stripe.GetComponent<Collider>());
                stripe.GetComponent<MeshRenderer>().sharedMaterial = ProceduralVisuals.CreateLitMaterial(stripeCol, 0.22f, true);
            }

            var awningTrim = GameObject.CreatePrimitive(PrimitiveType.Cube);
            awningTrim.name = "AwningTrim";
            awningTrim.transform.SetParent(shopGo.transform, false);
            awningTrim.transform.position = new Vector3(buildingCenter.x, 1.53f, buildingCenter.z - 1.28f);
            awningTrim.transform.localScale = new Vector3(2.42f, 0.09f, 0.10f);
            Destroy(awningTrim.GetComponent<Collider>());
            awningTrim.GetComponent<MeshRenderer>().sharedMaterial =
                ProceduralVisuals.CreateLitMaterial(new Color(0.99f, 0.98f, 0.95f), 0.20f, true);

            // 4. 전면 유리 출입문 (우측) & 쇼윈도 (좌측)
            var doorFrame = GameObject.CreatePrimitive(PrimitiveType.Cube);
            doorFrame.name = "DoorFrame";
            doorFrame.transform.SetParent(shopGo.transform, false);
            doorFrame.transform.position = new Vector3(buildingCenter.x + 0.52f, 0.64f, buildingCenter.z - 0.93f);
            doorFrame.transform.localScale = new Vector3(0.68f, 1.24f, 0.06f);
            Destroy(doorFrame.GetComponent<Collider>());
            doorFrame.GetComponent<MeshRenderer>().sharedMaterial =
                ProceduralVisuals.CreateLitMaterial(new Color(0.18f, 0.20f, 0.24f), 0.25f, true);

            var doorGlass = GameObject.CreatePrimitive(PrimitiveType.Cube);
            doorGlass.name = "DoorGlass";
            doorGlass.transform.SetParent(shopGo.transform, false);
            doorGlass.transform.position = new Vector3(buildingCenter.x + 0.52f, 0.66f, buildingCenter.z - 0.95f);
            doorGlass.transform.localScale = new Vector3(0.52f, 1.04f, 0.04f);
            Destroy(doorGlass.GetComponent<Collider>());
            doorGlass.GetComponent<MeshRenderer>().sharedMaterial =
                ProceduralVisuals.CreateLitMaterial(new Color(1f, 0.94f, 0.80f, 0.85f), 0.35f, true, MaterialThemeGroup.StreetLamp);

            var winFrame = GameObject.CreatePrimitive(PrimitiveType.Cube);
            winFrame.name = "ShowcaseFrame";
            winFrame.transform.SetParent(shopGo.transform, false);
            winFrame.transform.position = new Vector3(buildingCenter.x - 0.38f, 0.72f, buildingCenter.z - 0.93f);
            winFrame.transform.localScale = new Vector3(1.06f, 0.88f, 0.06f);
            Destroy(winFrame.GetComponent<Collider>());
            winFrame.GetComponent<MeshRenderer>().sharedMaterial =
                ProceduralVisuals.CreateLitMaterial(new Color(0.18f, 0.20f, 0.24f), 0.25f, true);

            var winGlass = GameObject.CreatePrimitive(PrimitiveType.Cube);
            winGlass.name = "ShowcaseGlass";
            winGlass.transform.SetParent(shopGo.transform, false);
            winGlass.transform.position = new Vector3(buildingCenter.x - 0.38f, 0.72f, buildingCenter.z - 0.95f);
            winGlass.transform.localScale = new Vector3(0.92f, 0.74f, 0.04f);
            Destroy(winGlass.GetComponent<Collider>());
            winGlass.GetComponent<MeshRenderer>().sharedMaterial =
                ProceduralVisuals.CreateLitMaterial(new Color(1f, 0.92f, 0.72f, 1f), 0.35f, true, MaterialThemeGroup.StreetLamp);

            // 5. 가게별 고유 옥상 간판 & 시그니처 소품
            Transform mainSignTransform = null;
            MeshRenderer mainSignRenderer = null;

            int shopStyle = shopIndex % 4;
            if (shopStyle == 0) // 바삭치킨 / 킹스버거: 3D 대형 버킷 조형물 + 네온 간판 + A형 입간판
            {
                var bucket = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                bucket.name = "ChickenBucketSign";
                bucket.transform.SetParent(shopGo.transform, false);
                bucket.transform.position = new Vector3(buildingCenter.x, 2.38f, buildingCenter.z - 0.05f);
                bucket.transform.localScale = new Vector3(0.86f, 0.42f, 0.86f);
                Destroy(bucket.GetComponent<Collider>());
                var signMat = ProceduralVisuals.CreateEmissiveMaterial(new Color(1f, 0.72f, 0.12f), new Color(1f, 0.56f, 0.04f), 2.1f);
                bucket.GetComponent<MeshRenderer>().sharedMaterial = signMat;
                mainSignTransform = bucket.transform;
                mainSignRenderer = bucket.GetComponent<MeshRenderer>();

                // 버킷 위 바삭한 황금 치킨 조각 3개
                Material crispyMat = ProceduralVisuals.CreateLitMaterial(new Color(0.92f, 0.50f, 0.10f), 0.28f, true);
                for (int k = 0; k < 3; k++)
                {
                    float ang = k * 120f * Mathf.Deg2Rad;
                    var drum = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                    drum.name = $"ChickenPiece_{k}";
                    drum.transform.SetParent(bucket.transform, false);
                    drum.transform.localPosition = new Vector3(Mathf.Cos(ang) * 0.24f, 1.05f, Mathf.Sin(ang) * 0.24f);
                    drum.transform.localScale = new Vector3(0.42f, 0.62f, 0.42f);
                    Destroy(drum.GetComponent<Collider>());
                    drum.GetComponent<MeshRenderer>().sharedMaterial = crispyMat;
                }

                var aBoard = GameObject.CreatePrimitive(PrimitiveType.Cube);
                aBoard.name = "ChickenAFrameBoard";
                aBoard.transform.SetParent(shopGo.transform, false);
                aBoard.transform.position = new Vector3(buildingCenter.x - 1.15f, 0.30f, buildingCenter.z - 1.24f);
                aBoard.transform.rotation = Quaternion.Euler(15f, 25f, 0f);
                aBoard.transform.localScale = new Vector3(0.32f, 0.54f, 0.09f);
                Destroy(aBoard.GetComponent<Collider>());
                aBoard.GetComponent<MeshRenderer>().sharedMaterial = ProceduralVisuals.CreateLitMaterial(new Color(1f, 0.78f, 0.14f), 0.2f, true);
            }
            else if (shopStyle == 1) // 화덕피자 / 구름빵집: 벽돌 굴뚝 + 3D 원형 피자 조형물
            {
                var chimney = GameObject.CreatePrimitive(PrimitiveType.Cube);
                chimney.name = "PizzaChimney";
                chimney.transform.SetParent(shopGo.transform, false);
                chimney.transform.position = new Vector3(buildingCenter.x - 0.78f, 2.38f, buildingCenter.z + 0.48f);
                chimney.transform.localScale = new Vector3(0.44f, 0.96f, 0.44f);
                Destroy(chimney.GetComponent<Collider>());
                chimney.GetComponent<MeshRenderer>().sharedMaterial = ProceduralVisuals.CreateLitMaterial(new Color(0.76f, 0.24f, 0.16f), 0.12f, true);

                var pizzaDisk = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                pizzaDisk.name = "PizzaDiskSign";
                pizzaDisk.transform.SetParent(shopGo.transform, false);
                pizzaDisk.transform.position = new Vector3(buildingCenter.x + 0.18f, 2.42f, buildingCenter.z - 0.12f);
                pizzaDisk.transform.rotation = Quaternion.Euler(58f, 0f, 0f);
                pizzaDisk.transform.localScale = new Vector3(1.18f, 0.10f, 1.18f);
                Destroy(pizzaDisk.GetComponent<Collider>());
                var crustMat = ProceduralVisuals.CreateEmissiveMaterial(new Color(1f, 0.78f, 0.28f), new Color(0.95f, 0.52f, 0.12f), 1.6f);
                pizzaDisk.GetComponent<MeshRenderer>().sharedMaterial = crustMat;
                mainSignTransform = pizzaDisk.transform;
                mainSignRenderer = pizzaDisk.GetComponent<MeshRenderer>();

                // 페퍼로니 토핑 4개
                Material pepMat = ProceduralVisuals.CreateLitMaterial(new Color(0.86f, 0.14f, 0.12f), 0.25f, true);
                Vector2[] pepOffsets = { new Vector2(0.24f, 0.22f), new Vector2(-0.24f, 0.20f), new Vector2(0.20f, -0.24f), new Vector2(-0.22f, -0.20f) };
                for (int k = 0; k < pepOffsets.Length; k++)
                {
                    var pep = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                    pep.name = $"Pepperoni_{k}";
                    pep.transform.SetParent(pizzaDisk.transform, false);
                    pep.transform.localPosition = new Vector3(pepOffsets[k].x, 0.75f, pepOffsets[k].y);
                    pep.transform.localScale = new Vector3(0.22f, 0.55f, 0.22f);
                    Destroy(pep.GetComponent<Collider>());
                    pep.GetComponent<MeshRenderer>().sharedMaterial = pepMat;
                }
            }
            else if (shopStyle == 2) // 달콤카페 / 오션스시: 3D 대형 테이크아웃 커피컵 + 컵홀더 + 파라솔 벤치
            {
                var cup = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                cup.name = "CafeCupSign";
                cup.transform.SetParent(shopGo.transform, false);
                cup.transform.position = new Vector3(buildingCenter.x, 2.40f, buildingCenter.z - 0.10f);
                cup.transform.localScale = new Vector3(0.72f, 0.44f, 0.72f);
                Destroy(cup.GetComponent<Collider>());
                var cupMat = ProceduralVisuals.CreateEmissiveMaterial(new Color(0.20f, 0.90f, 0.78f), new Color(0.14f, 0.94f, 0.80f), 1.9f);
                cup.GetComponent<MeshRenderer>().sharedMaterial = cupMat;
                mainSignTransform = cup.transform;
                mainSignRenderer = cup.GetComponent<MeshRenderer>();

                // 컵 뚜껑 & 브라운 슬리브
                var lid = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                lid.name = "CupLid";
                lid.transform.SetParent(cup.transform, false);
                lid.transform.localPosition = new Vector3(0f, 1.04f, 0f);
                lid.transform.localScale = new Vector3(1.12f, 0.18f, 1.12f);
                Destroy(lid.GetComponent<Collider>());
                lid.GetComponent<MeshRenderer>().sharedMaterial = ProceduralVisuals.CreateLitMaterial(Color.white, 0.3f, true);

                var sleeve = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                sleeve.name = "CupSleeve";
                sleeve.transform.SetParent(cup.transform, false);
                sleeve.transform.localPosition = Vector3.zero;
                sleeve.transform.localScale = new Vector3(1.06f, 0.42f, 1.06f);
                Destroy(sleeve.GetComponent<Collider>());
                sleeve.GetComponent<MeshRenderer>().sharedMaterial = ProceduralVisuals.CreateLitMaterial(new Color(0.45f, 0.28f, 0.18f), 0.2f, true);

                var bench = GameObject.CreatePrimitive(PrimitiveType.Cube);
                bench.name = "CafeBench";
                bench.transform.SetParent(shopGo.transform, false);
                bench.transform.position = new Vector3(buildingCenter.x - 1.12f, 0.22f, buildingCenter.z - 1.18f);
                bench.transform.localScale = new Vector3(0.38f, 0.34f, 0.80f);
                Destroy(bench.GetComponent<Collider>());
                bench.GetComponent<MeshRenderer>().sharedMaterial = ProceduralVisuals.CreateLitMaterial(new Color(0.55f, 0.36f, 0.22f), 0.2f, true);
            }
            else // 번개마트: 3D 와이드 블루+옐로우 번개 간판 + 자판기
            {
                var sign = GameObject.CreatePrimitive(PrimitiveType.Cube);
                sign.name = "MartSign";
                sign.transform.SetParent(shopGo.transform, false);
                sign.transform.position = new Vector3(buildingCenter.x, 2.34f, buildingCenter.z - 0.12f);
                sign.transform.localScale = new Vector3(1.96f, 0.56f, 0.28f);
                Destroy(sign.GetComponent<Collider>());
                var signMat = ProceduralVisuals.CreateEmissiveMaterial(new Color(0.18f, 0.56f, 1f), new Color(0.14f, 0.66f, 1f), 2.1f);
                sign.GetComponent<MeshRenderer>().sharedMaterial = signMat;
                mainSignTransform = sign.transform;
                mainSignRenderer = sign.GetComponent<MeshRenderer>();

                // 번개 심볼 (다이아몬드 노랑 장식)
                var bolt = new GameObject("MartBoltIcon");
                bolt.transform.SetParent(sign.transform, false);
                bolt.transform.localPosition = new Vector3(0f, 0.78f, 0f);
                bolt.transform.localScale = new Vector3(0.32f, 0.92f, 1.35f);
                bolt.AddComponent<MeshFilter>().sharedMesh = ProceduralVisuals.GetBeveledDiamondMesh();
                bolt.AddComponent<MeshRenderer>().sharedMaterial =
                    ProceduralVisuals.CreateEmissiveMaterial(new Color(1f, 0.90f, 0.14f), new Color(1f, 0.85f, 0.08f), 2.5f);

                var vending = GameObject.CreatePrimitive(PrimitiveType.Cube);
                vending.name = "VendingMachine";
                vending.transform.SetParent(shopGo.transform, false);
                vending.transform.position = new Vector3(buildingCenter.x - 1.14f, 0.54f, buildingCenter.z - 0.65f);
                vending.transform.localScale = new Vector3(0.48f, 0.98f, 0.42f);
                Destroy(vending.GetComponent<Collider>());
                vending.GetComponent<MeshRenderer>().sharedMaterial = ProceduralVisuals.CreateLitMaterial(new Color(0.92f, 0.24f, 0.28f), 0.3f, true);
            }

            // 6. 도로 접속부: 배달 라이더 전용 컬러 픽업 베이 (가게 시그니처 컬러 매트 + 가이드 콘)
            var pickupBay = GameObject.CreatePrimitive(PrimitiveType.Cube);
            pickupBay.name = "DeliveryPickupBay";
            pickupBay.transform.SetParent(shopGo.transform, false);
            pickupBay.transform.position = new Vector3(roadAnchor.x, 0.025f, roadAnchor.z);
            pickupBay.transform.localScale = new Vector3(1.75f, 0.025f, 0.95f);
            Destroy(pickupBay.GetComponent<Collider>());
            pickupBay.GetComponent<MeshRenderer>().sharedMaterial =
                ProceduralVisuals.CreateLitMaterial(awningColor, 0.18f, true);

            var cone = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            cone.name = "PickupCone";
            cone.transform.SetParent(shopGo.transform, false);
            cone.transform.position = new Vector3(roadAnchor.x + 0.68f, 0.18f, roadAnchor.z);
            cone.transform.localScale = new Vector3(0.12f, 0.18f, 0.12f);
            Destroy(cone.GetComponent<Collider>());
            cone.GetComponent<MeshRenderer>().sharedMaterial = ProceduralVisuals.CreateLitMaterial(new Color(1f, 0.45f, 0.05f), 0.2f, true);

            var shop = shopGo.AddComponent<ShopNode>();
            shop.Initialize(shopIndex, shopName, buildingCenter, roadAnchor, stackOrigin, config, ParcelPool);
            if (mainSignTransform != null && mainSignRenderer != null)
            {
                shop.SetSignboard(mainSignTransform, mainSignRenderer);
            }
            _shops.Add(shop);
        }

        private void CreateCityBlocksAndParks(
            GameConfig config,
            System.Random rng,
            int cols,
            int rows,
            int mainCol,
            int mainRow,
            float[] xCoords,
            float[] zCoords,
            List<Rect> reservedZones)
        {
            var buildingsRoot = new GameObject("CityBuildings").transform;
            buildingsRoot.SetParent(_detailVisualsRoot.transform, false);

            Material lampMat = ProceduralVisuals.CreateLitMaterial(new Color(0.28f, 0.42f, 0.56f, 1f), 0.55f, true, MaterialThemeGroup.StreetLamp);
            Material warmWinMat = ProceduralVisuals.CreateLitMaterial(new Color(0.96f, 0.92f, 0.78f, 1f), 0.35f, true);
            Material sidewalkMat = ProceduralVisuals.CreateLitMaterial(new Color(0.76f, 0.77f, 0.78f, 1f), 0.08f, true);
            Material concreteRoofMat = ProceduralVisuals.CreateLitMaterial(new Color(0.56f, 0.58f, 0.61f, 1f), 0.10f, true);
            Material hvacMat = ProceduralVisuals.CreateLitMaterial(new Color(0.42f, 0.45f, 0.49f, 1f), 0.22f, true);
            Material treeMat = ProceduralVisuals.CreateLitMaterial(new Color(0.26f, 0.62f, 0.36f, 1f), 0.12f, true, MaterialThemeGroup.Park);

            for (int c = 0; c < cols - 1; c++)
            {
                for (int r = 0; r < rows - 1; r++)
                {
                    Rect blockRect = GetBuildableBlockRect(c, r, xCoords, zCoords, mainCol, mainRow, config);

                    // 보행자 산책용 보도(인도) 테두리 등록
                    _sidewalkLoops.Add(new Rect(blockRect.xMin - 0.15f, blockRect.yMin - 0.15f, blockRect.width + 0.30f, blockRect.height + 0.30f));

                    if ((c == 0 && r == 0) || (c == cols - 2 && r == rows - 2) || (c == 1 && r == rows - 2) || (c == cols - 2 && r == 1))
                    {
                        CreateParkBlock(buildingsRoot, blockRect, config, rng);
                        continue;
                    }

                    // 네이버 지도 3D 스타일 블록 인도(보도블록 베이스)
                    var sidewalk = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    sidewalk.name = $"Sidewalk_{c}_{r}";
                    sidewalk.transform.SetParent(buildingsRoot, false);
                    sidewalk.transform.position = new Vector3(blockRect.center.x, 0.032f, blockRect.center.y);
                    sidewalk.transform.localScale = new Vector3(blockRect.width + 0.35f, 0.064f, blockRect.height + 0.35f);
                    Destroy(sidewalk.GetComponent<Collider>());
                    sidewalk.GetComponent<MeshRenderer>().sharedMaterial = sidewalkMat;

                    // 고밀도 미니어처 블록 (3~4 x 2~3)
                    int subCols = rng.Next(3, 5);
                    int subRows = rng.Next(2, 4);
                    float subW = blockRect.width / subCols;
                    float subD = blockRect.height / subRows;

                    for (int sc = 0; sc < subCols; sc++)
                    {
                        for (int sr = 0; sr < subRows; sr++)
                        {
                            float cx = blockRect.xMin + (sc + 0.5f) * subW;
                            float cz = blockRect.yMin + (sr + 0.5f) * subD;

                            if (IsPointInsideAnyRect(new Vector2(cx, cz), reservedZones)) continue;
                            if (rng.NextDouble() < 0.10) continue;

                            float w = subW * (float)(0.64 + rng.NextDouble() * 0.18);
                            float d = subD * (float)(0.62 + rng.NextDouble() * 0.18);
                            float h = Mathf.Lerp(config.minBuildingHeight, config.maxBuildingHeight, (float)rng.NextDouble());

                            // 건물 충돌 박스 등록 (라이더가 건물을 통과하지 못하게)
                            _solidObstacles.Add(new Rect(cx - w * 0.5f, cz - d * 0.5f, w, d));

                            int colorIdx = rng.Next(config.buildingColors.Length);
                            MaterialThemeGroup grp = (MaterialThemeGroup)((int)MaterialThemeGroup.Building0 + (colorIdx % 4));
                            Material bMat = ProceduralVisuals.CreateLitMaterial(config.buildingColors[colorIdx], 0.14f, true, grp);

                            var box = GameObject.CreatePrimitive(PrimitiveType.Cube);
                            box.name = $"Bldg_{c}_{r}_{sc}_{sr}";
                            box.transform.SetParent(buildingsRoot, false);
                            box.transform.position = new Vector3(cx, h * 0.5f + 0.05f, cz);
                            box.transform.localScale = new Vector3(w, h, d);
                            Destroy(box.GetComponent<Collider>());
                            box.GetComponent<MeshRenderer>().sharedMaterial = bMat;

                            // 1층 상가/필로티 어두운 베이스 라인 (리얼 건축물 느낌)
                            var podium = GameObject.CreatePrimitive(PrimitiveType.Cube);
                            podium.name = "GroundFloor";
                            podium.transform.SetParent(buildingsRoot, false);
                            podium.transform.position = new Vector3(cx, 0.24f, cz);
                            podium.transform.localScale = new Vector3(w + 0.04f, 0.38f, d + 0.04f);
                            Destroy(podium.GetComponent<Collider>());
                            podium.GetComponent<MeshRenderer>().sharedMaterial = hvacMat;

                            // 옥상 파라펫 테두리 + 콘크리트 평지붕 (네이버 지도 3D 건물 느낌)
                            var parapet = GameObject.CreatePrimitive(PrimitiveType.Cube);
                            parapet.name = "RoofParapet";
                            parapet.transform.SetParent(buildingsRoot, false);
                            parapet.transform.position = new Vector3(cx, h + 0.11f, cz);
                            parapet.transform.localScale = new Vector3(w + 0.08f, 0.14f, d + 0.08f);
                            Destroy(parapet.GetComponent<Collider>());
                            parapet.GetComponent<MeshRenderer>().sharedMaterial = bMat;

                            var roofSlab = GameObject.CreatePrimitive(PrimitiveType.Cube);
                            roofSlab.name = "RoofSlab";
                            roofSlab.transform.SetParent(buildingsRoot, false);
                            roofSlab.transform.position = new Vector3(cx, h + 0.15f, cz);
                            roofSlab.transform.localScale = new Vector3(w * 0.86f, 0.08f, d * 0.86f);
                            Destroy(roofSlab.GetComponent<Collider>());
                            roofSlab.GetComponent<MeshRenderer>().sharedMaterial = concreteRoofMat;

                            // 옥상 설비(옥탑방/실외기/물탱크, 55%)
                            if (rng.NextDouble() < 0.55)
                            {
                                float unitW = w * 0.34f;
                                float unitD = d * 0.32f;
                                float unitH = 0.28f + (float)rng.NextDouble() * 0.22f;
                                var hvac = GameObject.CreatePrimitive(PrimitiveType.Cube);
                                hvac.name = "RooftopUnit";
                                hvac.transform.SetParent(buildingsRoot, false);
                                hvac.transform.position = new Vector3(cx + w * 0.15f, h + 0.19f + unitH * 0.5f, cz - d * 0.12f);
                                hvac.transform.localScale = new Vector3(unitW, unitH, unitD);
                                Destroy(hvac.GetComponent<Collider>());
                                hvac.GetComponent<MeshRenderer>().sharedMaterial = hvacMat;
                            }

                            // 층별 다중 유리창 띠 (실제 빌딩/오피스텔 느낌)
                            int floors = Mathf.Clamp(Mathf.FloorToInt(h / 0.72f), 1, 4);
                            Material winMat = (colorIdx % 2 == 0) ? lampMat : warmWinMat;
                            for (int fl = 1; fl <= floors; fl++)
                            {
                                float wy = 0.25f + fl * (h / (floors + 0.65f));
                                if (wy >= h - 0.15f) break;
                                var band = GameObject.CreatePrimitive(PrimitiveType.Cube);
                                band.name = $"WindowFloor_{fl}";
                                band.transform.SetParent(buildingsRoot, false);
                                band.transform.position = new Vector3(cx, wy, cz);
                                band.transform.localScale = new Vector3(w + 0.03f, 0.19f, d + 0.03f);
                                Destroy(band.GetComponent<Collider>());
                                band.GetComponent<MeshRenderer>().sharedMaterial = winMat;
                            }
                        }
                    }

                    // 블록 모서리 입체 가로수 (기둥 + 둥근 수관)
                    if ((c + r) % 2 == 0)
                    {
                        Vector3 treePos = new Vector3(blockRect.xMin + 0.45f, 0f, blockRect.yMin + 0.45f);
                        var trunk = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                        trunk.name = "TreeTrunk";
                        trunk.transform.SetParent(buildingsRoot, false);
                        trunk.transform.position = treePos + new Vector3(0f, 0.30f, 0f);
                        trunk.transform.localScale = new Vector3(0.18f, 0.30f, 0.18f);
                        Destroy(trunk.GetComponent<Collider>());
                        trunk.GetComponent<MeshRenderer>().sharedMaterial = ProceduralVisuals.CreateLitMaterial(new Color(0.46f, 0.30f, 0.18f), 0.1f, true);

                        var tree = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                        tree.name = "StreetTree";
                        tree.transform.SetParent(buildingsRoot, false);
                        tree.transform.position = treePos + new Vector3(0f, 0.78f, 0f);
                        tree.transform.localScale = new Vector3(0.76f, 0.72f, 0.76f);
                        Destroy(tree.GetComponent<Collider>());
                        tree.GetComponent<MeshRenderer>().sharedMaterial = treeMat;
                    }
                    else
                    {
                        // 리얼 도심 가로등 (은색 기둥 + 따뜻한 발광 램프)
                        Vector3 lampPos = new Vector3(blockRect.xMax - 0.30f, 0f, blockRect.yMin + 0.30f);
                        var pole = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                        pole.name = "StreetLampPole";
                        pole.transform.SetParent(buildingsRoot, false);
                        pole.transform.position = lampPos + new Vector3(0f, 0.95f, 0f);
                        pole.transform.localScale = new Vector3(0.08f, 0.95f, 0.08f);
                        Destroy(pole.GetComponent<Collider>());
                        pole.GetComponent<MeshRenderer>().sharedMaterial = hvacMat;

                        var bulb = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                        bulb.name = "StreetLampBulb";
                        bulb.transform.SetParent(buildingsRoot, false);
                        bulb.transform.position = lampPos + new Vector3(0f, 1.92f, 0f);
                        bulb.transform.localScale = Vector3.one * 0.22f;
                        Destroy(bulb.GetComponent<Collider>());
                        bulb.GetComponent<MeshRenderer>().sharedMaterial =
                            ProceduralVisuals.CreateEmissiveMaterial(new Color(1f, 0.94f, 0.76f), new Color(1f, 0.88f, 0.56f), 1.8f);
                    }

                    // 메인 도로 교차로 신호등 (적/황/녹 3색)
                    if (c == mainCol || r == mainRow)
                    {
                        Vector3 sigPos = new Vector3(blockRect.xMin + 0.25f, 0f, blockRect.yMax - 0.25f);
                        var sPole = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                        sPole.name = "TrafficLightPole";
                        sPole.transform.SetParent(buildingsRoot, false);
                        sPole.transform.position = sigPos + new Vector3(0f, 1.15f, 0f);
                        sPole.transform.localScale = new Vector3(0.10f, 1.15f, 0.10f);
                        Destroy(sPole.GetComponent<Collider>());
                        sPole.GetComponent<MeshRenderer>().sharedMaterial = hvacMat;

                        var housing = GameObject.CreatePrimitive(PrimitiveType.Cube);
                        housing.name = "TrafficLightBox";
                        housing.transform.SetParent(buildingsRoot, false);
                        housing.transform.position = sigPos + new Vector3(0f, 2.25f, 0f);
                        housing.transform.localScale = new Vector3(0.76f, 0.26f, 0.24f);
                        Destroy(housing.GetComponent<Collider>());
                        housing.GetComponent<MeshRenderer>().sharedMaterial =
                            ProceduralVisuals.CreateLitMaterial(new Color(0.14f, 0.16f, 0.20f), 0.2f, true);

                        Color[] lightCols = { new Color(1f, 0.22f, 0.20f), new Color(1f, 0.82f, 0.14f), new Color(0.18f, 0.94f, 0.44f) };
                        for (int lc = 0; lc < 3; lc++)
                        {
                            var dot = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                            dot.name = $"SignalLight_{lc}";
                            dot.transform.SetParent(housing.transform, false);
                            dot.transform.localPosition = new Vector3((lc - 1) * 0.30f, 0f, -0.48f);
                            dot.transform.localScale = new Vector3(0.22f, 0.62f, 0.28f);
                            Destroy(dot.GetComponent<Collider>());
                            dot.GetComponent<MeshRenderer>().sharedMaterial =
                                ProceduralVisuals.CreateEmissiveMaterial(lightCols[lc], lightCols[lc], 2.2f);
                        }
                    }
                }
            }
        }

        private void CreateOuterNeighborhoodSilhouette(GameConfig config, System.Random rng, float totalW, float totalD)
        {
            var outerRoot = new GameObject("OuterSilhouetteBuildings").transform;
            outerRoot.SetParent(_detailVisualsRoot.transform, false);

            float halfW = totalW * 0.5f + 3.5f;
            float halfD = totalD * 0.5f + 3.5f;

            for (int i = 0; i < 72; i++)
            {
                int side = i % 4;
                float x = 0f, z = 0f;
                switch (side)
                {
                    case 0: x = Mathf.Lerp(-halfW - 14f, halfW + 14f, (float)rng.NextDouble()); z = halfD + 2f + (float)rng.NextDouble() * 11f; break;
                    case 1: x = Mathf.Lerp(-halfW - 14f, halfW + 14f, (float)rng.NextDouble()); z = -halfD - 2f - (float)rng.NextDouble() * 11f; break;
                    case 2: x = -halfW - 2f - (float)rng.NextDouble() * 13f; z = Mathf.Lerp(-halfD - 10f, halfD + 10f, (float)rng.NextDouble()); break;
                    default: x = halfW + 2f + (float)rng.NextDouble() * 13f; z = Mathf.Lerp(-halfD - 10f, halfD + 10f, (float)rng.NextDouble()); break;
                }

                float w = 1.6f + (float)rng.NextDouble() * 2.2f;
                float d = 1.6f + (float)rng.NextDouble() * 2.2f;
                float h = 0.7f + (float)rng.NextDouble() * 1.8f;

                int colorIdx = rng.Next(config.buildingColors.Length);
                MaterialThemeGroup grp = (MaterialThemeGroup)((int)MaterialThemeGroup.Building0 + (colorIdx % 4));

                var b = GameObject.CreatePrimitive(PrimitiveType.Cube);
                b.name = $"OuterBldg_{i}";
                b.transform.SetParent(outerRoot, false);
                b.transform.position = new Vector3(x, h * 0.5f, z);
                b.transform.localScale = new Vector3(w, h, d);
                Destroy(b.GetComponent<Collider>());
                b.GetComponent<MeshRenderer>().sharedMaterial = ProceduralVisuals.CreateLitMaterial(config.buildingColors[colorIdx], 0.06f, true, grp);
            }
        }

        private static void CreateParkBlock(Transform parent, Rect blockRect, GameConfig config, System.Random rng)
        {
            var park = GameObject.CreatePrimitive(PrimitiveType.Cube);
            park.name = "ParkPatch";
            park.transform.SetParent(parent, false);
            park.transform.position = new Vector3(blockRect.center.x, 0.024f, blockRect.center.y);
            park.transform.localScale = new Vector3(blockRect.width, 0.03f, blockRect.height);
            Destroy(park.GetComponent<Collider>());
            park.GetComponent<MeshRenderer>().sharedMaterial =
                ProceduralVisuals.CreateLitMaterial(config.parkColor, 0.05f, true, MaterialThemeGroup.Park);

            var pond = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            pond.name = "ParkPond";
            pond.transform.SetParent(parent, false);
            pond.transform.position = new Vector3(blockRect.center.x, 0.040f, blockRect.center.y);
            pond.transform.localScale = new Vector3(blockRect.width * 0.44f, 0.02f, blockRect.height * 0.38f);
            Destroy(pond.GetComponent<Collider>());
            pond.GetComponent<MeshRenderer>().sharedMaterial =
                ProceduralVisuals.CreateLitMaterial(config.waterColor, 0.45f, true, MaterialThemeGroup.Water);

            var deck = GameObject.CreatePrimitive(PrimitiveType.Cube);
            deck.name = "ParkBridgeDeck";
            deck.transform.SetParent(parent, false);
            deck.transform.position = new Vector3(blockRect.center.x, 0.070f, blockRect.center.y);
            deck.transform.localScale = new Vector3(blockRect.width * 0.52f, 0.04f, 0.55f);
            Destroy(deck.GetComponent<Collider>());
            deck.GetComponent<MeshRenderer>().sharedMaterial = ProceduralVisuals.CreateLitMaterial(config.parcelBoxColor, 0.1f, true);

            Material treeMat = ProceduralVisuals.CreateLitMaterial(new Color(0.65f, 0.86f, 0.64f, 1f), 0.1f, true, MaterialThemeGroup.Park);
            for (int i = 0; i < 8; i++)
            {
                float tx = Mathf.Lerp(blockRect.xMin + 0.6f, blockRect.xMax - 0.6f, (float)rng.NextDouble());
                float tz = Mathf.Lerp(blockRect.yMin + 0.6f, blockRect.yMax - 0.6f, (float)rng.NextDouble());
                var tree = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                tree.name = $"ParkTree_{i}";
                tree.transform.SetParent(parent, false);
                tree.transform.position = new Vector3(tx, 0.42f, tz);
                tree.transform.localScale = new Vector3(0.76f, 0.72f, 0.76f);
                Destroy(tree.GetComponent<Collider>());
                tree.GetComponent<MeshRenderer>().sharedMaterial = treeMat;
            }
        }

        private void CreateDestinations(
            GameConfig config,
            int cols,
            int rows,
            int mainCol,
            int mainRow,
            float[] xCoords,
            float[] zCoords,
            HashSet<Vector2Int> shopBlocks)
        {
            var destRoot = new GameObject("Destinations").transform;
            destRoot.SetParent(_detailVisualsRoot.transform, false);

            int destId = 0;
            for (int c = 0; c < cols - 1; c++)
            {
                for (int r = 0; r < rows - 1; r++)
                {
                    if ((c == 0 && r == 0) || shopBlocks.Contains(new Vector2Int(c, r))) continue;

                    Rect blockRect = GetBuildableBlockRect(c, r, xCoords, zCoords, mainCol, mainRow, config);
                    bool topEdge = (c + r) % 2 == 0;
                    float mx = Mathf.Lerp(blockRect.xMin + 1.2f, blockRect.xMax - 1.2f, 0.5f);
                    float mz = topEdge ? blockRect.yMax + 0.35f : blockRect.yMin - 0.35f;
                    float roadZ = topEdge ? zCoords[r + 1] : zCoords[r];

                    Vector3 markerPos = new Vector3(mx, 0f, mz);
                    Vector3 roadAnchor = new Vector3(mx, 0f, roadZ);

                    var destGo = new GameObject($"Destination_{destId}");
                    destGo.transform.SetParent(destRoot, false);
                    var dest = destGo.AddComponent<DestinationNode>();
                    dest.Initialize(destId, $"고객 {destId + 1}", markerPos, roadAnchor, config);
                    _destinations.Add(dest);
                    destId++;
                }
            }
        }

        private void CreateHubLocationPin(GameConfig config, float x, float z)
        {
            _hubColor = config.hubBlueDotColor;

            var hubGo = new GameObject("CenterHubMarker");
            hubGo.transform.SetParent(_detailVisualsRoot.transform, false);
            hubGo.transform.position = new Vector3(x, 0f, z);

            Texture2D dotTex = ProceduralVisuals.CreateCircleDotTexture(128, false);
            Texture2D ringTex = ProceduralVisuals.CreateSoftRingTexture(128, 0.1f, 0.92f, 0.25f);

            var rippleGo = GameObject.CreatePrimitive(PrimitiveType.Quad);
            rippleGo.name = "HubRipple";
            rippleGo.transform.SetParent(hubGo.transform, false);
            rippleGo.transform.localPosition = new Vector3(0f, 0.045f, 0f);
            rippleGo.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            Destroy(rippleGo.GetComponent<Collider>());
            _hubRippleRenderer = rippleGo.GetComponent<MeshRenderer>();
            _hubRippleRenderer.material = new Material(ProceduralVisuals.CreateSpriteMaterial(_hubColor, ringTex));
            _hubRipple = rippleGo.transform;

            var outerDot = GameObject.CreatePrimitive(PrimitiveType.Quad);
            outerDot.name = "HubOuterWhite";
            outerDot.transform.SetParent(hubGo.transform, false);
            outerDot.transform.localPosition = new Vector3(0f, 0.055f, 0f);
            outerDot.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            outerDot.transform.localScale = Vector3.one * 0.92f;
            Destroy(outerDot.GetComponent<Collider>());
            outerDot.GetComponent<MeshRenderer>().sharedMaterial = ProceduralVisuals.CreateSpriteMaterial(Color.white, dotTex);

            var blueDot = GameObject.CreatePrimitive(PrimitiveType.Quad);
            blueDot.name = "HubBlueDot";
            blueDot.transform.SetParent(hubGo.transform, false);
            blueDot.transform.localPosition = new Vector3(0f, 0.065f, 0f);
            blueDot.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            blueDot.transform.localScale = Vector3.one * 0.65f;
            Destroy(blueDot.GetComponent<Collider>());
            blueDot.GetComponent<MeshRenderer>().sharedMaterial = ProceduralVisuals.CreateSpriteMaterial(_hubColor, dotTex);

            var pinBody = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            pinBody.name = "PinHead";
            pinBody.transform.SetParent(hubGo.transform, false);
            pinBody.transform.localPosition = new Vector3(0f, 1.85f, 0f);
            pinBody.transform.localScale = new Vector3(1.1f, 1.1f, 0.55f);
            Destroy(pinBody.GetComponent<Collider>());
            pinBody.GetComponent<MeshRenderer>().sharedMaterial = ProceduralVisuals.CreateLitMaterial(config.charcoalColor, 0.20f, true);

            var pinTip = GameObject.CreatePrimitive(PrimitiveType.Cube);
            pinTip.name = "PinTip";
            pinTip.transform.SetParent(hubGo.transform, false);
            pinTip.transform.localPosition = new Vector3(0f, 1.25f, 0f);
            pinTip.transform.localRotation = Quaternion.Euler(0f, 0f, 45f);
            pinTip.transform.localScale = new Vector3(0.55f, 0.55f, 0.45f);
            Destroy(pinTip.GetComponent<Collider>());
            pinTip.GetComponent<MeshRenderer>().sharedMaterial = ProceduralVisuals.CreateLitMaterial(config.charcoalColor, 0.20f, true);

            var pinBadge = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            pinBadge.name = "PinInnerBadge";
            pinBadge.transform.SetParent(hubGo.transform, false);
            pinBadge.transform.localPosition = new Vector3(0f, 1.88f, -0.22f);
            pinBadge.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            pinBadge.transform.localScale = new Vector3(0.68f, 0.08f, 0.68f);
            Destroy(pinBadge.GetComponent<Collider>());
            pinBadge.GetComponent<MeshRenderer>().sharedMaterial = ProceduralVisuals.CreateLitMaterial(Color.white, 0.15f, true);
        }

        private static Rect GetBuildableBlockRect(
            int col,
            int row,
            float[] xCoords,
            float[] zCoords,
            int mainCol,
            int mainRow,
            GameConfig config)
        {
            float leftMargin = GetRoadHalfWidth(col == mainCol, config) + 0.35f;
            float rightMargin = GetRoadHalfWidth((col + 1) == mainCol, config) + 0.35f;
            float bottomMargin = GetRoadHalfWidth(row == mainRow, config) + 0.35f;
            float topMargin = GetRoadHalfWidth((row + 1) == mainRow, config) + 0.35f;

            return Rect.MinMaxRect(
                xCoords[col] + leftMargin,
                zCoords[row] + bottomMargin,
                xCoords[col + 1] - rightMargin,
                zCoords[row + 1] - topMargin);
        }

        private static float GetRoadHalfWidth(bool isMainAvenue, GameConfig config)
        {
            return (isMainAvenue ? config.mainAvenueWidth : config.alleyWidth) * 0.5f;
        }

        private static bool IsPointInsideAnyRect(Vector2 pt, List<Rect> rects)
        {
            for (int i = 0; i < rects.Count; i++)
            {
                if (rects[i].Contains(pt)) return true;
            }
            return false;
        }
    }
}
