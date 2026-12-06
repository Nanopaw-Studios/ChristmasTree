using System;
using UnityEngine;
using UnityEngine.Events;

namespace ChristmasTree
{
    public class BadEndingController : MonoBehaviour
    {
        public static BadEndingController Instance { get; private set; }

        [SerializeField] private UnityEvent onBadEnding;

        public bool HasTriggered { get; private set; }
        public int TriggerCount { get; private set; }

        public event Action OnBadEndingTriggered;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(this);
                return;
            }
            Instance = this;
        }

        private void OnDestroy()
        {
            if (Instance == this)
                Instance = null;
        }

        public void TriggerBadEnding()
        {
            if (HasTriggered)
                return;

            HasTriggered = true;
            TriggerCount++;
            Debug.Log("[BadEndingController] Christmas deadline reached (00:00:00). Bad ending triggered.");
            OnBadEndingTriggered?.Invoke();
            onBadEnding?.Invoke();
        }
    }
}
