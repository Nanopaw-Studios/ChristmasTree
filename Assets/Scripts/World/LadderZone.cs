using System.Collections.Generic;
using UnityEngine;

namespace ChristmasTree
{
    public class LadderZone : MonoBehaviour
    {
        [SerializeField] private Transform topExitPoint;
        [SerializeField] private float climbSpeed = 3.8f;

        private readonly Dictionary<ElfPlayerController, int> _overlapCounts = new Dictionary<ElfPlayerController, int>();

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
            if (player == null)
                return;

            _overlapCounts.TryGetValue(player, out int count);
            _overlapCounts[player] = count + 1;
            if (count == 0)
                player.SetLadderZone(this, true);
        }

        private void OnTriggerExit(Collider other)
        {
            var player = other.GetComponentInParent<ElfPlayerController>();
            if (player == null || !_overlapCounts.TryGetValue(player, out int count))
                return;

            count--;
            if (count <= 0)
            {
                _overlapCounts.Remove(player);
                player.SetLadderZone(this, false);
            }
            else
            {
                _overlapCounts[player] = count;
            }
        }
    }
}
