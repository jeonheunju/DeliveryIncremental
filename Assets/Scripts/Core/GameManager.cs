using System;
using System.Collections.Generic;
using OneSecondDelivery.Feedback;
using OneSecondDelivery.Interaction;
using OneSecondDelivery.Visuals;
using UnityEngine;

namespace OneSecondDelivery.Core
{
    /// <summary>
    /// v2.0 전체 게임 상태, 4 Phase 진행, 39개 스킬 배율, 6회 이상 환생 특허 시스템, 물류 정책, 랜드마크, 세이브/로드를 총괄한다.
    /// </summary>
    public sealed class GameManager : MonoBehaviour
    {
        private struct DeliverySample
        {
            public float Timestamp;
            public double Reward;
        }

        public static GameManager Instance { get; private set; }

        [SerializeField] private GameConfig config;

        private readonly Dictionary<SkillId, int> _skillLevels = new Dictionary<SkillId, int>();
        private readonly HashSet<RebirthPerkId> _unlockedPerks = new HashSet<RebirthPerkId>();
        private readonly int[] _landmarkLevels = new int[6];
        private readonly int[] _engravingLevels = new int[5];
        private readonly PhaseContractBoard[] _phaseBoards = new PhaseContractBoard[6];
        private readonly List<ContractLadderEntry> _contractLadder = new List<ContractLadderEntry>();
        private readonly Queue<DeliverySample> _dpsWindow = new Queue<DeliverySample>();
        private const float DpsWindowSeconds = 5f;

        private double _dpsWindowSum;
        private double _passiveHiddenPhaseDps;
        private float _statsRefreshTimer;
        private float _autoSaveTimer;
        private float _airdropTimer = 8f;

        // v3.0 메타 상태
        private int _engravingSpentPoints;
        private int _contractSeals;
        private int _completedContracts;
        private int _ladderCostDiscountSteps;
        private SpecializationRoute _route = SpecializationRoute.None;
        private bool _routeRerollUsed;
        private float _timeEchoRemaining;
        private int _freeSkillPurchasesLeft;
        private float _expressChainTimer;
        private int _expressChainVips;
        private double _totalParcelsSettled;

        public GameConfig Config => config;
        public double Money { get; private set; }
        public double TotalEarned { get; private set; }
        public double LifetimeEarned { get; private set; }
        public long TotalDeliveries { get; private set; }
        public double CurrentDps { get; private set; }
        public int ComboCount { get; private set; }
        public int MaxCombo { get; private set; }
        public float ComboTimer { get; private set; }
        public float ElapsedPlayTime { get; private set; }

        // v2.0 환생 & 신규 컨텐츠
        public int RebirthCount { get; private set; }
        public int PatentPoints { get; private set; }
        public int EventsCleared { get; private set; }
        public LogisticsPolicy ActivePolicy { get; private set; } = LogisticsPolicy.None;

        public GamePhase HighestUnlockedPhase { get; private set; } = GamePhase.Neighborhood;
        public GamePhase ViewingPhase { get; private set; } = GamePhase.Neighborhood;
        public bool IsEndingCompleted { get; private set; }
        public bool IsEndingPlaying { get; private set; }
        public bool IsFastMode { get; private set; }
        public bool IsSkillTreeOpen { get; private set; }
        public bool IsTitleOpen { get; private set; } = true;
        public bool PermanentDarkMode { get; private set; }

        // 0: 커서 가속, 1: 상자 스윕, 2: 첫 스킬 구매, 3: 완료
        public int OnboardingStep { get; private set; }

        // ─── 파생 스킬 레벨 접근자 ───
        public int CourierCount => 1 + GetSkillLevel(SkillId.HireNeighborhoodCourier) + (HasRebirthPerk(RebirthPerkId.ShadowClone) ? 2 : 0);
        public int BicycleLevel => GetSkillLevel(SkillId.UnlockBicycle);
        public bool IsBicycleUnlocked => BicycleLevel > 0;
        public int CarryCapacity => Mathf.Max(1, Mathf.RoundToInt(
            (config.baseCarryCapacity + GetSkillLevel(SkillId.CarryCapacity))
            * (1f + (float)(config.engravingCapacityPerLevel * GetEngravingLevel(EngravingId.Capacity)))
            * (float)VolumeMultiplier));
        public bool IsShortcutUnlocked => GetSkillLevel(SkillId.ShortcutUnlock) > 0 || HasRebirthPerk(RebirthPerkId.DimensionalPortal);
        public int AiDispatchLevel => GetSkillLevel(SkillId.AiDispatch);
        public bool HasAiDispatch => AiDispatchLevel > 0;
        public bool HasIgnoreTrafficLights => GetSkillLevel(SkillId.IgnoreTrafficLights) > 0;
        public bool HasChainDrop => GetSkillLevel(SkillId.ChainDrop) > 0;
        public bool HasDroneAssist => GetSkillLevel(SkillId.DroneAssist) > 0;
        public int AutoConveyorLevel => GetSkillLevel(SkillId.AutoConveyor);
        public int TrainCarCount => 3 + GetSkillLevel(SkillId.TrainCarExpansion) * 2;
        public bool HasKtxExpress => GetSkillLevel(SkillId.KtxExpress) > 0;
        public int GoldenVipLevel => GetSkillLevel(SkillId.GoldenVipBoost);
        public int JetstreamLevel => GetSkillLevel(SkillId.JetstreamMastery);
        public int FeverOverdriveLevel => GetSkillLevel(SkillId.FeverOverdrive);
        public bool HasComboLimitBreak => GetSkillLevel(SkillId.ComboLimitBreak) > 0;

        // v2.0 특수 강화 6종 접근자
        public int MagneticBlackholeLevel => GetSkillLevel(SkillId.MagneticBlackhole);
        public bool HasTrafficHack => GetSkillLevel(SkillId.TrafficHack) > 0;
        public bool HasUndergroundHyperloop => GetSkillLevel(SkillId.UndergroundHyperloop) > 0;
        public int DroneAirdropLevel => GetSkillLevel(SkillId.DroneAirdrop);
        public bool HasViralReviewBoom => GetSkillLevel(SkillId.ViralReviewBoom) > 0;
        public bool HasOrbitalRailgun => GetSkillLevel(SkillId.OrbitalRailgun) > 0;

        public bool HasRebirthPerk(RebirthPerkId perk) => _unlockedPerks.Contains(perk);
        public int GetLandmarkLevel(GamePhase phase)
        {
            int idx = Mathf.Clamp((int)phase, 0, _landmarkLevels.Length - 1);
            return _landmarkLevels[idx];
        }

        // ─── v3.0 메타 접근자 ───
        public SpecializationRoute ActiveRoute => _route;
        public bool HasChosenRoute => _route != SpecializationRoute.None;
        public bool CanChooseRoute => RebirthCount >= 2 && !HasChosenRoute;
        public bool CanRerollRoute => RebirthCount >= 4 && HasChosenRoute && !_routeRerollUsed;
        public bool RouteRerollUsed => _routeRerollUsed;
        public int ContractSeals => _contractSeals;
        public int CompletedContracts => _completedContracts;
        public float TimeEchoRemaining => _timeEchoRemaining;
        public int FreeSkillPurchasesLeft => _freeSkillPurchasesLeft;
        public int EngravingPointsAvailable => Mathf.Max(0, PatentPoints - _engravingSpentPoints);
        public int EngravingSpentPoints => _engravingSpentPoints;
        public int LandmarkMaxLevel => Mathf.Clamp(5 + GetSkillLevel(SkillId.LandmarkRestore), 5, 8);
        public IReadOnlyList<ContractLadderEntry> ContractLadderEntries => _contractLadder;

        public PhaseContractBoard GetPhaseBoard(GamePhase phase)
        {
            EnsureProgressionState();
            int idx = Mathf.Clamp((int)phase, 0, _phaseBoards.Length - 1);
            return _phaseBoards[idx];
        }

        public int GetEngravingLevel(EngravingId id)
        {
            int idx = (int)id;
            return idx >= 0 && idx < _engravingLevels.Length ? _engravingLevels[idx] : 0;
        }

        public int GetEngravingMaxLevel => config != null ? config.engravingMaxLevel : 10;

        public static string GetEngravingTitle(EngravingId id) => id switch
        {
            EngravingId.Revenue => "수익 각인",
            EngravingId.Speed => "속도 각인",
            EngravingId.Capacity => "적재 각인",
            EngravingId.Active => "액티브 각인",
            _ => "시작 각인"
        };

        public static string GetEngravingDescription(EngravingId id) => id switch
        {
            EngravingId.Revenue => "영구 수익 +6% / Lv (Lv.10 = x1.60)",
            EngravingId.Speed => "이동·운송 속도 +4% / Lv (Lv.10 = +40%)",
            EngravingId.Capacity => "적재량 +8% / Lv (Lv.10 = +80%)",
            EngravingId.Active => "액티브 효과 +7% / Lv (Lv.10 = +70%)",
            _ => "환생 시작 자금 = 이전 회차 수익의 0.5% x Lv"
        };

        /// <summary>6단계 Phase 표기 (2.5 / 3.5 포함).</summary>
        public static string GetPhaseLabel(GamePhase phase) => phase switch
        {
            GamePhase.Neighborhood => "Phase 1 · 동네",
            GamePhase.City => "Phase 2 · 도시",
            GamePhase.Metro => "Phase 2.5 · 수도권",
            GamePhase.National => "Phase 3 · 전국",
            GamePhase.Continental => "Phase 3.5 · 대륙",
            _ => "Phase 4 · 세계"
        };

        /// <summary>물류 정책 표기(모달에서 enum 원문이 노출되지 않도록).</summary>
        public static string GetPolicyLabel(LogisticsPolicy policy) => policy switch
        {
            LogisticsPolicy.DawnRocket => "새벽 로켓 집중 (피버/야간 x1.8)",
            LogisticsPolicy.DroneAllIn => "드론 & 커서 올인 (에어드랍/오라 x2.0)",
            LogisticsPolicy.HyperCombo => "하이퍼 콤보 광풍 (콤보 보너스 x2.2)",
            _ => "기본 물류 운영 (정책 없음)"
        };

        public static string GetRouteTitle(SpecializationRoute route) => route switch
        {
            SpecializationRoute.AutomationEmpire => "자동화 제국",
            SpecializationRoute.HandsOnMastery => "손맛 장인",
            SpecializationRoute.VolumeKing => "물량 왕",
            _ => "미선택"
        };

        public static string GetRouteDescription(SpecializationRoute route) => route switch
        {
            SpecializationRoute.AutomationEmpire => "자동/패시브·숨은 단계 DPS x1.6 / 액티브 x0.7 — 손 놓고 성장",
            SpecializationRoute.HandsOnMastery => "액티브·오라 x1.5 / 자동 x0.85 — 커서로 전부 처리",
            SpecializationRoute.VolumeKing => "적재·노선·함대 x1.4 / 이동속도 x0.9 — 물량으로 밀어붙이기",
            _ => "3회차에 3택1"
        };

        /// <summary>자동/패시브 DPS에 걸리는 특화 루트 배율.</summary>
        public double RouteAutomationMultiplier => _route switch
        {
            SpecializationRoute.AutomationEmpire => config.routeAutoDpsMultiplier,
            SpecializationRoute.HandsOnMastery => config.routeAutoPenalty,
            _ => 1d
        };

        /// <summary>액티브(오라·특이점·피버 체인·팬덤·토스)에 걸리는 특화 루트 배율 x 각인.</summary>
        public double ActiveEffectMultiplier
        {
            get
            {
                double routeMult = _route switch
                {
                    SpecializationRoute.HandsOnMastery => config.routeActiveMultiplier,
                    SpecializationRoute.AutomationEmpire => config.routeAutoActivePenalty,
                    _ => 1d
                };
                return routeMult * (1d + config.engravingActivePerLevel * GetEngravingLevel(EngravingId.Active));
            }
        }

        public double VolumeMultiplier => _route == SpecializationRoute.VolumeKing ? config.routeVolumeMultiplier : 1d;

        public double GetHubPriceMultiplier(int hubId)
        {
            if (Map.WorldPhaseMapController.Instance == null) return 1d;
            Map.MacroHubNode hub = Map.WorldPhaseMapController.Instance.GetHubById(hubId);
            if (hub == null) return 1d;
            return hub.PriceMultiplier;
        }

        // 6회 환생 2~3시간 곡선: 회차별 목표 누적 수익 (이후 회차는 x4씩 증가)
        private static readonly double[] RebirthRequirements =
        {
            1_800_000d, 16_000_000d, 126_000_000d, 1_260_000_000d, 25_000_000_000d, 200_000_000_000d
        };

        /// <summary>7사이클(환생 6 + 엔딩) 종착점: 마지막 회차 요구 누적 수익.</summary>
        public const int ClearCycleCount = 7;

        public double GetNextRebirthRequirement()
        {
            if (RebirthCount < RebirthRequirements.Length) return RebirthRequirements[RebirthCount];
            double last = RebirthRequirements[RebirthRequirements.Length - 1];
            return Math.Round(last * Math.Pow(4d, RebirthCount - RebirthRequirements.Length + 1));
        }

        /// <summary>해당 회차 환생이 요구하는 최소 진행 단계 (6단계 월드: 도시/도시/수도권/전국/대륙/세계).</summary>
        public GamePhase GetRebirthRequiredPhase()
        {
            return RebirthCount switch
            {
                0 => GamePhase.City,
                1 => GamePhase.City,
                2 => GamePhase.Metro,
                3 => GamePhase.National,
                4 => GamePhase.Continental,
                _ => GamePhase.Global
            };
        }

        public bool CanRebirth()
        {
            return TotalEarned >= GetNextRebirthRequirement()
                && (int)HighestUnlockedPhase >= (int)GetRebirthRequiredPhase();
        }

        public RebirthPerkId? GetNextUnlockablePerk()
        {
            for (int i = 0; i <= (int)RebirthPerkId.TimeEcho; i++)
            {
                var perk = (RebirthPerkId)i;
                if (!_unlockedPerks.Contains(perk)) return perk;
            }
            return null;
        }

        /// <summary>
        /// 해당 환생 회차에 지급되는 특허. E안은 7회차 안에서 특허 7·8을 모두 받기 위해
        /// 특허 7을 환생 5회, 특허 8을 환생 6회에 앞당겼다.
        /// </summary>
        private void GrantRebirthPerks(int rebirth)
        {
            RebirthPerkId? next = GetNextUnlockablePerk();
            if (next.HasValue) _unlockedPerks.Add(next.Value);

            if (rebirth >= 5) _unlockedPerks.Add(RebirthPerkId.ContinentalCharter);
            if (rebirth >= 6) _unlockedPerks.Add(RebirthPerkId.TimeEcho);
        }

        public double GetRebirthPermanentMultiplier()
        {
            // 특허 하나당 기본 효율 + 랜드마크 + 6회 이상 추가 환생 보너스
            double mult = 1d;
            if (HasRebirthPerk(RebirthPerkId.MagnetStarter)) mult *= 1.35d;
            if (HasRebirthPerk(RebirthPerkId.ShadowClone)) mult *= 1.45d;
            if (HasRebirthPerk(RebirthPerkId.TimeWarp)) mult *= 1.55d;
            if (HasRebirthPerk(RebirthPerkId.DimensionalPortal)) mult *= 1.65d;
            if (HasRebirthPerk(RebirthPerkId.QuantumDuplicate)) mult *= 1.75d;
            if (HasRebirthPerk(RebirthPerkId.OrbitalClearance)) mult *= 2.0d;
            if (HasRebirthPerk(RebirthPerkId.ContinentalCharter)) mult *= 2.2d;
            if (HasRebirthPerk(RebirthPerkId.TimeEcho)) mult *= 2.4d;
            if (RebirthCount > 6) mult *= Math.Pow(1.35d, RebirthCount - 6);
            // 6개 특허를 모두 해금한 뒤 쌓이는 특허 포인트는 영구 수익 +5%/pt 로 환산된다.
            if (PatentPoints > 6) mult *= Math.Pow(1.05d, PatentPoints - 6);
            return mult;
        }

        public float CurrentNeighborhoodMoveSpeed
        {
            get
            {
                float speed = IsBicycleUnlocked
                    ? config.bicycleSpeed * GetVehicleSpeedMultiplier(VehicleTier.Bicycle)
                    : config.walkSpeed;
                if (HasAiDispatch) speed *= 1.25f;
                if (HasRebirthPerk(RebirthPerkId.TimeWarp)) speed *= 1.35f;
                if (ActivePolicy == LogisticsPolicy.DroneAllIn) speed *= 0.85f;
                speed *= GetGlobalSpeedMultiplier();
                return speed;
            }
        }

        /// <summary>모든 이동·운송 속도에 걸리는 공통 배율 (시간 잔상·각인·특화 루트).</summary>
        public float GetGlobalSpeedMultiplier()
        {
            float mult = 1f + (float)(config.engravingSpeedPerLevel * GetEngravingLevel(EngravingId.Speed));
            if (_route == SpecializationRoute.VolumeKing) mult *= config.routeVolumeSpeedPenalty;
            if (_timeEchoRemaining > 0f) mult *= 3f; // 특허 8: 환생 직후 90초 전역 3배속
            return mult;
        }

        public float AuraRadiusBase => config.baseAuraRadius + GetSkillLevel(SkillId.AuraRadiusUpgrade) * config.auraRadiusPerLevel + (HasRebirthPerk(RebirthPerkId.MagnetStarter) ? 2.2f : 0f);
        public float AuraSpeedMultiplier => config.baseAuraSpeedMultiplier + GetSkillLevel(SkillId.AuraBoostPower) * config.auraSpeedMultPerLevel;
        public float AuraRevenueMultiplier => config.baseAuraRevenueMultiplier + GetSkillLevel(SkillId.AuraBoostPower) * config.auraRevenueMultPerLevel;
        public int SweepParcelsPerPop => 1 + GetSkillLevel(SkillId.SweepShockwave) * 2 + MagneticBlackholeLevel * 2;

        /// <summary>특이점 붕괴(액티브) 사용 가능 상태 — 홀드 입력을 막지 않기 위한 플래그.</summary>
        public bool CanPickupWithToss => !IsTitleOpen && !IsEndingPlaying && !IsSkillTreeOpen;

        public double OrderSpawnMultiplier
        {
            get
            {
                double m = (1d + GetSkillLevel(SkillId.OrderSurge) * 0.40d) * (IsFastMode ? 1.35d : 1d);
                if (ActivePolicy == LogisticsPolicy.DawnRocket) m *= 0.85d;
                return m;
            }
        }

        public double GlobalPriceMultiplier
        {
            get
            {
                double m = Math.Pow(1.15d, GetSkillLevel(SkillId.PremiumPricing))
                    * (IsFastMode ? config.fastDemoMultiplier : 1d)
                    * GetRebirthPermanentMultiplier();
                if (HasTrafficHack) m *= 1.15d;
                if (HasUndergroundHyperloop) m *= 1.20d;
                if (HasOrbitalRailgun) m *= 1.50d;
                if (HasViralReviewBoom && ComboCount >= ViralComboThreshold) m *= 1.40d;
                // v3.0 A-3 경제 심화 / C-3 각인 / D-4 계약 인장
                m *= Math.Pow(1.09d, GetSkillLevel(SkillId.FreightRate));
                m *= Math.Pow(1.07d, GetSkillLevel(SkillId.RouteDensity));
                m *= Math.Pow(1.12d, GetSkillLevel(SkillId.HubThroughput));
                m *= 1d + config.engravingRevenuePerLevel * GetEngravingLevel(EngravingId.Revenue);
                m *= Math.Pow(config.contractSealMultiplier, _contractSeals);
                return m;
            }
        }

        /// <summary>바이럴 발동 콤보 (특허/액티브: ViralFandom 보유 시 25 → 15).</summary>
        public int ViralComboThreshold => GetSkillLevel(SkillId.ViralFandom) > 0 ? config.viralFandomComboThreshold : 25;

        public float ComboDuration
        {
            get
            {
                float d = config.comboDuration + (HasComboLimitBreak ? 2.5f : 0f);
                if (ActivePolicy == LogisticsPolicy.HyperCombo) d *= 0.75f;
                return d;
            }
        }

        public int ComboMaxCap => HasComboLimitBreak ? 100 : 20;

        public VehicleTier HighestUnlockedVehicleTier
        {
            get
            {
                if (GetSkillLevel(SkillId.UnlockOrbitalRocket) > 0) return VehicleTier.OrbitalRocket;
                if (GetSkillLevel(SkillId.UnlockPlane) > 0) return VehicleTier.Plane;
                if (GetSkillLevel(SkillId.UnlockShip) > 0) return VehicleTier.Ship;
                if (GetSkillLevel(SkillId.UnlockContinentalTrain) > 0) return VehicleTier.IntlTrain;
                if (GetSkillLevel(SkillId.UnlockCoastalShip) > 0) return VehicleTier.CoastalShip;
                if (GetSkillLevel(SkillId.UnlockTrain) > 0) return VehicleTier.Train;
                if (GetSkillLevel(SkillId.UnlockMetroRail) > 0) return VehicleTier.MetroRail;
                if (GetSkillLevel(SkillId.UnlockMetroVan) > 0) return VehicleTier.MetroVan;
                if (GetSkillLevel(SkillId.UnlockTrailer) > 0) return VehicleTier.Trailer;
                if (GetSkillLevel(SkillId.UnlockTruck) > 0) return VehicleTier.Truck;
                if (GetSkillLevel(SkillId.UnlockMotorcycle) > 0) return VehicleTier.Motorcycle;
                if (GetSkillLevel(SkillId.UnlockEBike) > 0) return VehicleTier.EBike;
                if (GetSkillLevel(SkillId.UnlockBicycle) > 0) return VehicleTier.Bicycle;
                return VehicleTier.Walk;
            }
        }

        public event Action<double> OnMoneyChanged;
        public event Action<double, int, bool, bool> OnDeliveryCompleted;
        public event Action<SkillId, int> OnSkillPurchased;
        public event Action<GamePhase> OnPhaseUnlocked;
        public event Action<GamePhase> OnViewingPhaseChanged;
        public event Action OnEndingTriggered;
        public event Action OnStatsChanged;
        public event Action<string, Color> OnToastRequested;
        public event Action<bool> OnSkillTreeToggled;
        public event Action OnGameReset;
        public event Action<int> OnRebirthCompleted;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
        }

        // ─── WebGL 생존 훅: 포커스 이탈·탭 숨김·종료 직전에 저장 + IndexedDB 동기화 ───
        // (치명 A1: 30초 자동 저장만으로는 새로고침 순간의 진행이 사라진다)
        private void OnApplicationPause(bool pauseStatus)
        {
            if (pauseStatus) SaveForBackground();
        }

        private void OnApplicationFocus(bool hasFocus)
        {
            if (!hasFocus) SaveForBackground();
        }

        private void OnApplicationQuit()
        {
            SaveForBackground();
        }

        /// <summary>백그라운드 전환/종료 시 조용히 저장하고 IndexedDB에 확실히 반영한다.</summary>
        public void SaveForBackground()
        {
            if (config == null || IsTitleOpen) return;
            SaveCurrentGame(showToast: false);
            SaveLoadManager.SyncFileSystem();
        }

        public void Initialize(GameConfig gameConfig)
        {
            if (Instance == null) Instance = this;
            config = gameConfig != null ? gameConfig : GameConfig.CreateRuntimeDefault();
            ResetRuntimeState(keepTitleOpen: true);
        }

        public void ResetRuntimeState(bool keepTitleOpen, bool preserveRebirth = false)
        {
            Money = config.startingMoney;
            TotalEarned = 0d;
            TotalDeliveries = 0;
            CurrentDps = 0d;
            ComboCount = 0;
            MaxCombo = 0;
            ComboTimer = 0f;
            _dpsWindow.Clear();
            _dpsWindowSum = 0d;
            _passiveHiddenPhaseDps = 0d;

            if (!preserveRebirth)
            {
                ElapsedPlayTime = 0f;
                LifetimeEarned = 0d;
                RebirthCount = 0;
                PatentPoints = 0;
                EventsCleared = 0;
                ActivePolicy = LogisticsPolicy.None;
                _unlockedPerks.Clear();
                Array.Clear(_landmarkLevels, 0, _landmarkLevels.Length);
                // v3.0 메타: 완전 초기화(새 게임)에서만 특화 루트·각인·계약 인장을 비운다.
                Array.Clear(_engravingLevels, 0, _engravingLevels.Length);
                _engravingSpentPoints = 0;
                _contractSeals = 0;
                _completedContracts = 0;
                _ladderCostDiscountSteps = 0;
                _route = SpecializationRoute.None;
                _routeRerollUsed = false;
                _timeEchoRemaining = 0f;
                _freeSkillPurchasesLeft = 0;
                _expressChainTimer = 0f;
                _expressChainVips = 0;
            }

            EnsureProgressionState();
            for (int p = 0; p < _phaseBoards.Length; p++)
            {
                _phaseBoards[p].ResetProgress(resetStay: true);
            }

            HighestUnlockedPhase = GamePhase.Neighborhood;
            ViewingPhase = GamePhase.Neighborhood;
            IsEndingCompleted = false;
            IsEndingPlaying = false;
            IsSkillTreeOpen = false;
            IsTitleOpen = keepTitleOpen;
            OnboardingStep = preserveRebirth ? 3 : 0;

            _skillLevels.Clear();
            foreach (SkillId id in Enum.GetValues(typeof(SkillId)))
            {
                _skillLevels[id] = 0;
            }

            // 환생 특허 1 보유 시 시작부터 자전거 1레벨 지급
            if (preserveRebirth && HasRebirthPerk(RebirthPerkId.MagnetStarter))
            {
                _skillLevels[SkillId.UnlockBicycle] = 1;
            }

            _airdropTimer = 8f;
            _autoSaveTimer = 0f;
            Time.timeScale = 1f;
            OnMoneyChanged?.Invoke(Money);
            OnViewingPhaseChanged?.Invoke(ViewingPhase);
            OnStatsChanged?.Invoke();
            OnGameReset?.Invoke();
        }

        /// <summary>기본 특허 6종(1~6) 보유 수.</summary>
        private int CountBasePatents()
        {
            int n = 0;
            for (int i = 0; i <= (int)RebirthPerkId.OrbitalClearance; i++)
            {
                if (_unlockedPerks.Contains((RebirthPerkId)i)) n++;
            }
            return n;
        }

        /// <summary>Phase 계약 보드 6개와 계약 사다리 12건이 준비됐는지 보장한다.</summary>
        private void EnsureProgressionState()
        {
            for (int i = 0; i < _phaseBoards.Length; i++)
            {
                if (_phaseBoards[i] == null)
                {
                    _phaseBoards[i] = new PhaseContractBoard((GamePhase)i);
                }
            }

            if (_contractLadder.Count == 0)
            {
                _contractLadder.AddRange(ContractLadder.CreateEntries());
            }
        }

        public bool ExecuteRebirth()
        {
            if (!CanRebirth()) return false;

            bool hadAllSixPatents = CountBasePatents() >= 6;
            RebirthCount++;
            PatentPoints++;
            // C-3: 특허 6종을 모두 해금한 뒤에는 환생 1회당 +1pt 를 더 준다.
            if (hadAllSixPatents) PatentPoints++;
            GrantRebirthPerks(RebirthCount);

            // 시작 각인: 이전 회차 수익의 0.5% x Lv 을 시작 자금으로 지급
            double startupMoney = 0d;
            int startupLv = GetEngravingLevel(EngravingId.Startup);
            if (startupLv > 0)
            {
                startupMoney = Math.Max(0d, TotalEarned * config.engravingStartupRatioPerLevel * startupLv);
            }

            ResetRuntimeState(keepTitleOpen: false, preserveRebirth: true);

            if (startupMoney > 0d)
            {
                AddDirectMoney(startupMoney);
                PushToast($"시작 각인 Lv.{startupLv}: 시작 자금 +{NumberFormatter.FormatMoney(startupMoney)}", config.mintPrimaryColor);
            }

            // 특허 8 시간 잔상: 환생 직후 90초 전역 3배속 + 첫 스킬 3개 무료
            if (HasRebirthPerk(RebirthPerkId.TimeEcho))
            {
                _timeEchoRemaining = 90f;
                _freeSkillPurchasesLeft = 3;
                PushToast("특허 8 [시간 잔상] 발동: 90초 전역 3배속 + 스킬 3개 무료!", config.boostedRouteLineColor);
            }

            // 거점 특화는 환생 시 초기화(계약 인장은 영구)
            if (Map.WorldPhaseMapController.Instance != null)
            {
                Map.WorldPhaseMapController.Instance.ResetAllHubSpecializations();
                Map.WorldPhaseMapController.Instance.ApplySavedState(GamePhase.Neighborhood, new List<int>());
            }
            if (Courier.RouteNetworkController.Instance != null)
            {
                Courier.RouteNetworkController.Instance.ApplySavedRoutes(new List<MacroRouteSaveEntry>(), GamePhase.Neighborhood);
            }
            if (Courier.CourierManager.Instance != null)
            {
                Courier.CourierManager.Instance.SyncCouriersFromGameManager();
            }

            ProceduralAudioManager.Instance?.PlayGoldenFanfare();
            RebirthPerkId? nextPerk = GetNextUnlockablePerk();
            string perkName = nextPerk.HasValue ? GetPerkTitle(nextPerk.Value) : $"환생 시너지 #{RebirthCount}";
            PushToast($"★ 환생 {RebirthCount}회 달성! [{perkName}] 특허 영구 해금!", config.phase4GoldColor);
            OnRebirthCompleted?.Invoke(RebirthCount);
            SaveCurrentGame(showToast: false);
            return true;
        }

        public static string GetPerkTitle(RebirthPerkId perk) => perk switch
        {
            RebirthPerkId.MagnetStarter => "특허 1: 자석 커서 & 스타터 바이크",
            RebirthPerkId.ShadowClone => "특허 2: 홀로그램 분신 라이더 x2",
            RebirthPerkId.TimeWarp => "특허 3: 시간 왜곡 오버클럭",
            RebirthPerkId.DimensionalPortal => "특허 4: 차원 지름길 웜홀",
            RebirthPerkId.QuantumDuplicate => "특허 5: 양자 복제 택배 (35%)",
            RebirthPerkId.OrbitalClearance => "특허 6: 성층권 궤도 허가증 (진엔딩 해금)",
            _ => "특허"
        };

        public static string GetPerkDescription(RebirthPerkId perk) => perk switch
        {
            RebirthPerkId.MagnetStarter => "오라 반경 +2.2m 확장, 환생 즉시 자전거 지급 & 영구 수익 x1.35",
            RebirthPerkId.ShadowClone => "동네 배달원 +2명 영구 상시 합류 & 영구 수익 x1.45",
            RebirthPerkId.TimeWarp => "배달 속도 +35%, 피버 게이지 충전 2배 & 영구 수익 x1.55",
            RebirthPerkId.DimensionalPortal => "항상 지름길 직선 돌파 적용 & 영구 수익 x1.65",
            RebirthPerkId.QuantumDuplicate => "배달 시 35% 확률로 상자 2배 양자 복제 & 영구 수익 x1.75",
            RebirthPerkId.OrbitalClearance => "6회 환생 증표! 최종 '전 세계 1초 궤도 로켓' 발사 권한 해금",
            _ => ""
        };

        public void SelectPolicy(LogisticsPolicy policy)
        {
            ActivePolicy = policy;
            PushToast($"물류 정책 변경: {GetPolicyLabel(policy)}", config.mintPrimaryColor);
            OnStatsChanged?.Invoke();
        }

        public double GetLandmarkUpgradeCost(GamePhase phase)
        {
            int lvl = GetLandmarkLevel(phase);
            double baseCost = phase switch
            {
                GamePhase.Neighborhood => 2200d,
                GamePhase.City => 180000d,
                GamePhase.Metro => 4200000d,
                GamePhase.National => 24000000d,
                GamePhase.Continental => 420000000d,
                _ => 2500000000d
            };
            return Math.Round(baseCost * Math.Pow(2.8d, lvl));
        }

        public bool TryUpgradeLandmark(GamePhase phase)
        {
            int idx = Mathf.Clamp((int)phase, 0, _landmarkLevels.Length - 1);
            int maxLevel = LandmarkMaxLevel;
            if (_landmarkLevels[idx] >= maxLevel) return false;
            double cost = GetLandmarkUpgradeCost(phase);
            if (!TrySpendMoney(cost)) return false;
            _landmarkLevels[idx]++;
            ProceduralAudioManager.Instance?.PlayUpgradeChime();
            PushToast($"[{phase}] 랜드마크 Lv.{_landmarkLevels[idx]} 완공! (지역 수익 +{GetLandmarkBonusPerLevel() * 100d:0}%)", config.phase4GoldColor);
            OnStatsChanged?.Invoke();
            return true;
        }

        public void RecordEventCleared(double bonusReward)
        {
            EventsCleared++;
            AddDirectMoney(bonusReward);
            ProceduralAudioManager.Instance?.PlayGoldenFanfare();
        }

        public void SetTitleOpen(bool open)
        {
            IsTitleOpen = open;
            OnStatsChanged?.Invoke();
        }

        public void SetFastMode(bool fast)
        {
            IsFastMode = fast;
            OnStatsChanged?.Invoke();
        }

        public void SetPermanentDarkMode(bool dark)
        {
            PermanentDarkMode = dark;
            OnStatsChanged?.Invoke();
        }

        public void SetSkillTreeOpen(bool open)
        {
            if (IsTitleOpen || IsEndingPlaying) open = false;
            if (IsSkillTreeOpen == open) return;

            IsSkillTreeOpen = open;
            Time.timeScale = open ? 0.14f : 1f;
            OnSkillTreeToggled?.Invoke(open);
        }

        public void SetViewingPhase(GamePhase phase)
        {
            if ((int)phase > (int)HighestUnlockedPhase) return;
            if (ViewingPhase == phase) return;

            ViewingPhase = phase;
            OnViewingPhaseChanged?.Invoke(phase);
            OnStatsChanged?.Invoke();
        }

        public void SetEndingPlaying(bool playing)
        {
            IsEndingPlaying = playing;
            if (!playing)
            {
                Time.timeScale = IsSkillTreeOpen ? 0.14f : 1f;
            }
        }

        public void SetPassiveHiddenPhaseDps(double dps)
        {
            _passiveHiddenPhaseDps = Math.Max(0d, dps);
        }

        // ─── 초반 온보딩 미션 ───

        public void NotifyOnboardingBoost()
        {
            if (IsTitleOpen || OnboardingStep != 0) return;
            OnboardingStep = 1;
            AddDirectMoney(15d);
            PushToast("미션 1/3 완료! (+₩15 보너스) 이제 가게 상자를 훑어보세요!", config.mintPrimaryColor);
            OnStatsChanged?.Invoke();
        }

        public void NotifyOnboardingSweep()
        {
            if (IsTitleOpen || OnboardingStep != 1) return;
            OnboardingStep = 2;
            AddDirectMoney(25d);
            PushToast("미션 2/3 완료! (+₩25 보너스) 하단에서 첫 스킬을 업그레이드하세요!", config.mintPrimaryColor);
            OnStatsChanged?.Invoke();
        }

        // ─── 탈것 티어별 스킬 배율 ───

        public int GetVehicleUpgradeLevel(VehicleTier tier)
        {
            return tier switch
            {
                VehicleTier.Bicycle => GetSkillLevel(SkillId.UnlockBicycle),
                VehicleTier.EBike => GetSkillLevel(SkillId.UnlockEBike),
                VehicleTier.Motorcycle => GetSkillLevel(SkillId.UnlockMotorcycle),
                VehicleTier.Truck => GetSkillLevel(SkillId.UnlockTruck),
                VehicleTier.Trailer => GetSkillLevel(SkillId.UnlockTrailer),
                VehicleTier.Train => GetSkillLevel(SkillId.UnlockTrain),
                VehicleTier.Ship => GetSkillLevel(SkillId.UnlockShip),
                VehicleTier.Plane => GetSkillLevel(SkillId.UnlockPlane),
                VehicleTier.OrbitalRocket => GetSkillLevel(SkillId.UnlockOrbitalRocket),
                VehicleTier.MetroVan => GetSkillLevel(SkillId.UnlockMetroVan),
                VehicleTier.MetroRail => GetSkillLevel(SkillId.UnlockMetroRail),
                VehicleTier.IntlTrain => GetSkillLevel(SkillId.UnlockContinentalTrain),
                VehicleTier.CoastalShip => GetSkillLevel(SkillId.UnlockCoastalShip),
                _ => 0
            };
        }

        /// <summary>
        /// 3층 사다리(Lv.1 해금 / Lv.2~3 강화 / Lv.4~5 명장).
        /// Lv.2~3: 속도 +35%, 수익 +35%, 적재 +2 / Lv.4~5: 속도 +8%, 수익 +12%, 적재 +1 (Lv.5 함대 +1).
        /// </summary>
        public float GetVehicleSpeedMultiplier(VehicleTier tier)
        {
            int lvl = GetVehicleUpgradeLevel(tier);
            float mult = 1f;
            if (lvl >= 2) mult += Mathf.Min(lvl - 1, 2) * 0.35f;
            if (lvl >= 4) mult += 0.08f;
            if (lvl >= 5) mult += 0.08f;
            if (HasRebirthPerk(RebirthPerkId.TimeWarp)) mult *= 1.35f;
            if (ActivePolicy == LogisticsPolicy.DroneAllIn && tier <= VehicleTier.Train) mult *= 0.85f;
            return mult * GetGlobalSpeedMultiplier();
        }

        public double GetVehicleRevenueMultiplier(VehicleTier tier)
        {
            int lvl = GetVehicleUpgradeLevel(tier);
            if (lvl <= 1) return 1d;
            double mult = Math.Pow(1.35d, Mathf.Min(lvl - 1, 2));
            if (lvl >= 4) mult *= 1.12d;
            if (lvl >= 5) mult *= 1.12d;
            return mult;
        }

        public int GetVehicleBonusCapacity(VehicleTier tier)
        {
            int lvl = GetVehicleUpgradeLevel(tier);
            if (lvl <= 1) return 0;
            int bonus = Mathf.Min(lvl - 1, 2) * 2;
            if (lvl >= 4) bonus += 1;
            if (lvl >= 5) bonus += 1;
            return bonus;
        }

        /// <summary>Lv.5 명장 개조 시 노선당 함대 +1.</summary>
        public int GetVehicleFleetBonus(VehicleTier tier)
        {
            return GetVehicleUpgradeLevel(tier) >= 5 ? 1 : 0;
        }

        private void Update()
        {
            if (config == null) return;

            if (!IsTitleOpen && !IsEndingCompleted)
            {
                ElapsedPlayTime += Time.unscaledDeltaTime;
            }

            if (_passiveHiddenPhaseDps > 0d && !IsTitleOpen)
            {
                double passiveGain = _passiveHiddenPhaseDps * Time.deltaTime;
                Money += passiveGain;
                TotalEarned += passiveGain;
                LifetimeEarned += passiveGain;
            }

            // 드론 공중 낙하산 투하 스킬(DroneAirdrop) 주기적 보급 포드 보상
            if (!IsTitleOpen && DroneAirdropLevel > 0)
            {
                _airdropTimer -= Time.deltaTime;
                if (_airdropTimer <= 0f)
                {
                    _airdropTimer = Mathf.Max(4f, 11f - DroneAirdropLevel * 2.5f);
                    double dropBonus = GetPhaseBaseReward(ViewingPhase) * (6d + DroneAirdropLevel * 4d) * (ActivePolicy == LogisticsPolicy.DroneAllIn ? 2d : 1d);
                    AddDirectMoney(dropBonus);
                    PushToast($"[에어드랍 투하!] 보급 포드 정산 +{NumberFormatter.FormatMoney(dropBonus)}", config.boostedRouteLineColor);
                }
            }

            bool statsDirty = false;
            if (ComboTimer > 0f)
            {
                ComboTimer -= Time.deltaTime;
                if (ComboTimer <= 0f)
                {
                    ComboTimer = 0f;
                    ComboCount = 0;
                    statsDirty = true;
                }
            }

            float cutoff = Time.time - DpsWindowSeconds;
            while (_dpsWindow.Count > 0 && _dpsWindow.Peek().Timestamp < cutoff)
            {
                _dpsWindowSum -= _dpsWindow.Dequeue().Reward;
                statsDirty = true;
            }

            _statsRefreshTimer += Time.unscaledDeltaTime;
            if (statsDirty || _statsRefreshTimer >= 0.2f)
            {
                _statsRefreshTimer = 0f;
                CurrentDps = Math.Max(0d, _dpsWindowSum / DpsWindowSeconds) + _passiveHiddenPhaseDps;
                OnMoneyChanged?.Invoke(Money);
                OnStatsChanged?.Invoke();
            }

            _autoSaveTimer += Time.unscaledDeltaTime;
            if (!IsTitleOpen && _autoSaveTimer >= 30f)
            {
                _autoSaveTimer = 0f;
                SaveCurrentGame(showToast: false);
            }

            UpdateProgressionTimers();
        }

        /// <summary>Phase 체류 시간 · 시간 잔상 · 특급 90초 체인 타이머.</summary>
        private void UpdateProgressionTimers()
        {
            if (IsTitleOpen || IsEndingPlaying || IsSkillTreeOpen) return;

            EnsureProgressionState();
            // A-4 계약 체류 하한: 지금 진행 중인 Phase에서 보낸 시간을 쌓는다.
            GetPhaseBoard(HighestUnlockedPhase).AddStay(Time.unscaledDeltaTime);

            if (_timeEchoRemaining > 0f)
            {
                _timeEchoRemaining = Mathf.Max(0f, _timeEchoRemaining - Time.unscaledDeltaTime);
                if (_timeEchoRemaining <= 0f)
                {
                    _freeSkillPurchasesLeft = 0;
                    PushToast("시간 잔상 종료 — 전역 3배속이 끝났습니다.", config.uiTextSecondary);
                }
            }

            if (_expressChainTimer > 0f)
            {
                _expressChainTimer -= Time.unscaledDeltaTime;
                if (_expressChainTimer <= 0f)
                {
                    _expressChainTimer = 0f;
                    _expressChainVips = 0;
                }
            }
        }

        // ─── Phase 계약 / 계약 사다리 이벤트 ───

        public void NotifySweep(int count = 1)
        {
            EnsureProgressionState();
            GetPhaseBoard(ViewingPhase).Apply(PhaseContractKind.SweepCount, count);
        }

        public void NotifyHubConnected(bool newlyBuilt)
        {
            EnsureProgressionState();
            if (newlyBuilt) GetPhaseBoard(ViewingPhase).Apply(PhaseContractKind.HubLink, 1);
        }

        public void NotifyFeverActivated()
        {
            EnsureProgressionState();
            GetPhaseBoard(ViewingPhase).Apply(PhaseContractKind.FeverCount, 1);
        }

        private void NotifyGoldenSettled()
        {
            EnsureProgressionState();
            GetPhaseBoard(ViewingPhase).Apply(PhaseContractKind.GoldenVip, 1);

            // D-4 특급 라인: 90초 안에 VIP 연속 완료
            if (_expressChainTimer <= 0f) _expressChainVips = 0;
            _expressChainTimer = 90f;
            _expressChainVips++;
            for (int i = 0; i < _contractLadder.Count; i++)
            {
                ContractLadderEntry e = _contractLadder[i];
                if (e.Line == ContractLineKind.Express && !e.IsComplete && StageUnlocked(e))
                {
                    e.Add(1);
                    if (e.IsComplete) HandleContractCompleted(e);
                }
            }
        }

        private static bool StageUnlocked(ContractLadderEntry entry)
        {
            return entry.Stage >= 1;
        }

        private void HandleContractCompleted(ContractLadderEntry entry)
        {
            _completedContracts++;
            _contractSeals++;

            switch (entry.Line)
            {
                case ContractLineKind.Always:
                    _ladderCostDiscountSteps++;
                    PushToast($"계약 사다리 [{entry.Title}] 완료! 스킬 비용 -{_ladderCostDiscountSteps}%(영구) · 계약 인장 x{_contractSeals}", config.mintPrimaryColor);
                    break;

                case ContractLineKind.Express:
                {
                    double bonus = Math.Max(1d, CurrentDps * 120d);
                    AddDirectMoney(bonus);
                    PushToast($"계약 사다리 [{entry.Title}] 완료! +{NumberFormatter.FormatMoney(bonus)} · 계약 인장 x{_contractSeals}", config.phase4GoldColor);
                    break;
                }

                default:
                    PushToast($"계약 사다리 [{entry.Title}] 완료! 계약 인장 x{_contractSeals}", config.phase4GoldColor);
                    break;
            }

            // 라인 4단계 완주 → 특허 포인트 +1 (원래 '5단계마다' 규칙을 12계약 트림에 맞춰 적용)
            bool lineComplete = true;
            for (int i = 0; i < _contractLadder.Count; i++)
            {
                ContractLadderEntry e = _contractLadder[i];
                if (e.Line == entry.Line && !e.IsComplete)
                {
                    lineComplete = false;
                    break;
                }
            }

            if (lineComplete)
            {
                PatentPoints++;
                PushToast($"{entry.Line} 계약 라인 완주! 특허 포인트 +1 (보유 {PatentPoints}pt)", config.phase4GoldColor);
            }

            OnStatsChanged?.Invoke();
        }

        public double GetPhaseBaseReward(GamePhase phase)
        {
            double landmarkBonus = 1d + GetLandmarkLevel(phase) * GetLandmarkBonusPerLevel();
            double raw = phase switch
            {
                GamePhase.Neighborhood => config.baseDeliveryReward
                    * (HasAiDispatch ? 2.0d : 1d)
                    * GetVehicleRevenueMultiplier(IsBicycleUnlocked ? VehicleTier.Bicycle : VehicleTier.Walk),
                GamePhase.City => config.phase2BaseReward,
                GamePhase.Metro => config.metroBaseReward,
                GamePhase.National => config.phase3BaseReward * (1d + AutoConveyorLevel * 0.35d),
                GamePhase.Continental => config.continentalBaseReward
                    * (HasRebirthPerk(RebirthPerkId.ContinentalCharter) ? 1.8d : 1d),
                GamePhase.Global => config.phase4BaseReward,
                _ => config.baseDeliveryReward
            };

            return raw * landmarkBonus * GlobalPriceMultiplier;
        }

        /// <summary>
        /// Phase별 허브 물량(공급) 배율: MetroSupply/ContinentalSupply(레벨당 +18%), RouteDensity(수도권 +6%/Lv).
        /// </summary>
        public double GetPhaseSupplyMultiplier(GamePhase phase)
        {
            // 시뮬레이터와 동일하게 전역 공급 배율로 적용한다.
            //  MetroSupply/ContinentalSupply +18%/Lv, RouteDensity +6%/Lv, BulkDiscount +10%/Lv
            double mult = Math.Pow(1.18d, GetSkillLevel(SkillId.MetroSupply));
            mult *= Math.Pow(1.18d, GetSkillLevel(SkillId.ContinentalSupply));
            mult *= Math.Pow(1.06d, GetSkillLevel(SkillId.RouteDensity));
            mult *= Math.Pow(1.10d, GetSkillLevel(SkillId.BulkDiscount));
            return mult;
        }

        /// <summary>랜드마크 레벨당 지역 수익 보너스 (기본 30%p, LandmarkRestore 레벨당 +10%p).</summary>
        public double GetLandmarkBonusPerLevel()
        {
            return 0.30d + GetSkillLevel(SkillId.LandmarkRestore) * 0.10d;
        }

        public float GetAuraRadiusForPhase(GamePhase phase)
        {
            return AuraRadiusBase * config.GetPhaseScale(phase);
        }

        public void RegisterDelivery(
            Vector3 worldPos,
            int parcelCount,
            double baseRewardPerParcel,
            bool wasBoosted,
            bool isGolden,
            GamePhase phase,
            bool playAudio = true)
        {
            if (config == null || IsTitleOpen) return;

            int safeCount = Mathf.Max(1, parcelCount);
            if (HasRebirthPerk(RebirthPerkId.QuantumDuplicate) && UnityEngine.Random.value < 0.35f)
            {
                safeCount *= 2;
            }

            ComboCount = ComboTimer > 0f ? ComboCount + 1 : 1;
            if (ComboCount > MaxCombo) MaxCombo = ComboCount;
            ComboTimer = ComboDuration;

            float comboStep = ActivePolicy == LogisticsPolicy.HyperCombo ? 0.045f : 0.02f;
            float comboMultiplier = 1f + Mathf.Min(ComboCount - 1, ComboMaxCap) * comboStep;
            float boostMultiplier = wasBoosted ? AuraRevenueMultiplier * (ActivePolicy == LogisticsPolicy.DroneAllIn ? 1.45f : 1f) : 1f;
            float bundleBonus = safeCount > 1 ? 1f + Mathf.Log(safeCount, 2f) * 0.16f : 1f;

            float feverMult = 1f;
            float rushMult = 1f;
            if (FeverAndRushManager.Instance != null)
            {
                if (FeverAndRushManager.Instance.IsFeverActive)
                {
                    feverMult = (config.feverRevenueMultiplier + FeverOverdriveLevel * 0.45f)
                        * (ActivePolicy == LogisticsPolicy.DawnRocket ? 1.8f : 1f);
                }
                if (FeverAndRushManager.Instance.IsRushActive)
                {
                    rushMult = config.rushRevenueMultiplier;
                }
            }

            double goldenMult = isGolden ? config.goldenRewardMultiplier * (1d + GoldenVipLevel * 0.5d) : 1d;
            double reward = Math.Max(1d, Math.Round(baseRewardPerParcel * safeCount * boostMultiplier * comboMultiplier * bundleBonus * feverMult * rushMult * goldenMult));

            Money += reward;
            TotalEarned += reward;
            LifetimeEarned += reward;
            TotalDeliveries += safeCount;
            _totalParcelsSettled += safeCount;
            _dpsWindow.Enqueue(new DeliverySample { Timestamp = Time.time, Reward = reward });
            _dpsWindowSum += reward;
            CurrentDps = (_dpsWindowSum / DpsWindowSeconds) + _passiveHiddenPhaseDps;

            // v3.0 계약 진행도 (Phase 계약 보드 + 계약 사다리)
            EnsureProgressionState();
            PhaseContractBoard board = GetPhaseBoard(phase);
            board.Apply(PhaseContractKind.ParcelCount, safeCount);
            board.Apply(PhaseContractKind.DeliveryCount, 1);
            for (int i = 0; i < _contractLadder.Count; i++)
            {
                ContractLadderEntry e = _contractLadder[i];
                if (e.IsComplete || e.Line == ContractLineKind.Express) continue;
                e.Add(safeCount);
                if (e.IsComplete) HandleContractCompleted(e);
            }
            if (isGolden) NotifyGoldenSettled();

            if (!isGolden && FeverAndRushManager.Instance != null)
            {
                float charge = ((wasBoosted ? 3.2f : 1.8f) + Mathf.Min(safeCount, 6) * 0.3f)
                    * (HasRebirthPerk(RebirthPerkId.TimeWarp) ? 2.0f : 1.0f);
                FeverAndRushManager.Instance.AddFeverCharge(charge);
                // B [피버 체인]: 피버 중 배달마다 지속 +0.5초
                FeverAndRushManager.Instance.ExtendFeverChain();
            }

            OnMoneyChanged?.Invoke(Money);
            OnDeliveryCompleted?.Invoke(reward, ComboCount, wasBoosted, isGolden);
            OnStatsChanged?.Invoke();

            FloatingTextManager.Instance?.ShowDeliveryReward(worldPos, reward, safeCount, wasBoosted, isGolden);
            if (playAudio)
            {
                if (isGolden) ProceduralAudioManager.Instance?.PlayGoldenFanfare();
                else ProceduralAudioManager.Instance?.PlayDeliveryDing(ComboCount, wasBoosted);
            }

            if (VfxParticleManager.Instance != null)
            {
                float scale = config.GetPhaseScale(phase);
                if (isGolden)
                {
                    VfxParticleManager.Instance.PlayGoldenExplosion(worldPos, scale);
                }
                else
                {
                    VfxParticleManager.Instance.PlayDeliveryBurst(worldPos, config.GetPhaseAccentColor(phase), scale, wasBoosted || safeCount >= 3);
                }
            }

            if (wasBoosted || isGolden || safeCount >= 4)
            {
                float phaseScale = config.GetPhaseScale(phase);
                float amp = (isGolden ? 0.32f : (safeCount >= 4 ? 0.16f : 0.08f)) * Mathf.Sqrt(phaseScale);
                CameraRigController.Instance?.AddShake(amp, isGolden ? 0.25f : 0.12f);
            }
        }

        public void AddDirectMoney(double amount)
        {
            if (amount <= 0d) return;
            Money += amount;
            TotalEarned += amount;
            LifetimeEarned += amount;
            _dpsWindow.Enqueue(new DeliverySample { Timestamp = Time.time, Reward = amount });
            _dpsWindowSum += amount;
            OnMoneyChanged?.Invoke(Money);
            OnStatsChanged?.Invoke();
        }

        public bool TrySpendMoney(double amount)
        {
            if (amount < 0d || Money < amount) return false;
            Money -= amount;
            OnMoneyChanged?.Invoke(Money);
            OnStatsChanged?.Invoke();
            return true;
        }

        public int GetSkillLevel(SkillId id)
        {
            return _skillLevels.TryGetValue(id, out int lvl) ? lvl : 0;
        }

        public bool IsSkillMaxed(SkillId id)
        {
            SkillDefinition def = SkillDatabase.Get(id);
            return def == null || GetSkillLevel(id) >= def.MaxLevel;
        }

        public bool ArePrerequisitesMet(SkillId id)
        {
            SkillDefinition def = SkillDatabase.Get(id);
            if (def == null) return false;
            if ((int)HighestUnlockedPhase < (int)def.RequiredPhase) return false;

            // 진엔딩(궤도 로켓)은 최소 6회 환생(성층권 허가증) 필수!
            if (id == SkillId.UnlockOrbitalRocket && (RebirthCount < 6 || !HasRebirthPerk(RebirthPerkId.OrbitalClearance)))
            {
                return false;
            }

            for (int i = 0; i < def.Prerequisites.Length; i++)
            {
                if (GetSkillLevel(def.Prerequisites[i]) <= 0) return false;
            }

            // v3.0 중간 허가의 '다른 노드 최소 레벨' 조건
            if (SkillDatabase.TryGetLevelGates(id, out var levelGates))
            {
                for (int i = 0; i < levelGates.Length; i++)
                {
                    if (GetSkillLevel(levelGates[i].skill) < levelGates[i].level) return false;
                }
            }

            // A-2 도시 물류 허가: 랜드마크 Lv.2 + 도시 허브 5/7
            if (id == SkillId.PermitCityB)
            {
                if (GetLandmarkLevel(GamePhase.City) < 2) return false;
                if (CountUnlockedHubs(GamePhase.City) < 5) return false;
            }

            // A-1 탈것 Lv.4~5는 해당 Phase 정비 계약이 있어야 구매 가능
            if (SkillDatabase.RequiresServiceContractForLevel(GetSkillLevel(id) + 1) && IsVehicleUnlockNode(id))
            {
                SkillId contractId = SkillDatabase.GetServiceContractFor(def.RequiredPhase);
                if (GetSkillLevel(contractId) <= 0) return false;
            }

            return true;
        }

        public static bool IsVehicleUnlockNode(SkillId id)
        {
            return id == SkillId.UnlockBicycle || id == SkillId.UnlockEBike || id == SkillId.UnlockMotorcycle
                || id == SkillId.UnlockTruck || id == SkillId.UnlockTrailer || id == SkillId.UnlockTrain
                || id == SkillId.UnlockShip || id == SkillId.UnlockPlane
                || id == SkillId.UnlockMetroVan || id == SkillId.UnlockMetroRail
                || id == SkillId.UnlockContinentalTrain || id == SkillId.UnlockCoastalShip;
        }

        public int CountUnlockedHubs(GamePhase phase)
        {
            if (Map.WorldPhaseMapController.Instance == null) return 0;
            IReadOnlyList<Map.MacroHubNode> hubs = Map.WorldPhaseMapController.Instance.GetHubsInPhase(phase);
            int count = 0;
            for (int i = 0; i < hubs.Count; i++)
            {
                if (hubs[i] != null && hubs[i].IsUnlocked) count++;
            }
            return count;
        }

        /// <summary>게이트 구매에 남은 계약·체류 조건 설명 (HUD/툴팁용). 비어 있으면 충족.</summary>
        public string GetGateLockReason(SkillId id)
        {
            if (!SkillDatabase.IsPhaseGate(id)) return string.Empty;

            GamePhase source = SkillDatabase.GetGateSourcePhase(id);
            PhaseContractBoard board = GetPhaseBoard(source);
            int contractsLeft = Mathf.Max(0, config.contractStayRequiredCount - board.CompletedCount);
            float stayLeft = Mathf.Max(0f, config.contractStayMinSeconds - board.StaySeconds);
            if (contractsLeft <= 0 && stayLeft <= 0f) return string.Empty;

            var sb = new System.Text.StringBuilder();
            sb.Append($"[{source}] 계약 {board.CompletedCount}/{config.contractStayRequiredCount}");
            if (stayLeft > 0f) sb.Append($" · 체류 {NumberFormatter.FormatTime(stayLeft)} 남음");
            return sb.ToString();
        }

        /// <summary>에디터 스모크 테스트용: 현재 Phase 계약 6건과 체류 하한을 즉시 채운다.</summary>
        public void ForceCompleteCurrentPhaseContracts()
        {
            EnsureProgressionState();
            PhaseContractBoard board = GetPhaseBoard(HighestUnlockedPhase);
            for (int i = 0; i < board.Objectives.Count; i++)
            {
                board.Objectives[i].Add(board.Objectives[i].Target);
            }
            board.AddStay(config.contractStayMinSeconds + 1f);
        }

        public bool IsGateContractSatisfied(SkillId id)
        {
            if (!SkillDatabase.IsPhaseGate(id)) return true;
            PhaseContractBoard board = GetPhaseBoard(SkillDatabase.GetGateSourcePhase(id));
            return board.CompletedCount >= config.contractStayRequiredCount
                && board.StaySeconds >= config.contractStayMinSeconds;
        }

        public double GetSkillCost(SkillId id)
        {
            SkillDefinition def = SkillDatabase.Get(id);
            if (def == null) return 0d;

            double cost = def.GetCost(GetSkillLevel(id));

            // A-3 대량 계약: 모든 스킬 비용 -4%/Lv (최대 -16%)
            cost *= Math.Pow(1d - 0.04d, GetSkillLevel(SkillId.BulkDiscount));
            // D-4 상시 계약 라인: 영구 스킬 비용 -1%씩
            cost *= Math.Pow(1d - 0.01d, _ladderCostDiscountSteps);

            // A-4 허가 갱신비 = 기본가 x 1.5^환생회차 (Phase 게이트에만, 최종 로켓 제외)
            if (SkillDatabase.IsPhaseGate(id) && GetSkillLevel(id) == 0)
            {
                cost *= Math.Pow(config.permitRenewalAlpha, RebirthCount);
            }

            return Math.Round(cost);
        }

        public bool CanPurchaseSkill(SkillId id)
        {
            return !IsSkillMaxed(id) && ArePrerequisitesMet(id) && IsGateContractSatisfied(id)
                && (Money >= GetSkillCost(id) || _freeSkillPurchasesLeft > 0);
        }

        public int CountAffordableSkills()
        {
            int count = 0;
            IReadOnlyList<SkillDefinition> all = SkillDatabase.AllSkills;
            for (int i = 0; i < all.Count; i++)
            {
                if (CanPurchaseSkill(all[i].Id)) count++;
            }
            return count;
        }

        public bool TryPurchaseSkill(SkillId id)
        {
            if (!CanPurchaseSkill(id)) return false;

            double cost = GetSkillCost(id);
            if (_freeSkillPurchasesLeft > 0)
            {
                _freeSkillPurchasesLeft--;
                PushToast($"특허 8 [시간 잔상]: {SkillDatabase.Get(id)?.Title} 무료 해금! (남은 무료 {_freeSkillPurchasesLeft})", config.boostedRouteLineColor);
            }
            else
            {
                Money -= cost;
            }
            int newLevel = GetSkillLevel(id) + 1;
            _skillLevels[id] = newLevel;

            if (OnboardingStep < 3)
            {
                OnboardingStep = 3;
                PushToast("기본 조작 마스터! 동네 업그레이드를 다지고 도시로 진출하세요!", config.mintPrimaryColor);
            }

            ProceduralAudioManager.Instance?.PlayUpgradeChime();
            HandleSpecialSkillUnlock(id, newLevel);

            OnMoneyChanged?.Invoke(Money);
            OnSkillPurchased?.Invoke(id, newLevel);
            OnStatsChanged?.Invoke();
            return true;
        }

        private void HandleSpecialSkillUnlock(SkillId id, int newLevel)
        {
            switch (id)
            {
                case SkillId.UnlockBicycle:
                    if (newLevel == 1)
                    {
                        ProceduralAudioManager.Instance?.PlayBicycleBell();
                        PushToast("자전거 해금! 배달 속도 대폭 상승!", config.mintPrimaryColor);
                    }
                    break;

                case SkillId.UnlockPhase2City:
                    SetSkillTreeOpen(false);
                    UnlockPhase(GamePhase.City);
                    PushToast("Phase 2 [도시 진출] — 심리스 줌아웃!", config.phase2OrangeColor);
                    break;

                case SkillId.UnlockMotorcycle:
                    if (newLevel == 1) ProceduralAudioManager.Instance?.PlayMotorRev();
                    break;

                case SkillId.UnlockTruck:
                    if (newLevel == 1) ProceduralAudioManager.Instance?.PlayTruckHorn();
                    break;

                case SkillId.UnlockPhase3National:
                    SetSkillTreeOpen(false);
                    UnlockPhase(GamePhase.National);
                    PushToast("Phase 3 [전국 진출] — 드래그로 도시 노선을 연결하세요!", config.phase3RedColor);
                    break;

                case SkillId.UnlockTrain:
                    if (newLevel == 1) ProceduralAudioManager.Instance?.PlayTrainWhistle();
                    break;

                case SkillId.UnlockPhase4Global:
                    SetSkillTreeOpen(false);
                    UnlockPhase(GamePhase.Global);
                    PushToast("Phase 4 [전세계 진출] — 바다·하늘 제트기류 브러시 해금!", config.phase4BlueColor);
                    break;

                case SkillId.UnlockShip:
                    if (newLevel == 1) ProceduralAudioManager.Instance?.PlayShipHorn();
                    break;

                case SkillId.UnlockPlane:
                    if (newLevel == 1) ProceduralAudioManager.Instance?.PlayJetWhoosh();
                    break;

                case SkillId.UnlockOrbitalRocket:
                    SetSkillTreeOpen(false);
                    IsEndingCompleted = true;
                    ProceduralAudioManager.Instance?.PlayRocketLaunch();
                    PushToast("★ 전 세계 1초 배송 프로젝트 가동!", config.phase4GoldColor);
                    OnEndingTriggered?.Invoke();
                    break;

                case SkillId.UnlockMetro:
                    SetSkillTreeOpen(false);
                    UnlockPhase(GamePhase.Metro);
                    PushToast("Phase 2.5 [수도권 진출] — 서울 25구 10허브 & 수도권 전철 개방!", config.metroCyanColor);
                    break;

                case SkillId.UnlockContinental:
                    SetSkillTreeOpen(false);
                    UnlockPhase(GamePhase.Continental);
                    PushToast("Phase 3.5 [대륙 진출] — 동아시아 12허브 & 국제 화물열차 개방!", config.continentalPurpleColor);
                    break;

                case SkillId.UnlockMetroVan:
                    if (newLevel == 1) ProceduralAudioManager.Instance?.PlayTruckHorn();
                    break;

                case SkillId.UnlockMetroRail:
                case SkillId.UnlockContinentalTrain:
                    if (newLevel == 1) ProceduralAudioManager.Instance?.PlayTrainWhistle();
                    break;

                case SkillId.UnlockCoastalShip:
                    if (newLevel == 1) ProceduralAudioManager.Instance?.PlayShipHorn();
                    break;

                case SkillId.CargoToss:
                    if (newLevel == 1) PushToast("액티브 [집어 던지기] 해금! 좌클릭 홀드로 상자를 집어 던지세요.", config.boostedRouteLineColor);
                    break;

                case SkillId.SingularityCollapse:
                    if (newLevel == 1) PushToast("액티브 [특이점 붕괴] 해금! 우클릭을 2.5초 홀드하세요.", config.boostedRouteLineColor);
                    break;

                case SkillId.FeverChain:
                    if (newLevel == 1) PushToast("액티브 [피버 체인] 해금! 피버 중 배달로 지속시간을 늘리세요.", config.boostedRouteLineColor);
                    break;

                case SkillId.ViralFandom:
                    if (newLevel == 1) PushToast($"액티브 [브랜드 팬덤] 해금! {config.viralFandomComboThreshold}콤보부터 바이럴이 터집니다.", config.boostedRouteLineColor);
                    break;
            }
        }

        private void UnlockPhase(GamePhase newPhase)
        {
            if ((int)newPhase > (int)HighestUnlockedPhase)
            {
                HighestUnlockedPhase = newPhase;
            }

            ViewingPhase = newPhase;
            OnPhaseUnlocked?.Invoke(newPhase);
            OnViewingPhaseChanged?.Invoke(newPhase);
            SaveCurrentGame(showToast: false);
        }

        /// <summary>C-2 특화 루트 선택(3회차 이후 3택1, 5회차 이후 1회 변경).</summary>
        public bool TrySelectRoute(SpecializationRoute route)
        {
            if (route == SpecializationRoute.None) return false;

            if (!HasChosenRoute)
            {
                if (!CanChooseRoute) return false;
                _route = route;
            }
            else
            {
                if (!CanRerollRoute) return false;
                _route = route;
                _routeRerollUsed = true;
            }

            PushToast($"특화 루트 선택: [{GetRouteTitle(route)}] — {GetRouteDescription(route)}", config.phase4PurpleColor);
            OnStatsChanged?.Invoke();
            SaveCurrentGame(showToast: false);
            return true;
        }

        /// <summary>C-3 각인 강화 (특허 포인트 1점 = 해당 각인 1레벨, 최대 Lv.10).</summary>
        public bool TryUpgradeEngraving(EngravingId id)
        {
            int idx = (int)id;
            if (idx < 0 || idx >= _engravingLevels.Length) return false;
            if (_engravingLevels[idx] >= GetEngravingMaxLevel) return false;
            if (EngravingPointsAvailable <= 0) return false;

            _engravingLevels[idx]++;
            _engravingSpentPoints++;
            ProceduralAudioManager.Instance?.PlayUpgradeChime();
            PushToast($"각인 강화: [{GetEngravingTitle(id)}] Lv.{_engravingLevels[idx]}", config.phase4GoldColor);
            OnStatsChanged?.Invoke();
            SaveCurrentGame(showToast: false);
            return true;
        }

        public void PushToast(string message, Color color)
        {
            OnToastRequested?.Invoke(message, color);
        }

        public (SkillId nextMilestoneId, string label, double current, double target) GetNextMilestoneProgress()
        {
            if (IsEndingCompleted)
            {
                return (SkillId.UnlockOrbitalRocket, "전 세계 1초 배송 프로젝트 달성 완료!", 1d, 1d);
            }

            if (RebirthCount < 6 && HighestUnlockedPhase >= GamePhase.City)
            {
                double req = GetNextRebirthRequirement();
                if (TotalEarned >= req * 0.55d)
                {
                    return (SkillId.UnlockOrbitalRocket, $"환생 {RebirthCount + 1}/6 준비 (목표 ₩{NumberFormatter.FormatCompact(req)})", TotalEarned, req);
                }
            }

            SkillId nextMilestone = HighestUnlockedPhase switch
            {
                GamePhase.Neighborhood => SkillId.UnlockPhase2City,
                GamePhase.City => SkillId.UnlockMetro,
                GamePhase.Metro => SkillId.UnlockPhase3National,
                GamePhase.National => SkillId.UnlockContinental,
                GamePhase.Continental => SkillId.UnlockPhase4Global,
                _ => SkillId.UnlockOrbitalRocket
            };

            SkillDefinition def = SkillDatabase.Get(nextMilestone);
            double cost = def != null ? def.BaseCost : 1d;
            return (nextMilestone, $"다음 목표: {def?.Title ?? "엔딩"}", Money, cost);
        }

        public void SaveCurrentGame(bool showToast = true)
        {
            var data = new GameSaveData
            {
                money = Money,
                totalEarned = TotalEarned,
                lifetimeEarned = LifetimeEarned,
                totalDeliveries = TotalDeliveries,
                maxCombo = MaxCombo,
                elapsedPlayTime = ElapsedPlayTime,
                highestPhase = (int)HighestUnlockedPhase,
                endingCompleted = IsEndingCompleted,
                fastMode = IsFastMode,
                permanentDarkMode = PermanentDarkMode,
                bgmVolume = ProceduralAudioManager.Instance != null ? ProceduralAudioManager.Instance.BgmVolume : 0.45f,
                sfxVolume = ProceduralAudioManager.Instance != null ? ProceduralAudioManager.Instance.SfxVolume : 0.75f,
                onboardingStep = OnboardingStep,
                rebirthCount = RebirthCount,
                patentPoints = PatentPoints,
                eventsCleared = EventsCleared,
                activePolicy = (int)ActivePolicy
            };

            foreach (RebirthPerkId perk in _unlockedPerks)
            {
                data.unlockedPerks.Add((int)perk);
            }
            for (int i = 0; i < _landmarkLevels.Length; i++)
            {
                data.landmarkLevels.Add(_landmarkLevels[i]);
            }

            foreach (var kv in _skillLevels)
            {
                if (kv.Value > 0)
                {
                    data.skills.Add(new SkillSaveEntry { skillId = (int)kv.Key, level = kv.Value });
                }
            }

            if (Map.WorldPhaseMapController.Instance != null)
            {
                Map.WorldPhaseMapController.Instance.ExportHubState(data.unlockedCityHubIds);
                Map.WorldPhaseMapController.Instance.ExportHubSpecializations(data.hubSpecializations);
            }

            if (Courier.RouteNetworkController.Instance != null)
            {
                Courier.RouteNetworkController.Instance.ExportRoutes(data.routes);
            }

            // v3.0 메타 상태
            data.version = 3;
            data.route = (int)_route;
            data.routeRerollUsed = _routeRerollUsed;
            data.engravingSpentPoints = _engravingSpentPoints;
            data.contractSeals = _contractSeals;
            data.completedContracts = _completedContracts;
            data.ladderCostDiscountSteps = _ladderCostDiscountSteps;
            for (int i = 0; i < _engravingLevels.Length; i++) data.engravingLevels.Add(_engravingLevels[i]);

            EnsureProgressionState();
            for (int i = 0; i < _contractLadder.Count; i++)
            {
                data.contractLadderProgress.Add((float)_contractLadder[i].Progress);
                data.contractLadderCompleted.Add(_contractLadder[i].IsComplete ? 1 : 0);
            }
            for (int i = 0; i < _phaseBoards.Length; i++)
            {
                data.phaseBoardStay.Add(_phaseBoards[i].StaySeconds);
                for (int o = 0; o < _phaseBoards[i].Objectives.Count; o++)
                {
                    data.phaseBoardProgress.Add((float)_phaseBoards[i].Objectives[o].Progress);
                }
            }

            SaveLoadManager.Save(data);
            if (showToast)
            {
                PushToast("진행 상황이 저장되었습니다.", config.mintPrimaryColor);
            }
        }

        public bool LoadSavedGame()
        {
            if (!SaveLoadManager.TryLoad(out GameSaveData data)) return false;

            // v2(4단계) → v3(6단계) 마이그레이션: 중간 삽입된 Phase 인덱스를 재매핑한다.
            SaveLoadManager.MigrateLegacyPhaseIndexes(data);

            ResetRuntimeState(keepTitleOpen: false);
            Money = data.money;
            TotalEarned = data.totalEarned;
            LifetimeEarned = data.lifetimeEarned;
            TotalDeliveries = data.totalDeliveries;
            MaxCombo = data.maxCombo;
            ElapsedPlayTime = data.elapsedPlayTime;
            HighestUnlockedPhase = (GamePhase)Mathf.Clamp(data.highestPhase, 0, 5);
            IsEndingCompleted = data.endingCompleted;
            IsFastMode = data.fastMode;
            PermanentDarkMode = data.permanentDarkMode;
            OnboardingStep = Mathf.Clamp(data.onboardingStep, 0, 3);

            RebirthCount = data.rebirthCount;
            PatentPoints = data.patentPoints;
            EventsCleared = data.eventsCleared;
            ActivePolicy = (LogisticsPolicy)Mathf.Clamp(data.activePolicy, 0, 3);

            _unlockedPerks.Clear();
            if (data.unlockedPerks != null)
            {
                for (int i = 0; i < data.unlockedPerks.Count; i++)
                {
                    _unlockedPerks.Add((RebirthPerkId)data.unlockedPerks[i]);
                }
            }

            // 구버전 세이브 소프트럽 방지: 환생 횟수에 따른 특허 7·8 지급을 재적용
            if (RebirthCount >= 5) _unlockedPerks.Add(RebirthPerkId.ContinentalCharter);
            if (RebirthCount >= 6) _unlockedPerks.Add(RebirthPerkId.TimeEcho);

            if (data.landmarkLevels != null)
            {
                for (int i = 0; i < Mathf.Min(_landmarkLevels.Length, data.landmarkLevels.Count); i++)
                {
                    _landmarkLevels[i] = data.landmarkLevels[i];
                }
            }

            if (data.skills != null)
            {
                for (int i = 0; i < data.skills.Count; i++)
                {
                    SkillId sid = (SkillId)data.skills[i].skillId;
                    _skillLevels[sid] = data.skills[i].level;
                }
            }

            // v3.0 메타 복원
            EnsureProgressionState();
            _route = (SpecializationRoute)Mathf.Clamp(data.route, 0, 3);
            _routeRerollUsed = data.routeRerollUsed;
            _engravingSpentPoints = Mathf.Max(0, data.engravingSpentPoints);
            _contractSeals = Mathf.Max(0, data.contractSeals);
            _completedContracts = Mathf.Max(0, data.completedContracts);
            _ladderCostDiscountSteps = Mathf.Max(0, data.ladderCostDiscountSteps);

            if (data.engravingLevels != null)
            {
                for (int i = 0; i < Mathf.Min(_engravingLevels.Length, data.engravingLevels.Count); i++)
                {
                    _engravingLevels[i] = Mathf.Clamp(data.engravingLevels[i], 0, GetEngravingMaxLevel);
                }
            }

            if (data.contractLadderProgress != null)
            {
                for (int i = 0; i < _contractLadder.Count && i < data.contractLadderProgress.Count; i++)
                {
                    bool done = data.contractLadderCompleted != null
                        && i < data.contractLadderCompleted.Count && data.contractLadderCompleted[i] != 0;
                    _contractLadder[i].Restore(data.contractLadderProgress[i], done);
                }
            }

            if (data.phaseBoardStay != null && data.phaseBoardProgress != null)
            {
                int cursor = 0;
                for (int p = 0; p < _phaseBoards.Length; p++)
                {
                    if (p < data.phaseBoardStay.Count)
                    {
                        _phaseBoards[p].RestoreStay(data.phaseBoardStay[p]);
                    }
                    for (int o = 0; o < _phaseBoards[p].Objectives.Count; o++)
                    {
                        if (cursor < data.phaseBoardProgress.Count)
                        {
                            _phaseBoards[p].Objectives[o].Restore(data.phaseBoardProgress[cursor]);
                        }
                        cursor++;
                    }
                }
            }

            if (ProceduralAudioManager.Instance != null)
            {
                ProceduralAudioManager.Instance.SetVolumes(data.bgmVolume, data.sfxVolume);
            }

            if (Map.WorldPhaseMapController.Instance != null)
            {
                Map.WorldPhaseMapController.Instance.ApplySavedState(HighestUnlockedPhase, data.unlockedCityHubIds);
                Map.WorldPhaseMapController.Instance.ApplySavedSpecializations(data.hubSpecializations);
            }

            if (Courier.RouteNetworkController.Instance != null)
            {
                Courier.RouteNetworkController.Instance.ApplySavedRoutes(data.routes, HighestUnlockedPhase);
            }

            if (Courier.CourierManager.Instance != null)
            {
                Courier.CourierManager.Instance.SyncCouriersFromGameManager();
            }

            ViewingPhase = HighestUnlockedPhase;
            OnPhaseUnlocked?.Invoke(HighestUnlockedPhase);
            OnViewingPhaseChanged?.Invoke(ViewingPhase);
            OnMoneyChanged?.Invoke(Money);
            OnStatsChanged?.Invoke();
            return true;
        }
    }
}
