using UnityEditor;
using UnityEditor.XR.OpenXR.Features;
using UnityEngine;
using UnityEngine.XR.OpenXR;

/// <summary>
/// Tools > BotXRGame > Set Up Aura Support.
///
/// Ticks <see cref="SeeThroughFeature"/> in the Android OpenXR settings, so on
/// XREAL Aura the blend mode is switched to see-through at session begin and on
/// every blend-mode change. Changes nothing else, and the feature itself does
/// nothing on Galaxy XR. Safe to re-run; BatchBuild.SetUp runs it.
///
/// Everything else Aura needs is in self-installing runtime code
/// (<see cref="OpticalSeeThrough"/>), so it is in the APK even if this was never run.
/// </summary>
public static class AuraSupportSetup
{
    [MenuItem("Tools/BotXRGame/Set Up Aura Support", false, 48)]
    public static void SetUp()
    {
        FeatureHelpers.RefreshFeatures(BuildTargetGroup.Android);
        var feature = FeatureHelpers.GetFeatureWithIdForBuildTarget(BuildTargetGroup.Android, SeeThroughFeature.FeatureId);
        string msg;
        if (feature == null)
        {
            msg = "Aura See-Through feature not found in the Android OpenXR settings. " +
                  "Let Unity finish compiling, then run this again.";
            Debug.LogWarning("[AuraSetup] " + msg);
        }
        else if (feature.enabled)
        {
            msg = "Aura See-Through feature already enabled for Android.";
            Debug.Log("[AuraSetup] " + msg);
        }
        else
        {
            feature.enabled = true;
            EditorUtility.SetDirty(feature);
            var settings = OpenXRSettings.GetSettingsForBuildTargetGroup(BuildTargetGroup.Android);
            if (settings != null) EditorUtility.SetDirty(settings);
            AssetDatabase.SaveAssets();
            msg = "Aura See-Through feature enabled for Android (Project Settings > XR Plug-in Management > OpenXR).";
            Debug.Log("[AuraSetup] " + msg);
        }

        if (!Application.isBatchMode)
            EditorUtility.DisplayDialog("BotXRGame - Aura Support", msg, "OK");
    }
}
