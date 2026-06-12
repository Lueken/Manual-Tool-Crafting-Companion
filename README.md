# Manual Tool Crafting Companion

A companion patch for SaltyWater's [Manual Tool Crafting](https://mods.vintagestory.at/manualtoolcrafting) (MTC). Built with Salty's blessing.

## The problem it fixes

MTC makes tools hold-to-craft instead of grid-crafted. Its remover disables the grid recipe of **every tool-tagged item** (decompiler-verified: output is `ItemClass.Item` with a `Tool` property). But hold-to-craft can only rebuild a tool whose recipe consumes a **toolhead** you hold to trigger it.

Tools with **no toolhead** therefore become permanently uncraftable. In vanilla that's wooden tongs, slings, and the early bows. Across a modded pack it's far more — walking sticks, shields, sewing needles/awls/spindles, fishing spears, bone tools, and more (a sweep of a 200-mod pack found 19 affected tool families across 11 mods).

## What it does

Runs immediately after MTC's remover (Harmony postfix on both the server and client removal methods) and **re-enables exactly the recipes MTC over-removed**: tool-tagged outputs whose recipe has no toolhead ingredient. Tools that *do* have a toolhead are left as hold-to-craft only, so MTC's core design is untouched.

- **No hardcoded mod lists.** It mirrors MTC's own rule, so it covers current and future content automatically.
- **No fork, no decompiled code.** Pure runtime Harmony interop, bound by name — if MTC is absent or renames its internals, the companion logs one warning and no-ops cleanly.
- **Startup diagnostic.** On first world load it logs how many tool recipes MTC disabled and the full list of outputs it restored, so you can see exactly what changed for your load order.

## Config — `ModConfig/mtccompanion.json`

```json
{
  "Enabled": true,
  "ForceKeep": [],
  "ForceDrop": [],
  "ImmersiveBow": false,
  "ImmersiveSling": false,
  "DebugLogging": true
}
```

- **ForceKeep** — item codes (wildcards ok, e.g. `game:tongs*`) to always re-enable, even if they have a toolhead.
- **ForceDrop** — item codes to leave disabled even though they're headless (re-gate specific tools/weapons to MTC's hold-to-craft intent).
- **ImmersiveBow / ImmersiveSling** — when the optional immersive hold-to-craft flow ships, set these to leave bows/slings to that flow instead of a plain grid re-enable. Until then, leave `false` so they're restored as ordinary grid crafts.

## Roadmap

- [x] Auto-inverse re-enable (server + client) with config overrides + startup diagnostic
- [ ] Optional immersive hold-to-craft flow for bow (hold sticks + cordage) and sling (hold rope + cloth)

## Credits

- **SaltyWater** — Manual Tool Crafting, and the okay to build this companion.
- Author: **Venah**. MIT licensed.
