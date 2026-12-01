using System;

namespace OneSecondDelivery.Core
{
    public enum GamePhase
    {
        Neighborhood = 0,
        City = 1,
        National = 2,
        Global = 3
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
        OrbitalRocket = 9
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
        Patent = 22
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
        MagnetStarter = 0,     // 특허 1: 자석 커서 자동 수거 + 환생 즉시 자전거 지급
        ShadowClone = 1,       // 특허 2: 커서 추종 홀로그램 분신 라이더 2기 상시 운행
        TimeWarp = 2,          // 특허 3: 전역 배속 +35% & 피버 충전량 2배
        DimensionalPortal = 3, // 특허 4: 맵 양끝 웜홀 게이트 & 직선 돌파 x1.6
        QuantumDuplicate = 4,  // 특허 5: 배달 완료 시 35% 확률로 상자 양자 복제 정산
        OrbitalClearance = 5   // 특허 6: 6회 환생 증표 — 최종 궤도 로켓 엔딩 해금 필수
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
        OrbitalRailgun = 38        // 대륙간 궤도 레일건 포물선 사출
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
