using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.Server;
using MtcCompanion.Config;

namespace MtcCompanion;

/// <summary>
/// Entry point for the Manual Tool Crafting Companion. Loads config, applies the loose
/// Harmony postfixes to MTC's removal methods, and captures the per-side API so the
/// postfixes can run the re-enable pass (<see cref="RecipeRestorer"/>).
///
/// ExecuteOrder is set after MTC (2.0) for tidiness; correctness does not depend on it,
/// since the postfixes fire whenever MTC's methods run regardless of Start order.
/// </summary>
public sealed class ManualToolCraftingCompanionModSystem : ModSystem
{
    /// <summary>Captured in StartServerSide; read by the server Harmony postfix.</summary>
    public static ICoreServerAPI? ServerApi;

    /// <summary>Captured in StartClientSide; read by the client Harmony postfix.</summary>
    public static ICoreClientAPI? ClientApi;

    public MtcCompanionConfig Config { get; private set; } = new();

    // Run BEFORE MTC (ExecuteOrder 2.0): our AssetsLoaded must build the toolhead set
    // before MTC's AssetsLoaded removal fires our server postfix.
    public override double ExecuteOrder() => 1.0;

    public override void StartPre(ICoreAPI api)
    {
        Config = MtcCompanionConfig.Load(api);
        MtcCompanionLogger.DebugEnabled = Config.DebugLogging;
        RecipeRestorer.Config = Config;
    }

    public override void Start(ICoreAPI api)
    {
        base.Start(api);

        // Capture the per-side API HERE, not in StartServerSide/StartClientSide — those run
        // AFTER AssetsLoaded, so the server re-enable (which fires during MTC's AssetsLoaded)
        // would otherwise see a null API and silently no-op.
        if (api.Side == EnumAppSide.Server) ServerApi = api as ICoreServerAPI;
        else ClientApi = api as ICoreClientAPI;

        // Patch in Start: MTC's assembly is loaded before any ModSystem.Start, so the
        // types resolve here regardless of load order.
        MtcPatches.Apply(api);
    }

    public override void AssetsLoaded(ICoreAPI api)
    {
        base.AssetsLoaded(api);
        // Build the toolhead set NOW, while itemtypes assets are live. VS purges them
        // before LevelFinalize (where the client re-enable runs), so this is the only
        // reliable window. Runs before MTC's removal because our ExecuteOrder is lower.
        RecipeRestorer.BuildHeadSet(api);
    }

    public override void StartServerSide(ICoreServerAPI sapi)
    {
        base.StartServerSide(sapi);
        ServerApi = sapi; // redundant safety; already captured in Start
        MtcCompanionLogger.Info(sapi, "init", $"server ready (v{Mod.Info.Version}).");
    }

    public override void StartClientSide(ICoreClientAPI capi)
    {
        base.StartClientSide(capi);
        ClientApi = capi; // redundant safety; already captured in Start
        MtcCompanionLogger.Info(capi, "init", $"client ready (v{Mod.Info.Version}).");
    }

    public override void Dispose()
    {
        MtcPatches.Dispose();
        RecipeRestorer.Reset();
        ServerApi = null;
        ClientApi = null;
        base.Dispose();
    }
}
