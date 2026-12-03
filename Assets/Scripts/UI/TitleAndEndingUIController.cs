using System.Collections;
using OneSecondDelivery.Core;
using OneSecondDelivery.Interaction;
using OneSecondDelivery.Map;
using UnityEngine;
using UnityEngine.UI;

namespace OneSecondDelivery.UI
{
    /// <summary>
    /// 라이브 배경 데모 위 타이틀 스크린, 14.5초 시네마틱 타임랩스 엔딩 자막, S+ 등급 최종 성과 카드를 관리한다.
    /// </summary>
    public sealed class TitleAndEndingUIController : MonoBehaviour
    {
        private GameConfig _config;
        private Sprite _roundedSprite;

        private GameObject _titleCanvasObj;
        private Button _continueBtn;
        private Text _fastModeToggleText;

        private GameObject _endingCanvasObj;
        private GameObject _cinematicBarsRoot;
        private GameObject _summaryBackdrop;
        private GameObject _summaryCard;
        private Text _summaryStatsText;

        private bool _waitingTimelapseFinish;

        public void Initialize(GameConfig config)
        {
            _config = config;
            _roundedSprite = ProceduralVisuals.CreateRoundedSprite(96, 64, 20);

            BuildTitleUI();
            BuildEndingUI();

            if (GameManager.Instance != null)
            {
                GameManager.Instance.OnEndingTriggered += HandleEndingTriggered;
                GameManager.Instance.OnGameReset += HandleGameReset;
            }

            RefreshTitleButtons();
            // WebGL은 IndexedDB 마운트가 비동기라 첫 프레임에는 파일이 없어 보일 수 있다.
            // 몇 프레임에 걸쳐 '이어서 배달하기' 노출 여부를 다시 확인한다(A1 해결안 ③).
            StartCoroutine(RecheckSaveFileRoutine());
        }

        private IEnumerator RecheckSaveFileRoutine()
        {
            for (int i = 0; i < 5; i++)
            {
                yield return null;
                RefreshTitleButtons();
            }
        }

        private void OnDestroy()
        {
            if (GameManager.Instance != null)
            {
                GameManager.Instance.OnEndingTriggered -= HandleEndingTriggered;
                GameManager.Instance.OnGameReset -= HandleGameReset;
            }
        }

        private void StartNewGameFromTitle()
        {
            bool fast = GameManager.Instance != null && GameManager.Instance.IsFastMode;
            WorldPhaseMapController.Instance?.ResetToInitialState();
            GameManager.Instance?.ResetRuntimeState(keepTitleOpen: false);
            GameManager.Instance?.SetFastMode(fast);
            if (_titleCanvasObj != null) _titleCanvasObj.SetActive(false);
        }

        private void Update()
        {
            if (_titleCanvasObj != null && _titleCanvasObj.activeSelf &&
                (InputAdapter.GetKeyDown(KeyCode.Return) || InputAdapter.GetKeyDown(KeyCode.KeypadEnter)))
            {
                StartNewGameFromTitle();
            }

            if (_waitingTimelapseFinish && CameraRigController.Instance != null && !CameraRigController.Instance.IsTimelapsePlaying)
            {
                _waitingTimelapseFinish = false;
                ShowSummaryCard();
            }
        }

        private void HandleGameReset()
        {
            if (_endingCanvasObj != null) _endingCanvasObj.SetActive(false);
            if (_titleCanvasObj != null) _titleCanvasObj.SetActive(GameManager.Instance.IsTitleOpen);
            RefreshTitleButtons();
        }

        private void HandleEndingTriggered()
        {
            if (_endingCanvasObj == null) return;
            _endingCanvasObj.SetActive(true);
            _cinematicBarsRoot.SetActive(true);
            if (_summaryBackdrop != null) _summaryBackdrop.SetActive(false);
            _summaryCard.SetActive(false);
            _waitingTimelapseFinish = true;
        }

        private void ShowSummaryCard()
        {
            if (_cinematicBarsRoot != null) _cinematicBarsRoot.SetActive(false);
            if (_summaryBackdrop != null) _summaryBackdrop.SetActive(true);
            if (_summaryCard != null) _summaryCard.SetActive(true);

            GameManager gm = GameManager.Instance;
            if (gm != null && _summaryStatsText != null)
            {
                _summaryStatsText.text =
                    $"• 총 플레이 시간:   {NumberFormatter.FormatTime(gm.ElapsedPlayTime)}\n" +
                    $"• 총 완료 배달 수:   {gm.TotalDeliveries:N0} 건\n" +
                    $"• 총 누적 수익:   {NumberFormatter.FormatMoney(gm.TotalEarned)}\n" +
                    $"• 최대 연속 콤보:   x{gm.MaxCombo}\n" +
                    $"• 최종 운송수단:   궤도 로켓 (전 세계 1초 배송 달성!)";
            }
        }

        private void RefreshTitleButtons()
        {
            if (_continueBtn != null)
            {
                _continueBtn.gameObject.SetActive(SaveLoadManager.HasSaveFile());
            }

            if (_fastModeToggleText != null && GameManager.Instance != null)
            {
                _fastModeToggleText.text = GameManager.Instance.IsFastMode
                    ? "빠른 체험 모드 (3배속): ON"
                    : "빠른 체험 모드 (3배속): OFF";
            }
        }

        private void BuildTitleUI()
        {
            _titleCanvasObj = new GameObject("TitleCanvas");
            _titleCanvasObj.transform.SetParent(transform, false);
            var canvas = _titleCanvasObj.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 90;

            var scaler = _titleCanvasObj.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            _titleCanvasObj.AddComponent<GraphicRaycaster>();

            var dim = new GameObject("Backdrop");
            dim.transform.SetParent(_titleCanvasObj.transform, false);
            var dimImg = dim.AddComponent<Image>();
            dimImg.color = new Color(0.05f, 0.09f, 0.16f, 0.24f);
            UIStyleKit.StretchFull(dim.GetComponent<RectTransform>());

            var card = UIStyleKit.CreateElevatedCard("TitleCard", _titleCanvasObj.transform, _roundedSprite, new Color(0.11f, 0.16f, 0.28f, 0.93f), new Color(1f, 0.84f, 0.25f, 0.92f), _config.uiShadowColor, out _, out _);
            var r = card.GetComponent<RectTransform>();
            r.anchorMin = new Vector2(0.5f, 0.5f);
            r.anchorMax = new Vector2(0.5f, 0.5f);
            r.sizeDelta = new Vector2(640f, 470f);

            var emblem = UIStyleKit.CreateIconImage("RocketEmblem", card.transform, SkillIconKind.Rocket, _config.mintPrimaryColor);
            var er = emblem.GetComponent<RectTransform>();
            er.anchorMin = new Vector2(0.5f, 1f);
            er.anchorMax = new Vector2(0.5f, 1f);
            er.pivot = new Vector2(0.5f, 1f);
            er.anchoredPosition = new Vector2(0f, -24f);
            er.sizeDelta = new Vector2(46f, 46f);

            var badge = new GameObject("Badge");
            badge.transform.SetParent(card.transform, false);
            var bImg = badge.AddComponent<Image>();
            bImg.sprite = _roundedSprite;
            bImg.type = Image.Type.Sliced;
            bImg.color = _config.mintPrimaryColor;
            var br = badge.GetComponent<RectTransform>();
            br.anchorMin = new Vector2(0.5f, 1f);
            br.anchorMax = new Vector2(0.5f, 1f);
            br.pivot = new Vector2(0.5f, 1f);
            br.anchoredPosition = new Vector2(0f, -78f);
            br.sizeDelta = new Vector2(300f, 28f);
            var bTxt = UIStyleKit.CreateText("Txt", badge.transform, 13, FontStyle.Bold, Color.white, TextAnchor.MiddleCenter);
            bTxt.text = "SEAMLESS ZOOM-OUT INCREMENTAL";
            UIStyleKit.StretchFull(bTxt.GetComponent<RectTransform>());

            var title = UIStyleKit.CreateText("MainTitle", card.transform, 46, FontStyle.Bold, Color.white, TextAnchor.MiddleCenter);
            title.text = "1-SECOND DELIVERY";
            var tr = title.GetComponent<RectTransform>();
            tr.anchorMin = new Vector2(0f, 0.56f);
            tr.anchorMax = new Vector2(1f, 0.76f);
            tr.offsetMin = Vector2.zero;
            tr.offsetMax = Vector2.zero;

            var sub = UIStyleKit.CreateText("Sub", card.transform, 17, FontStyle.Normal, _config.uiTextSecondary, TextAnchor.MiddleCenter);
            sub.text = "동네 골목 도보 배달 1건에서 시작해\n전 세계 1초 궤도 배송으로 확장되는 물류 제국";
            var sr = sub.GetComponent<RectTransform>();
            sr.anchorMin = new Vector2(0.08f, 0.40f);
            sr.anchorMax = new Vector2(0.92f, 0.58f);
            sr.offsetMin = Vector2.zero;
            sr.offsetMax = Vector2.zero;

            // 이어하기
            // 배경과 구분되도록 밝은 블루 + 흰 테두리(A1/B3: 존재를 알아보지 못하던 버튼)
            var contGo = UIStyleKit.CreateElevatedCard("ContinueBtn", card.transform, _roundedSprite, new Color(0.17f, 0.55f, 0.95f, 1f), new Color(1f, 1f, 1f, 0.85f), _config.uiShadowColor, out Image contBody, out _);
            var cr = contGo.GetComponent<RectTransform>();
            cr.anchorMin = new Vector2(0.14f, 0f);
            cr.anchorMax = new Vector2(0.86f, 0f);
            cr.pivot = new Vector2(0.5f, 0f);
            cr.anchoredPosition = new Vector2(0f, 150f);
            cr.sizeDelta = new Vector2(0f, 48f);
            _continueBtn = contGo.AddComponent<Button>();
            _continueBtn.targetGraphic = contBody;
            contGo.AddComponent<UIButtonJuice>();
            _continueBtn.onClick.AddListener(() =>
            {
                if (GameManager.Instance != null && GameManager.Instance.LoadSavedGame())
                {
                    _titleCanvasObj.SetActive(false);
                }
            });
            var contTxt = UIStyleKit.CreateText("Txt", contGo.transform, 18, FontStyle.Bold, Color.white, TextAnchor.MiddleCenter);
            contTxt.text = "▶ 이어서 배달하기";
            UIStyleKit.StretchFull(contTxt.GetComponent<RectTransform>());

            // 새 게임 시작 (대형 START 버튼)
            var startGo = UIStyleKit.CreateElevatedCard("NewGameBtn", card.transform, _roundedSprite, new Color(0.14f, 0.80f, 0.74f, 1f), Color.white, _config.uiShadowColor, out Image startBody, out _);
            var str = startGo.GetComponent<RectTransform>();
            str.anchorMin = new Vector2(0.14f, 0f);
            str.anchorMax = new Vector2(0.86f, 0f);
            str.pivot = new Vector2(0.5f, 0f);
            str.anchoredPosition = new Vector2(0f, 84f);
            str.sizeDelta = new Vector2(0f, 60f);
            var startBtn = startGo.AddComponent<Button>();
            startBody.raycastTarget = true;
            startBtn.targetGraphic = startBody;
            startBtn.interactable = true;
            startGo.AddComponent<UIButtonJuice>();
            startBtn.onClick.AddListener(StartNewGameFromTitle);
            var stTxt = UIStyleKit.CreateText("Txt", startGo.transform, 24, FontStyle.Bold, Color.white, TextAnchor.MiddleCenter);
            stTxt.text = "▶  START";
            UIStyleKit.StretchFull(stTxt.GetComponent<RectTransform>());

            // 빠른 체험 모드 토글
            var fastGo = UIStyleKit.CreateElevatedCard("FastModeBtn", card.transform, _roundedSprite, _config.uiGlassCard, _config.uiBorderLight, new Color(0, 0, 0, 0.25f), out Image fastBody, out _);
            var fr = fastGo.GetComponent<RectTransform>();
            fr.anchorMin = new Vector2(0.20f, 0f);
            fr.anchorMax = new Vector2(0.80f, 0f);
            fr.pivot = new Vector2(0.5f, 0f);
            fr.anchoredPosition = new Vector2(0f, 28f);
            fr.sizeDelta = new Vector2(0f, 42f);
            var fastBtn = fastGo.AddComponent<Button>();
            fastBtn.targetGraphic = fastBody;
            fastGo.AddComponent<UIButtonJuice>();
            fastBtn.onClick.AddListener(() =>
            {
                if (GameManager.Instance != null)
                {
                    GameManager.Instance.SetFastMode(!GameManager.Instance.IsFastMode);
                    RefreshTitleButtons();
                }
            });
            _fastModeToggleText = UIStyleKit.CreateText("Txt", fastGo.transform, 15, FontStyle.Bold, new Color(0.88f, 0.92f, 0.97f, 1f), TextAnchor.MiddleCenter);
            UIStyleKit.StretchFull(_fastModeToggleText.GetComponent<RectTransform>());
        }

        private void BuildEndingUI()
        {
            _endingCanvasObj = new GameObject("EndingCanvas");
            _endingCanvasObj.transform.SetParent(transform, false);
            var canvas = _endingCanvasObj.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 95;

            var scaler = _endingCanvasObj.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            _endingCanvasObj.AddComponent<GraphicRaycaster>();

            _cinematicBarsRoot = new GameObject("CinematicBars");
            _cinematicBarsRoot.transform.SetParent(_endingCanvasObj.transform, false);
            UIStyleKit.StretchFull(_cinematicBarsRoot.AddComponent<RectTransform>());

            var topBar = new GameObject("TopBar");
            topBar.transform.SetParent(_cinematicBarsRoot.transform, false);
            topBar.AddComponent<Image>().color = Color.black;
            var tbr = topBar.GetComponent<RectTransform>();
            tbr.anchorMin = new Vector2(0f, 1f);
            tbr.anchorMax = new Vector2(1f, 1f);
            tbr.pivot = new Vector2(0.5f, 1f);
            tbr.sizeDelta = new Vector2(0f, 95f);

            var botBar = new GameObject("BottomBar");
            botBar.transform.SetParent(_cinematicBarsRoot.transform, false);
            botBar.AddComponent<Image>().color = Color.black;
            var bbr = botBar.GetComponent<RectTransform>();
            bbr.anchorMin = new Vector2(0f, 0f);
            bbr.anchorMax = new Vector2(1f, 0f);
            bbr.pivot = new Vector2(0.5f, 0f);
            bbr.sizeDelta = new Vector2(0f, 120f);

            var sub = UIStyleKit.CreateText("CinematicSubtitle", botBar.transform, 24, FontStyle.Bold, _config.phase4GoldColor, TextAnchor.MiddleCenter);
            sub.text = "★ 전 세계 1초 배송 프로젝트 가동 — 동네 골목에서 지구 전역을 잇는 물류 제국 타임랩스";
            UIStyleKit.StretchFull(sub.GetComponent<RectTransform>());

            _summaryBackdrop = new GameObject("SummaryBackdrop");
            _summaryBackdrop.transform.SetParent(_endingCanvasObj.transform, false);
            var bdImg = _summaryBackdrop.AddComponent<Image>();
            bdImg.color = new Color(0.05f, 0.08f, 0.13f, 0.45f);
            UIStyleKit.StretchFull(_summaryBackdrop.GetComponent<RectTransform>());
            _summaryBackdrop.SetActive(false);

            _summaryCard = UIStyleKit.CreateElevatedCard("EndingSummaryCard", _endingCanvasObj.transform, _roundedSprite, _config.uiGlassDark, _config.phase4GoldColor, _config.uiShadowColor, out _, out _);
            var sr = _summaryCard.GetComponent<RectTransform>();
            sr.anchorMin = new Vector2(0.5f, 0.5f);
            sr.anchorMax = new Vector2(0.5f, 0.5f);
            sr.sizeDelta = new Vector2(660f, 470f);

            var rankBadge = new GameObject("RankBadge");
            rankBadge.transform.SetParent(_summaryCard.transform, false);
            var rImg = rankBadge.AddComponent<Image>();
            rImg.sprite = _roundedSprite;
            rImg.type = Image.Type.Sliced;
            rImg.color = _config.phase4GoldColor;
            var rbr = rankBadge.GetComponent<RectTransform>();
            rbr.anchorMin = new Vector2(0.5f, 1f);
            rbr.anchorMax = new Vector2(0.5f, 1f);
            rbr.pivot = new Vector2(0.5f, 1f);
            rbr.anchoredPosition = new Vector2(0f, -26f);
            rbr.sizeDelta = new Vector2(320f, 32f);
            var rTxt = UIStyleKit.CreateText("Txt", rankBadge.transform, 14, FontStyle.Bold, _config.charcoalColor, TextAnchor.MiddleCenter);
            rTxt.text = "RANK S+ · GLOBAL LOGISTICS TYCOON";
            UIStyleKit.StretchFull(rTxt.GetComponent<RectTransform>());

            var eTitle = UIStyleKit.CreateText("Title", _summaryCard.transform, 34, FontStyle.Bold, Color.white, TextAnchor.MiddleCenter);
            eTitle.text = "전 세계 1초 배송 달성!";
            var etr = eTitle.GetComponent<RectTransform>();
            etr.anchorMin = new Vector2(0f, 0.72f);
            etr.anchorMax = new Vector2(1f, 0.88f);
            etr.offsetMin = Vector2.zero;
            etr.offsetMax = Vector2.zero;

            _summaryStatsText = UIStyleKit.CreateText("Stats", _summaryCard.transform, 19, FontStyle.Normal, Color.white, TextAnchor.UpperLeft);
            var ssr = _summaryStatsText.GetComponent<RectTransform>();
            ssr.anchorMin = new Vector2(0.10f, 0.25f);
            ssr.anchorMax = new Vector2(0.90f, 0.70f);
            ssr.offsetMin = Vector2.zero;
            ssr.offsetMax = Vector2.zero;

            var sandboxGo = UIStyleKit.CreateElevatedCard("SandboxBtn", _summaryCard.transform, _roundedSprite, _config.mintPrimaryColor, new Color(1f, 1f, 1f, 0.28f), _config.uiShadowColor, out Image sbBody, out _);
            var sbr = sandboxGo.GetComponent<RectTransform>();
            sbr.anchorMin = new Vector2(0.10f, 0f);
            sbr.anchorMax = new Vector2(0.48f, 0f);
            sbr.pivot = new Vector2(0.5f, 0f);
            sbr.anchoredPosition = new Vector2(0f, 28f);
            sbr.sizeDelta = new Vector2(0f, 52f);
            var sbBtn = sandboxGo.AddComponent<Button>();
            sbBtn.targetGraphic = sbBody;
            sandboxGo.AddComponent<UIButtonJuice>();
            sbBtn.onClick.AddListener(() => _endingCanvasObj.SetActive(false));
            var sbTxt = UIStyleKit.CreateText("Txt", sandboxGo.transform, 17, FontStyle.Bold, Color.white, TextAnchor.MiddleCenter);
            sbTxt.text = "샌드박스 계속하기";
            UIStyleKit.StretchFull(sbTxt.GetComponent<RectTransform>());

            var newGo = UIStyleKit.CreateElevatedCard("ReplayBtn", _summaryCard.transform, _roundedSprite, _config.phase4BlueColor, new Color(1f, 1f, 1f, 0.28f), _config.uiShadowColor, out Image nbBody, out _);
            var nbr = newGo.GetComponent<RectTransform>();
            nbr.anchorMin = new Vector2(0.52f, 0f);
            nbr.anchorMax = new Vector2(0.90f, 0f);
            nbr.pivot = new Vector2(0.5f, 0f);
            nbr.anchoredPosition = new Vector2(0f, 28f);
            nbr.sizeDelta = new Vector2(0f, 52f);
            var nbBtn = newGo.AddComponent<Button>();
            nbBtn.targetGraphic = nbBody;
            newGo.AddComponent<UIButtonJuice>();
            nbBtn.onClick.AddListener(() =>
            {
                SaveLoadManager.DeleteSave();
                WorldPhaseMapController.Instance?.ResetToInitialState();
                GameManager.Instance?.ResetRuntimeState(keepTitleOpen: true);
            });
            var nbTxt = UIStyleKit.CreateText("Txt", newGo.transform, 17, FontStyle.Bold, Color.white, TextAnchor.MiddleCenter);
            nbTxt.text = "처음부터 다시하기";
            UIStyleKit.StretchFull(nbTxt.GetComponent<RectTransform>());

            _endingCanvasObj.SetActive(false);
        }
    }
}
