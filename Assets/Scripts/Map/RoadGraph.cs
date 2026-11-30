using System.Collections.Generic;
using UnityEngine;

namespace OneSecondDelivery.Map
{
    public sealed class RoadNode
    {
        public int Id { get; }
        public Vector3 Position { get; }
        public bool IsMainAvenue { get; }
        public List<RoadNode> Neighbors { get; } = new List<RoadNode>();

        public RoadNode(int id, Vector3 position, bool isMainAvenue)
        {
            Id = id;
            Position = position;
            IsMainAvenue = isMainAvenue;
        }
    }

    /// <summary>
    /// 도로 교차점 그래프 및 A* 최단 경로(지름길 해금 시 직선 경로) 탐색기.
    /// </summary>
    public sealed class RoadGraph
    {
        private readonly List<RoadNode> _nodes = new List<RoadNode>();
        public IReadOnlyList<RoadNode> Nodes => _nodes;

        public RoadNode AddNode(Vector3 position, bool isMainAvenue = false)
        {
            position.y = 0f;
            var node = new RoadNode(_nodes.Count, position, isMainAvenue);
            _nodes.Add(node);
            return node;
        }

        public void ConnectBidirectional(RoadNode a, RoadNode b)
        {
            if (a == null || b == null || a == b)
            {
                return;
            }

            if (!a.Neighbors.Contains(b))
            {
                a.Neighbors.Add(b);
            }

            if (!b.Neighbors.Contains(a))
            {
                b.Neighbors.Add(a);
            }
        }

        public RoadNode FindNearestNode(Vector3 position)
        {
            position.y = 0f;
            RoadNode best = null;
            float bestSqr = float.MaxValue;

            for (int i = 0; i < _nodes.Count; i++)
            {
                RoadNode node = _nodes[i];
                float sqr = (node.Position - position).sqrMagnitude;
                if (sqr < bestSqr)
                {
                    bestSqr = sqr;
                    best = node;
                }
            }

            return best;
        }

        public List<Vector3> FindPath(Vector3 startPos, Vector3 endPos, bool ignoreRoads)
        {
            startPos.y = 0f;
            endPos.y = 0f;

            var result = new List<Vector3>(16);
            if (ignoreRoads || _nodes.Count == 0)
            {
                result.Add(startPos);
                if ((endPos - startPos).sqrMagnitude > 0.01f)
                {
                    result.Add(endPos);
                }
                return result;
            }

            RoadNode startNode = FindNearestNode(startPos);
            RoadNode endNode = FindNearestNode(endPos);
            if (startNode == null || endNode == null)
            {
                result.Add(startPos);
                result.Add(endPos);
                return result;
            }

            List<RoadNode> nodePath = RunAStar(startNode, endNode);
            result.Add(startPos);

            for (int i = 0; i < nodePath.Count; i++)
            {
                AddPointIfDistinct(result, nodePath[i].Position);
            }

            AddPointIfDistinct(result, endPos);
            return result;
        }

        private List<RoadNode> RunAStar(RoadNode start, RoadNode goal)
        {
            var path = new List<RoadNode>();
            if (start == goal)
            {
                path.Add(start);
                return path;
            }

            var openSet = new List<RoadNode> { start };
            var closedSet = new HashSet<int>();
            var cameFrom = new Dictionary<int, RoadNode>();
            var gScore = new Dictionary<int, float> { [start.Id] = 0f };
            var fScore = new Dictionary<int, float> { [start.Id] = Vector3.Distance(start.Position, goal.Position) };

            while (openSet.Count > 0)
            {
                int bestIndex = 0;
                float bestF = fScore[openSet[0].Id];
                for (int i = 1; i < openSet.Count; i++)
                {
                    float candidateF = fScore.TryGetValue(openSet[i].Id, out float f) ? f : float.MaxValue;
                    if (candidateF < bestF)
                    {
                        bestF = candidateF;
                        bestIndex = i;
                    }
                }

                RoadNode current = openSet[bestIndex];
                if (current == goal)
                {
                    ReconstructPath(cameFrom, current, path);
                    return path;
                }

                openSet.RemoveAt(bestIndex);
                closedSet.Add(current.Id);

                for (int i = 0; i < current.Neighbors.Count; i++)
                {
                    RoadNode neighbor = current.Neighbors[i];
                    if (closedSet.Contains(neighbor.Id))
                    {
                        continue;
                    }

                    float stepDist = Vector3.Distance(current.Position, neighbor.Position);
                    float tentativeG = gScore[current.Id] + stepDist;

                    if (!gScore.TryGetValue(neighbor.Id, out float existingG) || tentativeG < existingG)
                    {
                        cameFrom[neighbor.Id] = current;
                        gScore[neighbor.Id] = tentativeG;
                        fScore[neighbor.Id] = tentativeG + Vector3.Distance(neighbor.Position, goal.Position);
                        if (!openSet.Contains(neighbor))
                        {
                            openSet.Add(neighbor);
                        }
                    }
                }
            }

            path.Add(start);
            path.Add(goal);
            return path;
        }

        private static void ReconstructPath(Dictionary<int, RoadNode> cameFrom, RoadNode current, List<RoadNode> output)
        {
            output.Add(current);
            while (cameFrom.TryGetValue(current.Id, out RoadNode prev))
            {
                current = prev;
                output.Add(current);
            }

            output.Reverse();
        }

        private static void AddPointIfDistinct(List<Vector3> list, Vector3 point)
        {
            if (list.Count == 0 || (list[list.Count - 1] - point).sqrMagnitude > 0.02f)
            {
                list.Add(point);
            }
        }
    }
}
