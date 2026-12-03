using OneSecondDelivery.Feedback;
using System;
using System.Collections.Generic;
using OneSecondDelivery.Core;
using OneSecondDelivery.Interaction;
using UnityEngine;
using UnityEngine.UI;

namespace OneSecondDelivery.Map
{
    /// <summary>
    /// 주문 상자가 물리적으로 쌓이고 병목 경고와 말풍선 태그를 표시하는 동네 가게 노드.
    /// </summary>
    public sealed class ShopNode : DeliveryNode
    {
        private readonly List<ParcelBox> _visualStack = new List<ParcelBox>();

        private GameConfig _config;
        private ObjectPool<ParcelBox> _boxPool;
        private Vector3 _stackOrigin;
        private float _spawnTimer;

        private Transform _warningRing;
        private MeshRenderer _warningRingRenderer;
        private Transform _sweepRing;
        private MeshRenderer _sweepRingRenderer;
        private float _sweepAnimTimer;

        private Text _badgeCountText;

        private Transform _signboardTransform;
        private MeshRenderer _signboardRenderer;
        private Vector3 _signboardBaseScale = Vector3.one;
        private float _callBlinkTimer;

        public void SetSignboard(Transform signTransform, MeshRenderer signRenderer)
        {
            _signboardTransform = signTransform;
            _signboardRenderer = signRenderer;
            if (signTransform != null) _signboardBaseScale = signTransform.localScale;
        }

        public void TriggerCallBlink()
        {
            _callBlinkTimer = 0.45f;
        }

        public int QueuedCount { get; private set; }
        public bool HasWaitingParcels => QueuedCount > 0;
        public Vector3 StackCenter => _stackOrigin + new Vector3(0.42f, 0.2f, 0.25f);

        public void Initialize(
            int nodeId,
            string shopName,
            Vector3 buildingCenter,
            Vector3 roadAnchor,
            Vector3 stackOrigin,
            GameConfig config,
            ObjectPool<ParcelBox> boxPool)
        {
            NodeId = nodeId;
            DisplayName = shopName;
            VisualCenter = buildingCenter;
            RoadAnchorPosition = roadAnchor;
            _stackOrigin = stackOrigin;
            _config = config;
            _boxPool = boxPool;

            CreateFloatingLabel(buildingCenter, shopName, nodeId);
            CreateFeedbackRings(roadAnchor);

            ResetQueue();
        }

        public void ResetQueue()
        {
            for (int i = 0; i < _visualStack.Count; i++)
            {
                if (_visualStack[i] != null && _boxPool != null)
                {
                    _boxPool.Release(_visualStack[i]);
                }
            }
            _visualStack.Clear();
            QueuedCount = 0;
            _spawnTimer = UnityEngine.Random.Range(0.2f, 0.7f);
            EnqueueParcel(2);
        }

        private void Update()
        {
            if (_config == null || GameManager.Instance == null)
            {
                return;
            }

            float spawnRateMult = (float)GameManager.Instance.OrderSpawnMultiplier;
            if (FeverAndRushManager.Instance != null)
            {
                spawnRateMult *= FeverAndRushManager.Instance.CurrentOrderSpawnMultiplier;
            }

            _spawnTimer += Time.deltaTime * spawnRateMult;
            if (_spawnTimer >= _config.parcelSpawnInterval)
            {
                _spawnTimer -= _config.parcelSpawnInterval * UnityEngine.Random.Range(0.86f, 1.14f);
                EnqueueParcel(1);
            }

            UpdateWarningRing();
            UpdateSweepRing();

            if (_callBlinkTimer > 0f)
            {
                _callBlinkTimer -= Time.deltaTime;
                if (_signboardTransform != null)
                {
                    float pulse = 1f + Mathf.PingPong(Time.time * 22f, 0.25f);
                    _signboardTransform.localScale = _signboardBaseScale * pulse;
                }
                if (_callBlinkTimer <= 0f && _signboardTransform != null)
                {
                    _signboardTransform.localScale = _signboardBaseScale;
                }
            }
        }

        public void EnqueueParcel(int count = 1)
        {
            if (_config == null || _boxPool == null) return;

            bool hadNoWaitingParcel = QueuedCount <= 0;

            for (int i = 0; i < count; i++)
            {
                if (QueuedCount >= _config.maxLogicalQueuePerShop)
                {
                    break;
                }

                QueuedCount++;
                if (_visualStack.Count < _config.maxVisualStackPerShop)
                {
                    int slotIndex = _visualStack.Count;
                    Vector3 pos = GetStackSlotWorldPosition(slotIndex);
                    ParcelBox box = _boxPool.Get();
                    box.SetPool(_boxPool);
                    box.PlaceInStack(pos, ((slotIndex * 37) % 16) - 8f);
                    _visualStack.Add(box);
                }
            }

            RefreshBadgeCount();

            // 신규 배달 콜 접수 알림 (사운드 + 플로팅 텍스트 + 간판 깜빡임)
            // 대기 물량이 없던 가게에 콜이 들어온 순간에만 울린다(주기적 보충 스폰마다 울리면 화면·소리가 과포화된다).
            if (hadNoWaitingParcel)
            {
                if (Feedback.ProceduralAudioManager.Instance != null)
                {
                    Feedback.ProceduralAudioManager.Instance.PlayBicycleBell();
                }
                if (Feedback.FloatingTextManager.Instance != null)
                {
                    Feedback.FloatingTextManager.Instance.ShowCustomText(
                        VisualCenter + new Vector3(0f, 2.6f, 0f),
                        $"★ [신규 콜!] {DisplayName}",
                        new Color(1f, 0.90f, 0.22f, 1f),
                        1.15f
                    );
                }
                TriggerCallBlink();
            }
        }

        public bool TryPopParcel(Transform receiver, Vector3 localOffset, Action onArrived)
        {
            if (QueuedCount <= 0 || _boxPool == null)
            {
                return false;
            }

            QueuedCount--;
            RefreshBadgeCount();

            ParcelBox flyingBox;
            if (QueuedCount >= _visualStack.Count)
            {
                flyingBox = _boxPool.Get();
                flyingBox.SetPool(_boxPool);
                flyingBox.transform.position = GetStackSlotWorldPosition(Mathf.Max(0, _visualStack.Count - 1));
                flyingBox.transform.localScale = Vector3.one;
            }
            else
            {
                int lastIdx = _visualStack.Count - 1;
                flyingBox = _visualStack[lastIdx];
                _visualStack.RemoveAt(lastIdx);
            }

            flyingBox.FlyToTarget(receiver, localOffset, _config.loadDurationPerBox, onArrived);
            return true;
        }

        public void NotifySweepEffect()
        {
            _sweepAnimTimer = 0.36f;
            if (_sweepRing != null)
            {
                _sweepRing.gameObject.SetActive(true);
                _sweepRing.localScale = Vector3.one * 1.4f;
            }
        }

        // ─── v3.0 B안: 집어 던지기 / 브랜드 팬덤 ───

        private float _fandomAuraTimer;
        private MeshRenderer _sweepRingRendererCache;

        /// <summary>CargoToss: 상자를 손에 집는다(시각 스택에서 1개 제거).</summary>
        public bool TakeParcelsForToss(int count)
        {
            if (QueuedCount <= 0) return false;

            QueuedCount--;
            if (_visualStack.Count > 0)
            {
                int lastIdx = _visualStack.Count - 1;
                ParcelBox box = _visualStack[lastIdx];
                _visualStack.RemoveAt(lastIdx);
                if (box != null) box.ReturnToPool();
            }
            RefreshBadgeCount();
            return true;
        }

        /// <summary>CargoToss 취소 시 집었던 상자를 되돌려 놓는다.</summary>
        public void ReturnTossedParcels(int count)
        {
            EnqueueParcel(Mathf.Max(0, count));
        }

        /// <summary>ViralFandom: 발동 중 황금 오라(스윕 링을 황금색으로 계속 펄스).</summary>
        public void SetFandomAura(bool active)
        {
            if (!active) return;
            _fandomAuraTimer = 0.6f;
            if (_sweepRing == null) return;
            if (_sweepRingRendererCache == null) _sweepRingRendererCache = _sweepRing.GetComponent<MeshRenderer>();
            if (_sweepRingRendererCache != null && _sweepRingRendererCache.material != null)
            {
                _sweepRingRendererCache.material.color = _config != null ? _config.phase4GoldColor : Color.yellow;
            }
            _sweepRing.gameObject.SetActive(true);
            _sweepAnimTimer = 0.42f;
        }

        private Vector3 GetStackSlotWorldPosition(int slotIndex)
        {
            const int cols = 3;
            const int rows = 2;
            const int perLayer = cols * rows;

            int layer = slotIndex / perLayer;
            int inLayer = slotIndex % perLayer;
            int col = inLayer % cols;
            int row = inLayer / cols;

            return _stackOrigin + new Vector3(col * 0.42f, 0.15f + layer * 0.30f, row * 0.42f);
        }

        private void RefreshBadgeCount()
        {
            if (_badgeCountText == null) return;
            _badgeCountText.text = QueuedCount > 0 ? $"대기 {QueuedCount}" : "원활";
            _badgeCountText.color = QueuedCount >= _config.bottleneckWarningThreshold
                ? new Color(1f, 0.52f, 0.52f, 1f)
                : new Color(0.55f, 0.94f, 0.89f, 1f);
        }

        private void UpdateWarningRing()
        {
            if (_warningRing == null || _warningRingRenderer == null) return;

            bool showWarning = QueuedCount >= _config.bottleneckWarningThreshold;
            if (_warningRing.gameObject.activeSelf != showWarning)
            {
                _warningRing.gameObject.SetActive(showWarning);
            }

            if (!showWarning) return;

            float pulse = 0.5f + 0.5f * Mathf.Sin(Time.time * 6.5f);
            float scale = Mathf.Lerp(2.3f, 3.2f, pulse);
            _warningRing.localScale = new Vector3(scale, scale, 1f);

            Color c = _config.warningRedColor;
            c.a = Mathf.Lerp(0.35f, 0.85f, pulse);
            _warningRingRenderer.material.color = c;
        }

        private void UpdateSweepRing()
        {
            // ViralFandom: 황금 오라가 살아있는 동안 링을 금색으로 계속 펄스시킨다.
            if (_fandomAuraTimer > 0f)
            {
                _fandomAuraTimer -= Time.deltaTime;
                if (_sweepRingRenderer != null && _config != null)
                {
                    Color gold = _config.phase4GoldColor;
                    gold.a = 0.45f + 0.35f * Mathf.Sin(Time.time * 9f);
                    _sweepRingRenderer.material.color = gold;
                    if (_fandomAuraTimer <= 0f) _sweepRingRenderer.material.color = _config.mintPrimaryColor;
                }
            }

            if (_sweepRing == null || _sweepRingRenderer == null || _sweepAnimTimer <= 0f) return;

            _sweepAnimTimer -= Time.deltaTime;
            float t = 1f - Mathf.Clamp01(_sweepAnimTimer / 0.36f);
            float scale = Mathf.Lerp(1.6f, 5.4f, t);
            _sweepRing.localScale = new Vector3(scale, scale, 1f);

            Color c = _config.mintPrimaryColor;
            c.a = Mathf.Lerp(0.92f, 0f, t);
            _sweepRingRenderer.material.color = c;

            if (_sweepAnimTimer <= 0f)
            {
                _sweepRing.gameObject.SetActive(false);
            }
        }

        private void CreateFloatingLabel(Vector3 buildingCenter, string shopName, int nodeId)
        {
            Color[] accentPalette =
            {
                new Color(1.00f, 0.62f, 0.12f, 1f), // 0: 바삭치킨 (골든 오렌지)
                new Color(0.92f, 0.26f, 0.22f, 1f), // 1: 화덕피자 (이탈리안 레드)
                new Color(0.16f, 0.80f, 0.72f, 1f), // 2: 달콤카페 (민트)
                new Color(0.22f, 0.56f, 0.98f, 1f), // 3: 번개마트 (일렉트릭 블루)
                new Color(0.95f, 0.34f, 0.36f, 1f), // 4: 킹스버거 (코랄 레드)
                new Color(0.96f, 0.52f, 0.66f, 1f), // 5: 구름빵집 (로즈 핑크)
                new Color(0.14f, 0.48f, 0.78f, 1f), // 6: 오션스시 (오션 블루)
                new Color(0.68f, 0.38f, 0.88f, 1f)  // 7: 블룸꽃집 (라벤더 퍼플)
            };
            string[] categoryTags = { "치킨", "피자", "카페", "마트", "버거", "빵집", "초밥", "꽃집" };
            Color accent = accentPalette[Mathf.Abs(nodeId) % accentPalette.Length];
            string tag = categoryTags[Mathf.Abs(nodeId) % categoryTags.Length];

            var canvasGo = new GameObject($"ShopLabel_{shopName}");
            canvasGo.transform.SetParent(transform, false);
            // 이웃 상점 라벨과 겹치지 않도록 홀/짝으로 높이를 어긋나게 배치하고, 2x 해상도로 선명하게 렌더링
            float labelHeight = 3.55f + (nodeId % 2) * 0.95f;
            canvasGo.transform.position = buildingCenter + new Vector3(0f, labelHeight, 0f);
            canvasGo.transform.rotation = Quaternion.Euler(48f, 0f, 0f);
            canvasGo.transform.localScale = Vector3.one * 0.0105f;

            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.sortingOrder = 10;
            canvas.GetComponent<RectTransform>().sizeDelta = new Vector2(360f, 148f);

            Sprite rounded = ProceduralVisuals.CreateRoundedSprite(96, 64, 24);

            var tailGo = new GameObject("Tail");
            tailGo.transform.SetParent(canvasGo.transform, false);
            var tailImage = tailGo.AddComponent<Image>();
            tailImage.color = accent;
            var tailRect = tailGo.GetComponent<RectTransform>();
            tailRect.sizeDelta = new Vector2(36f, 36f);
            tailRect.anchoredPosition = new Vector2(0f, -54f);
            tailRect.localRotation = Quaternion.Euler(0f, 0f, 45f);

            var borderGo = new GameObject("PillBorder");
            borderGo.transform.SetParent(canvasGo.transform, false);
            var borderImg = borderGo.AddComponent<Image>();
            borderImg.sprite = rounded;
            borderImg.type = Image.Type.Sliced;
            borderImg.color = accent;
            var borderRect = borderGo.GetComponent<RectTransform>();
            borderRect.sizeDelta = new Vector2(348f, 128f);
            borderRect.anchoredPosition = new Vector2(0f, 8f);

            var pillGo = new GameObject("Pill");
            pillGo.transform.SetParent(borderGo.transform, false);
            var pillImage = pillGo.AddComponent<Image>();
            pillImage.sprite = rounded;
            pillImage.type = Image.Type.Sliced;
            pillImage.color = new Color(0.10f, 0.13f, 0.20f, 0.95f);
            var pillRect = pillGo.GetComponent<RectTransform>();
            pillRect.anchorMin = Vector2.zero;
            pillRect.anchorMax = Vector2.one;
            pillRect.offsetMin = new Vector2(6f, 6f);
            pillRect.offsetMax = new Vector2(-6f, -6f);

            var badgeGo = new GameObject("CategoryBadge");
            badgeGo.transform.SetParent(pillGo.transform, false);
            var badgeImg = badgeGo.AddComponent<Image>();
            badgeImg.sprite = rounded;
            badgeImg.type = Image.Type.Sliced;
            badgeImg.color = accent;
            var badgeRect = badgeGo.GetComponent<RectTransform>();
            badgeRect.anchorMin = new Vector2(0.04f, 0.50f);
            badgeRect.anchorMax = new Vector2(0.32f, 0.90f);
            badgeRect.offsetMin = Vector2.zero;
            badgeRect.offsetMax = Vector2.zero;

            var badgeTxtGo = new GameObject("BadgeText");
            badgeTxtGo.transform.SetParent(badgeGo.transform, false);
            var badgeTxt = badgeTxtGo.AddComponent<Text>();
            badgeTxt.font = ProceduralVisuals.GetUIFont(32);
            badgeTxt.fontSize = 32;
            badgeTxt.fontStyle = FontStyle.Bold;
            badgeTxt.alignment = TextAnchor.MiddleCenter;
            badgeTxt.color = Color.white;
            badgeTxt.text = tag;
            var badgeTxtRect = badgeTxtGo.GetComponent<RectTransform>();
            badgeTxtRect.anchorMin = Vector2.zero;
            badgeTxtRect.anchorMax = Vector2.one;
            badgeTxtRect.offsetMin = Vector2.zero;
            badgeTxtRect.offsetMax = Vector2.zero;

            var nameGo = new GameObject("ShopName");
            nameGo.transform.SetParent(pillGo.transform, false);
            var nameText = nameGo.AddComponent<Text>();
            nameText.font = ProceduralVisuals.GetUIFont(40);
            nameText.fontSize = 40;
            nameText.fontStyle = FontStyle.Bold;
            nameText.alignment = TextAnchor.MiddleLeft;
            nameText.color = Color.white;
            nameText.text = shopName;
            nameText.horizontalOverflow = HorizontalWrapMode.Overflow;
            var nameRect = nameGo.GetComponent<RectTransform>();
            nameRect.anchorMin = new Vector2(0.36f, 0.46f);
            nameRect.anchorMax = new Vector2(0.97f, 0.95f);
            nameRect.offsetMin = Vector2.zero;
            nameRect.offsetMax = Vector2.zero;

            var countGo = new GameObject("QueueCount");
            countGo.transform.SetParent(pillGo.transform, false);
            _badgeCountText = countGo.AddComponent<Text>();
            _badgeCountText.font = ProceduralVisuals.GetUIFont(32);
            _badgeCountText.fontSize = 32;
            _badgeCountText.fontStyle = FontStyle.Bold;
            _badgeCountText.alignment = TextAnchor.MiddleCenter;
            _badgeCountText.color = _config.mintPrimaryColor;
            var countRect = countGo.GetComponent<RectTransform>();
            countRect.anchorMin = new Vector2(0.04f, 0.04f);
            countRect.anchorMax = new Vector2(0.96f, 0.44f);
            countRect.offsetMin = Vector2.zero;
            countRect.offsetMax = Vector2.zero;
        }

        private void CreateFeedbackRings(Vector3 roadAnchor)
        {
            Texture2D ringTex = ProceduralVisuals.CreateSoftRingTexture(128, 0.72f, 0.94f, 0.16f);

            var warnGo = GameObject.CreatePrimitive(PrimitiveType.Quad);
            warnGo.name = "WarningRing";
            warnGo.transform.SetParent(transform, false);
            warnGo.transform.position = new Vector3(_stackOrigin.x + 0.42f, 0.04f, _stackOrigin.z + 0.22f);
            warnGo.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            Destroy(warnGo.GetComponent<Collider>());
            _warningRingRenderer = warnGo.GetComponent<MeshRenderer>();
            _warningRingRenderer.material = new Material(ProceduralVisuals.CreateSpriteMaterial(_config.warningRedColor, ringTex));
            _warningRing = warnGo.transform;
            warnGo.SetActive(false);

            var sweepGo = GameObject.CreatePrimitive(PrimitiveType.Quad);
            sweepGo.name = "SweepRing";
            sweepGo.transform.SetParent(transform, false);
            sweepGo.transform.position = new Vector3(roadAnchor.x, 0.045f, roadAnchor.z);
            sweepGo.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            Destroy(sweepGo.GetComponent<Collider>());
            _sweepRingRenderer = sweepGo.GetComponent<MeshRenderer>();
            _sweepRingRenderer.material = new Material(ProceduralVisuals.CreateSpriteMaterial(_config.mintPrimaryColor, ringTex));
            _sweepRing = sweepGo.transform;
            sweepGo.SetActive(false);
        }
    }
}
