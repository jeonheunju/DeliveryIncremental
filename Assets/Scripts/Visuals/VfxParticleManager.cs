using System.Collections.Generic;
using OneSecondDelivery.Core;
using UnityEngine;

namespace OneSecondDelivery.Visuals
{
    /// <summary>
    /// 오브젝트 풀 기반의 경량 프로시저럴 3D VFX 시스템 (배달 스파크, 황금 VIP 폭발, 줌아웃 빛 파동, 궤도 로켓 화염).
    /// </summary>
    public sealed class VfxParticleManager : MonoBehaviour
    {
        private sealed class ActiveParticle
        {
            public Transform Transform;
            public MeshRenderer Renderer;
            public Material Material;
            public Vector3 Velocity;
            public Vector3 StartScale;
            public Color BaseColor;
            public float Elapsed;
            public float Duration;
            public bool Gravity;
        }

        private sealed class ActiveRing
        {
            public Transform Transform;
            public MeshRenderer Renderer;
            public Material Material;
            public Color BaseColor;
            public float StartScale;
            public float EndScale;
            public float Elapsed;
            public float Duration;
        }

        public static VfxParticleManager Instance { get; private set; }

        private readonly Stack<ActiveParticle> _particlePool = new Stack<ActiveParticle>();
        private readonly List<ActiveParticle> _activeParticles = new List<ActiveParticle>();
        private readonly Stack<ActiveRing> _ringPool = new Stack<ActiveRing>();
        private readonly List<ActiveRing> _activeRings = new List<ActiveRing>();

        private Transform _poolRoot;
        private Texture2D _ringTex;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
        }

        public void Initialize()
        {
            if (_poolRoot != null)
            {
                Destroy(_poolRoot.gameObject);
            }

            _activeParticles.Clear();
            _particlePool.Clear();
            _activeRings.Clear();
            _ringPool.Clear();

            _poolRoot = new GameObject("VfxPoolRoot").transform;
            _poolRoot.SetParent(transform, false);
            _ringTex = ProceduralVisuals.CreateSoftRingTexture(256, 0.70f, 0.95f, 0.12f);

            for (int i = 0; i < 64; i++)
            {
                _particlePool.Push(CreateParticleItem());
            }

            for (int i = 0; i < 16; i++)
            {
                _ringPool.Push(CreateRingItem());
            }
        }

        public void PlayDeliveryBurst(Vector3 pos, Color color, float phaseScale, bool big)
        {
            if (_poolRoot == null) return;

            int count = big ? 10 : 5;
            float speedScale = phaseScale * (big ? 1.35f : 0.9f);
            for (int i = 0; i < count; i++)
            {
                Vector3 dir = new Vector3(Random.Range(-1f, 1f), Random.Range(1.2f, 2.5f), Random.Range(-1f, 1f)).normalized;
                SpawnParticle(
                    pos + Vector3.up * (0.35f * phaseScale),
                    dir * Random.Range(3.2f, 6.5f) * speedScale,
                    color,
                    Vector3.one * (0.22f * phaseScale),
                    0.45f,
                    gravity: true);
            }

            SpawnRing(pos + Vector3.up * 0.08f, color, 0.9f * phaseScale, (big ? 4.2f : 2.6f) * phaseScale, 0.38f);
        }

        public void PlayGoldenExplosion(Vector3 pos, float phaseScale)
        {
            if (_poolRoot == null) return;

            Color gold = new Color(1f, 0.80f, 0.14f, 1f);
            Color cyan = new Color(0.45f, 0.96f, 1f, 1f);

            for (int i = 0; i < 20; i++)
            {
                Vector3 dir = new Vector3(Random.Range(-1f, 1f), Random.Range(0.9f, 2.8f), Random.Range(-1f, 1f)).normalized;
                SpawnParticle(
                    pos + Vector3.up * (0.6f * phaseScale),
                    dir * Random.Range(5f, 11f) * phaseScale,
                    i % 3 == 0 ? cyan : gold,
                    Vector3.one * (0.32f * phaseScale),
                    0.70f,
                    gravity: true);
            }

            SpawnRing(pos + Vector3.up * 0.1f, gold, 1.2f * phaseScale, 7.5f * phaseScale, 0.55f);
            SpawnRing(pos + Vector3.up * 0.12f, Color.white, 0.6f * phaseScale, 5.2f * phaseScale, 0.42f);
        }

        public void PlayZoomOutRipple(Vector3 center, float maxRadius, Color color)
        {
            if (_poolRoot == null) return;

            SpawnRing(center + Vector3.up * 0.15f, color, maxRadius * 0.12f, maxRadius * 2.1f, 0.85f);
            SpawnRing(center + Vector3.up * 0.18f, Color.white, maxRadius * 0.06f, maxRadius * 1.45f, 0.65f);
        }

        public void PlayRocketImpact(Vector3 pos, float phaseScale)
        {
            PlayGoldenExplosion(pos, phaseScale * 1.5f);
            SpawnRing(pos + Vector3.up * 0.25f, new Color(1f, 0.42f, 0.18f, 1f), 2f * phaseScale, 12f * phaseScale, 0.72f);
        }

        public void PlayJetSpark(Vector3 pos, Color color, float phaseScale)
        {
            if (_poolRoot == null || _activeParticles.Count > 140) return;
            SpawnParticle(
                pos,
                new Vector3(Random.Range(-1f, 1f), Random.Range(0.3f, 1.1f), Random.Range(-1f, 1f)) * phaseScale,
                color,
                Vector3.one * (0.18f * phaseScale),
                0.35f,
                gravity: false);
        }

        private void Update()
        {
            float dt = Time.deltaTime;

            for (int i = _activeParticles.Count - 1; i >= 0; i--)
            {
                ActiveParticle p = _activeParticles[i];
                p.Elapsed += dt;
                float t = Mathf.Clamp01(p.Elapsed / p.Duration);

                if (p.Gravity)
                {
                    p.Velocity += Vector3.down * (p.StartScale.x * 48f * dt);
                }

                p.Transform.position += p.Velocity * dt;
                p.Transform.Rotate(240f * dt, 180f * dt, 0f, Space.Self);
                p.Transform.localScale = p.StartScale * (1f - t * t);

                if (t >= 1f)
                {
                    p.Transform.gameObject.SetActive(false);
                    _activeParticles.RemoveAt(i);
                    _particlePool.Push(p);
                }
            }

            for (int i = _activeRings.Count - 1; i >= 0; i--)
            {
                ActiveRing r = _activeRings[i];
                r.Elapsed += dt;
                float t = Mathf.Clamp01(r.Elapsed / r.Duration);
                float eased = 1f - Mathf.Pow(1f - t, 2.4f);

                float scale = Mathf.Lerp(r.StartScale, r.EndScale, eased);
                r.Transform.localScale = new Vector3(scale, scale, 1f);

                Color c = r.BaseColor;
                c.a = Mathf.Lerp(0.88f, 0f, t);
                r.Material.color = c;

                if (t >= 1f)
                {
                    r.Transform.gameObject.SetActive(false);
                    _activeRings.RemoveAt(i);
                    _ringPool.Push(r);
                }
            }
        }

        private void SpawnParticle(Vector3 pos, Vector3 velocity, Color color, Vector3 startScale, float duration, bool gravity)
        {
            ActiveParticle p = _particlePool.Count > 0 ? _particlePool.Pop() : CreateParticleItem();
            p.Transform.position = pos;
            p.Transform.localScale = startScale;
            p.Transform.gameObject.SetActive(true);
            p.Velocity = velocity;
            p.StartScale = startScale;
            p.BaseColor = color;
            p.Elapsed = 0f;
            p.Duration = Mathf.Max(0.12f, duration);
            p.Gravity = gravity;
            p.Material.color = color;
            if (p.Material.HasProperty("_EmissionColor"))
            {
                p.Material.EnableKeyword("_EMISSION");
                p.Material.SetColor("_EmissionColor", color * 1.6f);
            }
            _activeParticles.Add(p);
        }

        private void SpawnRing(Vector3 pos, Color color, float startScale, float endScale, float duration)
        {
            ActiveRing r = _ringPool.Count > 0 ? _ringPool.Pop() : CreateRingItem();
            r.Transform.position = pos;
            r.Transform.localScale = new Vector3(startScale, startScale, 1f);
            r.Transform.gameObject.SetActive(true);
            r.BaseColor = color;
            r.StartScale = startScale;
            r.EndScale = endScale;
            r.Elapsed = 0f;
            r.Duration = Mathf.Max(0.15f, duration);
            r.Material.color = color;
            _activeRings.Add(r);
        }

        private ActiveParticle CreateParticleItem()
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = "VfxParticle";
            go.transform.SetParent(_poolRoot, false);
            Destroy(go.GetComponent<Collider>());
            var renderer = go.GetComponent<MeshRenderer>();
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            var mat = new Material(ProceduralVisuals.CreateEmissiveMaterial(Color.white, Color.white, 1.8f));
            renderer.material = mat;
            go.SetActive(false);

            return new ActiveParticle
            {
                Transform = go.transform,
                Renderer = renderer,
                Material = mat
            };
        }

        private ActiveRing CreateRingItem()
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Quad);
            go.name = "VfxRing";
            go.transform.SetParent(_poolRoot, false);
            go.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            Destroy(go.GetComponent<Collider>());
            var renderer = go.GetComponent<MeshRenderer>();
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            var mat = new Material(ProceduralVisuals.CreateSpriteMaterial(Color.white, _ringTex));
            renderer.material = mat;
            go.SetActive(false);

            return new ActiveRing
            {
                Transform = go.transform,
                Renderer = renderer,
                Material = mat
            };
        }
    }
}
