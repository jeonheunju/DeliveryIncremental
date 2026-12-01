using System;
using System.Collections.Generic;
using UnityEngine;

namespace OneSecondDelivery.Core
{
    public sealed class SkillDefinition
    {
        public SkillId Id { get; }
        public string Title { get; }
        public string Description { get; }
        public string Tag { get; }
        public SkillBranch Branch { get; }
        public SkillIconKind Icon { get; }
        public Vector2 GraphPos { get; }
        public SkillId[] Prerequisites { get; }
        public GamePhase RequiredPhase { get; }
        public int MaxLevel { get; }
        public double BaseCost { get; }
        public double CostMultiplier { get; }

        public SkillDefinition(
            SkillId id,
            string title,
            string description,
            string tag,
            SkillBranch branch,
            SkillIconKind icon,
            Vector2 graphPos,
            SkillId[] prerequisites,
            GamePhase requiredPhase,
            int maxLevel,
            double baseCost,
            double costMultiplier)
        {
            Id = id;
            Title = title;
            Description = description;
            Tag = tag;
            Branch = branch;
            Icon = icon;
            GraphPos = graphPos;
            Prerequisites = prerequisites ?? Array.Empty<SkillId>();
            RequiredPhase = requiredPhase;
            MaxLevel = Mathf.Max(1, maxLevel);
            BaseCost = Math.Max(1d, baseCost);
            CostMultiplier = Math.Max(1.0d, costMultiplier);
        }

        public double GetCost(int currentLevel)
        {
            return Math.Round(BaseCost * Math.Pow(CostMultiplier, currentLevel));
        }
    }

    /// <summary>
    /// 69개 노드로 구성된 v3.0 스킬 데이터베이스(기존 39 + E안 확장 30).
    /// 각 Phase의 핵심 강화를 마쳐야만 다음 맵 진출이 열리도록 선행 조건을 묶고,
    /// 6회 환생 (시뮬레이션 기준 40~90분) 볼륨에 맞춰 비용 커브를 재설계했다.
    /// </summary>
    public static class SkillDatabase
    {
        private static readonly List<SkillDefinition> OrderedList = new List<SkillDefinition>();
        private static readonly Dictionary<SkillId, SkillDefinition> Map = new Dictionary<SkillId, SkillDefinition>();
        private static bool _initialized;

        public static IReadOnlyList<SkillDefinition> AllSkills
        {
            get
            {
                EnsureInitialized();
                return OrderedList;
            }
        }

        public static SkillDefinition Get(SkillId id)
        {
            EnsureInitialized();
            return Map.TryGetValue(id, out SkillDefinition def) ? def : null;
        }

        private static void EnsureInitialized()
        {
            if (_initialized) return;
            _initialized = true;
            OrderedList.Clear();
            Map.Clear();

            // ─── 1. CORE EVOLUTION SPINE (단계별 완전 정복 후 진출) ───
            Register(new SkillDefinition(
                SkillId.UnlockBicycle,
                "자전거 해금",
                "도보에서 자전거로 탈것 진화! Lv.2~3 강화 시 속도 +35% & 수익 +35%씩 상승.",
                "[VEHICLE TIER 2]",
                SkillBranch.CoreEvolution,
                SkillIconKind.Bicycle,
                new Vector2(0f, -540f),
                Array.Empty<SkillId>(),
                GamePhase.Neighborhood,
                5, 180d, 2.8d));

            Register(new SkillDefinition(
                SkillId.UnlockPhase2City,
                "도시 진출 · 줌아웃",
                "동네 핵심 강화를 모두 마친 뒤 구(區) 단위 도시로 심리스 줌아웃! 허브 & 노선망 개방.",
                "[PHASE 2 UNLOCK]",
                SkillBranch.CoreEvolution,
                SkillIconKind.Hub,
                new Vector2(0f, -340f),
                new[] {
                    SkillId.UnlockBicycle,
                    SkillId.CarryCapacity,
                    SkillId.HireNeighborhoodCourier,
                    SkillId.AuraRadiusUpgrade,
                    SkillId.OrderSurge,
                    SkillId.MagneticBlackhole
                },
                GamePhase.Neighborhood,
                1, 45000d, 1.0d));

            Register(new SkillDefinition(
                SkillId.UnlockEBike,
                "전기자전거 진화",
                "도시 간선을 누비는 전기자전거 해금. Lv.2~3 강화 시 속도·단가·적재량이 크게 증가합니다.",
                "[VEHICLE TIER 3]",
                SkillBranch.CoreEvolution,
                SkillIconKind.Bicycle,
                new Vector2(-120f, -180f),
                new[] { SkillId.UnlockPhase2City },
                GamePhase.City,
                5, 22000d, 2.5d));

            Register(new SkillDefinition(
                SkillId.UnlockMotorcycle,
                "오토바이 배차",
                "고속 배달 오토바이를 투입합니다! Lv.2~3 강화 시 엔진 튜닝으로 도시 수익 폭발.",
                "[VEHICLE TIER 4]",
                SkillBranch.CoreEvolution,
                SkillIconKind.Motorcycle,
                new Vector2(120f, -180f),
                new[] { SkillId.UnlockPhase2City },
                GamePhase.City,
                5, 68000d, 2.6d));

            Register(new SkillDefinition(
                SkillId.UnlockTruck,
                "1톤 물류 트럭",
                "대량의 상자를 싣는 1톤 트럭 해금! Lv.2~3 강화 시 적재량·단가 대폭 상승.",
                "[VEHICLE TIER 5]",
                SkillBranch.CoreEvolution,
                SkillIconKind.Truck,
                new Vector2(0f, -30f),
                new[] { SkillId.UnlockEBike, SkillId.UnlockMotorcycle },
                GamePhase.City,
                5, 320000d, 2.7d));

            Register(new SkillDefinition(
                SkillId.UnlockPhase3National,
                "전국 진출 · 줌아웃",
                "도시 물류망을 완성한 뒤 한반도 전국 지도로 줌아웃! 8대 도시 철도·고속도로 개방.",
                "[PHASE 3 UNLOCK]",
                SkillBranch.CoreEvolution,
                SkillIconKind.Train,
                new Vector2(0f, 130f),
                new[] {
                    SkillId.UnlockTruck,
                    SkillId.AiDispatch,
                    SkillId.CityFleetExpand,
                    SkillId.IgnoreTrafficLights,
                    SkillId.TrafficHack,
                    SkillId.UndergroundHyperloop,
                    SkillId.PermitMetroB
                },
                GamePhase.City,
                1, 60000000d, 1.0d));

            Register(new SkillDefinition(
                SkillId.UnlockTrailer,
                "대형 트레일러",
                "고속도로를 달리는 거대 컨테이너 트레일러. Lv.2~3 강화로 수송 효율 극대화.",
                "[VEHICLE TIER 6]",
                SkillBranch.CoreEvolution,
                SkillIconKind.Truck,
                new Vector2(-120f, 290f),
                new[] { SkillId.UnlockPhase3National },
                GamePhase.National,
                5, 2400000d, 2.6d));

            Register(new SkillDefinition(
                SkillId.UnlockTrain,
                "화물 열차 개통",
                "여러 객차를 달고 커브를 뱀처럼 돌아 달리는 철도 물류의 꽃! Lv.2~3 강화 시 초고속 화물 수송.",
                "[VEHICLE TIER 7]",
                SkillBranch.CoreEvolution,
                SkillIconKind.Train,
                new Vector2(120f, 290f),
                new[] { SkillId.UnlockPhase3National },
                GamePhase.National,
                5, 7500000d, 2.7d));

            Register(new SkillDefinition(
                SkillId.UnlockPhase4Global,
                "전세계 진출 · 줌아웃",
                "전국 철도망을 완공한 뒤 전 세계 6대륙 지도로 줌아웃! 해운·항공 물류 & 제트기류 해금.",
                "[PHASE 4 UNLOCK]",
                SkillBranch.CoreEvolution,
                SkillIconKind.Globe,
                new Vector2(0f, 450f),
                new[] {
                    SkillId.UnlockTrailer,
                    SkillId.UnlockTrain,
                    SkillId.TrainCarExpansion,
                    SkillId.AutoConveyor,
                    SkillId.KtxExpress,
                    SkillId.DroneAirdrop,
                    SkillId.PermitContinentalB
                },
                GamePhase.National,
                1, 34000000000d, 1.0d));

            Register(new SkillDefinition(
                SkillId.UnlockShip,
                "초대형 컨테이너 선박",
                "대양을 횡단하는 초대형 컨테이너선 편대 강화! Lv.2~3 강화 시 대륙 간 수익 폭발.",
                "[VEHICLE TIER 8]",
                SkillBranch.CoreEvolution,
                SkillIconKind.Ship,
                new Vector2(-120f, 600f),
                new[] { SkillId.UnlockPhase4Global },
                GamePhase.Global,
                5, 350000000d, 2.8d));

            Register(new SkillDefinition(
                SkillId.UnlockPlane,
                "초음속 화물 비행기",
                "구름 위 포물선 궤적으로 대륙을 연결하는 항공 특급! Lv.2~3 강화 시 초고속 비행.",
                "[VEHICLE TIER 9]",
                SkillBranch.CoreEvolution,
                SkillIconKind.Plane,
                new Vector2(120f, 600f),
                new[] { SkillId.UnlockPhase4Global },
                GamePhase.Global,
                5, 1200000000d, 2.9d));

            Register(new SkillDefinition(
                SkillId.UnlockOrbitalRocket,
                "전 세계 1초 배송 프로젝트",
                "환생 6회 이상(성층권 허가증) + 전 지구 물류 완성 시 궤도 로켓 발사! (진엔딩)",
                "[FINALE · 궤도 로켓]",
                SkillBranch.CoreEvolution,
                SkillIconKind.Rocket,
                new Vector2(0f, 790f),
                new[] {
                    SkillId.UnlockShip,
                    SkillId.UnlockPlane,
                    SkillId.GlobalFleetExpand,
                    SkillId.OrbitalRailgun,
                    SkillId.KtxExpress,
                    SkillId.TrainCarExpansion,
                    SkillId.PermitGlobalB
                },
                GamePhase.Global,
                1, 600000000000d, 1.0d));

            // ─── 2. AUTOMATION & RULE BREAKERS ───
            Register(new SkillDefinition(
                SkillId.CarryCapacity,
                "양손 들기",
                "동네 배달원의 최대 상자 적재량 +1개, 묶음 배송 보너스 증가.",
                "[RULE BREAKER]",
                SkillBranch.AutomationAndRules,
                SkillIconKind.Walk,
                new Vector2(-280f, -540f),
                Array.Empty<SkillId>(),
                GamePhase.Neighborhood,
                4, 85d, 2.2d));

            Register(new SkillDefinition(
                SkillId.ShortcutUnlock,
                "지름길 뚫기",
                "동네 배달원이 건물과 도로망을 무시하고 목적지까지 직선 돌파합니다!",
                "[RULE BREAKER]",
                SkillBranch.AutomationAndRules,
                SkillIconKind.Bolt,
                new Vector2(-470f, -450f),
                new[] { SkillId.CarryCapacity },
                GamePhase.Neighborhood,
                1, 650d, 1.0d));

            Register(new SkillDefinition(
                SkillId.AiDispatch,
                "AI 자동 배차 시스템",
                "동네 단계 수익을 2.0배 증폭하고 줌아웃 후에도 강력한 패시브 DPS를 생성합니다.",
                "[AUTOMATION]",
                SkillBranch.AutomationAndRules,
                SkillIconKind.Conveyor,
                new Vector2(-330f, -260f),
                new[] { SkillId.UnlockPhase2City, SkillId.CarryCapacity },
                GamePhase.City,
                2, 32000d, 2.6d));

            Register(new SkillDefinition(
                SkillId.IgnoreTrafficLights,
                "신호등 무시 질주",
                "도시 차량들이 교차로에서 감속 없이 45% 더 빠르게 질주합니다.",
                "[RULE BREAKER]",
                SkillBranch.AutomationAndRules,
                SkillIconKind.Bolt,
                new Vector2(-530f, -190f),
                new[] { SkillId.AiDispatch },
                GamePhase.City,
                1, 95000d, 1.0d));

            Register(new SkillDefinition(
                SkillId.ChainDrop,
                "논스톱 연쇄 드랍",
                "도시 배달 완료 시 40% 확률로 즉시 추가 보너스 택배를 연쇄 투척합니다.",
                "[NEW MECHANIC]",
                SkillBranch.AutomationAndRules,
                SkillIconKind.Star,
                new Vector2(-360f, -30f),
                new[] { SkillId.UnlockTruck, SkillId.IgnoreTrafficLights },
                GamePhase.City,
                1, 480000d, 1.0d));

            Register(new SkillDefinition(
                SkillId.DroneAssist,
                "트럭 보조 드론 사출",
                "트럭 지붕에서 미니 드론 2대가 출격해 주변을 선회하며 추가 배달 수익을 올립니다!",
                "[NEW MECHANIC]",
                SkillBranch.AutomationAndRules,
                SkillIconKind.Drone,
                new Vector2(-560f, 30f),
                new[] { SkillId.ChainDrop },
                GamePhase.City,
                1, 820000d, 1.0d));

            Register(new SkillDefinition(
                SkillId.AutoConveyor,
                "자동 분류 컨베이어",
                "전국 허브 및 열차·트레일러 상하차 대기시간 0초 + 전국 수익 +35% 증폭!",
                "[AUTOMATION]",
                SkillBranch.AutomationAndRules,
                SkillIconKind.Conveyor,
                new Vector2(-420f, 240f),
                new[] { SkillId.UnlockPhase3National },
                GamePhase.National,
                2, 4200000d, 2.8d));

            // ─── 3. FLEET & VOLUME EXPANSION ───
            Register(new SkillDefinition(
                SkillId.HireNeighborhoodCourier,
                "동네 라이더 증원",
                "동네 골목을 누비는 배달원 +1명 추가 투입 (초반 물량 폭주 핵심).",
                "[FLEET +1]",
                SkillBranch.FleetExpansion,
                SkillIconKind.Walk,
                new Vector2(280f, -540f),
                Array.Empty<SkillId>(),
                GamePhase.Neighborhood,
                8, 60d, 1.85d));

            Register(new SkillDefinition(
                SkillId.CityFleetExpand,
                "도시 차량 편대 증설",
                "도시 노선마다 운행하는 전기자전거·오토바이·트럭 대수를 대폭 늘립니다.",
                "[FLEET EXPAND]",
                SkillBranch.FleetExpansion,
                SkillIconKind.Truck,
                new Vector2(330f, -240f),
                new[] { SkillId.UnlockPhase2City, SkillId.HireNeighborhoodCourier },
                GamePhase.City,
                4, 38000d, 2.35d));

            Register(new SkillDefinition(
                SkillId.TrainCarExpansion,
                "화물칸 무한 증설",
                "화물 열차의 연결 객차 수를 늘립니다 (3량 → 5량 → 7량 → 9량). 길수록 수익 폭발!",
                "[TRAIN +CARS]",
                SkillBranch.FleetExpansion,
                SkillIconKind.Train,
                new Vector2(350f, 180f),
                new[] { SkillId.UnlockTrain },
                GamePhase.National,
                3, 14000000d, 2.6d));

            Register(new SkillDefinition(
                SkillId.KtxExpress,
                "KTX 초특급 배송",
                "화물 열차가 붉은 네온 잔상을 남기며 초고속 질주, 열차 수익 1.75배!",
                "[EXPRESS MODE]",
                SkillBranch.FleetExpansion,
                SkillIconKind.Bolt,
                new Vector2(540f, 290f),
                new[] { SkillId.TrainCarExpansion },
                GamePhase.National,
                1, 42000000d, 1.0d));

            Register(new SkillDefinition(
                SkillId.GlobalFleetExpand,
                "글로벌 항공·해운 증편",
                "전 세계 노선의 컨테이너선과 화물 비행기 편대를 대폭 증편합니다.",
                "[GLOBAL FLEET]",
                SkillBranch.FleetExpansion,
                SkillIconKind.Plane,
                new Vector2(360f, 520f),
                new[] { SkillId.UnlockPhase4Global, SkillId.CityFleetExpand },
                GamePhase.Global,
                4, 650000000d, 2.7d));

            // ─── 4. ACTIVE CURSOR & HANDS-ON JUICE ───
            Register(new SkillDefinition(
                SkillId.AuraRadiusUpgrade,
                "커서 가속 오라 확장",
                "마우스 커서 주변의 가속 오라 반경과 상자 스윕 범위가 넓어집니다.",
                "[ACTIVE CURSOR]",
                SkillBranch.ActiveCursor,
                SkillIconKind.Aura,
                new Vector2(280f, -400f),
                Array.Empty<SkillId>(),
                GamePhase.Neighborhood,
                5, 95d, 2.1d));

            Register(new SkillDefinition(
                SkillId.AuraBoostPower,
                "터보 부스트 강화",
                "오라 안의 운송수단 속도 배율(+32%)과 수익 배율(+15%)을 극대화합니다.",
                "[ACTIVE CURSOR]",
                SkillBranch.ActiveCursor,
                SkillIconKind.Bolt,
                new Vector2(490f, -380f),
                new[] { SkillId.AuraRadiusUpgrade },
                GamePhase.Neighborhood,
                5, 260d, 2.35d));

            Register(new SkillDefinition(
                SkillId.SweepShockwave,
                "스윕 자석 충격파",
                "가게/허브 상자를 커서로 훑으면 충격파가 터지며 1회에 여러 상자를 동시에 상차합니다.",
                "[NEW MECHANIC]",
                SkillBranch.ActiveCursor,
                SkillIconKind.Aura,
                new Vector2(530f, -120f),
                new[] { SkillId.AuraBoostPower, SkillId.UnlockPhase2City },
                GamePhase.City,
                2, 75000d, 2.6d));

            Register(new SkillDefinition(
                SkillId.GoldenVipBoost,
                "황금 VIP 핫라인",
                "황금 특급 주문 등장 주기가 짧아지고 완료 보상 및 피버 충전량이 대폭 상승합니다.",
                "[VIP BONUS]",
                SkillBranch.ActiveCursor,
                SkillIconKind.Star,
                new Vector2(560f, 40f),
                new[] { SkillId.SweepShockwave },
                GamePhase.City,
                2, 520000d, 2.7d));

            Register(new SkillDefinition(
                SkillId.JetstreamMastery,
                "제트기류 브러시 마스터",
                "Phase 4에서 마우스 궤적으로 그리는 순풍/제트기류 지속시간과 초음속 부스트를 강화합니다!",
                "[JETSTREAM]",
                SkillBranch.ActiveCursor,
                SkillIconKind.Plane,
                new Vector2(560f, 450f),
                new[] { SkillId.UnlockPhase4Global, SkillId.GoldenVipBoost },
                GamePhase.Global,
                2, 1800000000d, 2.9d));

            // ─── 5. ECONOMY & NEON FEVER ───
            Register(new SkillDefinition(
                SkillId.OrderSurge,
                "주문량 폭주 마케팅",
                "모든 가게와 허브의 주문 생성 속도가 빨라져 병목과 수익 기회를 폭발시킵니다.",
                "[ECONOMY]",
                SkillBranch.EconomyAndFever,
                SkillIconKind.Coin,
                new Vector2(-280f, -400f),
                Array.Empty<SkillId>(),
                GamePhase.Neighborhood,
                5, 130d, 2.3d));

            Register(new SkillDefinition(
                SkillId.PremiumPricing,
                "프리미엄 로켓 배송 단가",
                "모든 Phase의 기본 배달 단가가 레벨당 +18% 복리 상승합니다.",
                "[ECONOMY x1.18]",
                SkillBranch.EconomyAndFever,
                SkillIconKind.Coin,
                new Vector2(-500f, -310f),
                new[] { SkillId.OrderSurge },
                GamePhase.Neighborhood,
                6, 420d, 2.55d));

            Register(new SkillDefinition(
                SkillId.FeverOverdrive,
                "네온 피버 오버드라이브",
                "다크모드 네온 피버 지속시간(+3초), 속도, 수익 배율을 극한으로 끌어올립니다!",
                "[FEVER BOOST]",
                SkillBranch.EconomyAndFever,
                SkillIconKind.Star,
                new Vector2(-460f, 430f),
                new[] { SkillId.PremiumPricing, SkillId.UnlockPhase3National },
                GamePhase.National,
                2, 22000000d, 3.0d));

            Register(new SkillDefinition(
                SkillId.ComboLimitBreak,
                "콤보 한계 돌파 x100",
                "연속 배달 콤보 유지 시간이 늘어나고 최대 콤보 배수 상한이 20 → 100으로 해방됩니다!",
                "[LIMIT BREAK]",
                SkillBranch.EconomyAndFever,
                SkillIconKind.Bolt,
                new Vector2(-360f, 610f),
                new[] { SkillId.FeverOverdrive, SkillId.UnlockPhase4Global },
                GamePhase.Global,
                1, 4500000000d, 1.0d));

            // ─── 6. v2.0 색다른 규칙 변형 특수 강화 6종 ───
            Register(new SkillDefinition(
                SkillId.MagneticBlackhole,
                "자석 블랙홀 스윕",
                "우클릭 홀드 시 거대한 중력 블랙홀을 열어 반경 3배 내 모든 상자를 순식간에 흡입 정산합니다!",
                "[SPECIAL MECHANIC]",
                SkillBranch.ActiveCursor,
                SkillIconKind.Magnet,
                new Vector2(460f, -520f),
                new[] { SkillId.AuraRadiusUpgrade },
                GamePhase.Neighborhood,
                2, 1800d, 3.2d));

            Register(new SkillDefinition(
                SkillId.TrafficHack,
                "신호등 그린웨이브 해킹",
                "도시 노선에 그린웨이브가 6초마다 2초간 열려 차량이 2배속 질주하고, 전역 단가가 +15% 상승합니다.",
                "[RULE BREAKER]",
                SkillBranch.AutomationAndRules,
                SkillIconKind.Bolt,
                new Vector2(-560f, -70f),
                new[] { SkillId.IgnoreTrafficLights },
                GamePhase.City,
                1, 240000d, 1.0d));

            Register(new SkillDefinition(
                SkillId.UndergroundHyperloop,
                "도심 지하 하이퍼루프",
                "도시·전국 허브 지하에 진공 튜브를 뚫어 30% 확률로 0.2초 만에 목적지까지 순간 직통 배송!",
                "[NEW MECHANIC]",
                SkillBranch.FleetExpansion,
                SkillIconKind.Portal,
                new Vector2(540f, -40f),
                new[] { SkillId.CityFleetExpand },
                GamePhase.City,
                1, 580000d, 1.0d));

            Register(new SkillDefinition(
                SkillId.DroneAirdrop,
                "드론 공중 낙하산 투하",
                "주기적으로 상공에서 황금 낙하산 보급 포드가 지붕 위로 직접 투하되어 추가 수익을 터트립니다!",
                "[AIRDROP]",
                SkillBranch.AutomationAndRules,
                SkillIconKind.Drone,
                new Vector2(-580f, 290f),
                new[] { SkillId.AutoConveyor },
                GamePhase.National,
                2, 18000000d, 3.0d));

            Register(new SkillDefinition(
                SkillId.ViralReviewBoom,
                "바이럴 별점 5.0 폭발",
                "25콤보 이상 유지 시 모든 가게에 황금 별점 오라가 퍼지며 기본 단가 1.65배 폭등!",
                "[VIRAL FEVER]",
                SkillBranch.EconomyAndFever,
                SkillIconKind.Star,
                new Vector2(-560f, 580f),
                new[] { SkillId.FeverOverdrive },
                GamePhase.Global,
                1, 2800000000d, 1.0d));

            Register(new SkillDefinition(
                SkillId.OrbitalRailgun,
                "대륙간 궤도 레일건 사출",
                "글로벌 화물을 대륙 간 전자기 대포로 쏘아 포물선 직격 착탄! 전역 수익 x1.8 증폭.",
                "[RAILGUN]",
                SkillBranch.FleetExpansion,
                SkillIconKind.Rocket,
                new Vector2(560f, 620f),
                new[] { SkillId.GlobalFleetExpand },
                GamePhase.Global,
                1, 12000000000d, 1.0d));

            // ─── 7. v3.0 E안: A-1 정비 계약 6종 (탈것 Lv.4~5 사다리 잠금) ───
            Register(new SkillDefinition(
                SkillId.BikeServiceContract,
                "자전거 정비 계약",
                "동네 정비소와 계약해 자전거 Lv.4~5 명장 개조를 열어줍니다.",
                "[SERVICE CONTRACT]",
                SkillBranch.FleetExpansion,
                SkillIconKind.Gear,
                new Vector2(-760f, -640f),
                new[] { SkillId.UnlockBicycle },
                GamePhase.Neighborhood,
                1, 26000d, 1.0d));

            Register(new SkillDefinition(
                SkillId.CityServiceContract,
                "도시 정비 계약",
                "도시 차량 정비 계약. 전기자전거·오토바이·1톤 트럭의 Lv.4~5 개조를 엽니다.",
                "[SERVICE CONTRACT]",
                SkillBranch.FleetExpansion,
                SkillIconKind.Gear,
                new Vector2(-760f, -510f),
                new[] { SkillId.UnlockTruck },
                GamePhase.City,
                1, 260000d, 1.0d));

            Register(new SkillDefinition(
                SkillId.MetroServiceContract,
                "수도권 정비 계약",
                "광역 밴·수도권 전철의 Lv.4~5 개조를 엽니다.",
                "[SERVICE CONTRACT]",
                SkillBranch.FleetExpansion,
                SkillIconKind.Gear,
                new Vector2(-760f, -380f),
                new[] { SkillId.UnlockMetroVan },
                GamePhase.Metro,
                1, 4200000d, 1.0d));

            Register(new SkillDefinition(
                SkillId.NationalServiceContract,
                "전국 정비 계약",
                "대형 트레일러·화물 열차의 Lv.4~5 개조를 엽니다.",
                "[SERVICE CONTRACT]",
                SkillBranch.FleetExpansion,
                SkillIconKind.Gear,
                new Vector2(-760f, -250f),
                new[] { SkillId.UnlockTrain },
                GamePhase.National,
                1, 34000000d, 1.0d));

            Register(new SkillDefinition(
                SkillId.ContinentalServiceContract,
                "대륙 정비 계약",
                "국제 화물열차·근해 컨테이너선의 Lv.4~5 개조를 엽니다.",
                "[SERVICE CONTRACT]",
                SkillBranch.FleetExpansion,
                SkillIconKind.Gear,
                new Vector2(-760f, -120f),
                new[] { SkillId.UnlockContinentalTrain },
                GamePhase.Continental,
                1, 420000000d, 1.0d));

            Register(new SkillDefinition(
                SkillId.GlobalServiceContract,
                "글로벌 정비 계약",
                "컨테이너선·화물 비행기의 Lv.4~5 개조를 엽니다.",
                "[SERVICE CONTRACT]",
                SkillBranch.FleetExpansion,
                SkillIconKind.Gear,
                new Vector2(-760f, 10f),
                new[] { SkillId.UnlockPlane },
                GamePhase.Global,
                1, 9000000000d, 1.0d));

            // ─── 8. v3.0 E안: A-2 중간 허가 5종 (회차당 Phase 게이트 4 → 6) ───
            Register(new SkillDefinition(
                SkillId.PermitCityB,
                "도시 물류 허가",
                "도시 물류 허가증. 수도권 진출의 필수 선행이며 허브 5곳·랜드마크 Lv.2를 요구합니다.",
                "[PERMIT · 도시]",
                SkillBranch.AutomationAndRules,
                SkillIconKind.Stamp,
                new Vector2(760f, -640f),
                new[] { SkillId.UnlockTruck, SkillId.CityFleetExpand },
                GamePhase.City,
                1, 620000d, 1.0d));

            Register(new SkillDefinition(
                SkillId.PermitMetroB,
                "광역 운송 허가",
                "광역 버스·전철 운송 허가. 전국 진출의 필수 선행입니다.",
                "[PERMIT · 수도권]",
                SkillBranch.AutomationAndRules,
                SkillIconKind.Stamp,
                new Vector2(760f, -510f),
                new[] { SkillId.UnlockMetroRail, SkillId.MetroFleet },
                GamePhase.Metro,
                1, 9500000d, 1.0d));

            Register(new SkillDefinition(
                SkillId.PermitNationalB,
                "전국 운송 허가",
                "전국 철도·고속도로 운송 허가. 대륙 진출의 필수 선행입니다.",
                "[PERMIT · 전국]",
                SkillBranch.AutomationAndRules,
                SkillIconKind.Stamp,
                new Vector2(760f, -380f),
                new[] { SkillId.UnlockTrain, SkillId.TrainCarExpansion },
                GamePhase.National,
                1, 68000000d, 1.0d));

            Register(new SkillDefinition(
                SkillId.PermitContinentalB,
                "대륙 항로 허가",
                "국제 열차·근해 항로 허가. 전세계 진출의 필수 선행입니다.",
                "[PERMIT · 대륙]",
                SkillBranch.AutomationAndRules,
                SkillIconKind.Stamp,
                new Vector2(760f, -250f),
                new[] { SkillId.UnlockContinentalTrain, SkillId.ContinentalFleet },
                GamePhase.Continental,
                1, 900000000d, 1.0d));

            Register(new SkillDefinition(
                SkillId.PermitGlobalB,
                "글로벌 운송 허가",
                "전 지구 항공·항해 허가. 궤도 로켓 프로젝트의 필수 선행입니다.",
                "[PERMIT · 세계]",
                SkillBranch.AutomationAndRules,
                SkillIconKind.Stamp,
                new Vector2(760f, -120f),
                new[] { SkillId.UnlockPlane, SkillId.GlobalFleetExpand },
                GamePhase.Global,
                1, 21000000000d, 1.0d));

            // ─── 9. v3.0 E안: A-3 경제 심화 5종 ───
            Register(new SkillDefinition(
                SkillId.FreightRate,
                "운임 협상",
                "화주와 직접 협상해 전역 단가를 레벨당 +9% 올립니다.",
                "[ECONOMY +9%]",
                SkillBranch.EconomyAndFever,
                SkillIconKind.Coin,
                new Vector2(-960f, -640f),
                new[] { SkillId.OrderSurge },
                GamePhase.City,
                8, 120000d, 2.6d));

            Register(new SkillDefinition(
                SkillId.RouteDensity,
                "노선 밀도",
                "수도권 노선을 촘촘하게 깔아 허브 물량 +6%, 단가 +7%를 레벨당 얻습니다.",
                "[DENSITY]",
                SkillBranch.EconomyAndFever,
                SkillIconKind.Hub,
                new Vector2(-960f, -510f),
                new[] { SkillId.MetroFleet },
                GamePhase.Metro,
                6, 2600000d, 2.5d));

            Register(new SkillDefinition(
                SkillId.BulkDiscount,
                "대량 계약 할인",
                "모든 스킬 구매 비용을 레벨당 -4% (최대 -16%) 깎습니다.",
                "[COST -4%]",
                SkillBranch.EconomyAndFever,
                SkillIconKind.Conveyor,
                new Vector2(-960f, -380f),
                new[] { SkillId.AutoConveyor },
                GamePhase.National,
                4, 26000000d, 2.8d));

            Register(new SkillDefinition(
                SkillId.HubThroughput,
                "허브 처리량",
                "대륙 허브 처리량을 올려 허브 물량 +18%, 단가 +12%를 레벨당 얻습니다.",
                "[THROUGHPUT]",
                SkillBranch.EconomyAndFever,
                SkillIconKind.Hub,
                new Vector2(-960f, -250f),
                new[] { SkillId.ContinentalFleet },
                GamePhase.Continental,
                5, 320000000d, 2.7d));

            Register(new SkillDefinition(
                SkillId.LandmarkRestore,
                "랜드마크 복원",
                "랜드마크 효과를 레벨당 +10%p 올리고 최대 레벨 상한을 Lv.5에서 Lv.8로 늘립니다.",
                "[LANDMARK +10%p]",
                SkillBranch.EconomyAndFever,
                SkillIconKind.Star,
                new Vector2(-960f, -120f),
                new[] { SkillId.ComboLimitBreak },
                GamePhase.Global,
                3, 4800000000d, 2.9d));

            // ─── 10. v3.0 E안: D-1 Phase 2.5 수도권 ───
            Register(new SkillDefinition(
                SkillId.UnlockMetro,
                "수도권 진출 · 줌아웃",
                "도시 물류 허가를 받고 도시 핵심 6종을 완성하면 서울 25구를 압축한 수도권 10허브로 줌아웃합니다.",
                "[PHASE 2.5 UNLOCK]",
                SkillBranch.CoreEvolution,
                SkillIconKind.Metro,
                new Vector2(-320f, 880f),
                new[] {
                    SkillId.UnlockTruck,
                    SkillId.CityFleetExpand,
                    SkillId.AiDispatch,
                    SkillId.UndergroundHyperloop,
                    SkillId.TrafficHack,
                    SkillId.IgnoreTrafficLights,
                    SkillId.PermitCityB
                },
                GamePhase.City,
                1, 2600000d, 1.0d));

            Register(new SkillDefinition(
                SkillId.UnlockMetroVan,
                "광역 화물 밴",
                "수도권 간선을 누비는 광역 화물 밴을 투입합니다 (속도 19, 적재 6).",
                "[VEHICLE · METRO]",
                SkillBranch.CoreEvolution,
                SkillIconKind.Truck,
                new Vector2(-470f, 980f),
                new[] { SkillId.UnlockMetro },
                GamePhase.Metro,
                3, 1800000d, 2.6d));

            Register(new SkillDefinition(
                SkillId.UnlockMetroRail,
                "수도권 전철",
                "한강을 전철로 가로지르는 대용량 수도권 전철을 개통합니다 (속도 24, 적재 10).",
                "[VEHICLE · METRO]",
                SkillBranch.CoreEvolution,
                SkillIconKind.Train,
                new Vector2(-170f, 980f),
                new[] { SkillId.UnlockMetro },
                GamePhase.Metro,
                3, 5400000d, 2.7d));

            Register(new SkillDefinition(
                SkillId.MetroFleet,
                "광역 밴 편대",
                "수도권 노선마다 광역 밴 대수를 늘립니다.",
                "[FLEET · METRO]",
                SkillBranch.FleetExpansion,
                SkillIconKind.Hub,
                new Vector2(-470f, 1080f),
                new[] { SkillId.UnlockMetroVan },
                GamePhase.Metro,
                4, 2400000d, 2.5d));

            Register(new SkillDefinition(
                SkillId.MetroSupply,
                "수도권 물량 확보",
                "수도권 허브 물량과 단가를 함께 끌어올립니다.",
                "[SUPPLY · METRO]",
                SkillBranch.EconomyAndFever,
                SkillIconKind.Conveyor,
                new Vector2(-170f, 1080f),
                new[] { SkillId.UnlockMetroVan },
                GamePhase.Metro,
                3, 3200000d, 2.6d));

            // ─── 11. v3.0 E안: D-2 Phase 3.5 대륙 ───
            Register(new SkillDefinition(
                SkillId.UnlockContinental,
                "대륙 진출 · 줌아웃",
                "전국 운송 허가와 전국 핵심 6종을 완성하면 동아시아 12허브 대륙 지도로 줌아웃합니다.",
                "[PHASE 3.5 UNLOCK]",
                SkillBranch.CoreEvolution,
                SkillIconKind.Globe,
                new Vector2(320f, 880f),
                new[] {
                    SkillId.UnlockTrain,
                    SkillId.TrainCarExpansion,
                    SkillId.KtxExpress,
                    SkillId.AutoConveyor,
                    SkillId.DroneAirdrop,
                    SkillId.FeverOverdrive,
                    SkillId.PermitNationalB
                },
                GamePhase.National,
                1, 1500000000d, 1.0d));

            Register(new SkillDefinition(
                SkillId.UnlockContinentalTrain,
                "국제 화물열차",
                "대륙을 가로지르는 국제 화물열차를 개통합니다 (속도 26, 적재 14).",
                "[VEHICLE · CONTINENTAL]",
                SkillBranch.CoreEvolution,
                SkillIconKind.Train,
                new Vector2(170f, 980f),
                new[] { SkillId.UnlockContinental },
                GamePhase.Continental,
                3, 62000000d, 2.7d));

            Register(new SkillDefinition(
                SkillId.UnlockCoastalShip,
                "근해 컨테이너선",
                "동아시아 근해를 잇는 컨테이너선을 투입합니다 (속도 14, 적재 16).",
                "[VEHICLE · CONTINENTAL]",
                SkillBranch.CoreEvolution,
                SkillIconKind.Ship,
                new Vector2(470f, 980f),
                new[] { SkillId.UnlockContinental },
                GamePhase.Continental,
                3, 180000000d, 2.8d));

            Register(new SkillDefinition(
                SkillId.ContinentalFleet,
                "대륙 편대 증설",
                "대륙 노선마다 국제 열차 편대를 늘립니다.",
                "[FLEET · CONTINENTAL]",
                SkillBranch.FleetExpansion,
                SkillIconKind.Hub,
                new Vector2(170f, 1080f),
                new[] { SkillId.UnlockContinentalTrain },
                GamePhase.Continental,
                4, 96000000d, 2.6d));

            Register(new SkillDefinition(
                SkillId.ContinentalSupply,
                "대륙 물량 확보",
                "대륙 허브 물량과 단가를 함께 끌어올립니다.",
                "[SUPPLY · CONTINENTAL]",
                SkillBranch.EconomyAndFever,
                SkillIconKind.Conveyor,
                new Vector2(470f, 1080f),
                new[] { SkillId.UnlockContinentalTrain },
                GamePhase.Continental,
                3, 150000000d, 2.7d));

            // ─── 12. v3.0 E안: B 액티브 진화 4종 ───
            Register(new SkillDefinition(
                SkillId.CargoToss,
                "집어 던지기",
                "좌클릭 홀드로 가게 상자를 집어 목적지로 투척합니다. 거리·정확도에 비례해 정산 x1.8~3.5, 상자당 0.8초.",
                "[ACTIVE · TOSS]",
                SkillBranch.ActiveCursor,
                SkillIconKind.Aura,
                new Vector2(960f, -520f),
                new[] { SkillId.AuraBoostPower },
                GamePhase.Neighborhood,
                2, 1500d, 2.8d));

            Register(new SkillDefinition(
                SkillId.SingularityCollapse,
                "특이점 붕괴",
                "우클릭 2.5초 홀드로 흡입 반경 x2.5, 흡입 상자당 단가 +6% (최대 +60%). 쿨 12초.",
                "[ACTIVE · HOLD]",
                SkillBranch.ActiveCursor,
                SkillIconKind.Magnet,
                new Vector2(960f, -390f),
                new[] { SkillId.MagneticBlackhole },
                GamePhase.City,
                3, 1200000d, 2.9d));

            Register(new SkillDefinition(
                SkillId.FeverChain,
                "피버 체인",
                "피버 중 배달할 때마다 지속 +0.5초 (최대 25초), 종료 시 남은 시간 x2% 보너스 정산.",
                "[ACTIVE · FEVER]",
                SkillBranch.ActiveCursor,
                SkillIconKind.Star,
                new Vector2(960f, -260f),
                new[] { SkillId.FeverOverdrive },
                GamePhase.City,
                3, 1500000d, 2.9d));

            Register(new SkillDefinition(
                SkillId.ViralFandom,
                "브랜드 팬덤",
                "바이럴 발동 콤보가 25 → 15로 내려가고, 발동 중 네 가게 전부에 황금 오라가 붙습니다.",
                "[ACTIVE · VIRAL]",
                SkillBranch.ActiveCursor,
                SkillIconKind.Star,
                new Vector2(960f, -130f),
                new[] { SkillId.ViralReviewBoom },
                GamePhase.Global,
                2, 3200000000d, 3.0d));

        }

        private static void Register(SkillDefinition def)
        {
            OrderedList.Add(def);
            Map[def.Id] = def;
        }

        // ─── v3.0: 중간 허가의 '다른 스킬 최소 레벨' 조건 ───
        // (SkillDefinition 생성자 시그니처는 시뮬레이터 파서 호환을 위해 그대로 두고, 표로 분리했다)
        private static readonly Dictionary<SkillId, (SkillId skill, int level)[]> LevelGates =
            new Dictionary<SkillId, (SkillId skill, int level)[]>
            {
                { SkillId.PermitCityB,        new[] { (SkillId.CityFleetExpand, 2), (SkillId.UnlockMotorcycle, 1) } },
                { SkillId.PermitMetroB,       new[] { (SkillId.MetroFleet, 2), (SkillId.UnlockMetroVan, 2) } },
                { SkillId.PermitNationalB,    new[] { (SkillId.TrainCarExpansion, 2), (SkillId.AutoConveyor, 1) } },
                { SkillId.PermitContinentalB, new[] { (SkillId.ContinentalFleet, 2), (SkillId.UnlockContinentalTrain, 2) } },
                { SkillId.PermitGlobalB,      new[] { (SkillId.GlobalFleetExpand, 2), (SkillId.UnlockShip, 2) } }
            };

        public static bool TryGetLevelGates(SkillId id, out (SkillId skill, int level)[] gates)
        {
            return LevelGates.TryGetValue(id, out gates);
        }

        /// <summary>탈것 Lv.4~5를 열어 주는 정비 계약 노드.</summary>
        public static SkillId GetServiceContractFor(GamePhase phase)
        {
            return phase switch
            {
                GamePhase.Neighborhood => SkillId.BikeServiceContract,
                GamePhase.City => SkillId.CityServiceContract,
                GamePhase.Metro => SkillId.MetroServiceContract,
                GamePhase.National => SkillId.NationalServiceContract,
                GamePhase.Continental => SkillId.ContinentalServiceContract,
                _ => SkillId.GlobalServiceContract
            };
        }

        /// <summary>탈것 노드의 레벨 → 정비 계약이 필요한 단계인지 (Lv.4부터).</summary>
        public static bool RequiresServiceContractForLevel(int nextLevel)
        {
            return nextLevel >= 4;
        }

        /// <summary>Phase 게이트(회차 스케일 ‘허가 갱신 ×1.5^환생’ 적용 대상).</summary>
        public static bool IsPhaseGate(SkillId id)
        {
            return id == SkillId.UnlockPhase2City
                || id == SkillId.UnlockMetro
                || id == SkillId.UnlockPhase3National
                || id == SkillId.UnlockContinental
                || id == SkillId.UnlockPhase4Global;
        }

        /// <summary>게이트가 요구하는 체류 Phase(계약 하한을 채워야 하는 곳).</summary>
        public static GamePhase GetGateSourcePhase(SkillId id)
        {
            SkillDefinition def = Get(id);
            return def != null ? def.RequiredPhase : GamePhase.Neighborhood;
        }
    }
}
