using System.Collections.Generic;
using UnityEngine;

namespace ChristmasTree
{
    /// <summary>
    /// Tracks unique players inside the lift basket without double-counting multi-collider ragdolls,
    /// feeding the active occupant count into CableLiftController for physical weight simulation.
    /// </summary>
    [RequireComponent(typeof(BoxCollider))]
    public class LiftOccupancyZone : MonoBehaviour
    {
        [SerializeField] private CableLiftController liftController;

        private readonly Dictionary<ActiveRagdollController, int> _limbCounts = new Dictionary<ActiveRagdollController, int>();
        private readonly List<ActiveRagdollController> _staleKeys = new List<ActiveRagdollController>();
        private int _lastReportedCount = -1;

        public int OccupantCount => _limbCounts.Count;

        public void Configure(CableLiftController controller)
        {
            liftController = controller;
        }

        private void Awake()
        {
            if (liftController == null)
                liftController = GetComponentInParent<CableLiftController>();

            var box = GetComponent<BoxCollider>();
            box.isTrigger = true;
        }

        private void OnTriggerEnter(Collider other)
        {
            var ragdoll = other.GetComponentInParent<ActiveRagdollController>();
            if (ragdoll == null)
                return;

            if (_limbCounts.TryGetValue(ragdoll, out int count))
                _limbCounts[ragdoll] = count + 1;
            else
                _limbCounts[ragdoll] = 1;

            PushCount();
        }

        private void OnTriggerExit(Collider other)
        {
            var ragdoll = other.GetComponentInParent<ActiveRagdollController>();
            if (ragdoll == null)
                return;

            if (_limbCounts.TryGetValue(ragdoll, out int count))
            {
                if (count <= 1)
                    _limbCounts.Remove(ragdoll);
                else
                    _limbCounts[ragdoll] = count - 1;

                PushCount();
            }
        }

        private void FixedUpdate()
        {
            if (_limbCounts.Count == 0)
                return;

            _staleKeys.Clear();
            foreach (var kv in _limbCounts)
            {
                if (kv.Key == null || !kv.Key.gameObject.activeInHierarchy)
                    _staleKeys.Add(kv.Key);
            }

            if (_staleKeys.Count > 0)
            {
                for (int i = 0; i < _staleKeys.Count; i++)
                    _limbCounts.Remove(_staleKeys[i]);
                PushCount();
            }
        }

        private void OnDisable()
        {
            _limbCounts.Clear();
            PushCount();
        }

        private void PushCount()
        {
            int count = _limbCounts.Count;
            if (count == _lastReportedCount)
                return;

            _lastReportedCount = count;
            if (liftController != null && !liftController.IsNetworkClientProxy)
                liftController.SetOccupantCount(count);
        }
    }
}
