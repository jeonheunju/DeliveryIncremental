using OneSecondDelivery.Core;
using UnityEngine;
using UnityEngine.UI;

namespace OneSecondDelivery.Feedback
{
    /// <summary>
    /// 스케일 펀치 + 상승 페이드 아웃을 수행하는 풀링 가능한 월드 공간 숫자/텍스트 팝업.
    /// </summary>
    public sealed class FloatingTextPopup : MonoBehaviour
    {
        private ObjectPool<FloatingTextPopup> _pool;
        private Camera _camera;
        private Text _text;
        private Outline _outline;
        private CanvasGroup _canvasGroup;

        private Vector3 _startPos;
        private float _elapsed;
        private float _duration;
        private float _riseHeight;
        private float _baseScale;
        private bool _playing;

        public static FloatingTextPopup Create(Transform parent)
        {
            var go = new GameObject("FloatingTextPopup");
            if (parent != null)
            {
                go.transform.SetParent(parent, false);
            }

            var popup = go.AddComponent<FloatingTextPopup>();
            popup.BuildUI();
            return popup;
        }

        private void BuildUI()
        {
            var canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.sortingOrder = 30;

            _canvasGroup = gameObject.AddComponent<CanvasGroup>();
            var rect = GetComponent<RectTransform>();
            rect.sizeDelta = new Vector2(360f, 80f);

            var textGo = new GameObject("Label");
            textGo.transform.SetParent(transform, false);
            _text = textGo.AddComponent<Text>();
            _text.font = ProceduralVisuals.GetUIFont(36);
            _text.fontSize = 36;
            _text.fontStyle = FontStyle.Bold;
            _text.alignment = TextAnchor.MiddleCenter;
            _text.horizontalOverflow = HorizontalWrapMode.Overflow;
            _text.verticalOverflow = VerticalWrapMode.Overflow;

            var textRect = textGo.GetComponent<RectTransform>();
            textRect.anchorMin = Vector2.zero;
            textRect.anchorMax = Vector2.one;
            textRect.offsetMin = Vector2.zero;
            textRect.offsetMax = Vector2.zero;

            _outline = textGo.AddComponent<Outline>();
            _outline.effectColor = new Color(0.08f, 0.10f, 0.14f, 0.94f);
            _outline.effectDistance = new Vector2(2.2f, -2.2f);
        }

        public void Play(
            Vector3 worldPos,
            string message,
            Color textColor,
            float startScale,
            float duration,
            float riseHeight,
            ObjectPool<FloatingTextPopup> pool,
            Camera cam)
        {
            _pool = pool;
            _camera = cam;
            _startPos = worldPos;
            _elapsed = 0f;
            _duration = Mathf.Max(0.2f, duration);
            _riseHeight = riseHeight;
            _baseScale = startScale;
            _playing = true;

            _text.text = message;
            _text.color = textColor;
            _canvasGroup.alpha = 1f;

            transform.position = _startPos;
            transform.localScale = Vector3.one * (_baseScale * 0.55f);
            if (_camera != null)
            {
                transform.rotation = _camera.transform.rotation;
            }
        }

        private void Update()
        {
            if (!_playing)
            {
                return;
            }

            _elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(_elapsed / _duration);

            float riseEase = 1f - Mathf.Pow(1f - t, 2.2f);
            transform.position = _startPos + Vector3.up * (_riseHeight * riseEase);

            float punchScale;
            if (t < 0.18f)
            {
                punchScale = Mathf.Lerp(0.55f, 1.34f, t / 0.18f);
            }
            else if (t < 0.36f)
            {
                punchScale = Mathf.Lerp(1.34f, 1f, (t - 0.18f) / 0.18f);
            }
            else
            {
                punchScale = 1f;
            }

            transform.localScale = Vector3.one * (_baseScale * punchScale);
            _canvasGroup.alpha = t < 0.55f ? 1f : 1f - Mathf.InverseLerp(0.55f, 1f, t);

            if (_camera != null)
            {
                transform.rotation = _camera.transform.rotation;
            }

            if (t >= 1f)
            {
                _playing = false;
                if (_pool != null)
                {
                    _pool.Release(this);
                }
                else
                {
                    gameObject.SetActive(false);
                }
            }
        }
    }
}
