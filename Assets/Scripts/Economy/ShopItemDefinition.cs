using UnityEngine;

namespace ChristmasTree.Economy
{
    [CreateAssetMenu(fileName = "ShopItem", menuName = "Christmas Tree/Shop/Item Definition")]
    public class ShopItemDefinition : ShopEntryDefinition
    {
        [Header("Physical Delivery")]
        [SerializeField] private GameObject itemPrefab;
        [SerializeField] private int maxStockPerShift = -1;
        [Min(0.1f)] [SerializeField] private float deliveryImpulseMultiplier = 1f;
        [SerializeField] private Vector3 spawnEulerOffset;

        public GameObject ItemPrefab => itemPrefab;
        public int MaxStockPerShift => maxStockPerShift;
        public float DeliveryImpulseMultiplier => Mathf.Max(0.1f, deliveryImpulseMultiplier);
        public Vector3 SpawnEulerOffset => spawnEulerOffset;

        public void ConfigureItem(GameObject prefab, int stockPerShift = -1, float impulseMult = 1f)
        {
            itemPrefab = prefab;
            maxStockPerShift = stockPerShift;
            deliveryImpulseMultiplier = Mathf.Max(0.1f, impulseMult);
            SetCategory(ShopCategory.Items);
        }

        protected override void OnValidate()
        {
            base.OnValidate();
            SetCategory(ShopCategory.Items);
        }
    }
}
