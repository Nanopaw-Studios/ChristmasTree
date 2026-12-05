using FishNet.Managing;
using FishNet.Object;
using UnityEngine;

namespace ChristmasTree.Economy
{
    public class ShopDelivery : MonoBehaviour
    {
        [SerializeField] private Transform deliveryOrigin;
        [SerializeField] private Vector3 deliveryDirection = new Vector3(1f, 0f, 0f);
        [SerializeField] private float deliverySpeed = 6.5f;
        [SerializeField] private float upwardBoost = 2.2f;
        [SerializeField] private float randomSpread = 0.6f;
        [SerializeField] private float randomTorque = 2.5f;

        public Transform DeliveryOrigin => deliveryOrigin;

        public void Configure(Transform origin)
        {
            deliveryOrigin = origin;
        }

        public bool TryDeliverItem(ShopItemDefinition itemDef, NetworkManager netManager, bool isNetworked)
        {
            if (itemDef == null || itemDef.ItemPrefab == null || deliveryOrigin == null)
                return false;

            Vector3 jitter = new Vector3(0f, Random.Range(-0.12f, 0.12f), Random.Range(-0.18f, 0.18f));
            Vector3 spawnPos = deliveryOrigin.position + jitter;
            Quaternion spawnRot = Quaternion.Euler(itemDef.SpawnEulerOffset);

            GameObject instance = Instantiate(itemDef.ItemPrefab, spawnPos, spawnRot);
            if (instance == null)
                return false;

            Rigidbody rb = instance.GetComponent<Rigidbody>();
            if (rb == null)
                rb = instance.AddComponent<Rigidbody>();
            rb.isKinematic = false;
            rb.useGravity = true;

            Collider col = instance.GetComponentInChildren<Collider>();
            if (col == null)
                instance.AddComponent<BoxCollider>();

            if (isNetworked && netManager != null && instance.TryGetComponent<NetworkObject>(out var nob))
                netManager.ServerManager.Spawn(nob);

            Vector3 dir = deliveryDirection.sqrMagnitude > 0.001f ? deliveryDirection.normalized : Vector3.right;
            Vector3 lateral = new Vector3(0f, Random.Range(-0.15f, 0.25f), Random.Range(-randomSpread, randomSpread));
            Vector3 launchVel = (dir * deliverySpeed + Vector3.up * upwardBoost + lateral) * itemDef.DeliveryImpulseMultiplier;

            rb.WakeUp();
            rb.AddForce(launchVel, ForceMode.VelocityChange);
            rb.AddTorque(Random.insideUnitSphere * randomTorque, ForceMode.VelocityChange);
            return true;
        }
    }
}
