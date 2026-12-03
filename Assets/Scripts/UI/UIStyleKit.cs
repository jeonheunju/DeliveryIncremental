using OneSecondDelivery.Core;
using OneSecondDelivery.Visuals;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace OneSecondDelivery.UI
{
    /// <summary>
    /// 버튼 호버 확대 및 클릭 눌림 탄성 애니메이션을 제공하는 경량 UI 쥬스 컴포넌트.
    /// </summary>
    public sealed class UIButtonJuice : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerDownHandler, IPointerUpHandler
    {
        public float HoverScale = 1.045f;
        public float PressScale = 0.955f;
        public float ExternalScaleMult = 1f;

        private bool _hovered;
        private bool _pressed;
        private float _currentScale = 1f;
        private Selectable _selectable;

        private void Awake()
        {
            _selectable = GetComponent<Selectable>();
        }

        private void OnDisable()
        {
            _hovered = false;
            _pressed = false;
            _currentScale = 1f;
            transform.localScale = Vector3.one;
        }

        public void OnPointerEnter(PointerEventData eventData) => _hovered = true;
        public void OnPointerExit(PointerEventData eventData) { _hovered = false; _pressed = false; }
        public void OnPointerDown(PointerEventData eventData) => _pressed = true;
        public void OnPointerUp(PointerEventData eventData) => _pressed = false;

        private void Update()
        {
            bool interactable = _selectable == null || _selectable.interactable;
            float target = !interactable ? 1f : (_pressed ? PressScale : (_hovered ? HoverScale : 1f));
            _currentScale = Mathf.Lerp(_currentScale, target, Mathf.Clamp01(Time.unscaledDeltaTime * 20f));
            transform.localScale = Vector3.one * (_currentScale * ExternalScaleMult);
        }
    }

    /// <summary>
    /// 드롭 섀도우, 외곽 보더, 글래스 카드, 아이콘, 프로그레스 바, 도트 그리드 등 공통 UI 디자인 키트.
    /// </summary>
    public static class UIStyleKit
    {
        private static Texture2D _dotGridTex;

        public static GameObject CreateElevatedCard(
            string name,
            Transform parent,
            Sprite roundedSprite,
            Color fillColor,
            Color borderColor,
            Color shadowColor,
            out Image bodyImage,
            out Image borderImage)
        {
            var outer = new GameObject(name);
            outer.transform.SetParent(parent, false);
            outer.AddComponent<RectTransform>();

            // 3D 아케이드 게임형 두툼한 하단 입체 베벨 섀도우
            var shadowGo = new GameObject("Shadow");
            shadowGo.transform.SetParent(outer.transform, false);
            shadowGo.AddComponent<LayoutElement>().ignoreLayout = true;
            var shadowImg = shadowGo.AddComponent<Image>();
            shadowImg.sprite = roundedSprite;
            shadowImg.type = Image.Type.Sliced;
            shadowImg.color = new Color(0.03f, 0.05f, 0.10f, Mathf.Max(0.68f, shadowColor.a));
            shadowImg.raycastTarget = false;
            var sr = shadowGo.GetComponent<RectTransform>();
            sr.anchorMin = Vector2.zero;
            sr.anchorMax = Vector2.one;
            sr.offsetMin = new Vector2(0f, -7f);
            sr.offsetMax = new Vector2(0f, -2f);

            // 굵은 게임형 외곽 보더 레이어 (웹 1px 선 탈피)
            var borderGo = new GameObject("Border");
            borderGo.transform.SetParent(outer.transform, false);
            borderGo.AddComponent<LayoutElement>().ignoreLayout = true;
            borderImage = borderGo.AddComponent<Image>();
            borderImage.sprite = roundedSprite;
            borderImage.type = Image.Type.Sliced;
            borderImage.color = new Color(
                Mathf.Clamp01(borderColor.r * 1.15f + 0.10f),
                Mathf.Clamp01(borderColor.g * 1.15f + 0.10f),
                Mathf.Clamp01(borderColor.b * 1.15f + 0.10f),
                Mathf.Max(0.62f, borderColor.a));
            borderImage.raycastTarget = false;
            StretchFull(borderGo.GetComponent<RectTransform>());

            // 내부 본체
            var bodyGo = new GameObject("Body");
            bodyGo.transform.SetParent(outer.transform, false);
            bodyGo.AddComponent<LayoutElement>().ignoreLayout = true;
            bodyImage = bodyGo.AddComponent<Image>();
            bodyImage.sprite = roundedSprite;
            bodyImage.type = Image.Type.Sliced;
            bodyImage.color = fillColor;
            var br = bodyGo.GetComponent<RectTransform>();
            br.anchorMin = Vector2.zero;
            br.anchorMax = Vector2.one;
            br.offsetMin = new Vector2(3.5f, 3.5f);
            br.offsetMax = new Vector2(-3.5f, -3.5f);

            // 상단 아케이드 광택(글로시) 하이라이트 스트립
            var glossGo = new GameObject("TopGloss");
            glossGo.transform.SetParent(bodyGo.transform, false);
            glossGo.AddComponent<LayoutElement>().ignoreLayout = true;
            var glossImg = glossGo.AddComponent<Image>();
            glossImg.sprite = roundedSprite;
            glossImg.type = Image.Type.Sliced;
            glossImg.color = new Color(1f, 1f, 1f, 0.08f);
            glossImg.raycastTarget = false;
            var gr = glossGo.GetComponent<RectTransform>();
            gr.anchorMin = new Vector2(0.02f, 0.56f);
            gr.anchorMax = new Vector2(0.98f, 0.96f);
            gr.offsetMin = Vector2.zero;
            gr.offsetMax = Vector2.zero;

            return outer;
        }

        public static Image CreateIconImage(string name, Transform parent, SkillIconKind kind, Color color)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var img = go.AddComponent<Image>();
            img.sprite = ProceduralIconFactory.GetIcon(kind);
            img.color = color;
            img.preserveAspect = true;
            img.raycastTarget = false;
            return img;
        }

        public static Text CreateText(
            string name,
            Transform parent,
            int fontSize,
            FontStyle style,
            Color color,
            TextAnchor align)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var t = go.AddComponent<Text>();
            // WebGL 한글 가독성 개선: 최소 폰트 크기 보장 및 살짝 업스케일
            int crispSize = Mathf.Max(15, fontSize + (fontSize <= 16 ? 2 : 1));
            t.font = ProceduralVisuals.GetUIFont(crispSize);
            t.fontSize = crispSize;
            t.fontStyle = style;
            t.color = color;
            t.alignment = align;
            t.supportRichText = true;
            t.raycastTarget = false;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Overflow;

            // 깔끔하고 선명한 드롭 섀도우 (작은 글씨가 뭉개지지 않도록 1px만 적용)
            var shadow = go.AddComponent<Shadow>();
            shadow.effectColor = new Color(0f, 0f, 0f, 0.45f);
            shadow.effectDistance = new Vector2(0f, -1f);
            return t;
        }

        public static Texture2D CreateDotGridTexture(int tileSize = 64)
        {
            if (_dotGridTex != null) return _dotGridTex;

            var tex = new Texture2D(tileSize, tileSize, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Repeat,
                filterMode = FilterMode.Bilinear,
                name = "SkillTreeDotGrid"
            };

            Color[] pixels = new Color[tileSize * tileSize];
            float center = tileSize * 0.5f;
            for (int y = 0; y < tileSize; y++)
            {
                for (int x = 0; x < tileSize; x++)
                {
                    float dist = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(center, center));
                    float a = (1f - ProceduralVisuals.SmoothStep01(1.2f, 2.8f, dist)) * 0.22f;
                    pixels[y * tileSize + x] = new Color(0.58f, 0.72f, 0.88f, a);
                }
            }
            tex.SetPixels(pixels);
            tex.Apply(false, true);
            _dotGridTex = tex;
            return tex;
        }

        public static void StretchFull(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
        }
    }
}
