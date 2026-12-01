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

        private Transform _mapRoot;
        private GameObject _detailVisualsRoot;
        private Transform _hubRipple;
        private MeshRenderer _hubRippleRenderer;
        private Color _hubColor;

        public RoadGraph Graph { get; private set; }
        public IReadOnlyList<ShopNode> Shops => _shops;
        public IReadOnlyList<DestinationNode> Destinations => _destinations;
        public ObjectPool<ParcelBox> ParcelPool { get; private set; }
        public Bounds MapBounds { get; private set; }

        public void Generate(GameConfig config)
        {
            if (_mapRoot != null) Destroy(_mapRoot.gameObject);

            _shops.Clear();
            _destinations.Clear();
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
            int mainCol = Mathf.Clamp(cols - 3, 1, cols - 2);
            int mainRow = 1;

            float[] xCoords = BuildAxisCoordinates(cols, config.cellWidth, out float totalWidth);
            float[] zCoords = BuildAxisCoordinates(rows, config.cellDepth, out float totalDepth);
            MapBounds = new Bounds(Vector3.zero, new Vector3(totalWidth, 4f, totalDepth));

            CreateNeighborhoodPlazaBase(config, totalWidth, totalDepth);
            BuildRoadNetwork(config, cols, rows, mainCol, mainRow, xCoords, zCoords, totalWidth, totalDepth);

            var shopBlocks = new List<Vector2Int>
            {
                new Vector2Int(Mathf.Max(1, mainCol - 1), Mathf.Min(rows - 2, 2)),
                new Vector2Int(Mathf.Max(1, mainCol - 2), Mathf.Max(1, mainRow)),
                new Vector2Int(Mathf.Min(cols - 2, mainCol), Mathf.Min(rows - 2, 3)),
                new Vector2Int(Mathf.Max(0, mainCol - 3), Mathf.Min(rows - 2, 3))
            };

            Color[] shopAwningColors =
            {
                config.phase2OrangeColor,
                config.phase3RedColor,
                config.mintPrimaryColor,
                config.phase4BlueColor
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

            var shopGo = new GameObject($"Shop_{shopName}");
            shopGo.transform.SetParent(_detailVisualsRoot.transform, false);

            var bldg = GameObject.CreatePrimitive(PrimitiveType.Cube);
            bldg.name = "ShopBuilding";
            bldg.transform.SetParent(shopGo.transform, false);
            bldg.transform.position = new Vector3(buildingCenter.x, 0.90f, buildingCenter.z);
            bldg.transform.localScale = new Vector3(2.15f, 1.80f, 1.85f);
            Destroy(bldg.GetComponent<Collider>());
            bldg.GetComponent<MeshRenderer>().sharedMaterial = ProceduralVisuals.CreateLitMaterial(config.buildingColors[0], 0.14f, true, MaterialThemeGroup.Building0);

            // 가게별 고유 컬러 어닝 + 2단 테두리
            var awning = GameObject.CreatePrimitive(PrimitiveType.Cube);
            awning.name = "ShopAwning";
            awning.transform.SetParent(shopGo.transform, false);
            awning.transform.position = new Vector3(buildingCenter.x, 1.84f, buildingCenter.z);
            awning.transform.localScale = new Vector3(2.28f, 0.22f, 2.02f);
            Destroy(awning.GetComponent<Collider>());
            awning.GetComponent<MeshRenderer>().sharedMaterial = ProceduralVisuals.CreateLitMaterial(awningColor, 0.22f, true);

            // 따뜻한 발광 쇼윈도 + 입구 매트
            var window = GameObject.CreatePrimitive(PrimitiveType.Cube);
            window.name = "ShopWindow";
            window.transform.SetParent(shopGo.transform, false);
            window.transform.position = new Vector3(buildingCenter.x, 0.56f, buildingCenter.z - 0.94f);
            window.transform.localScale = new Vector3(1.42f, 0.52f, 0.06f);
            Destroy(window.GetComponent<Collider>());
            window.GetComponent<MeshRenderer>().sharedMaterial =
                ProceduralVisuals.CreateLitMaterial(new Color(1f, 0.92f, 0.72f, 1f), 0.3f, true, MaterialThemeGroup.StreetLamp);

            var shop = shopGo.AddComponent<ShopNode>();
            shop.Initialize(shopIndex, shopName, buildingCenter, roadAnchor, stackOrigin, config, ParcelPool);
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

            Material lampMat = ProceduralVisuals.CreateLitMaterial(new Color(0.95f, 0.92f, 0.82f, 1f), 0.25f, true, MaterialThemeGroup.StreetLamp);
            Material treeMat = ProceduralVisuals.CreateLitMaterial(new Color(0.32f, 0.68f, 0.42f, 1f), 0.12f, true, MaterialThemeGroup.Park);

            for (int c = 0; c < cols - 1; c++)
            {
                for (int r = 0; r < rows - 1; r++)
                {
                    Rect blockRect = GetBuildableBlockRect(c, r, xCoords, zCoords, mainCol, mainRow, config);

                    if (c == 0 && r == 0)
                    {
                        CreateParkBlock(buildingsRoot, blockRect, config, rng);
                        continue;
                    }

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
                            if (rng.NextDouble() < 0.08) continue;

                            float w = subW * (float)(0.62 + rng.NextDouble() * 0.18);
                            float d = subD * (float)(0.60 + rng.NextDouble() * 0.18);
                            float h = Mathf.Lerp(config.minBuildingHeight, config.maxBuildingHeight, (float)rng.NextDouble());

                            int colorIdx = rng.Next(config.buildingColors.Length);
                            MaterialThemeGroup grp = (MaterialThemeGroup)((int)MaterialThemeGroup.Building0 + colorIdx);
                            Material bMat = ProceduralVisuals.CreateLitMaterial(config.buildingColors[colorIdx], 0.08f, true, grp);

                            var box = GameObject.CreatePrimitive(PrimitiveType.Cube);
                            box.name = $"Bldg_{c}_{r}_{sc}_{sr}";
                            box.transform.SetParent(buildingsRoot, false);
                            box.transform.position = new Vector3(cx, h * 0.5f, cz);
                            box.transform.localScale = new Vector3(w, h, d);
                            Destroy(box.GetComponent<Collider>());
                            box.GetComponent<MeshRenderer>().sharedMaterial = bMat;

                            // L자형 윙 추가 (30%)
                            if (rng.NextDouble() < 0.30)
                            {
                                float wh = h * 0.65f;
                                var wing = GameObject.CreatePrimitive(PrimitiveType.Cube);
                                wing.name = "Wing";
                                wing.transform.SetParent(buildingsRoot, false);
                                wing.transform.position = new Vector3(cx + w * 0.22f, wh * 0.5f, cz - d * 0.18f);
                                wing.transform.localScale = new Vector3(w * 0.55f, wh, d * 0.55f);
                                Destroy(wing.GetComponent<Collider>());
                                wing.GetComponent<MeshRenderer>().sharedMaterial = bMat;
                            }

                            // 2단 옥상 펜트하우스 또는 설비 (48%)
                            if (rng.NextDouble() < 0.48)
                            {
                                float topH = h * 0.26f;
                                var topBox = GameObject.CreatePrimitive(PrimitiveType.Cube);
                                topBox.name = "Penthouse";
                                topBox.transform.SetParent(buildingsRoot, false);
                                topBox.transform.position = new Vector3(cx, h + topH * 0.5f, cz);
                                topBox.transform.localScale = new Vector3(w * 0.62f, topH, d * 0.62f);
                                Destroy(topBox.GetComponent<Collider>());
                                topBox.GetComponent<MeshRenderer>().sharedMaterial = bMat;
                            }

                            // 은은한 창문 띠 (다크모드 시 점등)
                            if (h > 1.4f && rng.NextDouble() < 0.45)
                            {
                                var band = GameObject.CreatePrimitive(PrimitiveType.Cube);
                                band.name = "WindowBand";
                                band.transform.SetParent(buildingsRoot, false);
                                band.transform.position = new Vector3(cx, h * 0.62f, cz);
                                band.transform.localScale = new Vector3(w + 0.03f, 0.11f, d + 0.03f);
                                Destroy(band.GetComponent<Collider>());
                                band.GetComponent<MeshRenderer>().sharedMaterial = lampMat;
                            }
                        }
                    }

                    // 블록 모서리 가로등 & 가로수
                    if ((c + r) % 2 == 0)
                    {
                        var tree = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                        tree.name = "StreetTree";
                        tree.transform.SetParent(buildingsRoot, false);
                        tree.transform.position = new Vector3(blockRect.xMin + 0.35f, 0.42f, blockRect.yMin + 0.35f);
                        tree.transform.localScale = new Vector3(0.55f, 0.55f, 0.55f);
                        Destroy(tree.GetComponent<Collider>());
                        tree.GetComponent<MeshRenderer>().sharedMaterial = treeMat;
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
                MaterialThemeGroup grp = (MaterialThemeGroup)((int)MaterialThemeGroup.Building0 + colorIdx);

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
