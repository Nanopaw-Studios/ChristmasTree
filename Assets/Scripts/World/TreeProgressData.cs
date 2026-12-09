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
        public readonly int PlacedPresents;
        public readonly int TargetPresents;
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
            float accuracy01 = 1f,
            int placedPresents = 0,
            int targetPresents = 0)
        {
            IsTrunkUpright = isTrunkUpright;
            TotalBranchSockets = Mathf.Max(0, totalBranchSockets);
            AttachedBranches = Mathf.Max(0, attachedBranches);
            AttachedBaubles = Mathf.Max(0, attachedBaubles);
            AttachedFairyLights = Mathf.Max(0, attachedFairyLights);
            IsStarPlaced = isStarPlaced;
            PlacedPresents = Mathf.Max(0, placedPresents);
            TargetPresents = Mathf.Max(0, targetPresents);
            Completion01 = ComputeCompletion01(isTrunkUpright, AttachedBranches, TotalBranchSockets, isStarPlaced, PlacedPresents, TargetPresents);
            Accuracy01 = Mathf.Clamp01(accuracy01);
        }

        public static float ComputeCompletion01(
            bool isTrunkUpright,
            int attachedBranches,
            int totalBranchSockets,
            bool isStarPlaced,
            int placedPresents = 0,
            int targetPresents = 0)
        {
            const float trunkWeight = 0.10f;
            const float branchesWeight = 0.65f;
            const float presentsWeight = 0.10f;
            const float starWeight = 0.15f;

            float total = 0f;
            if (isTrunkUpright)
                total += trunkWeight;

            if (totalBranchSockets > 0)
                total += branchesWeight * Mathf.Clamp01((float)Mathf.Max(0, attachedBranches) / totalBranchSockets);

            if (targetPresents > 0)
                total += presentsWeight * Mathf.Clamp01((float)Mathf.Max(0, placedPresents) / targetPresents);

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
                && PlacedPresents == other.PlacedPresents
                && TargetPresents == other.TargetPresents
                && Mathf.Approximately(Completion01, other.Completion01)
                && Mathf.Approximately(Accuracy01, other.Accuracy01);
        }

        public override bool Equals(object obj) => obj is TreeProgressData other && Equals(other);

        public override int GetHashCode()
        {
            var hash = new HashCode();
            hash.Add(IsTrunkUpright);
            hash.Add(AttachedBranches);
            hash.Add(TotalBranchSockets);
            hash.Add(AttachedBaubles);
            hash.Add(AttachedFairyLights);
            hash.Add(IsStarPlaced);
            hash.Add(PlacedPresents);
            hash.Add(TargetPresents);
            hash.Add(Accuracy01);
            return hash.ToHashCode();
        }
    }
}
