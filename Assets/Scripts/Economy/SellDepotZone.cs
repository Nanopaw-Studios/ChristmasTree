using System;
using System.Collections.Generic;
using UnityEngine;

namespace ChristmasTree.Economy
{
    [RequireComponent(typeof(BoxCollider))]
    public class SellDepotZone : MonoBehaviour
    {
        [SerializeField] private BoxCollider zoneCollider;
        [SerializeField] private float rescanInterval = 0.25f;

        private readonly List<GrabbableItem> _items = new List<GrabbableItem>();
        private readonly HashSet<GrabbableItem> _seen = new HashSet<GrabbableItem>();
        private float _nextScanTime;

        public IReadOnlyList<GrabbableItem> ItemsInZone => _items;

        public event Action OnDepotChanged;

        private void Awake()
        {
            if (zoneCollider == null)
                zoneCollider = GetComponent<BoxCollider>();
            if (zoneCollider != null)
                zoneCollider.isTrigger = true;
        }

        private void OnEnable()
        {
            RescanZone(notifyIfChanged: true);
        }

        private void Update()
        {
            if (Time.unscaledTime >= _nextScanTime)
            {
                _nextScanTime = Time.unscaledTime + rescanInterval;
                RescanZone(notifyIfChanged: true);
            }
        }

        private void OnTriggerEnter(Collider other)
        {
            if (other == null)
                return;

            var item = other.GetComponentInParent<GrabbableItem>();
            if (item != null && EconomyConfig.CanSell(item) && _seen.Add(item))
            {
                _items.Add(item);
                OnDepotChanged?.Invoke();
            }
        }

        private void OnTriggerExit(Collider other)
        {
            if (other == null)
                return;

            var item = other.GetComponentInParent<GrabbableItem>();
            if (item != null && _seen.Remove(item))
            {
                _items.Remove(item);
                OnDepotChanged?.Invoke();
            }
        }

        public bool ContainsItem(GrabbableItem item)
        {
            if (item == null)
                return false;

            RescanZone(notifyIfChanged: false);
            return _seen.Contains(item);
        }

        public void RescanZone(bool notifyIfChanged)
        {
            if (zoneCollider == null)
                return;

            var nextSeen = new HashSet<GrabbableItem>();
            Vector3 worldCenter = zoneCollider.transform.TransformPoint(zoneCollider.center);
            Vector3 lossy = zoneCollider.transform.lossyScale;
            Vector3 halfExtents = new Vector3(
                Mathf.Abs(zoneCollider.size.x * lossy.x) * 0.5f,
                Mathf.Abs(zoneCollider.size.y * lossy.y) * 0.5f,
                Mathf.Abs(zoneCollider.size.z * lossy.z) * 0.5f);

            Collider[] hits = Physics.OverlapBox(worldCenter, halfExtents, zoneCollider.transform.rotation, ~0, QueryTriggerInteraction.Collide);
            for (int i = 0; i < hits.Length; i++)
            {
                if (hits[i] == null || hits[i] == zoneCollider)
                    continue;

                var item = hits[i].GetComponentInParent<GrabbableItem>();
                if (item != null && EconomyConfig.CanSell(item))
                    nextSeen.Add(item);
            }

            bool changed = nextSeen.Count != _seen.Count;
            if (!changed)
            {
                foreach (var item in nextSeen)
                {
                    if (!_seen.Contains(item))
                    {
                        changed = true;
                        break;
                    }
                }
            }

            if (!changed)
                return;

            _seen.Clear();
            _items.Clear();
            foreach (var item in nextSeen)
            {
                _seen.Add(item);
                _items.Add(item);
            }

            if (notifyIfChanged)
                OnDepotChanged?.Invoke();
        }
    }
}
