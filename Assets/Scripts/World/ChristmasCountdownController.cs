using System;
using ChristmasTree.Shifts;
using ChristmasTree.UI;
using TMPro;
using UnityEngine;
using UnityEngine.Events;

namespace ChristmasTree
{
    public class ChristmasCountdownController : MonoBehaviour
    {
        [Header("Deadline")]
        [SerializeField, Min(1)] private int totalDays = 24;

        [Header("References")]
        [SerializeField] private TMP_Text timeText;
        [SerializeField] private RollingDigitDisplay rollingDisplay;
        [SerializeField] private BadEndingController badEndingController;

        [Header("Events")]
        [SerializeField] private UnityEvent onDeadlineReached;

        private TreeStateTracker _treeState;
        private int _lastDisplayMinutes = -1;
        private bool _isExpired;
        private bool _badEndingTriggered;

        public int TotalDays => totalDays;
        public bool IsExpired => _isExpired;
        public bool HasTriggeredBadEnding => _badEndingTriggered;
        public string FormattedRemaining => timeText != null ? timeText.text : "00:00:00";

        public int RemainingDays => _lastDisplayMinutes >= 0 ? _lastDisplayMinutes / 1440 : totalDays;
        public int RemainingHours => _lastDisplayMinutes >= 0 ? (_lastDisplayMinutes % 1440) / 60 : 0;
        public int RemainingMinutes => _lastDisplayMinutes >= 0 ? _lastDisplayMinutes % 60 : 0;

        private void Start()
        {
            if (timeText == null)
                timeText = transform.Find("Canvas/time")?.GetComponent<TMP_Text>();

            if (rollingDisplay == null)
                rollingDisplay = GetComponent<RollingDigitDisplay>();
            if (rollingDisplay == null && timeText != null)
                rollingDisplay = gameObject.AddComponent<RollingDigitDisplay>();
            if (rollingDisplay != null && timeText != null)
                rollingDisplay.Configure(timeText);

            if (badEndingController == null)
                badEndingController = GetComponent<BadEndingController>() ?? BadEndingController.Instance;

            _treeState = FindAnyObjectByType<TreeStateTracker>();

            SyncImmediate();
        }

        private void Update()
        {
            if (_isExpired)
                return;

            if (_treeState != null && _treeState.HasFinaleCompleted)
                return;

            ShiftManager shift = ShiftManager.Instance;
            if (shift == null)
                return;

            double totalMinutes = totalDays * 24.0 * 60.0;
            double remainingMinutesExact = totalMinutes - shift.ElapsedInGameHours * 60.0;

            if (remainingMinutesExact <= 0.0)
            {
                _isExpired = true;
                _lastDisplayMinutes = 0;
                if (rollingDisplay != null)
                    rollingDisplay.SetTime(0, 0, 0);
                else if (timeText != null)
                    timeText.text = "00:00:00";

                TriggerBadEndingOnce();
                return;
            }

            int displayMinutes = Math.Max(1, (int)Math.Ceiling(remainingMinutesExact - 1e-6));
            if (displayMinutes != _lastDisplayMinutes)
            {
                _lastDisplayMinutes = displayMinutes;
                int days = displayMinutes / 1440;
                int hours = (displayMinutes % 1440) / 60;
                int mins = displayMinutes % 60;

                if (rollingDisplay != null)
                    rollingDisplay.SetTime(days, hours, mins);
                else if (timeText != null)
                    timeText.text = $"{days:00}:{hours:00}:{mins:00}";
            }
        }

        private void SyncImmediate()
        {
            double elapsedHours = ShiftManager.Instance != null ? ShiftManager.Instance.ElapsedInGameHours : 0.0;
            double totalMinutes = totalDays * 24.0 * 60.0;
            double remainingMinutesExact = Math.Max(0.0, totalMinutes - elapsedHours * 60.0);

            if (remainingMinutesExact <= 0.0)
            {
                _isExpired = true;
                _lastDisplayMinutes = 0;
                if (rollingDisplay != null)
                    rollingDisplay.SetTimeImmediate(0, 0, 0);
                else if (timeText != null)
                    timeText.text = "00:00:00";
                TriggerBadEndingOnce();
                return;
            }

            int displayMinutes = Math.Max(1, (int)Math.Ceiling(remainingMinutesExact - 1e-6));
            _lastDisplayMinutes = displayMinutes;
            int days = displayMinutes / 1440;
            int hours = (displayMinutes % 1440) / 60;
            int mins = displayMinutes % 60;

            if (rollingDisplay != null)
                rollingDisplay.SetTimeImmediate(days, hours, mins);
            else if (timeText != null)
                timeText.text = $"{days:00}:{hours:00}:{mins:00}";
        }

        private void TriggerBadEndingOnce()
        {
            if (_badEndingTriggered)
                return;

            _badEndingTriggered = true;
            BadEndingController target = badEndingController != null ? badEndingController : BadEndingController.Instance;
            target?.TriggerBadEnding();
            onDeadlineReached?.Invoke();
        }
    }
}
