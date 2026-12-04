using UnityEngine;

namespace ChristmasTree
{
    public enum SocketType
    {
        None = 0,
        BranchLarge = 1,
        BranchMedium = 2,
        BranchSmall = 3,
        Bauble = 4,
        FairyLights = 5,
        StarTopper = 6
    }

    public enum ItemCategory
    {
        Branch = 0,
        Bauble = 1,
        FairyLights = 2,
        Present = 3,
        Star = 4,
        Equipment = 5,
        Sapling = 6,
        Tool = 7
    }

    public enum SocketHighlight
    {
        Hidden = 0,
        Subtle = 1,
        Targeted = 2
    }

    public interface IInteractable
    {
        string PromptText { get; }
        bool CanInteract { get; }
    }

    public interface IHoldInteractable : IInteractable
    {
        float HoldDuration { get; }
        void OnHoldProgress(float progress);
        void OnHoldCancelled();
        void OnHoldCompleted();
    }

    public interface IClickInteractable : IInteractable
    {
        void OnInteract();
    }
}
