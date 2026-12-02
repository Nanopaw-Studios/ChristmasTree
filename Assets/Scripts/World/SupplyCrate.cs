using System.Collections;
using UnityEngine;

namespace ChristmasTree
{
    public class SupplyCrate : MonoBehaviour
    {
        [SerializeField] private string crateLabel = "Supplies";
        [SerializeField] private GrabbableItem[] prefabs;
        [SerializeField] private Transform spawnPoint;
        [SerializeField] private Transform bounceVisual;

        private int _nextIndex;
        private Coroutine _bounceRoutine;
        private Vector3 _baseScale = Vector3.one;

        public string CrateLabel => crateLabel;

        public void Configure(string label, GrabbableItem[] itemPrefabs, Transform spawn, Transform visual)
        {
            crateLabel = label;
            prefabs = itemPrefabs;
            spawnPoint = spawn;
            bounceVisual = visual;
        }

        private void Awake()
        {
            if (bounceVisual != null)
                _baseScale = bounceVisual.localScale;
        }

        public GrabbableItem SpawnForGrab()
        {
            if (prefabs == null || prefabs.Length == 0)
                return null;

            GrabbableItem prefab = prefabs[_nextIndex % prefabs.Length];
            _nextIndex++;
            if (prefab == null)
                return null;

            Vector3 pos = spawnPoint != null ? spawnPoint.position : transform.position + Vector3.up * 0.9f;
            GrabbableItem instance = Instantiate(prefab, pos, Quaternion.identity);

            if (bounceVisual != null)
            {
                if (_bounceRoutine != null)
                    StopCoroutine(_bounceRoutine);
                _bounceRoutine = StartCoroutine(PlayBounce());
            }

            if (ChristmasAudio.Instance != null)
                ChristmasAudio.Instance.PlayPickup();

            return instance;
        }

        private IEnumerator PlayBounce()
        {
            float elapsed = 0f;
            const float dur = 0.24f;
            while (elapsed < dur)
            {
                elapsed += Time.deltaTime;
                float t = elapsed / dur;
                float squash = Mathf.Sin(t * Mathf.PI) * 0.14f;
                bounceVisual.localScale = new Vector3(
                    _baseScale.x * (1f + squash),
                    _baseScale.y * (1f - squash * 0.85f),
                    _baseScale.z * (1f + squash));
                yield return null;
            }
            bounceVisual.localScale = _baseScale;
        }
    }
}
