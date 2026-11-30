using System;
using System.Collections.Generic;
using OneSecondDelivery.Feedback;
using OneSecondDelivery.Interaction;
using OneSecondDelivery.Visuals;
using UnityEngine;

namespace OneSecondDelivery.Core
{
    /// <summary>
    /// 전체 게임 상태, 4 Phase 진행, 33개 스킬 배율, 온보딩 3단계 미션, 경제/DPS, 엔딩/세이브 연동을 총괄한다.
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
        private readonly Queue<DeliverySample> _dpsWindow = new Queue<DeliverySample>();
        private const float DpsWindowSeconds = 5f;

        private double _dpsWindowSum;
        private double _passiveHiddenPhaseDps;
        private float _statsRefreshTimer;
        private float _autoSaveTimer;

        public GameConfig Config => config;
        public double Money { get; private set; }
        public double TotalEarned { get; private set; }
        public long TotalDeliveries { get; private set; }
        public double CurrentDps { get; private set; }
        public int ComboCount { get; private set; }
        public int MaxCombo { get; private set; }
        public float ComboTimer { get; private set; }
        public float ElapsedPlayTime { get; private set; }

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
        public int CourierCount => 1 + GetSkillLevel(SkillId.HireNeighborhoodCourier);
        public int BicycleLevel => GetSkillLevel(SkillId.UnlockBicycle);
        public bool IsBicycleUnlocked => BicycleLevel > 0;
        public int CarryCapacity => config.baseCarryCapacity + GetSkillLevel(SkillId.CarryCapacity);
        public bool IsShortcutUnlocked => GetSkillLevel(SkillId.ShortcutUnlock) > 0;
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

        public float CurrentNeighborhoodMoveSpeed
        {
            get
            {
                float speed = IsBicycleUnlocked
                    ? config.bicycleSpeed * GetVehicleSpeedMultiplier(VehicleTier.Bicycle)
                    : config.walkSpeed;
                return speed * (HasAiDispatch ? 1.25f : 1f);
            }
        }

        public float AuraRadiusBase => config.baseAuraRadius + GetSkillLevel(SkillId.AuraRadiusUpgrade) * config.auraRadiusPerLevel;
        public float AuraSpeedMultiplier => config.baseAuraSpeedMultiplier + GetSkillLevel(SkillId.AuraBoostPower) * config.auraSpeedMultPerLevel;
        public float AuraRevenueMultiplier => config.baseAuraRevenueMultiplier + GetSkillLevel(SkillId.AuraBoostPower) * config.auraRevenueMultPerLevel;
        public int SweepParcelsPerPop => 1 + GetSkillLevel(SkillId.SweepShockwave) * 2;

        public double OrderSpawnMultiplier => (1d + GetSkillLevel(SkillId.OrderSurge) * 0.45d) * (IsFastMode ? 1.35d : 1d);
        public double GlobalPriceMultiplier => Math.Pow(1.22d, GetSkillLevel(SkillId.PremiumPricing)) * (IsFastMode ? config.fastDemoMultiplier : 1d);

        public float ComboDuration => config.comboDuration + (HasComboLimitBreak ? 2.5f : 0f);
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

        public void ResetRuntimeState(bool keepTitleOpen)
        {
            Money = config.startingMoney;
            TotalEarned = 0d;
            TotalDeliveries = 0;
            CurrentDps = 0d;
            ComboCount = 0;
            MaxCombo = 0;
            ComboTimer = 0f;
            ElapsedPlayTime = 0f;
            _dpsWindow.Clear();
            _dpsWindowSum = 0d;
            _passiveHiddenPhaseDps = 0d;

            HighestUnlockedPhase = GamePhase.Neighborhood;
            ViewingPhase = GamePhase.Neighborhood;
            IsEndingCompleted = false;
            IsEndingPlaying = false;
            IsSkillTreeOpen = false;
            IsTitleOpen = keepTitleOpen;
            OnboardingStep = 0;

            _skillLevels.Clear();
            foreach (SkillId id in Enum.GetValues(typeof(SkillId)))
            {
                _skillLevels[id] = 0;
            }

            Time.timeScale = 1f;
            OnMoneyChanged?.Invoke(Money);
            OnViewingPhaseChanged?.Invoke(ViewingPhase);
            OnStatsChanged?.Invoke();
            OnGameReset?.Invoke();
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
            if (lvl <= 1) return 1f;
            return 1f + (lvl - 1) * 0.35f;
        }

        public double GetVehicleRevenueMultiplier(VehicleTier tier)
        {
            int lvl = GetVehicleUpgradeLevel(tier);
            if (lvl <= 1) return 1d;
            return Math.Pow(1.38d, lvl - 1);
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
            double raw = phase switch
            {
                GamePhase.Neighborhood => config.baseDeliveryReward
                    * (HasAiDispatch ? 2.5d : 1d)
                    * GetVehicleRevenueMultiplier(IsBicycleUnlocked ? VehicleTier.Bicycle : VehicleTier.Walk),
                GamePhase.City => config.phase2BaseReward,
                GamePhase.National => config.phase3BaseReward * (1d + AutoConveyorLevel * 0.40d),
                GamePhase.Global => config.phase4BaseReward,
                _ => config.baseDeliveryReward
            };

            return raw * GlobalPriceMultiplier;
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
            ComboCount = ComboTimer > 0f ? ComboCount + 1 : 1;
            if (ComboCount > MaxCombo) MaxCombo = ComboCount;
            ComboTimer = ComboDuration;

            float comboMultiplier = 1f + Mathf.Min(ComboCount - 1, ComboMaxCap) * 0.03f;
            float boostMultiplier = wasBoosted ? AuraRevenueMultiplier : 1f;
            float bundleBonus = safeCount > 1 ? 1f + Mathf.Log(safeCount, 2f) * 0.18f : 1f;

            float feverMult = 1f;
            float rushMult = 1f;
            if (FeverAndRushManager.Instance != null)
            {
                if (FeverAndRushManager.Instance.IsFeverActive)
                {
                    feverMult = config.feverRevenueMultiplier + FeverOverdriveLevel * 0.5f;
                }
                if (FeverAndRushManager.Instance.IsRushActive)
                {
                    rushMult = config.rushRevenueMultiplier;
                }
            }

            double goldenMult = isGolden ? config.goldenRewardMultiplier * (1d + GoldenVipLevel * 0.6d) : 1d;
            double reward = Math.Max(1d, Math.Round(baseRewardPerParcel * safeCount * boostMultiplier * comboMultiplier * bundleBonus * feverMult * rushMult * goldenMult));

            Money += reward;
            TotalEarned += reward;
            TotalDeliveries += safeCount;
            _dpsWindow.Enqueue(new DeliverySample { Timestamp = Time.time, Reward = reward });
            _dpsWindowSum += reward;
            CurrentDps = (_dpsWindowSum / DpsWindowSeconds) + _passiveHiddenPhaseDps;

            if (!isGolden && FeverAndRushManager.Instance != null)
            {
                float charge = (wasBoosted ? 3.6f : 2.0f) + Mathf.Min(safeCount, 6) * 0.35f;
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
                PushToast("기본 조작 마스터! 이제 도시 진출을 향해 물류망을 키우세요!", config.mintPrimaryColor);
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
                        PushToast("자전거 해금! 배달 속도 2.8배 상승!", config.mintPrimaryColor);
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
                totalDeliveries = TotalDeliveries,
                maxCombo = MaxCombo,
                elapsedPlayTime = ElapsedPlayTime,
                highestPhase = (int)HighestUnlockedPhase,
                endingCompleted = IsEndingCompleted,
                fastMode = IsFastMode,
                permanentDarkMode = PermanentDarkMode,
                bgmVolume = ProceduralAudioManager.Instance != null ? ProceduralAudioManager.Instance.BgmVolume : 0.45f,
                sfxVolume = ProceduralAudioManager.Instance != null ? ProceduralAudioManager.Instance.SfxVolume : 0.75f,
                onboardingStep = OnboardingStep
            };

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
            TotalDeliveries = data.totalDeliveries;
            MaxCombo = data.maxCombo;
            ElapsedPlayTime = data.elapsedPlayTime;
            HighestUnlockedPhase = (GamePhase)Mathf.Clamp(data.highestPhase, 0, 3);
            IsEndingCompleted = data.endingCompleted;
            IsFastMode = data.fastMode;
            PermanentDarkMode = data.permanentDarkMode;
            OnboardingStep = Mathf.Clamp(data.onboardingStep, 0, 3);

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
