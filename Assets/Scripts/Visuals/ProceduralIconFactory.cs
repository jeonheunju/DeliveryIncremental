using System.Collections.Generic;
using OneSecondDelivery.Core;
using UnityEngine;

namespace OneSecondDelivery.Visuals
{
    /// <summary>
    /// 외부 PNG/SVG 에셋 없이 64x64 SDF(Signed Distance Field) 프로시저럴 벡터 아이콘 Sprite를 생성 및 캐시한다.
    /// </summary>
    public static class ProceduralIconFactory
    {
        private static readonly Dictionary<SkillIconKind, Sprite> Cache = new Dictionary<SkillIconKind, Sprite>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetCache()
        {
            Cache.Clear();
        }

        public static Sprite GetIcon(SkillIconKind kind)
        {
            if (Cache.TryGetValue(kind, out Sprite cached) && cached != null)
            {
                return cached;
            }

            const int size = 64;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
                name = $"Icon_{kind}"
            };

            Color[] pixels = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    // [-1, 1] 정규화 좌표
                    Vector2 p = new Vector2((x + 0.5f) / size * 2f - 1f, (y + 0.5f) / size * 2f - 1f);
                    float d = EvaluateIconSdf(kind, p);
                    float alpha = 1f - ProceduralVisuals.SmoothStep01(-0.045f, 0.045f, d);
                    pixels[y * size + x] = new Color(1f, 1f, 1f, alpha);
                }
            }

            tex.SetPixels(pixels);
            tex.Apply(false, true);

            Sprite sprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
            sprite.name = $"Icon_{kind}";
            Cache[kind] = sprite;
            return sprite;
        }

        private static float EvaluateIconSdf(SkillIconKind kind, Vector2 p)
        {
            return kind switch
            {
                SkillIconKind.Coin => Mathf.Min(
                    Mathf.Abs(SdCircle(p, 0.70f)) - 0.11f,
                    SdRoundedBox(p, new Vector2(0.09f, 0.34f), 0.03f)),
                SkillIconKind.Bolt => EvaluateBolt(p),
                SkillIconKind.Walk => EvaluateWalk(p),
                SkillIconKind.Bicycle => EvaluateBicycle(p),
                SkillIconKind.Motorcycle => EvaluateMotorcycle(p),
                SkillIconKind.Truck => EvaluateTruck(p),
                SkillIconKind.Train => EvaluateTrain(p),
                SkillIconKind.Ship => EvaluateShip(p),
                SkillIconKind.Plane => EvaluatePlane(p),
                SkillIconKind.Rocket => EvaluateRocket(p),
                SkillIconKind.Aura => Mathf.Min(SdRing(p, 0.68f, 0.11f), SdCircle(p, 0.24f)),
                SkillIconKind.Star => SdStar5(p, 0.76f, 0.36f),
                SkillIconKind.SkillTree => EvaluateSkillTree(p),
                SkillIconKind.Gear => EvaluateGear(p),
                SkillIconKind.Lock => EvaluateLock(p),
                SkillIconKind.Check => EvaluateCheck(p),
                SkillIconKind.Drone => EvaluateDrone(p),
                SkillIconKind.Globe => EvaluateGlobe(p),
                SkillIconKind.Hub => EvaluateHub(p),
                SkillIconKind.Conveyor => EvaluateConveyor(p),
                SkillIconKind.Magnet => Mathf.Min(SdRing(p, 0.62f, 0.14f), SdRoundedBox(p - new Vector2(0f, -0.32f), new Vector2(0.55f, 0.20f), 0.05f)),
                SkillIconKind.Portal => Mathf.Min(SdRing(p, 0.70f, 0.09f), SdRing(p, 0.38f, 0.08f)),
                SkillIconKind.Patent => Mathf.Min(SdStar5(p, 0.66f, 0.30f), SdRing(p, 0.78f, 0.06f)),
                SkillIconKind.Metro => EvaluateMetro(p),
                SkillIconKind.Stamp => EvaluateStamp(p),
                _ => SdCircle(p, 0.55f)
            };
        }

        private static float EvaluateBolt(Vector2 p)
        {
            float top = SdTriangle(p - new Vector2(0.06f, 0.16f), new Vector2(-0.34f, -0.08f), new Vector2(0.24f, 0.65f), new Vector2(0.12f, -0.08f));
            float bot = SdTriangle(p - new Vector2(-0.06f, -0.16f), new Vector2(0.34f, 0.08f), new Vector2(-0.24f, -0.65f), new Vector2(-0.12f, 0.08f));
            return Mathf.Min(top, bot);
        }

        private static float EvaluateWalk(Vector2 p)
        {
            float head = SdCircle(p - new Vector2(0.08f, 0.52f), 0.18f);
            float body = SdSegment(p, new Vector2(-0.02f, 0.30f), new Vector2(0.04f, -0.12f), 0.10f);
            float leg1 = SdSegment(p, new Vector2(0.04f, -0.10f), new Vector2(0.32f, -0.66f), 0.085f);
            float leg2 = SdSegment(p, new Vector2(0.00f, -0.10f), new Vector2(-0.32f, -0.64f), 0.085f);
            float arm1 = SdSegment(p, new Vector2(0.02f, 0.20f), new Vector2(0.36f, -0.02f), 0.07f);
            float pack = SdRoundedBox(p - new Vector2(-0.24f, 0.12f), new Vector2(0.14f, 0.22f), 0.05f);
            return Mathf.Min(Mathf.Min(head, body), Mathf.Min(Mathf.Min(leg1, leg2), Mathf.Min(arm1, pack)));
        }

        private static float EvaluateBicycle(Vector2 p)
        {
            float w1 = SdRing(p - new Vector2(-0.44f, -0.24f), 0.28f, 0.07f);
            float w2 = SdRing(p - new Vector2(0.44f, -0.24f), 0.28f, 0.07f);
            float f1 = SdSegment(p, new Vector2(-0.44f, -0.24f), new Vector2(-0.04f, 0.18f), 0.06f);
            float f2 = SdSegment(p, new Vector2(-0.04f, 0.18f), new Vector2(0.36f, 0.18f), 0.06f);
            float f3 = SdSegment(p, new Vector2(0.36f, 0.18f), new Vector2(0.44f, -0.24f), 0.06f);
            float box = SdRoundedBox(p - new Vector2(-0.46f, 0.26f), new Vector2(0.18f, 0.16f), 0.04f);
            return Mathf.Min(Mathf.Min(w1, w2), Mathf.Min(Mathf.Min(f1, f2), Mathf.Min(f3, box)));
        }

        private static float EvaluateMotorcycle(Vector2 p)
        {
            float w1 = SdRing(p - new Vector2(-0.46f, -0.32f), 0.24f, 0.085f);
            float w2 = SdRing(p - new Vector2(0.46f, -0.32f), 0.24f, 0.085f);
            float body = SdRoundedBox(p - new Vector2(-0.02f, -0.06f), new Vector2(0.52f, 0.18f), 0.08f);
            float front = SdSegment(p, new Vector2(0.24f, 0.02f), new Vector2(0.46f, 0.42f), 0.09f);
            float cargo = SdRoundedBox(p - new Vector2(-0.48f, 0.24f), new Vector2(0.22f, 0.18f), 0.04f);
            return Mathf.Min(Mathf.Min(w1, w2), Mathf.Min(body, Mathf.Min(front, cargo)));
        }

        private static float EvaluateTruck(Vector2 p)
        {
            float cargo = SdRoundedBox(p - new Vector2(-0.18f, 0.10f), new Vector2(0.46f, 0.34f), 0.05f);
            float cab = SdRoundedBox(p - new Vector2(0.44f, -0.02f), new Vector2(0.22f, 0.22f), 0.05f);
            float w1 = SdCircle(p - new Vector2(-0.36f, -0.38f), 0.16f);
            float w2 = SdCircle(p - new Vector2(0.42f, -0.38f), 0.16f);
            return Mathf.Min(Mathf.Min(cargo, cab), Mathf.Min(w1, w2));
        }

        private static float EvaluateTrain(Vector2 p)
        {
            float body = SdRoundedBox(p - new Vector2(0f, 0.06f), new Vector2(0.44f, 0.56f), 0.14f);
            float rail1 = SdSegment(p, new Vector2(-0.56f, -0.74f), new Vector2(-0.24f, -0.42f), 0.06f);
            float rail2 = SdSegment(p, new Vector2(0.56f, -0.74f), new Vector2(0.24f, -0.42f), 0.06f);
            float window = SdRoundedBox(p - new Vector2(0f, 0.24f), new Vector2(0.28f, 0.16f), 0.04f);
            return Mathf.Min(Mathf.Max(body, -window), Mathf.Min(rail1, rail2));
        }

        private static float EvaluateShip(Vector2 p)
        {
            float hull = SdTriangle(p, new Vector2(-0.74f, -0.10f), new Vector2(0.74f, -0.10f), new Vector2(0.42f, -0.50f));
            float hullL = SdTriangle(p, new Vector2(-0.74f, -0.10f), new Vector2(0.42f, -0.50f), new Vector2(-0.46f, -0.50f));
            float deck = SdRoundedBox(p - new Vector2(-0.10f, 0.18f), new Vector2(0.36f, 0.20f), 0.04f);
            float tower = SdRoundedBox(p - new Vector2(-0.22f, 0.48f), new Vector2(0.14f, 0.16f), 0.03f);
            return Mathf.Min(Mathf.Min(hull, hullL), Mathf.Min(deck, tower));
        }

        private static float EvaluatePlane(Vector2 p)
        {
            float body = SdSegment(p, new Vector2(0f, -0.68f), new Vector2(0f, 0.72f), 0.12f);
            float wings = SdTriangle(p, new Vector2(-0.76f, -0.18f), new Vector2(0f, 0.34f), new Vector2(0.76f, -0.18f));
            float tail = SdTriangle(p, new Vector2(-0.34f, -0.68f), new Vector2(0f, -0.34f), new Vector2(0.34f, -0.68f));
            return Mathf.Min(body, Mathf.Min(wings, tail));
        }

        private static float EvaluateRocket(Vector2 p)
        {
            Vector2 q = new Vector2(p.x * 0.75f + p.y * 0.66f, -p.x * 0.66f + p.y * 0.75f);
            float body = SdSegment(q, new Vector2(0f, -0.45f), new Vector2(0f, 0.56f), 0.20f);
            float nose = SdTriangle(q, new Vector2(-0.22f, 0.36f), new Vector2(0f, 0.84f), new Vector2(0.22f, 0.36f));
            float finL = SdTriangle(q, new Vector2(-0.18f, -0.15f), new Vector2(-0.42f, -0.52f), new Vector2(-0.14f, -0.48f));
            float finR = SdTriangle(q, new Vector2(0.18f, -0.15f), new Vector2(0.42f, -0.52f), new Vector2(0.14f, -0.48f));
            float flame = SdCircle(q - new Vector2(0f, -0.66f), 0.15f);
            return Mathf.Min(Mathf.Min(body, nose), Mathf.Min(Mathf.Min(finL, finR), flame));
        }

        private static float EvaluateSkillTree(Vector2 p)
        {
            float n0 = SdCircle(p - new Vector2(0f, -0.50f), 0.18f);
            float n1 = SdCircle(p - new Vector2(-0.46f, 0.12f), 0.16f);
            float n2 = SdCircle(p - new Vector2(0.46f, 0.12f), 0.16f);
            float n3 = SdCircle(p - new Vector2(0f, 0.56f), 0.20f);
            float e1 = SdSegment(p, new Vector2(0f, -0.50f), new Vector2(-0.46f, 0.12f), 0.055f);
            float e2 = SdSegment(p, new Vector2(0f, -0.50f), new Vector2(0.46f, 0.12f), 0.055f);
            float e3 = SdSegment(p, new Vector2(-0.46f, 0.12f), new Vector2(0f, 0.56f), 0.055f);
            float e4 = SdSegment(p, new Vector2(0.46f, 0.12f), new Vector2(0f, 0.56f), 0.055f);
            return Mathf.Min(Mathf.Min(Mathf.Min(n0, n1), Mathf.Min(n2, n3)), Mathf.Min(Mathf.Min(e1, e2), Mathf.Min(e3, e4)));
        }

        private static float EvaluateGear(Vector2 p)
        {
            float ring = SdRing(p, 0.44f, 0.18f);
            float teeth = float.MaxValue;
            for (int i = 0; i < 6; i++)
            {
                float a = i * Mathf.PI / 3f;
                Vector2 dir = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                teeth = Mathf.Min(teeth, SdCircle(p - dir * 0.62f, 0.14f));
            }
            return Mathf.Min(ring, teeth);
        }

        private static float EvaluateLock(Vector2 p)
        {
            float body = SdRoundedBox(p - new Vector2(0f, -0.22f), new Vector2(0.48f, 0.36f), 0.08f);
            float shackle = SdRing(p - new Vector2(0f, 0.22f), 0.30f, 0.09f);
            shackle = Mathf.Max(shackle, -p.y + 0.06f);
            return Mathf.Min(body, shackle);
        }

        private static float EvaluateCheck(Vector2 p)
        {
            float s1 = SdSegment(p, new Vector2(-0.52f, -0.02f), new Vector2(-0.14f, -0.40f), 0.11f);
            float s2 = SdSegment(p, new Vector2(-0.14f, -0.40f), new Vector2(0.56f, 0.42f), 0.11f);
            return Mathf.Min(s1, s2);
        }

        private static float EvaluateDrone(Vector2 p)
        {
            float core = SdCircle(p, 0.22f);
            float arm1 = SdSegment(p, new Vector2(-0.52f, -0.52f), new Vector2(0.52f, 0.52f), 0.06f);
            float arm2 = SdSegment(p, new Vector2(-0.52f, 0.52f), new Vector2(0.52f, -0.52f), 0.06f);
            float r1 = SdRing(p - new Vector2(-0.52f, 0.52f), 0.20f, 0.055f);
            float r2 = SdRing(p - new Vector2(0.52f, 0.52f), 0.20f, 0.055f);
            float r3 = SdRing(p - new Vector2(-0.52f, -0.52f), 0.20f, 0.055f);
            float r4 = SdRing(p - new Vector2(0.52f, -0.52f), 0.20f, 0.055f);
            return Mathf.Min(Mathf.Min(core, Mathf.Min(arm1, arm2)), Mathf.Min(Mathf.Min(r1, r2), Mathf.Min(r3, r4)));
        }

        private static float EvaluateGlobe(Vector2 p)
        {
            float outer = SdRing(p, 0.68f, 0.08f);
            float eq = SdSegment(p, new Vector2(-0.68f, 0f), new Vector2(0.68f, 0f), 0.055f);
            float mer = SdSegment(p, new Vector2(0f, -0.68f), new Vector2(0f, 0.68f), 0.055f);
            float ell = Mathf.Abs(new Vector2(p.x * 1.9f, p.y).magnitude - 0.68f) - 0.05f;
            return Mathf.Min(Mathf.Min(outer, eq), Mathf.Min(mer, ell));
        }

        private static float EvaluateHub(Vector2 p)
        {
            float b1 = SdRoundedBox(p - new Vector2(0f, -0.04f), new Vector2(0.20f, 0.54f), 0.04f);
            float b2 = SdRoundedBox(p - new Vector2(-0.38f, -0.22f), new Vector2(0.16f, 0.36f), 0.04f);
            float b3 = SdRoundedBox(p - new Vector2(0.38f, -0.18f), new Vector2(0.16f, 0.40f), 0.04f);
            float baseL = SdSegment(p, new Vector2(-0.65f, -0.62f), new Vector2(0.65f, -0.62f), 0.06f);
            return Mathf.Min(Mathf.Min(b1, b2), Mathf.Min(b3, baseL));
        }

        private static float EvaluateConveyor(Vector2 p)
        {
            float track = SdRoundedBox(p - new Vector2(0f, -0.28f), new Vector2(0.68f, 0.16f), 0.10f);
            float box1 = SdRoundedBox(p - new Vector2(-0.30f, 0.12f), new Vector2(0.20f, 0.20f), 0.04f);
            float box2 = SdRoundedBox(p - new Vector2(0.26f, 0.12f), new Vector2(0.20f, 0.20f), 0.04f);
            return Mathf.Min(track, Mathf.Min(box1, box2));
        }

        // ─── 2D SDF Primitives ───
        // 수도권 전철 아이콘: 둥근 박스 차체 + 바퀴 2개 + 선로
        private static float EvaluateMetro(Vector2 p)
        {
            float body = SdRoundedBox(p - new Vector2(0f, 0.12f), new Vector2(0.52f, 0.34f), 0.12f);
            float w1 = SdCircle(p - new Vector2(-0.28f, -0.34f), 0.12f);
            float w2 = SdCircle(p - new Vector2(0.28f, -0.34f), 0.12f);
            float rail = SdSegment(p, new Vector2(-0.68f, -0.58f), new Vector2(0.68f, -0.58f), 0.06f);
            return Mathf.Min(Mathf.Min(body, w1), Mathf.Min(w2, rail));
        }

        // 허가 인장 아이콘: 원형 링 + 중앙 체크
        private static float EvaluateStamp(Vector2 p)
        {
            float ring = SdRing(p, 0.62f, 0.10f);
            float stem = SdSegment(p, new Vector2(-0.24f, 0.02f), new Vector2(-0.04f, -0.24f), 0.09f);
            float tick = SdSegment(p, new Vector2(-0.04f, -0.24f), new Vector2(0.30f, 0.26f), 0.09f);
            return Mathf.Min(ring, Mathf.Min(stem, tick));
        }

        // ─── 2D SDF Primitives ───

        private static float SdCircle(Vector2 p, float r) => p.magnitude - r;

        private static float SdRing(Vector2 p, float r, float thickness) => Mathf.Abs(p.magnitude - r) - thickness;

        private static float SdRoundedBox(Vector2 p, Vector2 b, float r)
        {
            Vector2 q = new Vector2(Mathf.Abs(p.x), Mathf.Abs(p.y)) - b + new Vector2(r, r);
            return new Vector2(Mathf.Max(q.x, 0f), Mathf.Max(q.y, 0f)).magnitude + Mathf.Min(Mathf.Max(q.x, q.y), 0f) - r;
        }

        private static float SdSegment(Vector2 p, Vector2 a, Vector2 b, float r)
        {
            Vector2 pa = p - a;
            Vector2 ba = b - a;
            float h = Mathf.Clamp01(Vector2.Dot(pa, ba) / Mathf.Max(0.0001f, Vector2.Dot(ba, ba)));
            return (pa - ba * h).magnitude - r;
        }

        private static float SdTriangle(Vector2 p, Vector2 p0, Vector2 p1, Vector2 p2)
        {
            Vector2 e0 = p1 - p0, e1 = p2 - p1, e2 = p0 - p2;
            Vector2 v0 = p - p0, v1 = p - p1, v2 = p - p2;
            Vector2 pq0 = v0 - e0 * Mathf.Clamp01(Vector2.Dot(v0, e0) / Mathf.Max(0.0001f, Vector2.Dot(e0, e0)));
            Vector2 pq1 = v1 - e1 * Mathf.Clamp01(Vector2.Dot(v1, e1) / Mathf.Max(0.0001f, Vector2.Dot(e1, e1)));
            Vector2 pq2 = v2 - e2 * Mathf.Clamp01(Vector2.Dot(v2, e2) / Mathf.Max(0.0001f, Vector2.Dot(e2, e2)));
            float s = Mathf.Sign(e0.x * e2.y - e0.y * e2.x);
            Vector2 d = Vector2.Min(
                Vector2.Min(new Vector2(Vector2.Dot(pq0, pq0), s * (v0.x * e0.y - v0.y * e0.x)),
                            new Vector2(Vector2.Dot(pq1, pq1), s * (v1.x * e1.y - v1.y * e1.x))),
                            new Vector2(Vector2.Dot(pq2, pq2), s * (v2.x * e2.y - v2.y * e2.x)));
            return -Mathf.Sqrt(d.x) * Mathf.Sign(d.y);
        }

        private static float SdStar5(Vector2 p, float r, float rf)
        {
            Vector2 k1 = new Vector2(0.80901699f, -0.58778525f);
            Vector2 k2 = new Vector2(-k1.x, k1.y);
            p.x = Mathf.Abs(p.x);
            p -= 2f * Mathf.Max(Vector2.Dot(k1, p), 0f) * k1;
            p -= 2f * Mathf.Max(Vector2.Dot(k2, p), 0f) * k2;
            p.x = Mathf.Abs(p.x);
            p.y -= r;
            Vector2 ba = rf * new Vector2(-k1.y, k1.x) - new Vector2(0f, 1f);
            float h = Mathf.Clamp(Vector2.Dot(p, ba) / Vector2.Dot(ba, ba), 0f, r);
            return (p - ba * h).magnitude * Mathf.Sign(p.y * ba.x - p.x * ba.y);
        }
    }
}
