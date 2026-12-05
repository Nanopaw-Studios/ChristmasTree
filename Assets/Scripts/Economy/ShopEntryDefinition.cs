using UnityEngine;

namespace ChristmasTree.Economy
{
    public enum ShopCategory
    {
        Items = 0,
        Upgrades = 1
    }

    public abstract class ShopEntryDefinition : ScriptableObject
    {
        [SerializeField] private string entryId;
        [SerializeField] private string displayName;
        [TextArea(2, 4)] [SerializeField] private string description;
        [SerializeField] private Sprite icon;
        [Min(0)] [SerializeField] private int pricePmc = 50;
        [SerializeField] private ShopCategory category = ShopCategory.Items;
        [SerializeField] private bool available = true;

        public string EntryId => entryId;
        public string DisplayName => string.IsNullOrWhiteSpace(displayName) ? name : displayName;
        public string Description => description ?? string.Empty;
        public Sprite Icon => icon;
        public int PricePmc => Mathf.Max(0, pricePmc);
        public ShopCategory Category => category;
        public bool Available => available;

        protected void SetCategory(ShopCategory cat) => category = cat;

        public void ConfigureBase(string id, string title, string desc, int price, ShopCategory cat, Sprite entryIcon = null, bool isAvailable = true)
        {
            entryId = id;
            displayName = title;
            description = desc;
            pricePmc = Mathf.Max(0, price);
            category = cat;
            icon = entryIcon;
            available = isAvailable;
        }

        protected virtual void OnValidate()
        {
            if (string.IsNullOrWhiteSpace(entryId))
                entryId = name;
            pricePmc = Mathf.Max(0, pricePmc);
        }
    }
}
