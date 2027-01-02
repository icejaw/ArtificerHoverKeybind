# Artificer Hover Keybind

> **In testing · 0.1.0** — This pre-release may contain bugs. Use a separate profile and [report issues on GitHub](https://github.com/icejaw/ArtificerHoverKeybind/issues) with your mod list and steps to reproduce.

An independent keyboard/mouse shortcut for Artificer's ENV Suit, allowing hover
without spending Hopoo Feather jumps. **V** is the default; **Risk of Options**
exposes the binding and an enable switch. The existing game setting determines
hold versus toggle. Controller input retains vanilla behavior.

**Current status: 0.1.0 test build.** Automated verification covers the input state
machine, the patch against the installed game assembly and MonoMod's generated
wrapper, and access to public game APIs. After fixing a startup patch rejection,
the user confirmed intended toggle-hover behavior with zero, one, and many Hopoo
Feathers. Hold mode, detailed input timing, lifecycle, and multiplayer checks remain pending; see
[testing](docs/TESTING.md) before treating this as release-ready.

## Build and verify

Building the plugin requires .NET SDK 8 or newer. Running the verification harness
requires .NET SDK 10. Reference assemblies are restored through NuGet; a game
installation is only required for real-assembly verification and playtesting.

```sh
dotnet restore ArtificerHoverKeybind.sln --locked-mode
dotnet build ArtificerHoverKeybind.sln -c Release --no-restore
dotnet restore tests/ArtificerHoverKeybind.Tests --locked-mode
dotnet run --project tests/ArtificerHoverKeybind.Tests --no-restore -- \
  "/path/to/Risk of Rain 2/Risk of Rain 2_Data/Managed/RoR2.dll"
python3 scripts/package.py
```

Run these commands from the repository root. The test harness optionally accepts
a second argument specifying another built plugin DLL to check. Pass the **real
installed game DLL**, not a stripped NuGet reference assembly. The harness also
checks that the hover DLL contains no Feather grant code or helper dependency.

Plugin output: `src/ArtificerHoverKeybind/bin/Release/netstandard2.1/ArtificerHoverKeybind.dll`.
Package output: `dist/ArtificerHoverKeybind-0.1.0.zip`.

The packager uses Python's standard library. It rejects stale builds, mismatched
source/manifest/project versions, invalid metadata, or an incorrectly sized icon,
then reopens the ZIP to verify its contents. It never publishes anything.

## Implementation

- `HoverInputState` tracks hold/toggle input independently of Unity, buffers toggle
  edges between physics ticks, and requires release after resets.
- `Plugin` binds settings, registers the Risk of Options UI, and samples input for
  the local character. Each `MageCharacterMain` instance owns separate input state.
- `HoverIlPatch` is installed through the named
  `IL.EntityStates.Mage.MageCharacterMain.ProcessJump` hook. It bypasses only vanilla
  hover-input selection for eligible keyboard/mouse players. The original falling
  and airborne checks, JetpackOn/Idle transitions, and normal jump call stay intact.
- The callback returns `null` for vanilla controls or a Boolean for custom hover.
  While custom controls are active, vanilla hover bookkeeping is cleared to avoid
  carrying a stale toggle into controller or disabled mode. Jump input, jump count,
  and velocity are never written by the mod.
- The patch validates its anchors before editing. An unexpected game layout leaves
  custom hover disabled and produces a compatibility error. Named lifecycle hooks
  remove input state on exit; hooks and subscriptions are cleaned up on unload.

The plugin uses public game APIs outside the injected game method; it does not
require an access-bypass assembly attribute. HookGen's published references work
for this implementation, so no direct MonoMod hook fallback was necessary.

Build references are pinned to RoR2 `1.4.1-r.0`, MMHOOK.RoR2 `2025.12.9`,
MonoMod.RuntimeDetour `22.5.1.1`, and Risk of Options `2.8.6`. Generated hook
assemblies and dependency DLLs are excluded from the distribution. Runtime
dependencies are installed separately by the mod manager.

## Install and test

Create an isolated profile and install the three dependencies declared in
`thunderstore/manifest.json`. Import the package via the manager's local-mod import,
or copy only our DLL into `BepInEx/plugins/ArtificerHoverKeybind/`. Close the game
before replacing a test DLL. On Linux, use the manager's Proton launch setup.

Check `BepInEx/LogOutput.log` for `ArtificerHoverKeybind 0.1.0 loaded.` and verify
there is no hover compatibility error. Detailed controls are in the
[player README](thunderstore/README.md).

The optional Hopoo Feather Test Helper builds separately. See
[TESTING.md](docs/TESTING.md) for the playtest setup.

Do not install the older ArtificerHoverBind prototype alongside this project:
both use `com.icejaw.artificerhoverkeybind`. ENV Toggle and other mods that replace
hover input are unsupported combinations for the initial release.

## Release gate

Complete and record the checks in [TESTING.md](docs/TESTING.md), including both
multiplayer roles and a clean-profile dependency test. Only then remove the test
build notice and prepare the public release. Keep versions in `Plugin.cs`, the
project, and the Thunderstore manifest synchronized. The project URL is currently
empty because no public repository has been assigned; do not invent one.

## References

- [RoR2 modding wiki](https://risk-of-thunder.github.io/R2Wiki/)
- [Risk of Options](https://github.com/Rune580/RiskOfOptions)
- [HookGenPatcher](https://thunderstore.io/c/riskofrain2/p/RiskofThunder/HookGenPatcher/)
- [Thunderstore packaging](https://wiki.thunderstore.io/mods/packaging-your-mods)
