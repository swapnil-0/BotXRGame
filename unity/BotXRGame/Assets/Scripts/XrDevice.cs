using UnityEngine;

/// <summary>
/// Which headset the app is running on, so the one APK can adapt to both.
///
///   Samsung Galaxy XR - video passthrough: cameras show the room, the app is
///                       alpha-blended on top (ALPHA_BLEND).
///   XREAL Aura        - optical see-through: the lenses can only ADD light, so
///                       black is transparent and dark colours fade out
///                       (ADDITIVE, or ALPHA_BLEND once camera passthrough runs).
///
/// Detection is by Android Build.MANUFACTURER / MODEL (Unity's
/// SystemInfo.deviceModel is "MANUFACTURER MODEL"). The exact strings Aura
/// reports are not yet confirmed - the first launch logs them as a
/// <c>[Device]</c> line. If Aura is not recognised, add its string to
/// <see cref="OpticalSeeThroughMarkers"/>; <see cref="SeeThroughFeature"/> also
/// flags the device as optical if the runtime itself reports ADDITIVE.
/// </summary>
public static class XrDevice
{
    /// <summary>Lower-case substrings of deviceModel that mean optical see-through glasses.</summary>
    public static readonly string[] OpticalSeeThroughMarkers = { "xreal", "aura" };

    private static bool? optical;

    /// <summary>"MANUFACTURER MODEL", as Android reports it.</summary>
    public static string Model => SystemInfo.deviceModel ?? "";

    /// <summary>True on optical see-through glasses (XREAL Aura).</summary>
    public static bool IsOpticalSeeThrough
    {
        get
        {
            if (optical == null)
            {
                string m = Model.ToLowerInvariant();
                bool hit = false;
                foreach (var marker in OpticalSeeThroughMarkers)
                    if (m.Contains(marker)) { hit = true; break; }
                optical = hit;
            }
            return optical.Value;
        }
    }

    /// <summary>The runtime reported an additive display: it is optical see-through whatever its name.</summary>
    public static void MarkOpticalSeeThrough()
    {
        if (optical == true) return;
        optical = true;
        Debug.Log("[Device] runtime reports ADDITIVE blend - treating '" + Model + "' as optical see-through");
    }

    public static string Describe() =>
        string.Format("'{0}' -> {1}", Model, IsOpticalSeeThrough ? "optical see-through (Aura profile)" : "video passthrough (Galaxy XR profile)");
}
