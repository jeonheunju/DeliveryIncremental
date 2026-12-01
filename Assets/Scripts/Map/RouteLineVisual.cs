using System.Collections.Generic;
using OneSecondDelivery.Core;
using OneSecondDelivery.Interaction;
using UnityEngine;

namespace OneSecondDelivery.Map
{
    public enum MacroRouteKind
    {
        CityRoad = 0,
        NationalRail = 1,
        GlobalSea = 2,
        GlobalAir = 3,
        // v3.0 신규 Phase 노선 (ordinal 보존을 위해 끝에 append)
        MetroRoad = 4,        // 수도권 도로
        MetroRailLine = 5,    // 수도권 전철
        ContinentalRail = 6,  // 국제 화물열차
        CoastalSea = 7        // 근해 컨테이너 항로
    }

    /// <summary>
    /// 두 MacroHubNode를 잇는 도로/철도/해상 항로/3D 항공 노선 렌더러 및 경로 평가기.
    /// </summary>
    public sealed class RouteLineVisual : MonoBehaviour
    {
        private readonly List<Vector3> _points = new List<Vector3>();
        private readonly List<Transform> _flowDots = new List<Transform>();

        private LineRenderer _line;
        private Material _lineMaterial;
        private GameConfig _config;
        private Color _baseColor;
        private float _baseWidth;
        private float _arcHeight;
        private float _flowPhase;

        public MacroHubNode HubA { get; private set; }
        public MacroHubNode HubB { get; private set; }
        public GamePhase Phase { get; private set; }
        public MacroRouteKind Kind { get; private set; }
        public float TotalLength { get; private set; }

        public void Initialize(MacroHubNode a, MacroHubNode b, GamePhase phase, MacroRouteKind kind, GameConfig config)
        {
            HubA = a;
            HubB = b;
            Phase = phase;
            Kind = kind;
            _config = config;

            float scale = config.GetPhaseScale(phase);
            _baseWidth = (kind == MacroRouteKind.GlobalAir ? 0.24f : 0.34f) * scale;
            _arcHeight = kind == MacroRouteKind.GlobalAir
                ? Vector3.Distance(a.HubPosition, b.HubPosition) * 0.20f
                : 0f;

            _baseColor = kind switch
            {
                MacroRouteKind.CityRoad => config.phase2OrangeColor,
                MacroRouteKind.MetroRoad => config.metroCyanColor,
                MacroRouteKind.MetroRailLine => config.metroCyanColor,
                MacroRouteKind.NationalRail => config.phase3RedColor,
                MacroRouteKind.ContinentalRail => config.continentalPurpleColor,
                MacroRouteKind.CoastalSea => config.phase4BlueColor,
                MacroRouteKind.GlobalSea => config.phase4BlueColor,
                MacroRouteKind.GlobalAir => config.phase4GoldColor,
                _ => config.mintPrimaryColor
            };

            BuildPolylinePoints();
            BuildLineRenderer();
            BuildFlowDots(scale);
        }

        private void BuildPolylinePoints()
        {
            _points.Clear();
            Vector3 p0 = HubA.HubPosition;
            Vector3 p2 = HubB.HubPosition;
            p0.y = 0.08f;
            p2.y = 0.08f;

            Vector3 dir = (p2 - p0);
            float dist = dir.magnitude;
            Vector3 perp = dist > 0.01f ? Vector3.Cross(Vector3.up, dir.normalized) : Vector3.right;

            // 해상 항로나 항공 노선, 철도는 부드러운 곡선 보간
            float curveOffset = Kind switch
            {
                MacroRouteKind.GlobalSea => dist * 0.14f * ((HubA.HubId + HubB.HubId) % 2 == 0 ? 1f : -1f),
                MacroRouteKind.GlobalAir => dist * 0.08f * ((HubA.HubId + HubB.HubId) % 2 == 0 ? -1f : 1f),
                MacroRouteKind.NationalRail => dist * 0.07f * ((HubA.HubId + HubB.HubId) % 2 == 0 ? 1f : -1f),
                MacroRouteKind.MetroRailLine => dist * 0.03f * ((HubA.HubId + HubB.HubId) % 2 == 0 ? 1f : -1f),
                MacroRouteKind.ContinentalRail => dist * 0.05f * ((HubA.HubId + HubB.HubId) % 2 == 0 ? 1f : -1f),
                MacroRouteKind.CoastalSea => dist * 0.10f * ((HubA.HubId + HubB.HubId) % 2 == 0 ? 1f : -1f),
                _ => 0f
            };

            Vector3 mid = (p0 + p2) * 0.5f + perp * curveOffset;
            int segments = Kind == MacroRouteKind.CityRoad ? 8 : 22;

            TotalLength = 0f;
            Vector3 prev = p0;
            for (int i = 0; i <= segments; i++)
            {
                float t = (float)i / segments;
                Vector3 pt = QuadraticBezier(p0, mid, p2, t);
                pt.y = 0.12f * _config.GetPhaseScale(Phase) * 0.35f + Mathf.Sin(t * Mathf.PI) * (_arcHeight * 0.45f);
                if (Kind != MacroRouteKind.GlobalAir)
                {
                    pt.y = 0.09f;
                }

                if (i > 0)
                {
                    TotalLength += Vector3.Distance(prev, pt);
                }
                _points.Add(pt);
                prev = pt;
            }
        }

        public void Evaluate(float normalizedT, float extraFlightHeight, out Vector3 worldPos, out Vector3 forward, out Vector3 groundPos)
        {
            float t = Mathf.Clamp01(normalizedT);
            int segCount = _points.Count - 1;
            if (segCount <= 0)
            {
                worldPos = HubA.HubPosition;
                forward = Vector3.forward;
                groundPos = worldPos;
                return;
            }

            float f = t * segCount;
            int idx = Mathf.Min(segCount - 1, Mathf.FloorToInt(f));
            float localT = f - idx;

            Vector3 a = _points[idx];
            Vector3 b = _points[idx + 1];
            Vector3 pos = Vector3.Lerp(a, b, localT);

            groundPos = new Vector3(pos.x, 0.08f, pos.z);
            if (extraFlightHeight > 0f)
            {
                pos.y += Mathf.Sin(t * Mathf.PI) * extraFlightHeight;
            }

            Vector3 delta = b - a;
            if (extraFlightHeight > 0f)
            {
                float slope = Mathf.Cos(t * Mathf.PI) * Mathf.PI * extraFlightHeight / Mathf.Max(1f, TotalLength);
                delta.y += slope * delta.magnitude;
            }

            worldPos = pos;
            forward = delta.sqrMagnitude > 0.0001f ? delta.normalized : Vector3.forward;
        }

        private void Update()
        {
            if (_line == null || _config == null) return;

            bool fever = FeverAndRushManager.Instance != null && FeverAndRushManager.Instance.IsFeverActive;
            float widthMult = fever ? 1.45f : 1f;
            _line.widthMultiplier = _baseWidth * widthMult;

            Color targetColor = fever ? Color.Lerp(_baseColor, _config.boostedRouteLineColor, 0.55f) : _baseColor;
            targetColor.a = fever ? 0.95f : 0.72f;
            _line.startColor = targetColor;
            _line.endColor = targetColor;
            if (_lineMaterial != null && _lineMaterial.HasProperty("_EmissionColor"))
            {
                _lineMaterial.EnableKeyword("_EMISSION");
                _lineMaterial.SetColor("_EmissionColor", targetColor * (fever ? 2.4f : 0.6f));
            }

            _flowPhase = Mathf.Repeat(_flowPhase + Time.deltaTime * (fever ? 0.65f : 0.28f), 1f);
            for (int i = 0; i < _flowDots.Count; i++)
            {
                float dotT = Mathf.Repeat(_flowPhase + (float)i / _flowDots.Count, 1f);
                Evaluate(dotT, 0f, out Vector3 dotPos, out _, out _);
                _flowDots[i].position = dotPos + Vector3.up * 0.05f;
            }
        }

        private void BuildLineRenderer()
        {
            _line = gameObject.AddComponent<LineRenderer>();
            _line.useWorldSpace = true;
            _line.positionCount = _points.Count;
            _line.SetPositions(_points.ToArray());
            _line.numCapVertices = 4;
            _line.numCornerVertices = 4;
            _line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _line.receiveShadows = false;
            _line.widthMultiplier = _baseWidth;

            _lineMaterial = ProceduralVisuals.CreateEmissiveMaterial(_baseColor, _baseColor, 0.8f);
            _line.material = _lineMaterial;
        }

        private void BuildFlowDots(float scale)
        {
            Material dotMat = ProceduralVisuals.CreateEmissiveMaterial(Color.white, _baseColor, 2.2f);
            for (int i = 0; i < 3; i++)
            {
                var dot = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                dot.name = $"FlowDot_{i}";
                dot.transform.SetParent(transform, false);
                dot.transform.localScale = Vector3.one * (0.48f * scale);
                Destroy(dot.GetComponent<Collider>());
                dot.GetComponent<MeshRenderer>().sharedMaterial = dotMat;
                _flowDots.Add(dot.transform);
            }
        }

        private static Vector3 QuadraticBezier(Vector3 p0, Vector3 p1, Vector3 p2, float t)
        {
            float u = 1f - t;
            return u * u * p0 + 2f * u * t * p1 + t * t * p2;
        }
    }
}
