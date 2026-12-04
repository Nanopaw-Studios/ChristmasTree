using FishNet.Object;
using UnityEngine;

namespace ChristmasTree.Nursery
{
    public class ToolWorkbenchReset : NetworkBehaviour, IClickInteractable
    {
        [SerializeField] private NurseryTool[] trackedTools;

        public string PromptText => "Click [LMB / E] Return Tools to Workbench";
        public bool CanInteract => true;

        public void Configure(NurseryTool[] tools)
        {
            trackedTools = tools;
        }

        public void OnInteract()
        {
            if (!IsSpawned)
                AuthorityResetTools();
            else
                ResetToolsServerRpc();

            var hud = FindAnyObjectByType<PrototypeHUD>();
            if (hud != null)
                hud.ShowToast("Returned idle tools to the Nursery Workbench!", 2.0f);
            if (ChristmasAudio.Instance != null)
                ChristmasAudio.Instance.PlayPickup();
        }

        [ServerRpc(RequireOwnership = false)]
        private void ResetToolsServerRpc()
        {
            AuthorityResetTools();
        }

        private void AuthorityResetTools()
        {
            if (trackedTools == null)
                return;

            for (int i = 0; i < trackedTools.Length; i++)
            {
                if (trackedTools[i] != null)
                    trackedTools[i].ResetToHomeIfLoose();
            }
        }
    }
}
