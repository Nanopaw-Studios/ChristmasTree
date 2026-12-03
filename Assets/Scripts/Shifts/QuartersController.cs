using FishNet.Object;
using UnityEngine;

namespace ChristmasTree.Shifts
{
    public class QuartersController : NetworkBehaviour
    {
        [SerializeField] private GameObject[] lockBarriers;
        [SerializeField] private Collider[] lockColliders;
        [SerializeField] private Renderer[] statusIndicators;

        private MaterialPropertyBlock _mpb;
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

        public bool IsLocked { get; private set; }

        public void Configure(GameObject[] barriers, Collider[] colliders, Renderer[] indicators)
        {
            lockBarriers = barriers;
            lockColliders = colliders;
            statusIndicators = indicators;
        }

        private void Awake()
        {
            _mpb = new MaterialPropertyBlock();
        }

        private void Start()
        {
            if (ShiftManager.Instance != null)
            {
                ShiftManager.Instance.OnQuartersLockChanged += ApplyLockState;
                ApplyLockState(ShiftManager.Instance.QuartersLocked);
            }
            else
            {
                ApplyLockState(false);
            }
        }

        public override void OnStartClient()
        {
            base.OnStartClient();
            if (ShiftManager.Instance != null)
                ApplyLockState(ShiftManager.Instance.QuartersLocked);
        }

        private void OnDestroy()
        {
            if (ShiftManager.Instance != null)
                ShiftManager.Instance.OnQuartersLockChanged -= ApplyLockState;
        }

        public void ApplyLockState(bool locked)
        {
            IsLocked = locked;

            if (lockBarriers != null)
            {
                for (int i = 0; i < lockBarriers.Length; i++)
                {
                    if (lockBarriers[i] != null)
                        lockBarriers[i].SetActive(locked);
                }
            }

            if (lockColliders != null)
            {
                for (int i = 0; i < lockColliders.Length; i++)
                {
                    if (lockColliders[i] != null)
                        lockColliders[i].enabled = locked;
                }
            }

            if (statusIndicators != null)
            {
                Color col = locked ? new Color(1f, 0.2f, 0.15f, 1f) : new Color(0.2f, 0.95f, 0.35f, 1f);
                float emit = locked ? 2.6f : 1.4f;
                for (int i = 0; i < statusIndicators.Length; i++)
                {
                    Renderer r = statusIndicators[i];
                    if (r == null)
                        continue;
                    r.GetPropertyBlock(_mpb);
                    _mpb.SetColor(BaseColorId, col);
                    _mpb.SetColor(EmissionColorId, col * emit);
                    r.SetPropertyBlock(_mpb);
                }
            }
        }
    }
}
