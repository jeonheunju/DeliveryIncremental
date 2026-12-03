using System.Collections.Generic;
using OneSecondDelivery.Core;
using OneSecondDelivery.Courier;
using OneSecondDelivery.Feedback;
using OneSecondDelivery.Map;
using OneSecondDelivery.Visuals;
using UnityEngine;

namespace OneSecondDelivery.Interaction
{
    /// <summary>
    /// 4개 Phase 전체에서 동작하는 커서 가속 오라, 상자 스윕(강제 상차) 및 Phase 4 제트기류 브러시를 제어한다.
    /// </summary>
    public sealed class CursorAuraController : MonoBehaviour
    {
        private sealed class JetstreamSegment
        {
            public Vector3 Position;
            public float RemainingLife;
        }

        private readonly Dictionary<int, float> _nodeSweepCooldowns = new Dictionary<int, float>();
        private readonly List<JetstreamSegment> _jetstreamNodes = new List<JetstreamSegment>(48);
        private readonly Plane _groundPlane = new Plane(Vector3.up, Vector3.zero);

        private GameConfig _config;
        private WorldPhaseMapController _worldMap;
        private CourierManager _courierManager;
        private RouteNetworkController _routeController;
        private Camera _camera;

        private Transform _auraVisual;
        private MeshRenderer _auraRenderer;
        private Material _auraMaterial;
        private LineRenderer _jetstreamLine;
        private Vector3 _worldCursorPos;
        private Vector3 _prevCursorPos;
        private Vector3 _lastJetNodePos;
        private bool _hasValidCursor;
        private float _currentVisualRadius;
        private float _jetSparkTimer;

        public Vector3 WorldCursorPosition => _worldCursorPos;

        public void Initialize(
            GameConfig config,
            WorldPhaseMapController worldMap,
            CourierManager courierManager,
            RouteNetworkController routeController,
            Camera targetCamera)
        {
            _config = config;
            _worldMap = worldMap;
            _courierManager = courierManager;
            _routeController = routeController;
            _camera = targetCamera != null ? targetCamera : Camera.main;

            _currentVisualRadius = config.baseAuraRadius;
            CreateAuraVisual();
            CreateJetstreamLine();
        }

        private void Update()
        {
            if (_config == null || _camera == null || GameManager.Instance == null) return;

            bool blocked = GameManager.Instance.IsTitleOpen || GameManager.Instance.IsSkillTreeOpen || GameManager.Instance.IsEndingPlaying;
            if (_auraVisual != null && _auraVisual.gameObject.activeSelf == blocked)
            {
                _auraVisual.gameObject.SetActive(!blocked);
            }

            if (blocked)
            {
                ClearJetstream();
                return;
            }

            UpdateCursorWorldPosition();
            if (!_hasValidCursor) return;

            GamePhase viewing = GameManager.Instance.ViewingPhase;
            bool blackholeActive = GameManager.Instance.MagneticBlackholeLevel > 0 && InputAdapter.GetMouseRightHeld() && !InputAdapter.IsPointerOverUI();
            float targetRadius = GameManager.Instance.GetAuraRadiusForPhase(viewing) * (blackholeActive ? (2.2f + GameManager.Instance.MagneticBlackholeLevel * 0.5f) : 1f);
            // B [특이점 붕괴]: 홀드 완료 시 흡입 반경 x2.5
            if (ActiveSkillController.Instance != null && ActiveSkillController.Instance.IsSingularityActive)
            {
                targetRadius *= GameManager.Instance.Config.singularityRadiusMultiplier;
            }
            _currentVisualRadius = Mathf.Lerp(_currentVisualRadius, targetRadius, Mathf.Clamp01(Time.deltaTime * 10f));

            bool boostedAny = false;
            if (viewing == GamePhase.Neighborhood)
            {
                boostedAny = ApplyAuraToNeighborhoodCouriers(targetRadius);
                if (!InputAdapter.IsPointerOverUI())
                {
                    TrySweepNeighborhoodShops(targetRadius);
                }
            }
            else
            {
                boostedAny = ApplyAuraToMacroAgents(viewing, targetRadius);
                if (!InputAdapter.IsPointerOverUI())
                {
                    TrySweepMacroHubs(viewing, targetRadius);
                }
            }

            bool hideNeighborhoodCursorRing = viewing == GamePhase.Neighborhood && !blackholeActive && !InputAdapter.GetMouseLeftHeld();
            if (_auraVisual != null && _auraVisual.gameObject.activeSelf == hideNeighborhoodCursorRing)
            {
                _auraVisual.gameObject.SetActive(!hideNeighborhoodCursorRing);
            }

            UpdateJetstreamBrush(viewing);
            if (!hideNeighborhoodCursorRing)
            {
                UpdateAuraVisual(boostedAny || blackholeActive, viewing);
            }
            _prevCursorPos = _worldCursorPos;
        }

        private void UpdateCursorWorldPosition()
        {
            Vector2 screenPos = InputAdapter.GetMouseScreenPosition();
            Ray ray = _camera.ScreenPointToRay(screenPos);
            if (_groundPlane.Raycast(ray, out float enter))
            {
                Vector3 hitPoint = ray.GetPoint(enter);
                hitPoint.y = 0f;
                if (!_hasValidCursor)
                {
                    _worldCursorPos = hitPoint;
                    _prevCursorPos = hitPoint;
                    _lastJetNodePos = hitPoint;
                    _hasValidCursor = true;
                }
                else
                {
                    _worldCursorPos = Vector3.Lerp(_worldCursorPos, hitPoint, Mathf.Clamp01(Time.deltaTime * 34f));
                }
            }
        }

        private bool ApplyAuraToNeighborhoodCouriers(float radius)
        {
            if (_courierManager == null) return false;

            IReadOnlyList<CourierAgent> couriers = _courierManager.ActiveCouriers;
            float sqrRadius = radius * radius;
            float speedMult = GameManager.Instance.AuraSpeedMultiplier;
            bool any = false;

            for (int i = 0; i < couriers.Count; i++)
            {
                Vector3 d = couriers[i].transform.position - _worldCursorPos;
                d.y = 0f;
                if (d.sqrMagnitude <= sqrRadius)
                {
                    couriers[i].ApplyAuraBoost(speedMult);
                    any = true;
                }
            }
            if (any) GameManager.Instance.NotifyOnboardingBoost();
            return any;
        }

        private void TrySweepNeighborhoodShops(float radius)
        {
            NeighborhoodMapGenerator map = _worldMap != null ? _worldMap.NeighborhoodMap : null;
            if (map == null || _courierManager == null) return;

            float cursorSpeed = (_worldCursorPos - _prevCursorPos).magnitude / Mathf.Max(0.001f, Time.deltaTime);
            bool sweepTriggered = cursorSpeed > 1.2f || InputAdapter.GetMouseLeftDown() || InputAdapter.GetMouseLeftHeld();
            if (!sweepTriggered) return;

            IReadOnlyList<ShopNode> shops = map.Shops;
            float sqrRange = (radius + 1.2f) * (radius + 1.2f);
            int popCount = GameManager.Instance.SweepParcelsPerPop;

            for (int i = 0; i < shops.Count; i++)
            {
                ShopNode shop = shops[i];
                if (!shop.HasWaitingParcels) continue;

                Vector3 d = shop.StackCenter - _worldCursorPos;
                d.y = 0f;
                if (d.sqrMagnitude > sqrRange) continue;

                if (_nodeSweepCooldowns.TryGetValue(shop.NodeId, out float nextTime) && Time.time < nextTime) continue;

                bool didSweep = false;
                for (int p = 0; p < popCount; p++)
                {
                    CourierAgent target = _courierManager.FindBestSweepTarget(shop.StackCenter, _config.sweepTransferRange);
                    if (target != null && target.TryAcceptSweepParcel(shop))
                    {
                        didSweep = true;
                    }
                    else
                    {
                        break;
                    }
                }

                if (didSweep)
                {
                    _nodeSweepCooldowns[shop.NodeId] = Time.time + _config.auraSweepCooldown;
                    shop.NotifySweepEffect();
                    GameManager.Instance.NotifyOnboardingSweep();
                    GameManager.Instance.NotifySweep();
                    FloatingTextManager.Instance?.ShowSweepText(shop.StackCenter + Vector3.up * 0.85f, "SWEEP!");
                    ProceduralAudioManager.Instance?.PlaySweepPop();
                }
            }
        }

        private bool ApplyAuraToMacroAgents(GamePhase phase, float radius)
        {
            if (_routeController == null) return false;

            IReadOnlyList<MacroTransportAgent> agents = _routeController.GetAgentsInPhase(phase);
            float sqrRadius = radius * radius;
            float speedMult = GameManager.Instance.AuraSpeedMultiplier;
            float revMult = GameManager.Instance.AuraRevenueMultiplier;
            bool any = false;

            for (int i = 0; i < agents.Count; i++)
            {
                MacroTransportAgent agent = agents[i];
                if (agent == null) continue;
                Vector3 d = agent.transform.position - _worldCursorPos;
                d.y = 0f;
                if (d.sqrMagnitude <= sqrRadius)
                {
                    agent.ApplyBoost(speedMult, revMult);
                    any = true;
                }
            }
            return any;
        }

        private void TrySweepMacroHubs(GamePhase phase, float radius)
        {
            if (_worldMap == null) return;

            float cursorSpeed = (_worldCursorPos - _prevCursorPos).magnitude / Mathf.Max(0.001f, Time.deltaTime);
            if (cursorSpeed < 2.5f * _config.GetPhaseScale(phase) && !InputAdapter.GetMouseLeftHeld())
            {
                return;
            }

            IReadOnlyList<MacroHubNode> hubs = _worldMap.GetHubsInPhase(phase);
            float effRadius = radius + 2.5f * _config.GetPhaseScale(phase);
            float sqrRange = effRadius * effRadius;
            int sweepAmt = 2 + GameManager.Instance.SweepParcelsPerPop * 2;

            for (int i = 0; i < hubs.Count; i++)
            {
                MacroHubNode hub = hubs[i];
                if (!hub.IsUnlocked || hub.QueuedParcels <= 0) continue;

                Vector3 d = hub.HubPosition - _worldCursorPos;
                d.y = 0f;
                if (d.sqrMagnitude > sqrRange) continue;

                if (_nodeSweepCooldowns.TryGetValue(hub.HubId, out float nextTime) && Time.time < nextTime) continue;

                int swept = hub.SweepParcels(sweepAmt);
                if (swept > 0)
                {
                    _nodeSweepCooldowns[hub.HubId] = Time.time + _config.auraSweepCooldown * 1.4f;
                    double baseReward = GameManager.Instance.GetPhaseBaseReward(phase) * 0.45d;
                    if (ActiveSkillController.Instance != null)
                    {
                        baseReward *= ActiveSkillController.Instance.SingularityPriceMultiplier;
                    }
                    GameManager.Instance.RegisterDelivery(
                        hub.HubPosition + Vector3.up * (2.5f * _config.GetPhaseScale(phase)),
                        swept,
                        baseReward,
                        wasBoosted: true,
                        isGolden: false,
                        phase,
                        playAudio: false);
                    ProceduralAudioManager.Instance?.PlaySweepPop();
                }
            }
        }

        private void UpdateJetstreamBrush(GamePhase viewing)
        {
            if (viewing != GamePhase.Global)
            {
                ClearJetstream();
                return;
            }

            float dt = Time.deltaTime;
            for (int i = _jetstreamNodes.Count - 1; i >= 0; i--)
            {
                _jetstreamNodes[i].RemainingLife -= dt;
                if (_jetstreamNodes[i].RemainingLife <= 0f)
                {
                    _jetstreamNodes.RemoveAt(i);
                }
            }

            float jetLife = 3.2f + GameManager.Instance.JetstreamLevel * 1.4f;
            float moveDist = Vector3.Distance(_worldCursorPos, _lastJetNodePos);
            if (moveDist > 16f && !InputAdapter.IsPointerOverUI())
            {
                _jetstreamNodes.Add(new JetstreamSegment
                {
                    Position = _worldCursorPos + Vector3.up * 0.35f,
                    RemainingLife = jetLife
                });
                if (_jetstreamNodes.Count > 36)
                {
                    _jetstreamNodes.RemoveAt(0);
                }
                _lastJetNodePos = _worldCursorPos;
            }

            // 제트기류 반경 안의 모든 선박·비행기 초음속 가속!
            if (_jetstreamNodes.Count > 0 && _routeController != null)
            {
                IReadOnlyList<MacroTransportAgent> globalAgents = _routeController.GetAgentsInPhase(GamePhase.Global);
                float jetRadius = 38f + GameManager.Instance.JetstreamLevel * 14f;
                float sqrJet = jetRadius * jetRadius;
                float jetSpeed = 3.4f + GameManager.Instance.JetstreamLevel * 0.9f;
                float jetRev = 2.0f + GameManager.Instance.JetstreamLevel * 0.5f;

                for (int a = 0; a < globalAgents.Count; a++)
                {
                    MacroTransportAgent agent = globalAgents[a];
                    if (agent == null) continue;
                    Vector3 ap = agent.transform.position;
                    for (int n = 0; n < _jetstreamNodes.Count; n++)
                    {
                        Vector3 diff = ap - _jetstreamNodes[n].Position;
                        diff.y = 0f;
                        if (diff.sqrMagnitude <= sqrJet)
                        {
                            agent.ApplyBoost(jetSpeed, jetRev);
                            break;
                        }
                    }
                }

                _jetSparkTimer += dt;
                if (_jetSparkTimer >= 0.08f)
                {
                    _jetSparkTimer = 0f;
                    JetstreamSegment seg = _jetstreamNodes[Random.Range(0, _jetstreamNodes.Count)];
                    VfxParticleManager.Instance?.PlayJetSpark(seg.Position, _config.boostedRouteLineColor, _config.GetPhaseScale(GamePhase.Global) * 0.45f);
                }
            }

            if (_jetstreamLine != null)
            {
                bool show = _jetstreamNodes.Count >= 2;
                _jetstreamLine.enabled = show;
                if (show)
                {
                    _jetstreamLine.positionCount = _jetstreamNodes.Count;
                    for (int i = 0; i < _jetstreamNodes.Count; i++)
                    {
                        _jetstreamLine.SetPosition(i, _jetstreamNodes[i].Position);
                    }
                    _jetstreamLine.widthMultiplier = 4.2f + GameManager.Instance.JetstreamLevel * 1.2f;
                }
            }
        }

        private void ClearJetstream()
        {
            if (_jetstreamNodes.Count > 0) _jetstreamNodes.Clear();
            if (_jetstreamLine != null && _jetstreamLine.enabled) _jetstreamLine.enabled = false;
        }

        private void UpdateAuraVisual(bool boostedAny, GamePhase viewing)
        {
            if (_auraVisual == null || _auraMaterial == null) return;

            _auraVisual.position = new Vector3(_worldCursorPos.x, 0.08f, _worldCursorPos.z);
            float pulse = boostedAny ? 1f + Mathf.Sin(Time.time * 10f) * 0.04f : 1f;
            float diameter = _currentVisualRadius * 2f * pulse;
            _auraVisual.localScale = new Vector3(diameter, diameter, 1f);
            _auraVisual.Rotate(0f, 0f, 18f * Time.deltaTime, Space.Self);

            Color phaseColor = _config.GetPhaseAccentColor(viewing);
            Color targetColor = boostedAny ? _config.boostedRouteLineColor : phaseColor;
            targetColor.a = boostedAny ? 0.90f : 0.62f;
            _auraMaterial.color = Color.Lerp(_auraMaterial.color, targetColor, Mathf.Clamp01(Time.deltaTime * 12f));
        }

        private void CreateAuraVisual()
        {
            Texture2D ringTex = ProceduralVisuals.CreateSoftRingTexture(256, 0.85f, 0.96f, 0.14f);
            var quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            quad.name = "CursorAuraRing";
            quad.transform.SetParent(transform, false);
            quad.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            Destroy(quad.GetComponent<Collider>());

            _auraRenderer = quad.GetComponent<MeshRenderer>();
            _auraRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _auraRenderer.receiveShadows = false;
            _auraMaterial = new Material(ProceduralVisuals.CreateSpriteMaterial(_config.mintPrimaryColor, ringTex));
            _auraRenderer.material = _auraMaterial;
            _auraVisual = quad.transform;
        }

        private void CreateJetstreamLine()
        {
            var go = new GameObject("JetstreamBrushLine");
            go.transform.SetParent(transform, false);
            _jetstreamLine = go.AddComponent<LineRenderer>();
            _jetstreamLine.useWorldSpace = true;
            _jetstreamLine.numCapVertices = 6;
            _jetstreamLine.numCornerVertices = 6;
            _jetstreamLine.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _jetstreamLine.material = ProceduralVisuals.CreateEmissiveMaterial(_config.boostedRouteLineColor, _config.boostedRouteLineColor, 2.2f);
            _jetstreamLine.startColor = new Color(0.45f, 0.96f, 1f, 0.15f);
            _jetstreamLine.endColor = new Color(1f, 0.82f, 0.25f, 0.85f);
            _jetstreamLine.enabled = false;
        }
    }
}
