using OneSecondDelivery.Core;
using UnityEngine;

namespace OneSecondDelivery.Map
{
    /// <summary>
    /// 배달 예약 시 노란 원형 도트(#FFC857 + 흰 테두리)를 표시하고 배달 완료 파동을 재생하는 목적지 노드.
    /// </summary>
    public sealed class DestinationNode : DeliveryNode
    {
        private GameConfig _config;
        private int _reservationCount;

        private Transform _markerRoot;
        private float _markerAnimProgress;

        private Transform _pulseRing;
        private MeshRenderer _pulseRingRenderer;
        private float _pulseTimer;

        public void Initialize(int nodeId, string label, Vector3 markerPos, Vector3 roadAnchor, GameConfig config)
        {
            NodeId = nodeId;
            DisplayName = label;
            VisualCenter = markerPos;
            RoadAnchorPosition = roadAnchor;
            _config = config;

            CreateYellowMarker(markerPos);
            CreatePulseRing(markerPos);
        }

        public void AddReservation()
        {
            _reservationCount++;
            if (_markerRoot != null && !_markerRoot.gameObject.activeSelf)
            {
                _markerRoot.gameObject.SetActive(true);
                _markerAnimProgress = 0f;
            }
        }

        public void RemoveReservation()
        {
            _reservationCount = Mathf.Max(0, _reservationCount - 1);
            if (_reservationCount == 0 && _markerRoot != null)
            {
                _markerRoot.gameObject.SetActive(false);
            }
        }

        public void PlayDeliveryPulse()
        {
            _pulseTimer = 0.42f;
            if (_pulseRing != null)
            {
                _pulseRing.gameObject.SetActive(true);
                _pulseRing.localScale = Vector3.one * 0.9f;
            }
        }

        private void Update()
        {
            if (_markerRoot != null && _markerRoot.gameObject.activeSelf)
            {
                if (_markerAnimProgress < 1f)
                {
                    _markerAnimProgress = Mathf.Min(1f, _markerAnimProgress + Time.deltaTime * 5.5f);
                    float pop = Mathf.Sin(_markerAnimProgress * Mathf.PI * 0.72f) * 1.18f;
                    float scale = _markerAnimProgress < 0.8f ? pop : Mathf.Lerp(pop, 1f, (_markerAnimProgress - 0.8f) / 0.2f);
                    _markerRoot.localScale = Vector3.one * scale;
                }
                else
                {
                    float idle = 1f + Mathf.Sin(Time.time * 4f + NodeId) * 0.06f;
                    _markerRoot.localScale = Vector3.one * idle;
                }
            }

            if (_pulseTimer > 0f && _pulseRing != null && _pulseRingRenderer != null)
            {
                _pulseTimer -= Time.deltaTime;
                float t = 1f - Mathf.Clamp01(_pulseTimer / 0.42f);
                float scale = Mathf.Lerp(1.0f, 3.6f, t);
                _pulseRing.localScale = new Vector3(scale, scale, 1f);

                Color c = _config.mintPrimaryColor;
                c.a = Mathf.Lerp(0.88f, 0f, t);
                _pulseRingRenderer.material.color = c;

                if (_pulseTimer <= 0f)
                {
                    _pulseRing.gameObject.SetActive(false);
                }
            }
        }

        private void CreateYellowMarker(Vector3 markerPos)
        {
            Texture2D dotTex = ProceduralVisuals.CreateCircleDotTexture(128, false);

            var root = new GameObject("YellowMarker");
            root.transform.SetParent(transform, false);
            root.transform.position = new Vector3(markerPos.x, 0.065f, markerPos.z);
            _markerRoot = root.transform;

            var borderQuad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            borderQuad.name = "WhiteBorder";
            borderQuad.transform.SetParent(root.transform, false);
            borderQuad.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            borderQuad.transform.localScale = Vector3.one * 1.18f;
            Destroy(borderQuad.GetComponent<Collider>());
            borderQuad.GetComponent<MeshRenderer>().sharedMaterial = ProceduralVisuals.CreateSpriteMaterial(Color.white, dotTex);

            var fillQuad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            fillQuad.name = "YellowFill";
            fillQuad.transform.SetParent(root.transform, false);
            fillQuad.transform.localPosition = new Vector3(0f, 0.01f, 0f);
            fillQuad.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            fillQuad.transform.localScale = Vector3.one * 0.88f;
            Destroy(fillQuad.GetComponent<Collider>());
            fillQuad.GetComponent<MeshRenderer>().sharedMaterial = ProceduralVisuals.CreateSpriteMaterial(_config.destinationDotColor, dotTex);

            root.SetActive(false);
        }

        private void CreatePulseRing(Vector3 markerPos)
        {
            Texture2D ringTex = ProceduralVisuals.CreateSoftRingTexture(128, 0.70f, 0.94f, 0.1f);
            var ringGo = GameObject.CreatePrimitive(PrimitiveType.Quad);
            ringGo.name = "DeliveryPulseRing";
            ringGo.transform.SetParent(transform, false);
            ringGo.transform.position = new Vector3(markerPos.x, 0.06f, markerPos.z);
            ringGo.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            Destroy(ringGo.GetComponent<Collider>());

            _pulseRingRenderer = ringGo.GetComponent<MeshRenderer>();
            _pulseRingRenderer.material = new Material(ProceduralVisuals.CreateSpriteMaterial(_config.mintPrimaryColor, ringTex));
            _pulseRing = ringGo.transform;
            ringGo.SetActive(false);
        }
    }
}
