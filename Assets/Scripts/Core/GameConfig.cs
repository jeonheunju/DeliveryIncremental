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
        public Color metroCyanColor = Hex("#33D6E0");      // Phase 2.5 수도권
        public Color continentalPurpleColor = Hex("#8E6CF0"); // Phase 3.5 대륙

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

        [Header("6-Phase Camera & Seamless Zoom (v3.0 E안)")]
        public float cameraFov = 30f;
        public float cameraTiltX = 60f;
        public float cameraFarClip = 4500f;
        public float zoomStep = 0.14f;
        // 동네 / 도시 / 수도권(2.5) / 전국 / 대륙(3.5) / 전세계
        public float[] phaseDistances = { 54f, 138f, 232f, 365f, 600f, 1080f };
        public float[] phaseScaleFactors = { 1.0f, 2.8f, 3.4f, 7.4f, 10.5f, 16.5f };

        [Header("Phase 1 Neighborhood Couriers & Economy (Rebirth-Tuned)")]
        public float walkSpeed = 3.8f;
        public float bicycleSpeed = 8.8f;
        public int baseCarryCapacity = 1;
        public double baseDeliveryReward = 24d;
        public float parcelSpawnInterval = 1.65f;
        public int maxLogicalQueuePerShop = 80;
        public int maxVisualStackPerShop = 24;
        public int bottleneckWarningThreshold = 6;
        public float loadDurationPerBox = 0.13f;
        public float comboDuration = 3.4f;
        public double startingMoney = 90d;   // 초반 3분 '할 일 없음' 완화: 첫 업그레이드를 바로 살 수 있게

        [Header("Phase 2~4 Macro Economy & Pacing (6-Rebirth Tuned)")]
        public double phase2BaseReward = 48d;
        public double phase3BaseReward = 680d;
        public double phase4BaseReward = 4200d;
        public double rocketBaseReward = 450000d;
        public float fastDemoMultiplier = 3.0f;

        [Header("v3.0 E안 신규 Phase 경제 (수도권/대륙)")]
        public double metroBaseReward = 90d;          // Phase 2.5 수도권 상자당 단가
        public double continentalBaseReward = 950d;   // Phase 3.5 대륙 상자당 단가
        public float metroHubSpawnInterval = 1.50f;   // 수도권 허브 스폰 간격
        public float continentalHubSpawnInterval = 1.25f;
        public float metroHubSpawnBatch = 1.5f;       // 수도권 허브 1회 평균 스폰 (소수 누적)
        public float continentalHubSpawnBatch = 2.5f; // 대륙 허브 1회 평균 스폰 (소수 누적)

        [Header("v3.0 A안 페이싱 장치")]
        public float permitRenewalAlpha = 1.5f;        // 허가 갱신비 = 기본가 x 1.5^환생회차
        public float contractStayMinSeconds = 570f;    // 게이트당 Phase 체류 하한 9.5분
        public int contractStayRequiredCount = 6;      // 하한을 채우는 Phase 계약 6건

        [Header("v3.0 B안 액티브 4종")]
        public float cargoTossBaseMultiplier = 1.8f;   // 집어 던지기 최소 정산 배율
        public float cargoTossMaxMultiplier = 3.5f;    // 정확도 최대 배율
        public float cargoTossHoldSeconds = 0.8f;      // 상자 1개당 집기 시간
        public float singularityHoldSeconds = 2.5f;    // 특이점 붕괴 홀드 시간
        public float singularityCooldown = 12f;
        public float singularityRadiusMultiplier = 2.5f;
        public float singularityPricePerParcel = 0.06f; // 흡입 상자당 단가 +6% (최대 +60%)
        public float feverChainExtendPerDelivery = 0.5f;
        public float feverChainMaxDuration = 25f;
        public float feverChainEndBonusRatio = 0.02f;   // 종료 시 남은 시간 x2%
        public int viralFandomComboThreshold = 15;

        [Header("v3.0 C안 메타 (특화 루트·각인·계약)")]
        public float routeAutoDpsMultiplier = 1.6f;    // 자동화 제국: 자동/패시브 x1.6
        public float routeAutoActivePenalty = 0.7f;    // 자동화 제국: 액티브 x0.7
        public float routeActiveMultiplier = 1.5f;     // 손맛 장인: 액티브·오라 x1.5
        public float routeAutoPenalty = 0.85f;         // 손맛 장인: 자동 x0.85
        public float routeVolumeMultiplier = 1.4f;     // 물량 왕: 적재·노선·함대 x1.4
        public float routeVolumeSpeedPenalty = 0.9f;   // 물량 왕: 이동속도 x0.9
        public float engravingRevenuePerLevel = 0.06f;
        public float engravingSpeedPerLevel = 0.04f;
        public float engravingCapacityPerLevel = 0.08f;
        public float engravingActivePerLevel = 0.07f;
        public float engravingStartupRatioPerLevel = 0.005f;
        public int engravingMaxLevel = 10;
        public float contractSealMultiplier = 1.04f;   // 계약 인장 1개당 영구 수익 x1.04

        [Header("v3.0 D안 거점 특화·허브")]
        public float hubExportPriceBonus = 0.35f;
        public float hubTransshipSupplyBonus = 0.40f;
        public float hubTransshipWaitReduction = 0.20f;
        public float hubDomesticSpeedBonus = 0.25f;

        [Header("Cursor Aura, Sweep & Jetstream")]
        public float baseAuraRadius = 4.8f;
        public float auraRadiusPerLevel = 1.15f;
        public float baseAuraSpeedMultiplier = 2.7f;
        public float auraSpeedMultPerLevel = 0.45f;
        public float baseAuraRevenueMultiplier = 1.25f;
        public float auraRevenueMultPerLevel = 0.18f;
        public float auraSweepCooldown = 0.15f;
        public float sweepTransferRange = 17f;

        [Header("Peak Rush, Neon Fever & Golden VIP")]
        public float rushIntervalSeconds = 45f;
        public float rushDurationSeconds = 15f;
        public float rushSpawnMultiplier = 3f;
        public float rushRevenueMultiplier = 1.3f;
        public float feverDurationSeconds = 10f;
        public float feverRevenueMultiplier = 1.9f;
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
                GamePhase.Metro => metroCyanColor,
                GamePhase.National => phase3RedColor,
                GamePhase.Continental => continentalPurpleColor,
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
