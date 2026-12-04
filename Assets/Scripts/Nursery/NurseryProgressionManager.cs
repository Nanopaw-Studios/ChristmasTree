using System;
using FishNet.Object;
using FishNet.Object.Synchronizing;
using FishNet.Transporting;
using UnityEngine;
using UnityEngine.UI;

namespace ChristmasTree.Nursery
{
    public class NurseryProgressionManager : NetworkBehaviour
    {
        [Serializable]
        public class WorkbenchToolEntry
        {
            public NurseryTool tool;
            public LockedToolStand stand;
            public int requiredCuts;
        }

        public static NurseryProgressionManager Instance { get; private set; }

        [SerializeField] private WorkbenchToolEntry[] toolEntries = Array.Empty<WorkbenchToolEntry>();
        [SerializeField] private Text progressionBoardText;

        private static readonly SyncTypeSettings ReliableServerOnly = new SyncTypeSettings(
            WritePermission.ServerOnly,
            ReadPermission.Observers,
            0f,
            Channel.Reliable);

        public readonly SyncVar<int> TotalBranchesCut = new SyncVar<int>(ReliableServerOnly);

        public int BranchesCut => TotalBranchesCut.Value;

        public void Configure(WorkbenchToolEntry[] entries, Text boardText)
        {
            toolEntries = entries ?? Array.Empty<WorkbenchToolEntry>();
            progressionBoardText = boardText;
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            TotalBranchesCut.OnChange += HandleCutsChanged;
        }

        private void Start()
        {
            if (!IsSpawned)
                ApplyProgressionState(TotalBranchesCut.Value, false);
        }

        public override void OnStartServer()
        {
            base.OnStartServer();
            ApplyProgressionState(TotalBranchesCut.Value, false);
        }

        public override void OnStartClient()
        {
            base.OnStartClient();
            if (!IsServerInitialized)
                ApplyProgressionState(TotalBranchesCut.Value, false);
        }

        private void OnDestroy()
        {
            if (Instance == this)
                Instance = null;
            TotalBranchesCut.OnChange -= HandleCutsChanged;
        }

        public bool IsToolUnlocked(NurseryToolType type)
        {
            return TotalBranchesCut.Value >= NurseryDefaults.GetUnlockCutsRequired(type);
        }

        public void ServerRecordBranchCut()
        {
            if (IsSpawned && !IsServerInitialized)
                return;

            int next = TotalBranchesCut.Value + 1;
            TotalBranchesCut.Value = next;
            if (!IsSpawned)
                ApplyProgressionState(next, true);
        }

        private void HandleCutsChanged(int prev, int next, bool asServer)
        {
            if (asServer && IsSpawned && IsClientInitialized)
                return;
            ApplyProgressionState(next, prev < next && next > 0, prev);
        }

        private void ApplyProgressionState(int cuts, bool announceNewUnlocks, int prevCuts = 0)
        {
            NurseryToolType newlyUnlocked = NurseryToolType.None;

            if (toolEntries != null)
            {
                for (int i = 0; i < toolEntries.Length; i++)
                {
                    WorkbenchToolEntry entry = toolEntries[i];
                    if (entry == null)
                        continue;

                    bool unlocked = cuts >= entry.requiredCuts;
                    if (entry.tool != null)
                        entry.tool.SetLockedOnWorkbench(!unlocked);
                    if (entry.stand != null)
                        entry.stand.ApplyProgress(cuts);

                    if (announceNewUnlocks && prevCuts < entry.requiredCuts && unlocked && entry.tool != null)
                        newlyUnlocked = entry.tool.ToolType;
                }
            }

            UpdateBoardText(cuts);

            if (newlyUnlocked != NurseryToolType.None)
            {
                NurseryAudio.EnsureInstance().PlayToolUnlocked();
                var hud = FindAnyObjectByType<PrototypeHUD>();
                if (hud != null)
                    hud.ShowToast($"Unlocked {NurseryDefaults.GetToolDisplayName(newlyUnlocked)} on the Nursery Workbench!", 3.2f);
            }
        }

        private void UpdateBoardText(int cuts)
        {
            if (progressionBoardText == null)
                return;

            string nextTarget;
            if (cuts < 2)
                nextTarget = $"Next: Pruning Shears ({cuts}/2)";
            else if (cuts < 5)
                nextTarget = $"Next: Hand Saw ({cuts}/5)";
            else if (cuts < 9)
                nextTarget = $"Next: Woodcutter Axe ({cuts}/9)";
            else
                nextTarget = "All Cutting Tools Unlocked!";

            progressionBoardText.text =
                "NURSERY WORKBENCH & CUTTING TOOLS\n" +
                $"Branches Cut: {cuts}  |  {nextTarget}\n" +
                "Starter: Butter Knife (Scramble) -> Shears (Pinch) -> Saw (Sweep) -> Axe (Strike)";
        }
    }
}
