using System.Collections;
using ChristmasTree.Networking;
using FishNet.Connection;
using FishNet.Object;
using UnityEngine;

namespace ChristmasTree
{
    public class SupplyCrate : NetworkBehaviour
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

        public void RequestSpawnForGrab(PlayerGrabber requester)
        {
            if (!IsSpawned)
            {
                GrabbableItem spawned = SpawnForGrab();
                if (spawned != null && requester != null)
                    requester.CompleteNetworkedPickup(spawned);
                return;
            }

            SpawnForGrabServerRpc();
        }

        [ServerRpc(RequireOwnership = false)]
        private void SpawnForGrabServerRpc(NetworkConnection sender = null)
        {
            if (prefabs == null || prefabs.Length == 0 || sender == null || !sender.IsActive)
                return;

            GrabbableItem prefab = prefabs[_nextIndex % prefabs.Length];
            _nextIndex++;
            if (prefab == null)
                return;

            Vector3 pos = GetClearedSpawnPosition(prefab);
            GrabbableItem instance = Instantiate(prefab, pos, Quaternion.identity);

            if (instance.TryGetComponent<NetworkObject>(out NetworkObject nob))
                ServerManager.Spawn(nob, sender);

            PlayCrateFeedbackObserversRpc();

            if (instance.TryGetComponent<NetworkGrabbable>(out NetworkGrabbable netItem))
                netItem.ServerAssignGrabbedTo(sender);
        }

        [ObserversRpc]
        private void PlayCrateFeedbackObserversRpc()
        {
            if (bounceVisual != null)
            {
                if (_bounceRoutine != null)
                    StopCoroutine(_bounceRoutine);
                _bounceRoutine = StartCoroutine(PlayBounce());
            }

            if (ChristmasAudio.Instance != null)
                ChristmasAudio.Instance.PlayPickup();
        }

        public GrabbableItem SpawnForGrab()
        {
            if (prefabs == null || prefabs.Length == 0)
                return null;

            GrabbableItem prefab = prefabs[_nextIndex % prefabs.Length];
            _nextIndex++;
            if (prefab == null)
                return null;

            Vector3 pos = GetClearedSpawnPosition(prefab);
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

        private Vector3 GetClearedSpawnPosition(GrabbableItem prefab)
        {
            Vector3 basePos = spawnPoint != null ? spawnPoint.position : transform.position + Vector3.up * 0.9f;
            float extraUp = 0.55f;
            if (prefab != null)
            {
                var cols = prefab.GetComponentsInChildren<Collider>(true);
                if (cols.Length > 0)
                    extraUp = Mathf.Clamp(cols[0].bounds.extents.y + 0.35f, 0.45f, 2.2f);
            }
            return basePos + Vector3.up * extraUp;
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
