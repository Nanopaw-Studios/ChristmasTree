using System;
using System.Collections.Generic;
using UnityEngine;

namespace ChristmasTree
{
    public class TreeStateTracker : MonoBehaviour
    {
        [SerializeField] private float presentCheckRadius = 15.0f;
        [SerializeField] private int targetBranchCount = 26;
        [SerializeField] private int targetPresentCount = 6;

        private readonly Dictionary<string, AttachSocket> _sockets = new Dictionary<string, AttachSocket>();
        private readonly List<AttachSocket> _socketList = new List<AttachSocket>();
        private readonly HashSet<GrabbableItem> _freeAttachedItems = new HashSet<GrabbableItem>();

        public IReadOnlyCollection<GrabbableItem> AttachedItems => _freeAttachedItems;

        public bool IsTrunkUpright { get; private set; }
        public bool IsStarPlaced { get; private set; }
        public bool IsFinaleActive { get; private set; }
        public bool HasFinaleCompleted { get; private set; }

        public int TotalBranchSockets { get; private set; }
        public int TargetPresentCount => Mathf.Max(1, targetPresentCount);
        public int FilledBranchSockets { get; private set; }
        public int FilledBaubles { get; private set; }
        public int FilledFairyLights { get; private set; }
        public int AccuratePlacements { get; private set; }
        public int TotalTrackedPlacements { get; private set; }
        public float TreeAccuracy01 { get; private set; } = 1f;
        public int TreeAccuracyPercent => Mathf.Clamp(Mathf.RoundToInt(TreeAccuracy01 * 100f), 0, 100);

        public event Action OnStateChanged;
        public event Action<float> OnTreeBumped;

        public void RegisterSocket(AttachSocket socket)
        {
            if (socket == null || string.IsNullOrEmpty(socket.SocketId))
                return;

            if (_sockets.ContainsKey(socket.SocketId))
                return;

            _sockets.Add(socket.SocketId, socket);
            _socketList.Add(socket);
            RecalculateCounts();
        }

        public void UnregisterSocket(AttachSocket socket)
        {
            if (socket == null || string.IsNullOrEmpty(socket.SocketId))
                return;

            if (_sockets.Remove(socket.SocketId))
            {
                _socketList.Remove(socket);
                RecalculateCounts();
            }
        }

        public IReadOnlyList<AttachSocket> GetAllSockets() => _socketList;

        public void NotifyTrunkRaised()
        {
            IsTrunkUpright = true;
            for (int i = 0; i < _socketList.Count; i++)
            {
                if (_socketList[i].IsTrunkSocket)
                    _socketList[i].SetAvailable(true);
            }
            RecalculateCounts();
            OnStateChanged?.Invoke();
        }

        public void NotifySocketChanged()
        {
            RecalculateCounts();
            OnStateChanged?.Invoke();
        }

        public void RegisterFreeAttachment(GrabbableItem item)
        {
            if (item != null && _freeAttachedItems.Add(item))
            {
                RecalculateCounts();
                OnStateChanged?.Invoke();
                NotifyTreeBumped(0.45f);
            }
        }

        public void UnregisterFreeAttachment(GrabbableItem item)
        {
            if (item != null && _freeAttachedItems.Remove(item))
            {
                RecalculateCounts();
                OnStateChanged?.Invoke();
                NotifyTreeBumped(0.35f);
            }
        }

        public void NotifyTreeBumped(float intensity)
        {
            OnTreeBumped?.Invoke(Mathf.Clamp01(intensity));
        }

        public void SetFinaleState(bool active, bool completed)
        {
            IsFinaleActive = active;
            HasFinaleCompleted = completed;
            OnStateChanged?.Invoke();
        }

        public int CountPresentsNearTree()
        {
            int count = 0;
            var settlers = FindObjectsByType<PresentSettler>();
            Vector3 center = transform.position;
            float rSq = presentCheckRadius * presentCheckRadius;
            for (int i = 0; i < settlers.Length; i++)
            {
                var item = settlers[i].GetComponent<GrabbableItem>();
                if (item != null && item.State == GrabbableItem.ItemState.Loose)
                {
                    Vector3 delta = settlers[i].transform.position - center;
                    delta.y = 0f;
                    if (delta.sqrMagnitude <= rSq)
                        count++;
                }
            }
            return count;
        }

        public List<GlowableVisual> GetTreeGlowablesSortedByHeight()
        {
            var result = new List<GlowableVisual>();
            var all = FindObjectsByType<GlowableVisual>();
            for (int i = 0; i < all.Length; i++)
            {
                var g = all[i];
                if (!g.IsTreeElement || g.IsStar)
                    continue;

                var item = g.GetComponentInParent<GrabbableItem>();
                if (item != null && item.State != GrabbableItem.ItemState.Attached)
                    continue;

                result.Add(g);
            }
            result.Sort((a, b) => a.transform.position.y.CompareTo(b.transform.position.y));
            return result;
        }

        public GlowableVisual GetStarGlowable()
        {
            var all = FindObjectsByType<GlowableVisual>();
            for (int i = 0; i < all.Length; i++)
            {
                if (!all[i].IsStar)
                    continue;

                var item = all[i].GetComponentInParent<GrabbableItem>();
                if (item != null && item.State == GrabbableItem.ItemState.Attached)
                    return all[i];
            }
            return null;
        }

        private void RecalculateCounts()
        {
            int filledBranches = 0;
            int baubles = 0;
            int lights = 0;
            bool starPlaced = false;
            int totalTracked = 0;
            int accurate = 0;
            TreePlacementZoneController zoneCtrl = TreePlacementZoneController.Instance;

            foreach (var item in _freeAttachedItems)
            {
                if (item == null)
                    continue;
                totalTracked++;
                if (zoneCtrl == null || zoneCtrl.IsItemInHighlightedZone(item))
                    accurate++;

                switch (item.Category)
                {
                    case ItemCategory.Branch:
                        filledBranches++;
                        break;
                    case ItemCategory.Bauble:
                        baubles++;
                        break;
                    case ItemCategory.FairyLights:
                        lights++;
                        break;
                    case ItemCategory.Star:
                        starPlaced = true;
                        break;
                }
            }

            TotalBranchSockets = Mathf.Max(1, targetBranchCount);
            FilledBranchSockets = filledBranches;
            FilledBaubles = baubles;
            FilledFairyLights = lights;
            IsStarPlaced = starPlaced;
            TotalTrackedPlacements = totalTracked;
            AccuratePlacements = accurate;
            TreeAccuracy01 = totalTracked > 0 ? (float)accurate / totalTracked : 1f;
        }
    }
}
