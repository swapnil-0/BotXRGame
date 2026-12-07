using System.Collections;
using UnityEngine;
using UnityEngine.XR.OpenXR.Features.Android;

/// <summary>
/// Makes the same app work on optical see-through glasses (XREAL Aura).
/// Self-installing (no scene object, no wiring); on Galaxy XR it only logs the
/// device line and does nothing else.
///
/// On optical glasses:
///   1. Asks for see-through blending (<see cref="SeeThroughFeature.RequestSeeThrough"/>).
///   2. Clears every camera to transparent BLACK. The scene's Main Camera
///      clears to a blue at alpha 0: invisible over Galaxy XR's alpha-blended
///      passthrough, but an additive display adds that blue to the whole view.
///   3. Turns lens dimming off so the room is as bright as possible (retried,
///      because the request fails while the session is still starting, and again
///      whenever the app regains focus).
/// </summary>
public class OpticalSeeThrough : MonoBehaviour
{
    [Range(0f, 1f)] public float dimmingLevel = 0f;
    public int attempts = 10;
    public float retryInterval = 0.5f;

    private Coroutine routine;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Install()
    {
        Debug.Log("[Device] " + XrDevice.Describe());
        if (FindAnyObjectByType<OpticalSeeThrough>(FindObjectsInactive.Include) != null) return;
        var go = new GameObject("OpticalSeeThrough");
        DontDestroyOnLoad(go);
        go.AddComponent<OpticalSeeThrough>();
    }

    void OnEnable() => Restart();

    void OnApplicationFocus(bool hasFocus)
    {
        if (hasFocus) Restart();
    }

    void Restart()
    {
        if (routine != null) StopCoroutine(routine);
        routine = StartCoroutine(Apply());
    }

    IEnumerator Apply()
    {
        // Wait a frame: the XR session and Camera.main are set up after scene load.
        yield return null;
        if (!XrDevice.IsOpticalSeeThrough) yield break;

        SeeThroughFeature.RequestSeeThrough();
        ClearCamerasToTransparentBlack();

        for (int i = 0; i < attempts; i++)
        {
            var status = ARCameraFeature.TryRequestGlobalDimmingLevel(dimmingLevel);
            if (!status.IsError())
            {
                Debug.Log("[Device] lens dimming set to " + dimmingLevel);
                yield break;
            }
            yield return new WaitForSeconds(retryInterval);
            // The runtime may still be OPAQUE on the first frames; ask again.
            SeeThroughFeature.RequestSeeThrough();
        }
        Debug.Log("[Device] lens dimming request not accepted (device may not support it)");
    }

    static void ClearCamerasToTransparentBlack()
    {
        foreach (var cam in Camera.allCameras)
        {
            if (cam.targetTexture != null) continue;          // offscreen/diagnostic cameras
            if (cam.clearFlags == CameraClearFlags.Skybox) cam.clearFlags = CameraClearFlags.SolidColor;
            if (cam.clearFlags != CameraClearFlags.SolidColor) continue;
            cam.backgroundColor = Color.clear;                  // black, alpha 0 = see-through
            Debug.Log("[Device] camera '" + cam.name + "' clears to transparent black");
        }
    }

    void Update()
    {
        // Experiences can enable cameras later; keep them see-through. Cheap: a few cameras.
        if (XrDevice.IsOpticalSeeThrough && Time.frameCount % 60 == 0)
            foreach (var cam in Camera.allCameras)
                if (cam.targetTexture == null && cam.clearFlags == CameraClearFlags.SolidColor
                    && cam.backgroundColor != Color.clear)
                    cam.backgroundColor = Color.clear;
    }
}
