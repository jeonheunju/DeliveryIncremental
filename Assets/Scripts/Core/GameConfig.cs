using UnityEngine;

namespace OneSecondDelivery.Core
{
    [CreateAssetMenu(fileName = "GameConfig", menuName = "1-Second Delivery/Game Config")]
    public class GameConfig : ScriptableObject
    {
        [Header("Daylight Palette (Vibrant Miniature Town & Asphalt)")]
        public Color groundColor = Hex("#C9D6C3");         // 따뜻한 세이지 잔디/대지
        public Color roadColor = Hex("#354052");           // 선명한 아스팔트 도로
        public Color roadMarkingColor = Hex("#F5C451");    // 선명한 옐로우/크림 차선
        public Color parkColor = Hex("#8FD19E");           // 생기 있는 공원 녹지
        public Color waterColor = Hex("#3B9ED8");          // 선명한 리버/오션 블루
        public Color shallowWaterColor = Hex("#7FC8F2");
        public Color mountainColor = Hex("#8DA399");
        public Color continentColor = Hex("#EDE6D6");      // 따뜻한 아이보리 대륙
        public Color[] buildingColors =
        {
            Hex("#E8B49A"), // 테라코타 살구
            Hex("#A7C7E7"), // 파스텔 스카이
            Hex("#F3DCA2"), // 웜 버터 크림
            Hex("#B8D8BA"), // 민트 세이지
            Hex("#D7BDE2")  // 소프트 라벤더
        };

        [Header("Dark Mode / Neon Fever Palette")]
        public Color darkGroundColor = Hex("#0B101D");
        public Color darkRoadColor = Hex("#192338");
        public Color darkRoadMarkingColor = Hex("#3CE6C8");
        public Color darkParkColor = Hex("#0F2E2B");
        public Color darkWaterColor = Hex("#051126");
        public Color darkMountainColor = Hex("#152035");
        public Color darkContinentColor = Hex("#1C2C47");
        public Color[] darkBuildingColors =
        {
            Hex("#243656"),
            Hex("#2B4166"),
            Hex("#334B75"),
            Hex("#3B5585")
        };

        [Header("UI Glass & Elevation Palette")]
        public Color uiGlassDark = new Color(0.07f, 0.09f, 0.14f, 0.92f);
        public Color uiGlassCard = new Color(0.11f, 0.14f, 0.21f, 0.94f);
        public Color uiBorderLight = new Color(0.45f, 0.85f, 0.95f, 0.24f);
        public Color uiShadowColor = new Color(0.01f, 0.02f, 0.06f, 0.50f);
        public Color uiTextSecondary = Hex("#B8C4D4");

        [Header("Tier & System Accent Colors")]
        public Color mintPrimaryColor = Hex("#2AC1BC");
        public Color phase2OrangeColor = Hex("#FF7A2F");
        public Color phase3RedColor = Hex("#E84545");
        public Color phase4BlueColor = Hex("#2F80ED");
        public Color phase4PurpleColor = Hex("#9B51E0");
        public Color phase4GoldColor = Hex("#FFB800");

        public Color routeLineColor = Hex("#4CE0B3");
        public Color boostedRouteLineColor = Hex("#6CF7FF");
        public Color destinationDotColor = Hex("#FFC857");
        public Color shopTagBgColor = Hex("#1F2633");
        public Color hubBlueDotColor = Hex("#3B82F6");
        public Color parcelBoxColor = Hex("#D69E66");
        public Color parcelTapeColor = Hex("#F7E6CE");
        public Color warningRedColor = Hex("#FF4D4F");
        public Color charcoalColor = Hex("#222834");

        [Header("Neighborhood Map Generation (Phase 1)")]
        public int mapSeed = 42;
        public int gridCols = 7;
        public int gridRows = 5;
        public float cellWidth = 8.5f;
        public float cellDepth = 8.0f;
        public float mainAvenueWidth = 2.9f;
        public float alleyWidth = 1.55f;
        public float minBuildingHeight = 0.75f;
        public float maxBuildingHeight = 2.85f;
        public string[] shopNames = { "바삭치킨", "화덕피자", "달콤카페", "번개마트" };

        [Header("4-Phase Camera & Seamless Zoom")]
        public float cameraFov = 30f;
        public float cameraTiltX = 60f;
        public float cameraFarClip = 4500f;
        public float zoomStep = 0.14f;
        public float[] phaseDistances = { 54f, 138f, 365f, 1080f };
        public float[] phaseScaleFactors = { 1.0f, 2.8f, 7.4f, 16.5f };

        [Header("Phase 1 Neighborhood Couriers & Economy (2.5h Rebalanced)")]
        public float walkSpeed = 3.4f;
        public float bicycleSpeed = 7.6f;
        public int baseCarryCapacity = 1;
        public double baseDeliveryReward = 10d;
        public float parcelSpawnInterval = 2.4f;
        public int maxLogicalQueuePerShop = 80;
        public int maxVisualStackPerShop = 24;
        public int bottleneckWarningThreshold = 6;
        public float loadDurationPerBox = 0.16f;
        public float comboDuration = 3.2f;
        public double startingMoney = 0d;

        [Header("Phase 2~4 Macro Economy & Pacing (2.5h / 6-Rebirth Tuned)")]
        public double phase2BaseReward = 35d;
        public double phase3BaseReward = 420d;
        public double phase4BaseReward = 8500d;
        public double rocketBaseReward = 250000d;
        public float fastDemoMultiplier = 3.0f;

        [Header("Cursor Aura, Sweep & Jetstream")]
        public float baseAuraRadius = 4.6f;
        public float auraRadiusPerLevel = 1.05f;
        public float baseAuraSpeedMultiplier = 2.2f;
        public float auraSpeedMultPerLevel = 0.32f;
        public float baseAuraRevenueMultiplier = 1.25f;
        public float auraRevenueMultPerLevel = 0.15f;
        public float auraSweepCooldown = 0.16f;
        public float sweepTransferRange = 17f;

        [Header("Peak Rush, Neon Fever & Golden VIP")]
        public float rushIntervalSeconds = 50f;
        public float rushDurationSeconds = 15f;
        public float rushSpawnMultiplier = 2.5f;
        public float rushRevenueMultiplier = 1.35f;
        public float feverDurationSeconds = 10f;
        public float feverRevenueMultiplier = 1.85f;
        public float feverSpeedMultiplier = 1.65f;
        public float goldenSpawnInterval = 28f;
        public float goldenOrderDuration = 10.5f;
        public float goldenRewardMultiplier = 6f;

        public Color GetPhaseAccentColor(GamePhase phase)
        {
            return phase switch
            {
                GamePhase.Neighborhood => mintPrimaryColor,
                GamePhase.City => phase2OrangeColor,
                GamePhase.National => phase3RedColor,
                GamePhase.Global => phase4BlueColor,
                _ => mintPrimaryColor
            };
        }

        public float GetPhaseDistance(GamePhase phase)
        {
            int idx = Mathf.Clamp((int)phase, 0, phaseDistances.Length - 1);
            return phaseDistances[idx];
        }

        public float GetPhaseScale(GamePhase phase)
        {
            int idx = Mathf.Clamp((int)phase, 0, phaseScaleFactors.Length - 1);
            return phaseScaleFactors[idx];
        }

        public static GameConfig CreateRuntimeDefault()
        {
            var cfg = CreateInstance<GameConfig>();
            cfg.name = "RuntimeDefaultGameConfig";
            return cfg;
        }

        private static Color Hex(string hex)
        {
            return ColorUtility.TryParseHtmlString(hex, out var color) ? color : Color.white;
        }
    }
}
