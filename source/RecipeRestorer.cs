using System.Collections.Generic;
using Vintagestory.API.Common;
using MtcCompanion.Config;

namespace MtcCompanion;

/// <summary>
/// The auto-inverse. Runs immediately after MTC disables tool grid recipes (via the
/// Harmony postfixes in <see cref="MtcPatches"/>) and re-enables exactly the recipes
/// MTC over-removed: tool-tagged item outputs whose recipe consumes NO toolhead, so
/// MTC's hold-to-craft can never rebuild them.
///
/// MTC's removal rule (decompiler-verified, MTC 2.1.0):
///   output is ItemClass.Item AND collectible.Tool.HasValue  ->  recipe disabled.
/// Recovery requires holding a toolhead (an item under <c>itemtypes/toolhead/</c>).
/// So: disabled + tool + Item + no-toolhead-ingredient  ->  permanently broken  ->  we restore it.
/// Recipes WITH a toolhead are left disabled (MTC's premise: make real tools deliberately).
///
/// Idempotent: only ever flips <c>Enabled == false</c> recipes, so repeated passes
/// (MTC re-disables on the client after config sync) converge without thrash.
/// </summary>
public static class RecipeRestorer
{
    // Toolhead base-code first-segments, resolved from itemtypes/toolhead/ assets. Shared
    // across sides: the client can't query itemtypes at its re-enable time (LevelFinalize,
    // post-purge) and even its AssetsLoaded returns nothing, but the server resolves them
    // fine. In singleplayer (same process) the client reuses the server's set. Only ever
    // overwritten with a NON-empty result, so an empty client build can't clobber it.
    private static HashSet<string>? headSegs;
    // Emit the full re-enabled-code list only once per side; later passes log counts only.
    private static bool reportedServer;
    private static bool reportedClient;

    public static MtcCompanionConfig Config = new();

    /// <summary>
    /// Build and cache the toolhead set for this side. MUST be called during AssetsLoaded,
    /// while itemtypes assets are still in memory — VS purges them before LevelFinalize,
    /// where the client re-enable runs, so a lazy query there returns nothing.
    /// </summary>
    public static void BuildHeadSet(ICoreAPI api) => EnsureHeadSet(api);

    /// <summary>Re-enable the headless tool recipes MTC disabled, on this api's side.</summary>
    public static void ReEnable(ICoreAPI api)
    {
        if (!Config.Enabled) return;

        var world = api.World;
        var recipes = world?.GridRecipes;
        if (recipes == null || recipes.Count == 0) return;

        bool client = api.Side == EnumAppSide.Client;
        var heads = EnsureHeadSet(api);

        // Fail safe: if we couldn't resolve ANY toolheads, every tool recipe would look
        // "headless" and we'd wrongly restore axes/picks/knives too. Do nothing instead.
        if (heads.Count == 0)
        {
            MtcCompanionLogger.Warn(api, "restore",
                $"{api.Side}: resolved 0 toolheads — skipping re-enable to avoid restoring real toolhead tools. " +
                "Report this: the itemtypes/toolhead asset query returned nothing.");
            return;
        }

        int disabledTool = 0, reEnabled = 0;
        var restoredCodes = new HashSet<string>();   // deduped (recipe variants collapse)

        foreach (var r in recipes)
        {
            if (r == null || r.Enabled) continue;                 // only consider what MTC disabled

            var outStack = r.Output?.ResolvedItemStack;
            var oc = outStack?.Collectible;
            if (oc == null) continue;
            if (oc.ItemClass != EnumItemClass.Item) continue;     // MTC only removes ItemClass.Item
            if (!oc.Tool.HasValue) continue;                       // and only tool-tagged outputs

            disabledTool++;
            var code = oc.Code;
            if (code == null) continue;
            string codeStr = code.ToString();

            // ForceDrop wins outright: leave it disabled.
            if (MatchesAny(Config.ForceDrop, codeStr)) continue;

            bool restore;
            if (MatchesAny(Config.ForceKeep, codeStr))
            {
                restore = true;                                    // force-restore even if it has a head
            }
            else if (Config.ImmersiveBow && oc.Tool == EnumTool.Bow)
            {
                restore = false;                                   // leave to immersive flow (when shipped)
            }
            else if (Config.ImmersiveSling && oc.Tool == EnumTool.Sling)
            {
                restore = false;
            }
            else
            {
                restore = !RecipeHasToolhead(r, heads);             // the auto-inverse core
            }

            if (restore)
            {
                r.Enabled = true;
                r.ShowInCreatedBy = true;
                reEnabled++;
                restoredCodes.Add(codeStr);
            }
        }

        bool firstReport = client ? !reportedClient : !reportedServer;
        if (reEnabled > 0 || firstReport)
        {
            MtcCompanionLogger.Info(api, "restore",
                $"{api.Side}: MTC had {disabledTool} headless/headed tool recipe(s) disabled; " +
                $"re-enabled {reEnabled} headless tool recipe(s).");

            if (firstReport && restoredCodes.Count > 0)
            {
                var sorted = new List<string>(restoredCodes);
                sorted.Sort();
                MtcCompanionLogger.Info(api, "restore",
                    $"restored outputs ({sorted.Count} unique): {string.Join(", ", sorted)}");
                if (client) reportedClient = true; else reportedServer = true;
            }
        }
    }

    /// <summary>
    /// True if any resolved ingredient of the recipe is a registered toolhead. Uses MTC's
    /// own match: an ingredient is a toolhead if its code equals a toolhead base code or
    /// starts with <c>baseCode-</c> (so <c>axehead-flint-…</c> and <c>hiddenblade-head-iron</c>
    /// both match their bases).
    /// </summary>
    private static bool RecipeHasToolhead(GridRecipe r, HashSet<string> heads)
    {
        var ings = r.ResolvedIngredients;
        if (ings == null) return false;
        foreach (var ing in ings)
        {
            var ic = ing?.ResolvedItemStack?.Collectible?.Code;
            if (ic == null) continue;
            string path = ic.Path.ToLowerInvariant();
            foreach (var b in heads)
            {
                if (path.Length >= b.Length && path.StartsWith(b)
                    && (path.Length == b.Length || path[b.Length] == '-'))
                    return true;
            }
        }
        return false;
    }

    /// <summary>
    /// Build the toolhead set the same way MTC does — from item assets under
    /// <c>itemtypes/toolhead/</c>, keyed by the first segment of the file's base code
    /// (so <c>bowstave-long-dry</c> matches the <c>bowstave</c> toolhead). Shared across
    /// sides and only overwritten with a non-empty result, so the side that can resolve it
    /// (the server) populates it for the side that can't (the client).
    /// </summary>
    private static HashSet<string> EnsureHeadSet(ICoreAPI api)
    {
        if (headSegs != null && headSegs.Count > 0) return headSegs;

        var set = new HashSet<string>();
        try
        {
            // Mirror MTC's own toolhead query exactly: GetManyInCategory with loadAsset:true.
            // (loadAsset:false returned an empty list in testing.) Category is a separate arg —
            // GetMany("itemtypes/toolhead") matches nothing because paths are keyed within category.
            var assets = api.Assets.GetManyInCategory("itemtypes", "toolhead", null, true);
            if (assets == null || assets.Count == 0)
            {
                // Fallback: path-prefix query, then a broad scan filtered to toolhead paths.
                assets = api.Assets.GetMany("itemtypes/toolhead", null, true);
                if (assets == null || assets.Count == 0)
                {
                    assets = new System.Collections.Generic.List<IAsset>();
                    foreach (var a in api.Assets.GetManyInCategory("itemtypes", "", null, false))
                        if (a.Location.Path.Contains("toolhead/")) assets.Add(a);
                }
            }
            foreach (var a in assets)
            {
                // Prefer the asset's declared "code" (the real item base code, e.g.
                // hiddenblade-head) over the filename (hiddenbladehead) — they can differ
                // in hyphenation, which would break the prefix match against ingredients.
                string? baseCode = null;
                try
                {
                    var m = System.Text.RegularExpressions.Regex.Match(
                        a.ToText(), "\"?code\"?\\s*:\\s*\"([^\"]+)\"");
                    if (m.Success) baseCode = m.Groups[1].Value;
                }
                catch { /* loadAsset:false entries (broad-scan fallback) have no text */ }

                if (string.IsNullOrEmpty(baseCode))
                {
                    string path = a.Location.Path;                  // itemtypes/toolhead/axehead.json
                    int slash = path.LastIndexOf('/');
                    string file = slash >= 0 ? path.Substring(slash + 1) : path;
                    if (file.EndsWith(".json")) file = file.Substring(0, file.Length - 5);
                    baseCode = file;
                }

                if (!string.IsNullOrEmpty(baseCode)) set.Add(baseCode.ToLowerInvariant());
            }
        }
        catch (System.Exception e)
        {
            MtcCompanionLogger.Warn(api, "restore",
                $"could not enumerate itemtypes/toolhead assets ({e.Message}); " +
                "no recipe will be treated as having a toolhead this pass.");
        }

        MtcCompanionLogger.Debug(api, "restore",
            $"{api.Side}: resolved {set.Count} toolhead base code(s): {string.Join(", ", set)}");

        // Only cache a good (non-empty) result, so an empty client build never clobbers
        // the server's populated set. The other side reuses it (shared static).
        if (set.Count > 0) headSegs = set;
        return headSegs ?? set;
    }

    /// <summary>
    /// Wildcard match for ForceKeep/ForceDrop entries against an item code string.
    /// Supports a trailing <c>*</c> (prefix match) and exact match. If the pattern has
    /// no domain (<c>:</c>), the code's domain is ignored so <c>tongs*</c> matches
    /// <c>game:tongs</c>.
    /// </summary>
    private static bool MatchesAny(List<string> patterns, string codeStr)
    {
        if (patterns == null || patterns.Count == 0) return false;
        string codeNoDomain = StripDomain(codeStr);
        foreach (var raw in patterns)
        {
            if (string.IsNullOrWhiteSpace(raw)) continue;
            string pat = raw.Trim();
            bool patHasDomain = pat.Contains(':');
            string target = patHasDomain ? codeStr : codeNoDomain;
            string p = patHasDomain ? pat : StripDomain(pat);

            if (p.EndsWith("*"))
            {
                string prefix = p.Substring(0, p.Length - 1);
                if (target.StartsWith(prefix, System.StringComparison.OrdinalIgnoreCase)) return true;
            }
            else if (string.Equals(target, p, System.StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }
        return false;
    }

    private static string StripDomain(string s)
    {
        int colon = s.IndexOf(':');
        return colon >= 0 ? s.Substring(colon + 1) : s;
    }

    /// <summary>Reset cached state (called on dispose so a reload rebuilds cleanly).</summary>
    public static void Reset()
    {
        headSegs = null;
        reportedServer = false;
        reportedClient = false;
    }
}
