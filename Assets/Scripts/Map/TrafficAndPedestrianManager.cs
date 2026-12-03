using System.Collections.Generic;
using OneSecondDelivery.Core;
using UnityEngine;

namespace OneSecondDelivery.Map
{
    /// <summary>
    /// Phase 1(동네) 도로 위를 우측통행으로 주행하는 자동차·택시·버스와
    /// 보도(인도) 위를 걷는 보행자 NPC를 관리해 생동감 있는 리얼 도시를 구현한다.
    /// </summary>
    public sealed class TrafficAndPedestrianManager : MonoBehaviour
    {
        private sealed class TrafficCar
        {
            public Transform Root;
            public RoadNode CurrentNode;
            public RoadNode NextNode;
            public float Speed;
            public float LaneOffset;
        }

        private sealed class Pedestrian
        {
            public Transform Root;
            public Transform Body;
            public Rect LoopRect;
            public int CornerIndex;
            public float Speed;
            public float WalkPhase;
        }

        public static TrafficAndPedestrianManager Instance { get; private set; }

        private readonly List<TrafficCar> _cars = new List<TrafficCar>();
        private readonly List<Pedestrian> _pedestrians = new List<Pedestrian>();

        private NeighborhoodMapGenerator _map;
        private Transform _root;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
        }

        public void Initialize(NeighborhoodMapGenerator map)
        {
            _map = map;
            if (_root != null) Destroy(_root.gameObject);
            _cars.Clear();
            _pedestrians.Clear();

            _root = new GameObject("TrafficAndPedestriansRoot").transform;
            _root.SetParent(transform, false);

            SpawnTrafficCars(18);
            SpawnPedestrians(28);

            if (GameManager.Instance != null)
            {
                GameManager.Instance.OnViewingPhaseChanged -= HandleViewingPhaseChanged;
                GameManager.Instance.OnViewingPhaseChanged += HandleViewingPhaseChanged;
                HandleViewingPhaseChanged(GameManager.Instance.ViewingPhase);
            }
        }

        private void OnDestroy()
        {
            if (GameManager.Instance != null)
            {
                GameManager.Instance.OnViewingPhaseChanged -= HandleViewingPhaseChanged;
            }
        }

        private void HandleViewingPhaseChanged(GamePhase phase)
        {
            if (_root != null)
            {
                bool active = phase == GamePhase.Neighborhood;
                if (_root.gameObject.activeSelf != active) _root.gameObject.SetActive(active);
            }
        }

        /// <summary>플레이어 라이더가 도로 위 주행 차량과 부딪혔는지 검사한다.</summary>
        public bool TryGetCollidingCar(Vector3 riderPos, float hitRadius, out Vector3 pushDir)
        {
            pushDir = Vector3.zero;
            float rSqr = hitRadius * hitRadius;
            for (int i = 0; i < _cars.Count; i++)
            {
                if (_cars[i].Root == null) continue;
                Vector3 diff = riderPos - _cars[i].Root.position;
                diff.y = 0f;
                float sqr = diff.sqrMagnitude;
                if (sqr < rSqr && sqr > 0.0001f)
                {
                    pushDir = diff.normalized;
                    return true;
                }
            }
            return false;
        }

        private void Update()
        {
            if (_root == null || !_root.gameObject.activeSelf || _map == null) return;
            if (GameManager.Instance != null && (GameManager.Instance.IsSkillTreeOpen || GameManager.Instance.IsEndingPlaying)) return;

            float dt = Time.deltaTime;
            UpdateCars(dt);
            UpdatePedestrians(dt);
        }

        private void UpdateCars(float dt)
        {
            for (int i = 0; i < _cars.Count; i++)
            {
                TrafficCar car = _cars[i];
                if (car.Root == null || car.NextNode == null) continue;

                Vector3 segDir = (car.NextNode.Position - car.CurrentNode.Position);
                segDir.y = 0f;
                Vector3 fwd = segDir.sqrMagnitude > 0.001f ? segDir.normalized : Vector3.forward;
                Vector3 right = new Vector3(fwd.z, 0f, -fwd.x);
                Vector3 targetPos = car.NextNode.Position + right * car.LaneOffset;
                targetPos.y = 0.06f;

                Vector3 delta = targetPos - car.Root.position;
                delta.y = 0f;
                float dist = delta.magnitude;

                if (dist <= 0.25f)
                {
                    RoadNode prev = car.CurrentNode;
                    car.CurrentNode = car.NextNode;
                    car.NextNode = PickNextRoadNode(car.CurrentNode, prev);
                    continue;
                }

                Vector3 dir = delta / dist;
                car.Root.position += dir * Mathf.Min(dist, car.Speed * dt);
                Quaternion targetRot = Quaternion.LookRotation(dir, Vector3.up);
                car.Root.rotation = Quaternion.Slerp(car.Root.rotation, targetRot, Mathf.Clamp01(dt * 10f));
            }
        }

        private void UpdatePedestrians(float dt)
        {
            for (int i = 0; i < _pedestrians.Count; i++)
            {
                Pedestrian p = _pedestrians[i];
                if (p.Root == null) continue;

                Vector3 target = GetCornerPosition(p.LoopRect, p.CornerIndex);
                Vector3 delta = target - p.Root.position;
                delta.y = 0f;
                float dist = delta.magnitude;

                if (dist <= 0.12f)
                {
                    p.CornerIndex = (p.CornerIndex + 1) % 4;
                    continue;
                }

                Vector3 dir = delta / dist;
                p.Root.position += dir * Mathf.Min(dist, p.Speed * dt);
                p.Root.rotation = Quaternion.Slerp(p.Root.rotation, Quaternion.LookRotation(dir, Vector3.up), Mathf.Clamp01(dt * 10f));

                p.WalkPhase += dt * p.Speed * 7f;
                if (p.Body != null)
                {
                    p.Body.localPosition = new Vector3(0f, Mathf.Abs(Mathf.Sin(p.WalkPhase)) * 0.08f, 0f);
                    p.Body.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(p.WalkPhase) * 6f);
                }
            }
        }

        private static Vector3 GetCornerPosition(Rect r, int idx)
        {
            return idx switch
            {
                0 => new Vector3(r.xMin, 0.07f, r.yMin),
                1 => new Vector3(r.xMax, 0.07f, r.yMin),
                2 => new Vector3(r.xMax, 0.07f, r.yMax),
                _ => new Vector3(r.xMin, 0.07f, r.yMax)
            };
        }

        private static RoadNode PickNextRoadNode(RoadNode current, RoadNode previous)
        {
            if (current == null || current.Neighbors.Count == 0) return current;
            if (current.Neighbors.Count == 1) return current.Neighbors[0];

            // 가능하면 직진/좌우회전 우선 (유턴 최소화)
            RoadNode candidate = current.Neighbors[Random.Range(0, current.Neighbors.Count)];
            for (int attempt = 0; attempt < 4; attempt++)
            {
                if (candidate != previous) break;
                candidate = current.Neighbors[Random.Range(0, current.Neighbors.Count)];
            }
            return candidate;
        }

        private void SpawnTrafficCars(int count)
        {
            if (_map == null || _map.Graph == null || _map.Graph.Nodes.Count == 0) return;

            var nodes = _map.Graph.Nodes;
            Color[] sedanColors =
            {
                new Color(0.92f, 0.93f, 0.95f), // 화이트 승용차
                new Color(0.24f, 0.28f, 0.34f), // 다크 그레이
                new Color(0.70f, 0.74f, 0.79f), // 실버
                new Color(0.18f, 0.34f, 0.56f), // 네이비
                new Color(0.78f, 0.22f, 0.22f)  // 와인 레드
            };

            for (int i = 0; i < count; i++)
            {
                RoadNode start = nodes[Random.Range(0, nodes.Count)];
                if (start.Neighbors.Count == 0) continue;
                RoadNode next = start.Neighbors[Random.Range(0, start.Neighbors.Count)];

                bool isBus = i % 6 == 0;
                bool isTaxi = !isBus && (i % 3 == 0);
                Color bodyColor = isBus
                    ? new Color(0.14f, 0.42f, 0.84f) // 서울 파란 버스
                    : (isTaxi ? new Color(1f, 0.62f, 0.10f) : sedanColors[i % sedanColors.Length]);

                Transform carTransform = BuildCarModel(bodyColor, isBus, isTaxi);
                carTransform.SetParent(_root, false);

                Vector3 segDir = (next.Position - start.Position).normalized;
                Vector3 right = new Vector3(segDir.z, 0f, -segDir.x);
                float laneOffset = 0.52f;
                carTransform.position = start.Position + right * laneOffset + Vector3.up * 0.06f;
                carTransform.rotation = Quaternion.LookRotation(segDir, Vector3.up);

                _cars.Add(new TrafficCar
                {
                    Root = carTransform,
                    CurrentNode = start,
                    NextNode = next,
                    Speed = isBus ? Random.Range(3.6f, 4.4f) : Random.Range(4.8f, 6.8f),
                    LaneOffset = laneOffset
                });
            }
        }

        private static Transform BuildCarModel(Color bodyColor, bool isBus, bool isTaxi)
        {
            var root = new GameObject(isBus ? "TrafficBus" : (isTaxi ? "TrafficTaxi" : "TrafficSedan")).transform;
            Material bodyMat = ProceduralVisuals.CreateLitMaterial(bodyColor, 0.45f, true);
            Material glassMat = ProceduralVisuals.CreateLitMaterial(new Color(0.16f, 0.24f, 0.34f), 0.72f, true);
            Material wheelMat = ProceduralVisuals.CreateLitMaterial(new Color(0.12f, 0.13f, 0.15f), 0.15f, true);
            Material lightMat = ProceduralVisuals.CreateEmissiveMaterial(new Color(1f, 0.95f, 0.75f), new Color(1f, 0.90f, 0.60f), 1.6f);

            float len = isBus ? 2.45f : 1.48f;
            float wid = isBus ? 0.96f : 0.76f;
            float hgt = isBus ? 0.92f : 0.42f;

            var chassis = GameObject.CreatePrimitive(PrimitiveType.Cube);
            chassis.transform.SetParent(root, false);
            chassis.transform.localPosition = new Vector3(0f, hgt * 0.5f + 0.14f, 0f);
            chassis.transform.localScale = new Vector3(wid, hgt, len);
            Destroy(chassis.GetComponent<Collider>());
            chassis.GetComponent<MeshRenderer>().sharedMaterial = bodyMat;

            if (!isBus)
            {
                var cabin = GameObject.CreatePrimitive(PrimitiveType.Cube);
                cabin.transform.SetParent(root, false);
                cabin.transform.localPosition = new Vector3(0f, hgt + 0.30f, -0.08f);
                cabin.transform.localScale = new Vector3(wid * 0.86f, 0.34f, len * 0.54f);
                Destroy(cabin.GetComponent<Collider>());
                cabin.GetComponent<MeshRenderer>().sharedMaterial = glassMat;

                if (isTaxi)
                {
                    var sign = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    sign.transform.SetParent(root, false);
                    sign.transform.localPosition = new Vector3(0f, hgt + 0.52f, -0.05f);
                    sign.transform.localScale = new Vector3(0.32f, 0.12f, 0.16f);
                    Destroy(sign.GetComponent<Collider>());
                    sign.GetComponent<MeshRenderer>().sharedMaterial = lightMat;
                }
            }
            else
            {
                var winBand = GameObject.CreatePrimitive(PrimitiveType.Cube);
                winBand.transform.SetParent(root, false);
                winBand.transform.localPosition = new Vector3(0f, hgt * 0.72f + 0.12f, 0.04f);
                winBand.transform.localScale = new Vector3(wid + 0.02f, 0.36f, len * 0.86f);
                Destroy(winBand.GetComponent<Collider>());
                winBand.GetComponent<MeshRenderer>().sharedMaterial = glassMat;
            }

            // 헤드라이트 2개
            for (int side = -1; side <= 1; side += 2)
            {
                var hl = GameObject.CreatePrimitive(PrimitiveType.Cube);
                hl.transform.SetParent(root, false);
                hl.transform.localPosition = new Vector3(side * wid * 0.32f, 0.34f, len * 0.50f + 0.01f);
                hl.transform.localScale = new Vector3(0.16f, 0.12f, 0.04f);
                Destroy(hl.GetComponent<Collider>());
                hl.GetComponent<MeshRenderer>().sharedMaterial = lightMat;
            }

            // 바퀴 4개
            float wz = len * 0.32f;
            float wx = wid * 0.48f;
            Vector3[] wheelPos =
            {
                new Vector3(-wx, 0.14f, wz), new Vector3(wx, 0.14f, wz),
                new Vector3(-wx, 0.14f, -wz), new Vector3(wx, 0.14f, -wz)
            };
            for (int w = 0; w < wheelPos.Length; w++)
            {
                var wheel = GameObject.CreatePrimitive(PrimitiveType.Cube);
                wheel.transform.SetParent(root, false);
                wheel.transform.localPosition = wheelPos[w];
                wheel.transform.localScale = new Vector3(0.12f, 0.26f, 0.28f);
                Destroy(wheel.GetComponent<Collider>());
                wheel.GetComponent<MeshRenderer>().sharedMaterial = wheelMat;
            }

            return root;
        }

        private void SpawnPedestrians(int count)
        {
            if (_map == null || _map.SidewalkLoops.Count == 0) return;

            Color[] jacketColors =
            {
                new Color(0.24f, 0.48f, 0.78f),
                new Color(0.84f, 0.36f, 0.34f),
                new Color(0.92f, 0.74f, 0.26f),
                new Color(0.32f, 0.66f, 0.48f),
                new Color(0.28f, 0.30f, 0.36f),
                new Color(0.76f, 0.50f, 0.78f)
            };
            Material skinMat = ProceduralVisuals.CreateLitMaterial(new Color(0.96f, 0.82f, 0.70f), 0.18f, true);
            Material pantsMat = ProceduralVisuals.CreateLitMaterial(new Color(0.18f, 0.22f, 0.28f), 0.12f, true);

            for (int i = 0; i < count; i++)
            {
                Rect loop = _map.SidewalkLoops[Random.Range(0, _map.SidewalkLoops.Count)];
                int corner = Random.Range(0, 4);

                var root = new GameObject($"Pedestrian_{i}").transform;
                root.SetParent(_root, false);
                root.position = GetCornerPosition(loop, corner);

                var body = new GameObject("Body").transform;
                body.SetParent(root, false);

                var legs = GameObject.CreatePrimitive(PrimitiveType.Cube);
                legs.transform.SetParent(body, false);
                legs.transform.localPosition = new Vector3(0f, 0.18f, 0f);
                legs.transform.localScale = new Vector3(0.22f, 0.36f, 0.18f);
                Destroy(legs.GetComponent<Collider>());
                legs.GetComponent<MeshRenderer>().sharedMaterial = pantsMat;

                var torso = GameObject.CreatePrimitive(PrimitiveType.Cube);
                torso.transform.SetParent(body, false);
                torso.transform.localPosition = new Vector3(0f, 0.50f, 0f);
                torso.transform.localScale = new Vector3(0.28f, 0.34f, 0.20f);
                Destroy(torso.GetComponent<Collider>());
                torso.GetComponent<MeshRenderer>().sharedMaterial =
                    ProceduralVisuals.CreateLitMaterial(jacketColors[i % jacketColors.Length], 0.18f, true);

                var head = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                head.transform.SetParent(body, false);
                head.transform.localPosition = new Vector3(0f, 0.78f, 0f);
                head.transform.localScale = Vector3.one * 0.24f;
                Destroy(head.GetComponent<Collider>());
                head.GetComponent<MeshRenderer>().sharedMaterial = skinMat;

                _pedestrians.Add(new Pedestrian
                {
                    Root = root,
                    Body = body,
                    LoopRect = loop,
                    CornerIndex = (corner + 1) % 4,
                    Speed = Random.Range(1.25f, 1.95f),
                    WalkPhase = Random.Range(0f, 6.28f)
                });
            }
        }
    }
}
