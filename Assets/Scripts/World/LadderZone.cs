using UnityEngine;

namespace ChristmasTree
{
    public class LadderZone : MonoBehaviour
    {
        [SerializeField] private Transform topExitPoint;
        [SerializeField] private float climbSpeed = 3.8f;

        public Transform TopExitPoint => topExitPoint;
        public float ClimbSpeed => climbSpeed;

        public void Configure(Transform exitPoint, float speed = 3.8f)
        {
            topExitPoint = exitPoint;
            climbSpeed = speed;
        }

        private void OnTriggerEnter(Collider other)
        {
            var player = other.GetComponentInParent<ElfPlayerController>();
            if (player != null)
                player.SetLadderZone(this, true);
        }

        private void OnTriggerExit(Collider other)
        {
            var player = other.GetComponentInParent<ElfPlayerController>();
            if (player != null)
                player.SetLadderZone(this, false);
        }
    }
}
