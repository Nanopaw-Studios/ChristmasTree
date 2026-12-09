using System.Collections;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

namespace ChristmasTree
{
    public class TreeTrunkController : MonoBehaviour
    {
        [SerializeField] private Transform trunkPivot;
        [SerializeField] private Transform platformRoot;
        [SerializeField] private Transform pedestalTransform;
        [SerializeField] private Transform hatchDoorLeft;
        [SerializeField] private Transform hatchDoorRight;
        [SerializeField] private GameObject standClamps;
        [SerializeField] private ParticleSystem snowPuffFx;
        [SerializeField] private Light pitGlowLight;
        [SerializeField] private TreeStateTracker stateTracker;
        [SerializeField] private Vector3 fallenEuler = Vector3.zero;
        [SerializeField] private float loweredOffsetY = -60f;
        [SerializeField] private float hatchDropOffsetY = -0.14f;
        [SerializeField] private float hatchSlideDistance = 5.65f;
        [SerializeField] private float anticipationDuration = 1.9f;
        [SerializeField] private float riseDuration = 8.4f;
        [SerializeField] private float lockHoldDuration = 1.5f;
        [SerializeField] private float returnDuration = 1.0f;
        [SerializeField] private float letterboxHeightNormalized = 0.135f;
        [SerializeField] private bool playRiseCinematic = true;

        private bool _isUpright;
        private bool _isRising;
        private float _lastCreakProgress;
        private Coroutine _riseCoroutine;
        private Camera _cinematicCamera;
        private Camera _disabledPlayerCamera;
        private ElfPlayerController _lockedPlayer;
        private GameObject _letterboxCanvasGo;
        private RectTransform _letterboxTopBar;
        private RectTransform _letterboxBottomBar;

        private bool _cachedRaisedPositions;
        private Vector3 _platformRaisedLocalPos;
        private Vector3 _pedestalRaisedLocalPos;
        private Vector3 _trunkRaisedLocalPos;
        private Vector3 _hatchLeftClosedLocalPos;
        private Vector3 _hatchRightClosedLocalPos;

        public bool IsUpright => _isUpright;
        public bool IsRising => _isRising;

        public void Configure(Transform pivot, GameObject clamps, ParticleSystem puff, TreeStateTracker tracker)
        {
            trunkPivot = pivot;
            standClamps = clamps;
            snowPuffFx = puff;
            stateTracker = tracker;
        }

        public void ConfigureElevator(Transform platform, Transform pedestal, Light pitLight)
        {
            platformRoot = platform;
            pedestalTransform = pedestal;
            pitGlowLight = pitLight;
        }

        private void Awake()
        {
            ResolveReferences();
            CacheRaisedPositions();

            if (trunkPivot != null)
                trunkPivot.localRotation = Quaternion.identity;

            if (!_isUpright)
            {
                ApplyElevatorOffset(loweredOffsetY);
                ApplyHatchOpenProgress(0f);
                if (standClamps != null)
                    standClamps.SetActive(false);
                if (pitGlowLight != null)
                {
                    pitGlowLight.enabled = true;
                    pitGlowLight.intensity = 1.6f;
                }
            }
        }

        private void OnDestroy()
        {
            RestorePlayerCameraAndControls();
        }

        private void ResolveReferences()
        {
            if (trunkPivot == null)
                trunkPivot = transform.Find("TrunkPivot");
            if (platformRoot == null)
                platformRoot = transform.Find("TreeElevatorPlatform");
            if (pedestalTransform == null)
                pedestalTransform = transform.Find("Pedastal");
            if (stateTracker == null)
                stateTracker = GetComponent<TreeStateTracker>();

            if (hatchDoorLeft == null || hatchDoorRight == null)
            {
                GameObject hatchRoot = GameObject.Find("TreePitHatchDoor");
                if (hatchRoot != null)
                {
                    if (hatchDoorLeft == null)
                        hatchDoorLeft = hatchRoot.transform.Find("HatchDoorLeft");
                    if (hatchDoorRight == null)
                        hatchDoorRight = hatchRoot.transform.Find("HatchDoorRight");
                }
            }
        }

        private void CacheRaisedPositions()
        {
            if (_cachedRaisedPositions)
                return;

            if (platformRoot != null)
                _platformRaisedLocalPos = platformRoot.localPosition;
            if (pedestalTransform != null)
                _pedestalRaisedLocalPos = pedestalTransform.localPosition;
            if (trunkPivot != null)
                _trunkRaisedLocalPos = trunkPivot.localPosition;
            if (hatchDoorLeft != null)
                _hatchLeftClosedLocalPos = hatchDoorLeft.localPosition;
            if (hatchDoorRight != null)
                _hatchRightClosedLocalPos = hatchDoorRight.localPosition;
            _cachedRaisedPositions = true;
        }

        private void ApplyElevatorOffset(float offsetY)
        {
            CacheRaisedPositions();
            Vector3 delta = new Vector3(0f, offsetY, 0f);
            if (platformRoot != null)
                platformRoot.localPosition = _platformRaisedLocalPos + delta;
            if (pedestalTransform != null)
                pedestalTransform.localPosition = _pedestalRaisedLocalPos + delta;
            if (trunkPivot != null)
                trunkPivot.localPosition = _trunkRaisedLocalPos + delta;
        }

        private void ApplyHatchOpenProgress(float openProgress)
        {
            CacheRaisedPositions();
            float p = Mathf.Clamp01(openProgress);
            float dropU = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(p / 0.25f));
            float slideU = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((p - 0.20f) / 0.80f));
            float dy = hatchDropOffsetY * dropU;
            float dx = hatchSlideDistance * slideU;

            if (hatchDoorLeft != null)
            {
                hatchDoorLeft.gameObject.SetActive(p < 0.999f);
                hatchDoorLeft.localPosition = _hatchLeftClosedLocalPos + new Vector3(-dx, dy, 0f);
            }
            if (hatchDoorRight != null)
            {
                hatchDoorRight.gameObject.SetActive(p < 0.999f);
                hatchDoorRight.localPosition = _hatchRightClosedLocalPos + new Vector3(dx, dy, 0f);
            }
        }

        private void ClearPlayersFromHatchArea()
        {
            Vector3 center = transform.position;
            var players = FindObjectsByType<ElfPlayerController>();
            for (int i = 0; i < players.Length; i++)
            {
                ElfPlayerController p = players[i];
                if (p == null)
                    continue;
                Vector3 pos = p.transform.position;
                Vector3 radial = new Vector3(pos.x - center.x, 0f, pos.z - center.z);
                if (radial.magnitude < 6.1f)
                {
                    if (radial.sqrMagnitude < 0.01f)
                        radial = Vector3.back;
                    radial.Normalize();
                    Vector3 safePos = new Vector3(center.x + radial.x * 7.0f, Mathf.Max(pos.y, 0.5f), center.z + radial.z * 7.0f);
                    var cc = p.GetComponent<CharacterController>();
                    if (cc != null)
                        cc.enabled = false;
                    p.transform.position = safePos;
                    if (cc != null)
                        cc.enabled = true;
                }
            }
        }

        public void SetLeverProgress(float progress)
        {
            if (_isUpright || _isRising)
                return;

            if (!float.IsFinite(progress))
                progress = 0f;
            progress = Mathf.Clamp01(progress);

            if (pitGlowLight != null)
                pitGlowLight.intensity = Mathf.Lerp(1.6f, 6.5f, progress);

            if (Mathf.Abs(progress - _lastCreakProgress) >= 0.30f)
            {
                _lastCreakProgress = progress;
                if (ChristmasAudio.Instance != null)
                    ChristmasAudio.Instance.PlayLogCreak();
            }
        }

        public void CompleteStandUp()
        {
            if (_isUpright || _isRising)
                return;

            _isRising = true;
            if (_riseCoroutine != null)
                StopCoroutine(_riseCoroutine);
            _riseCoroutine = StartCoroutine(RiseCinematicRoutine());
        }

        public void CompleteStandUpInstant()
        {
            if (_riseCoroutine != null)
                StopCoroutine(_riseCoroutine);
            _riseCoroutine = null;

            RestorePlayerCameraAndControls();
            _isUpright = true;
            _isRising = false;
            ApplyHatchOpenProgress(1f);
            ApplyElevatorOffset(0f);

            if (trunkPivot != null)
                trunkPivot.localRotation = Quaternion.identity;
            if (standClamps != null)
                standClamps.SetActive(true);
            if (pitGlowLight != null)
            {
                pitGlowLight.intensity = 0f;
                pitGlowLight.enabled = false;
            }
            if (snowPuffFx != null)
                snowPuffFx.Play();
            if (stateTracker != null)
                stateTracker.NotifyTrunkRaised();
        }

        private IEnumerator RiseCinematicRoutine()
        {
            ResolveReferences();
            CacheRaisedPositions();

            if (trunkPivot != null)
                trunkPivot.localRotation = Quaternion.identity;

            ElfPlayerController localPlayer = FindLocalPlayer();
            PlayerGrabber localGrabber = localPlayer != null ? localPlayer.GetComponent<PlayerGrabber>() : null;
            Camera playerCam = localPlayer != null ? localPlayer.PlayerCamera : null;

            bool useCinematicCam = playRiseCinematic && playerCam != null;
            Vector3 playerStartPos = playerCam != null ? playerCam.transform.position : Vector3.zero;
            Quaternion playerStartRot = playerCam != null ? playerCam.transform.rotation : Quaternion.identity;
            float baseFov = playerCam != null ? playerCam.fieldOfView : 60f;

            if (useCinematicCam)
            {
                if (localGrabber != null)
                    localGrabber.DropHeldIfAny();
                if (localPlayer != null)
                {
                    localPlayer.SetControlsEnabled(false);
                    _lockedPlayer = localPlayer;
                }

                CreateCinematicCamera(playerCam);
                _disabledPlayerCamera = playerCam;
                _disabledPlayerCamera.enabled = false;
                _cinematicCamera.enabled = true;
                CreateLetterboxOverlay();
                SetLetterboxProgress(0f);
            }

            if (ChristmasAudio.Instance != null)
            {
                ChristmasAudio.Instance.PlaySwitchClunk();
                ChristmasAudio.Instance.PlayLogCreak();
            }

            ClearPlayersFromHatchArea();

            Vector3 origin = transform.position;
            Vector3 pitCamArrivePos = origin + new Vector3(-12.5f, 4.5f, -14.5f);
            Vector3 pitCamEndPos = origin + new Vector3(-11.0f, 4.2f, -16.0f);
            Vector3 pitLookTarget = origin + new Vector3(0f, -0.5f, 0f);

            float t = 0f;
            float startPitIntensity = pitGlowLight != null ? pitGlowLight.intensity : 1.6f;
            while (t < anticipationDuration)
            {
                t += Time.deltaTime;
                float rawU = Mathf.Clamp01(t / anticipationDuration);
                float enterU = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(rawU / 0.58f));
                float driftU = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((rawU - 0.50f) / 0.50f));
                float hatchU = Mathf.Clamp01((rawU - 0.18f) / 0.82f);

                ApplyHatchOpenProgress(hatchU);

                if (pitGlowLight != null)
                    pitGlowLight.intensity = Mathf.Lerp(startPitIntensity, 18f, hatchU);

                if (useCinematicCam && _cinematicCamera != null)
                {
                    SetLetterboxProgress(Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(rawU / 0.40f)));
                    Vector3 baseTargetPos = Vector3.Lerp(pitCamArrivePos, pitCamEndPos, driftU);
                    Vector3 pos = Vector3.Lerp(playerStartPos, baseTargetPos, enterU);
                    Quaternion targetRot = Quaternion.LookRotation(pitLookTarget - pos, Vector3.up);
                    float hatchShake = hatchU * 0.10f;
                    Vector3 shake = ComputeShake(hatchShake, 36f);
                    Quaternion shakeRot = ComputeShakeRotation(hatchShake * 2.8f, 36f);
                    _cinematicCamera.transform.position = pos + shake;
                    _cinematicCamera.transform.rotation = Quaternion.Slerp(playerStartRot, targetRot, enterU) * shakeRot;
                    _cinematicCamera.fieldOfView = Mathf.Lerp(baseFov, 58f, enterU);
                }

                yield return null;
            }

            if (useCinematicCam)
                SetLetterboxProgress(1f);

            ApplyHatchOpenProgress(1f);

            if (snowPuffFx != null)
                snowPuffFx.Play();

            Vector3 midCamPos = origin + new Vector3(0.5f, 3.2f, -20.0f);
            Vector3 heroCamPos = origin + new Vector3(8.5f, 2.2f, -21.0f);

            float riseElapsed = 0f;
            float nextCreakTime = 1.15f;
            while (riseElapsed < riseDuration)
            {
                riseElapsed += Time.deltaTime;
                float rawU = Mathf.Clamp01(riseElapsed / riseDuration);
                float easedRise = EvaluateMechanicalEase(rawU);

                float currentOffsetY = Mathf.Lerp(loweredOffsetY, 0f, easedRise);
                ApplyElevatorOffset(currentOffsetY);

                if (riseElapsed >= nextCreakTime)
                {
                    nextCreakTime += 1.25f;
                    if (ChristmasAudio.Instance != null)
                        ChristmasAudio.Instance.PlayLogCreak();
                }

                if (useCinematicCam && _cinematicCamera != null)
                {
                    float moveU = Mathf.SmoothStep(0f, 1f, rawU);
                    Vector3 camPos = EvaluateQuadraticBezier(pitCamEndPos, midCamPos, heroCamPos, moveU);

                    float lookT = Mathf.SmoothStep(0f, 1f, rawU);
                    float finalLookY = Mathf.Lerp(-0.5f, 19.0f, lookT);
                    Vector3 lookAt = origin + new Vector3(0f, finalLookY, 0f);

                    float rumble = Mathf.Sin(rawU * Mathf.PI) * 0.17f + 0.05f;
                    _cinematicCamera.transform.position = camPos + ComputeShake(rumble, 42f);
                    _cinematicCamera.transform.rotation = Quaternion.LookRotation(lookAt - camPos, Vector3.up) * ComputeShakeRotation(rumble * 2.5f, 42f);
                    _cinematicCamera.fieldOfView = Mathf.Lerp(58f, 72f, moveU);
                }

                yield return null;
            }

            ApplyElevatorOffset(0f);
            if (trunkPivot != null)
                trunkPivot.localRotation = Quaternion.identity;
            if (standClamps != null)
                standClamps.SetActive(true);
            if (snowPuffFx != null)
                snowPuffFx.Play();
            if (ChristmasAudio.Instance != null)
                ChristmasAudio.Instance.PlayLogThud();

            _isUpright = true;
            if (stateTracker != null)
                stateTracker.NotifyTrunkRaised();

            if (!useCinematicCam && localPlayer != null)
                localPlayer.AddCameraShake(0.22f);

            Vector3 heroDriftEnd = heroCamPos + new Vector3(1.0f, -0.2f, -0.2f);
            Vector3 heroLookTarget = origin + new Vector3(0f, 19.0f, 0f);

            float holdElapsed = 0f;
            while (holdElapsed < lockHoldDuration)
            {
                holdElapsed += Time.deltaTime;
                float u = Mathf.Clamp01(holdElapsed / lockHoldDuration);

                if (pitGlowLight != null)
                    pitGlowLight.intensity = Mathf.Lerp(18f, 0f, u);

                if (useCinematicCam && _cinematicCamera != null)
                {
                    float impactShake = Mathf.Exp(-holdElapsed * 5.8f) * 0.48f;
                    Vector3 pos = Vector3.Lerp(heroCamPos, heroDriftEnd, Mathf.SmoothStep(0f, 1f, u));
                    _cinematicCamera.transform.position = pos + ComputeShake(impactShake, 52f);
                    _cinematicCamera.transform.rotation = Quaternion.LookRotation(heroLookTarget - pos, Vector3.up) * ComputeShakeRotation(impactShake * 3.0f, 52f);
                }

                yield return null;
            }

            if (pitGlowLight != null)
            {
                pitGlowLight.intensity = 0f;
                pitGlowLight.enabled = false;
            }

            if (useCinematicCam && _cinematicCamera != null && _disabledPlayerCamera != null)
            {
                Vector3 fromPos = _cinematicCamera.transform.position;
                Quaternion fromRot = _cinematicCamera.transform.rotation;
                float fromFov = _cinematicCamera.fieldOfView;

                float retElapsed = 0f;
                while (retElapsed < returnDuration)
                {
                    retElapsed += Time.deltaTime;
                    float u = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(retElapsed / returnDuration));
                    SetLetterboxProgress(1f - u);
                    Vector3 targetPos = _disabledPlayerCamera.transform.position;
                    Quaternion targetRot = _disabledPlayerCamera.transform.rotation;
                    _cinematicCamera.transform.position = Vector3.Lerp(fromPos, targetPos, u);
                    _cinematicCamera.transform.rotation = Quaternion.Slerp(fromRot, targetRot, u);
                    _cinematicCamera.fieldOfView = Mathf.Lerp(fromFov, baseFov, u);
                    yield return null;
                }
            }

            RestorePlayerCameraAndControls();
            _isRising = false;
            _riseCoroutine = null;
        }

        private ElfPlayerController FindLocalPlayer()
        {
            var players = FindObjectsByType<ElfPlayerController>();
            for (int i = 0; i < players.Length; i++)
            {
                if (players[i] != null && !players[i].IsRemoteProxy && players[i].PlayerCamera != null)
                    return players[i];
            }
            return players.Length > 0 ? players[0] : null;
        }

        private void CreateCinematicCamera(Camera referenceCam)
        {
            if (_cinematicCamera != null)
                Destroy(_cinematicCamera.gameObject);

            var go = new GameObject("TreeRiseCinematicCamera");
            go.transform.position = referenceCam.transform.position;
            go.transform.rotation = referenceCam.transform.rotation;

            _cinematicCamera = go.AddComponent<Camera>();
            _cinematicCamera.fieldOfView = referenceCam.fieldOfView;
            _cinematicCamera.nearClipPlane = referenceCam.nearClipPlane;
            _cinematicCamera.farClipPlane = Mathf.Max(referenceCam.farClipPlane, 300f);
            _cinematicCamera.clearFlags = referenceCam.clearFlags;
            _cinematicCamera.backgroundColor = referenceCam.backgroundColor;
            _cinematicCamera.cullingMask = referenceCam.cullingMask;
            _cinematicCamera.allowHDR = referenceCam.allowHDR;
            _cinematicCamera.allowMSAA = referenceCam.allowMSAA;
            _cinematicCamera.depth = referenceCam.depth + 2f;

            var srcUrp = referenceCam.GetComponent<UniversalAdditionalCameraData>();
            var dstUrp = go.GetComponent<UniversalAdditionalCameraData>();
            if (dstUrp == null)
                dstUrp = go.AddComponent<UniversalAdditionalCameraData>();
            if (srcUrp != null)
            {
                dstUrp.renderPostProcessing = srcUrp.renderPostProcessing;
                dstUrp.antialiasing = srcUrp.antialiasing;
            }
            else
            {
                dstUrp.renderPostProcessing = true;
            }
        }

        private void CreateLetterboxOverlay()
        {
            DestroyLetterboxOverlay();

            _letterboxCanvasGo = new GameObject("TreeRiseLetterboxCanvas");
            var canvas = _letterboxCanvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 500;

            _letterboxTopBar = CreateLetterboxBar(_letterboxCanvasGo.transform, "LetterboxTop", new Vector2(0f, 1f), new Vector2(1f, 1f));
            _letterboxBottomBar = CreateLetterboxBar(_letterboxCanvasGo.transform, "LetterboxBottom", new Vector2(0f, 0f), new Vector2(1f, 0f));
        }

        private static RectTransform CreateLetterboxBar(Transform parent, string name, Vector2 anchorMin, Vector2 anchorMax)
        {
            var barGo = new GameObject(name);
            barGo.transform.SetParent(parent, false);
            var img = barGo.AddComponent<Image>();
            img.color = Color.black;
            img.raycastTarget = false;

            var rt = barGo.GetComponent<RectTransform>();
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            return rt;
        }

        private void SetLetterboxProgress(float progress)
        {
            float p = Mathf.Clamp01(progress);
            float h = letterboxHeightNormalized * p;

            if (_letterboxTopBar != null)
                _letterboxTopBar.anchorMin = new Vector2(0f, 1f - h);
            if (_letterboxBottomBar != null)
                _letterboxBottomBar.anchorMax = new Vector2(1f, h);
        }

        private void DestroyLetterboxOverlay()
        {
            if (_letterboxCanvasGo != null)
            {
                Destroy(_letterboxCanvasGo);
                _letterboxCanvasGo = null;
            }
            _letterboxTopBar = null;
            _letterboxBottomBar = null;
        }

        private void RestorePlayerCameraAndControls()
        {
            DestroyLetterboxOverlay();

            if (_disabledPlayerCamera != null)
            {
                _disabledPlayerCamera.enabled = true;
                _disabledPlayerCamera = null;
            }

            if (_cinematicCamera != null)
            {
                Destroy(_cinematicCamera.gameObject);
                _cinematicCamera = null;
            }

            if (_lockedPlayer != null)
            {
                _lockedPlayer.SetControlsEnabled(true);
                _lockedPlayer = null;
            }
        }

        private static float EvaluateMechanicalEase(float u)
        {
            float s = u * u * (3f - 2f * u);
            float heavy = Mathf.Pow(s, 1.15f);
            return Mathf.Clamp01(heavy);
        }

        private static Vector3 EvaluateQuadraticBezier(Vector3 p0, Vector3 p1, Vector3 p2, float t)
        {
            float inv = 1f - t;
            return inv * inv * p0 + 2f * inv * t * p1 + t * t * p2;
        }

        private static Vector3 ComputeShake(float amplitude, float frequency)
        {
            if (amplitude <= 0.0001f)
                return Vector3.zero;
            float t = Time.time * frequency;
            return new Vector3(
                Mathf.Sin(t * 1.13f) * amplitude,
                Mathf.Cos(t * 1.37f) * amplitude,
                Mathf.Sin(t * 0.89f) * amplitude * 0.5f);
        }

        private static Quaternion ComputeShakeRotation(float amplitude, float frequency)
        {
            if (amplitude <= 0.0001f)
                return Quaternion.identity;
            float t = Time.time * frequency;
            return Quaternion.Euler(
                Mathf.Sin(t * 1.41f) * amplitude * 1.4f,
                Mathf.Cos(t * 1.17f) * amplitude * 1.1f,
                Mathf.Sin(t * 1.73f) * amplitude * 2.2f);
        }

        private void OnTriggerEnter(Collider other)
        {
            if (!_isUpright || stateTracker == null)
                return;

            if (other.GetComponentInParent<ElfPlayerController>() != null)
                stateTracker.NotifyTreeBumped(0.55f);
        }
    }
}
