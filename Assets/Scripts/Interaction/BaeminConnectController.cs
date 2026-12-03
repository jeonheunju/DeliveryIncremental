using System.Collections.Generic;
using OneSecondDelivery.Core;
using OneSecondDelivery.Courier;
using OneSecondDelivery.Feedback;
using OneSecondDelivery.Map;
using OneSecondDelivery.UI;
using OneSecondDelivery.Visuals;
using UnityEngine;
using UnityEngine.UI;

namespace OneSecondDelivery.Interaction
{
    /// <summary>
    /// 배민커넥트 스타일 실시간 배달 콜(가게·한국 고객 주소·예상 거리·배달료·수락/거절 선택창)과
    /// '시간 내 N건 달성 보너스 프로모션' 미션을 관리한다.
    /// </summary>
    public sealed class BaeminConnectController : MonoBehaviour
    {
        public sealed class DispatchOffer
        {
            public ShopNode Shop;
            public DestinationNode Destination;
            public string CustomerAddress;
            public int DistanceMeters;
            public double FeeReward;
            public float OfferTimeRemaining;
            public float OfferDuration;
            public bool IsUrgentVip;
        }

        public static BaeminConnectController Instance { get; private set; }

        private static readonly string[] SampleKoreanAddresses =
        {
            "서울 마포구 잔다리로 42, 302호",
            "서울 마포구 서교동 푸르지오 104동 802호",
            "서울 마포구 연남로 19길 12, 201호",
            "서울 마포구 와우산로 88, 5층 스튜디오",
            "서울 마포구 합정동 메세나폴리스 B동 1403호",
            "서울 마포구 어울마당로 65, 401호",
            "서울 마포구 월드컵북로 120, 602호",
            "서울 마포구 망원로 7길 24, 102호",
            "서울 마포구 동교로 156, 라온빌 305호",
            "서울 마포구 성미산로 33, 2층 카페 앞",
            "서울 마포구 독막로 9길 18, 404호",
            "서울 마포구 상수동 래미안 202동 1104호",
            "서울 마포구 양화로 160, 709호",
            "서울 마포구 토정로 55, 리버뷰 501호",
            "서울 마포구 신촌로 4길 21, 301호",
            "서울 마포구 홍익로 25, 204호"
        };

        private GameConfig _config;
        private NeighborhoodMapGenerator _map;
        private CourierManager _courierManager;
        private Sprite _roundedSprite;

        private Canvas _canvas;

        // 콜 수락/거절 팝업 UI
        private GameObject _offerCard;
        private Text _offerFeeText;
        private Text _offerShopText;
        private Text _offerAddrText;
        private Text _offerDistText;
        private Text _offerTimerText;
        private Image _offerTimerFill;

        // 진행 중 배달 상태 & 음식 온도 배너
        private GameObject _activeBanner;
        private Text _activeBannerText;
        private Image _tempBarFill;
        private float _foodTemp = 100f;

        // 시간 내 N건 보너스 미션 카드
        private GameObject _missionCard;
        private Text _missionTitleText;
        private Text _missionSubText;
        private Image _missionFill;

        // 네이버 지도 스타일 실시간 미니맵
        private RectTransform _minimapArea;
        private RectTransform _minimapPlayerDot;
        private RectTransform _minimapTargetDot;
        private readonly List<RectTransform> _minimapShopDots = new List<RectTransform>();

        private DispatchOffer _pendingOffer;
        private DispatchOffer _activeOrder;
        private bool _activeOrderPickedUp;
        private float _nextOfferDelay = 1.6f;

        // 배민 프로모션 미션 상태
        private int _missionTier = 1;
        private int _missionTargetCount = 3;
        private int _missionProgress;
        private float _missionTimeRemaining = 180f;
        private float _missionDuration = 180f;
        private double _missionBonusReward = 350d;

        public DispatchOffer ActiveOrder => _activeOrder;
        public bool IsActiveOrderPickedUp => _activeOrderPickedUp;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
        }

        public void Initialize(GameConfig config, NeighborhoodMapGenerator map, CourierManager courierManager)
        {
            _config = config;
            _map = map;
            _courierManager = courierManager;
            _roundedSprite = ProceduralVisuals.CreateRoundedSprite(96, 64, 18);

            BuildUI();
            ResetMission(1);

            if (GameManager.Instance != null)
            {
                GameManager.Instance.OnGameReset -= HandleGameReset;
                GameManager.Instance.OnGameReset += HandleGameReset;
            }
        }

        private void OnDestroy()
        {
            if (GameManager.Instance != null)
            {
                GameManager.Instance.OnGameReset -= HandleGameReset;
            }
        }

        private void HandleGameReset()
        {
            _pendingOffer = null;
            _activeOrder = null;
            _activeOrderPickedUp = false;
            _nextOfferDelay = 1.5f;
            ResetMission(1);
            RefreshUI();
        }

        private void ResetMission(int tier)
        {
            _missionTier = Mathf.Max(1, tier);
            _missionTargetCount = 2 + _missionTier; // 1단계 3건, 2단계 4건, 3단계 5건...
            _missionProgress = 0;
            _missionDuration = 150f + (_missionTier - 1) * 30f;
            _missionTimeRemaining = _missionDuration;
            double baseReward = GameManager.Instance != null
                ? GameManager.Instance.GetPhaseBaseReward(GamePhase.Neighborhood)
                : 24d;
            _missionBonusReward = System.Math.Round(baseReward * (8d + _missionTier * 6d));
        }

        public void NotifyActiveOrderPickedUp()
        {
            if (_activeOrder == null) return;
            _activeOrderPickedUp = true;
            _foodTemp = 100f;
            if (_activeOrder.Destination != null)
            {
                _activeOrder.Destination.SetPlayerTarget(true);
            }
            FloatingTextManager.Instance?.ShowCustomText(
                PlayerCourierController.Instance != null
                    ? PlayerCourierController.Instance.PlayerPosition + Vector3.up * 2.1f
                    : Vector3.up * 2f,
                "🔥 픽업 완료! 식기 전에 배달하세요!",
                new Color(1f, 0.72f, 0.20f, 1f),
                1.25f);
            RefreshUI();
        }

        public bool ApplyCollisionTempPenalty(float amount)
        {
            if (_activeOrder == null || !_activeOrderPickedUp) return false;
            _foodTemp = Mathf.Max(5f, _foodTemp - amount);
            return true;
        }

        public void AddTemperatureBonus(float amount)
        {
            if (_activeOrder == null || !_activeOrderPickedUp) return;
            _foodTemp = Mathf.Min(100f, _foodTemp + amount);
        }

        public void NotifyActiveOrderDelivered()
        {
            if (_activeOrder != null)
            {
                if (_activeOrder.Destination != null)
                {
                    _activeOrder.Destination.SetPlayerTarget(false);
                }

                // 음식 온도에 따른 별점 평가 & 칼배달 팁 보너스!
                double tipMult;
                string ratingMsg;
                Color ratingCol;
                if (_foodTemp >= 72f)
                {
                    tipMult = 2.0d;
                    ratingMsg = "★★★★★ 5.0! 뜨끈뜨끈 최고! (팁 2배!)";
                    ratingCol = new Color(1f, 0.86f, 0.18f, 1f);
                    if (PlayerCourierController.Instance != null)
                        VfxParticleManager.Instance?.PlayGoldenExplosion(PlayerCourierController.Instance.PlayerPosition, 0.9f);
                    ProceduralAudioManager.Instance?.PlayGoldenFanfare();
                }
                else if (_foodTemp >= 42f)
                {
                    tipMult = 1.35d;
                    ratingMsg = "★★★★☆ 4.0! 잘 먹었습니다 (+35% 팁)";
                    ratingCol = new Color(0.28f, 0.96f, 0.84f, 1f);
                }
                else
                {
                    tipMult = 1.0d;
                    ratingMsg = "★★☆☆☆ 2.0... 조금 식었어요";
                    ratingCol = new Color(0.85f, 0.72f, 0.56f, 1f);
                }

                double totalFee = System.Math.Round(_activeOrder.FeeReward * tipMult);
                GameManager.Instance?.AddDirectMoney(totalFee);
                GameManager.Instance?.PushToast($"{ratingMsg}  +{NumberFormatter.FormatMoney(totalFee)}", ratingCol);
                FloatingTextManager.Instance?.ShowCustomText(
                    PlayerCourierController.Instance != null
                        ? PlayerCourierController.Instance.PlayerPosition + Vector3.up * 2.3f
                        : Vector3.up * 2f,
                    $"{ratingMsg}\n+{NumberFormatter.FormatMoney(totalFee)}",
                    ratingCol,
                    1.32f);
                _activeOrder = null;
                _activeOrderPickedUp = false;
                _foodTemp = 100f;
                _nextOfferDelay = 1.8f;
            }

            RegisterMissionDelivery();
            RefreshUI();
        }

        public void RegisterMissionDelivery()
        {
            _missionProgress++;
            if (_missionProgress >= _missionTargetCount)
            {
                double bonus = _missionBonusReward;
                GameManager.Instance?.AddDirectMoney(bonus);
                GameManager.Instance?.PushToast(
                    $"🎉 배민 미션 {_missionTier}단계 달성! 보너스 +{NumberFormatter.FormatMoney(bonus)} 지급!",
                    new Color(1f, 0.84f, 0.22f, 1f));
                ProceduralAudioManager.Instance?.PlayGoldenFanfare();
                if (PlayerCourierController.Instance != null)
                {
                    VfxParticleManager.Instance?.PlayGoldenExplosion(PlayerCourierController.Instance.PlayerPosition, 1.0f);
                }
                ResetMission(_missionTier + 1);
            }
            RefreshUI();
        }

        private void Update()
        {
            if (_config == null || _map == null || GameManager.Instance == null) return;

            bool show = GameManager.Instance.ViewingPhase == GamePhase.Neighborhood &&
                        !GameManager.Instance.IsTitleOpen &&
                        !GameManager.Instance.IsSkillTreeOpen &&
                        !GameManager.Instance.IsEndingPlaying &&
                        (ProgressionUIController.Instance == null || !ProgressionUIController.Instance.IsOpen);

            if (_canvas != null && _canvas.gameObject.activeSelf != show)
            {
                _canvas.gameObject.SetActive(show);
            }

            if (!show) return;

            float dt = Time.deltaTime;

            // 미션 타이머
            _missionTimeRemaining -= dt;
            if (_missionTimeRemaining <= 0f)
            {
                GameManager.Instance.PushToast("⏰ 배민 미션 시간 종료! 새 미션이 시작됩니다.", new Color(1f, 0.62f, 0.28f, 1f));
                ResetMission(_missionTier);
            }

            // 진행 중 음식 온도 실시간 냉각 (긴급 VIP 콜은 더 빠르게 식음!)
            if (_activeOrder != null && _activeOrderPickedUp)
            {
                float coolRate = _activeOrder.IsUrgentVip ? 4.4f : 2.6f;
                _foodTemp = Mathf.Max(5f, _foodTemp - coolRate * dt);
            }

            // 신규 배차 콜 생성 & 카운트다운
            if (_activeOrder == null)
            {
                if (_pendingOffer != null)
                {
                    _pendingOffer.OfferTimeRemaining -= dt;
                    if (InputAdapter.GetKeyDown(KeyCode.E))
                    {
                        AcceptPendingOffer();
                    }
                    else if (InputAdapter.GetKeyDown(KeyCode.X) || _pendingOffer.OfferTimeRemaining <= 0f)
                    {
                        RejectPendingOffer();
                    }
                }
                else
                {
                    _nextOfferDelay -= dt;
                    if (_nextOfferDelay <= 0f)
                    {
                        CreateNewOffer();
                    }
                }
            }

            RefreshUI();
            UpdateMinimap();
        }

        private void UpdateMinimap()
        {
            if (_minimapArea == null || _map == null) return;
            Bounds b = _map.MapBounds;
            float spanX = Mathf.Max(1f, b.size.x);
            float spanZ = Mathf.Max(1f, b.size.z);
            Vector2 areaSize = _minimapArea.rect.size;

            if (_minimapPlayerDot != null && PlayerCourierController.Instance != null)
            {
                Vector3 p = PlayerCourierController.Instance.PlayerPosition;
                float nx = Mathf.Clamp((p.x - b.min.x) / spanX, 0.04f, 0.96f);
                float ny = Mathf.Clamp((p.z - b.min.z) / spanZ, 0.04f, 0.96f);
                _minimapPlayerDot.anchoredPosition = new Vector2((nx - 0.5f) * areaSize.x, (ny - 0.5f) * areaSize.y);
            }

            if (_minimapTargetDot != null)
            {
                bool hasTarget = _activeOrder != null;
                if (_minimapTargetDot.gameObject.activeSelf != hasTarget)
                {
                    _minimapTargetDot.gameObject.SetActive(hasTarget);
                }
                if (hasTarget)
                {
                    Vector3 tp = _activeOrderPickedUp
                        ? _activeOrder.Destination.VisualCenter
                        : _activeOrder.Shop.RoadAnchorPosition;
                    float nx = Mathf.Clamp((tp.x - b.min.x) / spanX, 0.04f, 0.96f);
                    float ny = Mathf.Clamp((tp.z - b.min.z) / spanZ, 0.04f, 0.96f);
                    _minimapTargetDot.anchoredPosition = new Vector2((nx - 0.5f) * areaSize.x, (ny - 0.5f) * areaSize.y);
                    float pulse = 1f + Mathf.Sin(Time.time * 8f) * 0.25f;
                    _minimapTargetDot.localScale = Vector3.one * pulse;
                }
            }
        }

        private void CreateNewOffer()
        {
            if (_map.Shops.Count == 0 || _map.Destinations.Count == 0) return;

            ShopNode shop = _map.Shops[Random.Range(0, _map.Shops.Count)];
            DestinationNode dest = _courierManager != null
                ? _courierManager.PickDestination(shop)
                : _map.Destinations[Random.Range(0, _map.Destinations.Count)];
            if (dest == null) return;

            Vector3 playerPos = PlayerCourierController.Instance != null
                ? PlayerCourierController.Instance.PlayerPosition
                : Vector3.zero;
            float distToShop = Vector3.Distance(playerPos, shop.RoadAnchorPosition);
            float distToDest = Vector3.Distance(shop.RoadAnchorPosition, dest.RoadAnchorPosition);
            int meters = Mathf.Clamp(Mathf.RoundToInt((distToShop + distToDest) * 12f), 140, 1850);

            bool isUrgent = Random.value < 0.38f;
            double baseReward = GameManager.Instance.GetPhaseBaseReward(GamePhase.Neighborhood);
            double distBonus = (meters / 100d) * (baseReward * 0.55d);
            bool isRush = FeverAndRushManager.Instance != null && FeverAndRushManager.Instance.IsRushActive;
            double fee = System.Math.Round((baseReward * 2.8d + distBonus) * (isRush ? 1.4d : 1.0d) * (isUrgent ? 2.2d : 1.0d));

            _pendingOffer = new DispatchOffer
            {
                Shop = shop,
                Destination = dest,
                CustomerAddress = SampleKoreanAddresses[Random.Range(0, SampleKoreanAddresses.Length)],
                DistanceMeters = meters,
                FeeReward = fee,
                OfferDuration = 14f,
                OfferTimeRemaining = 14f,
                IsUrgentVip = isUrgent
            };

            ProceduralAudioManager.Instance?.PlayBicycleBell();
        }

        public void AcceptPendingOffer()
        {
            if (_pendingOffer == null) return;

            _activeOrder = _pendingOffer;
            _pendingOffer = null;
            _activeOrderPickedUp = false;

            if (_activeOrder.Shop != null && !_activeOrder.Shop.HasWaitingParcels)
            {
                _activeOrder.Shop.EnqueueParcel(1);
            }

            PlayerCourierController.Instance?.AssignBaeminOrder(_activeOrder);
            ProceduralAudioManager.Instance?.PlayUpgradeChime();
            RefreshUI();
        }

        public void RejectPendingOffer()
        {
            if (_pendingOffer == null) return;
            _pendingOffer = null;
            _nextOfferDelay = 3.2f;
            ProceduralAudioManager.Instance?.PlaySweepPop();
            RefreshUI();
        }

        private void RefreshUI()
        {
            if (_missionTitleText != null)
            {
                int mins = Mathf.Max(0, Mathf.FloorToInt(_missionTimeRemaining / 60f));
                int secs = Mathf.Max(0, Mathf.FloorToInt(_missionTimeRemaining % 60f));
                _missionTitleText.text = $"배민 미션 {_missionTier}단계 · {mins:00}:{secs:00} 내 {_missionTargetCount}건 ({_missionProgress}/{_missionTargetCount})";
            }
            if (_missionSubText != null)
            {
                _missionSubText.text = $"달성 시 보너스 +{NumberFormatter.FormatMoney(_missionBonusReward)}";
            }
            if (_missionFill != null)
            {
                _missionFill.fillAmount = Mathf.Clamp01((float)_missionProgress / Mathf.Max(1, _missionTargetCount));
            }

            bool showOffer = _pendingOffer != null && _activeOrder == null;
            if (_offerCard != null && _offerCard.activeSelf != showOffer)
            {
                _offerCard.SetActive(showOffer);
            }
            if (showOffer)
            {
                string vipTag = _pendingOffer.IsUrgentVip ? " [긴급 VIP x2.2!]" : "";
                _offerFeeText.text = $"배달료 {NumberFormatter.FormatMoney(_pendingOffer.FeeReward)}{vipTag}";
                _offerFeeText.color = _pendingOffer.IsUrgentVip ? new Color(1f, 0.52f, 0.22f, 1f) : new Color(1f, 0.88f, 0.24f, 1f);
                _offerShopText.text = $"픽업: {_pendingOffer.Shop.DisplayName}";
                _offerAddrText.text = $"전달: {_pendingOffer.CustomerAddress}";
                _offerDistText.text = $"예상 거리 약 {_pendingOffer.DistanceMeters}m";
                _offerTimerText.text = $"{Mathf.CeilToInt(_pendingOffer.OfferTimeRemaining)}초";
                _offerTimerFill.fillAmount = Mathf.Clamp01(_pendingOffer.OfferTimeRemaining / Mathf.Max(1f, _pendingOffer.OfferDuration));
            }

            bool showActive = _activeOrder != null;
            if (_activeBanner != null && _activeBanner.activeSelf != showActive)
            {
                _activeBanner.SetActive(showActive);
            }
            if (showActive && _activeBannerText != null)
            {
                string step = _activeOrderPickedUp
                    ? $"[전달 중 · 온도 {Mathf.RoundToInt(_foodTemp)}°C] {_activeOrder.CustomerAddress}"
                    : $"[픽업 이동] {_activeOrder.Shop.DisplayName} → {_activeOrder.CustomerAddress}";
                _activeBannerText.text = $"{step}  |  {NumberFormatter.FormatMoney(_activeOrder.FeeReward)}";
                if (_tempBarFill != null)
                {
                    _tempBarFill.fillAmount = _activeOrderPickedUp ? Mathf.Clamp01(_foodTemp / 100f) : 1f;
                    _tempBarFill.color = _foodTemp >= 72f
                        ? new Color(1f, 0.64f, 0.16f, 1f)
                        : (_foodTemp >= 42f ? new Color(0.24f, 0.90f, 0.80f, 1f) : new Color(0.45f, 0.68f, 0.96f, 1f));
                }
            }
        }

        private void BuildUI()
        {
            var go = new GameObject("BaeminConnectCanvas");
            go.transform.SetParent(transform, false);
            _canvas = go.AddComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = 65;

            var scaler = go.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1560f, 920f);
            scaler.matchWidthOrHeight = 0.5f;
            go.AddComponent<GraphicRaycaster>();

            // 1) 좌상단 배민 시간제한 보너스 미션 카드
            _missionCard = UIStyleKit.CreateElevatedCard(
                "BaeminMissionCard", go.transform, _roundedSprite,
                new Color(0.09f, 0.17f, 0.24f, 0.94f),
                new Color(0.16f, 0.84f, 0.78f, 0.92f),
                _config.uiShadowColor, out _, out _);
            var mr = _missionCard.GetComponent<RectTransform>();
            mr.anchorMin = new Vector2(0f, 1f);
            mr.anchorMax = new Vector2(0f, 1f);
            mr.pivot = new Vector2(0f, 1f);
            mr.anchoredPosition = new Vector2(22f, -148f);
            mr.sizeDelta = new Vector2(470f, 76f);

            _missionTitleText = UIStyleKit.CreateText("MissionTitle", _missionCard.transform, 15, FontStyle.Bold, Color.white, TextAnchor.UpperLeft);
            var mtr = _missionTitleText.GetComponent<RectTransform>();
            mtr.anchorMin = new Vector2(0f, 0.50f);
            mtr.anchorMax = new Vector2(1f, 0.92f);
            mtr.offsetMin = new Vector2(16f, 0f);
            mtr.offsetMax = new Vector2(-14f, 0f);

            _missionSubText = UIStyleKit.CreateText("MissionSub", _missionCard.transform, 14, FontStyle.Bold, new Color(1f, 0.86f, 0.24f, 1f), TextAnchor.MiddleLeft);
            var msr = _missionSubText.GetComponent<RectTransform>();
            msr.anchorMin = new Vector2(0f, 0.22f);
            msr.anchorMax = new Vector2(1f, 0.54f);
            msr.offsetMin = new Vector2(16f, 0f);
            msr.offsetMax = new Vector2(-14f, 0f);

            var mBarBg = new GameObject("BarBg");
            mBarBg.transform.SetParent(_missionCard.transform, false);
            var mBgImg = mBarBg.AddComponent<Image>();
            mBgImg.sprite = _roundedSprite;
            mBgImg.type = Image.Type.Sliced;
            mBgImg.color = new Color(0.15f, 0.22f, 0.30f, 1f);
            var mbr = mBarBg.GetComponent<RectTransform>();
            mbr.anchorMin = new Vector2(0f, 0.08f);
            mbr.anchorMax = new Vector2(1f, 0.20f);
            mbr.offsetMin = new Vector2(16f, 0f);
            mbr.offsetMax = new Vector2(-16f, 0f);

            var mFillGo = new GameObject("Fill");
            mFillGo.transform.SetParent(mBarBg.transform, false);
            _missionFill = mFillGo.AddComponent<Image>();
            _missionFill.sprite = ProceduralVisuals.CreateRoundedSprite(64, 32, 8);
            _missionFill.type = Image.Type.Filled;
            _missionFill.fillMethod = Image.FillMethod.Horizontal;
            _missionFill.color = new Color(0.18f, 0.86f, 0.78f, 1f);
            UIStyleKit.StretchFull(mFillGo.GetComponent<RectTransform>());

            // 2) 우측 배민커넥트 스타일 신규 배차 콜 수락/거절 팝업
            _offerCard = UIStyleKit.CreateElevatedCard(
                "BaeminOfferCard", go.transform, _roundedSprite,
                new Color(0.08f, 0.13f, 0.20f, 0.96f),
                new Color(0.16f, 0.86f, 0.80f, 0.96f),
                _config.uiShadowColor, out _, out _);
            var or = _offerCard.GetComponent<RectTransform>();
            or.anchorMin = new Vector2(1f, 0.5f);
            or.anchorMax = new Vector2(1f, 0.5f);
            or.pivot = new Vector2(1f, 0.5f);
            or.anchoredPosition = new Vector2(-24f, -20f);
            or.sizeDelta = new Vector2(400f, 270f);

            var header = UIStyleKit.CreateText("Header", _offerCard.transform, 16, FontStyle.Bold, new Color(0.24f, 0.92f, 0.86f, 1f), TextAnchor.MiddleLeft);
            var hr = header.GetComponent<RectTransform>();
            hr.anchorMin = new Vector2(0f, 0.84f);
            hr.anchorMax = new Vector2(0.75f, 0.96f);
            hr.offsetMin = new Vector2(18f, 0f);
            hr.offsetMax = Vector2.zero;
            header.text = "신규 배차 요청 (배민커넥트)";

            _offerTimerText = UIStyleKit.CreateText("TimerTxt", _offerCard.transform, 15, FontStyle.Bold, new Color(1f, 0.84f, 0.24f, 1f), TextAnchor.MiddleRight);
            var tr = _offerTimerText.GetComponent<RectTransform>();
            tr.anchorMin = new Vector2(0.72f, 0.84f);
            tr.anchorMax = new Vector2(1f, 0.96f);
            tr.offsetMin = Vector2.zero;
            tr.offsetMax = new Vector2(-18f, 0f);

            var tBg = new GameObject("TimerBg");
            tBg.transform.SetParent(_offerCard.transform, false);
            var tBgImg = tBg.AddComponent<Image>();
            tBgImg.sprite = _roundedSprite;
            tBgImg.type = Image.Type.Sliced;
            tBgImg.color = new Color(0.16f, 0.22f, 0.30f, 1f);
            var tbr = tBg.GetComponent<RectTransform>();
            tbr.anchorMin = new Vector2(0f, 0.78f);
            tbr.anchorMax = new Vector2(1f, 0.83f);
            tbr.offsetMin = new Vector2(18f, 0f);
            tbr.offsetMax = new Vector2(-18f, 0f);

            var tFillGo = new GameObject("TimerFill");
            tFillGo.transform.SetParent(tBg.transform, false);
            _offerTimerFill = tFillGo.AddComponent<Image>();
            _offerTimerFill.sprite = ProceduralVisuals.CreateRoundedSprite(64, 32, 8);
            _offerTimerFill.type = Image.Type.Filled;
            _offerTimerFill.fillMethod = Image.FillMethod.Horizontal;
            _offerTimerFill.color = new Color(1f, 0.78f, 0.16f, 1f);
            UIStyleKit.StretchFull(tFillGo.GetComponent<RectTransform>());

            _offerFeeText = UIStyleKit.CreateText("FeeTxt", _offerCard.transform, 26, FontStyle.Bold, new Color(1f, 0.88f, 0.24f, 1f), TextAnchor.MiddleLeft);
            var fr = _offerFeeText.GetComponent<RectTransform>();
            fr.anchorMin = new Vector2(0f, 0.62f);
            fr.anchorMax = new Vector2(1f, 0.77f);
            fr.offsetMin = new Vector2(18f, 0f);
            fr.offsetMax = new Vector2(-18f, 0f);

            _offerShopText = UIStyleKit.CreateText("ShopTxt", _offerCard.transform, 16, FontStyle.Bold, Color.white, TextAnchor.MiddleLeft);
            var sr = _offerShopText.GetComponent<RectTransform>();
            sr.anchorMin = new Vector2(0f, 0.50f);
            sr.anchorMax = new Vector2(1f, 0.62f);
            sr.offsetMin = new Vector2(18f, 0f);
            sr.offsetMax = new Vector2(-18f, 0f);

            _offerAddrText = UIStyleKit.CreateText("AddrTxt", _offerCard.transform, 15, FontStyle.Bold, new Color(0.84f, 0.94f, 1f, 1f), TextAnchor.MiddleLeft);
            var ar = _offerAddrText.GetComponent<RectTransform>();
            ar.anchorMin = new Vector2(0f, 0.38f);
            ar.anchorMax = new Vector2(1f, 0.50f);
            ar.offsetMin = new Vector2(18f, 0f);
            ar.offsetMax = new Vector2(-18f, 0f);

            _offerDistText = UIStyleKit.CreateText("DistTxt", _offerCard.transform, 14, FontStyle.Normal, new Color(0.74f, 0.82f, 0.90f, 1f), TextAnchor.MiddleLeft);
            var dr = _offerDistText.GetComponent<RectTransform>();
            dr.anchorMin = new Vector2(0f, 0.28f);
            dr.anchorMax = new Vector2(1f, 0.38f);
            dr.offsetMin = new Vector2(18f, 0f);
            dr.offsetMax = new Vector2(-18f, 0f);

            // 거절 버튼
            var rejGo = UIStyleKit.CreateElevatedCard("RejectBtn", _offerCard.transform, _roundedSprite, new Color(0.28f, 0.32f, 0.38f, 0.98f), new Color(0.60f, 0.66f, 0.74f, 0.8f), _config.uiShadowColor, out Image rejBg, out _);
            var rjr = rejGo.GetComponent<RectTransform>();
            rjr.anchorMin = new Vector2(0.05f, 0.06f);
            rjr.anchorMax = new Vector2(0.38f, 0.25f);
            rjr.offsetMin = Vector2.zero;
            rjr.offsetMax = Vector2.zero;
            var rejBtn = rejGo.AddComponent<Button>();
            rejBtn.targetGraphic = rejBg;
            rejBtn.onClick.AddListener(RejectPendingOffer);
            rejGo.AddComponent<UIButtonJuice>();
            var rejTxt = UIStyleKit.CreateText("Txt", rejGo.transform, 16, FontStyle.Bold, Color.white, TextAnchor.MiddleCenter);
            rejTxt.text = "거절 [X]";
            UIStyleKit.StretchFull(rejTxt.GetComponent<RectTransform>());

            // 수락 버튼 (배민 민트)
            var accGo = UIStyleKit.CreateElevatedCard("AcceptBtn", _offerCard.transform, _roundedSprite, new Color(0.14f, 0.78f, 0.74f, 1f), Color.white, _config.uiShadowColor, out Image accBg, out _);
            var acr = accGo.GetComponent<RectTransform>();
            acr.anchorMin = new Vector2(0.42f, 0.06f);
            acr.anchorMax = new Vector2(0.95f, 0.25f);
            acr.offsetMin = Vector2.zero;
            acr.offsetMax = Vector2.zero;
            var accBtn = accGo.AddComponent<Button>();
            accBtn.targetGraphic = accBg;
            accBtn.onClick.AddListener(AcceptPendingOffer);
            accGo.AddComponent<UIButtonJuice>();
            var accTxt = UIStyleKit.CreateText("Txt", accGo.transform, 18, FontStyle.Bold, Color.white, TextAnchor.MiddleCenter);
            accTxt.text = "배차 수락 [E]";
            UIStyleKit.StretchFull(accTxt.GetComponent<RectTransform>());

            _offerCard.SetActive(false);

            // 3) 진행 중 배차 상태 배너 (하단 힌트 바 위)
            _activeBanner = UIStyleKit.CreateElevatedCard(
                "ActiveOrderBanner", go.transform, _roundedSprite,
                new Color(0.10f, 0.26f, 0.28f, 0.94f),
                new Color(0.24f, 0.92f, 0.86f, 0.95f),
                _config.uiShadowColor, out _, out _);
            var abr = _activeBanner.GetComponent<RectTransform>();
            abr.anchorMin = new Vector2(0.5f, 0f);
            abr.anchorMax = new Vector2(0.5f, 0f);
            abr.pivot = new Vector2(0.5f, 0f);
            abr.anchoredPosition = new Vector2(0f, 158f);
            abr.sizeDelta = new Vector2(780f, 52f);
            _activeBannerText = UIStyleKit.CreateText("ActiveOrderTxt", _activeBanner.transform, 15, FontStyle.Bold, Color.white, TextAnchor.UpperCenter);
            var abtr = _activeBannerText.GetComponent<RectTransform>();
            abtr.anchorMin = new Vector2(0f, 0.34f);
            abtr.anchorMax = new Vector2(1f, 0.94f);
            abtr.offsetMin = new Vector2(14f, 0f);
            abtr.offsetMax = new Vector2(-14f, 0f);

            var tempBg = new GameObject("TempBarBg");
            tempBg.transform.SetParent(_activeBanner.transform, false);
            var tempBgImg = tempBg.AddComponent<Image>();
            tempBgImg.sprite = _roundedSprite;
            tempBgImg.type = Image.Type.Sliced;
            tempBgImg.color = new Color(0.08f, 0.14f, 0.18f, 1f);
            var tgr = tempBg.GetComponent<RectTransform>();
            tgr.anchorMin = new Vector2(0.04f, 0.12f);
            tgr.anchorMax = new Vector2(0.96f, 0.30f);
            tgr.offsetMin = Vector2.zero;
            tgr.offsetMax = Vector2.zero;

            var tempFillGo = new GameObject("TempBarFill");
            tempFillGo.transform.SetParent(tempBg.transform, false);
            _tempBarFill = tempFillGo.AddComponent<Image>();
            _tempBarFill.sprite = ProceduralVisuals.CreateRoundedSprite(64, 32, 8);
            _tempBarFill.type = Image.Type.Filled;
            _tempBarFill.fillMethod = Image.FillMethod.Horizontal;
            _tempBarFill.color = new Color(1f, 0.64f, 0.16f, 1f);
            UIStyleKit.StretchFull(tempFillGo.GetComponent<RectTransform>());
            _activeBanner.SetActive(false);

            // 4) 네이버 지도 스타일 실시간 미니맵 (좌측 중하단)
            var mmCard = UIStyleKit.CreateElevatedCard(
                "NaverMinimapCard", go.transform, _roundedSprite,
                new Color(0.10f, 0.14f, 0.20f, 0.92f),
                new Color(0.24f, 0.86f, 0.78f, 0.90f),
                _config.uiShadowColor, out _, out _);
            var mmr = mmCard.GetComponent<RectTransform>();
            mmr.anchorMin = new Vector2(0f, 0f);
            mmr.anchorMax = new Vector2(0f, 0f);
            mmr.pivot = new Vector2(0f, 0f);
            mmr.anchoredPosition = new Vector2(20f, 155f);
            mmr.sizeDelta = new Vector2(186f, 156f);

            var mmTitle = UIStyleKit.CreateText("MMTitle", mmCard.transform, 12, FontStyle.Bold, new Color(0.75f, 0.96f, 0.92f, 1f), TextAnchor.MiddleCenter);
            var mmtr = mmTitle.GetComponent<RectTransform>();
            mmtr.anchorMin = new Vector2(0f, 0.82f);
            mmtr.anchorMax = new Vector2(1f, 0.98f);
            mmtr.offsetMin = Vector2.zero;
            mmtr.offsetMax = Vector2.zero;
            mmTitle.text = "마포구 실시간 지도";

            var areaGo = new GameObject("MapArea");
            areaGo.transform.SetParent(mmCard.transform, false);
            var areaImg = areaGo.AddComponent<Image>();
            areaImg.color = new Color(0.18f, 0.24f, 0.28f, 1f);
            _minimapArea = areaGo.GetComponent<RectTransform>();
            _minimapArea.anchorMin = new Vector2(0.06f, 0.08f);
            _minimapArea.anchorMax = new Vector2(0.94f, 0.80f);
            _minimapArea.offsetMin = Vector2.zero;
            _minimapArea.offsetMax = Vector2.zero;

            Sprite dotSpr = ProceduralVisuals.CreateRoundedSprite(32, 32, 16);
            if (_map != null)
            {
                Bounds b = _map.MapBounds;
                float spanX = Mathf.Max(1f, b.size.x);
                float spanZ = Mathf.Max(1f, b.size.z);
                for (int i = 0; i < _map.Shops.Count; i++)
                {
                    var sDot = new GameObject($"ShopDot_{i}");
                    sDot.transform.SetParent(_minimapArea, false);
                    var sImg = sDot.AddComponent<Image>();
                    sImg.sprite = dotSpr;
                    sImg.color = new Color(0.24f, 0.90f, 0.80f, 0.92f);
                    var sRect = sDot.GetComponent<RectTransform>();
                    sRect.sizeDelta = new Vector2(8f, 8f);
                    Vector3 sp = _map.Shops[i].RoadAnchorPosition;
                    float nx = Mathf.Clamp((sp.x - b.min.x) / spanX, 0.05f, 0.95f);
                    float ny = Mathf.Clamp((sp.z - b.min.z) / spanZ, 0.05f, 0.95f);
                    sRect.anchoredPosition = new Vector2((nx - 0.5f) * 160f, (ny - 0.5f) * 110f);
                    _minimapShopDots.Add(sRect);
                }
            }

            var tDot = new GameObject("TargetDot");
            tDot.transform.SetParent(_minimapArea, false);
            var tImg = tDot.AddComponent<Image>();
            tImg.sprite = dotSpr;
            tImg.color = new Color(1f, 0.30f, 0.28f, 1f);
            _minimapTargetDot = tDot.GetComponent<RectTransform>();
            _minimapTargetDot.sizeDelta = new Vector2(12f, 12f);
            tDot.SetActive(false);

            var pDot = new GameObject("PlayerDot");
            pDot.transform.SetParent(_minimapArea, false);
            var pImg = pDot.AddComponent<Image>();
            pImg.sprite = dotSpr;
            pImg.color = new Color(1f, 0.86f, 0.16f, 1f);
            _minimapPlayerDot = pDot.GetComponent<RectTransform>();
            _minimapPlayerDot.sizeDelta = new Vector2(11f, 11f);
        }
    }
}
