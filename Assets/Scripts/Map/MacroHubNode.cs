using System.Collections.Generic;
using OneSecondDelivery.Core;
using OneSecondDelivery.Interaction;
using UnityEngine;
using UnityEngine.UI;

namespace OneSecondDelivery.Map
{
    /// <summary>
    /// Phase 2(도시 허브), Phase 3(전국 주요 도시), Phase 4(전세계 메가 허브)를 표현하는 매크로 거점 노드.
    /// 미건설 슬롯(Phase 2)의 클릭 건설, 물리 상자/컨테이너 스택, 병목 경고, 커서 스윕, 노선 스냅 하이라이트를 처리한다.
    /// </summary>
    public sealed class MacroHubNode : MonoBehaviour
    {
        private readonly List<GameObject> _stackBoxes = new List<GameObject>();

        private GameConfig _config;
        private Transform _unlockedVisualRoot;
        private Transform _lockedVisualRoot;
        private Transform _dashedRing;
        private Transform _warningRing;
        private MeshRenderer _warningRingRenderer;
        private Transform _highlightRing;
        private MeshRenderer _highlightRingRenderer;
        private Transform _sweepRing;
        private MeshRenderer _sweepRingRenderer;
        private Text _subLabelText;
        private Image _labelPillImage;

        private float _emergeTimer;
        private float _sweepTimer;
        private float _spawnTimer;
        private bool _isHoveredForRoute;

        public int HubId { get; private set; }
        public GamePhase Phase { get; private set; }
        public string HubName { get; private set; }
        public Vector3 HubPosition { get; private set; }
        public bool IsUnlocked { get; private set; }
        public double BuildCost { get; private set; }
        public bool IsCoastalPort { get; private set; }
        public float PhaseScale { get; private set; }

        // 포트폴리오 거점 특화 (D-3)
        public HubSpecialization Specialization { get; private set; } = HubSpecialization.None;
        public bool CanChooseSpecialization => IsUnlocked && Specialization == HubSpecialization.None;

        /// <summary>이 허브에서 나가는 배달 단가 배율 (수출 거점 +35%).</summary>
        public double PriceMultiplier
        {
            get
            {
                double mult = Specialization == HubSpecialization.ExportHub && _config != null
                    ? 1d + _config.hubExportPriceBonus
                    : 1d;
                return mult;
            }
        }

        /// <summary>이 허브의 주문 공급 배율 (환적 거점 +40%).</summary>
        public double SupplyMultiplier
        {
            get
            {
                return Specialization == HubSpecialization.TransshipmentHub && _config != null
                    ? 1d + _config.hubTransshipSupplyBonus
                    : 1d;
            }
        }

        /// <summary>이 허브에 연결된 노선의 속도 배율 (내수 거점 +25%).</summary>
        public double RouteSpeedMultiplier
        {
            get
            {
                return Specialization == HubSpecialization.DomesticHub && _config != null
                    ? 1d + _config.hubDomesticSpeedBonus
                : 1d;
            }
        }

        public float WaitReduction => Specialization == HubSpecialization.TransshipmentHub && _config != null
            ? _config.hubTransshipWaitReduction
            : 0f;

        public void SetSpecialization(HubSpecialization spec)
        {
            if (spec == HubSpecialization.None) return;
            Specialization = spec;
            RefreshLabel();
        }

        public void ResetSpecialization()
        {
            Specialization = HubSpecialization.None;
            RefreshLabel();
        }

        public int QueuedParcels { get; private set; }
        public int MaxQueuedParcels => Phase switch
        {
            GamePhase.City => 70,
            GamePhase.Metro => 80,
            GamePhase.National => 95,
            GamePhase.Continental => 110,
            GamePhase.Global => 120,
            _ => 45
        };

        /// <summary>평균 스폰 수량 (도시 1 / 수도권 1.5 / 전국 2 / 대륙 2.5 / 세계 3).</summary>
        public float SpawnBatchAverage => Phase switch
        {
            GamePhase.City => 1f,
            GamePhase.Metro => _config != null ? _config.metroHubSpawnBatch : 1.5f,
            GamePhase.National => 2f,
            GamePhase.Continental => _config != null ? _config.continentalHubSpawnBatch : 2.5f,
            GamePhase.Global => 3f,
            _ => 1f
        };

        /// <summary>소수 배치를 누적해 정수로 내보내는 스폰 수량.</summary>
        public int SpawnBatch
        {
            get
            {
                float avg = SpawnBatchAverage;
                _spawnAccumulator += avg;
                int whole = Mathf.FloorToInt(_spawnAccumulator);
                if (whole <= 0) return 0;
                _spawnAccumulator -= whole;
                return whole;
            }
        }

        private float _spawnAccumulator = 0.5f;

        /// <summary>스폰 간격(초). Phase가 올라갈수록 조금 빨라진다.</summary>
        public float SpawnInterval => Phase switch
        {
            GamePhase.City => 1.65f,
            GamePhase.Metro => _config != null ? _config.metroHubSpawnInterval : 1.5f,
            GamePhase.National => 1.35f,
            GamePhase.Continental => _config != null ? _config.continentalHubSpawnInterval : 1.25f,
            GamePhase.Global => 1.10f,
            _ => 1.65f
        };

        public void Initialize(
            int hubId,
            GamePhase phase,
            string hubName,
            Vector3 position,
            bool startUnlocked,
            double buildCost,
            bool isCoastalPort,
            GameConfig config)
        {
            HubId = hubId;
            Phase = phase;
            HubName = hubName;
            HubPosition = position;
            IsUnlocked = startUnlocked;
            BuildCost = buildCost;
            IsCoastalPort = isCoastalPort;
            _config = config;
            PhaseScale = config.GetPhaseScale(phase);

            transform.position = position;

            BuildUnlockedVisual();
            BuildLockedSlotVisual();
            BuildFeedbackRings();
            BuildParcelStack();
            BuildWorldLabel();

            QueuedParcels = startUnlocked ? 4 : 0;
            _spawnTimer = Random.Range(0.2f, 1.0f);
            ApplyUnlockVisualState(immediate: true);
            RefreshStackVisuals();
            RefreshLabel();
        }

        public void SetUnlockedImmediate(bool unlocked)
        {
            IsUnlocked = unlocked;
            if (unlocked && QueuedParcels == 0)
            {
                QueuedParcels = 4;
            }
            ApplyUnlockVisualState(immediate: true);
            RefreshStackVisuals();
            RefreshLabel();
        }

        public bool TryBuildWithMoney()
        {
            if (IsUnlocked || GameManager.Instance == null)
            {
                return false;
            }

            if (!GameManager.Instance.TrySpendMoney(BuildCost))
            {
                return false;
            }

            IsUnlocked = true;
            QueuedParcels = 6;
            _emergeTimer = 0.45f;
            ApplyUnlockVisualState(immediate: false);
            RefreshStackVisuals();
            RefreshLabel();

            Feedback.ProceduralAudioManager.Instance?.PlayUpgradeChime();
            Visuals.VfxParticleManager.Instance?.PlayDeliveryBurst(
                HubPosition,
                _config.GetPhaseAccentColor(Phase),
                PhaseScale,
                big: true);
            Feedback.FloatingTextManager.Instance?.ShowCustomText(
                HubPosition + Vector3.up * (2.6f * PhaseScale),
                $"{HubName} 허브 개통!",
                _config.GetPhaseAccentColor(Phase),
                1.15f);
            return true;
        }

        public void EnqueueParcels(int amount)
        {
            if (!IsUnlocked || amount <= 0) return;
            QueuedParcels = Mathf.Min(MaxQueuedParcels, QueuedParcels + amount);
            RefreshStackVisuals();
            RefreshLabel();
        }

        public int TakeParcels(int maxTake)
        {
            if (!IsUnlocked || QueuedParcels <= 0 || maxTake <= 0) return 0;
            int taken = Mathf.Min(maxTake, QueuedParcels);
            QueuedParcels -= taken;
            RefreshStackVisuals();
            RefreshLabel();
            return taken;
        }

        public int SweepParcels(int maxSweep)
        {
            if (!IsUnlocked || QueuedParcels <= 0) return 0;
            int swept = Mathf.Min(maxSweep, QueuedParcels);
            QueuedParcels -= swept;
            _sweepTimer = 0.40f;
            if (_sweepRing != null)
            {
                _sweepRing.gameObject.SetActive(true);
                _sweepRing.localScale = Vector3.one * (1.8f * PhaseScale);
            }
            RefreshStackVisuals();
            RefreshLabel();
            return swept;
        }

        public void SetRouteHighlight(bool highlighted)
        {
            _isHoveredForRoute = highlighted;
            if (_highlightRing != null)
            {
                _highlightRing.gameObject.SetActive(highlighted);
            }
        }

        private void Update()
        {
            if (_config == null || GameManager.Instance == null || GameManager.Instance.IsTitleOpen)
            {
                return;
            }

            if (IsUnlocked && (int)GameManager.Instance.HighestUnlockedPhase >= (int)Phase)
            {
                float interval = SpawnInterval;

                float mult = (float)GameManager.Instance.OrderSpawnMultiplier
                    * (float)SupplyMultiplier
                    * (float)GameManager.Instance.GetPhaseSupplyMultiplier(Phase);
                if (FeverAndRushManager.Instance != null)
                {
                    mult *= FeverAndRushManager.Instance.CurrentOrderSpawnMultiplier;
                }

                _spawnTimer += Time.deltaTime * mult;
                if (_spawnTimer >= interval)
                {
                    _spawnTimer -= interval * Random.Range(0.85f, 1.15f);
                    int batch = SpawnBatch;
                    if (batch > 0) EnqueueParcels(batch);
                }
            }

            if (!IsUnlocked && _dashedRing != null)
            {
                _dashedRing.Rotate(0f, 0f, 14f * Time.deltaTime, Space.Self);
                bool canAfford = GameManager.Instance.Money >= BuildCost;
                float pulse = canAfford ? 1f + Mathf.Sin(Time.time * 5f) * 0.06f : 1f;
                _dashedRing.localScale = Vector3.one * (3.6f * PhaseScale * pulse);
                if (_labelPillImage != null)
                {
                    _labelPillImage.color = canAfford ? _config.phase2OrangeColor : new Color(0.22f, 0.25f, 0.30f, 0.92f);
                }
            }

            if (_emergeTimer > 0f && _unlockedVisualRoot != null)
            {
                _emergeTimer -= Time.deltaTime;
                float t = 1f - Mathf.Clamp01(_emergeTimer / 0.45f);
                float bounce = Mathf.Sin(t * Mathf.PI * 0.65f) * 1.15f;
                float yScale = t < 0.8f ? bounce : Mathf.Lerp(bounce, 1f, (t - 0.8f) / 0.2f);
                _unlockedVisualRoot.localScale = new Vector3(PhaseScale, PhaseScale * Mathf.Max(0.1f, yScale), PhaseScale);
                if (_emergeTimer <= 0f)
                {
                    _unlockedVisualRoot.localScale = Vector3.one * PhaseScale;
                }
            }

            UpdateWarningAndSweepRings();
        }

        private void UpdateWarningAndSweepRings()
        {
            if (_warningRing != null && _warningRingRenderer != null)
            {
                bool showWarning = IsUnlocked && QueuedParcels >= 8;
                if (_warningRing.gameObject.activeSelf != showWarning)
                {
                    _warningRing.gameObject.SetActive(showWarning);
                }

                if (showWarning)
                {
                    float pulse = 0.5f + 0.5f * Mathf.Sin(Time.time * 6f);
                    float s = Mathf.Lerp(3.2f, 4.4f, pulse) * PhaseScale;
                    _warningRing.localScale = new Vector3(s, s, 1f);
                    Color c = _config.warningRedColor;
                    c.a = Mathf.Lerp(0.35f, 0.88f, pulse);
                    _warningRingRenderer.material.color = c;
                }
            }

            if (_sweepTimer > 0f && _sweepRing != null && _sweepRingRenderer != null)
            {
                _sweepTimer -= Time.deltaTime;
                float t = 1f - Mathf.Clamp01(_sweepTimer / 0.40f);
                float s = Mathf.Lerp(2.0f, 6.2f, t) * PhaseScale;
                _sweepRing.localScale = new Vector3(s, s, 1f);
                Color c = _config.GetPhaseAccentColor(Phase);
                c.a = Mathf.Lerp(0.92f, 0f, t);
                _sweepRingRenderer.material.color = c;
                if (_sweepTimer <= 0f)
                {
                    _sweepRing.gameObject.SetActive(false);
                }
            }

            if (_isHoveredForRoute && _highlightRing != null)
            {
                float s = (3.9f + Mathf.Sin(Time.time * 10f) * 0.25f) * PhaseScale;
                _highlightRing.localScale = new Vector3(s, s, 1f);
            }
        }

        private void ApplyUnlockVisualState(bool immediate)
        {
            if (_unlockedVisualRoot != null)
            {
                _unlockedVisualRoot.gameObject.SetActive(IsUnlocked);
                if (immediate)
                {
                    _unlockedVisualRoot.localScale = Vector3.one * PhaseScale;
                }
            }
            if (_lockedVisualRoot != null)
            {
                _lockedVisualRoot.gameObject.SetActive(!IsUnlocked);
            }
            if (_labelPillImage != null)
            {
                _labelPillImage.color = IsUnlocked ? _config.shopTagBgColor : new Color(0.24f, 0.27f, 0.32f, 0.92f);
            }
        }

        private void RefreshStackVisuals()
        {
            int visibleCount = IsUnlocked ? Mathf.Min(_stackBoxes.Count, Mathf.CeilToInt(QueuedParcels * 0.5f)) : 0;
            if (IsUnlocked && QueuedParcels > 0 && visibleCount == 0) visibleCount = 1;

            for (int i = 0; i < _stackBoxes.Count; i++)
            {
                if (_stackBoxes[i] != null)
                {
                    _stackBoxes[i].SetActive(i < visibleCount);
                }
            }
        }

        private void RefreshLabel()
        {
            if (_subLabelText == null) return;
            if (!IsUnlocked)
            {
                _subLabelText.text = $"건설 {NumberFormatter.FormatMoney(BuildCost)}";
                _subLabelText.color = Color.white;
            }
            else
            {
                _subLabelText.text = QueuedParcels > 0 ? $"보유 물량 {QueuedParcels}" : "원활";
                if (Specialization != HubSpecialization.None)
                {
                    string tag = Specialization switch
                    {
                        HubSpecialization.ExportHub => "수출 거점 +35%",
                        HubSpecialization.TransshipmentHub => "환적 거점 +40%",
                        _ => "내수 거점 +25%속도"
                    };
                    _subLabelText.text = QueuedParcels > 0 ? $"{tag} · {QueuedParcels}" : tag;
                }
                _subLabelText.color = QueuedParcels >= 8
                    ? new Color(1f, 0.54f, 0.54f, 1f)
                    : _config.GetPhaseAccentColor(Phase);
            }
        }

        private void BuildUnlockedVisual()
        {
            var root = new GameObject("UnlockedHubVisual");
            root.transform.SetParent(transform, false);
            _unlockedVisualRoot = root.transform;

            Color accent = _config.GetPhaseAccentColor(Phase);
            Material whiteMat = ProceduralVisuals.CreateLitMaterial(Color.white, 0.16f);
            Material charcoalMat = ProceduralVisuals.CreateLitMaterial(_config.charcoalColor, 0.20f);
            Material accentMat = ProceduralVisuals.CreateLitMaterial(accent, 0.24f);
            Material glowMat = ProceduralVisuals.CreateEmissiveMaterial(accent, accent, 1.9f);

            // 원형 플랫폼 패드
            CreatePart("BasePad", root.transform, PrimitiveType.Cylinder, new Vector3(0f, 0.08f, 0f), new Vector3(2.8f, 0.08f, 2.8f), charcoalMat);
            CreatePart("AccentRing", root.transform, PrimitiveType.Cylinder, new Vector3(0f, 0.14f, 0f), new Vector3(2.4f, 0.04f, 2.4f), accentMat);

            if (Phase == GamePhase.City)
            {
                // 물류 허브 창고 + 오피스 타워
                CreatePart("Warehouse", root.transform, PrimitiveType.Cube, new Vector3(-0.35f, 0.55f, 0f), new Vector3(1.1f, 0.85f, 1.4f), whiteMat);
                CreatePart("WarehouseRoof", root.transform, PrimitiveType.Cube, new Vector3(-0.35f, 1.02f, 0f), new Vector3(1.18f, 0.12f, 1.48f), accentMat);
                CreatePart("Tower", root.transform, PrimitiveType.Cube, new Vector3(0.45f, 0.85f, 0.25f), new Vector3(0.65f, 1.45f, 0.65f), whiteMat);
                CreatePart("Beacon", root.transform, PrimitiveType.Sphere, new Vector3(0.45f, 1.72f, 0.25f), new Vector3(0.28f, 0.28f, 0.28f), glowMat);
            }
            else if (Phase == GamePhase.Metro)
            {
                // 수도권: 전철 역사 + 승강장 지붕 + 파란 역명 비콘
                CreatePart("StationHall", root.transform, PrimitiveType.Cube, new Vector3(-0.2f, 0.42f, -0.1f), new Vector3(1.35f, 0.62f, 0.95f), whiteMat);
                CreatePart("PlatformRoof", root.transform, PrimitiveType.Cube, new Vector3(-0.2f, 0.82f, -0.1f), new Vector3(1.55f, 0.10f, 1.15f), accentMat);
                CreatePart("RailTrackA", root.transform, PrimitiveType.Cube, new Vector3(0f, 0.06f, 0.62f), new Vector3(2.4f, 0.06f, 0.10f), charcoalMat);
                CreatePart("RailTrackB", root.transform, PrimitiveType.Cube, new Vector3(0f, 0.06f, 0.88f), new Vector3(2.4f, 0.06f, 0.10f), charcoalMat);
                CreatePart("SignBoard", root.transform, PrimitiveType.Cube, new Vector3(0.75f, 1.15f, 0.35f), new Vector3(0.12f, 0.55f, 0.12f), accentMat);
                CreatePart("Beacon", root.transform, PrimitiveType.Sphere, new Vector3(0.75f, 1.5f, 0.35f), new Vector3(0.26f, 0.26f, 0.26f), glowMat);
            }
            else if (Phase == GamePhase.National)
            {
                // 전국 거점 도시: 스카이라인 클러스터 + 아치형 터미널
                CreatePart("MainTower", root.transform, PrimitiveType.Cube, new Vector3(0f, 1.05f, 0.2f), new Vector3(0.75f, 1.9f, 0.75f), whiteMat);
                CreatePart("SubTowerL", root.transform, PrimitiveType.Cube, new Vector3(-0.65f, 0.68f, -0.2f), new Vector3(0.55f, 1.15f, 0.55f), whiteMat);
                CreatePart("SubTowerR", root.transform, PrimitiveType.Cube, new Vector3(0.65f, 0.55f, -0.25f), new Vector3(0.55f, 0.90f, 0.55f), whiteMat);
                CreatePart("StationRoof", root.transform, PrimitiveType.Cube, new Vector3(0f, 0.62f, -0.55f), new Vector3(1.3f, 0.14f, 0.65f), accentMat);
                CreatePart("SpireBeacon", root.transform, PrimitiveType.Sphere, new Vector3(0f, 2.18f, 0.2f), new Vector3(0.34f, 0.34f, 0.34f), glowMat);
            }
            else if (Phase == GamePhase.Continental)
            {
                // 대륙: 국제 물류 터미널 + 환적 크레인 + 국제선 비콘
                CreatePart("DutyFreeBlock", root.transform, PrimitiveType.Cube, new Vector3(-0.55f, 0.5f, 0.1f), new Vector3(0.9f, 0.75f, 1.1f), whiteMat);
                CreatePart("TerminalTower", root.transform, PrimitiveType.Cube, new Vector3(0.35f, 1.1f, -0.15f), new Vector3(0.55f, 2.0f, 0.55f), whiteMat);
                CreatePart("TerminalCap", root.transform, PrimitiveType.Cube, new Vector3(0.35f, 2.15f, -0.15f), new Vector3(0.85f, 0.16f, 0.85f), accentMat);
                CreatePart("CraneMast", root.transform, PrimitiveType.Cube, new Vector3(0.9f, 0.85f, 0.65f), new Vector3(0.14f, 1.45f, 0.14f), accentMat);
                CreatePart("CraneBoom", root.transform, PrimitiveType.Cube, new Vector3(1.25f, 1.5f, 0.65f), new Vector3(0.9f, 0.12f, 0.14f), accentMat);
                CreatePart("Beacon", root.transform, PrimitiveType.Sphere, new Vector3(0.35f, 2.45f, -0.15f), new Vector3(0.3f, 0.3f, 0.3f), glowMat);
            }
            else
            {
                // 글로벌 메가 허브: 관제탑 + 크레인 + 대륙 간 비콘
                CreatePart("Terminal", root.transform, PrimitiveType.Cube, new Vector3(-0.45f, 0.52f, -0.25f), new Vector3(1.35f, 0.78f, 0.95f), whiteMat);
                CreatePart("ControlTower", root.transform, PrimitiveType.Cylinder, new Vector3(0.55f, 1.15f, 0.35f), new Vector3(0.32f, 1.05f, 0.32f), whiteMat);
                CreatePart("ControlDeck", root.transform, PrimitiveType.Cylinder, new Vector3(0.55f, 2.15f, 0.35f), new Vector3(0.72f, 0.18f, 0.72f), accentMat);
                CreatePart("Beacon", root.transform, PrimitiveType.Sphere, new Vector3(0.55f, 2.48f, 0.35f), new Vector3(0.34f, 0.34f, 0.34f), glowMat);

                if (IsCoastalPort)
                {
                    CreatePart("CraneMast", root.transform, PrimitiveType.Cube, new Vector3(-0.7f, 0.9f, 0.65f), new Vector3(0.16f, 1.4f, 0.16f), accentMat);
                    CreatePart("CraneBoom", root.transform, PrimitiveType.Cube, new Vector3(-0.3f, 1.5f, 0.65f), new Vector3(1.15f, 0.14f, 0.16f), accentMat);
                }
            }
        }

        private void BuildLockedSlotVisual()
        {
            var root = new GameObject("LockedSlotVisual");
            root.transform.SetParent(transform, false);
            _lockedVisualRoot = root.transform;

            Texture2D dashTex = ProceduralVisuals.CreateDashedRingTexture(256, 16);
            var quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            quad.name = "BuildableDashedRing";
            quad.transform.SetParent(root.transform, false);
            quad.transform.localPosition = new Vector3(0f, 0.08f, 0f);
            quad.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            quad.transform.localScale = Vector3.one * (3.6f * PhaseScale);
            Destroy(quad.GetComponent<Collider>());
            quad.GetComponent<MeshRenderer>().sharedMaterial =
                ProceduralVisuals.CreateSpriteMaterial(_config.phase2OrangeColor, dashTex);
            _dashedRing = quad.transform;
        }

        private void BuildFeedbackRings()
        {
            Texture2D ringTex = ProceduralVisuals.CreateSoftRingTexture(128, 0.72f, 0.94f, 0.18f);

            var warnGo = GameObject.CreatePrimitive(PrimitiveType.Quad);
            warnGo.name = "WarningRing";
            warnGo.transform.SetParent(transform, false);
            warnGo.transform.localPosition = new Vector3(0f, 0.09f, 0f);
            warnGo.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            Destroy(warnGo.GetComponent<Collider>());
            _warningRingRenderer = warnGo.GetComponent<MeshRenderer>();
            _warningRingRenderer.material = new Material(ProceduralVisuals.CreateSpriteMaterial(_config.warningRedColor, ringTex));
            _warningRing = warnGo.transform;
            warnGo.SetActive(false);

            var hiGo = GameObject.CreatePrimitive(PrimitiveType.Quad);
            hiGo.name = "RouteHighlightRing";
            hiGo.transform.SetParent(transform, false);
            hiGo.transform.localPosition = new Vector3(0f, 0.11f, 0f);
            hiGo.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            Destroy(hiGo.GetComponent<Collider>());
            _highlightRingRenderer = hiGo.GetComponent<MeshRenderer>();
            _highlightRingRenderer.material = new Material(ProceduralVisuals.CreateSpriteMaterial(_config.boostedRouteLineColor, ringTex));
            _highlightRing = hiGo.transform;
            hiGo.SetActive(false);

            var sweepGo = GameObject.CreatePrimitive(PrimitiveType.Quad);
            sweepGo.name = "SweepRing";
            sweepGo.transform.SetParent(transform, false);
            sweepGo.transform.localPosition = new Vector3(0f, 0.12f, 0f);
            sweepGo.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            Destroy(sweepGo.GetComponent<Collider>());
            _sweepRingRenderer = sweepGo.GetComponent<MeshRenderer>();
            _sweepRingRenderer.material = new Material(ProceduralVisuals.CreateSpriteMaterial(_config.GetPhaseAccentColor(Phase), ringTex));
            _sweepRing = sweepGo.transform;
            sweepGo.SetActive(false);
        }

        private void BuildParcelStack()
        {
            var stackRoot = new GameObject("HubParcelStack").transform;
            stackRoot.SetParent(transform, false);
            stackRoot.localPosition = new Vector3(1.85f * PhaseScale, 0f, -0.85f * PhaseScale);

            Material boxMat = ProceduralVisuals.CreateLitMaterial(_config.parcelBoxColor, 0.15f);
            for (int i = 0; i < 18; i++)
            {
                int layer = i / 6;
                int inLayer = i % 6;
                int col = inLayer % 3;
                int row = inLayer / 3;

                var box = GameObject.CreatePrimitive(PrimitiveType.Cube);
                box.name = $"StackBox_{i}";
                box.transform.SetParent(stackRoot, false);
                box.transform.localPosition = new Vector3(col * 0.44f, 0.18f + layer * 0.32f, row * 0.44f) * PhaseScale;
                box.transform.localScale = new Vector3(0.38f, 0.28f, 0.38f) * PhaseScale;
                Destroy(box.GetComponent<Collider>());
                box.GetComponent<MeshRenderer>().sharedMaterial = boxMat;
                box.SetActive(false);
                _stackBoxes.Add(box);
            }
        }

        private void BuildWorldLabel()
        {
            var canvasGo = new GameObject($"HubLabel_{HubName}");
            canvasGo.transform.SetParent(transform, false);
            canvasGo.transform.localPosition = new Vector3(0f, 3.2f * PhaseScale, 0f);
            canvasGo.transform.rotation = Quaternion.Euler(56f, 0f, 0f);
            canvasGo.transform.localScale = Vector3.one * (0.024f * PhaseScale);

            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.sortingOrder = 15 + (int)Phase * 2;
            canvas.GetComponent<RectTransform>().sizeDelta = new Vector2(210f, 82f);

            Sprite rounded = ProceduralVisuals.CreateRoundedSprite(96, 64, 24);

            var pillGo = new GameObject("Pill");
            pillGo.transform.SetParent(canvasGo.transform, false);
            _labelPillImage = pillGo.AddComponent<Image>();
            _labelPillImage.sprite = rounded;
            _labelPillImage.type = Image.Type.Sliced;
            _labelPillImage.color = _config.shopTagBgColor;
            var pillRect = pillGo.GetComponent<RectTransform>();
            pillRect.sizeDelta = new Vector2(204f, 70f);

            var titleGo = new GameObject("HubName");
            titleGo.transform.SetParent(pillGo.transform, false);
            var title = titleGo.AddComponent<Text>();
            title.font = ProceduralVisuals.GetUIFont(24);
            title.fontSize = 24;
            title.fontStyle = FontStyle.Bold;
            title.alignment = TextAnchor.MiddleCenter;
            title.color = Color.white;
            title.text = HubName;
            title.horizontalOverflow = HorizontalWrapMode.Overflow;
            var titleRect = titleGo.GetComponent<RectTransform>();
            titleRect.anchorMin = new Vector2(0f, 0.40f);
            titleRect.anchorMax = new Vector2(1f, 0.96f);
            titleRect.offsetMin = Vector2.zero;
            titleRect.offsetMax = Vector2.zero;

            var subGo = new GameObject("HubSub");
            subGo.transform.SetParent(pillGo.transform, false);
            _subLabelText = subGo.AddComponent<Text>();
            _subLabelText.font = ProceduralVisuals.GetUIFont(17);
            _subLabelText.fontSize = 17;
            _subLabelText.fontStyle = FontStyle.Bold;
            _subLabelText.alignment = TextAnchor.MiddleCenter;
            _subLabelText.horizontalOverflow = HorizontalWrapMode.Overflow;
            var subRect = subGo.GetComponent<RectTransform>();
            subRect.anchorMin = new Vector2(0f, 0.04f);
            subRect.anchorMax = new Vector2(1f, 0.46f);
            subRect.offsetMin = Vector2.zero;
            subRect.offsetMax = Vector2.zero;
        }

        private static GameObject CreatePart(
            string name,
            Transform parent,
            PrimitiveType primitive,
            Vector3 localPos,
            Vector3 localScale,
            Material material)
        {
            var go = GameObject.CreatePrimitive(primitive);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = localScale;
            Destroy(go.GetComponent<Collider>());
            go.GetComponent<MeshRenderer>().sharedMaterial = material;
            return go;
        }
    }
}
