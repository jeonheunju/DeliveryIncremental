using OneSecondDelivery.Core;
using OneSecondDelivery.Feedback;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace OneSecondDelivery.Interaction
{
    /// <summary>
    /// 피크타임 러시(주기적 주문 3배 폭주) 및 다크모드 네온 피버(Space 발동 + URP Bloom/Vignette/BGM 레이어 전환)를 관리한다.
    /// </summary>
    public sealed class FeverAndRushManager : MonoBehaviour
    {
        public static FeverAndRushManager Instance { get; private set; }

        private GameConfig _config;
        private Camera _camera;
        private Light _directionalLight;
        private Volume _globalVolume;
        private Bloom _bloom;
        private Vignette _vignette;

        private float _rushCooldownTimer;
        private float _darkBlend;
        private float _chainExtendedSeconds;
        private int _chainDeliveries;

        public bool IsFeverActive { get; private set; }
        public float FeverCharge { get; private set; }
        public float FeverTimeRemaining { get; private set; }
        /// <summary>B [피버 체인]으로 늘어난 지속시간(초) — HUD 표시용.</summary>
        public float FeverChainBonusSeconds => _chainExtendedSeconds;
        public int FeverChainDeliveries => _chainDeliveries;
        public float FeverMaxDuration => _config != null ? _config.feverDurationSeconds + (GameManager.Instance != null ? GameManager.Instance.FeverOverdriveLevel * 3f : 0f) : 10f;

        public bool IsRushActive { get; private set; }
        public float RushTimeRemaining { get; private set; }
        public string CurrentRushName { get; private set; } = string.Empty;

        public float CurrentOrderSpawnMultiplier => IsRushActive && _config != null ? _config.rushSpawnMultiplier : 1f;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
        }

        public void Initialize(GameConfig config, Camera mainCam, Light dirLight, Volume volume)
        {
            _config = config;
            _camera = mainCam != null ? mainCam : Camera.main;
            _directionalLight = dirLight;
            _globalVolume = volume;

            if (_globalVolume != null && _globalVolume.profile != null)
            {
                _globalVolume.profile.TryGet(out _bloom);
                _globalVolume.profile.TryGet(out _vignette);
            }

            ResetState();

            if (GameManager.Instance != null)
            {
                GameManager.Instance.OnGameReset -= ResetState;
                GameManager.Instance.OnGameReset += ResetState;
            }
        }

        private void OnDestroy()
        {
            if (GameManager.Instance != null)
            {
                GameManager.Instance.OnGameReset -= ResetState;
            }
        }

        public void ResetState()
        {
            IsFeverActive = false;
            FeverCharge = 25f;
            FeverTimeRemaining = 0f;
            IsRushActive = false;
            RushTimeRemaining = 0f;
            _rushCooldownTimer = _config != null ? _config.rushIntervalSeconds * 0.7f : 30f;
            ApplyThemeImmediate();
        }

        public void AddFeverCharge(float amount)
        {
            if (IsFeverActive || amount <= 0f) return;
            bool wasReady = FeverCharge >= 100f;
            FeverCharge = Mathf.Min(100f, FeverCharge + amount);
            if (!wasReady && FeverCharge >= 100f)
            {
                GameManager.Instance?.PushToast("NEON FEVER 준비 완료! [SPACE]로 발동!", _config.boostedRouteLineColor);
            }
        }

        public bool TryActivateFever()
        {
            if (IsFeverActive || FeverCharge < 99.9f) return false;

            IsFeverActive = true;
            FeverCharge = 0f;
            FeverTimeRemaining = FeverMaxDuration;
            _chainExtendedSeconds = 0f;
            _chainDeliveries = 0;

            ProceduralAudioManager.Instance?.PlayFeverActivate();
            GameManager.Instance?.NotifyFeverActivated();
            CameraRigController.Instance?.AddShake(0.25f, 0.28f);
            GameManager.Instance?.PushToast("★ NEON FEVER 발동! (수익 & 속도 대폭 증가!)", _config.boostedRouteLineColor);
            return true;
        }

        private void Update()
        {
            if (_config == null || GameManager.Instance == null) return;

            if (!GameManager.Instance.IsTitleOpen && !GameManager.Instance.IsSkillTreeOpen && !GameManager.Instance.IsEndingPlaying)
            {
                if (InputAdapter.GetKeyDown(KeyCode.Space))
                {
                    TryActivateFever();
                }

                UpdatePeakRush();
                UpdateFeverTimer();
            }

            UpdateThemeBlend();
        }

        private void UpdatePeakRush()
        {
            if (IsRushActive)
            {
                RushTimeRemaining -= Time.deltaTime;
                if (RushTimeRemaining <= 0f)
                {
                    IsRushActive = false;
                    RushTimeRemaining = 0f;
                    _rushCooldownTimer = _config.rushIntervalSeconds;
                }
            }
            else
            {
                _rushCooldownTimer -= Time.deltaTime;
                if (_rushCooldownTimer <= 0f)
                {
                    IsRushActive = true;
                    RushTimeRemaining = _config.rushDurationSeconds;
                    CurrentRushName = GameManager.Instance.ViewingPhase switch
                    {
                        GamePhase.Neighborhood => "점심시간 주문 폭주!",
                        GamePhase.City => "퇴근길 도심 러시!",
                        GamePhase.Metro => "수도권 출근길 전철 러시!",
                        GamePhase.National => "명절 전국 물류 대목!",
                        GamePhase.Continental => "동아시아 연휴 특수!",
                        _ => "글로벌 블랙프라이데이!"
                    };
                    GameManager.Instance.PushToast(
                        $"[피크타임] {CurrentRushName} (주문 x{_config.rushSpawnMultiplier:0.#}, 수익 x{_config.rushRevenueMultiplier:0.##})",
                        _config.phase2OrangeColor);
                }
            }
        }

        private void UpdateFeverTimer()
        {
            if (!IsFeverActive) return;

            FeverTimeRemaining -= Time.deltaTime;
            if (FeverTimeRemaining <= 0f)
            {
                IsFeverActive = false;
                FeverTimeRemaining = 0f;

                // B [피버 체인] 종료 보너스 = 남은 시간 x2%
                GameManager gm = GameManager.Instance;
                if (gm != null && gm.GetSkillLevel(SkillId.FeverChain) > 0 && _chainDeliveries > 0)
                {
                    double bonus = _config.feverChainEndBonusRatio * _chainDeliveries * gm.CurrentDps
                        * gm.ActiveEffectMultiplier;
                    if (bonus >= 1d)
                    {
                        gm.AddDirectMoney(bonus);
                        gm.PushToast($"피버 체인 정산 +{NumberFormatter.FormatMoney(bonus)} ({_chainDeliveries}건 체인)", _config.boostedRouteLineColor);
                    }
                }

                _chainExtendedSeconds = 0f;
                _chainDeliveries = 0;
            }
        }

        /// <summary>B [피버 체인]: 피버 중 배달마다 지속 +0.5초 (최대 25초). RegisterDelivery에서 호출된다.</summary>
        public void ExtendFeverChain()
        {
            if (!IsFeverActive || _config == null) return;
            GameManager gm = GameManager.Instance;
            if (gm == null) return;

            int lvl = gm.GetSkillLevel(SkillId.FeverChain);
            if (lvl <= 0) return;

            float cap = _config.feverChainMaxDuration;
            float maxAdd = Mathf.Max(0f, cap - FeverMaxDuration);
            if (_chainExtendedSeconds >= maxAdd) return;

            float extend = _config.feverChainExtendPerDelivery * lvl;
            float add = Mathf.Min(extend, maxAdd - _chainExtendedSeconds);
            _chainExtendedSeconds += add;
            FeverTimeRemaining += add;
            _chainDeliveries++;
        }

        private void UpdateThemeBlend()
        {
            float targetDark = (IsFeverActive || GameManager.Instance.PermanentDarkMode) ? 1f : 0f;
            if (Mathf.Abs(_darkBlend - targetDark) > 0.002f)
            {
                _darkBlend = Mathf.MoveTowards(_darkBlend, targetDark, Time.unscaledDeltaTime * 2.8f);
                ApplyThemeImmediate();
            }

            ProceduralAudioManager.Instance?.SetFeverIntensity(IsFeverActive ? 1f : 0f);
        }

        public void ApplyThemeImmediate()
        {
            if (_config == null) return;

            ProceduralVisuals.SetDarkModeBlend(_darkBlend, _config);

            if (_camera != null)
            {
                _camera.backgroundColor = Color.Lerp(_config.groundColor, _config.darkGroundColor, _darkBlend);
            }

            if (_directionalLight != null)
            {
                _directionalLight.color = Color.Lerp(new Color(1f, 0.98f, 0.95f, 1f), new Color(0.55f, 0.68f, 0.92f, 1f), _darkBlend);
                _directionalLight.intensity = Mathf.Lerp(0.96f, 0.72f, _darkBlend);
            }

            RenderSettings.ambientSkyColor = Color.Lerp(new Color(0.84f, 0.88f, 0.92f, 1f), new Color(0.20f, 0.28f, 0.44f, 1f), _darkBlend);
            RenderSettings.ambientEquatorColor = Color.Lerp(new Color(0.75f, 0.79f, 0.84f, 1f), new Color(0.14f, 0.20f, 0.32f, 1f), _darkBlend);
            RenderSettings.ambientGroundColor = Color.Lerp(new Color(0.62f, 0.66f, 0.72f, 1f), new Color(0.10f, 0.14f, 0.24f, 1f), _darkBlend);

            if (_bloom != null)
            {
                _bloom.active = true;
                _bloom.intensity.Override(Mathf.Lerp(0.30f, IsFeverActive ? 1.85f : 0.95f, _darkBlend));
                _bloom.threshold.Override(Mathf.Lerp(0.95f, 0.72f, _darkBlend));
            }

            if (_vignette != null)
            {
                _vignette.active = true;
                _vignette.intensity.Override(Mathf.Lerp(0.14f, IsFeverActive ? 0.42f : 0.26f, _darkBlend));
            }
        }
    }
}
