using UnityEngine;

namespace ChristmasTree
{
    /// <summary>
    /// Simulates a physics-based suspended cable between an overhead anchor and the lift basket,
    /// driving a LineRenderer visual representation from the simulated rope nodes.
    /// </summary>
    public class LiftRopeSimulation : MonoBehaviour
    {
        [Header("Endpoints")]
        [SerializeField] private Transform overheadAnchor;
        [SerializeField] private Transform basketAttachPoint;
        [SerializeField] private LineRenderer lineRenderer;

        [Header("Rope Physics")]
        [SerializeField, Range(4, 32)] private int segmentCount = 14;
        [SerializeField] private float ropeStiffness = 220f;
        [SerializeField] private float ropeDamping = 6.5f;
        [SerializeField] private float gravityScale = 0.65f;
        [SerializeField] private int constraintIterations = 10;

        [Header("Rope Visuals")]
        [SerializeField] private float ropeWidth = 0.045f;
        [SerializeField] private Material ropeMaterial;

        private Vector3[] _positions;
        private Vector3[] _prevPositions;
        private float _currentLoadMass = 260f;
        private float _referenceLoadMass = 260f;
        private float _lastBasketVelY;
        private bool _initialized;

        public int SegmentCount => segmentCount;
        public float RopeStiffness => ropeStiffness;
        public float RopeDamping => ropeDamping;
        public float RopeWidth => ropeWidth;
        public Material RopeMaterial => ropeMaterial;

        public void Configure(
            Transform anchor,
            Transform basketAttach,
            LineRenderer line,
            int segments,
            float stiffness,
            float damping,
            float width,
            Material material)
        {
            overheadAnchor = anchor;
            basketAttachPoint = basketAttach;
            lineRenderer = line;
            segmentCount = Mathf.Clamp(segments, 4, 32);
            ropeStiffness = Mathf.Max(10f, stiffness);
            ropeDamping = Mathf.Max(0.1f, damping);
            ropeWidth = Mathf.Max(0.005f, width);
            if (material != null)
                ropeMaterial = material;

            _initialized = false;
            InitializeRope();
        }

        public void SetLoadState(float currentMass, float baseMass, float basketVelocityY)
        {
            float deltaMass = currentMass - _currentLoadMass;
            _currentLoadMass = Mathf.Max(10f, currentMass);
            _referenceLoadMass = Mathf.Max(10f, baseMass);

            // Subtle physical kick through the cable when a player steps on or off
            if (_initialized && Mathf.Abs(deltaMass) > 1f)
            {
                float impulseScale = Mathf.Clamp(deltaMass / _referenceLoadMass, -0.5f, 0.5f) * 0.018f;
                for (int i = 1; i < _positions.Length - 1; i++)
                {
                    float midWeight = Mathf.Sin((float)i / (_positions.Length - 1) * Mathf.PI);
                    _prevPositions[i].y += impulseScale * midWeight;
                }
            }

            _lastBasketVelY = basketVelocityY;
        }

        public void ApplySwayImpulse(Vector3 worldImpulse)
        {
            if (!_initialized)
                return;

            for (int i = 1; i < _positions.Length - 1; i++)
            {
                float midWeight = Mathf.Sin((float)i / (_positions.Length - 1) * Mathf.PI);
                _prevPositions[i] -= worldImpulse * (midWeight * 0.015f);
            }
        }

        private void Awake()
        {
            InitializeRope();
        }

        private void OnEnable()
        {
            if (!_initialized)
                InitializeRope();
        }

        private void InitializeRope()
        {
            if (overheadAnchor == null || basketAttachPoint == null)
                return;

            if (lineRenderer == null)
                lineRenderer = GetComponent<LineRenderer>();

            int nodeCount = Mathf.Max(4, segmentCount) + 1;
            _positions = new Vector3[nodeCount];
            _prevPositions = new Vector3[nodeCount];

            Vector3 top = overheadAnchor.position;
            Vector3 bottom = basketAttachPoint.position;
            for (int i = 0; i < nodeCount; i++)
            {
                float t = (float)i / (nodeCount - 1);
                Vector3 p = Vector3.Lerp(top, bottom, t);
                _positions[i] = p;
                _prevPositions[i] = p;
            }

            if (lineRenderer != null)
            {
                lineRenderer.useWorldSpace = true;
                lineRenderer.positionCount = nodeCount;
                lineRenderer.startWidth = ropeWidth;
                lineRenderer.endWidth = ropeWidth;
                lineRenderer.numCapVertices = 2;
                lineRenderer.numCornerVertices = 2;
                if (ropeMaterial != null)
                    lineRenderer.sharedMaterial = ropeMaterial;
                lineRenderer.SetPositions(_positions);
            }

            _initialized = true;
        }

        private void FixedUpdate()
        {
            if (overheadAnchor == null || basketAttachPoint == null)
                return;
            if (!_initialized)
                InitializeRope();

            float dt = Time.fixedDeltaTime;
            int nodeCount = _positions.Length;
            Vector3 top = overheadAnchor.position;
            Vector3 bottom = basketAttachPoint.position;
            float span = Vector3.Distance(top, bottom);

            // Tension increases with basket + passenger load, tightening sag and damping sway
            float loadRatio = Mathf.Clamp(_currentLoadMass / Mathf.Max(10f, _referenceLoadMass), 0.5f, 3.0f);
            float tensionFactor = Mathf.Clamp01(ropeStiffness / 350f) * Mathf.Lerp(0.75f, 1.25f, loadRatio - 0.5f);
            float slackFactor = Mathf.Lerp(0.012f, 0.002f, Mathf.Clamp01(tensionFactor));
            float targetSegmentLen = (span * (1f + slackFactor)) / (nodeCount - 1);

            float dampingExp = Mathf.Exp(-ropeDamping * dt);
            Vector3 gravity = Physics.gravity * (gravityScale * dt * dt);

            // Subtle air/motor micro-vibration proportional to vertical speed
            float motionSway = Mathf.Clamp01(Mathf.Abs(_lastBasketVelY) / 3.5f);
            float time = Time.time;

            _positions[0] = top;
            _prevPositions[0] = top;
            _positions[nodeCount - 1] = bottom;
            _prevPositions[nodeCount - 1] = bottom;

            for (int i = 1; i < nodeCount - 1; i++)
            {
                Vector3 curr = _positions[i];
                Vector3 vel = (curr - _prevPositions[i]) * dampingExp;
                _prevPositions[i] = curr;

                float t = (float)i / (nodeCount - 1);
                float midWeight = Mathf.Sin(t * Mathf.PI);
                Vector3 sway = new Vector3(
                    Mathf.Sin(time * 2.3f + t * 4.1f),
                    0f,
                    Mathf.Cos(time * 1.9f + t * 3.7f)) * (0.00045f * (0.25f + motionSway) * midWeight);

                _positions[i] = curr + vel + gravity + sway;
            }

            float stiffnessAlpha = Mathf.Clamp01(ropeStiffness / 250f);
            for (int iter = 0; iter < constraintIterations; iter++)
            {
                _positions[0] = top;
                _positions[nodeCount - 1] = bottom;

                for (int i = 0; i < nodeCount - 1; i++)
                {
                    Vector3 a = _positions[i];
                    Vector3 b = _positions[i + 1];
                    Vector3 delta = b - a;
                    float dist = delta.magnitude;
                    if (dist < 1e-5f)
                        continue;

                    float diff = (dist - targetSegmentLen) / dist;
                    Vector3 corr = delta * (diff * stiffnessAlpha);

                    bool pinA = i == 0;
                    bool pinB = i + 1 == nodeCount - 1;
                    if (pinA && !pinB)
                        _positions[i + 1] -= corr;
                    else if (!pinA && pinB)
                        _positions[i] += corr;
                    else if (!pinA && !pinB)
                    {
                        _positions[i] += corr * 0.5f;
                        _positions[i + 1] -= corr * 0.5f;
                    }
                }
            }

            _positions[0] = top;
            _positions[nodeCount - 1] = bottom;
        }

        private void LateUpdate()
        {
            if (!_initialized || lineRenderer == null || overheadAnchor == null || basketAttachPoint == null)
                return;

            // Keep visual endpoints locked cleanly to the moving basket and overhead anchor
            _positions[0] = overheadAnchor.position;
            _positions[_positions.Length - 1] = basketAttachPoint.position;
            lineRenderer.startWidth = ropeWidth;
            lineRenderer.endWidth = ropeWidth;
            lineRenderer.SetPositions(_positions);
        }
    }
}
