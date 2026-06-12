using Vintagestory.API.Common;

namespace MtcCompanion;

/// <summary>
/// Structured logging for the MTC Companion. Every line is prefixed
/// <c>[mtccompanion:&lt;component&gt;]</c> so it greps cleanly out of
/// client-main.log / server-main.log. Debug lines are gated behind the
/// config <c>DebugLogging</c> flag (on by default per Almanac principle 6).
/// </summary>
public static class MtcCompanionLogger
{
    private const string Prefix = "mtccompanion";

    /// <summary>Set from config at load. When false, <see cref="Debug"/> is suppressed.</summary>
    public static bool DebugEnabled = true;

    public static void Info(ICoreAPI api, string component, string message)
        => api.Logger.Notification($"[{Prefix}:{component}] {message}");

    public static void Debug(ICoreAPI api, string component, string message)
    {
        if (DebugEnabled) api.Logger.Notification($"[{Prefix}:{component}] {message}");
    }

    public static void Warn(ICoreAPI api, string component, string message)
        => api.Logger.Warning($"[{Prefix}:{component}] {message}");

    public static void Error(ICoreAPI api, string component, string message)
        => api.Logger.Error($"[{Prefix}:{component}] {message}");
}
