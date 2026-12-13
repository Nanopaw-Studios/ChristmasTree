using System;
using UnityEngine;

namespace ChristmasTree
{
    public class TreeProgressTracker : MonoBehaviour
    {
        [SerializeField] private TreeStateTracker treeState;
        [SerializeField] private float fallbackSyncInterval = 1.0f;

        private float _fallbackTimer;
        private bool _hasPublishedInitial;
        private bool _subscribed;

        public TreeProgressData CurrentProgress { get; private set; }
        public TreeStateTracker TreeState => treeState;

        public event Action<TreeProgressData> OnProgressChanged;

        private void Awake()
        {
            TryBindTreeState();
        }

        private void OnEnable()
        {
            TrySubscribe();
        }

        private void OnDisable()
        {
            if (treeState != null && _subscribed)
            {
                treeState.OnStateChanged -= HandleTreeStateChanged;
                _subscribed = false;
            }
        }

        private void Start()
        {
            TryBindTreeState();
            TrySubscribe();
            RefreshSnapshot(forceNotify: true);
        }

        private void Update()
        {
            if (treeState == null)
            {
                TryBindTreeState();
                TrySubscribe();
                if (treeState != null)
                {
                    RefreshSnapshot(forceNotify: true);
                    _fallbackTimer = 0f;
                    return;
                }
            }

            if (fallbackSyncInterval <= 0f)
                return;

            _fallbackTimer += Time.deltaTime;
            if (_fallbackTimer < fallbackSyncInterval)
                return;

            _fallbackTimer = 0f;
            RefreshSnapshot(forceNotify: false);
        }

        private void TryBindTreeState()
        {
            if (treeState != null)
                return;
            treeState = GetComponent<TreeStateTracker>();
            if (treeState == null)
                treeState = FindAnyObjectByType<TreeStateTracker>();
        }

        private void TrySubscribe()
        {
            if (treeState != null && !_subscribed && isActiveAndEnabled)
            {
                treeState.OnStateChanged += HandleTreeStateChanged;
                _subscribed = true;
            }
        }

        public void ForceRefresh()
        {
            RefreshSnapshot(forceNotify: true);
        }

        private void HandleTreeStateChanged()
        {
            RefreshSnapshot(forceNotify: false);
        }

        private void RefreshSnapshot(bool forceNotify)
        {
            TreeProgressData next = BuildSnapshot();
            if (!forceNotify && _hasPublishedInitial && next.Equals(CurrentProgress))
                return;

            CurrentProgress = next;
            _hasPublishedInitial = true;
            OnProgressChanged?.Invoke(CurrentProgress);
        }

        private TreeProgressData BuildSnapshot()
        {
            if (treeState == null)
                return default;

            return new TreeProgressData(
                treeState.IsTrunkUpright,
                Mathf.Max(0, treeState.FilledBranchSockets),
                Mathf.Max(0, treeState.TotalBranchSockets),
                Mathf.Max(0, treeState.FilledBaubles),
                Mathf.Max(0, treeState.FilledFairyLights),
                treeState.IsStarPlaced,
                treeState.TreeAccuracy01,
                Mathf.Max(0, treeState.CountPresentsNearTree()),
                treeState.TargetPresentCount);
        }
    }
}
