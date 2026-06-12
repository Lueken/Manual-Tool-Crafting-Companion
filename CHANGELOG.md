# Changelog

All notable changes to the Manual Tool Crafting Companion.

## 0.1.0 — 2026-06-12

First release.

### Added
- **Auto-inverse recipe restoration.** Runs right after Manual Tool Crafting's remover (Harmony postfix on both `RecipeRemover.RemoveToolOutputGridRecipes` and `RecipeRemoverClient.DisableToolOutputGridRecipes`) and re-enables every grid recipe MTC over-removed: tool-tagged item outputs whose recipe has no toolhead ingredient. Tools that have a toolhead are left as hold-to-craft only, so MTC's intent is preserved.
  - Verified against a 200-mod pack: restored 75 recipes across the headless-tool families (wooden tongs, slings, early bows, the entire walking-stick mod, mod-added metal-tool grid recipes, and more) while correctly leaving axes/picks/knives/saws/etc. hold-to-craft only.
- **Config** (`ModConfig/mtccompanion.json`): `Enabled`, `ForceKeep`, `ForceDrop` (wildcards), `ImmersiveBow`, `ImmersiveSling`, `DebugLogging`.
- **Startup diagnostic** — logs the resolved toolhead set, the count MTC disabled, the count re-enabled, and the full deduped list of restored outputs, so the exact effect on any load order is visible in `server-main.log` / `client-main.log`.
- **Graceful degradation** — MTC absent or its internals renamed → one warning, clean no-op. Empty toolhead resolution → skips re-enabling rather than risk restoring real toolhead tools.

### Known limitations
- The optional immersive hold-to-craft flow for bows and slings is not implemented yet (`ImmersiveBow` / `ImmersiveSling` default off; the items are restored as ordinary grid crafts). Planned for a later release.
- Toolhead resolution relies on the integrated/dedicated server sharing its resolved set with the client (singleplayer and a co-hosted server work). On a remote multiplayer client, the handbook "Created by" display for restored recipes may not populate, since the client can't independently enumerate `itemtypes/toolhead` at re-enable time. Crafting itself is server-authoritative and unaffected. A server→client toolhead sync is planned to close this.
