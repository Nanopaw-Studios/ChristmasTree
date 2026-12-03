using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace ChristmasTree
{
    public class FinaleController : MonoBehaviour
    {
        [SerializeField] private TreeStateTracker treeState;
        [SerializeField] private Transform leverPivot;
        [SerializeField] private Camera mainCamera;
        [SerializeField] private ElfPlayerController playerController;
        [SerializeField] private PlayerGrabber playerGrabber;
        [SerializeField] private PrototypeHUD hud;
        [SerializeField] private ParticleSystem snowfallParticles;
        [SerializeField] private GlowableVisual[] environmentGlowables;
        [SerializeField] private Light[] treeLights;

        private bool _isRunning;
        public bool IsRunning => _isRunning;

        public void Configure(
            TreeStateTracker tracker,
            Transform lever,
            Camera cam,
            ElfPlayerController player,
            PlayerGrabber grabber,
            PrototypeHUD hudRef,
            ParticleSystem snowFx,
            GlowableVisual[] envGlows,
            Light[] lights)
        {
            treeState = tracker;
            leverPivot = lever;
            mainCamera = cam;
            playerController = player;
            playerGrabber = grabber;
            hud = hudRef;
            snowfallParticles = snowFx;
            environmentGlowables = envGlows;
            treeLights = lights;
        }

        public void BindLocalPlayer(Camera cam, ElfPlayerController controller, PlayerGrabber grabber)
        {
            mainCamera = cam;
            playerController = controller;
            playerGrabber = grabber;
        }

        private void Awake()
        {
            if (treeLights != null)
            {
                for (int i = 0; i < treeLights.Length; i++)
                {
                    if (treeLights[i] != null)
                    {
                        treeLights[i].intensity = 0f;
                        treeLights[i].enabled = false;
                    }
                }
            }
        }

        public void TriggerFinale()
        {
            if (_isRunning)
                return;
            StartCoroutine(FinaleSequence());
        }

        private IEnumerator FinaleSequence()
        {
            _isRunning = true;
            if (treeState != null)
                treeState.SetFinaleState(true, treeState.HasFinaleCompleted);

            if (playerGrabber != null)
                playerGrabber.DropHeldIfAny();
            if (playerController != null)
                playerController.SetControlsEnabled(false);

            if (ChristmasAudio.Instance != null)
                ChristmasAudio.Instance.PlaySwitchClunk();

            if (leverPivot != null)
                StartCoroutine(AnimateLever(Quaternion.Euler(-38f, 0f, 0f), Quaternion.Euler(38f, 0f, 0f), 0.35f));

            Transform camTransform = mainCamera != null ? mainCamera.transform : null;
            Transform originalParent = camTransform != null ? camTransform.parent : null;
            Vector3 heroPos = new Vector3(-36f, 28f, -58f);
            Vector3 lookTarget = new Vector3(0f, 26f, 0f);
            Quaternion heroRot = Quaternion.LookRotation(lookTarget - heroPos, Vector3.up);

            if (camTransform != null)
            {
                Vector3 startPos = camTransform.position;
                Quaternion startRot = camTransform.rotation;
                camTransform.SetParent(null, true);
                StartCoroutine(MoveCameraSmooth(camTransform, startPos, startRot, heroPos, heroRot, 2.2f));
            }

            yield return new WaitForSeconds(0.4f);

            List<GlowableVisual> treeGlows = treeState != null
                ? treeState.GetTreeGlowablesSortedByHeight()
                : new List<GlowableVisual>();

            float rippleDuration = 5.1f;
            float minY = 0.6f;
            float maxY = 5.4f;
            if (treeGlows.Count > 0)
            {
                minY = treeGlows[0].transform.position.y;
                maxY = Mathf.Max(minY + 0.5f, treeGlows[treeGlows.Count - 1].transform.position.y);
            }

            if (environmentGlowables != null)
            {
                for (int i = 0; i < environmentGlowables.Length; i++)
                {
                    if (environmentGlowables[i] != null)
                        environmentGlowables[i].SetGlow(1f);
                }
            }

            StartCoroutine(FadeTreeLights(0f, 28f, 4.8f));

            int nextIdx = 0;
            float lastChimeTime = -1f;
            float rippleStart = Time.time;

            while (Time.time - rippleStart < rippleDuration)
            {
                float progress = (Time.time - rippleStart) / rippleDuration;
                float currentY = Mathf.Lerp(minY - 0.1f, maxY + 0.2f, progress);

                while (nextIdx < treeGlows.Count && treeGlows[nextIdx].transform.position.y <= currentY)
                {
                    GlowableVisual gv = treeGlows[nextIdx];
                    if (gv != null)
                    {
                        gv.SetGlow(1f);
                        if (Time.time - lastChimeTime > 0.16f && ChristmasAudio.Instance != null)
                        {
                            lastChimeTime = Time.time;
                            float normH = Mathf.InverseLerp(minY, maxY, gv.transform.position.y);
                            ChristmasAudio.Instance.PlayRippleChime(normH);
                        }
                    }
                    nextIdx++;
                }
                yield return null;
            }

            while (nextIdx < treeGlows.Count)
            {
                if (treeGlows[nextIdx] != null)
                    treeGlows[nextIdx].SetGlow(1f);
                nextIdx++;
            }

            GlowableVisual starGlow = treeState != null ? treeState.GetStarGlowable() : null;
            if (starGlow != null)
            {
                starGlow.SetGlow(1f);
                var starBurst = starGlow.GetComponentInChildren<ParticleSystem>(true);
                if (starBurst != null)
                    starBurst.Play();
            }

            if (ChristmasAudio.Instance != null)
                ChristmasAudio.Instance.PlayStarIgnite();

            yield return new WaitForSeconds(0.6f);

            if (MusicManager.Instance == null || !MusicManager.Instance.PlayEndingMusic())
            {
                if (ChristmasAudio.Instance != null)
                    ChristmasAudio.Instance.PlayFinaleMusic();
            }

            if (snowfallParticles != null)
            {
                var emission = snowfallParticles.emission;
                emission.rateOverTime = 260f;
            }

            if (hud != null)
                hud.SetFinaleBannerVisible(true);

            yield return new WaitForSeconds(7.3f);

            if (hud != null)
                hud.SetFinaleBannerVisible(false);

            if (camTransform != null && originalParent != null)
            {
                Vector3 curPos = camTransform.position;
                Quaternion curRot = camTransform.rotation;
                Vector3 targetPos = originalParent.position;
                Quaternion targetRot = originalParent.rotation;
                yield return StartCoroutine(MoveCameraSmooth(camTransform, curPos, curRot, targetPos, targetRot, 1.5f));
                camTransform.SetParent(originalParent, false);
                camTransform.localPosition = Vector3.zero;
                camTransform.localRotation = Quaternion.identity;
            }
            else
            {
                yield return new WaitForSeconds(1.5f);
            }

            if (treeState != null)
                treeState.SetFinaleState(false, true);

            if (playerController != null)
                playerController.SetControlsEnabled(true);

            _isRunning = false;
        }

        private IEnumerator AnimateLever(Quaternion from, Quaternion to, float duration)
        {
            float t = 0f;
            while (t < duration && leverPivot != null)
            {
                t += Time.deltaTime;
                leverPivot.localRotation = Quaternion.Slerp(from, to, Mathf.SmoothStep(0f, 1f, t / duration));
                yield return null;
            }
            if (leverPivot != null)
                leverPivot.localRotation = to;
        }

        private IEnumerator MoveCameraSmooth(Transform cam, Vector3 fromPos, Quaternion fromRot, Vector3 toPos, Quaternion toRot, float duration)
        {
            float t = 0f;
            while (t < duration && cam != null)
            {
                t += Time.deltaTime;
                float u = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / duration));
                cam.position = Vector3.Lerp(fromPos, toPos, u);
                cam.rotation = Quaternion.Slerp(fromRot, toRot, u);
                yield return null;
            }
            if (cam != null)
            {
                cam.position = toPos;
                cam.rotation = toRot;
            }
        }

        private IEnumerator FadeTreeLights(float from, float to, float duration)
        {
            if (treeLights == null)
                yield break;

            for (int i = 0; i < treeLights.Length; i++)
            {
                if (treeLights[i] != null)
                    treeLights[i].enabled = true;
            }

            float t = 0f;
            while (t < duration)
            {
                t += Time.deltaTime;
                float val = Mathf.Lerp(from, to, Mathf.SmoothStep(0f, 1f, t / duration));
                for (int i = 0; i < treeLights.Length; i++)
                {
                    if (treeLights[i] != null)
                        treeLights[i].intensity = val;
                }
                yield return null;
            }
        }
    }
}
