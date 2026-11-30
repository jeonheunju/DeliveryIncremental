using UnityEngine;

namespace OneSecondDelivery.Map
{
    public abstract class DeliveryNode : MonoBehaviour
    {
        public int NodeId { get; protected set; }
        public string DisplayName { get; protected set; }
        public Vector3 RoadAnchorPosition { get; protected set; }
        public Vector3 VisualCenter { get; protected set; }
    }
}
