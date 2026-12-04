using UnityEngine;

namespace ChristmasTree.Nursery
{
    public class SaplingItem : MonoBehaviour
    {
        [SerializeField] private TreeSize size = TreeSize.Small;

        public TreeSize Size => size;
        public string SizeLabel => NurseryDefaults.GetSizeLabel(size);

        public void Configure(TreeSize treeSize)
        {
            size = treeSize;
        }
    }
}
