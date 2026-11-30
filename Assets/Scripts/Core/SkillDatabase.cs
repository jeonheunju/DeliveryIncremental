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
    /// 39개 노드로 구성된 v2.0 스킬 데이터베이스.
    /// 각 Phase의 핵심 강화를 마쳐야만 다음 맵 진출이 열리도록 선행 조건을 묶고,
    /// 2시간 30분 / 6회 환생 볼륨에 맞춰 비용 커브를 재설계했다.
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
                3, 180d, 2.8d));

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
                1, 15000d, 1.0d));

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
                3, 22000d, 2.5d));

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
                3, 68000d, 2.6d));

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
                3, 320000d, 2.7d));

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
                    SkillId.SweepShockwave,
                    SkillId.TrafficHack,
                    SkillId.UndergroundHyperloop
                },
                GamePhase.City,
                1, 1500000d, 1.0d));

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
                3, 2400000d, 2.6d));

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
                3, 7500000d, 2.7d));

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
                    SkillId.AutoConveyor,
                    SkillId.KtxExpress,
                    SkillId.FeverOverdrive,
                    SkillId.DroneAirdrop
                },
                GamePhase.National,
                1, 150000000d, 1.0d));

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
                3, 350000000d, 2.8d));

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
                3, 1200000000d, 2.9d));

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
                    SkillId.JetstreamMastery,
                    SkillId.ComboLimitBreak,
                    SkillId.OrbitalRailgun,
                    SkillId.ViralReviewBoom
                },
                GamePhase.Global,
                1, 120000000000d, 1.0d));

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
                "교차로마다 연쇄 녹색 부스트 링이 생성되어 지나는 차량 속도와 단가를 순간 2배로 튕깁니다!",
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
        }

        private static void Register(SkillDefinition def)
        {
            OrderedList.Add(def);
            Map[def.Id] = def;
        }
    }
}
