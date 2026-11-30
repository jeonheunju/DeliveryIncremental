using UnityEngine;

namespace OneSecondDelivery.Core
{
    [CreateAssetMenu(fileName = "GameConfig", menuName = "1-Second Delivery/Game Config")]
    public class GameConfig : ScriptableObject
    {
        [Header("Daylight Palette (Warm Miniature Map)")]
        public Color groundColor = Hex("#E4E9EF");
        public Color roadColor = Hex("#FFFFFF");
        public Color roadMarkingColor = Hex("#D0D9E2");
        public Color parkColor = Hex("#D5EED2");
        public Color waterColor = Hex("#A8D8F5");
        public Color shallowWaterColor = Hex("#D8EEFC");
        public Color mountainColor = Hex("#CFD8E3");
        public Color continentColor = Hex("#F7F9FC");
        public Color[] buildingColors =
        {
            Hex("#F6F8FA"),
            Hex("#EFF2F6"),
            Hex("#E7ECF2"),
            Hex("#DFE5EC")
        };

        [Header("Dark Mode / Neon Fever Palette")]
        public Color darkGroundColor = Hex("#0D1321");
        public Color darkRoadColor = Hex("#1A2438");
        public Color darkRoadMarkingColor = Hex("#2B3D5E");
        public Color darkParkColor = Hex("#112A2A");
        public Color darkWaterColor = Hex("#071326");
        public Color darkMountainColor = Hex("#152035");
        public Color darkContinentColor = Hex("#1D2E4B");
        public Color[] darkBuildingColors =
        {
            Hex("#20314E"),
            Hex("#263858"),
            Hex("#2C4062"),
            Hex("#32486E")
        };

        [Header("UI Glass & Elevation Palette")]
        public Color uiGlassDark = new Color(0.08f, 0.10f, 0.15f, 0.92f);
        public Color uiGlassCard = new Color(0.13f, 0.16f, 0.22f, 0.94f);
        public Color uiBorderLight = new Color(1f, 1f, 1f, 0.16f);
        public Color uiShadowColor = new Color(0.02f, 0.04f, 0.08f, 0.42f);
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
        public Color shopTagBgColor = Hex("#2C313A");
        public Color hubBlueDotColor = Hex("#3B82F6");
        public Color parcelBoxColor = Hex("#C89B6E");
        public Color parcelTapeColor = Hex("#E8D3B9");
        public Color warningRedColor = Hex("#FF4D4F");
        public Color charcoalColor = Hex("#2C313A");

        [Header("Neighborhood Map Generation (Phase 1)")]
        public int mapSeed = 42;
        public int gridCols = 7;
        public int gridRows = 5;
        public float cellWidth = 8.5f;
        public float cellDepth = 8.0f;
        public float mainAvenueWidth = 2.8f;
        public float alleyWidth = 1.45f;
        public float minBuildingHeight = 0.65f;
        public float maxBuildingHeight = 2.6f;
        public string[] shopNames = { "바삭치킨", "화덕피자", "달콤카페", "번개마트" };

        [Header("4-Phase Camera & Seamless Zoom")]
        public float cameraFov = 30f;
        public float cameraTiltX = 60f;
        public float cameraFarClip = 4500f;
        public float zoomStep = 0.14f;
        public float[] phaseDistances = { 54f, 138f, 365f, 1080f };
        public float[] phaseScaleFactors = { 1.0f, 2.8f, 7.4f, 16.5f };

        [Header("Phase 1 Neighborhood Couriers & Economy")]
        public float walkSpeed = 3.8f;
        public float bicycleSpeed = 8.8f;
        public int baseCarryCapacity = 1;
        public double baseDeliveryReward = 22d;
        public float parcelSpawnInterval = 1.9f;
        public int maxLogicalQueuePerShop = 80;
        public int maxVisualStackPerShop = 24;
        public int bottleneckWarningThreshold = 6;
        public float loadDurationPerBox = 0.13f;
        public float comboDuration = 3.4f;
        public double startingMoney = 0d;

        [Header("Phase 2~4 Macro Economy & Pacing")]
        public double phase2BaseReward = 55d;
        public double phase3BaseReward = 680d;
        public double phase4BaseReward = 15000d;
        public double rocketBaseReward = 450000d;
        public float fastDemoMultiplier = 3.0f;

        [Header("Cursor Aura, Sweep & Jetstream")]
        public float baseAuraRadius = 4.8f;
        public float auraRadiusPerLevel = 1.15f;
        public float baseAuraSpeedMultiplier = 2.7f;
        public float auraSpeedMultPerLevel = 0.45f;
        public float baseAuraRevenueMultiplier = 1.45f;
        public float auraRevenueMultPerLevel = 0.22f;
        public float auraSweepCooldown = 0.15f;
        public float sweepTransferRange = 17f;

        [Header("Peak Rush, Neon Fever & Golden VIP")]
        public float rushIntervalSeconds = 45f;
        public float rushDurationSeconds = 15f;
        public float rushSpawnMultiplier = 3.0f;
        public float rushRevenueMultiplier = 1.5f;
        public float feverDurationSeconds = 10f;
        public float feverRevenueMultiplier = 2.2f;
        public float feverSpeedMultiplier = 1.75f;
        public float goldenSpawnInterval = 24f;
        public float goldenOrderDuration = 10.5f;
        public float goldenRewardMultiplier = 10f;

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
