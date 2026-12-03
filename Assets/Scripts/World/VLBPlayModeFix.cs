using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using VLB;

namespace ChristmasTree
{
    public class VLBPlayModeFix : MonoBehaviour
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Init()
        {
            var go = new GameObject("VLBPlayModeFix");
            DontDestroyOnLoad(go);
            go.AddComponent<VLBPlayModeFix>();
        }

        private void OnEnable()
        {
            SceneManager.sceneLoaded += OnSceneLoaded;
            StartCoroutine(RefreshBeamsNextFrame());
        }

        private void OnDisable()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
        }

        private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            StartCoroutine(RefreshBeamsNextFrame());
        }

        private IEnumerator RefreshBeamsNextFrame()
        {
            yield return null;
            ToggleAllBeams();
            yield return new WaitForSeconds(0.25f);
            ToggleAllBeams();
        }

        private static void ToggleAllBeams()
        {
            var beams = FindObjectsByType<VolumetricLightBeamHD>();
            for (int i = 0; i < beams.Length; i++)
            {
                if (beams[i] != null && beams[i].gameObject.activeInHierarchy)
                {
                    GameObject go = beams[i].gameObject;
                    go.SetActive(false);
                    go.SetActive(true);
                }
            }
        }
    }
}
