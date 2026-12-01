using System;

namespace OneSecondDelivery.Core
{
    /// <summary>
    /// v3.0 6단계 월드: 동네 → 도시 → 수도권(2.5) → 전국 → 대륙(3.5) → 전세계.
    /// ⚠️ 중간 삽입이므로 세이브의 highestPhase(int)는 SaveLoadManager v3 마이그레이션에서 재매핑한다.
    /// </summary>
    public enum GamePhase
    {
        Neighborhood = 0,
        City = 1,
        Metro = 2,          // Phase 2.5 수도권 (서울 25구 압축 10허브)
        National = 3,
        Continental = 4,    // Phase 3.5 대륙 (동아시아 12허브)
        Global = 5
    }

    public enum VehicleTier
    {
        Walk = 0,
        Bicycle = 1,
        EBike = 2,
        Motorcycle = 3,
        Truck = 4,
        Trailer = 5,
        Train = 6,
        Ship = 7,
        Plane = 8,
        OrbitalRocket = 9,
        // v3.0 신규 Phase 전용 탈것 (enum 끝에 append — 기존 ordinal 보존)
        MetroVan = 10,       // 광역 화물 밴 (속도 19, 적재 6)
        MetroRail = 11,      // 수도권 전철 (속도 24, 적재 10)
        IntlTrain = 12,      // 국제 화물열차 (속도 26, 적재 14)
        CoastalShip = 13     // 근해 컨테이너선 (속도 14, 적재 16)
    }

    public enum SkillBranch
    {
        CoreEvolution = 0,
        AutomationAndRules = 1,
        FleetExpansion = 2,
        ActiveCursor = 3,
        EconomyAndFever = 4
    }

    public enum SkillIconKind
    {
        Coin = 0,
        Bolt = 1,
        Walk = 2,
        Bicycle = 3,
        Motorcycle = 4,
        Truck = 5,
        Train = 6,
        Ship = 7,
        Plane = 8,
        Rocket = 9,
        Aura = 10,
        Star = 11,
        SkillTree = 12,
        Gear = 13,
        Lock = 14,
        Check = 15,
        Drone = 16,
        Globe = 17,
        Hub = 18,
        Conveyor = 19,
        Magnet = 20,
        Portal = 21,
        Patent = 22,
        Metro = 23,
        Stamp = 24
    }

    public enum LogisticsPolicy
    {
        None = 0,
        DawnRocket = 1,   // 새벽 로켓: 피버·야간 수익 x1.8, 기본 주문 속도 0.85x
        DroneAllIn = 2,   // 드론 올인: 지상 차량 속도 0.85x, 드론·에어드랍·커서 수익 x2.0
        HyperCombo = 3    // 콤보 광풍: 콤보 유지시간 0.75x, 콤보당 보너스 2.2배
    }

    public enum RebirthPerkId
    {
        MagnetStarter = 0,       // 특허 1: 자석 커서 자동 수거 + 환생 즉시 자전거 지급
        ShadowClone = 1,         // 특허 2: 커서 추종 홀로그램 분신 라이더 2기 상시 운행
        TimeWarp = 2,            // 특허 3: 전역 배속 +35% & 피버 충전량 2배
        DimensionalPortal = 3,   // 특허 4: 맵 양끝 웜홀 게이트 & 직선 돌파 x1.6
        QuantumDuplicate = 4,    // 특허 5: 배달 완료 시 35% 확률로 상자 양자 복제 정산
        OrbitalClearance = 5,    // 특허 6: 6회 환생 증표 — 최종 궤도 로켓 엔딩 해금 필수
        ContinentalCharter = 6,  // 특허 7: 대륙 항로 인가 — 대륙 노선 4개 자동 개설 + 대륙 단가 x1.8
        TimeEcho = 7             // 특허 8: 시간 잔상 — 환생 직후 90초 3배속 + 첫 스킬 3개 무료
    }

    /// <summary>C-2 특화 루트 3종 (3회차 3택1, 5회차 1회 변경권).</summary>
    public enum SpecializationRoute
    {
        None = 0,
        AutomationEmpire = 1,  // 자동화 제국: 자동/패시브 x1.6, 액티브 x0.7
        HandsOnMastery = 2,    // 손맛 장인: 액티브·오라 x1.5, 자동 x0.85
        VolumeKing = 3         // 물량 왕: 적재·노선·함대 x1.4, 이동속도 x0.9
    }

    /// <summary>C-3 각인 5종 (특허 포인트 재투자, Lv.1~10).</summary>
    public enum EngravingId
    {
        Revenue = 0,   // 수익 각인: 영구 수익 +6%/Lv
        Speed = 1,     // 속도 각인: 이동·운송 속도 +4%/Lv
        Capacity = 2,  // 적재 각인: 적재량 +8%/Lv
        Active = 3,    // 액티브 각인: 액티브 효과 +7%/Lv
        Startup = 4    // 시작 각인: 환생 시작 자금 = 이전 회차 수익의 0.5%/Lv
    }

    /// <summary>D-3 거점 특화 3종 (허브당 1회, 환생 시 초기화).</summary>
    public enum HubSpecialization
    {
        None = 0,
        ExportHub = 1,        // 수출 거점: 이 허브에서 나가는 배달 단가 +35%
        TransshipmentHub = 2, // 환적 거점: 이 허브 물량 +40%, 도착 대기 -20%
        DomesticHub = 3       // 내수 거점: 이 허브에 연결된 노선 속도 +25%
    }

    /// <summary>D-4 계약 사다리 3라인.</summary>
    public enum ContractLineKind
    {
        Always = 0,   // 상시: "이 Phase에서 3분간 400건" → 스킬 비용 -1%(영구)
        Express = 1,  // 특급: "90초 안에 VIP 3건" → 즉시 자금 = 현재 수익 x120초
        Bulk = 2      // 대량: "허브 3곳을 한 번에 60건" → 특허 포인트 1/5
    }

    /// <summary>A-4 계약 체류 하한을 채우는 Phase별 계약 목표 종류.</summary>
    public enum PhaseContractKind
    {
        SweepCount = 0,     // 커서로 상자 훑기 N회
        HubLink = 1,        // 허브 N곳 연결(건설)
        FeverCount = 2,     // 피버 N회 발동
        DeliveryCount = 3,  // 배달 N건 정산
        ParcelCount = 4,    // 상자 N개 정산
        GoldenVip = 5       // 황금 VIP N건 완료
    }

    public enum SkillId
    {
        // Core Evolution Spine (Phase & Vehicle Progression)
        UnlockBicycle = 0,
        UnlockPhase2City = 1,
        UnlockEBike = 2,
        UnlockMotorcycle = 3,
        UnlockTruck = 4,
        UnlockPhase3National = 5,
        UnlockTrailer = 6,
        UnlockTrain = 7,
        UnlockPhase4Global = 8,
        UnlockShip = 9,
        UnlockPlane = 10,
        UnlockOrbitalRocket = 11,

        // Automation & Rule Breakers
        CarryCapacity = 12,
        ShortcutUnlock = 13,
        AiDispatch = 14,
        IgnoreTrafficLights = 15,
        ChainDrop = 16,
        DroneAssist = 17,
        AutoConveyor = 18,

        // Fleet & Volume Expansion
        HireNeighborhoodCourier = 19,
        CityFleetExpand = 20,
        TrainCarExpansion = 21,
        KtxExpress = 22,
        GlobalFleetExpand = 23,

        // Active Cursor & Hands-on Juice
        AuraRadiusUpgrade = 24,
        AuraBoostPower = 25,
        SweepShockwave = 26,
        GoldenVipBoost = 27,
        JetstreamMastery = 28,

        // Economy & Fever
        OrderSurge = 29,
        PremiumPricing = 30,
        FeverOverdrive = 31,
        ComboLimitBreak = 32,

        // ─── v2.0 색다른 규칙 변형 강화 6종 ───
        MagneticBlackhole = 33,    // 우클릭/홀드 블랙홀 스윕
        DroneAirdrop = 34,         // 건물 지붕 직접 낙하산 투하
        TrafficHack = 35,          // 교차로 그린웨이브 부스트 링
        UndergroundHyperloop = 36, // 도심 지하 직통 하이퍼루프
        ViralReviewBoom = 37,      // 고콤보 바이럴 별점 오라
        OrbitalRailgun = 38,       // 대륙간 궤도 레일건 포물선 사출

        // ─── v3.0 E안 확장 30노드 (enum 끝에만 append — 세이브 ordinal 보존) ───
        // A-1 정비 계약 6종 (탈것 Lv.4~5 사다리 잠금)
        BikeServiceContract = 39,
        CityServiceContract = 40,
        MetroServiceContract = 41,
        NationalServiceContract = 42,
        ContinentalServiceContract = 43,
        GlobalServiceContract = 44,

        // A-2 중간 허가 5종 (회차당 Phase 게이트 4 → 6)
        PermitCityB = 45,
        PermitMetroB = 46,
        PermitNationalB = 47,
        PermitContinentalB = 48,
        PermitGlobalB = 49,

        // A-3 경제 심화 5종
        FreightRate = 50,
        RouteDensity = 51,
        BulkDiscount = 52,
        HubThroughput = 53,
        LandmarkRestore = 54,

        // D-1 Phase 2.5 수도권
        UnlockMetro = 55,
        UnlockMetroVan = 56,
        UnlockMetroRail = 57,
        MetroFleet = 58,
        MetroSupply = 59,

        // D-2 Phase 3.5 대륙
        UnlockContinental = 60,
        UnlockContinentalTrain = 61,
        UnlockCoastalShip = 62,
        ContinentalFleet = 63,
        ContinentalSupply = 64,

        // B 액티브 진화 4종
        CargoToss = 65,
        SingularityCollapse = 66,
        FeverChain = 67,
        ViralFandom = 68
    }

    public static class NumberFormatter
    {
        private static readonly string[] Suffixes = { "", "K", "M", "B", "T", "Qa", "Qi", "Sx" };

        public static string FormatMoney(double value)
        {
            return "₩ " + FormatCompact(value);
        }

        public static string FormatDps(double value)
        {
            return FormatCompact(value) + "/s";
        }

        public static string FormatCompact(double value)
        {
            if (double.IsNaN(value) || double.IsInfinity(value))
            {
                return "0";
            }

            bool negative = value < 0;
            double abs = Math.Abs(value);

            if (abs < 1000d)
            {
                string raw = abs >= 100d ? Math.Floor(abs).ToString("N0") :
                             abs >= 10d ? abs.ToString("0.#") :
                             abs >= 1d ? abs.ToString("0.#") :
                             abs.ToString("0.0");
                return negative ? "-" + raw : raw;
            }

            int tier = 0;
            while (abs >= 1000d && tier < Suffixes.Length - 1)
            {
                abs /= 1000d;
                tier++;
            }

            string num = abs >= 100d ? abs.ToString("0.0") :
                         abs >= 10d ? abs.ToString("0.00") :
                         abs.ToString("0.00");

            return (negative ? "-" : string.Empty) + num + Suffixes[tier];
        }

        public static string FormatTime(float seconds)
        {
            int total = Math.Max(0, (int)seconds);
            int hours = total / 3600;
            int mins = (total % 3600) / 60;
            int secs = total % 60;
            return hours > 0 ? $"{hours}:{mins:00}:{secs:00}" : $"{mins:00}:{secs:00}";
        }
    }
}
