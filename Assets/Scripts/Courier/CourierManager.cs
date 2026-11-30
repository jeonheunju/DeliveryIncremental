using System.Collections.Generic;
using OneSecondDelivery.Core;
using OneSecondDelivery.Map;
using UnityEngine;

namespace OneSecondDelivery.Courier
{
    /// <summary>
    /// Phase 1(동네) 배달원 풀, 업그레이드 동기화 및 줌아웃 시 백그라운드 패시브 DPS 전환을 담당한다.
    /// </summary>
    public sealed class CourierManager : MonoBehaviour
    {
        public static CourierManager Instance { get; private set; }

        private readonly List<CourierAgent> _activeCouriers = new List<CourierAgent>();

        private GameConfig _config;
        private NeighborhoodMapGenerator _map;
        private ObjectPool<CourierAgent> _pool;
        private Transform _poolRoot;

        public NeighborhoodMapGenerator Map => _map;
        public IReadOnlyList<CourierAgent> ActiveCouriers => _activeCouriers;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
        }

        public void Initialize(GameConfig config, NeighborhoodMapGenerator map)
        {
            _config = config;
            _map = map;

            if (_poolRoot != null)
            {
                Destroy(_poolRoot.gameObject);
            }

            _activeCouriers.Clear();
            _poolRoot = new GameObject("CouriersRoot").transform;
            _poolRoot.SetParent(transform, false);

            _pool = new ObjectPool<CourierAgent>(
                () => CourierAgent.Create(_poolRoot, this, _config),
                _poolRoot,
                10);

            if (GameManager.Instance != null)
            {
                GameManager.Instance.OnSkillPurchased -= HandleSkillPurchased;
                GameManager.Instance.OnSkillPurchased += HandleSkillPurchased;
                GameManager.Instance.OnViewingPhaseChanged -= HandleViewingPhaseChanged;
                GameManager.Instance.OnViewingPhaseChanged += HandleViewingPhaseChanged;
                GameManager.Instance.OnGameReset -= HandleGameReset;
                GameManager.Instance.OnGameReset += HandleGameReset;
            }

            SyncCouriersFromGameManager();
        }

        private void OnDestroy()
        {
            if (GameManager.Instance != null)
            {
                GameManager.Instance.OnSkillPurchased -= HandleSkillPurchased;
                GameManager.Instance.OnViewingPhaseChanged -= HandleViewingPhaseChanged;
                GameManager.Instance.OnGameReset -= HandleGameReset;
            }
        }

        private void HandleGameReset()
        {
            for (int i = _activeCouriers.Count - 1; i >= 0; i--)
            {
                _pool.Release(_activeCouriers[i]);
            }
            _activeCouriers.Clear();
            SyncCouriersFromGameManager();
        }

        public void SyncCouriersFromGameManager()
        {
            if (_pool == null || _map == null || GameManager.Instance == null) return;

            int desired = GameManager.Instance.CourierCount;
            bool isBicycle = GameManager.Instance.IsBicycleUnlocked;

            while (_activeCouriers.Count < desired)
            {
                SpawnCourier(isBicycle);
            }

            while (_activeCouriers.Count > desired)
            {
                int last = _activeCouriers.Count - 1;
                _pool.Release(_activeCouriers[last]);
                _activeCouriers.RemoveAt(last);
            }

            for (int i = 0; i < _activeCouriers.Count; i++)
            {
                _activeCouriers[i].SetBicycleMode(isBicycle);
            }

            HandleViewingPhaseChanged(GameManager.Instance.ViewingPhase);
        }

        public void SetSimulationVisible(bool visible)
        {
            if (_poolRoot != null && _poolRoot.gameObject.activeSelf != visible)
            {
                _poolRoot.gameObject.SetActive(visible);
            }
        }

        public double EstimateNeighborhoodPassiveDps()
        {
            if (GameManager.Instance == null) return 0d;
            int count = GameManager.Instance.CourierCount;
            float speed = GameManager.Instance.CurrentNeighborhoodMoveSpeed;
            int cap = GameManager.Instance.CarryCapacity;
            double baseReward = GameManager.Instance.GetPhaseBaseReward(GamePhase.Neighborhood);
            double avgTripSeconds = Mathf.Max(1.6f, 24f / Mathf.Max(1f, speed));
            return (count * cap * baseReward) / avgTripSeconds;
        }

        private CourierAgent SpawnCourier(bool isBicycle)
        {
            Vector3 spawnPos = Vector3.zero;
            if (_map.Shops.Count > 0)
            {
                ShopNode shop = _map.Shops[_activeCouriers.Count % _map.Shops.Count];
                spawnPos = shop.RoadAnchorPosition;
            }

            CourierAgent agent = _pool.Get();
            agent.SpawnAt(spawnPos, isBicycle);
            _activeCouriers.Add(agent);
            return agent;
        }

        public ShopNode FindBestShopFor(Vector3 agentPosition)
        {
            if (_map == null || _map.Shops.Count == 0) return null;

            ShopNode best = null;
            float bestScore = float.MinValue;

            for (int i = 0; i < _map.Shops.Count; i++)
            {
                ShopNode shop = _map.Shops[i];
                float dist = Vector3.Distance(agentPosition, shop.RoadAnchorPosition);
                float score = shop.QueuedCount * 6f - dist * 0.35f;
                if (!shop.HasWaitingParcels) score -= 100f;

                if (score > bestScore)
                {
                    bestScore = score;
                    best = shop;
                }
            }
            return best;
        }

        public DestinationNode PickDestination(ShopNode fromShop)
        {
            if (_map == null || _map.Destinations.Count == 0) return null;

            Vector3 origin = fromShop != null ? fromShop.RoadAnchorPosition : Vector3.zero;
            var candidates = new List<DestinationNode>(_map.Destinations.Count);
            for (int i = 0; i < _map.Destinations.Count; i++)
            {
                DestinationNode dest = _map.Destinations[i];
                if ((dest.RoadAnchorPosition - origin).sqrMagnitude >= 36f)
                {
                    candidates.Add(dest);
                }
            }

            if (candidates.Count == 0)
            {
                return _map.Destinations[Random.Range(0, _map.Destinations.Count)];
            }
            return candidates[Random.Range(0, candidates.Count)];
        }

        public CourierAgent FindBestSweepTarget(Vector3 shopPos, float maxRange)
        {
            CourierAgent best = null;
            float bestSqr = maxRange * maxRange;

            for (int i = 0; i < _activeCouriers.Count; i++)
            {
                CourierAgent courier = _activeCouriers[i];
                if (!courier.CanAcceptSweepParcel()) continue;

                float sqr = (courier.transform.position - shopPos).sqrMagnitude;
                if (sqr < bestSqr)
                {
                    bestSqr = sqr;
                    best = courier;
                }
            }
            return best;
        }

        private void HandleViewingPhaseChanged(GamePhase viewingPhase)
        {
            bool active = viewingPhase == GamePhase.Neighborhood || (GameManager.Instance != null && GameManager.Instance.IsEndingPlaying);
            SetSimulationVisible(active);
        }

        private void HandleSkillPurchased(SkillId id, int newLevel)
        {
            switch (id)
            {
                case SkillId.HireNeighborhoodCourier:
                case SkillId.UnlockBicycle:
                    SyncCouriersFromGameManager();
                    break;

                case SkillId.ShortcutUnlock:
                    for (int i = 0; i < _activeCouriers.Count; i++)
                    {
                        _activeCouriers[i].OnShortcutUnlocked();
                    }
                    break;
            }
        }
    }
}
