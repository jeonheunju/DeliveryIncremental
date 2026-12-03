using System.Collections.Generic;
using OneSecondDelivery.Core;
using OneSecondDelivery.Feedback;
using OneSecondDelivery.Interaction;
using OneSecondDelivery.Visuals;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem.UI;
#endif

namespace OneSecondDelivery.UI
{
    /// <summary>
    /// 리뉴얼된 상용 스타일 HUD:
    /// 드롭 섀도우+보더 글래스 카드, SDF 아이콘, 롤링 자금 카운터, 클릭 가능한 마일스톤 CTA,
    /// 3단계 초반 온보딩 미션 칩, 레벨 바 포함 퀵 업그레이드 도크, 토스트/설정 모달을 제공한다.
    /// </summary>
    public sealed class GameHudController : MonoBehaviour
    {
        private sealed class QuickSkillSlot
        {
            public Button Button;
            public UIButtonJuice Juice;
            public Image BodyBg;
            public Image BorderBg;
            public Image IconImg;
            public Image LevelBarFill;
            public Text Title;
            public Text Desc;
            public Text Cost;
            public SkillId CurrentSkillId;
            public bool HasSkill;
        }

        private sealed class ToastItem
        {
            public GameObject Root;
            public CanvasGroup Group;
            public float Remaining;
        }

        private readonly List<QuickSkillSlot> _quickSlots = new List<QuickSkillSlot>();
        private readonly List<ToastItem> _toasts = new List<ToastItem>();
        private readonly Button[] _phaseButtons = new Button[6];
        private readonly Image[] _phaseButtonBgs = new Image[6];
        private readonly Image[] _phaseButtonBorders = new Image[6];
        private readonly Text[] _phaseButtonTexts = new Text[6];
        private readonly Image[] _phaseLockIcons = new Image[6];

        // v3.0 액티브 4종 쿨다운 스트립 & Phase 계약 칩
        private readonly Text[] _activeSkillTexts = new Text[4];
        private readonly Image[] _activeSkillFills = new Image[4];
        private Text _contractChipText;
        private Image _contractChipBg;

        private GameConfig _config;
        private Canvas _hudCanvas;
        private Canvas _modalCanvas;
        private Sprite _roundedSprite;

        // 하단 레이아웃(반응형 독/스트립) & 모달 전용 캔버스
        private RectTransform _dockRect;
        private GameObject _hintPanel;
        private GameObject _stripRoot;
        private Button _metaButton;
        private Text _metaButtonSubText;
        private Button _resetBtn;
        private Text _resetBtnText;
        private float _resetArmedUntil;

        // 좌상단 & 롤링 자금
        private Image _phaseBadgeBg;
        private Image _phaseBadgeIcon;
        private Text _phaseBadgeText;
        private Text _moneyText;
        private Text _statsText;
        private GameObject _comboBadge;
        private Text _comboText;
        private double _displayedMoney;
        private float _moneyPunchTimer;

        // 온보딩 미션 칩
        private GameObject _onboardingCard;
        private Text _onboardingText;

        // 상단 중앙 마일스톤 CTA & 이벤트 배너
        private Button _milestoneButton;
        private UIButtonJuice _milestoneJuice;
        private Image _milestoneBodyBg;
        private Image _milestoneBorderBg;
        private Text _milestoneTitleText;
        private Text _milestoneRatioText;
        private Image _milestoneFill;
        private SkillId _nextMilestoneId;
        private bool _milestoneAffordable;

        private GameObject _rushBanner;
        private Text _rushBannerText;
        private GameObject _vipBanner;
        private Text _vipBannerText;

        // 우상단 피버
        private Image _feverFill;
        private Button _feverButton;
        private UIButtonJuice _feverJuice;
        private Image _feverBtnBg;
        private Text _feverBtnText;
        private Image _feverEdgeOverlay;

        // 하단 도크
        private Button _skillTreeButton;
        private UIButtonJuice _skillTreeJuice;
        private Text _skillTreeBadgeText;
        private GameObject _skillTreeBadgeObj;
        private Text _hintText;

        // 토스트 & 설정 & 환생/전략 모달
        private Transform _toastContainer;
        private GameObject _settingsModal;
        private Slider _bgmSlider;
        private Slider _sfxSlider;
        private Text _darkToggleText;
        private Text _fastToggleText;

        private GameObject _rebirthModal;
        private Text _rebirthBtnSubText;
        private Text _rebirthModalSummaryText;
        private Button _rebirthExecuteBtn;
        private Text _rebirthExecuteText;
        private Text _landmarkBtnText;

        public void Initialize(GameConfig config)
        {
            _config = config;
            EnsureEventSystem();
            _roundedSprite = ProceduralVisuals.CreateRoundedSprite(96, 64, 18);

            BuildHud();

            if (GameManager.Instance != null)
            {
                GameManager.Instance.OnStatsChanged += RefreshHud;
                GameManager.Instance.OnToastRequested += PushToast;
                GameManager.Instance.OnDeliveryCompleted += HandleDeliveryPunch;
                GameManager.Instance.OnGameReset += HandleGameReset;
                _displayedMoney = GameManager.Instance.Money;
            }

            RefreshHud();
        }

        private void OnDestroy()
        {
            if (GameManager.Instance != null)
            {
                GameManager.Instance.OnStatsChanged -= RefreshHud;
                GameManager.Instance.OnToastRequested -= PushToast;
                GameManager.Instance.OnDeliveryCompleted -= HandleDeliveryPunch;
                GameManager.Instance.OnGameReset -= HandleGameReset;
            }
        }

        private void HandleGameReset()
        {
            _displayedMoney = GameManager.Instance != null ? GameManager.Instance.Money : 0d;
            RefreshHud();
        }

        private void HandleDeliveryPunch(double reward, int combo, bool boosted, bool golden)
        {
            if (golden || boosted) _moneyPunchTimer = 0.18f;
        }

        private void Update()
        {
            if (_config == null || GameManager.Instance == null) return;

            bool showHud = !GameManager.Instance.IsTitleOpen && !GameManager.Instance.IsEndingPlaying
                           && !GameManager.Instance.IsSkillTreeOpen
                           && (ProgressionUIController.Instance == null || !ProgressionUIController.Instance.IsOpen);
            if (_hudCanvas != null && _hudCanvas.gameObject.activeSelf != showHud)
            {
                _hudCanvas.gameObject.SetActive(showHud);
            }

            if (showHud)
            {
                bool modalOpen = IsAnyModalOpen();
                // [R] / [G] 환생·전략 모달 토글 (v3.0: 라벨에 적힌 [G]까지 동작하도록)
                if (!modalOpen || (_rebirthModal != null && _rebirthModal.activeSelf))
                {
                    if (_rebirthModal != null && (InputAdapter.GetKeyDown(KeyCode.R) || InputAdapter.GetKeyDown(KeyCode.G)))
                    {
                        _rebirthModal.SetActive(!_rebirthModal.activeSelf);
                        RefreshRebirthModal();
                    }
                }
                if (_settingsModal != null && _settingsModal.activeSelf &&
                    (InputAdapter.GetKeyDown(KeyCode.Escape) || InputAdapter.GetKeyDown(KeyCode.R)))
                {
                    _settingsModal.SetActive(false);
                }
                UpdateRollingMoneyText();
                UpdateDynamicBanners();
                UpdateProgressionStrip();
                UpdateToasts();
            }
        }

        private void UpdateRollingMoneyText()
        {
            double target = GameManager.Instance.Money;
            if (System.Math.Abs(_displayedMoney - target) > 0.4d)
            {
                double diff = target - _displayedMoney;
                _displayedMoney += diff * Mathf.Clamp01(Time.unscaledDeltaTime * 14f);
                if (System.Math.Abs(target - _displayedMoney) < 0.8d) _displayedMoney = target;
            }
            else
            {
                _displayedMoney = target;
            }

            if (_moneyText != null)
            {
                _moneyText.text = NumberFormatter.FormatMoney(_displayedMoney);
                if (_moneyPunchTimer > 0f)
                {
                    _moneyPunchTimer -= Time.unscaledDeltaTime;
                    float s = 1f + Mathf.Sin(Mathf.Clamp01(_moneyPunchTimer / 0.18f) * Mathf.PI) * 0.08f;
                    _moneyText.transform.localScale = new Vector3(s, s, 1f);
                }
                else
                {
                    _moneyText.transform.localScale = Vector3.one;
                }
            }
        }

        private void UpdateDynamicBanners()
        {
            FeverAndRushManager fm = FeverAndRushManager.Instance;
            if (fm != null)
            {
                bool rush = fm.IsRushActive;
                if (_rushBanner != null && _rushBanner.activeSelf != rush) _rushBanner.SetActive(rush);
                if (rush && _rushBannerText != null)
                {
                    _rushBannerText.text = $"{fm.CurrentRushName}  주문 {_config.rushSpawnMultiplier:0.#}x · " +
                                           $"수익 {_config.rushRevenueMultiplier:0.##}x  ({fm.RushTimeRemaining:F0}s)";
                }

                if (_feverFill != null)
                {
                    float ratio = fm.IsFeverActive
                        ? Mathf.Clamp01(fm.FeverTimeRemaining / Mathf.Max(1f, fm.FeverMaxDuration))
                        : Mathf.Clamp01(fm.FeverCharge / 100f);
                    _feverFill.fillAmount = ratio;
                    _feverFill.color = fm.IsFeverActive ? _config.phase4GoldColor : _config.boostedRouteLineColor;
                }

                bool ready = !fm.IsFeverActive && fm.FeverCharge >= 99.9f;
                if (_feverButton != null) _feverButton.interactable = ready;
                if (_feverBtnBg != null && _feverBtnText != null)
                {
                    if (fm.IsFeverActive)
                    {
                        float pulse = 0.7f + 0.3f * Mathf.Sin(Time.unscaledTime * 12f);
                        _feverBtnBg.color = Color.Lerp(_config.phase4PurpleColor, _config.boostedRouteLineColor, pulse);
                        _feverBtnText.text = $"NEON FEVER! ({fm.FeverTimeRemaining:F1}s)";
                    }
                    else if (ready)
                    {
                        float pulse = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 8f);
                        _feverBtnBg.color = Color.Lerp(_config.mintPrimaryColor, _config.boostedRouteLineColor, pulse);
                        _feverBtnText.text = "[SPACE] 피버 발동!";
                    }
                    else
                    {
                        _feverBtnBg.color = new Color(0.20f, 0.24f, 0.32f, 0.96f);
                        _feverBtnText.text = $"NEON FEVER {fm.FeverCharge:F0}%";
                    }
                }

                if (_feverEdgeOverlay != null)
                {
                    float alpha = fm.IsFeverActive ? (0.28f + Mathf.Sin(Time.unscaledTime * 8f) * 0.08f) : 0f;
                    Color ec = _config.boostedRouteLineColor;
                    ec.a = alpha;
                    _feverEdgeOverlay.color = ec;
                }
            }

            if (_milestoneAffordable && _milestoneJuice != null && _milestoneBorderBg != null)
            {
                float pulse = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 7f);
                _milestoneJuice.ExternalScaleMult = 1f + pulse * 0.025f;
                _milestoneBorderBg.color = Color.Lerp(_config.phase4GoldColor, Color.white, pulse);
            }
            else if (_milestoneJuice != null)
            {
                _milestoneJuice.ExternalScaleMult = 1f;
            }

            if (_skillTreeBadgeObj != null && _skillTreeBadgeObj.activeSelf && _skillTreeJuice != null)
            {
                _skillTreeJuice.ExternalScaleMult = 1f + Mathf.Sin(Time.unscaledTime * 5f) * 0.018f;
            }
            else if (_skillTreeJuice != null)
            {
                _skillTreeJuice.ExternalScaleMult = 1f;
            }

            GoldenOrderManager gmVip = GoldenOrderManager.Instance;
            if (gmVip != null && _vipBanner != null)
            {
                bool activeVip = gmVip.HasActiveOrder;
                if (_vipBanner.activeSelf != activeVip) _vipBanner.SetActive(activeVip);
                if (activeVip && _vipBannerText != null)
                {
                    _vipBannerText.text = $"황금 VIP 특급 주문 ({gmVip.RemainingSeconds:F1}s) — 드래그 투척 또는 클릭!";
                }
            }
        }

        private void RefreshHud()
        {
            GameManager gm = GameManager.Instance;
            if (gm == null || _config == null) return;

            RefreshRebirthModal();

            GamePhase viewing = gm.ViewingPhase;
            Color accent = _config.GetPhaseAccentColor(viewing);

            if (_phaseBadgeBg != null) _phaseBadgeBg.color = accent;
            if (_phaseBadgeIcon != null)
            {
                _phaseBadgeIcon.sprite = ProceduralIconFactory.GetIcon(viewing switch
                {
                    GamePhase.Neighborhood => SkillIconKind.Walk,
                    GamePhase.City => SkillIconKind.Hub,
                    GamePhase.Metro => SkillIconKind.Metro,
                    GamePhase.National => SkillIconKind.Train,
                    GamePhase.Continental => SkillIconKind.Globe,
                    _ => SkillIconKind.Globe
                });
            }
            if (_phaseBadgeText != null)
            {
                string phaseLabel = viewing switch
                {
                    GamePhase.Neighborhood => "PHASE 1 · 동네",
                    GamePhase.City => "PHASE 2 · 도시",
                    GamePhase.Metro => "PHASE 2.5 · 수도권",
                    GamePhase.National => "PHASE 3 · 전국",
                    GamePhase.Continental => "PHASE 3.5 · 대륙",
                    _ => "PHASE 4 · 전세계"
                };
                int landmarkLv = gm.GetLandmarkLevel(viewing);
                _phaseBadgeText.text = landmarkLv > 0
                    ? $"{phaseLabel} · 랜드마크 Lv.{landmarkLv} (+{landmarkLv * gm.GetLandmarkBonusPerLevel() * 100d:0}%)"
                    : phaseLabel;
            }

            if (_statsText != null)
            {
                string fastTag = gm.IsFastMode ? "  <color=#FFB800>[3x 체험]</color>" : "";
                _statsText.text = $"수익 {NumberFormatter.FormatDps(gm.CurrentDps)}  |  배달 {gm.TotalDeliveries:N0}건  |  {GetVehicleTierKorean(gm.HighestUnlockedVehicleTier)}{fastTag}";
            }

            if (_comboBadge != null)
            {
                bool showCombo = gm.ComboCount >= 2;
                if (_comboBadge.activeSelf != showCombo) _comboBadge.SetActive(showCombo);
                if (showCombo && _comboText != null) _comboText.text = $"x{gm.ComboCount} COMBO";
            }

            // 온보딩 미션 카드
            if (_onboardingCard != null)
            {
                bool showMission = gm.OnboardingStep < 3 && viewing == GamePhase.Neighborhood;
                if (_onboardingCard.activeSelf != showMission) _onboardingCard.SetActive(showMission);
                if (showMission && _onboardingText != null)
                {
                    _onboardingText.text = gm.OnboardingStep switch
                    {
                        0 => "미션 1/3: 마우스 커서를 배달원 위로 올려 가속하기 (+₩15)",
                        1 => "미션 2/3: 가게 앞 상자 더미를 훑어 강제 상차하기 (+₩25)",
                        _ => "미션 3/3: 하단 추천 업그레이드 또는 [TAB] 스킬 구매하기"
                    };
                }
            }

            // 마일스톤 진행률 & 원클릭 CTA
            var ms = gm.GetNextMilestoneProgress();
            _nextMilestoneId = ms.nextMilestoneId;
            _milestoneAffordable = !gm.IsEndingCompleted && gm.CanPurchaseSkill(_nextMilestoneId);

            if (_milestoneButton != null) _milestoneButton.interactable = _milestoneAffordable;
            if (_milestoneBodyBg != null && _milestoneBorderBg != null)
            {
                _milestoneBodyBg.color = _milestoneAffordable
                    ? Color.Lerp(_config.uiGlassCard, accent, 0.45f)
                    : _config.uiGlassDark;
                if (!_milestoneAffordable) _milestoneBorderBg.color = _config.uiBorderLight;
            }

            SkillDefinition milestoneDef = SkillDatabase.Get(_nextMilestoneId);
            string missingPrereqLabel = BuildMilestoneLockReason(gm, milestoneDef, out int missingCount, out int prereqCount);

            if (_milestoneTitleText != null)
            {
                if (_milestoneAffordable)
                {
                    _milestoneTitleText.text = $"[클릭해 즉시 해금!] {milestoneDef?.Title}";
                }
                else if (missingCount > 0)
                {
                    _milestoneTitleText.text = $"다음 목표: {milestoneDef?.Title} — 선행 필요: {missingPrereqLabel}";
                }
                else
                {
                    _milestoneTitleText.text = ms.label;
                }
            }
            if (_milestoneRatioText != null)
            {
                if (gm.IsEndingCompleted)
                {
                    _milestoneRatioText.text = "COMPLETE";
                }
                else if (missingCount > 0)
                {
                    _milestoneRatioText.text = $"선행 {prereqCount - missingCount}/{prereqCount}";
                }
                else
                {
                    _milestoneRatioText.text = $"{NumberFormatter.FormatMoney(ms.current)} / {NumberFormatter.FormatMoney(ms.target)}";
                }
            }
            if (_milestoneFill != null)
            {
                if (missingCount > 0 && prereqCount > 0)
                {
                    _milestoneFill.fillAmount = (float)(prereqCount - missingCount) / prereqCount;
                }
                else
                {
                    _milestoneFill.fillAmount = ms.target > 0d ? Mathf.Clamp01((float)(ms.current / ms.target)) : 1f;
                }
                _milestoneFill.color = _milestoneAffordable ? _config.phase4GoldColor
                    : (missingCount > 0 ? _config.warningRedColor : accent);
            }

            // Phase 전환 탭
            for (int i = 0; i < 6; i++)
            {
                bool unlocked = i <= (int)gm.HighestUnlockedPhase;
                bool active = i == (int)viewing;
                _phaseButtons[i].interactable = unlocked;
                if (_phaseLockIcons[i] != null) _phaseLockIcons[i].gameObject.SetActive(!unlocked);

                Color pColor = _config.GetPhaseAccentColor((GamePhase)i);
                if (active)
                {
                    _phaseButtonBgs[i].color = pColor;
                    _phaseButtonBorders[i].color = Color.white;
                    _phaseButtonTexts[i].color = Color.white;
                }
                else if (unlocked)
                {
                    _phaseButtonBgs[i].color = _config.uiGlassCard;
                    _phaseButtonBorders[i].color = new Color(pColor.r, pColor.g, pColor.b, 0.55f);
                    _phaseButtonTexts[i].color = Color.white;
                }
                else
                {
                    _phaseButtonBgs[i].color = new Color(0.10f, 0.12f, 0.16f, 0.72f);
                    _phaseButtonBorders[i].color = new Color(1f, 1f, 1f, 0.08f);
                    _phaseButtonTexts[i].color = new Color(0.45f, 0.49f, 0.56f, 1f);
                }
            }

            // 스킬 트리 버튼 배지
            int affordableCount = gm.CountAffordableSkills();
            if (_skillTreeBadgeObj != null && _skillTreeBadgeText != null)
            {
                bool hasAffordable = affordableCount > 0;
                if (_skillTreeBadgeObj.activeSelf != hasAffordable) _skillTreeBadgeObj.SetActive(hasAffordable);
                if (hasAffordable) _skillTreeBadgeText.text = affordableCount.ToString();
            }

            RefreshQuickSkillSlots(gm);

            if (_hintText != null)
            {
                string panHint = gm.MagneticBlackholeLevel > 0 ? "중클릭/휠: 시점" : "우클릭: 시점";
                string blackholeHint = gm.MagneticBlackholeLevel > 0 ? " | 우클릭 홀드: 블랙홀 흡입" : string.Empty;
                _hintText.text = viewing switch
                {
                    GamePhase.Neighborhood => $"WASD/방향키: 직접 배달 이동 · [Shift] 터보 대시 · 황금 코인 획득 · [Space] 피버 · [TAB] 스킬 · {panHint}{blackholeHint}",
                    GamePhase.City => $"허브 클릭: 건설 · 허브→허브 드래그: 노선 · [1~6] 시점 · [SPACE] 피버 · [G] 환생",
                    GamePhase.Metro => $"수도권 허브를 전철·도로로 이어 물량 확보 · 허브 클릭: 거점 특화 · {panHint}",
                    GamePhase.National => $"도시↔도시 드래그: 철도·고속도로 · {panHint} · [TAB] 스킬 · [M] 메타{blackholeHint}",
                    GamePhase.Continental => $"국제 열차·근해 항로 연결 · 허브 클릭: 거점 특화([M]) · {panHint}{blackholeHint}",
                    _ => $"마우스로 바다·하늘을 그어 제트기류 생성 · {panHint}{blackholeHint} · 궤도 로켓 = 1초 배송 엔딩"
                };
            }

            if (_metaButtonSubText != null)
            {
                _metaButtonSubText.text = gm.HasChosenRoute
                    ? $"{GameManager.GetRouteTitle(gm.ActiveRoute)} · 각인 {gm.EngravingPointsAvailable}pt"
                    : $"루트 미선택 · 각인 {gm.EngravingPointsAvailable}pt";
            }

            if (_darkToggleText != null) _darkToggleText.text = gm.PermanentDarkMode ? "상시 다크모드: ON" : "상시 다크모드: OFF (피버 시 자동)";
            if (_fastToggleText != null) _fastToggleText.text = gm.IsFastMode ? "빠른 체험 모드 (3배속): ON" : "빠른 체험 모드 (3배속): OFF";
        }

        /// <summary>마일스톤 CTA가 '왜 아직 안 열리는지'를 알려주기 위한 잠금 사유 문자열.</summary>
        private static string BuildMilestoneLockReason(GameManager gm, SkillDefinition def, out int missingCount, out int prereqCount)
        {
            missingCount = 0;
            prereqCount = 0;
            if (def == null) return string.Empty;

            var missing = new List<string>();
            for (int i = 0; i < def.Prerequisites.Length; i++)
            {
                prereqCount++;
                if (gm.GetSkillLevel(def.Prerequisites[i]) > 0) continue;
                missingCount++;
                SkillDefinition prereq = SkillDatabase.Get(def.Prerequisites[i]);
                missing.Add(prereq != null ? prereq.Title : def.Prerequisites[i].ToString());
            }

            if (def.Id == SkillId.UnlockOrbitalRocket && gm.RebirthCount < 6)
            {
                missingCount++;
                prereqCount++;
                missing.Insert(0, $"환생 {gm.RebirthCount}/6회");
            }

            if (missing.Count == 0) return string.Empty;
            if (missing.Count <= 2) return string.Join(", ", missing);
            return $"{missing[0]} 등 {missing.Count}개 스킬";
        }

        private void RefreshQuickSkillSlots(GameManager gm)
        {
            List<SkillDefinition> picks = PickTopRecommendedSkills(gm, _quickSlots.Count);
            for (int i = 0; i < _quickSlots.Count; i++)
            {
                QuickSkillSlot slot = _quickSlots[i];
                if (i < picks.Count)
                {
                    SkillDefinition def = picks[i];
                    slot.HasSkill = true;
                    slot.CurrentSkillId = def.Id;
                    int lvl = gm.GetSkillLevel(def.Id);
                    double cost = gm.GetSkillCost(def.Id);
                    bool canBuy = gm.CanPurchaseSkill(def.Id);
                    Color phaseColor = _config.GetPhaseAccentColor(def.RequiredPhase);

                    slot.IconImg.sprite = ProceduralIconFactory.GetIcon(def.Icon);
                    slot.IconImg.gameObject.SetActive(true);
                    slot.Title.text = def.MaxLevel > 1 ? $"{def.Title} ({lvl}/{def.MaxLevel})" : def.Title;
                    slot.Cost.text = NumberFormatter.FormatMoney(cost);

                    // 왜 아직 못 사는지 카드 안에서 바로 보여준다(D3: 무반응 방지)
                    bool phaseOk = (int)gm.HighestUnlockedPhase >= (int)def.RequiredPhase;
                    string lockReason = null;
                    if (!phaseOk) lockReason = $"{GameManager.GetPhaseLabel(def.RequiredPhase)} 필요";
                    else if (!gm.ArePrerequisitesMet(def.Id)) lockReason = "선행 스킬 필요";
                    else if (!gm.IsGateContractSatisfied(def.Id)) lockReason = "Phase 계약 진행 필요";
                    else if (gm.Money < cost) lockReason = $"잔액 {NumberFormatter.FormatMoney(cost - gm.Money)} 부족";
                    slot.Desc.text = lockReason ?? def.Tag;
                    slot.LevelBarFill.fillAmount = (float)lvl / def.MaxLevel;
                    slot.Button.interactable = canBuy;

                    if (canBuy)
                    {
                        slot.BodyBg.color = Color.Lerp(_config.uiGlassCard, phaseColor, 0.55f);
                        slot.BorderBg.color = phaseColor;
                        slot.IconImg.color = Color.white;
                        slot.Title.color = Color.white;
                        slot.Cost.color = _config.phase4GoldColor;
                    }
                    else
                    {
                        slot.BodyBg.color = _config.uiGlassCard;
                        slot.BorderBg.color = _config.uiBorderLight;
                        slot.IconImg.color = phaseColor;
                        slot.Title.color = new Color(0.88f, 0.92f, 0.96f, 1f);
                        slot.Cost.color = _config.uiTextSecondary;
                    }
                }
                else
                {
                    slot.HasSkill = false;
                    slot.Button.interactable = false;
                    slot.IconImg.gameObject.SetActive(false);
                    slot.BodyBg.color = new Color(0.11f, 0.13f, 0.18f, 0.85f);
                    slot.BorderBg.color = new Color(1f, 1f, 1f, 0.08f);
                    slot.LevelBarFill.fillAmount = 1f;
                    slot.Title.text = "현재 추천 스킬 완료";
                    slot.Desc.text = "[TAB] 전체 트리 확인";
                    slot.Cost.text = "MAX";
                }
            }
        }

        private static List<SkillDefinition> PickTopRecommendedSkills(GameManager gm, int maxCount)
        {
            var candidates = new List<SkillDefinition>();
            IReadOnlyList<SkillDefinition> all = SkillDatabase.AllSkills;
            for (int i = 0; i < all.Count; i++)
            {
                SkillDefinition def = all[i];
                if (!gm.IsSkillMaxed(def.Id) && gm.ArePrerequisitesMet(def.Id))
                {
                    candidates.Add(def);
                }
            }

            // 슬롯 순서는 항상 고정: 코어 진화 우선 → 스킬 ID 오름차순.
            // (예전에는 잔액에 따라 정렬해 같은 자리를 눌러도 다른 스킬이 사졌다 — B4)
            candidates.Sort((a, b) =>
            {
                bool aCore = a.Branch == SkillBranch.CoreEvolution;
                bool bCore = b.Branch == SkillBranch.CoreEvolution;
                if (aCore != bCore) return bCore.CompareTo(aCore);
                return ((int)a.Id).CompareTo((int)b.Id);
            });

            if (candidates.Count > maxCount) candidates.RemoveRange(maxCount, candidates.Count - maxCount);
            return candidates;
        }

        private void PushToast(string message, Color accentColor)
        {
            if (_toastContainer == null || string.IsNullOrEmpty(message)) return;

            if (_toasts.Count >= 4)
            {
                Destroy(_toasts[0].Root);
                _toasts.RemoveAt(0);
            }

            var go = UIStyleKit.CreateElevatedCard("Toast", _toastContainer, _roundedSprite, _config.uiGlassDark, accentColor, _config.uiShadowColor, out _, out _);
            var layout = go.AddComponent<LayoutElement>();
            layout.preferredHeight = 46f;
            layout.preferredWidth = 430f;

            var icon = UIStyleKit.CreateIconImage("Icon", go.transform, SkillIconKind.Star, accentColor);
            var ir = icon.GetComponent<RectTransform>();
            ir.anchorMin = new Vector2(0f, 0.5f);
            ir.anchorMax = new Vector2(0f, 0.5f);
            ir.pivot = new Vector2(0f, 0.5f);
            ir.anchoredPosition = new Vector2(14f, 0f);
            ir.sizeDelta = new Vector2(22f, 22f);

            var txt = UIStyleKit.CreateText("Msg", go.transform, 14, FontStyle.Bold, Color.white, TextAnchor.MiddleLeft);
            var txtRect = txt.GetComponent<RectTransform>();
            txtRect.anchorMin = Vector2.zero;
            txtRect.anchorMax = Vector2.one;
            txtRect.offsetMin = new Vector2(44f, 2f);
            txtRect.offsetMax = new Vector2(-12f, -2f);
            txt.text = message;

            var cg = go.AddComponent<CanvasGroup>();
            _toasts.Add(new ToastItem { Root = go, Group = cg, Remaining = 3.8f });
        }

        private void UpdateToasts()
        {
            for (int i = _toasts.Count - 1; i >= 0; i--)
            {
                ToastItem item = _toasts[i];
                item.Remaining -= Time.unscaledDeltaTime;
                if (item.Remaining <= 0.6f) item.Group.alpha = Mathf.Clamp01(item.Remaining / 0.6f);
                if (item.Remaining <= 0f)
                {
                    Destroy(item.Root);
                    _toasts.RemoveAt(i);
                }
            }
        }

        // ─── HUD UI Construction ───

        private void BuildHud()
        {
            var canvasGo = new GameObject("GameHudCanvas");
            canvasGo.transform.SetParent(transform, false);
            _hudCanvas = canvasGo.AddComponent<Canvas>();
            _hudCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _hudCanvas.sortingOrder = 50;

            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1560f, 920f);
            scaler.matchWidthOrHeight = 0.5f;
            canvasGo.AddComponent<GraphicRaycaster>();

            BuildFeverEdgeOverlay(canvasGo.transform);
            BuildTopLeftCard(canvasGo.transform);
            BuildOnboardingChip(canvasGo.transform);
            BuildTopCenterMilestone(canvasGo.transform);
            BuildTopRightPanel(canvasGo.transform);
            BuildBottomDock(canvasGo.transform);
            BuildProgressionStrip(canvasGo.transform);
            BuildToastContainer(canvasGo.transform);
            BuildModalCanvas();
            BuildSettingsModal(_modalCanvas.transform);
            BuildRebirthAndStrategyModal(_modalCanvas.transform);
        }

        /// <summary>
        /// 모달 전용 캔버스(sortingOrder 300). HUD 캔버스(50)와 분리해야
        /// 딤 레이어 위로 상단 목표 카드·토스트가 비치는 문제(UI C4)가 사라진다.
        /// </summary>
        private void BuildModalCanvas()
        {
            var go = new GameObject("ModalCanvas");
            go.transform.SetParent(transform, false);
            _modalCanvas = go.AddComponent<Canvas>();
            _modalCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _modalCanvas.sortingOrder = 300;

            var scaler = go.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1560f, 920f);
            scaler.matchWidthOrHeight = 0.5f;
            go.AddComponent<GraphicRaycaster>();
        }

        private bool IsAnyModalOpen()
        {
            if (_settingsModal != null && _settingsModal.activeSelf) return true;
            if (_rebirthModal != null && _rebirthModal.activeSelf) return true;
            return false;
        }

        private void BuildFeverEdgeOverlay(Transform parent)
        {
            var go = new GameObject("FeverEdgeGlow");
            go.transform.SetParent(parent, false);
            _feverEdgeOverlay = go.AddComponent<Image>();
            _feverEdgeOverlay.sprite = ProceduralVisuals.CreateScreenEdgeGlowSprite(256);
            _feverEdgeOverlay.raycastTarget = false;
            _feverEdgeOverlay.color = new Color(0f, 0f, 0f, 0f);
            UIStyleKit.StretchFull(go.GetComponent<RectTransform>());
        }

        private void BuildTopLeftCard(Transform parent)
        {
            var card = UIStyleKit.CreateElevatedCard("TopLeftStatusCard", parent, _roundedSprite, _config.uiGlassDark, _config.uiBorderLight, _config.uiShadowColor, out _, out _);
            var r = card.GetComponent<RectTransform>();
            r.anchorMin = new Vector2(0f, 1f);
            r.anchorMax = new Vector2(0f, 1f);
            r.pivot = new Vector2(0f, 1f);
            r.anchoredPosition = new Vector2(22f, -18f);
            r.sizeDelta = new Vector2(470f, 120f);

            var badgeGo = new GameObject("PhaseBadge");
            badgeGo.transform.SetParent(card.transform, false);
            _phaseBadgeBg = badgeGo.AddComponent<Image>();
            _phaseBadgeBg.sprite = _roundedSprite;
            _phaseBadgeBg.type = Image.Type.Sliced;
            _phaseBadgeBg.color = _config.mintPrimaryColor;
            var br = badgeGo.GetComponent<RectTransform>();
            br.anchorMin = new Vector2(0f, 1f);
            br.anchorMax = new Vector2(0f, 1f);
            br.pivot = new Vector2(0f, 1f);
            br.anchoredPosition = new Vector2(18f, -14f);
            br.sizeDelta = new Vector2(180f, 28f);

            _phaseBadgeIcon = UIStyleKit.CreateIconImage("Icon", badgeGo.transform, SkillIconKind.Walk, Color.white);
            var bir = _phaseBadgeIcon.GetComponent<RectTransform>();
            bir.anchorMin = new Vector2(0f, 0.5f);
            bir.anchorMax = new Vector2(0f, 0.5f);
            bir.pivot = new Vector2(0f, 0.5f);
            bir.anchoredPosition = new Vector2(10f, 0f);
            bir.sizeDelta = new Vector2(18f, 18f);

            _phaseBadgeText = UIStyleKit.CreateText("BadgeTxt", badgeGo.transform, 13, FontStyle.Bold, Color.white, TextAnchor.MiddleLeft);
            var btr = _phaseBadgeText.GetComponent<RectTransform>();
            btr.anchorMin = Vector2.zero;
            btr.anchorMax = Vector2.one;
            btr.offsetMin = new Vector2(34f, 0f);
            btr.offsetMax = new Vector2(-8f, 0f);

            var coinIcon = UIStyleKit.CreateIconImage("CoinIcon", card.transform, SkillIconKind.Coin, _config.phase4GoldColor);
            var cir = coinIcon.GetComponent<RectTransform>();
            cir.anchorMin = new Vector2(0f, 0.5f);
            cir.anchorMax = new Vector2(0f, 0.5f);
            cir.pivot = new Vector2(0f, 0.5f);
            cir.anchoredPosition = new Vector2(20f, -2f);
            cir.sizeDelta = new Vector2(30f, 30f);

            _moneyText = UIStyleKit.CreateText("MoneyText", card.transform, 35, FontStyle.Bold, Color.white, TextAnchor.MiddleLeft);
            var mr = _moneyText.GetComponent<RectTransform>();
            mr.anchorMin = new Vector2(0f, 0.32f);
            mr.anchorMax = new Vector2(0.78f, 0.70f);
            mr.offsetMin = new Vector2(58f, 0f);
            mr.offsetMax = Vector2.zero;

            _statsText = UIStyleKit.CreateText("StatsText", card.transform, 14, FontStyle.Normal, _config.uiTextSecondary, TextAnchor.MiddleLeft);
            var sr = _statsText.GetComponent<RectTransform>();
            sr.anchorMin = new Vector2(0f, 0.04f);
            sr.anchorMax = new Vector2(1f, 0.33f);
            sr.offsetMin = new Vector2(20f, 4f);
            sr.offsetMax = new Vector2(-14f, 0f);

            _comboBadge = new GameObject("ComboBadge");
            _comboBadge.transform.SetParent(card.transform, false);
            var cImg = _comboBadge.AddComponent<Image>();
            cImg.sprite = _roundedSprite;
            cImg.type = Image.Type.Sliced;
            cImg.color = _config.phase4GoldColor;
            var cr = _comboBadge.GetComponent<RectTransform>();
            cr.anchorMin = new Vector2(1f, 1f);
            cr.anchorMax = new Vector2(1f, 1f);
            cr.pivot = new Vector2(1f, 1f);
            cr.anchoredPosition = new Vector2(-16f, -14f);
            cr.sizeDelta = new Vector2(142f, 36f);
            _comboText = UIStyleKit.CreateText("ComboTxt", _comboBadge.transform, 15, FontStyle.Bold, _config.charcoalColor, TextAnchor.MiddleCenter);
            UIStyleKit.StretchFull(_comboText.GetComponent<RectTransform>());
            _comboBadge.SetActive(false);
        }

        private void BuildOnboardingChip(Transform parent)
        {
            _onboardingCard = UIStyleKit.CreateElevatedCard("OnboardingCard", parent, _roundedSprite, _config.uiGlassCard, _config.mintPrimaryColor, _config.uiShadowColor, out _, out _);
            var r = _onboardingCard.GetComponent<RectTransform>();
            r.anchorMin = new Vector2(0f, 1f);
            r.anchorMax = new Vector2(0f, 1f);
            r.pivot = new Vector2(0f, 1f);
            r.anchoredPosition = new Vector2(22f, -146f);
            r.sizeDelta = new Vector2(470f, 42f);

            var icon = UIStyleKit.CreateIconImage("Star", _onboardingCard.transform, SkillIconKind.Star, _config.mintPrimaryColor);
            var ir = icon.GetComponent<RectTransform>();
            ir.anchorMin = new Vector2(0f, 0.5f);
            ir.anchorMax = new Vector2(0f, 0.5f);
            ir.pivot = new Vector2(0f, 0.5f);
            ir.anchoredPosition = new Vector2(14f, 0f);
            ir.sizeDelta = new Vector2(22f, 22f);

            _onboardingText = UIStyleKit.CreateText("MissionTxt", _onboardingCard.transform, 14, FontStyle.Bold, Color.white, TextAnchor.MiddleLeft);
            var tr = _onboardingText.GetComponent<RectTransform>();
            tr.anchorMin = Vector2.zero;
            tr.anchorMax = Vector2.one;
            tr.offsetMin = new Vector2(44f, 2f);
            // Phase 1에서는 배민 미션 카드·미니맵과 겹치지 않도록 구형 온보딩 칩을 숨긴다
            _onboardingCard.SetActive(false);
        }

        private void BuildTopCenterMilestone(Transform parent)
        {
            var container = new GameObject("TopCenterStack");
            container.transform.SetParent(parent, false);
            var cr = container.AddComponent<RectTransform>();
            cr.anchorMin = new Vector2(0.5f, 1f);
            cr.anchorMax = new Vector2(0.5f, 1f);
            cr.pivot = new Vector2(0.5f, 1f);
            cr.anchoredPosition = new Vector2(-18f, -20f);
            cr.sizeDelta = new Vector2(530f, 150f);

            // 클릭 가능한 마일스톤 CTA 카드
            var card = UIStyleKit.CreateElevatedCard("MilestoneCard", container.transform, _roundedSprite, _config.uiGlassDark, _config.uiBorderLight, _config.uiShadowColor, out _milestoneBodyBg, out _milestoneBorderBg);
            var mr = card.GetComponent<RectTransform>();
            mr.anchorMin = new Vector2(0f, 1f);
            mr.anchorMax = new Vector2(1f, 1f);
            mr.pivot = new Vector2(0.5f, 1f);
            mr.anchoredPosition = Vector2.zero;
            mr.sizeDelta = new Vector2(0f, 62f);

            _milestoneButton = card.AddComponent<Button>();
            _milestoneButton.targetGraphic = _milestoneBodyBg;
            _milestoneButton.onClick.AddListener(() =>
            {
                if (_milestoneAffordable) GameManager.Instance?.TryPurchaseSkill(_nextMilestoneId);
            });
            _milestoneJuice = card.AddComponent<UIButtonJuice>();

            _milestoneTitleText = UIStyleKit.CreateText("MsTitle", card.transform, 15, FontStyle.Bold, Color.white, TextAnchor.UpperLeft);
            var tr = _milestoneTitleText.GetComponent<RectTransform>();
            tr.anchorMin = new Vector2(0f, 0.44f);
            tr.anchorMax = new Vector2(0.64f, 0.92f);
            tr.offsetMin = new Vector2(16f, 0f);
            tr.offsetMax = Vector2.zero;

            _milestoneRatioText = UIStyleKit.CreateText("MsRatio", card.transform, 14, FontStyle.Bold, new Color(0.80f, 0.88f, 0.96f, 1f), TextAnchor.UpperRight);
            var rr = _milestoneRatioText.GetComponent<RectTransform>();
            rr.anchorMin = new Vector2(0.58f, 0.44f);
            rr.anchorMax = new Vector2(1f, 0.92f);
            rr.offsetMin = Vector2.zero;
            rr.offsetMax = new Vector2(-16f, 0f);

            var barBg = new GameObject("MsBarBg");
            barBg.transform.SetParent(card.transform, false);
            var bgi = barBg.AddComponent<Image>();
            bgi.sprite = _roundedSprite;
            bgi.type = Image.Type.Sliced;
            bgi.color = new Color(0.20f, 0.24f, 0.30f, 1f);
            bgi.raycastTarget = false;
            var bgr = barBg.GetComponent<RectTransform>();
            bgr.anchorMin = new Vector2(0f, 0.14f);
            bgr.anchorMax = new Vector2(1f, 0.36f);
            bgr.offsetMin = new Vector2(16f, 0f);
            bgr.offsetMax = new Vector2(-16f, 0f);

            var fillGo = new GameObject("Fill");
            fillGo.transform.SetParent(barBg.transform, false);
            _milestoneFill = fillGo.AddComponent<Image>();
            _milestoneFill.sprite = ProceduralVisuals.CreateRoundedSprite(64, 32, 8);
            _milestoneFill.type = Image.Type.Filled;
            _milestoneFill.fillMethod = Image.FillMethod.Horizontal;
            _milestoneFill.color = _config.mintPrimaryColor;
            _milestoneFill.raycastTarget = false;
            UIStyleKit.StretchFull(fillGo.GetComponent<RectTransform>());

            // 피크타임 러시 배너
            _rushBanner = UIStyleKit.CreateElevatedCard("RushBanner", container.transform, _roundedSprite, _config.phase2OrangeColor, Color.white, _config.uiShadowColor, out _, out _);
            var rbr = _rushBanner.GetComponent<RectTransform>();
            rbr.anchorMin = new Vector2(0.06f, 1f);
            rbr.anchorMax = new Vector2(0.94f, 1f);
            rbr.pivot = new Vector2(0.5f, 1f);
            rbr.anchoredPosition = new Vector2(0f, -68f);
            rbr.sizeDelta = new Vector2(0f, 36f);
            _rushBannerText = UIStyleKit.CreateText("RushText", _rushBanner.transform, 14, FontStyle.Bold, Color.white, TextAnchor.MiddleCenter);
            UIStyleKit.StretchFull(_rushBannerText.GetComponent<RectTransform>());
            _rushBanner.SetActive(false);

            // 황금 VIP 배너
            _vipBanner = UIStyleKit.CreateElevatedCard("VipBanner", container.transform, _roundedSprite, _config.phase4GoldColor, Color.white, _config.uiShadowColor, out _, out _);
            var vbr = _vipBanner.GetComponent<RectTransform>();
            vbr.anchorMin = new Vector2(0.04f, 1f);
            vbr.anchorMax = new Vector2(0.96f, 1f);
            vbr.pivot = new Vector2(0.5f, 1f);
            vbr.anchoredPosition = new Vector2(0f, -108f);
            vbr.sizeDelta = new Vector2(0f, 36f);
            _vipBannerText = UIStyleKit.CreateText("VipText", _vipBanner.transform, 14, FontStyle.Bold, _config.charcoalColor, TextAnchor.MiddleCenter);
            UIStyleKit.StretchFull(_vipBannerText.GetComponent<RectTransform>());
            _vipBanner.SetActive(false);
        }

        private void BuildTopRightPanel(Transform parent)
        {
            var panel = new GameObject("TopRightPanel");
            panel.transform.SetParent(parent, false);
            var pr = panel.AddComponent<RectTransform>();
            pr.anchorMin = new Vector2(1f, 1f);
            pr.anchorMax = new Vector2(1f, 1f);
            pr.pivot = new Vector2(1f, 1f);
            pr.anchoredPosition = new Vector2(-24f, -20f);
            pr.sizeDelta = new Vector2(452f, 114f);

            string[] tabNames = { "[1]동네", "[2]도시", "[3]수도권", "[4]전국", "[5]대륙", "[6]세계" };
            for (int i = 0; i < 6; i++)
            {
                int idx = i;
                var tabGo = UIStyleKit.CreateElevatedCard($"PhaseTab_{i}", panel.transform, _roundedSprite, _config.uiGlassCard, _config.uiBorderLight, _config.uiShadowColor, out Image bodyBg, out Image borderBg);
                var tr = tabGo.GetComponent<RectTransform>();
                tr.anchorMin = new Vector2(0f, 1f);
                tr.anchorMax = new Vector2(0f, 1f);
                tr.pivot = new Vector2(0f, 1f);
                tr.anchoredPosition = new Vector2(i * 63f, 0f);
                tr.sizeDelta = new Vector2(60f, 40f);

                var btn = tabGo.AddComponent<Button>();
                btn.targetGraphic = bodyBg;
                btn.onClick.AddListener(() => GameManager.Instance?.SetViewingPhase((GamePhase)idx));
                tabGo.AddComponent<UIButtonJuice>();

                var txt = UIStyleKit.CreateText("Txt", tabGo.transform, 12, FontStyle.Bold, Color.white, TextAnchor.MiddleCenter);
                UIStyleKit.StretchFull(txt.GetComponent<RectTransform>());
                txt.text = tabNames[i];

                var lockIcon = UIStyleKit.CreateIconImage("Lock", tabGo.transform, SkillIconKind.Lock, new Color(0.6f, 0.65f, 0.72f, 0.85f));
                var lir = lockIcon.GetComponent<RectTransform>();
                lir.anchorMin = new Vector2(1f, 1f);
                lir.anchorMax = new Vector2(1f, 1f);
                lir.pivot = new Vector2(1f, 1f);
                lir.anchoredPosition = new Vector2(-4f, -4f);
                lir.sizeDelta = new Vector2(12f, 12f);

                _phaseButtons[i] = btn;
                _phaseButtonBgs[i] = bodyBg;
                _phaseButtonBorders[i] = borderBg;
                _phaseButtonTexts[i] = txt;
                _phaseLockIcons[i] = lockIcon;
            }

            var gearGo = UIStyleKit.CreateElevatedCard("SettingsBtn", panel.transform, _roundedSprite, _config.uiGlassCard, _config.uiBorderLight, _config.uiShadowColor, out Image gearBg, out _);
            var gr = gearGo.GetComponent<RectTransform>();
            gr.anchorMin = new Vector2(1f, 1f);
            gr.anchorMax = new Vector2(1f, 1f);
            gr.pivot = new Vector2(1f, 1f);
            gr.anchoredPosition = Vector2.zero;
            gr.sizeDelta = new Vector2(54f, 40f);
            var gearBtn = gearGo.AddComponent<Button>();
            gearBtn.targetGraphic = gearBg;
            gearBtn.onClick.AddListener(() =>
            {
                if (_settingsModal == null) return;
                bool next = !_settingsModal.activeSelf;
                _settingsModal.SetActive(next);
                ResetSettingsConfirmState();
            });
            gearGo.AddComponent<UIButtonJuice>();
            var gearIcon = UIStyleKit.CreateIconImage("GearIcon", gearGo.transform, SkillIconKind.Gear, Color.white);
            var gir = gearIcon.GetComponent<RectTransform>();
            gir.anchorMin = new Vector2(0.5f, 0.5f);
            gir.anchorMax = new Vector2(0.5f, 0.5f);
            gir.sizeDelta = new Vector2(22f, 22f);

            // 네온 피버 카드
            var feverBox = UIStyleKit.CreateElevatedCard("FeverBarBox", panel.transform, _roundedSprite, _config.uiGlassDark, _config.uiBorderLight, _config.uiShadowColor, out _, out _);
            var fbr = feverBox.GetComponent<RectTransform>();
            fbr.anchorMin = new Vector2(0f, 0f);
            fbr.anchorMax = new Vector2(1f, 0f);
            fbr.pivot = new Vector2(0.5f, 0f);
            fbr.anchoredPosition = Vector2.zero;
            fbr.sizeDelta = new Vector2(0f, 62f);

            var fillBg = new GameObject("FillBg");
            fillBg.transform.SetParent(feverBox.transform, false);
            var fbgImg = fillBg.AddComponent<Image>();
            fbgImg.sprite = _roundedSprite;
            fbgImg.type = Image.Type.Sliced;
            fbgImg.color = new Color(0.20f, 0.24f, 0.30f, 1f);
            var bgR = fillBg.GetComponent<RectTransform>();
            bgR.anchorMin = new Vector2(0f, 0.16f);
            bgR.anchorMax = new Vector2(0.53f, 0.84f);
            bgR.offsetMin = new Vector2(12f, 0f);
            bgR.offsetMax = Vector2.zero;

            var fFillGo = new GameObject("FeverFill");
            fFillGo.transform.SetParent(fillBg.transform, false);
            _feverFill = fFillGo.AddComponent<Image>();
            _feverFill.sprite = ProceduralVisuals.CreateRoundedSprite(64, 32, 10);
            _feverFill.type = Image.Type.Filled;
            _feverFill.fillMethod = Image.FillMethod.Horizontal;
            _feverFill.color = _config.boostedRouteLineColor;
            UIStyleKit.StretchFull(fFillGo.GetComponent<RectTransform>());

            var fBtnGo = UIStyleKit.CreateElevatedCard("FeverTriggerBtn", feverBox.transform, _roundedSprite, new Color(0.20f, 0.24f, 0.32f, 0.96f), _config.uiBorderLight, new Color(0, 0, 0, 0.2f), out _feverBtnBg, out _);
            var btnR = fBtnGo.GetComponent<RectTransform>();
            btnR.anchorMin = new Vector2(0.56f, 0.15f);
            btnR.anchorMax = new Vector2(1f, 0.85f);
            btnR.offsetMin = Vector2.zero;
            btnR.offsetMax = new Vector2(-12f, 0f);
            _feverButton = fBtnGo.AddComponent<Button>();
            _feverButton.targetGraphic = _feverBtnBg;
            _feverButton.onClick.AddListener(() => FeverAndRushManager.Instance?.TryActivateFever());
            _feverJuice = fBtnGo.AddComponent<UIButtonJuice>();

            _feverBtnText = UIStyleKit.CreateText("Txt", fBtnGo.transform, 14, FontStyle.Bold, Color.white, TextAnchor.MiddleCenter);
            UIStyleKit.StretchFull(_feverBtnText.GetComponent<RectTransform>());
        }

        private void BuildBottomDock(Transform parent)
        {
            // 컴팩트한 게임형 키 조작 알약 뱃지 (웹 툴바 느낌 제거)
            var hintPanel = UIStyleKit.CreateElevatedCard("ContextHint", parent, _roundedSprite, new Color(0.11f, 0.16f, 0.28f, 0.88f), new Color(1f, 0.86f, 0.30f, 0.75f), _config.uiShadowColor, out _, out _);
            _hintPanel = hintPanel;
            var hr = hintPanel.GetComponent<RectTransform>();
            hr.anchorMin = new Vector2(0.5f, 0f);
            hr.anchorMax = new Vector2(0.5f, 0f);
            hr.pivot = new Vector2(0.5f, 0f);
            hr.anchoredPosition = new Vector2(0f, 120f);
            hr.sizeDelta = new Vector2(760f, 34f);
            _hintText = UIStyleKit.CreateText("Hint", hintPanel.transform, 14, FontStyle.Bold, new Color(1f, 0.96f, 0.82f, 1f), TextAnchor.MiddleCenter);
            _hintText.verticalOverflow = VerticalWrapMode.Truncate;
            var htr = _hintText.GetComponent<RectTransform>();
            htr.anchorMin = Vector2.zero;
            htr.anchorMax = Vector2.one;
            htr.offsetMin = new Vector2(14f, 2f);
            htr.offsetMax = new Vector2(-14f, -2f);

            // 하단 게임 액션 독 (콤팩트하게 줄여 3D 게임 시야 확보)
            var dock = UIStyleKit.CreateElevatedCard("BottomDock", parent, _roundedSprite, new Color(0.12f, 0.17f, 0.30f, 0.92f), new Color(0.38f, 0.86f, 0.98f, 0.72f), _config.uiShadowColor, out _, out _);
            _dockRect = dock.GetComponent<RectTransform>();
            _dockRect.anchorMin = new Vector2(0.12f, 0f);
            _dockRect.anchorMax = new Vector2(0.88f, 0f);
            _dockRect.pivot = new Vector2(0.5f, 0f);
            _dockRect.anchoredPosition = new Vector2(0f, 14f);
            _dockRect.sizeDelta = new Vector2(0f, 96f);

            var layout = dock.AddComponent<HorizontalLayoutGroup>();
            layout.padding = new RectOffset(12, 12, 10, 10);
            layout.spacing = 10f;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = true;
            layout.childAlignment = TextAnchor.MiddleCenter;

            for (int i = 0; i < 3; i++)
            {
                _quickSlots.Add(CreateQuickSkillSlot(dock.transform, i));
            }

            var treeBtnGo = UIStyleKit.CreateElevatedCard("OpenSkillTreeBtn", dock.transform, _roundedSprite, _config.phase4PurpleColor, new Color(1f, 1f, 1f, 0.35f), _config.uiShadowColor, out Image treeBg, out _);
            var treeLe = treeBtnGo.AddComponent<LayoutElement>();
            treeLe.flexibleWidth = 0.9f;
            treeLe.minWidth = 168f;
            _skillTreeButton = treeBtnGo.AddComponent<Button>();
            _skillTreeButton.targetGraphic = treeBg;
            _skillTreeButton.onClick.AddListener(() =>
            {
                if (GameManager.Instance != null) GameManager.Instance.SetSkillTreeOpen(!GameManager.Instance.IsSkillTreeOpen);
            });
            _skillTreeJuice = treeBtnGo.AddComponent<UIButtonJuice>();

            var treeIcon = UIStyleKit.CreateIconImage("TreeIcon", treeBtnGo.transform, SkillIconKind.SkillTree, Color.white);
            var tir = treeIcon.GetComponent<RectTransform>();
            tir.anchorMin = new Vector2(0f, 0.5f);
            tir.anchorMax = new Vector2(0f, 0.5f);
            tir.pivot = new Vector2(0f, 0.5f);
            tir.anchoredPosition = new Vector2(14f, 0f);
            tir.sizeDelta = new Vector2(30f, 30f);

            var treeTitle = UIStyleKit.CreateText("Title", treeBtnGo.transform, 16, FontStyle.Bold, Color.white, TextAnchor.MiddleLeft);
            treeTitle.verticalOverflow = VerticalWrapMode.Truncate;
            treeTitle.text = "[TAB] 스킬 트리";
            var ttr = treeTitle.GetComponent<RectTransform>();
            ttr.anchorMin = new Vector2(0f, 0.46f);
            ttr.anchorMax = new Vector2(1f, 0.92f);
            ttr.offsetMin = new Vector2(52f, 0f);
            ttr.offsetMax = new Vector2(-8f, 0f);

            var treeSub = UIStyleKit.CreateText("Sub", treeBtnGo.transform, 12, FontStyle.Normal, new Color(0.92f, 0.88f, 1f, 1f), TextAnchor.MiddleLeft);
            treeSub.verticalOverflow = VerticalWrapMode.Truncate;
            treeSub.text = "69개 노드 · 6단계 줌아웃";
            var tsr = treeSub.GetComponent<RectTransform>();
            tsr.anchorMin = new Vector2(0f, 0.10f);
            tsr.anchorMax = new Vector2(1f, 0.48f);
            tsr.offsetMin = new Vector2(52f, 0f);
            tsr.offsetMax = new Vector2(-8f, 0f);

            _skillTreeBadgeObj = new GameObject("AffordableBadge");
            _skillTreeBadgeObj.transform.SetParent(treeBtnGo.transform, false);
            var abImg = _skillTreeBadgeObj.AddComponent<Image>();
            abImg.sprite = _roundedSprite;
            abImg.type = Image.Type.Sliced;
            abImg.color = _config.warningRedColor;
            var abr = _skillTreeBadgeObj.GetComponent<RectTransform>();
            abr.anchorMin = new Vector2(1f, 1f);
            abr.anchorMax = new Vector2(1f, 1f);
            abr.pivot = new Vector2(0.75f, 0.75f);
            abr.anchoredPosition = Vector2.zero;
            abr.sizeDelta = new Vector2(30f, 30f);
            _skillTreeBadgeText = UIStyleKit.CreateText("Num", _skillTreeBadgeObj.transform, 15, FontStyle.Bold, Color.white, TextAnchor.MiddleCenter);
            UIStyleKit.StretchFull(_skillTreeBadgeText.GetComponent<RectTransform>());
            _skillTreeBadgeObj.SetActive(false);

            // [M] 메타 · 특화 루트 · 각인 · 계약 사다리 (키보드 없이도 열 수 있게 독에 상시 노출)
            var metaGo = UIStyleKit.CreateElevatedCard("OpenMetaBtn", dock.transform, _roundedSprite, new Color(0.13f, 0.26f, 0.34f, 0.98f), _config.metroCyanColor, _config.uiShadowColor, out Image metaBg, out _);
            var metaLe = metaGo.AddComponent<LayoutElement>();
            metaLe.flexibleWidth = 0.72f;
            metaLe.minWidth = 138f;
            _metaButton = metaGo.AddComponent<Button>();
            _metaButton.targetGraphic = metaBg;
            _metaButton.onClick.AddListener(() => ProgressionUIController.Instance?.Toggle());
            metaGo.AddComponent<UIButtonJuice>();

            var metaIcon = UIStyleKit.CreateIconImage("MetaIcon", metaGo.transform, SkillIconKind.Metro, _config.metroCyanColor);
            var mir = metaIcon.GetComponent<RectTransform>();
            mir.anchorMin = new Vector2(0f, 0.5f);
            mir.anchorMax = new Vector2(0f, 0.5f);
            mir.pivot = new Vector2(0f, 0.5f);
            mir.anchoredPosition = new Vector2(12f, 0f);
            mir.sizeDelta = new Vector2(28f, 28f);

            var metaTitle = UIStyleKit.CreateText("Title", metaGo.transform, 15, FontStyle.Bold, Color.white, TextAnchor.MiddleLeft);
            metaTitle.verticalOverflow = VerticalWrapMode.Truncate;
            metaTitle.text = "[M] 메타";
            var mtr = metaTitle.GetComponent<RectTransform>();
            mtr.anchorMin = new Vector2(0f, 0.46f);
            mtr.anchorMax = new Vector2(1f, 0.92f);
            mtr.offsetMin = new Vector2(46f, 0f);
            mtr.offsetMax = new Vector2(-6f, 0f);

            _metaButtonSubText = UIStyleKit.CreateText("Sub", metaGo.transform, 11, FontStyle.Normal, new Color(0.86f, 0.94f, 1f, 1f), TextAnchor.MiddleLeft);
            _metaButtonSubText.verticalOverflow = VerticalWrapMode.Truncate;
            _metaButtonSubText.text = "루트 · 각인";
            var msr = _metaButtonSubText.GetComponent<RectTransform>();
            msr.anchorMin = new Vector2(0f, 0.10f);
            msr.anchorMax = new Vector2(1f, 0.48f);
            msr.offsetMin = new Vector2(46f, 0f);
            msr.offsetMax = new Vector2(-6f, 0f);

            // [R]/[G] 환생 · 특허 · 정책 버튼
            var rebirthGo = UIStyleKit.CreateElevatedCard("OpenRebirthBtn", dock.transform, _roundedSprite, new Color(0.16f, 0.22f, 0.34f, 0.98f), _config.phase4GoldColor, _config.uiShadowColor, out Image rbBg, out _);
            var rbLe = rebirthGo.AddComponent<LayoutElement>();
            rbLe.flexibleWidth = 0.82f;
            rbLe.minWidth = 158f;
            var rbBtn = rebirthGo.AddComponent<Button>();
            rbBtn.targetGraphic = rbBg;
            rbBtn.onClick.AddListener(() =>
            {
                if (_rebirthModal != null)
                {
                    _rebirthModal.SetActive(!_rebirthModal.activeSelf);
                    RefreshRebirthModal();
                }
            });
            rebirthGo.AddComponent<UIButtonJuice>();

            var rbIcon = UIStyleKit.CreateIconImage("RbIcon", rebirthGo.transform, SkillIconKind.Patent, _config.phase4GoldColor);
            var rir = rbIcon.GetComponent<RectTransform>();
            rir.anchorMin = new Vector2(0f, 0.5f);
            rir.anchorMax = new Vector2(0f, 0.5f);
            rir.pivot = new Vector2(0f, 0.5f);
            rir.anchoredPosition = new Vector2(12f, 0f);
            rir.sizeDelta = new Vector2(30f, 30f);

            var rbTitle = UIStyleKit.CreateText("Title", rebirthGo.transform, 15, FontStyle.Bold, _config.phase4GoldColor, TextAnchor.MiddleLeft);
            rbTitle.verticalOverflow = VerticalWrapMode.Truncate;
            rbTitle.text = "[R] 환생·전략";
            var rtr = rbTitle.GetComponent<RectTransform>();
            rtr.anchorMin = new Vector2(0f, 0.46f);
            rtr.anchorMax = new Vector2(1f, 0.92f);
            rtr.offsetMin = new Vector2(48f, 0f);
            rtr.offsetMax = new Vector2(-6f, 0f);

            _rebirthBtnSubText = UIStyleKit.CreateText("Sub", rebirthGo.transform, 11, FontStyle.Normal, Color.white, TextAnchor.MiddleLeft);
            _rebirthBtnSubText.verticalOverflow = VerticalWrapMode.Truncate;
            _rebirthBtnSubText.text = "환생 0/6 · 계약";
            var rsr = _rebirthBtnSubText.GetComponent<RectTransform>();
            rsr.anchorMin = new Vector2(0f, 0.10f);
            rsr.anchorMax = new Vector2(1f, 0.48f);
            rsr.offsetMin = new Vector2(48f, 0f);
            rsr.offsetMax = new Vector2(-6f, 0f);
        }

        private QuickSkillSlot CreateQuickSkillSlot(Transform parent, int index)
        {
            var go = UIStyleKit.CreateElevatedCard($"QuickSlot_{index}", parent, _roundedSprite, _config.uiGlassCard, _config.uiBorderLight, _config.uiShadowColor, out Image bodyBg, out Image borderBg);
            var slotLe = go.AddComponent<LayoutElement>();
            slotLe.flexibleWidth = 1f;
            var btn = go.AddComponent<Button>();
            btn.targetGraphic = bodyBg;
            var juice = go.AddComponent<UIButtonJuice>();

            var icon = UIStyleKit.CreateIconImage("Icon", go.transform, SkillIconKind.Bolt, _config.mintPrimaryColor);
            var ir = icon.GetComponent<RectTransform>();
            ir.anchorMin = new Vector2(0f, 0.56f);
            ir.anchorMax = new Vector2(0f, 0.56f);
            ir.pivot = new Vector2(0f, 0.5f);
            ir.anchoredPosition = new Vector2(14f, 4f);
            ir.sizeDelta = new Vector2(30f, 30f);

            var title = UIStyleKit.CreateText("Title", go.transform, 14, FontStyle.Bold, Color.white, TextAnchor.UpperLeft);
            title.verticalOverflow = VerticalWrapMode.Truncate;
            var tr = title.GetComponent<RectTransform>();
            tr.anchorMin = new Vector2(0f, 0.56f);
            tr.anchorMax = new Vector2(1f, 0.94f);
            tr.offsetMin = new Vector2(52f, 0f);
            tr.offsetMax = new Vector2(-10f, -4f);

            var desc = UIStyleKit.CreateText("Desc", go.transform, 11, FontStyle.Bold, _config.uiTextSecondary, TextAnchor.MiddleLeft);
            desc.verticalOverflow = VerticalWrapMode.Truncate;
            var dr = desc.GetComponent<RectTransform>();
            dr.anchorMin = new Vector2(0f, 0.34f);
            dr.anchorMax = new Vector2(1f, 0.58f);
            dr.offsetMin = new Vector2(52f, 0f);
            dr.offsetMax = new Vector2(-10f, 0f);

            var cost = UIStyleKit.CreateText("Cost", go.transform, 16, FontStyle.Bold, _config.phase4GoldColor, TextAnchor.LowerRight);
            var cr = cost.GetComponent<RectTransform>();
            cr.anchorMin = new Vector2(0.40f, 0.14f);
            cr.anchorMax = new Vector2(1f, 0.42f);
            cr.offsetMin = Vector2.zero;
            cr.offsetMax = new Vector2(-14f, 0f);

            // 하단 미니 레벨 바
            var barBg = new GameObject("LvBarBg");
            barBg.transform.SetParent(go.transform, false);
            var bgi = barBg.AddComponent<Image>();
            bgi.color = new Color(0.08f, 0.10f, 0.14f, 0.8f);
            bgi.raycastTarget = false;
            var bgr = barBg.GetComponent<RectTransform>();
            bgr.anchorMin = new Vector2(0f, 0.04f);
            bgr.anchorMax = new Vector2(1f, 0.10f);
            bgr.offsetMin = new Vector2(12f, 0f);
            bgr.offsetMax = new Vector2(-12f, 0f);

            var barFillGo = new GameObject("Fill");
            barFillGo.transform.SetParent(barBg.transform, false);
            var barFill = barFillGo.AddComponent<Image>();
            barFill.sprite = ProceduralVisuals.CreateRoundedSprite(64, 32, 6);
            barFill.type = Image.Type.Filled;
            barFill.fillMethod = Image.FillMethod.Horizontal;
            barFill.color = _config.mintPrimaryColor;
            barFill.raycastTarget = false;
            UIStyleKit.StretchFull(barFillGo.GetComponent<RectTransform>());

            var slot = new QuickSkillSlot
            {
                Button = btn,
                Juice = juice,
                BodyBg = bodyBg,
                BorderBg = borderBg,
                IconImg = icon,
                LevelBarFill = barFill,
                Title = title,
                Desc = desc,
                Cost = cost
            };
            btn.onClick.AddListener(() =>
            {
                if (!slot.HasSkill || GameManager.Instance == null) return;
                if (!GameManager.Instance.TryPurchaseSkill(slot.CurrentSkillId))
                {
                    PushSlotLockToast(slot.CurrentSkillId);
                }
            });
            return slot;
        }


        private void BuildProgressionStrip(Transform parent)
        {
            // 액티브 4종 쿨다운 스트립 (좌하단)
            var strip = new GameObject("ActiveSkillStrip");
            strip.transform.SetParent(parent, false);
            var sr = strip.AddComponent<RectTransform>();
            sr.anchorMin = new Vector2(0f, 0f);
            sr.anchorMax = new Vector2(0f, 0f);
            sr.pivot = new Vector2(0f, 0f);
            sr.anchoredPosition = new Vector2(22f, 182f);
            sr.sizeDelta = new Vector2(430f, 70f);
            _stripRoot = strip;

            string[] names = { "집어 던지기", "특이점 붕괴", "피버 체인", "브랜드 팬덤" };
            for (int i = 0; i < 4; i++)
            {
                var chip = UIStyleKit.CreateElevatedCard($"ActiveChip_{i}", strip.transform, _roundedSprite,
                    new Color(0.09f, 0.12f, 0.18f, 0.9f), _config.uiBorderLight, _config.uiShadowColor, out _, out _);
                var cr = chip.GetComponent<RectTransform>();
                cr.anchorMin = new Vector2(0f, 1f);
                cr.anchorMax = new Vector2(0f, 1f);
                cr.pivot = new Vector2(0f, 1f);
                cr.anchoredPosition = new Vector2(i * 106f, 0f);
                cr.sizeDelta = new Vector2(100f, 64f);

                var label = UIStyleKit.CreateText("Name", chip.transform, 12, FontStyle.Bold, Color.white, TextAnchor.UpperLeft);
                label.text = names[i];
                var lr = label.GetComponent<RectTransform>();
                lr.anchorMin = new Vector2(0f, 0.52f);
                lr.anchorMax = new Vector2(1f, 0.96f);
                lr.offsetMin = new Vector2(8f, 0f);
                lr.offsetMax = new Vector2(-6f, -2f);

                var state = UIStyleKit.CreateText("State", chip.transform, 11, FontStyle.Bold, _config.uiTextSecondary, TextAnchor.MiddleLeft);
                var stR = state.GetComponent<RectTransform>();
                stR.anchorMin = new Vector2(0f, 0.20f);
                stR.anchorMax = new Vector2(1f, 0.52f);
                stR.offsetMin = new Vector2(8f, 0f);
                stR.offsetMax = new Vector2(-6f, 0f);
                _activeSkillTexts[i] = state;

                var barBg = new GameObject("CdBg");
                barBg.transform.SetParent(chip.transform, false);
                var bgi = barBg.AddComponent<Image>();
                bgi.color = new Color(0.06f, 0.08f, 0.12f, 0.9f);
                bgi.raycastTarget = false;
                var bgr = barBg.GetComponent<RectTransform>();
                bgr.anchorMin = new Vector2(0f, 0.08f);
                bgr.anchorMax = new Vector2(1f, 0.18f);
                bgr.offsetMin = new Vector2(8f, 0f);
                bgr.offsetMax = new Vector2(-8f, 0f);

                var fillGo = new GameObject("Fill");
                fillGo.transform.SetParent(barBg.transform, false);
                var fill = fillGo.AddComponent<Image>();
                fill.sprite = ProceduralVisuals.CreateRoundedSprite(64, 32, 6);
                fill.type = Image.Type.Filled;
                fill.fillMethod = Image.FillMethod.Horizontal;
                fill.raycastTarget = false;
                UIStyleKit.StretchFull(fillGo.GetComponent<RectTransform>());
                _activeSkillFills[i] = fill;
            }

            // Phase 계약 칩 (상단 중앙 아래)
            var chipCard = UIStyleKit.CreateElevatedCard("ContractChip", parent, _roundedSprite,
                new Color(0.08f, 0.11f, 0.16f, 0.92f), _config.uiBorderLight, _config.uiShadowColor, out _, out _);
            _contractChipBg = chipCard.GetComponent<Image>();
            var ccr = chipCard.GetComponent<RectTransform>();
            ccr.anchorMin = new Vector2(0.5f, 1f);
            ccr.anchorMax = new Vector2(0.5f, 1f);
            ccr.pivot = new Vector2(0.5f, 1f);
            ccr.anchoredPosition = new Vector2(-18f, -176f);
            ccr.sizeDelta = new Vector2(530f, 30f);

            _contractChipText = UIStyleKit.CreateText("ContractTxt", chipCard.transform, 13, FontStyle.Bold, Color.white, TextAnchor.MiddleCenter);
            UIStyleKit.StretchFull(_contractChipText.GetComponent<RectTransform>());
        }

        private float _progressionStripTimer;

        private void UpdateProgressionStrip()
        {
            GameManager gm = GameManager.Instance;
            if (gm == null) return;

            // 매 프레임 문자열 할당을 피하려고 5Hz로만 갱신한다 (WebGL GC 스파이크 방지).
            _progressionStripTimer -= Time.unscaledDeltaTime;
            if (_progressionStripTimer > 0f) return;
            _progressionStripTimer = 0.2f;

            PlayerStateForActives(gm, out string[] states, out float[] ratios, out Color[] colors);
            for (int i = 0; i < 4; i++)
            {
                if (_activeSkillTexts[i] != null) _activeSkillTexts[i].text = states[i];
                if (_activeSkillTexts[i] != null) _activeSkillTexts[i].color = colors[i];
                if (_activeSkillFills[i] != null)
                {
                    _activeSkillFills[i].fillAmount = Mathf.Clamp01(ratios[i]);
                    _activeSkillFills[i].color = colors[i];
                }
            }

            if (_contractChipText != null)
            {
                PhaseContractBoard board = gm.GetPhaseBoard(gm.HighestUnlockedPhase);
                SkillId gate = gm.HighestUnlockedPhase switch
                {
                    GamePhase.Neighborhood => SkillId.UnlockPhase2City,
                    GamePhase.City => SkillId.UnlockMetro,
                    GamePhase.Metro => SkillId.UnlockPhase3National,
                    GamePhase.National => SkillId.UnlockContinental,
                    GamePhase.Continental => SkillId.UnlockPhase4Global,
                    _ => SkillId.UnlockOrbitalRocket
                };
                SkillDefinition gateDef = SkillDatabase.Get(gate);
                string gateName = gateDef != null ? gateDef.Title : "엔딩";
                float stayLeft = Mathf.Max(0f, gm.Config.contractStayMinSeconds - board.StaySeconds);
                string state = gm.IsGateContractSatisfied(gate)
                    ? (gm.CanPurchaseSkill(gate) ? "지금 해금 가능!" : "계약 완료 — 자금 대기")
                    : "진행 중";
                _contractChipText.text = $"[{GameManager.GetPhaseLabel(gm.HighestUnlockedPhase)}] 계약 {board.CompletedCount}/{gm.Config.contractStayRequiredCount}"
                    + (stayLeft > 0f ? $" · 체류 {NumberFormatter.FormatTime(stayLeft)} 남음" : " · 체류 완료")
                    + $" — 다음 허가: {gateName} ({state})";
            }
        }

        private void PlayerStateForActives(GameManager gm, out string[] states, out float[] ratios, out Color[] colors)
        {
            states = new string[4];
            ratios = new float[4];
            colors = new Color[4];

            int tossLv = gm.GetSkillLevel(SkillId.CargoToss);
            states[0] = tossLv <= 0 ? "미해금" : (gm.ViewingPhase == GamePhase.Neighborhood ? "좌클릭 홀드" : "동네 전용");
            ratios[0] = tossLv <= 0 ? 0f : 1f;
            colors[0] = tossLv <= 0 ? _config.uiTextSecondary : _config.boostedRouteLineColor;

            int singLv = gm.GetSkillLevel(SkillId.SingularityCollapse);
            float cd = ActiveSkillController.Instance != null ? ActiveSkillController.Instance.SingularityCooldownRemaining : 0f;
            if (singLv <= 0)
            {
                states[1] = "미해금";
                ratios[1] = 0f;
                colors[1] = _config.uiTextSecondary;
            }
            else if (ActiveSkillController.Instance != null && ActiveSkillController.Instance.IsSingularityActive)
            {
                states[1] = "붕괴 중!";
                ratios[1] = 1f;
                colors[1] = _config.phase4PurpleColor;
            }
            else if (cd > 0f)
            {
                states[1] = $"쿨 {cd:0.0}s";
                ratios[1] = 1f - Mathf.Clamp01(cd / gm.Config.singularityCooldown);
                colors[1] = _config.uiTextSecondary;
            }
            else
            {
                states[1] = "우클릭 홀드";
                ratios[1] = 1f;
                colors[1] = _config.phase4PurpleColor;
            }

            int chainLv = gm.GetSkillLevel(SkillId.FeverChain);
            FeverAndRushManager fever = FeverAndRushManager.Instance;
            if (chainLv <= 0)
            {
                states[2] = "미해금";
                ratios[2] = 0f;
                colors[2] = _config.uiTextSecondary;
            }
            else if (fever != null && fever.IsFeverActive)
            {
                states[2] = $"체인 {fever.FeverChainDeliveries}건 +{fever.FeverChainBonusSeconds:0.0}s";
                ratios[2] = Mathf.Clamp01(fever.FeverChainBonusSeconds / 15f);
                colors[2] = _config.phase4GoldColor;
            }
            else
            {
                states[2] = "피버 대기";
                ratios[2] = 0f;
                colors[2] = _config.uiTextSecondary;
            }

            int fandomLv = gm.GetSkillLevel(SkillId.ViralFandom);
            if (fandomLv <= 0)
            {
                states[3] = "미해금";
                ratios[3] = 0f;
                colors[3] = _config.uiTextSecondary;
            }
            else if (ActiveSkillController.Instance != null && ActiveSkillController.Instance.IsFandomActive)
            {
                states[3] = "팬덤 폭발!";
                ratios[3] = 1f;
                colors[3] = _config.phase4GoldColor;
            }
            else
            {
                states[3] = $"{gm.ComboCount}/{gm.ViralComboThreshold} 콤보";
                ratios[3] = gm.ViralComboThreshold > 0 ? Mathf.Clamp01((float)gm.ComboCount / gm.ViralComboThreshold) : 0f;
                colors[3] = _config.boostedRouteLineColor;
            }
        }

        private void BuildToastContainer(Transform parent)
        {
            var go = new GameObject("ToastContainer");
            go.transform.SetParent(parent, false);
            var r = go.AddComponent<RectTransform>();
            r.anchorMin = new Vector2(1f, 1f);
            r.anchorMax = new Vector2(1f, 1f);
            r.pivot = new Vector2(1f, 1f);
            r.anchoredPosition = new Vector2(-24f, -148f);
            r.sizeDelta = new Vector2(440f, 240f);

            var v = go.AddComponent<VerticalLayoutGroup>();
            v.spacing = 8f;
            v.childAlignment = TextAnchor.UpperRight;
            v.childControlWidth = true;
            v.childControlHeight = false;
            v.childForceExpandWidth = false;
            v.childForceExpandHeight = false;
            _toastContainer = go.transform;
        }

        private void BuildSettingsModal(Transform parent)
        {
            // 뒤쪽 월드 입력을 막는 전체 화면 딤 레이어 (모달 카드는 이 레이어의 자식)
            var layerGo = new GameObject("SettingsLayer");
            layerGo.transform.SetParent(parent, false);
            var layerImg = layerGo.AddComponent<Image>();
            layerImg.color = new Color(0.02f, 0.03f, 0.05f, 0.62f);
            layerImg.raycastTarget = true;
            UIStyleKit.StretchFull(layerGo.GetComponent<RectTransform>());
            _settingsModal = layerGo;

            var card = UIStyleKit.CreateElevatedCard("SettingsModal", layerGo.transform, _roundedSprite, _config.uiGlassDark, _config.uiBorderLight, _config.uiShadowColor, out _, out _);
            var r = card.GetComponent<RectTransform>();
            r.anchorMin = new Vector2(0.5f, 0.5f);
            r.anchorMax = new Vector2(0.5f, 0.5f);
            r.sizeDelta = new Vector2(480f, 456f);
            Transform modalRoot = card.transform;

            var title = UIStyleKit.CreateText("Title", modalRoot, 24, FontStyle.Bold, Color.white, TextAnchor.MiddleCenter);
            title.text = "게임 설정";
            var tr = title.GetComponent<RectTransform>();
            tr.anchorMin = new Vector2(0f, 0.85f);
            tr.anchorMax = new Vector2(1f, 0.96f);
            tr.offsetMin = Vector2.zero;
            tr.offsetMax = Vector2.zero;

            _bgmSlider = CreateLabeledSlider(modalRoot, "BGM 볼륨", -74f, 0.42f, v =>
            {
                if (ProceduralAudioManager.Instance != null)
                    ProceduralAudioManager.Instance.SetVolumes(v, ProceduralAudioManager.Instance.SfxVolume);
            });

            _sfxSlider = CreateLabeledSlider(modalRoot, "효과음(SFX) 볼륨", -130f, 0.78f, v =>
            {
                if (ProceduralAudioManager.Instance != null)
                    ProceduralAudioManager.Instance.SetVolumes(ProceduralAudioManager.Instance.BgmVolume, v);
            });

            var darkBtn = CreateModalButton(modalRoot, "상시 다크모드: OFF", -192f, _config.uiGlassCard, out _darkToggleText);
            darkBtn.onClick.AddListener(() => { if (GameManager.Instance != null) GameManager.Instance.SetPermanentDarkMode(!GameManager.Instance.PermanentDarkMode); });

            var fastBtn = CreateModalButton(modalRoot, "빠른 체험 모드 (3배속): OFF", -244f, _config.uiGlassCard, out _fastToggleText);
            fastBtn.onClick.AddListener(() => { if (GameManager.Instance != null) GameManager.Instance.SetFastMode(!GameManager.Instance.IsFastMode); });

            var saveBtn = CreateModalButton(modalRoot, "지금 저장하기", -296f, _config.mintPrimaryColor, out _);
            saveBtn.onClick.AddListener(() => GameManager.Instance?.SaveCurrentGame(true));

            _resetBtn = CreateModalButton(modalRoot, "데이터 초기화 & 새 게임", -348f, _config.warningRedColor, out _resetBtnText);
            _resetBtn.onClick.AddListener(() =>
            {
                // 실수로 진행을 날리지 않도록 2단계 확인(C5)
                if (Time.unscaledTime < _resetArmedUntil)
                {
                    SaveLoadManager.DeleteSave();
                    _settingsModal.SetActive(false);
                    _resetArmedUntil = 0f;
                    if (_resetBtnText != null) _resetBtnText.text = "데이터 초기화 & 새 게임";
                    GameManager.Instance?.ResetRuntimeState(keepTitleOpen: true);
                    return;
                }

                _resetArmedUntil = Time.unscaledTime + 3.5f;
                if (_resetBtnText != null) _resetBtnText.text = "정말 삭제할까요? 3초 안에 다시 누르면 초기화";
            });

            var closeBtn = CreateModalButton(modalRoot, "닫기", -402f, new Color(0.24f, 0.28f, 0.36f, 1f), out _);
            closeBtn.onClick.AddListener(() => _settingsModal.SetActive(false));

            _settingsModal.SetActive(false);
        }

        private void BuildRebirthAndStrategyModal(Transform parent)
        {
            var layerGo = new GameObject("RebirthLayer");
            layerGo.transform.SetParent(parent, false);
            var layerImg = layerGo.AddComponent<Image>();
            layerImg.color = new Color(0.02f, 0.03f, 0.05f, 0.66f);
            layerImg.raycastTarget = true;
            UIStyleKit.StretchFull(layerGo.GetComponent<RectTransform>());
            _rebirthModal = layerGo;

            var card = UIStyleKit.CreateElevatedCard("RebirthModal", layerGo.transform, _roundedSprite, _config.uiGlassDark, _config.phase4GoldColor, _config.uiShadowColor, out _, out _);
            var mr = card.GetComponent<RectTransform>();
            mr.anchorMin = new Vector2(0.5f, 0.5f);
            mr.anchorMax = new Vector2(0.5f, 0.5f);
            mr.pivot = new Vector2(0.5f, 0.5f);
            mr.sizeDelta = new Vector2(560f, 540f);

            var title = UIStyleKit.CreateText("Title", card.transform, 22, FontStyle.Bold, _config.phase4GoldColor, TextAnchor.MiddleCenter);
            title.text = "환생 특허 · 물류 정책 · 랜드마크";
            var tr = title.GetComponent<RectTransform>();
            tr.anchorMin = new Vector2(0f, 1f);
            tr.anchorMax = new Vector2(1f, 1f);
            tr.pivot = new Vector2(0.5f, 1f);
            tr.anchoredPosition = new Vector2(0f, -18f);
            tr.sizeDelta = new Vector2(0f, 34f);

            _rebirthModalSummaryText = UIStyleKit.CreateText("Summary", card.transform, 14, FontStyle.Normal, Color.white, TextAnchor.UpperLeft);
            var sr = _rebirthModalSummaryText.GetComponent<RectTransform>();
            sr.anchorMin = new Vector2(0.06f, 1f);
            sr.anchorMax = new Vector2(0.94f, 1f);
            sr.pivot = new Vector2(0.5f, 1f);
            sr.anchoredPosition = new Vector2(0f, -62f);
            sr.sizeDelta = new Vector2(0f, 130f);

            _rebirthExecuteBtn = CreateModalButton(card.transform, "환생 실행", -202f, _config.phase4GoldColor, out _rebirthExecuteText);
            _rebirthExecuteBtn.onClick.AddListener(() =>
            {
                if (GameManager.Instance != null && GameManager.Instance.ExecuteRebirth())
                {
                    RefreshRebirthModal();
                }
            });

            var lmBtn = CreateModalButton(card.transform, "현재 지역 랜드마크 건설", -252f, _config.mintPrimaryColor, out _landmarkBtnText);
            lmBtn.onClick.AddListener(() =>
            {
                if (GameManager.Instance != null)
                {
                    GameManager.Instance.TryUpgradeLandmark(GameManager.Instance.ViewingPhase);
                    RefreshRebirthModal();
                }
            });

            var p1 = CreateModalButton(card.transform, "정책 1: 새벽 로켓 집중 (피버/야간 x1.8)", -312f, _config.uiGlassCard, out _);
            p1.onClick.AddListener(() => { GameManager.Instance?.SelectPolicy(LogisticsPolicy.DawnRocket); RefreshRebirthModal(); });

            var p2 = CreateModalButton(card.transform, "정책 2: 드론 & 커서 올인 (에어드랍 x2.0)", -362f, _config.uiGlassCard, out _);
            p2.onClick.AddListener(() => { GameManager.Instance?.SelectPolicy(LogisticsPolicy.DroneAllIn); RefreshRebirthModal(); });

            var p3 = CreateModalButton(card.transform, "정책 3: 하이퍼 콤보 광풍 (콤보 보너스 x2.2)", -412f, _config.uiGlassCard, out _);
            p3.onClick.AddListener(() => { GameManager.Instance?.SelectPolicy(LogisticsPolicy.HyperCombo); RefreshRebirthModal(); });

            var closeBtn = CreateModalButton(card.transform, "닫기 [R]", -472f, new Color(0.24f, 0.28f, 0.36f, 1f), out _);
            closeBtn.onClick.AddListener(() => _rebirthModal.SetActive(false));

            _rebirthModal.SetActive(false);
        }

        private void RefreshRebirthModal()
        {
            if (GameManager.Instance == null) return;
            var gm = GameManager.Instance;
            if (_rebirthBtnSubText != null)
            {
                _rebirthBtnSubText.text = $"환생 {gm.RebirthCount}/6 · 루트 · 각인 · 계약";
            }
            if (_rebirthModal == null || !_rebirthModal.activeSelf) return;

            double req = gm.GetNextRebirthRequirement();
            RebirthPerkId? nextPerk = gm.GetNextUnlockablePerk();
            string nextInfo = nextPerk.HasValue
                ? $"{GameManager.GetPerkTitle(nextPerk.Value)}\n  → {GameManager.GetPerkDescription(nextPerk.Value)}"
                : "모든 특허 해금 완료! (추가 환생 시 영구 배율 x1.65)";

            GamePhase requiredPhase = gm.GetRebirthRequiredPhase();
            bool phaseReady = (int)gm.HighestUnlockedPhase >= (int)requiredPhase;
            string phaseLine = phaseReady
                ? $"진행 조건: <b>충족</b> ({GameManager.GetPhaseLabel(requiredPhase)} 진출 완료)"
                : $"진행 조건: <color=#FF6B6B>{GameManager.GetPhaseLabel(requiredPhase)} 진출 필요</color> (현재 {GameManager.GetPhaseLabel(gm.HighestUnlockedPhase)})";

            _rebirthModalSummaryText.text =
                $"누적 환생: <b>{gm.RebirthCount} / 6회</b>  [7사이클]  (진엔딩 조건: 6회 이상 + 성층권 허가증)\n" +
                $"특화 루트: <b>{GameManager.GetRouteTitle(gm.ActiveRoute)}</b> · 계약 인장 x{gm.ContractSeals} · 각인 포인트 {gm.EngravingPointsAvailable}pt\n" +
                $"현재 영구 배율: <b>x{gm.GetRebirthPermanentMultiplier():F2}</b>  (특허 포인트 {gm.PatentPoints}" +
                (gm.PatentPoints > 6 ? $", 초과분 +{(gm.PatentPoints - 6) * 5}%" : "") + $")\n" +
                $"활성 정책: <b>{GameManager.GetPolicyLabel(gm.ActivePolicy)}</b>\n" +
                $"이번 회차 누적 수익: ₩{NumberFormatter.FormatCompact(gm.TotalEarned)} / 목표 ₩{NumberFormatter.FormatCompact(req)}\n" +
                $"{phaseLine}\n\n" +
                $"<color=#FFB800>다음 환생 보상:</color> {nextInfo}";

            bool can = gm.CanRebirth();
            _rebirthExecuteBtn.interactable = can;
            _rebirthExecuteText.text = can
                ? "★ 지금 환생하기! (새 특허 해금)"
                : (!phaseReady
                    ? $"{GameManager.GetPhaseLabel(requiredPhase)} 진출 후 환생 가능 (누적 ₩{NumberFormatter.FormatCompact(req)})"
                    : $"환생 필요 누적 수익: ₩{NumberFormatter.FormatCompact(req)}");

            // 비활성 상태에서는 버튼 본체도 확실히 회색으로 보이게(C9: 활성처럼 보이던 문제)
            if (_rebirthExecuteBtn.targetGraphic != null)
            {
                _rebirthExecuteBtn.targetGraphic.color = can
                    ? _config.phase4GoldColor
                    : new Color(0.26f, 0.29f, 0.35f, 1f);
            }

            int lmLvl = gm.GetLandmarkLevel(gm.ViewingPhase);
            double lmCost = gm.GetLandmarkUpgradeCost(gm.ViewingPhase);
            int lmMax = gm.LandmarkMaxLevel;
            _landmarkBtnText.text = lmLvl >= lmMax
                ? $"[{GameManager.GetPhaseLabel(gm.ViewingPhase)}] 랜드마크 Lv.{lmMax} MAX (+{lmMax * gm.GetLandmarkBonusPerLevel() * 100d:0}%)"
                : $"[{GameManager.GetPhaseLabel(gm.ViewingPhase)}] 랜드마크 Lv.{lmLvl}→{lmLvl + 1} (₩{NumberFormatter.FormatCompact(lmCost)})";
        }

        private Slider CreateLabeledSlider(Transform parent, string label, float yOffset, float initVal, UnityEngine.Events.UnityAction<float> onChanged)
        {
            var lbl = UIStyleKit.CreateText(label, parent, 15, FontStyle.Bold, _config.uiTextSecondary, TextAnchor.MiddleLeft);
            lbl.text = label; // CreateText의 첫 인자는 GameObject 이름이라 본문을 반드시 따로 넣어야 한다(B1)
            var lr = lbl.GetComponent<RectTransform>();
            lr.anchorMin = new Vector2(0f, 1f);
            lr.anchorMax = new Vector2(0.42f, 1f);
            lr.pivot = new Vector2(0f, 1f);
            lr.anchoredPosition = new Vector2(28f, yOffset);
            lr.sizeDelta = new Vector2(0f, 34f);

            var sliderGo = new GameObject($"Slider_{label}");
            sliderGo.transform.SetParent(parent, false);
            var sr = sliderGo.AddComponent<RectTransform>();
            sr.anchorMin = new Vector2(0.45f, 1f);
            sr.anchorMax = new Vector2(0.94f, 1f);
            sr.pivot = new Vector2(0.5f, 1f);
            sr.anchoredPosition = new Vector2(0f, yOffset - 4f);
            sr.sizeDelta = new Vector2(0f, 24f);

            var bg = new GameObject("Bg");
            bg.transform.SetParent(sliderGo.transform, false);
            var bgImg = bg.AddComponent<Image>();
            bgImg.sprite = _roundedSprite;
            bgImg.type = Image.Type.Sliced;
            bgImg.color = new Color(0.22f, 0.25f, 0.32f, 1f);
            UIStyleKit.StretchFull(bg.GetComponent<RectTransform>());

            var fillArea = new GameObject("FillArea");
            fillArea.transform.SetParent(sliderGo.transform, false);
            UIStyleKit.StretchFull(fillArea.AddComponent<RectTransform>());

            var fill = new GameObject("Fill");
            fill.transform.SetParent(fillArea.transform, false);
            var fillImg = fill.AddComponent<Image>();
            fillImg.sprite = _roundedSprite;
            fillImg.type = Image.Type.Sliced;
            fillImg.color = _config.mintPrimaryColor;
            UIStyleKit.StretchFull(fill.GetComponent<RectTransform>());

            var handleArea = new GameObject("HandleSlideArea");
            handleArea.transform.SetParent(sliderGo.transform, false);
            var har = handleArea.AddComponent<RectTransform>();
            har.anchorMin = Vector2.zero;
            har.anchorMax = Vector2.one;
            har.offsetMin = new Vector2(10f, 0f);
            har.offsetMax = new Vector2(-10f, 0f);

            var handle = new GameObject("Handle");
            handle.transform.SetParent(handleArea.transform, false);
            var hImg = handle.AddComponent<Image>();
            hImg.sprite = _roundedSprite;
            hImg.type = Image.Type.Sliced;
            hImg.color = Color.white;
            handle.GetComponent<RectTransform>().sizeDelta = new Vector2(20f, 26f);

            var slider = sliderGo.AddComponent<Slider>();
            slider.fillRect = fill.GetComponent<RectTransform>();
            slider.handleRect = handle.GetComponent<RectTransform>();
            slider.minValue = 0f;
            slider.maxValue = 1f;
            slider.value = initVal;
            slider.onValueChanged.AddListener(onChanged);
            return slider;
        }

        private Button CreateModalButton(Transform parent, string label, float yOffset, Color color, out Text labelText)
        {
            var go = UIStyleKit.CreateElevatedCard($"Btn_{label}", parent, _roundedSprite, color, _config.uiBorderLight, new Color(0, 0, 0, 0.25f), out Image body, out _);
            var r = go.GetComponent<RectTransform>();
            r.anchorMin = new Vector2(0.08f, 1f);
            r.anchorMax = new Vector2(0.92f, 1f);
            r.pivot = new Vector2(0.5f, 1f);
            r.anchoredPosition = new Vector2(0f, yOffset);
            r.sizeDelta = new Vector2(0f, 40f);
            var btn = go.AddComponent<Button>();
            btn.targetGraphic = body;
            go.AddComponent<UIButtonJuice>();
            labelText = UIStyleKit.CreateText("Txt", go.transform, 15, FontStyle.Bold, Color.white, TextAnchor.MiddleCenter);
            labelText.text = label;
            UIStyleKit.StretchFull(labelText.GetComponent<RectTransform>());
            return btn;
        }

        private void ResetSettingsConfirmState()
        {
            _resetArmedUntil = 0f;
            if (_resetBtnText != null) _resetBtnText.text = "데이터 초기화 & 새 게임";
        }

        /// <summary>잠금 사유를 토스트로 알려준다(스킬 카드 클릭이 무반응이던 문제).</summary>
        private void PushSlotLockToast(SkillId id)
        {
            GameManager gm = GameManager.Instance;
            SkillDefinition def = SkillDatabase.Get(id);
            if (gm == null || def == null) return;

            string reason;
            if ((int)gm.HighestUnlockedPhase < (int)def.RequiredPhase)
            {
                reason = $"{GameManager.GetPhaseLabel(def.RequiredPhase)} 진출 후 해금됩니다.";
            }
            else if (!gm.ArePrerequisitesMet(id))
            {
                reason = "선행 스킬을 먼저 구매하세요.";
            }
            else if (!gm.IsGateContractSatisfied(id))
            {
                reason = $"Phase 계약 조건이 남았습니다 · {gm.GetGateLockReason(id)}";
            }
            else
            {
                reason = $"잔액이 {NumberFormatter.FormatMoney(gm.GetSkillCost(id) - gm.Money)} 부족합니다.";
            }
            PushToast($"[{def.Title}] {reason}", _config.warningRedColor);
        }

        private void EnsureEventSystem()
        {
            if (FindAnyObjectByType<EventSystem>() != null) return;
            var esGo = new GameObject("EventSystem");
            esGo.transform.SetParent(transform, false);
            esGo.AddComponent<EventSystem>();
#if ENABLE_INPUT_SYSTEM
            esGo.AddComponent<InputSystemUIInputModule>();
#else
            esGo.AddComponent<StandaloneInputModule>();
#endif
        }

        private static string GetVehicleTierKorean(VehicleTier tier)
        {
            return tier switch
            {
                VehicleTier.Walk => "도보",
                VehicleTier.Bicycle => "자전거",
                VehicleTier.EBike => "전기자전거",
                VehicleTier.Motorcycle => "오토바이",
                VehicleTier.Truck => "1톤 트럭",
                VehicleTier.Trailer => "대형 트레일러",
                VehicleTier.Train => "화물 열차",
                VehicleTier.Ship => "컨테이너 선박",
                VehicleTier.Plane => "화물 비행기",
                VehicleTier.OrbitalRocket => "궤도 로켓",
                _ => "도보"
            };
        }
    }
}
