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
        private readonly int[] _landmarkLevels = new int[4];
        private readonly Queue<DeliverySample> _dpsWindow = new Queue<DeliverySample>();
        private const float DpsWindowSeconds = 5f;

        private double _dpsWindowSum;
        private double _passiveHiddenPhaseDps;
        private float _statsRefreshTimer;
        private float _autoSaveTimer;
        private float _airdropTimer = 8f;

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
        public int CarryCapacity => config.baseCarryCapacity + GetSkillLevel(SkillId.CarryCapacity);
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
        public int GetLandmarkLevel(GamePhase phase) => _landmarkLevels[Mathf.Clamp((int)phase, 0, 3)];

        // 6회 환생 2~3시간 곡선: 회차별 목표 누적 수익 (이후 회차는 x4씩 증가)
        private static readonly double[] RebirthRequirements =
        {
            1_800_000d, 16_000_000d, 126_000_000d, 1_260_000_000d, 25_000_000_000d, 200_000_000_000d
        };

        public double GetNextRebirthRequirement()
        {
            if (RebirthCount < RebirthRequirements.Length) return RebirthRequirements[RebirthCount];
            double last = RebirthRequirements[RebirthRequirements.Length - 1];
            return Math.Round(last * Math.Pow(4d, RebirthCount - RebirthRequirements.Length + 1));
        }

        /// <summary>해당 회차 환생이 요구하는 최소 진행 단계 (즉시 환생 반복 방지).</summary>
        public GamePhase GetRebirthRequiredPhase()
        {
            return RebirthCount switch
            {
                0 => GamePhase.City,
                1 => GamePhase.City,
                2 => GamePhase.National,
                3 => GamePhase.National,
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
            for (int i = 0; i < 6; i++)
            {
                var perk = (RebirthPerkId)i;
                if (!_unlockedPerks.Contains(perk)) return perk;
            }
            return null;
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
                return speed;
            }
        }

        public float AuraRadiusBase => config.baseAuraRadius + GetSkillLevel(SkillId.AuraRadiusUpgrade) * config.auraRadiusPerLevel + (HasRebirthPerk(RebirthPerkId.MagnetStarter) ? 2.2f : 0f);
        public float AuraSpeedMultiplier => config.baseAuraSpeedMultiplier + GetSkillLevel(SkillId.AuraBoostPower) * config.auraSpeedMultPerLevel;
        public float AuraRevenueMultiplier => config.baseAuraRevenueMultiplier + GetSkillLevel(SkillId.AuraBoostPower) * config.auraRevenueMultPerLevel;
        public int SweepParcelsPerPop => 1 + GetSkillLevel(SkillId.SweepShockwave) * 2 + MagneticBlackholeLevel * 2;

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
                if (HasViralReviewBoom && ComboCount >= 25) m *= 1.40d;
                return m;
            }
        }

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
                if (GetSkillLevel(SkillId.UnlockTrain) > 0) return VehicleTier.Train;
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

        public bool ExecuteRebirth()
        {
            if (!CanRebirth()) return false;

            RebirthCount++;
            PatentPoints++;
            RebirthPerkId? nextPerk = GetNextUnlockablePerk();
            if (nextPerk.HasValue)
            {
                _unlockedPerks.Add(nextPerk.Value);
            }

            ResetRuntimeState(keepTitleOpen: false, preserveRebirth: true);

            if (Map.WorldPhaseMapController.Instance != null)
            {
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
            string name = policy switch
            {
                LogisticsPolicy.DawnRocket => "새벽 로켓 집중 (피버/야간 x1.8)",
                LogisticsPolicy.DroneAllIn => "드론 & 커서 올인 (에어드랍/오라 x2.0)",
                LogisticsPolicy.HyperCombo => "하이퍼 콤보 광풍 (콤보 보너스 x2.2)",
                _ => "기본 물류 운영"
            };
            PushToast($"물류 정책 변경: {name}", config.mintPrimaryColor);
            OnStatsChanged?.Invoke();
        }

        public double GetLandmarkUpgradeCost(GamePhase phase)
        {
            int lvl = GetLandmarkLevel(phase);
            double baseCost = phase switch
            {
                GamePhase.Neighborhood => 2200d,
                GamePhase.City => 180000d,
                GamePhase.National => 24000000d,
                _ => 2500000000d
            };
            return Math.Round(baseCost * Math.Pow(2.8d, lvl));
        }

        public bool TryUpgradeLandmark(GamePhase phase)
        {
            int idx = Mathf.Clamp((int)phase, 0, 3);
            if (_landmarkLevels[idx] >= 5) return false;
            double cost = GetLandmarkUpgradeCost(phase);
            if (!TrySpendMoney(cost)) return false;
            _landmarkLevels[idx]++;
            ProceduralAudioManager.Instance?.PlayUpgradeChime();
            PushToast($"[{phase}] 랜드마크 Lv.{_landmarkLevels[idx]} 완공! (지역 수익 +30%)", config.phase4GoldColor);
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
                _ => 0
            };
        }

        public float GetVehicleSpeedMultiplier(VehicleTier tier)
        {
            int lvl = GetVehicleUpgradeLevel(tier);
            float mult = lvl <= 1 ? 1f : 1f + (lvl - 1) * 0.35f;
            if (HasRebirthPerk(RebirthPerkId.TimeWarp)) mult *= 1.35f;
            if (ActivePolicy == LogisticsPolicy.DroneAllIn && tier <= VehicleTier.Train) mult *= 0.85f;
            return mult;
        }

        public double GetVehicleRevenueMultiplier(VehicleTier tier)
        {
            int lvl = GetVehicleUpgradeLevel(tier);
            if (lvl <= 1) return 1d;
            return Math.Pow(1.35d, lvl - 1);
        }

        public int GetVehicleBonusCapacity(VehicleTier tier)
        {
            int lvl = GetVehicleUpgradeLevel(tier);
            return lvl <= 1 ? 0 : (lvl - 1) * 2;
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
        }

        public double GetPhaseBaseReward(GamePhase phase)
        {
            double landmarkBonus = 1d + GetLandmarkLevel(phase) * 0.30d;
            double raw = phase switch
            {
                GamePhase.Neighborhood => config.baseDeliveryReward
                    * (HasAiDispatch ? 2.0d : 1d)
                    * GetVehicleRevenueMultiplier(IsBicycleUnlocked ? VehicleTier.Bicycle : VehicleTier.Walk),
                GamePhase.City => config.phase2BaseReward,
                GamePhase.National => config.phase3BaseReward * (1d + AutoConveyorLevel * 0.35d),
                GamePhase.Global => config.phase4BaseReward,
                _ => config.baseDeliveryReward
            };

            return raw * landmarkBonus * GlobalPriceMultiplier;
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
            _dpsWindow.Enqueue(new DeliverySample { Timestamp = Time.time, Reward = reward });
            _dpsWindowSum += reward;
            CurrentDps = (_dpsWindowSum / DpsWindowSeconds) + _passiveHiddenPhaseDps;

            if (!isGolden && FeverAndRushManager.Instance != null)
            {
                float charge = ((wasBoosted ? 3.2f : 1.8f) + Mathf.Min(safeCount, 6) * 0.3f)
                    * (HasRebirthPerk(RebirthPerkId.TimeWarp) ? 2.0f : 1.0f);
                FeverAndRushManager.Instance.AddFeverCharge(charge);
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
            return true;
        }

        public double GetSkillCost(SkillId id)
        {
            SkillDefinition def = SkillDatabase.Get(id);
            return def != null ? def.GetCost(GetSkillLevel(id)) : 0d;
        }

        public bool CanPurchaseSkill(SkillId id)
        {
            return !IsSkillMaxed(id) && ArePrerequisitesMet(id) && Money >= GetSkillCost(id);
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
            Money -= cost;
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
                GamePhase.City => SkillId.UnlockPhase3National,
                GamePhase.National => SkillId.UnlockPhase4Global,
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
            }

            if (Courier.RouteNetworkController.Instance != null)
            {
                Courier.RouteNetworkController.Instance.ExportRoutes(data.routes);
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

            ResetRuntimeState(keepTitleOpen: false);
            Money = data.money;
            TotalEarned = data.totalEarned;
            LifetimeEarned = data.lifetimeEarned;
            TotalDeliveries = data.totalDeliveries;
            MaxCombo = data.maxCombo;
            ElapsedPlayTime = data.elapsedPlayTime;
            HighestUnlockedPhase = (GamePhase)Mathf.Clamp(data.highestPhase, 0, 3);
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

            if (data.landmarkLevels != null)
            {
                for (int i = 0; i < Mathf.Min(4, data.landmarkLevels.Count); i++)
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

            if (ProceduralAudioManager.Instance != null)
            {
                ProceduralAudioManager.Instance.SetVolumes(data.bgmVolume, data.sfxVolume);
            }

            if (Map.WorldPhaseMapController.Instance != null)
            {
                Map.WorldPhaseMapController.Instance.ApplySavedState(HighestUnlockedPhase, data.unlockedCityHubIds);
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
