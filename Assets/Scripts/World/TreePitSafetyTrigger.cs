using UnityEngine;

namespace ChristmasTree
{
    [RequireComponent(typeof(Collider))]
    public class TreePitSafetyTrigger : MonoBehaviour
    {
        [SerializeField] private TreeTrunkController trunkController;
        [SerializeField] private float ejectRadius = 7.2f;
        [SerializeField] private float ejectHeight = 0.85f;

        private void Awake()
        {
            if (trunkController == null)
                trunkController = FindAnyObjectByType<TreeTrunkController>();
        }

        private void OnTriggerEnter(Collider other)
        {
            if (trunkController != null && trunkController.IsUpright)
                return;

            var player = other.GetComponentInParent<ElfPlayerController>();
            if (player != null)
            {
                Vector3 safePos = ComputeSafePosition(player.transform.position);
                var cc = player.GetComponent<CharacterController>();
                if (cc != null)
                    cc.enabled = false;
                player.transform.position = safePos;
                if (cc != null)
                    cc.enabled = true;

                var rb = player.GetComponent<Rigidbody>();
                if (rb != null && !rb.isKinematic)
                    rb.linearVelocity = Vector3.zero;
                return;
            }

            var item = other.GetComponentInParent<GrabbableItem>();
            if (item != null && item.State == GrabbableItem.ItemState.Loose)
            {
                Vector3 safePos = ComputeSafePosition(item.transform.position);
                item.transform.position = safePos + Vector3.up * 0.4f;
                var rb = item.GetComponent<Rigidbody>();
                if (rb != null && !rb.isKinematic)
                {
                    rb.linearVelocity = Vector3.zero;
                    rb.angularVelocity = Vector3.zero;
                }
            }
        }

        private Vector3 ComputeSafePosition(Vector3 currentWorldPos)
        {
            Vector3 center = transform.position;
            Vector3 radial = new Vector3(currentWorldPos.x - center.x, 0f, currentWorldPos.z - center.z);
            if (radial.sqrMagnitude < 0.01f)
                radial = Vector3.back;
            radial.Normalize();
            return new Vector3(center.x + radial.x * ejectRadius, ejectHeight, center.z + radial.z * ejectRadius);
        }
    }
}
