using UnityEngine;
using UnityEngine.XR.OpenXR.Features;
using UnityEngine.XR.OpenXR.NativeTypes;
#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.XR.OpenXR.Features;
#endif

/// <summary>
/// See-through on optical glasses (XREAL Aura). Ported from the AuraHelloWorld prototype.
///
/// OpenXR starts in the OPAQUE environment blend mode. On Aura that makes the
/// system treat the app as VR (lenses dimmed, room hidden). This switches to
/// ADDITIVE, where black is transparent; once AR Foundation's camera
/// passthrough runs the runtime may move to ALPHA_BLEND, which is also
/// see-through and is left alone.
///
/// Galaxy XR is never touched: the request is made only when
/// <see cref="XrDevice.IsOpticalSeeThrough"/>. Galaxy XR's passthrough feature
/// sets ALPHA_BLEND itself, as before.
///
/// Two ways in, so it works before the feature is ticked in the OpenXR settings:
///   - as an enabled OpenXR feature (Tools > BotXRGame > Set Up Aura Support,
///     also run by BatchBuild): reacts at session begin and on every blend change;
///   - <see cref="RequestSeeThrough"/>, called by <see cref="OpticalSeeThrough"/>
///     at startup - the blend-mode call goes straight to the OpenXR plugin and
///     needs no enabled feature.
/// </summary>
#if UNITY_EDITOR
[OpenXRFeature(
    UiName = "BotXRGame: Aura See-Through (Additive Blend)",
    BuildTargetGroups = new[] { BuildTargetGroup.Android },
    Company = "BotXRGame",
    Desc = "On optical see-through glasses (XREAL Aura), requests the ADDITIVE environment blend mode " +
           "instead of OPAQUE so the real world stays visible. Does nothing on Galaxy XR.",
    Category = FeatureCategory.Feature,
    FeatureId = FeatureId,
    Version = "1.0.0")]
#endif
public class SeeThroughFeature : OpenXRFeature
{
    public const string FeatureId = "com.swapnil.botxrgame.feature.seethrough";

    // Guards against ping-ponging if the runtime refuses ADDITIVE and falls back to OPAQUE.
    private const int MaxRequestsPerSession = 3;
    private static int requestsThisSession;

    /// <summary>Last blend mode seen, for the logs and diagnostics.</summary>
    public static XrEnvironmentBlendMode CurrentBlendMode => GetEnvironmentBlendMode();

    protected override void OnSessionBegin(ulong xrSession)
    {
        requestsThisSession = 0;
        Debug.Log("[Device] " + XrDevice.Describe() + ", blend mode at session begin " + GetEnvironmentBlendMode());
        RequestSeeThrough();
    }

    protected override void OnEnvironmentBlendModeChange(XrEnvironmentBlendMode mode)
    {
        Debug.Log("[Device] environment blend mode is now " + mode);
        if (mode == XrEnvironmentBlendMode.Additive) XrDevice.MarkOpticalSeeThrough();
        RequestSeeThrough();
    }

    /// <summary>On optical glasses only: OPAQUE -> ADDITIVE. Safe to call repeatedly.</summary>
    public static void RequestSeeThrough()
    {
        if (!XrDevice.IsOpticalSeeThrough) return;

        var current = GetEnvironmentBlendMode();
        if (current != XrEnvironmentBlendMode.Opaque || requestsThisSession >= MaxRequestsPerSession)
            return;

        requestsThisSession++;
        Debug.Log("[Device] blend mode is OPAQUE on optical glasses, requesting ADDITIVE for see-through");
        // Falls back to the runtime's preference if ADDITIVE is unsupported.
        SetEnvironmentBlendMode(XrEnvironmentBlendMode.Additive);
    }
}
