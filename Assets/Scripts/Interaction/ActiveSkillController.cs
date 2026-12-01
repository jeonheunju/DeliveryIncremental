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
    /// v3.0 B안 액티브 진화 4종의 입력/쿨다운/정산을 담당한다.
    /// - CargoToss(집어 던지기): 좌클릭 홀드로 상자를 집어 커서 방향으로 투척, 거리·정확도 비례 x1.8~3.5
    /// - SingularityCollapse(특이점 붕괴): 우클릭 2.5초 홀드 → 흡입 반경 x2.5, 흡입 상자당 단가 +6%(최대 +60%), 쿨 12초
    /// - FeverChain(피버 체인): 피버 중 배달마다 지속 +0.5초 (FeverAndRushManager가 담당, 여기선 상태만 노출)
    /// - ViralFandom(브랜드 팬덤): 15콤보부터 바이럴, 발동 중 4개 가게 전부 황금 오라
    /// </summary>
    public sealed class ActiveSkillController : MonoBehaviour
    {
        public static ActiveSkillController Instance { get; private set; }

        private readonly Plane _groundPlane = new Plane(Vector3.up, Vector3.zero);

        private GameConfig _config;
        private WorldPhaseMapController _worldMap;
        private CursorAuraController _cursorAura;
        private Camera _camera;

        private ShopNode _heldShop;
        private float _holdTimer;
        private int _heldParcels;
        private float _singularityHoldTimer;
        private float _singularityCooldown;
        private float _singularityActiveTimer;
        private float _singularityStackedBonus;
        private float _fandomPulseTimer;
        private float _fandomAuraTimer;
        private Vector3 _lastCursorWorld;
        private Vector3 _prevCursorWorld;
        private bool _hasCursor;

        public int HeldParcels => _heldParcels;
        public float SingularityHoldProgress => _config == null ? 0f : Mathf.Clamp01(_singularityHoldTimer / Mathf.Max(0.1f, _config.singularityHoldSeconds));
        public float SingularityCooldownRemaining => Mathf.Max(0f, _singularityCooldown);
        public bool IsSingularityActive => _singularityActiveTimer > 0f;
        public double SingularityPriceMultiplier => 1d + _singularityStackedBonus * GameManager.Instance.ActiveEffectMultiplier;
        public bool IsFandomActive => _fandomAuraTimer > 0f;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
        }

        public void Initialize(GameConfig config, WorldPhaseMapController worldMap, CursorAuraController cursorAura, Camera cam)
        {
            _config = config;
            _worldMap = worldMap;
            _cursorAura = cursorAura;
            _camera = cam != null ? cam : Camera.main;

            if (GameManager.Instance != null)
            {
                GameManager.Instance.OnGameReset -= HandleReset;
                GameManager.Instance.OnGameReset += HandleReset;
            }
        }

        private void OnDestroy()
        {
            if (GameManager.Instance != null)
            {
                GameManager.Instance.OnGameReset -= HandleReset;
            }
        }

        private void HandleReset()
        {
            _heldShop = null;
            _heldParcels = 0;
            _holdTimer = 0f;
            _singularityHoldTimer = 0f;
            _singularityCooldown = 0f;
            _singularityActiveTimer = 0f;
            _singularityStackedBonus = 0f;
            _fandomAuraTimer = 0f;
        }

        private void Update()
        {
            if (_config == null || GameManager.Instance == null) return;
            GameManager gm = GameManager.Instance;

            if (_singularityCooldown > 0f) _singularityCooldown -= Time.deltaTime;
            if (_singularityActiveTimer > 0f) _singularityActiveTimer -= Time.deltaTime;

            if (gm.IsTitleOpen || gm.IsSkillTreeOpen || gm.IsEndingPlaying)
            {
                ReleaseHeldParcels(cancel: true);
                return;
            }

            UpdateCursor();
            UpdateCargoToss();
            UpdateSingularity();
            UpdateFandom();
        }

        private void UpdateCursor()
        {
            if (_camera == null)
            {
                _camera = Camera.main;
                if (_camera == null) return;
            }

            Ray ray = _camera.ScreenPointToRay(InputAdapter.GetMouseScreenPosition());
            if (!_groundPlane.Raycast(ray, out float enter)) return;

            Vector3 point = ray.GetPoint(enter);
            point.y = 0f;
            if (!_hasCursor)
            {
                _prevCursorWorld = point;
                _hasCursor = true;
            }
            _prevCursorWorld = _lastCursorWorld;
            _lastCursorWorld = point;
        }

        // ─── 집어 던지기 ───

        private void UpdateCargoToss()
        {
            GameManager gm = GameManager.Instance;
            int level = gm.GetSkillLevel(SkillId.CargoToss);
            if (level <= 0 || gm.ViewingPhase != GamePhase.Neighborhood)
            {
                ReleaseHeldParcels(cancel: true);
                return;
            }

            if (gm.CanPickupWithToss == false)
            {
                ReleaseHeldParcels(cancel: true);
                return;
            }

            if (InputAdapter.GetMouseLeftHeld() && !InputAdapter.IsPointerOverUI())
            {
                if (_heldShop == null)
                {
                    ShopNode shop = FindShopUnderCursor();
                    if (shop != null && shop.HasWaitingParcels)
                    {
                        _heldShop = shop;
                        _heldParcels = 0;
                        _holdTimer = 0f;
                    }
                }
                else
                {
                    _holdTimer += Time.deltaTime;
                    float perBox = Mathf.Max(0.15f, _config.cargoTossHoldSeconds);
                    int want = Mathf.Min(4, Mathf.FloorToInt(_holdTimer / perBox) + 1);
                    while (_heldParcels < want && _heldShop.HasWaitingParcels)
                    {
                        if (_heldShop.TakeParcelsForToss(1))
                        {
                            _heldParcels++;
                        }
                        else
                        {
                            break;
                        }
                    }
                }
            }
            else if (InputAdapter.GetMouseLeftUp())
            {
                ReleaseHeldParcels(cancel: false);
            }
        }

        private ShopNode FindShopUnderCursor()
        {
            NeighborhoodMapGenerator map = _worldMap != null ? _worldMap.NeighborhoodMap : null;
            if (map == null) return null;

            IReadOnlyList<ShopNode> shops = map.Shops;
            float bestSqr = 4.5f * 4.5f;
            ShopNode best = null;
            for (int i = 0; i < shops.Count; i++)
            {
                Vector3 d = shops[i].StackCenter - _lastCursorWorld;
                d.y = 0f;
                float sqr = d.sqrMagnitude;
                if (sqr <= bestSqr)
                {
                    bestSqr = sqr;
                    best = shops[i];
                }
            }
            return best;
        }

        private void ReleaseHeldParcels(bool cancel)
        {
            if (_heldShop == null || _heldParcels <= 0)
            {
                _heldShop = null;
                _heldParcels = 0;
                _holdTimer = 0f;
                return;
            }

            if (!cancel)
            {
                GameManager gm = GameManager.Instance;
                float flickSpeed = (_lastCursorWorld - _prevCursorWorld).magnitude / Mathf.Max(0.001f, Time.deltaTime);
                float accuracy = Mathf.Clamp01(flickSpeed / 40f);
                double mult = Mathf.Lerp(_config.cargoTossBaseMultiplier, _config.cargoTossMaxMultiplier, accuracy);

                // 목적지 근처에서 놓으면 정확도 보정
                bool nearDestination = IsNearDestination(_lastCursorWorld, 6f);
                if (nearDestination) mult *= 1.15d;

                mult *= gm.ActiveEffectMultiplier;

                double baseReward = gm.GetPhaseBaseReward(GamePhase.Neighborhood) * mult;
                gm.RegisterDelivery(
                    _lastCursorWorld + Vector3.up * 0.6f,
                    _heldParcels,
                    baseReward,
                    wasBoosted: true,
                    isGolden: false,
                    GamePhase.Neighborhood,
                    playAudio: false);

                ProceduralAudioManager.Instance?.PlaySweepPop();
                VfxParticleManager.Instance?.PlayDeliveryBurst(_lastCursorWorld, gm.Config.boostedRouteLineColor, 1.2f, _heldParcels >= 3);
                FloatingTextManager.Instance?.ShowCustomText(
                    _lastCursorWorld + Vector3.up * 1.4f,
                    $"TOSS x{mult:0.00}" + (nearDestination ? " 명중!" : ""),
                    gm.Config.boostedRouteLineColor,
                    1.0f + _heldParcels * 0.05f);
            }
            else if (_heldParcels > 0 && _heldShop != null)
            {
                _heldShop.ReturnTossedParcels(_heldParcels);
            }

            _heldShop = null;
            _heldParcels = 0;
            _holdTimer = 0f;
        }

        private bool IsNearDestination(Vector3 pos, float radius)
        {
            NeighborhoodMapGenerator map = _worldMap != null ? _worldMap.NeighborhoodMap : null;
            if (map == null) return false;

            IReadOnlyList<DestinationNode> dests = map.Destinations;
            float sqr = radius * radius;
            for (int i = 0; i < dests.Count; i++)
            {
                Vector3 d = dests[i].transform.position - pos;
                d.y = 0f;
                if (d.sqrMagnitude <= sqr) return true;
            }
            return false;
        }

        // ─── 특이점 붕괴 ───

        private void UpdateSingularity()
        {
            GameManager gm = GameManager.Instance;
            int level = gm.GetSkillLevel(SkillId.SingularityCollapse);
            if (level <= 0) return;
            if (_singularityCooldown > 0f) return;

            bool holding = InputAdapter.GetMouseRightHeld() && !InputAdapter.IsPointerOverUI();
            bool hasSweep = gm.MagneticBlackholeLevel > 0 || gm.GetSkillLevel(SkillId.SweepShockwave) > 0;

            if (holding && hasSweep)
            {
                _singularityHoldTimer += Time.deltaTime;
                if (_singularityHoldTimer >= _config.singularityHoldSeconds)
                {
                    ActivateSingularity(level);
                }
            }
            else if (_singularityHoldTimer > 0f)
            {
                _singularityHoldTimer = 0f;
            }
        }

        private void ActivateSingularity(int level)
        {
            GameManager gm = GameManager.Instance;
            _singularityHoldTimer = 0f;
            _singularityCooldown = _config.singularityCooldown;
            _singularityActiveTimer = 2.5f;
            // 흡입 상자당 단가 +6% (레벨당 +1%p, 최대 +60%)
            _singularityStackedBonus = Mathf.Min(0.60f, _config.singularityPricePerParcel * (1f + (level - 1) * 0.15f) * 10f
                * (float)gm.ActiveEffectMultiplier);

            ProceduralAudioManager.Instance?.PlayFeverActivate();
            CameraRigController.Instance?.AddShake(0.22f, 0.3f);
            gm.PushToast($"★ 특이점 붕괴! 흡입 반경 x{_config.singularityRadiusMultiplier:0.#} · 단가 +{_singularityStackedBonus * 100f:0}%", _config.phase4PurpleColor);
        }

        // ─── 브랜드 팬덤 ───

        private void UpdateFandom()
        {
            GameManager gm = GameManager.Instance;
            if (gm.GetSkillLevel(SkillId.ViralFandom) <= 0) return;

            bool active = gm.ComboCount >= gm.ViralComboThreshold;
            if (active)
            {
                if (!IsFandomActive)
                {
                    gm.PushToast($"브랜드 팬덤 폭발! {gm.ComboCount}콤보 — 네 가게 전부 황금 오라!", _config.phase4GoldColor);
                }
                _fandomAuraTimer = 1.2f;
            }
            else if (_fandomAuraTimer > 0f)
            {
                _fandomAuraTimer -= Time.deltaTime;
            }

            if (!IsFandomActive) return;

            _fandomPulseTimer -= Time.deltaTime;
            if (_fandomPulseTimer > 0f) return;
            _fandomPulseTimer = 0.45f;

            NeighborhoodMapGenerator map = _worldMap != null ? _worldMap.NeighborhoodMap : null;
            if (map == null) return;
            IReadOnlyList<ShopNode> shops = map.Shops;
            for (int i = 0; i < shops.Count; i++)
            {
                shops[i].SetFandomAura(true);
            }
        }
    }
}
