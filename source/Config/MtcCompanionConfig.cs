using System.Collections.Generic;
using Vintagestory.API.Common;

namespace MtcCompanion.Config;

/// <summary>
/// Companion runtime config, persisted at <c>ModConfig/mtccompanion.json</c>.
/// Always works via JSON; ConfigLib (when present) could add an in-game UI later.
/// </summary>
public class MtcCompanionConfig
{
    /// <summary>Master switch. When false, the companion patches MTC but re-enables nothing.</summary>
    public bool Enabled { get; set; } = true;

    /// <summary>
    /// Item codes (wildcards allowed, e.g. <c>game:tongs*</c>) to ALWAYS re-enable, even
    /// if the recipe does have a toolhead. Use to force-restore a specific tool that the
    /// auto-inverse would otherwise leave to MTC's hold-to-craft. Empty by default.
    /// </summary>
    public List<string> ForceKeep { get; set; } = new();

    /// <summary>
    /// Item codes (wildcards allowed) to LEAVE disabled even though they are headless —
    /// i.e. opt specific items back into MTC's "no grid craft" gating. Use this to keep,
    /// say, weapons gated. Empty by default. Takes precedence over everything else.
    /// </summary>
    public List<string> ForceDrop { get; set; } = new();

    /// <summary>
    /// When true, early bows (EnumTool.Bow with no toolhead) are NOT auto-re-enabled —
    /// they are left to the immersive hold-to-craft flow instead. Default FALSE until the
    /// immersive flow ships, so the auto-inverse restores them as ordinary grid crafts.
    /// </summary>
    public bool ImmersiveBow { get; set; } = false;

    /// <summary>
    /// When true, slings (EnumTool.Sling with no toolhead) are NOT auto-re-enabled — they
    /// are left to the immersive hold-to-craft flow (hold rope + cloth). Default FALSE
    /// until the immersive flow ships.
    /// </summary>
    public bool ImmersiveSling { get; set; } = false;

    /// <summary>Verbose <c>[mtccompanion:*]</c> logging. On by default during dev.</summary>
    public bool DebugLogging { get; set; } = true;

    private const string ConfigFileName = "mtccompanion.json";

    /// <summary>
    /// Loads config from disk, writing a fresh defaults file if none exists.
    /// Never throws — on any error it logs and returns safe defaults.
    /// </summary>
    public static MtcCompanionConfig Load(ICoreAPI api)
    {
        try
        {
            var loaded = api.LoadModConfig<MtcCompanionConfig>(ConfigFileName);
            if (loaded == null)
            {
                var fresh = new MtcCompanionConfig();
                api.StoreModConfig(fresh, ConfigFileName);
                MtcCompanionLogger.Info(api, "config",
                    $"created fresh config at ModConfig/{ConfigFileName} with defaults");
                return fresh;
            }

            // Re-store so any newly-added fields are written back with their defaults.
            api.StoreModConfig(loaded, ConfigFileName);
            MtcCompanionLogger.Info(api, "config",
                $"loaded config (enabled={loaded.Enabled}, forceKeep={loaded.ForceKeep.Count}, " +
                $"forceDrop={loaded.ForceDrop.Count}, immersiveBow={loaded.ImmersiveBow}, immersiveSling={loaded.ImmersiveSling})");
            return loaded;
        }
        catch (System.Exception e)
        {
            MtcCompanionLogger.Error(api, "config",
                $"failed to load ModConfig/{ConfigFileName}, using defaults: {e.Message}");
            return new MtcCompanionConfig();
        }
    }
}
