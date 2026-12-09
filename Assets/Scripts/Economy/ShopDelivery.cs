using FishNet.Managing;
using FishNet.Object;
using UnityEngine;

namespace ChristmasTree.Economy
{
    public class ShopDelivery : MonoBehaviour
    {
        [SerializeField] private Transform deliveryOrigin;
        [SerializeField] private Vector3 deliveryDirection = new Vector3(1f, 0f, 0f);
        [SerializeField] private float deliverySpeed = 6.0f;
        [SerializeField] private float upwardBoost = 1.2f;
        [SerializeField] private float randomSpread = 0.25f;
        [SerializeField] private float randomTorque = 1.5f;

        public Transform DeliveryOrigin => deliveryOrigin;

        public void Configure(Transform origin)
        {
            deliveryOrigin = origin;
        }

        public bool TryDeliverItem(ShopItemDefinition itemDef, NetworkManager netManager, bool isNetworked)
        {
            GameObject prefab = itemDef != null ? itemDef.ResolveDeliveryPrefab() : null;
            if (prefab == null || deliveryOrigin == null)
                return false;

            Vector3 dir = deliveryDirection.sqrMagnitude > 0.001f ? deliveryDirection.normalized : Vector3.right;
            Vector3 jitter = new Vector3(0f, Random.Range(-0.08f, 0.08f), Random.Range(-0.14f, 0.14f));
            Vector3 spawnPos = deliveryOrigin.position + jitter;
            Quaternion spawnRot = Quaternion.Euler(itemDef.SpawnEulerOffset);

            GameObject instance = Instantiate(prefab, spawnPos, spawnRot);
            if (instance == null)
                return false;

            Rigidbody rb = instance.GetComponent<Rigidbody>();
            if (rb == null)
                rb = instance.AddComponent<Rigidbody>();
            rb.isKinematic = false;
            rb.useGravity = true;

            Collider[] colliders = instance.GetComponentsInChildren<Collider>();
            if (colliders == null || colliders.Length == 0)
            {
                instance.AddComponent<BoxCollider>();
                colliders = instance.GetComponentsInChildren<Collider>();
            }

            Physics.SyncTransforms();
            if (TryComputeSolidBounds(colliders, out Bounds bounds))
            {
                float extentAlongDir = Vector3.Dot(bounds.extents, new Vector3(Mathf.Abs(dir.x), Mathf.Abs(dir.y), Mathf.Abs(dir.z)));
                Vector3 currentAlongDir = Vector3.Project(bounds.center - deliveryOrigin.position, dir);
                Vector3 adjustedPos = instance.transform.position - currentAlongDir + dir * (extentAlongDir + 0.12f);
                adjustedPos.y += deliveryOrigin.position.y - bounds.center.y;
                instance.transform.position = adjustedPos;
                Physics.SyncTransforms();
            }

            rb.position = instance.transform.position;
            rb.rotation = instance.transform.rotation;

            if (isNetworked && netManager != null && instance.TryGetComponent<NetworkObject>(out var nob))
                netManager.ServerManager.Spawn(nob);

            Vector3 lateral = new Vector3(0f, Random.Range(-0.1f, 0.18f), Random.Range(-randomSpread, randomSpread));
            Vector3 launchVel = (dir * deliverySpeed + Vector3.up * upwardBoost + lateral) * itemDef.DeliveryImpulseMultiplier;

            rb.WakeUp();
            rb.AddForce(launchVel, ForceMode.VelocityChange);
            rb.AddTorque(Random.insideUnitSphere * randomTorque, ForceMode.VelocityChange);
            return true;
        }

        private static bool TryComputeSolidBounds(Collider[] colliders, out Bounds combined)
        {
            combined = default;
            bool hasBounds = false;
            if (colliders == null)
                return false;

            for (int i = 0; i < colliders.Length; i++)
            {
                Collider c = colliders[i];
                if (c == null || !c.enabled || c.isTrigger)
                    continue;

                if (!hasBounds)
                {
                    combined = c.bounds;
                    hasBounds = true;
                }
                else
                {
                    combined.Encapsulate(c.bounds);
                }
            }
            return hasBounds;
        }
    }
}
