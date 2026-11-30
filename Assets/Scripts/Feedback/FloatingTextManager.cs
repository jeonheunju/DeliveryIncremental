using OneSecondDelivery.Core;
using OneSecondDelivery.Interaction;
using UnityEngine;

namespace OneSecondDelivery.Feedback
{
    /// <summary>
    /// 4개 Phase 카메라 거리에 자동 비례하는 월드 공간 숫자/텍스트 팝업 풀을 관리한다.
    /// </summary>
    public sealed class FloatingTextManager : MonoBehaviour
    {
        public static FloatingTextManager Instance { get; private set; }

        private GameConfig _config;
        private Camera _camera;
        private ObjectPool<FloatingTextPopup> _pool;
        private Transform _poolRoot;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
        }

        public void Initialize(GameConfig config, Camera targetCamera)
        {
            _config = config;
            _camera = targetCamera != null ? targetCamera : Camera.main;

            if (_poolRoot != null)
            {
                Destroy(_poolRoot.gameObject);
            }

            _poolRoot = new GameObject("FloatingTextPool").transform;
            _poolRoot.SetParent(transform, false);
            _pool = new ObjectPool<FloatingTextPopup>(() => FloatingTextPopup.Create(_poolRoot), _poolRoot, 36);
        }

        public void ShowDeliveryReward(Vector3 worldPos, double reward, int parcelCount, bool boosted, bool isGolden)
        {
            if (_pool == null) return;

            float camFactor = GetCameraScaleFactor();
            bool highlight = boosted || parcelCount > 1 || isGolden;

            string amountStr = NumberFormatter.FormatMoney(reward);
            string text = isGolden ? $"★ VIP {amountStr}!" :
                          parcelCount > 1 ? $"+{amountStr} x{parcelCount}" :
                          boosted ? $"+{amountStr}!" : $"+{amountStr}";

            Color color = isGolden
                ? new Color(1f, 0.85f, 0.16f, 1f)
                : (highlight ? new Color(1f, 0.78f, 0.28f, 1f) : (_config != null ? _config.mintPrimaryColor : Color.white));

            float scale = (isGolden ? 0.044f : (highlight ? 0.032f : 0.024f)) * camFactor;
            float rise = (isGolden ? 3.8f : (highlight ? 2.5f : 1.9f)) * camFactor;
            float duration = isGolden ? 1.35f : (highlight ? 0.95f : 0.78f);

            Vector3 jitter = new Vector3(Random.Range(-0.35f, 0.35f) * camFactor, 0f, Random.Range(-0.2f, 0.2f) * camFactor);
            FloatingTextPopup popup = _pool.Get();
            popup.Play(worldPos + jitter, text, color, scale, duration, rise, _pool, _camera);
        }

        public void ShowSweepText(Vector3 worldPos, string label = "SWEEP!")
        {
            if (_pool == null) return;

            float camFactor = GetCameraScaleFactor();
            Color color = _config != null ? _config.boostedRouteLineColor : Color.cyan;
            FloatingTextPopup popup = _pool.Get();
            popup.Play(worldPos, label, color, 0.022f * camFactor, 0.65f, 1.5f * camFactor, _pool, _camera);
        }

        public void ShowCustomText(Vector3 worldPos, string text, Color color, float sizeMult = 1f)
        {
            if (_pool == null) return;

            float camFactor = GetCameraScaleFactor();
            FloatingTextPopup popup = _pool.Get();
            popup.Play(worldPos, text, color, 0.028f * sizeMult * camFactor, 1.05f, 2.3f * camFactor, _pool, _camera);
        }

        private float GetCameraScaleFactor()
        {
            float dist = CameraRigController.Instance != null ? CameraRigController.Instance.CurrentDistance : 38f;
            return Mathf.Max(0.75f, dist / 38f);
        }
    }
}
