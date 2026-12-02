using System.Collections;
using UnityEngine;

namespace ChristmasTree
{
    public class BoostPad : MonoBehaviour
    {
        [SerializeField] private float launchVelocity = 11.4f;
        [SerializeField] private Transform springTopVisual;
        [SerializeField] private GrabbableItem grabbable;

        private float _cooldownUntil;
        private Coroutine _springRoutine;
        private Vector3 _baseLocalPos;

        public void Configure(Transform topVisual, GrabbableItem item, float velocity = 11.4f)
        {
            springTopVisual = topVisual;
            grabbable = item;
            launchVelocity = velocity;
        }

        private void Awake()
        {
            if (grabbable == null)
                grabbable = GetComponent<GrabbableItem>();
            if (springTopVisual != null)
                _baseLocalPos = springTopVisual.localPosition;
        }

        private void OnTriggerEnter(Collider other)
        {
            if (Time.time < _cooldownUntil)
                return;

            if (grabbable != null && grabbable.State != GrabbableItem.ItemState.Loose)
                return;

            if (Vector3.Dot(transform.up, Vector3.up) < 0.7f)
                return;

            var player = other.GetComponentInParent<ElfPlayerController>();
            if (player == null)
                return;

            _cooldownUntil = Time.time + 0.35f;
            player.ApplyBoostVelocity(launchVelocity);

            if (ChristmasAudio.Instance != null)
                ChristmasAudio.Instance.PlayBoostBoing();

            if (springTopVisual != null)
            {
                if (_springRoutine != null)
                    StopCoroutine(_springRoutine);
                _springRoutine = StartCoroutine(SpringBounceRoutine());
            }
        }

        private IEnumerator SpringBounceRoutine()
        {
            float elapsed = 0f;
            const float dur = 0.35f;
            while (elapsed < dur)
            {
                elapsed += Time.deltaTime;
                float t = elapsed / dur;
                float lift = Mathf.Sin(t * Mathf.PI) * 0.22f * (1f - t * 0.5f);
                springTopVisual.localPosition = _baseLocalPos + Vector3.up * lift;
                yield return null;
            }
            springTopVisual.localPosition = _baseLocalPos;
        }
    }
}
