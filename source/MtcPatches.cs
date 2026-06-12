using System.Reflection;
using HarmonyLib;
using Vintagestory.API.Common;

namespace MtcCompanion;

/// <summary>
/// Loose Harmony binding to ManualToolCrafting. We never reference MTC types at compile
/// time — they're found by name at runtime, so a missing/renamed MTC degrades to a single
/// warning and a clean no-op rather than a crash.
///
/// Two postfixes mirror MTC's two removal entry points (decompiler-verified, MTC 2.1.0):
///   - <c>manualtoolcrafting.RecipeRemover.RemoveToolOutputGridRecipes</c> (server, AssetsLoaded)
///   - <c>manualtoolcrafting.RecipeRemoverClient.DisableToolOutputGridRecipes</c> (client, LevelFinalize + on config sync)
/// Each fires our re-enable right after MTC disables, so we always win the client tug-of-war.
/// </summary>
public static class MtcPatches
{
    public const string HarmonyId = "venah.mtccompanion";

    private static Harmony? harmony;

    public static void Apply(ICoreAPI api)
    {
        var removerType = AccessTools.TypeByName("manualtoolcrafting.RecipeRemover");
        var clientType = AccessTools.TypeByName("manualtoolcrafting.RecipeRemoverClient");

        if (removerType == null && clientType == null)
        {
            MtcCompanionLogger.Warn(api, "patch",
                "ManualToolCrafting not found — companion will no-op. Is the mod installed and loaded?");
            return;
        }

        harmony = new Harmony(HarmonyId);
        int patched = 0;

        var serverM = removerType == null ? null
            : AccessTools.Method(removerType, "RemoveToolOutputGridRecipes");
        if (serverM != null)
        {
            harmony.Patch(serverM, postfix: PostfixOf(nameof(ServerPostfix)));
            patched++;
        }
        else if (removerType != null)
        {
            MtcCompanionLogger.Warn(api, "patch",
                "RecipeRemover found but RemoveToolOutputGridRecipes is missing — MTC internals changed? Server re-enable disabled.");
        }

        var clientM = clientType == null ? null
            : AccessTools.Method(clientType, "DisableToolOutputGridRecipes");
        if (clientM != null)
        {
            harmony.Patch(clientM, postfix: PostfixOf(nameof(ClientPostfix)));
            patched++;
        }
        else if (clientType != null)
        {
            MtcCompanionLogger.Warn(api, "patch",
                "RecipeRemoverClient found but DisableToolOutputGridRecipes is missing — MTC internals changed? Client (handbook) re-enable disabled.");
        }

        MtcCompanionLogger.Info(api, "patch",
            $"applied {patched} Harmony postfix(es) to ManualToolCrafting.");
    }

    private static HarmonyMethod PostfixOf(string name)
        => new(typeof(MtcPatches).GetMethod(name, BindingFlags.Static | BindingFlags.NonPublic)!);

    // Server: instance method on RecipeRemover (operates on its own sapi.World). We use the
    // ModSystem's captured server API — set in StartServerSide, well before AssetsLoaded.
    private static void ServerPostfix()
    {
        var api = ManualToolCraftingCompanionModSystem.ServerApi;
        if (api != null) RecipeRestorer.ReEnable(api);
    }

    // Client: static method that strips recipes for handbook display. Captured client API
    // is set in StartClientSide, before LevelFinalize.
    private static void ClientPostfix()
    {
        var api = ManualToolCraftingCompanionModSystem.ClientApi;
        if (api != null) RecipeRestorer.ReEnable(api);
    }

    public static void Dispose()
    {
        harmony?.UnpatchAll(HarmonyId);
        harmony = null;
    }
}
