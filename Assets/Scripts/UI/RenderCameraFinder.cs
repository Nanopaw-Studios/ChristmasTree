using UnityEngine;

public class RenderCameraFinder : MonoBehaviour
{
    private Camera cam;
    private Canvas canvas;

    void Start()
    {
        canvas = this.GetComponent<Canvas>();
    }

    void Update()
    {
        if(cam == null)
        {
            cam = Camera.main;
        }
        if(cam != null && canvas != null)
        {
            canvas.worldCamera = cam;
        }
    }
}
