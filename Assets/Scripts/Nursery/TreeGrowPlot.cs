using System;
using System.Collections;
using FishNet.Connection;
using FishNet.Object;
using FishNet.Object.Synchronizing;
using FishNet.Transporting;
using UnityEngine;
using UnityEngine.UI;

namespace ChristmasTree.Nursery
{
    public class TreeGrowPlot : NetworkBehaviour, IClickInteractable
    {
        [Serializable]
        public class SizeTreeRig
        {
            public GameObject root;
            public Transform scaleRoot;
            public Collider trunkCollider;
            public HarvestableBranch[] branches;
            public float minScale = 0.20f;
            public float maxScale = 1.0f;
        }

        [Header("Plot Identity & Tuning")]
        [SerializeField] private string plotName = "Tree Plot";
        [SerializeField] private float smallGrowthSeconds = 45f;
        [SerializeField] private float mediumGrowthSeconds = 55f;
        [SerializeField] private float largeGrowthSeconds = 60f;

        [Header("Visual & Interaction Refs")]
        [SerializeField] private Transform saplingAttachPoint;
        [SerializeField] private Renderer soilRenderer;
        [SerializeField] private Renderer highlightRenderer;
        [SerializeField] private Text statusText;
        [SerializeField] private ParticleSystem plantDustFx;
        [SerializeField] private ParticleSystem waterSplashFx;
        [SerializeField] private ParticleSystem growCompleteFx;
        [SerializeField] private ParticleSystem chopChipsFx;

        [Header("Branch Output Prefabs")]
        [SerializeField] private GrabbableItem branchSmallPrefab;
        [SerializeField] private GrabbableItem branchMediumPrefab;
        [SerializeField] private GrabbableItem branchLargePrefab;

        [Header("Size Tree Rigs")]
        [SerializeField] private SizeTreeRig smallRig;
        [SerializeField] private SizeTreeRig mediumRig;
        [SerializeField] private SizeTreeRig largeRig;

        private static readonly SyncTypeSettings ReliableServerOnly = new SyncTypeSettings(
            WritePermission.ServerOnly,
            ReadPermission.Observers,
            0f,
            Channel.Reliable);

        private static readonly SyncTypeSettings ProgressUnreliable = new SyncTypeSettings(
            WritePermission.ServerOnly,
            ReadPermission.Observers,
            0.2f,
            Channel.Unreliable);

        public readonly SyncVar<PlotPhase> CurrentPhase = new SyncVar<PlotPhase>(ReliableServerOnly);
        public readonly SyncVar<TreeSize> CurrentSize = new SyncVar<TreeSize>(ReliableServerOnly);
        public readonly SyncVar<float> GrowthProgress = new SyncVar<float>(ProgressUnreliable);
        public readonly SyncVar<int> HarvestedMask = new SyncVar<int>(ReliableServerOnly);

        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int SmoothnessId = Shader.PropertyToID("_Smoothness");
        private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

        private MaterialPropertyBlock _soilMpb;
        private MaterialPropertyBlock _highlightMpb;
        private float _growthElapsed;
        private float _displayProgress;
        private int _spawnedBranchOrder;
        private bool _isPlantHighlighted;
        private Coroutine _clearingRoutine;

        public PlotPhase Phase => CurrentPhase.Value;
        public TreeSize Size => CurrentSize.Value;
        public string SizeLabel => NurseryDefaults.GetSizeLabel(CurrentSize.Value);
        public Transform SaplingAttachPoint => saplingAttachPoint != null ? saplingAttachPoint : transform;
        public bool CanPlant => CurrentPhase.Value == PlotPhase.Empty;
        public bool CanWater => CurrentPhase.Value == PlotPhase.PlantedDry;
        public bool CanHarvest => CurrentPhase.Value == PlotPhase.Grown;
        public bool CanInteract => true;

        public string PromptText
        {
            get
            {
                return CurrentPhase.Value switch
                {
                    PlotPhase.Empty => $"{plotName}: Empty — Grab a Sapling to Plant",
                    PlotPhase.PlantedDry => $"{plotName}: {SizeLabel} Sapling — Grab Watering Can to Water",
                    PlotPhase.Growing => $"{plotName}: Growing {SizeLabel} Tree ({Mathf.RoundToInt(CurrentProgressClamped * 100f)}% — {GetRemainingSeconds()}s)",
                    PlotPhase.Grown => $"{plotName}: {SizeLabel} Tree Ready — Grab Cutting Tool ({GetRemainingBranchCount()}/{GetTotalBranchCount()} left)",
                    PlotPhase.Clearing => $"{plotName}: Clearing Stump...",
                    _ => plotName
                };
            }
        }

        private float CurrentProgressClamped => Mathf.Clamp01(CurrentPhase.Value == PlotPhase.Grown ? 1f : GrowthProgress.Value);

        public void Configure(
            string nameLabel,
            Transform attachPt,
            Renderer soil,
            Renderer highlight,
            Text statusLabel,
            ParticleSystem plantFx,
            ParticleSystem waterFx,
            ParticleSystem growFx,
            ParticleSystem chopFx,
            GrabbableItem smallBranch,
            GrabbableItem mediumBranch,
            GrabbableItem largeBranch,
            SizeTreeRig small,
            SizeTreeRig medium,
            SizeTreeRig large)
        {
            plotName = nameLabel;
            saplingAttachPoint = attachPt;
            soilRenderer = soil;
            highlightRenderer = highlight;
            statusText = statusLabel;
            plantDustFx = plantFx;
            waterSplashFx = waterFx;
            growCompleteFx = growFx;
            chopChipsFx = chopFx;
            branchSmallPrefab = smallBranch;
            branchMediumPrefab = mediumBranch;
            branchLargePrefab = largeBranch;
            smallRig = small;
            mediumRig = medium;
            largeRig = large;
        }

        private void Awake()
        {
            _soilMpb = new MaterialPropertyBlock();
            _highlightMpb = new MaterialPropertyBlock();

            CurrentPhase.OnChange += HandlePhaseChanged;
            CurrentSize.OnChange += HandleSizeChanged;
            GrowthProgress.OnChange += HandleProgressChanged;
            HarvestedMask.OnChange += HandleMaskChanged;

            if (highlightRenderer != null)
                highlightRenderer.enabled = false;
        }

        private void Start()
        {
            if (!IsSpawned)
            {
                _displayProgress = 0f;
                ApplyVisualState();
            }
        }

        private void OnDestroy()
        {
            CurrentPhase.OnChange -= HandlePhaseChanged;
            CurrentSize.OnChange -= HandleSizeChanged;
            GrowthProgress.OnChange -= HandleProgressChanged;
            HarvestedMask.OnChange -= HandleMaskChanged;
        }

        public override void OnStartServer()
        {
            base.OnStartServer();
            _growthElapsed = 0f;
            _displayProgress = GrowthProgress.Value;
            ApplyVisualState();
        }

        public override void OnStartClient()
        {
            base.OnStartClient();
            _displayProgress = GrowthProgress.Value;
            ApplyVisualState();
        }

        private void HandlePhaseChanged(PlotPhase prev, PlotPhase next, bool asServer)
        {
            if (asServer && IsClientInitialized)
                return;
            if (next == PlotPhase.PlantedDry || next == PlotPhase.Empty)
                _displayProgress = 0f;
            else if (next == PlotPhase.Grown)
                _displayProgress = 1f;
            ApplyVisualState();
        }

        private void HandleSizeChanged(TreeSize prev, TreeSize next, bool asServer)
        {
            if (asServer && IsClientInitialized)
                return;
            ApplyVisualState();
        }

        private void HandleProgressChanged(float prev, float next, bool asServer)
        {
            if (asServer && IsClientInitialized)
                return;
            UpdateStatusText();
        }

        private void HandleMaskChanged(int prev, int next, bool asServer)
        {
            if (asServer && IsClientInitialized)
                return;
            ApplyVisualState();
        }

        private void Update()
        {
            bool isAuthority = !IsSpawned || IsServerInitialized;
            if (isAuthority && CurrentPhase.Value == PlotPhase.Growing)
            {
                float duration = Mathf.Max(1f, GetGrowthDuration(CurrentSize.Value));
                _growthElapsed += Time.deltaTime;
                float norm = Mathf.Clamp01(_growthElapsed / duration);
                GrowthProgress.Value = norm;
                _displayProgress = norm;
                ApplyGrowthScaleOnly();
                UpdateStatusText();

                if (norm >= 1f)
                    CompleteGrowthAuthority();
            }
            else if (!isAuthority && CurrentPhase.Value == PlotPhase.Growing)
            {
                _displayProgress = Mathf.MoveTowards(_displayProgress, GrowthProgress.Value, Time.deltaTime * 2.5f);
                ApplyGrowthScaleOnly();
                UpdateStatusText();
            }

            if (_isPlantHighlighted && highlightRenderer != null && highlightRenderer.enabled)
                UpdatePlantHighlightPulse();
        }

        public void SetPlantHighlight(bool highlighted)
        {
            _isPlantHighlighted = highlighted && CanPlant;
            if (highlightRenderer == null)
                return;
            highlightRenderer.enabled = _isPlantHighlighted;
            if (_isPlantHighlighted)
                UpdatePlantHighlightPulse();
        }

        private void UpdatePlantHighlightPulse()
        {
            if (_highlightMpb == null)
                _highlightMpb = new MaterialPropertyBlock();

            float pulse = 0.5f + 0.5f * Mathf.Sin(Time.time * 5.5f);
            Color baseCol = new Color(0.45f, 0.95f, 0.55f, 1f);
            highlightRenderer.GetPropertyBlock(_highlightMpb);
            _highlightMpb.SetColor(BaseColorId, baseCol);
            _highlightMpb.SetColor(EmissionColorId, baseCol * Mathf.Lerp(1.0f, 2.4f, pulse));
            highlightRenderer.SetPropertyBlock(_highlightMpb);
        }

        public bool CanChopBranch(int branchIndex)
        {
            if (CurrentPhase.Value != PlotPhase.Grown)
                return false;
            SizeTreeRig rig = GetRig(CurrentSize.Value);
            if (rig == null || rig.branches == null || branchIndex < 0 || branchIndex >= rig.branches.Length)
                return false;
            return (HarvestedMask.Value & (1 << branchIndex)) == 0;
        }

        public void RequestPlantSapling(SaplingItem sapling)
        {
            if (sapling == null || !CanPlant)
                return;

            if (!IsSpawned)
            {
                TreeSize size = sapling.Size;
                Destroy(sapling.gameObject);
                AuthorityPlant(size);
                return;
            }

            if (sapling.TryGetComponent<NetworkObject>(out NetworkObject saplingNob) && saplingNob.IsSpawned)
                PlantSaplingServerRpc(saplingNob);
        }

        [ServerRpc(RequireOwnership = false)]
        private void PlantSaplingServerRpc(NetworkObject saplingNob, NetworkConnection sender = null)
        {
            if (saplingNob == null || !saplingNob.TryGetComponent<SaplingItem>(out SaplingItem sap))
                return;

            if (CurrentPhase.Value != PlotPhase.Empty)
            {
                if (sender != null && sender.IsActive && saplingNob.TryGetComponent<Networking.NetworkGrabbable>(out var ng))
                    ng.ServerAssignGrabbedTo(sender);
                return;
            }

            TreeSize size = sap.Size;
            ServerManager.Despawn(saplingNob);
            AuthorityPlant(size);
        }

        private void AuthorityPlant(TreeSize size)
        {
            if (_clearingRoutine != null)
            {
                StopCoroutine(_clearingRoutine);
                _clearingRoutine = null;
            }

            _growthElapsed = 0f;
            _displayProgress = 0f;
            _spawnedBranchOrder = 0;

            CurrentSize.Value = size;
            GrowthProgress.Value = 0f;
            HarvestedMask.Value = 0;
            CurrentPhase.Value = PlotPhase.PlantedDry;

            if (IsSpawned)
            {
                PlayPlantFxObserversRpc();
                ApplyVisualState();
            }
            else
            {
                PlayPlantFxLocal();
                ApplyVisualState();
            }
        }

        public void RequestWater()
        {
            if (!CanWater)
                return;

            if (!IsSpawned)
                AuthorityWater();
            else
                WaterServerRpc();
        }

        [ServerRpc(RequireOwnership = false)]
        private void WaterServerRpc()
        {
            AuthorityWater();
        }

        private void AuthorityWater()
        {
            if (CurrentPhase.Value != PlotPhase.PlantedDry)
                return;

            _growthElapsed = 0f;
            _displayProgress = 0f;
            GrowthProgress.Value = 0f;
            HarvestedMask.Value = 0;
            CurrentPhase.Value = PlotPhase.Growing;

            if (IsSpawned)
            {
                PlayWaterFxObserversRpc();
                ApplyVisualState();
            }
            else
            {
                PlayWaterFxLocal();
                ApplyVisualState();
            }
        }

        private void CompleteGrowthAuthority()
        {
            if (CurrentPhase.Value != PlotPhase.Growing)
                return;

            GrowthProgress.Value = 1f;
            _displayProgress = 1f;
            CurrentPhase.Value = PlotPhase.Grown;

            if (IsSpawned)
            {
                PlayGrownFxObserversRpc();
                ApplyVisualState();
            }
            else
            {
                PlayGrownFxLocal();
                ApplyVisualState();
            }
        }

        public void RequestChopHitFx(int branchIndex)
        {
            if (!CanChopBranch(branchIndex))
                return;

            if (!IsSpawned)
            {
                SizeTreeRig rig = GetRig(CurrentSize.Value);
                HarvestableBranch branch = rig.branches[branchIndex];
                PlayChopChipsAt(branch != null ? branch.CutWorldPosition : transform.position + Vector3.up * 2f);
            }
            else
            {
                ChopHitFxServerRpc(branchIndex);
            }
        }

        [ServerRpc(RequireOwnership = false)]
        private void ChopHitFxServerRpc(int branchIndex)
        {
            if (!CanChopBranch(branchIndex))
                return;
            SizeTreeRig rig = GetRig(CurrentSize.Value);
            HarvestableBranch branch = rig.branches[branchIndex];
            Vector3 chopPos = branch != null ? branch.CutWorldPosition : transform.position + Vector3.up * 2f;
            PlayChopChipsObserversRpc(chopPos);
        }

        [ObserversRpc]
        private void PlayChopChipsObserversRpc(Vector3 chopPos) => PlayChopChipsAt(chopPos);

        public void RequestChopBranch(int branchIndex)
        {
            if (!CanChopBranch(branchIndex))
                return;

            if (!IsSpawned)
                AuthorityChopBranch(branchIndex);
            else
                ChopBranchServerRpc(branchIndex);
        }

        [ServerRpc(RequireOwnership = false)]
        private void ChopBranchServerRpc(int branchIndex)
        {
            AuthorityChopBranch(branchIndex);
        }

        private void AuthorityChopBranch(int branchIndex)
        {
            if (!CanChopBranch(branchIndex))
                return;

            SizeTreeRig rig = GetRig(CurrentSize.Value);
            HarvestableBranch branch = rig.branches[branchIndex];
            Vector3 chopWorldPos = branch != null ? branch.CutWorldPosition : transform.position + Vector3.up * 2f;

            HarvestedMask.Value |= (1 << branchIndex);
            NurseryProgressionManager.Instance?.ServerRecordBranchCut();

            SpawnBranchItem(CurrentSize.Value, branch, _spawnedBranchOrder);
            _spawnedBranchOrder++;

            if (IsSpawned)
            {
                PlayChopFxObserversRpc(chopWorldPos);
                ApplyVisualState();
            }
            else
            {
                PlayChopFxLocal(chopWorldPos);
                ApplyVisualState();
            }

            int totalCount = rig.branches.Length;
            int allMask = (1 << totalCount) - 1;
            if ((HarvestedMask.Value & allMask) == allMask)
            {
                CurrentPhase.Value = PlotPhase.Clearing;
                if (!IsSpawned)
                    ApplyVisualState();
                if (_clearingRoutine != null)
                    StopCoroutine(_clearingRoutine);
                _clearingRoutine = StartCoroutine(ClearingStumpRoutine());
            }
        }

        private IEnumerator ClearingStumpRoutine()
        {
            yield return new WaitForSeconds(0.95f);

            _growthElapsed = 0f;
            _displayProgress = 0f;
            _spawnedBranchOrder = 0;
            HarvestedMask.Value = 0;
            GrowthProgress.Value = 0f;
            CurrentPhase.Value = PlotPhase.Empty;

            if (IsSpawned)
            {
                PlayStumpClearObserversRpc();
                ApplyVisualState();
            }
            else
            {
                PlayStumpClearLocal();
                ApplyVisualState();
            }
            _clearingRoutine = null;
        }

        private void SpawnBranchItem(TreeSize size, HarvestableBranch branch, int orderIndex)
        {
            GrabbableItem prefab = size switch
            {
                TreeSize.Small => branchSmallPrefab,
                TreeSize.Medium => branchMediumPrefab,
                TreeSize.Large => branchLargePrefab,
                _ => branchSmallPrefab
            };

            if (prefab == null)
                return;

            ComputeSafeBranchSpawnPose(size, branch, orderIndex, out Vector3 spawnPos, out Quaternion spawnRot, out Vector3 outwardDir);
            GrabbableItem spawned = Instantiate(prefab, spawnPos, spawnRot);

            if (spawned.TryGetComponent<Rigidbody>(out Rigidbody rb))
            {
                rb.isKinematic = false;
                rb.useGravity = true;
                rb.linearVelocity = outwardDir * 1.35f + Vector3.up * 2.2f;
                rb.angularVelocity = new Vector3(0f, UnityEngine.Random.Range(-1.0f, 1.0f), 0f);
            }

            if (IsSpawned && spawned.TryGetComponent<NetworkObject>(out NetworkObject nob))
                ServerManager.Spawn(nob);
        }

        private void ComputeSafeBranchSpawnPose(TreeSize size, HarvestableBranch branch, int orderIndex, out Vector3 spawnPos, out Quaternion spawnRot, out Vector3 outwardDir)
        {
            float clearanceLen = size switch
            {
                TreeSize.Small => 2.4f,
                TreeSize.Medium => 2.8f,
                TreeSize.Large => 3.2f,
                _ => 2.8f
            };

            Vector3 origin = transform.position + Vector3.up * 1.8f;
            Vector3 preferred = branch != null ? (branch.CutWorldPosition - transform.position) : (new Vector3(62f, 0f, 8f) - transform.position);
            preferred.y = 0f;
            if (preferred.sqrMagnitude < 0.01f)
                preferred = (new Vector3(62f, 0f, 8f) - transform.position);
            preferred.y = 0f;
            if (preferred.sqrMagnitude < 0.01f)
                preferred = Vector3.left;
            preferred.Normalize();

            float[] angleOffsets = { 0f, 45f, -45f, 90f, -90f, 135f, -135f, 180f };
            Vector3 bestDir = preferred;
            float bestClearDist = -1f;
            int mask = ~(1 << 2);

            for (int i = 0; i < angleOffsets.Length; i++)
            {
                Vector3 candidate = Quaternion.Euler(0f, angleOffsets[i], 0f) * preferred;
                float clearDist = clearanceLen;
                if (Physics.Raycast(origin, candidate, out RaycastHit hit, clearanceLen, mask, QueryTriggerInteraction.Ignore))
                    clearDist = hit.distance;

                if (clearDist >= clearanceLen - 0.1f)
                {
                    bestDir = candidate;
                    bestClearDist = clearDist;
                    break;
                }

                if (clearDist > bestClearDist)
                {
                    bestClearDist = clearDist;
                    bestDir = candidate;
                }
            }

            float yawJitter = ((orderIndex % 3) - 1) * 10f;
            outwardDir = (Quaternion.Euler(0f, yawJitter, 0f) * bestDir).normalized;
            float yOffset = 1.15f + (orderIndex % 3) * 0.45f;
            spawnPos = transform.position + outwardDir * 1.65f + Vector3.up * yOffset;
            spawnRot = Quaternion.LookRotation(outwardDir, Vector3.up);
        }

        [ObserversRpc]
        private void PlayPlantFxObserversRpc() => PlayPlantFxLocal();

        [ObserversRpc]
        private void PlayWaterFxObserversRpc() => PlayWaterFxLocal();

        [ObserversRpc]
        private void PlayGrownFxObserversRpc() => PlayGrownFxLocal();

        [ObserversRpc]
        private void PlayChopFxObserversRpc(Vector3 chopPos) => PlayChopFxLocal(chopPos);

        [ObserversRpc]
        private void PlayStumpClearObserversRpc() => PlayStumpClearLocal();

        private void PlayPlantFxLocal()
        {
            if (plantDustFx != null)
                plantDustFx.Play();
            NurseryAudio.EnsureInstance().PlayPlantSapling();
        }

        private void PlayWaterFxLocal()
        {
            if (waterSplashFx != null)
                waterSplashFx.Play();
            NurseryAudio.EnsureInstance().PlayWaterPour();
        }

        private void PlayGrownFxLocal()
        {
            if (growCompleteFx != null)
                growCompleteFx.Play();
            NurseryAudio.EnsureInstance().PlayTreeGrown();
        }

        private void PlayChopChipsAt(Vector3 chopPos)
        {
            if (chopChipsFx != null)
            {
                chopChipsFx.transform.position = chopPos;
                chopChipsFx.Play();
            }
        }

        private void PlayChopFxLocal(Vector3 chopPos)
        {
            PlayChopChipsAt(chopPos);
            NurseryAudio.EnsureInstance().PlayAxeChop();
        }

        private void PlayStumpClearLocal()
        {
            if (plantDustFx != null)
                plantDustFx.Play();
            NurseryAudio.EnsureInstance().PlayStumpClear();
        }

        private void ApplyVisualState()
        {
            SetRigActive(smallRig, false);
            SetRigActive(mediumRig, false);
            SetRigActive(largeRig, false);

            PlotPhase phase = CurrentPhase.Value;
            if (phase != PlotPhase.Empty)
            {
                SizeTreeRig rig = GetRig(CurrentSize.Value);
                if (rig != null && rig.root != null)
                    rig.root.SetActive(true);
            }

            ApplySoilAppearance(phase);
            ApplyGrowthScaleOnly();
            ApplyBranchStates();
            UpdateStatusText();

            if (!CanPlant && _isPlantHighlighted)
                SetPlantHighlight(false);
        }

        private void ApplySoilAppearance(PlotPhase phase)
        {
            if (soilRenderer == null)
                return;
            if (_soilMpb == null)
                _soilMpb = new MaterialPropertyBlock();

            bool wet = phase == PlotPhase.Growing;
            Color soilCol = wet ? new Color(0.16f, 0.10f, 0.06f, 1f) : new Color(0.36f, 0.24f, 0.14f, 1f);
            float smooth = wet ? 0.55f : 0.08f;

            soilRenderer.GetPropertyBlock(_soilMpb);
            _soilMpb.SetColor(BaseColorId, soilCol);
            _soilMpb.SetFloat(SmoothnessId, smooth);
            soilRenderer.SetPropertyBlock(_soilMpb);
        }

        private void ApplyGrowthScaleOnly()
        {
            PlotPhase phase = CurrentPhase.Value;
            if (phase == PlotPhase.Empty)
                return;

            SizeTreeRig rig = GetRig(CurrentSize.Value);
            if (rig == null || rig.scaleRoot == null)
                return;

            float progress = phase switch
            {
                PlotPhase.PlantedDry => 0f,
                PlotPhase.Growing => Mathf.Clamp01(_displayProgress),
                PlotPhase.Grown => 1f,
                PlotPhase.Clearing => 0.35f,
                _ => 0f
            };

            float s = Mathf.Lerp(rig.minScale, rig.maxScale, progress);
            rig.scaleRoot.localScale = Vector3.one * s;

            if (rig.trunkCollider != null)
                rig.trunkCollider.enabled = phase == PlotPhase.Grown || (phase == PlotPhase.Growing && progress >= 0.35f);

            if (rig.branches != null && phase == PlotPhase.Growing)
            {
                bool showBranches = progress >= 0.35f;
                float branchScale = showBranches ? Mathf.InverseLerp(0.35f, 0.92f, progress) : 0f;
                for (int i = 0; i < rig.branches.Length; i++)
                {
                    HarvestableBranch b = rig.branches[i];
                    if (b == null)
                        continue;
                    b.gameObject.SetActive(showBranches);
                    if (showBranches)
                        b.transform.localScale = Vector3.one * Mathf.Clamp01(branchScale);
                    b.SetColliderEnabled(false);
                }
            }
        }

        private void ApplyBranchStates()
        {
            PlotPhase phase = CurrentPhase.Value;
            SizeTreeRig rig = GetRig(CurrentSize.Value);
            if (rig == null || rig.branches == null)
                return;

            int mask = HarvestedMask.Value;
            for (int i = 0; i < rig.branches.Length; i++)
            {
                HarvestableBranch b = rig.branches[i];
                if (b == null)
                    continue;

                if (phase == PlotPhase.Grown)
                {
                    bool harvested = (mask & (1 << i)) != 0;
                    b.gameObject.SetActive(!harvested);
                    b.transform.localScale = Vector3.one;
                    b.SetColliderEnabled(!harvested);
                    if (harvested)
                        b.SetHighlighted(false);
                }
                else if (phase != PlotPhase.Growing)
                {
                    b.gameObject.SetActive(false);
                    b.SetColliderEnabled(false);
                    b.SetHighlighted(false);
                }
            }
        }

        private void UpdateStatusText()
        {
            if (statusText == null)
                return;

            switch (CurrentPhase.Value)
            {
                case PlotPhase.Empty:
                    statusText.text = $"{plotName.ToUpperInvariant()}\nEMPTY — PLANT SAPLING";
                    statusText.color = new Color(0.88f, 0.92f, 0.98f);
                    break;
                case PlotPhase.PlantedDry:
                    statusText.text = $"{SizeLabel.ToUpper()} SAPLING\nNEEDS WATER";
                    statusText.color = new Color(0.55f, 0.88f, 1f);
                    break;
                case PlotPhase.Growing:
                    statusText.text = $"GROWING {SizeLabel.ToUpper()}\n{Mathf.RoundToInt(CurrentProgressClamped * 100f)}% ({GetRemainingSeconds()}s)";
                    statusText.color = new Color(0.50f, 1f, 0.58f);
                    break;
                case PlotPhase.Grown:
                    statusText.text = $"{SizeLabel.ToUpper()} TREE READY\nCUT BRANCHES ({GetRemainingBranchCount()}/{GetTotalBranchCount()})";
                    statusText.color = new Color(1f, 0.88f, 0.35f);
                    break;
                case PlotPhase.Clearing:
                    statusText.text = "HARVESTED!\nCLEARING STUMP...";
                    statusText.color = new Color(1f, 0.72f, 0.38f);
                    break;
            }
        }

        private SizeTreeRig GetRig(TreeSize size)
        {
            return size switch
            {
                TreeSize.Small => smallRig,
                TreeSize.Medium => mediumRig,
                TreeSize.Large => largeRig,
                _ => smallRig
            };
        }

        private static void SetRigActive(SizeTreeRig rig, bool active)
        {
            if (rig != null && rig.root != null)
                rig.root.SetActive(active);
        }

        private float GetGrowthDuration(TreeSize size)
        {
            return size switch
            {
                TreeSize.Small => smallGrowthSeconds,
                TreeSize.Medium => mediumGrowthSeconds,
                TreeSize.Large => largeGrowthSeconds,
                _ => smallGrowthSeconds
            };
        }

        private int GetRemainingSeconds()
        {
            float dur = GetGrowthDuration(CurrentSize.Value);
            float rem = Mathf.Max(0f, dur * (1f - CurrentProgressClamped));
            return Mathf.CeilToInt(rem);
        }

        private int GetTotalBranchCount()
        {
            SizeTreeRig rig = GetRig(CurrentSize.Value);
            return rig != null && rig.branches != null ? rig.branches.Length : 0;
        }

        private int GetRemainingBranchCount()
        {
            int total = GetTotalBranchCount();
            int mask = HarvestedMask.Value;
            int count = 0;
            for (int i = 0; i < total; i++)
            {
                if ((mask & (1 << i)) == 0)
                    count++;
            }
            return count;
        }

        public void OnInteract()
        {
            var hud = FindAnyObjectByType<PrototypeHUD>();
            if (hud == null)
                return;

            switch (CurrentPhase.Value)
            {
                case PlotPhase.Empty:
                    hud.ShowToast("Grab a Small, Medium, or Large Sapling from the crates to plant!", 2.4f);
                    break;
                case PlotPhase.PlantedDry:
                    hud.ShowToast("Grab the Watering Can from the Workbench to water this sapling!", 2.4f);
                    break;
                case PlotPhase.Growing:
                    hud.ShowToast($"Growing {SizeLabel} Tree — {GetRemainingSeconds()}s remaining", 2.0f);
                    break;
                case PlotPhase.Grown:
                    hud.ShowToast("Grab a Cutting Tool from the Workbench and click a branch to start cutting!", 2.4f);
                    break;
            }
        }
    }
}
