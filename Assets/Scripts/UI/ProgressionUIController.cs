using System.Collections.Generic;
using OneSecondDelivery.Core;
using OneSecondDelivery.Map;
using OneSecondDelivery.Visuals;
using UnityEngine;
using UnityEngine.UI;

namespace OneSecondDelivery.UI
{
    /// <summary>
    /// v3.0 E안 메타 UI: [M] 키로 열리는 "특화 루트 3택1 / 각인 5종 / 계약 사다리 12건 / 거점 특화" 패널.
    /// C안(환생 메타)과 D안(거점 특화·계약 사다리)을 한 화면에서 다룬다.
    /// </summary>
    public sealed class ProgressionUIController : MonoBehaviour
    {
        private sealed class EngravingRow
        {
            public EngravingId Id;
            public Text Title;
            public Text Level;
            public Text Effect;
            public Button Button;
            public Image Body;
        }

        private sealed class RouteCard
        {
            public SpecializationRoute Route;
            public Button Button;
            public Image Body;
            public Image Border;
            public Text Label;
        }

        private GameConfig _config;
        private Sprite _roundedSprite;
        private GameObject _root;
        private bool _isOpen;

        private readonly List<EngravingRow> _engravingRows = new List<EngravingRow>();
        private readonly List<RouteCard> _routeCards = new List<RouteCard>();
        private readonly List<Text> _ladderTexts = new List<Text>();
        private readonly List<Text> _hubTexts = new List<Text>();
        private readonly List<Button> _hubButtons = new List<Button>();
        private Text _headerText;
        private Text _footerText;

        public bool IsOpen => _isOpen;

        /// <summary>HUD/독에서 [M] 메타 버튼을 누를 수 있도록 노출하는 싱글턴 참조.</summary>
        public static ProgressionUIController Instance { get; private set; }

        public void Initialize(GameConfig config)
        {
            Instance = this;
            _config = config;
            _roundedSprite = ProceduralVisuals.CreateRoundedSprite(96, 64, 18);
            BuildUI();
            _root.SetActive(false);
        }

        private void Update()
        {
            if (GameManager.Instance == null || GameManager.Instance.IsTitleOpen || GameManager.Instance.IsEndingPlaying) return;

            if (InputAdapter.GetKeyDown(KeyCode.M))
            {
                Toggle();
            }
            else if (_isOpen && InputAdapter.GetKeyDown(KeyCode.Escape))
            {
                Toggle(false);
            }

            if (_isOpen && Time.unscaledTime - _lastRefresh > 0.4f)
            {
                Refresh();
            }
        }

        private float _lastRefresh;

        public void Toggle() => Toggle(!_isOpen);

        public void Toggle(bool open)
        {
            if (open && GameManager.Instance != null)
            {
                // 스킬 트리와 동시에 열리지 않게 상호 배타 처리(A2 해결안 ③)
                if (GameManager.Instance.IsSkillTreeOpen) GameManager.Instance.SetSkillTreeOpen(false);
            }

            _isOpen = open;
            _root.SetActive(open);
            if (open) Refresh();
        }

        private void BuildUI()
        {
            _root = new GameObject("ProgressionCanvas");
            _root.transform.SetParent(transform, false);
            var canvas = _root.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 72;

            var scaler = _root.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            _root.AddComponent<GraphicRaycaster>();

            var backdrop = new GameObject("Backdrop");
            backdrop.transform.SetParent(_root.transform, false);
            var bg = backdrop.AddComponent<Image>();
            bg.color = new Color(0.03f, 0.05f, 0.08f, 0.86f);
            UIStyleKit.StretchFull(backdrop.GetComponent<RectTransform>());

            var panel = UIStyleKit.CreateElevatedCard("Panel", _root.transform, _roundedSprite, _config.uiGlassDark, _config.uiBorderLight, _config.uiShadowColor, out _, out _);
            var pr = panel.GetComponent<RectTransform>();
            pr.anchorMin = new Vector2(0.5f, 0.5f);
            pr.anchorMax = new Vector2(0.5f, 0.5f);
            pr.sizeDelta = new Vector2(1580f, 880f);

            _headerText = UIStyleKit.CreateText("Header", panel.transform, 24, FontStyle.Bold, Color.white, TextAnchor.MiddleLeft);
            _headerText.text = "[M] 메타 · 특화 루트 · 각인 · 계약 사다리 · 거점 특화";
            var hr = _headerText.GetComponent<RectTransform>();
            hr.anchorMin = new Vector2(0f, 1f);
            hr.anchorMax = new Vector2(1f, 1f);
            hr.pivot = new Vector2(0.5f, 1f);
            hr.anchoredPosition = new Vector2(0f, -16f);
            hr.sizeDelta = new Vector2(-48f, 40f);

            var close = UIStyleKit.CreateElevatedCard("Close", panel.transform, _roundedSprite, _config.warningRedColor, Color.white, _config.uiShadowColor, out Image closeBody, out _);
            var cr = close.GetComponent<RectTransform>();
            cr.anchorMin = new Vector2(1f, 1f);
            cr.anchorMax = new Vector2(1f, 1f);
            cr.pivot = new Vector2(1f, 1f);
            cr.anchoredPosition = new Vector2(-18f, -14f);
            cr.sizeDelta = new Vector2(120f, 38f);
            var closeBtn = close.AddComponent<Button>();
            closeBtn.targetGraphic = closeBody;
            closeBtn.onClick.AddListener(() => Toggle(false));
            var closeTxt = UIStyleKit.CreateText("Txt", close.transform, 14, FontStyle.Bold, Color.white, TextAnchor.MiddleCenter);
            closeTxt.text = "닫기 [M]";
            UIStyleKit.StretchFull(closeTxt.GetComponent<RectTransform>());

            BuildRouteColumn(panel.transform);
            BuildEngravingColumn(panel.transform);
            BuildLadderColumn(panel.transform);
            BuildHubColumn(panel.transform);

            _footerText = UIStyleKit.CreateText("Footer", panel.transform, 13, FontStyle.Normal, _config.uiTextSecondary, TextAnchor.MiddleLeft);
            var fr = _footerText.GetComponent<RectTransform>();
            fr.anchorMin = new Vector2(0f, 0f);
            fr.anchorMax = new Vector2(1f, 0f);
            fr.pivot = new Vector2(0.5f, 0f);
            fr.anchoredPosition = new Vector2(0f, 14f);
            fr.sizeDelta = new Vector2(-48f, 40f);
        }

        private void BuildRouteColumn(Transform parent)
        {
            var col = CreateColumn(parent, "RouteColumn", -740f);
            var title = UIStyleKit.CreateText("Title", col, 18, FontStyle.Bold, _config.phase4PurpleColor, TextAnchor.UpperLeft);
            title.text = "① 특화 루트 (3회차 3택1)";
            var tr = title.GetComponent<RectTransform>();
            tr.anchorMin = new Vector2(0f, 1f);
            tr.anchorMax = new Vector2(1f, 1f);
            tr.pivot = new Vector2(0.5f, 1f);
            tr.anchoredPosition = new Vector2(0f, -10f);
            tr.sizeDelta = new Vector2(-16f, 30f);

            SpecializationRoute[] routes =
            {
                SpecializationRoute.AutomationEmpire,
                SpecializationRoute.HandsOnMastery,
                SpecializationRoute.VolumeKing
            };

            for (int i = 0; i < routes.Length; i++)
            {
                var card = UIStyleKit.CreateElevatedCard($"Route_{routes[i]}", col, _roundedSprite, _config.uiGlassCard, _config.uiBorderLight, _config.uiShadowColor, out Image body, out Image border);
                var r = card.GetComponent<RectTransform>();
                r.anchorMin = new Vector2(0f, 1f);
                r.anchorMax = new Vector2(1f, 1f);
                r.pivot = new Vector2(0.5f, 1f);
                r.anchoredPosition = new Vector2(0f, -48f - i * 118f);
                r.sizeDelta = new Vector2(-16f, 108f);

                var btn = card.AddComponent<Button>();
                btn.targetGraphic = body;
                var route = routes[i];
                btn.onClick.AddListener(() =>
                {
                    GameManager.Instance?.TrySelectRoute(route);
                    Refresh();
                });

                var label = UIStyleKit.CreateText("Label", card.transform, 15, FontStyle.Bold, Color.white, TextAnchor.UpperLeft);
                label.text = $"{GameManager.GetRouteTitle(route)}\n<size=12><color=#B8C4D4>{GameManager.GetRouteDescription(route)}</color></size>";
                UIStyleKit.StretchFull(label.GetComponent<RectTransform>());
                var lr = label.GetComponent<RectTransform>();
                lr.offsetMin = new Vector2(12f, 8f);
                lr.offsetMax = new Vector2(-10f, -8f);

                _routeCards.Add(new RouteCard { Route = route, Button = btn, Body = body, Border = border, Label = label });
            }
        }

        private void BuildEngravingColumn(Transform parent)
        {
            var col = CreateColumn(parent, "EngravingColumn", -440f);
            var title = UIStyleKit.CreateText("Title", col, 18, FontStyle.Bold, _config.phase4GoldColor, TextAnchor.UpperLeft);
            title.text = "② 각인 5종 (특허 포인트 재투자)";
            var tr = title.GetComponent<RectTransform>();
            tr.anchorMin = new Vector2(0f, 1f);
            tr.anchorMax = new Vector2(1f, 1f);
            tr.pivot = new Vector2(0.5f, 1f);
            tr.anchoredPosition = new Vector2(0f, -10f);
            tr.sizeDelta = new Vector2(-16f, 30f);

            for (int i = 0; i < 5; i++)
            {
                var id = (EngravingId)i;
                var card = UIStyleKit.CreateElevatedCard($"Engraving_{id}", col, _roundedSprite, _config.uiGlassCard, _config.uiBorderLight, _config.uiShadowColor, out Image body, out _);
                var r = card.GetComponent<RectTransform>();
                r.anchorMin = new Vector2(0f, 1f);
                r.anchorMax = new Vector2(1f, 1f);
                r.pivot = new Vector2(0.5f, 1f);
                r.anchoredPosition = new Vector2(0f, -48f - i * 92f);
                r.sizeDelta = new Vector2(-16f, 84f);

                var btn = card.AddComponent<Button>();
                btn.targetGraphic = body;
                var engravingId = id;
                btn.onClick.AddListener(() =>
                {
                    GameManager.Instance?.TryUpgradeEngraving(engravingId);
                    Refresh();
                });

                var nameText = UIStyleKit.CreateText("Name", card.transform, 14, FontStyle.Bold, Color.white, TextAnchor.UpperLeft);
                nameText.text = GameManager.GetEngravingTitle(id);
                var nr = nameText.GetComponent<RectTransform>();
                nr.anchorMin = new Vector2(0f, 0.52f);
                nr.anchorMax = new Vector2(0.6f, 1f);
                nr.offsetMin = new Vector2(12f, 0f);
                nr.offsetMax = new Vector2(0f, -6f);

                var levelText = UIStyleKit.CreateText("Level", card.transform, 14, FontStyle.Bold, _config.phase4GoldColor, TextAnchor.UpperRight);
                var lvr = levelText.GetComponent<RectTransform>();
                lvr.anchorMin = new Vector2(0.58f, 0.52f);
                lvr.anchorMax = new Vector2(1f, 1f);
                lvr.offsetMin = Vector2.zero;
                lvr.offsetMax = new Vector2(-12f, -6f);

                var effect = UIStyleKit.CreateText("Effect", card.transform, 12, FontStyle.Normal, _config.uiTextSecondary, TextAnchor.UpperLeft);
                effect.text = GameManager.GetEngravingDescription(id);
                var er = effect.GetComponent<RectTransform>();
                er.anchorMin = new Vector2(0f, 0.06f);
                er.anchorMax = new Vector2(1f, 0.52f);
                er.offsetMin = new Vector2(12f, 0f);
                er.offsetMax = new Vector2(-12f, 0f);

                _engravingRows.Add(new EngravingRow
                {
                    Id = id,
                    Title = nameText,
                    Level = levelText,
                    Effect = effect,
                    Button = btn,
                    Body = body
                });
            }
        }

        private void BuildLadderColumn(Transform parent)
        {
            var col = CreateColumn(parent, "LadderColumn", 60f);
            var title = UIStyleKit.CreateText("Title", col, 18, FontStyle.Bold, _config.mintPrimaryColor, TextAnchor.UpperLeft);
            title.text = "③ 계약 사다리 12건 (계약 인장 = 영구 수익 x1.04)";
            var tr = title.GetComponent<RectTransform>();
            tr.anchorMin = new Vector2(0f, 1f);
            tr.anchorMax = new Vector2(1f, 1f);
            tr.pivot = new Vector2(0.5f, 1f);
            tr.anchoredPosition = new Vector2(0f, -10f);
            tr.sizeDelta = new Vector2(-16f, 30f);

            for (int i = 0; i < ContractLadder.ContractCount; i++)
            {
                var line = UIStyleKit.CreateText($"Ladder_{i}", col, 12, FontStyle.Bold, Color.white, TextAnchor.MiddleLeft);
                line.text = "-";
                var lr = line.GetComponent<RectTransform>();
                lr.anchorMin = new Vector2(0f, 1f);
                lr.anchorMax = new Vector2(1f, 1f);
                lr.pivot = new Vector2(0.5f, 1f);
                lr.anchoredPosition = new Vector2(0f, -44f - i * 34f);
                lr.sizeDelta = new Vector2(-16f, 30f);
                _ladderTexts.Add(line);
            }
        }

        private void BuildHubColumn(Transform parent)
        {
            var col = CreateColumn(parent, "HubColumn", 620f);
            var title = UIStyleKit.CreateText("Title", col, 18, FontStyle.Bold, _config.metroCyanColor, TextAnchor.UpperLeft);
            title.text = "④ 거점 특화 (허브당 1회 · 환생 시 초기화)";
            var tr = title.GetComponent<RectTransform>();
            tr.anchorMin = new Vector2(0f, 1f);
            tr.anchorMax = new Vector2(1f, 1f);
            tr.pivot = new Vector2(0.5f, 1f);
            tr.anchoredPosition = new Vector2(0f, -10f);
            tr.sizeDelta = new Vector2(-16f, 30f);

            for (int i = 0; i < 10; i++)
            {
                var row = UIStyleKit.CreateElevatedCard($"HubRow_{i}", col, _roundedSprite, _config.uiGlassCard, _config.uiBorderLight, _config.uiShadowColor, out Image body, out _);
                var r = row.GetComponent<RectTransform>();
                r.anchorMin = new Vector2(0f, 1f);
                r.anchorMax = new Vector2(1f, 1f);
                r.pivot = new Vector2(0.5f, 1f);
                r.anchoredPosition = new Vector2(0f, -44f - i * 62f);
                r.sizeDelta = new Vector2(-16f, 56f);

                var label = UIStyleKit.CreateText("Label", row.transform, 12, FontStyle.Bold, Color.white, TextAnchor.UpperLeft);
                label.text = "-";
                var lr = label.GetComponent<RectTransform>();
                lr.anchorMin = new Vector2(0f, 0.42f);
                lr.anchorMax = new Vector2(1f, 1f);
                lr.offsetMin = new Vector2(10f, 0f);
                lr.offsetMax = new Vector2(-8f, -4f);
                _hubTexts.Add(label);

                // 3택1 버튼 (수출 / 환적 / 내수)
                for (int k = 0; k < 3; k++)
                {
                    int slot = i * 3 + k;
                    var spec = (HubSpecialization)(k + 1);
                    var btnGo = UIStyleKit.CreateElevatedCard($"HubBtn_{i}_{k}", row.transform, _roundedSprite,
                        new Color(0.12f, 0.16f, 0.24f, 0.96f), _config.uiBorderLight, _config.uiShadowColor, out Image btnBody, out _);
                    var br = btnGo.GetComponent<RectTransform>();
                    br.anchorMin = new Vector2(k / 3f, 0.05f);
                    br.anchorMax = new Vector2((k + 1) / 3f, 0.42f);
                    br.offsetMin = new Vector2(8f, 0f);
                    br.offsetMax = new Vector2(-4f, 0f);
                    var btn = btnGo.AddComponent<Button>();
                    btn.targetGraphic = btnBody;
                    int rowIndex = i;
                    btn.onClick.AddListener(() =>
                    {
                        ApplyHubSpecialization(rowIndex, spec);
                        Refresh();
                    });

                    var t = UIStyleKit.CreateText("Txt", btnGo.transform, 11, FontStyle.Bold, Color.white, TextAnchor.MiddleCenter);
                    t.text = spec switch
                    {
                        HubSpecialization.ExportHub => "수출 +35%",
                        HubSpecialization.TransshipmentHub => "환적 +40%",
                        _ => "내수 +25%속도"
                    };
                    UIStyleKit.StretchFull(t.GetComponent<RectTransform>());
                    _hubButtons.Add(btn);
                }
            }
        }

        private static RectTransform CreateColumn(Transform parent, string name, float x)
        {
            var col = new GameObject(name);
            col.transform.SetParent(parent, false);
            var rt = col.AddComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0f);
            rt.anchorMax = new Vector2(0.5f, 1f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = new Vector2(x, 0f);
            rt.sizeDelta = new Vector2(360f, -110f);
            return rt;
        }

        private void ApplyHubSpecialization(int listIndex, HubSpecialization spec)
        {
            MacroHubNode hub = GetSpecializableHub(listIndex);
            if (hub == null) return;
            hub.SetSpecialization(spec);
            string label = spec switch
            {
                HubSpecialization.ExportHub => "수출 거점 (+35% 단가)",
                HubSpecialization.TransshipmentHub => "환적 거점 (+40% 물량)",
                _ => "내수 거점 (+25% 노선 속도)"
            };
            GameManager.Instance?.PushToast($"{hub.HubName} 특화: {label}", _config.metroCyanColor);
        }

        private readonly List<MacroHubNode> _specializableHubs = new List<MacroHubNode>();

        private MacroHubNode GetSpecializableHub(int index)
        {
            if (index < 0 || index >= _specializableHubs.Count) return null;
            return _specializableHubs[index];
        }

        private void Refresh()
        {
            GameManager gm = GameManager.Instance;
            if (gm == null) return;
            _lastRefresh = Time.unscaledTime;

            _headerText.text = $"메타 성장 — 환생 {gm.RebirthCount}/6회 · 특허 포인트 {gm.PatentPoints}pt (사용 가능 {gm.EngravingPointsAvailable}pt)"
                + $" · 계약 인장 x{gm.ContractSeals} · 계약 완료 {gm.CompletedContracts}/{ContractLadder.ContractCount}";

            // ① 특화 루트
            for (int i = 0; i < _routeCards.Count; i++)
            {
                RouteCard card = _routeCards[i];
                bool selected = gm.ActiveRoute == card.Route;
                bool selectable = selected ? false : (gm.HasChosenRoute ? gm.CanRerollRoute : gm.CanChooseRoute);
                card.Button.interactable = selectable;
                card.Body.color = selected
                    ? Color.Lerp(_config.uiGlassCard, _config.phase4PurpleColor, 0.6f)
                    : _config.uiGlassCard;
                card.Border.color = selected ? _config.phase4PurpleColor : _config.uiBorderLight;
                card.Label.color = selected ? Color.white : new Color(0.92f, 0.94f, 0.98f, 1f);
            }

            // ② 각인
            for (int i = 0; i < _engravingRows.Count; i++)
            {
                EngravingRow row = _engravingRows[i];
                int lvl = gm.GetEngravingLevel(row.Id);
                bool canUpgrade = gm.EngravingPointsAvailable > 0 && lvl < gm.GetEngravingMaxLevel;
                row.Button.interactable = canUpgrade;
                row.Level.text = $"Lv.{lvl} / {gm.GetEngravingMaxLevel}";
                row.Body.color = canUpgrade
                    ? Color.Lerp(_config.uiGlassCard, _config.phase4GoldColor, 0.35f)
                    : _config.uiGlassCard;
            }

            // ③ 계약 사다리
            IReadOnlyList<ContractLadderEntry> ladder = gm.ContractLadderEntries;
            for (int i = 0; i < _ladderTexts.Count && i < ladder.Count; i++)
            {
                ContractLadderEntry e = ladder[i];
                _ladderTexts[i].text = $"{(e.IsComplete ? "✔" : "□")} {e.Title} — {NumberFormatter.FormatCompact(e.Progress)}/{NumberFormatter.FormatCompact(e.Target)}  <color=#B8C4D4>{e.Reward}</color>";
                _ladderTexts[i].color = e.IsComplete ? _config.mintPrimaryColor : Color.white;
            }

            // ④ 거점 특화 (해금된 허브 최대 10개)
            _specializableHubs.Clear();
            if (WorldPhaseMapController.Instance != null)
            {
                GamePhase[] phases = { GamePhase.City, GamePhase.Metro, GamePhase.National, GamePhase.Continental, GamePhase.Global };
                for (int p = 0; p < phases.Length && _specializableHubs.Count < 10; p++)
                {
                    IReadOnlyList<MacroHubNode> hubs = WorldPhaseMapController.Instance.GetHubsInPhase(phases[p]);
                    for (int h = 0; h < hubs.Count && _specializableHubs.Count < 10; h++)
                    {
                        if (hubs[h] != null && hubs[h].IsUnlocked && hubs[h].CanChooseSpecialization)
                        {
                            _specializableHubs.Add(hubs[h]);
                        }
                    }
                }
            }

            for (int i = 0; i < _hubTexts.Count; i++)
            {
                bool hasHub = i < _specializableHubs.Count;
                _hubTexts[i].text = hasHub
                    ? $"{_specializableHubs[i].HubName} [{_specializableHubs[i].Phase}]"
                    : (i == 0 ? "특화 가능한 허브가 없습니다 (모두 선택 완료 또는 미개설)" : string.Empty);
                for (int k = 0; k < 3; k++)
                {
                    int slot = i * 3 + k;
                    if (slot < _hubButtons.Count) _hubButtons[slot].interactable = hasHub;
                }
            }

            _footerText.text = "각인: 특허 포인트 1pt = 1레벨 (최대 Lv.10) · 루트 변경권: 5회차 1회 · 계약 인장은 환생해도 유지, 거점 특화는 초기화";
        }
    }
}
