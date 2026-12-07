using System;
using UnityEngine;

namespace ChristmasTree
{
    [Serializable]
    public readonly struct TreeProgressData : IEquatable<TreeProgressData>
    {
        public readonly bool IsTrunkUpright;
        public readonly int AttachedBranches;
        public readonly int TotalBranchSockets;
        public readonly int AttachedBaubles;
        public readonly int AttachedFairyLights;
        public readonly bool IsStarPlaced;
        public readonly float Completion01;
        public readonly float Accuracy01;

        public int AttachedDecorations => AttachedBaubles + AttachedFairyLights;
        public int CompletionPercent => Mathf.Clamp(Mathf.RoundToInt(Completion01 * 100f), 0, 100);
        public int AccuracyPercent => Mathf.Clamp(Mathf.RoundToInt(Accuracy01 * 100f), 0, 100);

        public TreeProgressData(
            bool isTrunkUpright,
            int attachedBranches,
            int totalBranchSockets,
            int attachedBaubles,
            int attachedFairyLights,
            bool isStarPlaced,
            float accuracy01 = 1f)
        {
            IsTrunkUpright = isTrunkUpright;
            TotalBranchSockets = Mathf.Max(0, totalBranchSockets);
            AttachedBranches = Mathf.Max(0, attachedBranches);
            AttachedBaubles = Mathf.Max(0, attachedBaubles);
            AttachedFairyLights = Mathf.Max(0, attachedFairyLights);
            IsStarPlaced = isStarPlaced;
            Completion01 = ComputeCompletion01(isTrunkUpright, AttachedBranches, TotalBranchSockets, isStarPlaced);
            Accuracy01 = Mathf.Clamp01(accuracy01);
        }

        public static float ComputeCompletion01(
            bool isTrunkUpright,
            int attachedBranches,
            int totalBranchSockets,
            bool isStarPlaced)
        {
            const float trunkWeight = 0.10f;
            const float branchesWeight = 0.75f;
            const float starWeight = 0.15f;

            float total = 0f;
            if (isTrunkUpright)
                total += trunkWeight;

            if (totalBranchSockets > 0)
                total += branchesWeight * Mathf.Clamp01((float)Mathf.Max(0, attachedBranches) / totalBranchSockets);

            if (isStarPlaced)
                total += starWeight;

            return Mathf.Clamp01(total);
        }

        public bool Equals(TreeProgressData other)
        {
            return IsTrunkUpright == other.IsTrunkUpright
                && AttachedBranches == other.AttachedBranches
                && TotalBranchSockets == other.TotalBranchSockets
                && AttachedBaubles == other.AttachedBaubles
                && AttachedFairyLights == other.AttachedFairyLights
                && IsStarPlaced == other.IsStarPlaced
                && Mathf.Approximately(Completion01, other.Completion01)
                && Mathf.Approximately(Accuracy01, other.Accuracy01);
        }

        public override bool Equals(object obj) => obj is TreeProgressData other && Equals(other);

        public override int GetHashCode()
        {
            return HashCode.Combine(
                IsTrunkUpright,
                AttachedBranches,
                TotalBranchSockets,
                AttachedBaubles,
                AttachedFairyLights,
                IsStarPlaced,
                Accuracy01);
        }
    }
}
