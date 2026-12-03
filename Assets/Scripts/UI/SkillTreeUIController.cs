using System;
using System.Collections.Generic;
using OneSecondDelivery.Core;
using OneSecondDelivery.Visuals;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace OneSecondDelivery.UI
{
    public sealed class SkillGraphViewportHandler : MonoBehaviour, IDragHandler, IScrollHandler
    {
        public RectTransform GraphContainer;
        public float MinZoom = 0.55f;
        public float MaxZoom = 1.45f;

        public void OnDrag(PointerEventData eventData)
        {
            if (GraphContainer == null) return;
            GraphContainer.anchoredPosition += eventData.delta;
        }

        public void OnScroll(PointerEventData eventData)
        {
            if (GraphContainer == null) return;
            float nextScale = Mathf.Clamp(GraphContainer.localScale.x + eventData.scrollDelta.y * 0.08f, MinZoom, MaxZoom);
            GraphContainer.localScale = Vector3.one * nextScale;
        }
    }

    public sealed class SkillNodeHoverRelay : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        public SkillId SkillId;
        public Action<SkillId> OnHoverEnter;
        public Action OnHoverExit;

        public void OnPointerEnter(PointerEventData eventData) => OnHoverEnter?.Invoke(SkillId);
        public void OnPointerExit(PointerEventData eventData) => OnHoverExit?.Invoke();
    }

    /// <summary>
    /// 리뉴얼된 인터랙티브 69노드 스킬 트리 UI:
    /// 도트 그리드 배경, 5개 브랜치 구역 라벨, 프로시저럴 아이콘, 레벨 프로그레스 바, 드롭 섀도우, 호버 툴팁을 제공한다.
    /// </summary>
    public sealed class SkillTreeUIController : MonoBehaviour
    {
        private sealed class NodeView
        {
            public SkillDefinition Def;
            public Button Button;
            public UIButtonJuice Juice;
            public Image BorderBg;
            public Image InnerBg;
            public Image IconBg;
            public Image IconImg;
            public Image LevelFill;
            public Text TitleText;
            public Text CostText;
            public Text LevelText;
        }

        private sealed class EdgeView
        {
            public SkillId PrereqId;
            public SkillId ChildId;
            public Image LineImage;
        }

        private readonly Dictionary<SkillId, NodeView> _nodeViews = new Dictionary<SkillId, NodeView>();
        private readonly List<EdgeView> _edges = new List<EdgeView>();

        private GameConfig _config;
        private GameObject _rootCanvasObj;
        private RectTransform _graphContainer;
        private Sprite _roundedSprite;
        private Text _headerMoneyText;

        // 툴팁 패널
        private GameObject _tooltipPanel;
        private Image _tipIcon;
        private Text _tipTagText;
        private Text _tipTitleText;
        private Text _tipDescText;
        private Text _tipCostText;
        private SkillId? _hoveredSkill;

        // 구매 2단계 확인 & 자동 fit
        private SkillId? _armedSkill;
        private float _armedUntil;
        private float _fitScale = 0.92f;

        public void Initialize(GameConfig config)
        {
            _config = config;
            _roundedSprite = ProceduralVisuals.CreateRoundedSprite(96, 64, 18);
            BuildUI();

            if (GameManager.Instance != null)
            {
                GameManager.Instance.OnSkillTreeToggled += HandleToggled;
                GameManager.Instance.OnStatsChanged += RefreshAll;
                GameManager.Instance.OnSkillPurchased += HandleSkillPurchased;
            }

            _rootCanvasObj.SetActive(false);
        }

        private void OnDestroy()
        {
            if (GameManager.Instance != null)
            {
                GameManager.Instance.OnSkillTreeToggled -= HandleToggled;
                GameManager.Instance.OnStatsChanged -= RefreshAll;
                GameManager.Instance.OnSkillPurchased -= HandleSkillPurchased;
            }
        }

        private void Update()
        {
            if (GameManager.Instance == null || GameManager.Instance.IsTitleOpen || GameManager.Instance.IsEndingPlaying)
            {
                return;
            }

            if (InputAdapter.GetKeyDown(KeyCode.Tab))
            {
                GameManager.Instance.SetSkillTreeOpen(!GameManager.Instance.IsSkillTreeOpen);
            }
            else if (GameManager.Instance.IsSkillTreeOpen && InputAdapter.GetKeyDown(KeyCode.Escape))
            {
                GameManager.Instance.SetSkillTreeOpen(false);
            }

            if (_rootCanvasObj != null && _rootCanvasObj.activeSelf)
            {
                PulseAffordableNodes();
                if (_tooltipPanel != null && _tooltipPanel.activeSelf) FollowCursor();

                if (_armedSkill.HasValue && Time.unscaledTime > _armedUntil)
                {
                    _armedSkill = null;
                    RefreshAll();
                }
            }
        }

        private void HandleToggled(bool open)
        {
            if (_rootCanvasObj == null) return;
            _rootCanvasObj.SetActive(open);
            if (open)
            {
                FitToViewport();
                CenterOnRecommendedRegion();
                RefreshAll();
            }
            else
            {
                HideTooltip();
            }
        }

        private void HandleSkillPurchased(SkillId id, int level)
        {
            RefreshAll();
            if (_hoveredSkill == id) ShowTooltip(id);
        }

        /// <summary>
        /// 뷰포트 대비 트리 전체가 화면에 들어오는 배율을 계산한다.
        /// (B7: 열자마자 노드가 사방으로 잘리던 문제)
        /// </summary>
        private void FitToViewport()
        {
            if (_graphContainer == null || _rootCanvasObj == null) return;

            var canvasRect = _rootCanvasObj.transform as RectTransform;
            float viewW = canvasRect != null ? canvasRect.rect.width : 1920f;
            float viewH = canvasRect != null ? canvasRect.rect.height : 1080f;

            // 헤더(74) 아래 영역만 사용한다.
            float usableW = Mathf.Max(320f, viewW - 48f);
            float usableH = Mathf.Max(320f, viewH - 74f - 148f);

            // 노드 실제 분포: x -960..960, y -640..1080 (+ 노드 카드 여백)
            const float graphW = 2200f;
            const float graphH = 1900f;

            float fit = Mathf.Min(usableW / graphW, usableH / graphH);
            // 너무 작아지면 글자를 읽을 수 없으므로 하한을 둔다(대신 '전체 보기' 버튼으로 정확히 맞춤).
            _fitScale = Mathf.Clamp(fit, 0.52f, 1.05f);
        }

        private void ShowWholeTree()
        {
            FitToViewport();
            if (_graphContainer == null) return;
            _graphContainer.localScale = Vector3.one * _fitScale;
            // 노드 무게중심(y -640..1080 → 중앙 220)으로 이동
            _graphContainer.anchoredPosition = new Vector2(0f, 220f * _fitScale - 40f);
            HideTooltip();
        }

        private void CenterOnRecommendedRegion()
        {
            if (_graphContainer == null || GameManager.Instance == null) return;
            // 기본 열기 시 글자가 뭉개지지 않도록 또렷한 1.02배 확대 상태로 표시
            float readScale = 1.02f;
            float targetY = GameManager.Instance.HighestUnlockedPhase switch
            {
                GamePhase.Neighborhood => 320f,
                GamePhase.City => 40f,
                GamePhase.Metro => -220f,
                GamePhase.National => -280f,
                GamePhase.Continental => -520f,
                _ => -560f
            };
            _graphContainer.localScale = Vector3.one * readScale;
            _graphContainer.anchoredPosition = new Vector2(0f, -targetY * readScale - 30f);
            return;
            float scale = Mathf.Max(_fitScale, 0.62f);
            _graphContainer.anchoredPosition = new Vector2(0f, targetY * scale);
            _graphContainer.localScale = Vector3.one * scale;
        }

        /// <summary>툴팁이 커서를 따라다니되 화면 밖으로 나가지 않게 클램프한다(B8).</summary>
        private void FollowCursor()
        {
            if (_tooltipPanel == null || _rootCanvasObj == null) return;
            var canvasRect = _rootCanvasObj.transform as RectTransform;
            if (canvasRect == null) return;

            Vector2 screen = InputAdapter.GetMouseScreenPosition();
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRect, screen, null, out Vector2 local)) return;

            Rect cr = canvasRect.rect;
            var tipRect = _tooltipPanel.GetComponent<RectTransform>();
            Vector2 size = tipRect.rect.size;

            float x = local.x + 22f;
            float y = local.y - 22f;
            float maxX = cr.xMax - size.x - 10f;
            float minX = cr.xMin + 10f;
            float maxY = cr.yMax - 10f;
            float minY = cr.yMin + size.y + 10f;

            if (x > maxX) x = local.x - size.x - 22f;
            x = Mathf.Clamp(x, minX, Mathf.Max(minX, maxX));
            y = Mathf.Clamp(y, minY, Mathf.Max(minY, maxY));

            tipRect.anchoredPosition = new Vector2(x, y);
        }

        private void RefreshAll()
        {
            GameManager gm = GameManager.Instance;
            if (gm == null || _config == null) return;

            if (_headerMoneyText != null)
            {
                _headerMoneyText.text = $"보유 자금: {NumberFormatter.FormatMoney(gm.Money)}";
            }

            foreach (var kv in _nodeViews)
            {
                NodeView view = kv.Value;
                SkillDefinition def = view.Def;
                int lvl = gm.GetSkillLevel(def.Id);
                bool maxed = gm.IsSkillMaxed(def.Id);
                bool prereqOk = gm.ArePrerequisitesMet(def.Id);
                bool canBuy = gm.CanPurchaseSkill(def.Id);
                Color branchColor = GetBranchColor(def);

                bool phaseOk = (int)gm.HighestUnlockedPhase >= (int)def.RequiredPhase;
                string lockLabel = !phaseOk
                    ? $"{GameManager.GetPhaseLabel(def.RequiredPhase)} 필요"
                    : "선행: " + BuildMissingPrerequisiteLabel(gm, def);
                view.LevelText.text = maxed ? "MAX" : $"{lvl}/{def.MaxLevel}";
                bool armed = _armedSkill.HasValue && _armedSkill.Value == def.Id && Time.unscaledTime <= _armedUntil;
                view.CostText.text = maxed
                    ? "완료"
                    : (armed ? "한 번 더 클릭!" : (prereqOk ? NumberFormatter.FormatMoney(gm.GetSkillCost(def.Id)) : lockLabel));
                view.LevelFill.fillAmount = (float)lvl / def.MaxLevel;
                view.LevelFill.color = branchColor;
                view.Button.interactable = canBuy;

                if (maxed)
                {
                    view.BorderBg.color = branchColor;
                    view.InnerBg.color = Color.Lerp(branchColor, new Color(0.08f, 0.11f, 0.16f, 1f), 0.62f);
                    view.IconBg.color = branchColor;
                    view.IconImg.color = Color.white;
                    view.TitleText.color = Color.white;
                    view.CostText.color = new Color(0.85f, 1f, 0.92f, 1f);
                }
                else if (canBuy)
                {
                    view.BorderBg.color = Color.white;
                    view.InnerBg.color = Color.Lerp(_config.uiGlassCard, branchColor, 0.58f);
                    view.IconBg.color = branchColor;
                    view.IconImg.color = Color.white;
                    view.TitleText.color = Color.white;
                    view.CostText.color = _config.phase4GoldColor;
                }
                else if (prereqOk)
                {
                    view.BorderBg.color = new Color(branchColor.r, branchColor.g, branchColor.b, 0.65f);
                    view.InnerBg.color = _config.uiGlassCard;
                    view.IconBg.color = new Color(branchColor.r, branchColor.g, branchColor.b, 0.28f);
                    view.IconImg.color = branchColor;
                    view.TitleText.color = new Color(0.92f, 0.95f, 0.98f, 1f);
                    view.CostText.color = _config.uiTextSecondary;
                }
                else
                {
                    view.BorderBg.color = new Color(0.24f, 0.27f, 0.32f, 0.55f);
                    view.InnerBg.color = new Color(0.09f, 0.11f, 0.15f, 0.92f);
                    view.IconBg.color = new Color(0.16f, 0.18f, 0.22f, 0.8f);
                    view.IconImg.color = new Color(0.40f, 0.44f, 0.50f, 0.8f);
                    view.TitleText.color = new Color(0.45f, 0.49f, 0.56f, 1f);
                    view.CostText.color = new Color(0.40f, 0.44f, 0.50f, 1f);
                }
            }

            for (int i = 0; i < _edges.Count; i++)
            {
                EdgeView edge = _edges[i];
                bool prereqOwned = gm.GetSkillLevel(edge.PrereqId) > 0;
                bool childOwned = gm.GetSkillLevel(edge.ChildId) > 0;
                if (childOwned)
                {
                    edge.LineImage.color = _config.mintPrimaryColor;
                }
                else if (prereqOwned)
                {
                    edge.LineImage.color = new Color(0.85f, 0.90f, 0.98f, 0.78f);
                }
                else
                {
                    edge.LineImage.color = new Color(0.28f, 0.32f, 0.40f, 0.38f);
                }
            }
        }

        private static string BuildMissingPrerequisiteLabel(GameManager gm, SkillDefinition def)
        {
            var missing = new System.Collections.Generic.List<string>();
            for (int i = 0; i < def.Prerequisites.Length; i++)
            {
                if (gm.GetSkillLevel(def.Prerequisites[i]) <= 0)
                {
                    SkillDefinition prereq = SkillDatabase.Get(def.Prerequisites[i]);
                    missing.Add(prereq != null ? prereq.Title : def.Prerequisites[i].ToString());
                }
            }
            if (missing.Count == 0) return "기타 조건";
            if (missing.Count <= 2) return string.Join(", ", missing);
            return $"{missing[0]} 외 {missing.Count - 1}개";
        }

        private void PulseAffordableNodes()
        {
            GameManager gm = GameManager.Instance;
            if (gm == null) return;
            float pulse = 1f + Mathf.Sin(Time.unscaledTime * 6f) * 0.032f;

            foreach (var kv in _nodeViews)
            {
                bool canBuy = gm.CanPurchaseSkill(kv.Key);
                kv.Value.Juice.ExternalScaleMult = canBuy ? pulse : 1f;
            }
        }

        private void ShowTooltip(SkillId id)
        {
            _hoveredSkill = id;
            SkillDefinition def = SkillDatabase.Get(id);
            GameManager gm = GameManager.Instance;
            if (def == null || gm == null || _tooltipPanel == null) return;

            _tooltipPanel.SetActive(true);
            FollowCursor();
            Color c = GetBranchColor(def);
            _tipIcon.sprite = ProceduralIconFactory.GetIcon(def.Icon);
            _tipIcon.color = c;
            _tipTagText.text = def.Tag;
            _tipTagText.color = c;

            int lvl = gm.GetSkillLevel(id);
            bool maxed = gm.IsSkillMaxed(id);
            _tipTitleText.text = $"{def.Title}  ({(maxed ? "MAX" : $"Lv.{lvl} / {def.MaxLevel}")})";
            _tipDescText.text = def.Description;

            if (maxed)
            {
                _tipCostText.text = "최대 레벨 달성 완료";
                _tipCostText.color = _config.mintPrimaryColor;
            }
            else if (!gm.ArePrerequisitesMet(id))
            {
                bool phaseOk = (int)gm.HighestUnlockedPhase >= (int)def.RequiredPhase;
                _tipCostText.text = phaseOk
                    ? $"선행 필요: {BuildMissingPrerequisiteLabel(gm, def)}"
                    : $"{GameManager.GetPhaseLabel(def.RequiredPhase)} 진출 필요";
                _tipCostText.color = _config.warningRedColor;
            }
            else
            {
                double cost = gm.GetSkillCost(id);
                string gateReason = gm.GetGateLockReason(id);
                _tipCostText.text = string.IsNullOrEmpty(gateReason)
                    ? $"해금 비용: {NumberFormatter.FormatMoney(cost)}"
                    : $"해금 비용: {NumberFormatter.FormatMoney(cost)} · {gateReason}";
                _tipCostText.color = gm.Money >= cost && string.IsNullOrEmpty(gateReason) ? _config.phase4GoldColor : Color.white;
            }
        }

        private void HideTooltip()
        {
            _hoveredSkill = null;
            if (_tooltipPanel != null) _tooltipPanel.SetActive(false);
        }

        private Color GetBranchColor(SkillDefinition def)
        {
            if (def.Branch == SkillBranch.CoreEvolution) return _config.GetPhaseAccentColor(def.RequiredPhase);
            return def.Branch switch
            {
                SkillBranch.AutomationAndRules => _config.phase2OrangeColor,
                SkillBranch.FleetExpansion => _config.phase3RedColor,
                SkillBranch.ActiveCursor => _config.boostedRouteLineColor,
                SkillBranch.EconomyAndFever => _config.phase4GoldColor,
                _ => _config.mintPrimaryColor
            };
        }

        // ─── UI Construction ───

        private void BuildUI()
        {
            _rootCanvasObj = new GameObject("SkillTreeCanvas");
            _rootCanvasObj.transform.SetParent(transform, false);
            var canvas = _rootCanvasObj.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 70;

            var scaler = _rootCanvasObj.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1440f, 860f);
            scaler.matchWidthOrHeight = 0.5f;
            _rootCanvasObj.AddComponent<GraphicRaycaster>();

            var viewport = new GameObject("Viewport");
            viewport.transform.SetParent(_rootCanvasObj.transform, false);
            var vpImg = viewport.AddComponent<Image>();
            vpImg.color = new Color(0.05f, 0.07f, 0.11f, 0.94f);
            UIStyleKit.StretchFull(viewport.GetComponent<RectTransform>());
            viewport.AddComponent<RectMask2D>();

            var graphGo = new GameObject("GraphContainer");
            graphGo.transform.SetParent(viewport.transform, false);
            _graphContainer = graphGo.AddComponent<RectTransform>();
            _graphContainer.anchorMin = new Vector2(0.5f, 0.5f);
            _graphContainer.anchorMax = new Vector2(0.5f, 0.5f);
            _graphContainer.sizeDelta = new Vector2(2200f, 2200f);

            // 배경 도트 그리드
            var gridGo = new GameObject("DotGrid");
            gridGo.transform.SetParent(_graphContainer, false);
            var raw = gridGo.AddComponent<RawImage>();
            raw.texture = UIStyleKit.CreateDotGridTexture(64);
            raw.uvRect = new Rect(0f, 0f, 44f, 44f);
            raw.raycastTarget = false;
            UIStyleKit.StretchFull(gridGo.GetComponent<RectTransform>());

            var vpHandler = viewport.AddComponent<SkillGraphViewportHandler>();
            vpHandler.GraphContainer = _graphContainer;

            var labelsLayer = new GameObject("ZoneLabelsLayer");
            labelsLayer.transform.SetParent(_graphContainer, false);
            UIStyleKit.StretchFull(labelsLayer.AddComponent<RectTransform>());
            CreateZoneLabels(labelsLayer.transform);

            var linesLayer = new GameObject("LinesLayer");
            linesLayer.transform.SetParent(_graphContainer, false);
            UIStyleKit.StretchFull(linesLayer.AddComponent<RectTransform>());

            var nodesLayer = new GameObject("NodesLayer");
            nodesLayer.transform.SetParent(_graphContainer, false);
            UIStyleKit.StretchFull(nodesLayer.AddComponent<RectTransform>());

            IReadOnlyList<SkillDefinition> all = SkillDatabase.AllSkills;
            for (int i = 0; i < all.Count; i++)
            {
                SkillDefinition def = all[i];
                for (int p = 0; p < def.Prerequisites.Length; p++)
                {
                    SkillDefinition prereq = SkillDatabase.Get(def.Prerequisites[p]);
                    if (prereq != null) CreateEdgeLine(linesLayer.transform, prereq, def);
                }
            }

            for (int i = 0; i < all.Count; i++)
            {
                CreateSkillNode(nodesLayer.transform, all[i]);
            }

            BuildHeaderBar(_rootCanvasObj.transform);
            BuildTooltipPanel(_rootCanvasObj.transform);
        }

        private void CreateZoneLabels(Transform parent)
        {
            CreateZoneChip(parent, "CORE EVOLUTION · 탈것 & 줌아웃", new Vector2(0f, -630f), _config.mintPrimaryColor);
            CreateZoneChip(parent, "AUTOMATION & RULES · 자동화/규칙파괴", new Vector2(-430f, -620f), _config.phase2OrangeColor);
            CreateZoneChip(parent, "FLEET EXPANSION · 물량/편대 증설", new Vector2(430f, -620f), _config.phase3RedColor);
            CreateZoneChip(parent, "ACTIVE CURSOR · 오라/스윕/VIP", new Vector2(620f, -245f), _config.boostedRouteLineColor, 250f);
            CreateZoneChip(parent, "ECONOMY & FEVER · 단가/피버 폭주", new Vector2(-520f, 620f), _config.phase4GoldColor);
            CreateZoneChip(parent, "SERVICE CONTRACTS · 정비 계약(Lv.4~5 잠금)", new Vector2(-760f, -720f), _config.phase3RedColor, 330f);
            CreateZoneChip(parent, "PERMITS · 중간 허가 5종", new Vector2(760f, -800f), _config.phase2OrangeColor, 290f);
            CreateZoneChip(parent, "ECONOMY DEEP · 경제 심화 5종", new Vector2(-1150f, -800f), _config.phase4GoldColor, 300f);
            CreateZoneChip(parent, "ACTIVE EVOLUTION · 액티브 4종", new Vector2(960f, -600f), _config.boostedRouteLineColor, 300f);
            CreateZoneChip(parent, "METRO 2.5 · 수도권", new Vector2(-320f, 820f), _config.metroCyanColor, 260f);
            CreateZoneChip(parent, "CONTINENTAL 3.5 · 대륙", new Vector2(320f, 820f), _config.continentalPurpleColor, 260f);
        }

        private void CreateZoneChip(Transform parent, string text, Vector2 pos, Color accent, float width = 310f)
        {
            var go = UIStyleKit.CreateElevatedCard($"Zone_{text}", parent, _roundedSprite, new Color(0.09f, 0.12f, 0.18f, 0.85f), new Color(accent.r, accent.g, accent.b, 0.45f), _config.uiShadowColor, out _, out _);
            var r = go.GetComponent<RectTransform>();
            r.anchorMin = new Vector2(0.5f, 0.5f);
            r.anchorMax = new Vector2(0.5f, 0.5f);
            r.anchoredPosition = pos;
            r.sizeDelta = new Vector2(width, 34f);
            var txt = UIStyleKit.CreateText("Txt", go.transform, 13, FontStyle.Bold, accent, TextAnchor.MiddleCenter);
            txt.text = text;
            UIStyleKit.StretchFull(txt.GetComponent<RectTransform>());
        }

        private void CreateEdgeLine(Transform parent, SkillDefinition from, SkillDefinition to)
        {
            var go = new GameObject($"Edge_{from.Id}_{to.Id}");
            go.transform.SetParent(parent, false);
            var img = go.AddComponent<Image>();
            img.raycastTarget = false;
            img.color = new Color(0.35f, 0.40f, 0.48f, 0.6f);

            Vector2 delta = to.GraphPos - from.GraphPos;
            float dist = delta.magnitude;
            float angle = Mathf.Atan2(delta.y, delta.x) * Mathf.Rad2Deg;

            var rect = go.GetComponent<RectTransform>();
            rect.anchorMin = new Vector2(0.5f, 0.5f);
            rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = (from.GraphPos + to.GraphPos) * 0.5f;
            rect.sizeDelta = new Vector2(dist, 5f);
            rect.localRotation = Quaternion.Euler(0f, 0f, angle);

            _edges.Add(new EdgeView { PrereqId = from.Id, ChildId = to.Id, LineImage = img });
        }

        private void CreateSkillNode(Transform parent, SkillDefinition def)
        {
            bool isMajor = def.Id == SkillId.UnlockPhase2City || def.Id == SkillId.UnlockMetro ||
                           def.Id == SkillId.UnlockPhase3National || def.Id == SkillId.UnlockContinental ||
                           def.Id == SkillId.UnlockPhase4Global || def.Id == SkillId.UnlockOrbitalRocket;

            var cardGo = UIStyleKit.CreateElevatedCard($"Node_{def.Id}", parent, _roundedSprite, _config.uiGlassCard, _config.uiBorderLight, _config.uiShadowColor, out Image innerBg, out Image borderBg);
            var rect = cardGo.GetComponent<RectTransform>();
            rect.anchorMin = new Vector2(0.5f, 0.5f);
            rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = def.GraphPos;
            rect.sizeDelta = isMajor ? new Vector2(232f, 96f) : new Vector2(196f, 82f);

            // 좌측 아이콘 배지
            var iconBgGo = new GameObject("IconBadge");
            iconBgGo.transform.SetParent(cardGo.transform, false);
            var iconBg = iconBgGo.AddComponent<Image>();
            iconBg.sprite = _roundedSprite;
            iconBg.type = Image.Type.Sliced;
            iconBg.raycastTarget = false;
            var ibr = iconBgGo.GetComponent<RectTransform>();
            ibr.anchorMin = new Vector2(0f, 0.5f);
            ibr.anchorMax = new Vector2(0f, 0.5f);
            ibr.pivot = new Vector2(0f, 0.5f);
            ibr.anchoredPosition = new Vector2(10f, 3f);
            ibr.sizeDelta = new Vector2(38f, 38f);

            var iconImg = UIStyleKit.CreateIconImage("Icon", iconBgGo.transform, def.Icon, Color.white);
            var ir = iconImg.GetComponent<RectTransform>();
            ir.anchorMin = new Vector2(0.5f, 0.5f);
            ir.anchorMax = new Vector2(0.5f, 0.5f);
            ir.sizeDelta = new Vector2(24f, 24f);

            var title = UIStyleKit.CreateText("Title", cardGo.transform, isMajor ? 15 : 13, FontStyle.Bold, Color.white, TextAnchor.UpperLeft);
            title.text = def.Title;
            var tr = title.GetComponent<RectTransform>();
            tr.anchorMin = new Vector2(0f, 0.44f);
            tr.anchorMax = new Vector2(1f, 0.94f);
            tr.offsetMin = new Vector2(56f, 0f);
            tr.offsetMax = new Vector2(-8f, -4f);

            var cost = UIStyleKit.CreateText("Cost", cardGo.transform, 13, FontStyle.Bold, _config.phase4GoldColor, TextAnchor.LowerLeft);
            var cr = cost.GetComponent<RectTransform>();
            cr.anchorMin = new Vector2(0f, 0.14f);
            cr.anchorMax = new Vector2(0.70f, 0.46f);
            cr.offsetMin = new Vector2(56f, 2f);
            cr.offsetMax = Vector2.zero;

            var level = UIStyleKit.CreateText("Level", cardGo.transform, 12, FontStyle.Bold, _config.uiTextSecondary, TextAnchor.LowerRight);
            var lr = level.GetComponent<RectTransform>();
            lr.anchorMin = new Vector2(0.65f, 0.14f);
            lr.anchorMax = new Vector2(1f, 0.46f);
            lr.offsetMin = Vector2.zero;
            lr.offsetMax = new Vector2(-10f, 2f);

            // 하단 미니 레벨 프로그레스 바
            var barBg = new GameObject("LvBarBg");
            barBg.transform.SetParent(cardGo.transform, false);
            var bgi = barBg.AddComponent<Image>();
            bgi.color = new Color(0.06f, 0.08f, 0.12f, 0.85f);
            bgi.raycastTarget = false;
            var bgr = barBg.GetComponent<RectTransform>();
            bgr.anchorMin = new Vector2(0f, 0.04f);
            bgr.anchorMax = new Vector2(1f, 0.10f);
            bgr.offsetMin = new Vector2(10f, 0f);
            bgr.offsetMax = new Vector2(-10f, 0f);

            var fillGo = new GameObject("Fill");
            fillGo.transform.SetParent(barBg.transform, false);
            var lvFill = fillGo.AddComponent<Image>();
            lvFill.sprite = ProceduralVisuals.CreateRoundedSprite(64, 32, 6);
            lvFill.type = Image.Type.Filled;
            lvFill.fillMethod = Image.FillMethod.Horizontal;
            lvFill.raycastTarget = false;
            UIStyleKit.StretchFull(fillGo.GetComponent<RectTransform>());

            var btn = cardGo.AddComponent<Button>();
            btn.targetGraphic = innerBg;
            btn.onClick.AddListener(() => HandleNodeClick(def));
            var juice = cardGo.AddComponent<UIButtonJuice>();

            var hover = cardGo.AddComponent<SkillNodeHoverRelay>();
            hover.SkillId = def.Id;
            hover.OnHoverEnter = ShowTooltip;
            hover.OnHoverExit = HideTooltip;

            _nodeViews[def.Id] = new NodeView
            {
                Def = def,
                Button = btn,
                Juice = juice,
                BorderBg = borderBg,
                InnerBg = innerBg,
                IconBg = iconBg,
                IconImg = iconImg,
                LevelFill = lvFill,
                TitleText = title,
                CostText = cost,
                LevelText = level
            };
        }

        /// <summary>
        /// 노드 클릭 처리: 잔액 부족/선행 미충족은 토스트로 이유를 알려주고,
        /// 고액(500 이상)은 한 번 더 눌러야 실제로 구매되게 한다(B9).
        /// </summary>
        private void HandleNodeClick(SkillDefinition def)
        {
            GameManager gm = GameManager.Instance;
            if (gm == null || def == null) return;

            if (gm.IsSkillMaxed(def.Id))
            {
                gm.PushToast($"[{def.Title}] 이미 최대 레벨입니다.", _config.uiTextSecondary);
                return;
            }

            if (!gm.CanPurchaseSkill(def.Id))
            {
                string reason;
                if ((int)gm.HighestUnlockedPhase < (int)def.RequiredPhase)
                    reason = $"{GameManager.GetPhaseLabel(def.RequiredPhase)} 진출 후 해금됩니다.";
                else if (!gm.ArePrerequisitesMet(def.Id))
                    reason = $"선행 필요: {BuildMissingPrerequisiteLabel(gm, def)}";
                else if (!gm.IsGateContractSatisfied(def.Id))
                    reason = gm.GetGateLockReason(def.Id);
                else
                    reason = $"잔액이 {NumberFormatter.FormatMoney(gm.GetSkillCost(def.Id) - gm.Money)} 부족합니다 (필요 {NumberFormatter.FormatMoney(gm.GetSkillCost(def.Id))}).";
                gm.PushToast($"[{def.Title}] {reason}", _config.warningRedColor);
                return;
            }

            double cost = gm.GetSkillCost(def.Id);
            if (cost >= 500d && (!_armedSkill.HasValue || _armedSkill.Value != def.Id || Time.unscaledTime > _armedUntil))
            {
                _armedSkill = def.Id;
                _armedUntil = Time.unscaledTime + 2.5f;
                gm.PushToast($"[{def.Title}] {NumberFormatter.FormatMoney(cost)} — 한 번 더 클릭하면 구매합니다.", _config.phase4GoldColor);
                RefreshAll();
                return;
            }

            _armedSkill = null;
            if (gm.TryPurchaseSkill(def.Id))
            {
                if (_hoveredSkill == def.Id) ShowTooltip(def.Id);
            }
        }

        private void BuildHeaderBar(Transform parent)
        {
            var header = new GameObject("HeaderBar");
            header.transform.SetParent(parent, false);
            var hImg = header.AddComponent<Image>();
            hImg.color = new Color(0.08f, 0.10f, 0.15f, 0.96f);
            var hr = header.GetComponent<RectTransform>();
            hr.anchorMin = new Vector2(0f, 1f);
            hr.anchorMax = new Vector2(1f, 1f);
            hr.pivot = new Vector2(0.5f, 1f);
            hr.sizeDelta = new Vector2(0f, 74f);

            var title = UIStyleKit.CreateText("Title", header.transform, 24, FontStyle.Bold, Color.white, TextAnchor.MiddleLeft);
            title.text = "물류 제국 스킬 트리  <size=14><color=#B8C4D4>(드래그: 이동 | 휠: 줌 | 마우스 오버: 상세 정보)</color></size>";
            var tr = title.GetComponent<RectTransform>();
            tr.anchorMin = new Vector2(0f, 0f);
            tr.anchorMax = new Vector2(0.58f, 1f);
            tr.offsetMin = new Vector2(28f, 0f);
            tr.offsetMax = Vector2.zero;

            _headerMoneyText = UIStyleKit.CreateText("Money", header.transform, 22, FontStyle.Bold, _config.phase4GoldColor, TextAnchor.MiddleRight);
            var mr = _headerMoneyText.GetComponent<RectTransform>();
            mr.anchorMin = new Vector2(0.55f, 0f);
            mr.anchorMax = new Vector2(0.80f, 1f);
            mr.offsetMin = Vector2.zero;
            mr.offsetMax = new Vector2(-16f, 0f);

            var centerBtnGo = UIStyleKit.CreateElevatedCard("CenterBtn", header.transform, _roundedSprite, _config.uiGlassCard, _config.uiBorderLight, _config.uiShadowColor, out Image cBody, out _);
            var cbr = centerBtnGo.GetComponent<RectTransform>();
            cbr.anchorMin = new Vector2(1f, 0.5f);
            cbr.anchorMax = new Vector2(1f, 0.5f);
            cbr.pivot = new Vector2(1f, 0.5f);
            cbr.anchoredPosition = new Vector2(-316f, 0f);
            cbr.sizeDelta = new Vector2(120f, 42f);
            var cBtn = centerBtnGo.AddComponent<Button>();
            cBtn.targetGraphic = cBody;
            cBtn.onClick.AddListener(CenterOnRecommendedRegion);
            centerBtnGo.AddComponent<UIButtonJuice>();
            var cbt = UIStyleKit.CreateText("Txt", centerBtnGo.transform, 14, FontStyle.Bold, Color.white, TextAnchor.MiddleCenter);
            cbt.text = "현재 위치로";
            UIStyleKit.StretchFull(cbt.GetComponent<RectTransform>());

            // 전체 보기(자동 fit) 버튼
            var fitBtnGo = UIStyleKit.CreateElevatedCard("FitBtn", header.transform, _roundedSprite, new Color(0.16f, 0.30f, 0.42f, 1f), _config.metroCyanColor, _config.uiShadowColor, out Image fBody, out _);
            var fbr = fitBtnGo.GetComponent<RectTransform>();
            fbr.anchorMin = new Vector2(1f, 0.5f);
            fbr.anchorMax = new Vector2(1f, 0.5f);
            fbr.pivot = new Vector2(1f, 0.5f);
            fbr.anchoredPosition = new Vector2(-176f, 0f);
            fbr.sizeDelta = new Vector2(132f, 42f);
            var fBtn = fitBtnGo.AddComponent<Button>();
            fBtn.targetGraphic = fBody;
            fBtn.onClick.AddListener(ShowWholeTree);
            fitBtnGo.AddComponent<UIButtonJuice>();
            var fbt = UIStyleKit.CreateText("Txt", fitBtnGo.transform, 14, FontStyle.Bold, Color.white, TextAnchor.MiddleCenter);
            fbt.text = "전체 보기";
            UIStyleKit.StretchFull(fbt.GetComponent<RectTransform>());

            var closeBtnGo = UIStyleKit.CreateElevatedCard("CloseBtn", header.transform, _roundedSprite, _config.warningRedColor, new Color(1f, 1f, 1f, 0.3f), _config.uiShadowColor, out Image clBody, out _);
            var clr = closeBtnGo.GetComponent<RectTransform>();
            clr.anchorMin = new Vector2(1f, 0.5f);
            clr.anchorMax = new Vector2(1f, 0.5f);
            clr.pivot = new Vector2(1f, 0.5f);
            clr.anchoredPosition = new Vector2(-28f, 0f);
            clr.sizeDelta = new Vector2(138f, 42f);
            var clBtn = closeBtnGo.AddComponent<Button>();
            clBtn.targetGraphic = clBody;
            clBtn.onClick.AddListener(() => GameManager.Instance?.SetSkillTreeOpen(false));
            closeBtnGo.AddComponent<UIButtonJuice>();
            var clt = UIStyleKit.CreateText("Txt", closeBtnGo.transform, 15, FontStyle.Bold, Color.white, TextAnchor.MiddleCenter);
            clt.text = "닫기 [TAB]";
            UIStyleKit.StretchFull(clt.GetComponent<RectTransform>());
        }

        private void BuildTooltipPanel(Transform parent)
        {
            _tooltipPanel = UIStyleKit.CreateElevatedCard("SkillTooltip", parent, _roundedSprite, _config.uiGlassDark, _config.uiBorderLight, _config.uiShadowColor, out _, out _);
            var r = _tooltipPanel.GetComponent<RectTransform>();
            // 커서를 따라다니는 플로팅 툴팁(좌상단 피벗) — B8
            r.anchorMin = new Vector2(0.5f, 0.5f);
            r.anchorMax = new Vector2(0.5f, 0.5f);
            r.pivot = new Vector2(0f, 1f);
            r.anchoredPosition = new Vector2(0f, 0f);
            r.sizeDelta = new Vector2(420f, 196f);

            _tipIcon = UIStyleKit.CreateIconImage("TipIcon", _tooltipPanel.transform, SkillIconKind.Star, _config.mintPrimaryColor);
            var tir = _tipIcon.GetComponent<RectTransform>();
            tir.anchorMin = new Vector2(0f, 1f);
            tir.anchorMax = new Vector2(0f, 1f);
            tir.pivot = new Vector2(0f, 1f);
            tir.anchoredPosition = new Vector2(18f, -18f);
            tir.sizeDelta = new Vector2(42f, 42f);

            _tipTagText = UIStyleKit.CreateText("Tag", _tooltipPanel.transform, 13, FontStyle.Bold, _config.mintPrimaryColor, TextAnchor.UpperLeft);
            var tgr = _tipTagText.GetComponent<RectTransform>();
            tgr.anchorMin = new Vector2(0f, 0.78f);
            tgr.anchorMax = new Vector2(1f, 0.93f);
            tgr.offsetMin = new Vector2(72f, 0f);
            tgr.offsetMax = new Vector2(-18f, 0f);

            _tipTitleText = UIStyleKit.CreateText("Title", _tooltipPanel.transform, 19, FontStyle.Bold, Color.white, TextAnchor.UpperLeft);
            var ttr = _tipTitleText.GetComponent<RectTransform>();
            ttr.anchorMin = new Vector2(0f, 0.60f);
            ttr.anchorMax = new Vector2(1f, 0.80f);
            ttr.offsetMin = new Vector2(72f, 0f);
            ttr.offsetMax = new Vector2(-18f, 0f);

            _tipDescText = UIStyleKit.CreateText("Desc", _tooltipPanel.transform, 14, FontStyle.Normal, _config.uiTextSecondary, TextAnchor.UpperLeft);
            var tdr = _tipDescText.GetComponent<RectTransform>();
            tdr.anchorMin = new Vector2(0f, 0.22f);
            tdr.anchorMax = new Vector2(1f, 0.56f);
            tdr.offsetMin = new Vector2(18f, 0f);
            tdr.offsetMax = new Vector2(-18f, 0f);

            _tipCostText = UIStyleKit.CreateText("Cost", _tooltipPanel.transform, 16, FontStyle.Bold, _config.phase4GoldColor, TextAnchor.LowerLeft);
            var tcr = _tipCostText.GetComponent<RectTransform>();
            tcr.anchorMin = new Vector2(0f, 0.06f);
            tcr.anchorMax = new Vector2(1f, 0.24f);
            tcr.offsetMin = new Vector2(18f, 6f);
            tcr.offsetMax = new Vector2(-18f, 0f);

            _tooltipPanel.SetActive(false);
        }
    }
}
