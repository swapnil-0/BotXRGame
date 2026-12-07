using UnityEngine;
#if UNITY_ANDROID && !UNITY_EDITOR
using UnityEngine.Android;
#endif

/// <summary>
/// Asks for android.permission.HAND_TRACKING at launch. Self-installing.
///
/// The manifest declares it, but on Android XR it is a runtime permission: until
/// the user accepts, the runtime sends no hand data (isTracked 0, aim pose at the
/// origin), so the menu ray hangs from the floor and pinch never clicks. Nothing
/// else in the app asked for it - first seen on XREAL Aura, 2026-12-07, where
/// dumpsys showed HAND_TRACKING granted=false. Harmless when already granted.
/// </summary>
public static class StartupPermissions
{
    public const string HandTracking = "android.permission.HAND_TRACKING";

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Request()
    {
#if UNITY_ANDROID && !UNITY_EDITOR
        if (Permission.HasUserAuthorizedPermission(HandTracking))
        {
            Debug.Log("[Perm] hand tracking already granted");
            return;
        }
        var cb = new PermissionCallbacks();
        cb.PermissionGranted += p => Debug.Log("[Perm] " + p + " granted");
        cb.PermissionDenied += p => Debug.LogWarning("[Perm] " + p +
            " DENIED - hands will not work; enable it for BotXRGame in Settings > Apps > Permissions");
        Debug.Log("[Perm] asking for hand tracking - accept the prompt in the headset");
        Permission.RequestUserPermission(HandTracking, cb);
#endif
    }
}
