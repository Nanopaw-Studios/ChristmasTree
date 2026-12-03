using ChristmasTree.Networking;
using UnityEngine;

namespace ChristmasTree
{
    public class DayNightCycleController : MonoBehaviour
    {
        [Header("Cycle Timing")]
        [SerializeField] private float dayDurationSeconds = 1200f;
        [Range(0f, 1f)] [SerializeField] private float startTimeOfDay = 0.32f;
        [SerializeField] private bool runCycle = true;
        [SerializeField] private float timeScaleMultiplier = 1f;

        [Header("Sun Arc")]
        [SerializeField] private float sunAzimuthY = -35f;
        [SerializeField] private float winterTiltZ = 18f;

        private NetworkSunSync _netSun;

        public float TimeOfDay01 { get; private set; }
        public int DayCount { get; private set; }
        public float DayDurationSeconds => dayDurationSeconds;
        public bool IsNight => TimeOfDay01 < 0.23f || TimeOfDay01 > 0.77f;
        public float NormalizedSunHeight => Mathf.Clamp01(Vector3.Dot(-transform.forward, Vector3.up));

        private void Awake()
        {
            _netSun = GetComponent<NetworkSunSync>();
            TimeOfDay01 = Mathf.Repeat(startTimeOfDay, 1f);
            ApplySunRotation();
        }

        private void Update()
        {
            if (!runCycle || dayDurationSeconds <= 0.01f)
                return;

            if (_netSun != null && _netSun.IsSpawned && !_netSun.IsServerInitialized)
                return;

            float delta = (Time.deltaTime * timeScaleMultiplier) / dayDurationSeconds;
            TimeOfDay01 += delta;
            if (TimeOfDay01 >= 1f)
            {
                DayCount += Mathf.FloorToInt(TimeOfDay01);
                TimeOfDay01 = Mathf.Repeat(TimeOfDay01, 1f);
            }

            ApplySunRotation();
        }

        public void SetTimeOfDay(float normalizedTime)
        {
            TimeOfDay01 = Mathf.Repeat(normalizedTime, 1f);
            ApplySunRotation();
        }

        private void ApplySunRotation()
        {
            float pitch = (TimeOfDay01 * 360f) - 90f;
            transform.rotation = Quaternion.Euler(pitch, sunAzimuthY, winterTiltZ);
        }
    }
}
