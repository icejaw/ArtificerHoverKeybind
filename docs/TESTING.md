# Acceptance testing

## Automated verification

Run the commands in the root README. The harness checks input transitions,
invalid-IL rejection without partial mutation, preservation of original game
instructions, and accessibility of game members referenced by the built DLL.
It also imports the installed method through MonoMod's `DynamicMethodDefinition`
and `ILContext.Invoke`, exercising the generated static receiver, runtime branch
labels, and delegate emission. It also checks that the release DLL has no
Feather grant code or dependency on the helper. These checks do not execute
Unity, install a live runtime detour, or exercise networking.

The split 0.1.0 build passed 139 checks with the hover DLL extracted from the ZIP
and 158 with both plugins against Steam build 27247517. The regression check
rejected the previous combined DLL. The current ZIP has SHA-256
`ef76b5143f1a46fcd5b29c79c2dfcc40aa18095c74c4758881eed3eb45059701`.
The packaged hover DLL matches the one installed in Artificer Hover Test.
An isolated .NET smoke test loaded each plugin separately using the BepInEx build
reference and exercised hold and toggle logic from the packaged DLL. A launch in
Unity is still pending. Repeat the build, checks and packaging after source changes.

## Clean profile

Use the mod-manager profile named **Artificer Hover Test**. Install:

- bbepis-BepInExPack 5.4.2122
- RiskofThunder-HookGenPatcher 1.2.9
- Rune580-Risk_Of_Options 2.8.6
- Their automatically resolved dependencies, and this local test package.

Do not copy an existing profile with the old ArtificerHoverBind prototype or ENV
Toggle. Our DLL's name does not prevent a collision with the prototype's plugin
GUID. To verify a clean release install, launch with only the release ZIP and its
declared dependencies. Confirm the hover patch loads and V works while falling.
Use Artificer Hover Test with the optional helper for the Feather-count checks.

## Hopoo Feather Test Helper

The optional helper is a separate BepInEx plugin
(`com.icejaw.hopoofeathertesthelper`). The Artificer Hover Test profile lists
`icejaw-HopooFeatherTestHelper` as a separate enabled mod. To rebuild it, run
these commands after restoring the verification harness.

```sh
dotnet restore tests/HopooFeatherTestHelper --locked-mode
dotnet build tests/HopooFeatherTestHelper -c Release --no-restore
dotnet run --project tests/ArtificerHoverKeybind.Tests --no-restore -- \
  "/path/to/Risk of Rain 2/Risk of Rain 2_Data/Managed/RoR2.dll" \
  src/ArtificerHoverKeybind/bin/Release/netstandard2.1/ArtificerHoverKeybind.dll \
  tests/HopooFeatherTestHelper/bin/Release/netstandard2.1/HopooFeatherTestHelper.dll
```

With the game closed, copy the helper DLL to the profile's
`BepInEx/plugins/icejaw-HopooFeatherTestHelper/` folder.
The helper grants one Hopoo Feather per **P** press to the eligible local
character in an active run, in single-player or as host. It requires a living
character with local authority and keyboard/mouse control, a focused and
unpaused game, and menus and chat closed. Holding P does not repeat.
The helper works with hover disabled. Test zero Feathers first, then press P
once for one and twice more for three.

For a helper-free launch in this profile, close the game and disable
`HopooFeatherTestHelper` in r2modman. Confirm V works and P grants no item.
Re-enable the helper and restart to test the grant. The release ZIP contains
only the hover plugin and its package metadata.

## Reported playtest — 2026-10-08

The temporary P shortcut successfully added Feathers. V did nothing, and Jump
retained vanilla behavior with Enabled=true and Hover Key=V. The profile log
showed `Unexpected Artificer ProcessJump method`: the patch rejected MonoMod's
generated wrapper and disabled custom hover. The corrected build passes a new
regression test that reproduced this rejection.

After installing the correction, icejaw reported that behavior works as intended
with Artificer carrying **zero, one, and many Hopoo Feathers**, using **toggle
hover only**. The exact count in the last case was not specified. This confirms
the core toggle-mode Feather-count playtest; hold mode remains untested, and the
detailed scenarios below remain separate checks.
The latest profile log confirms `Artificer hover input patch applied successfully.`
No ArtificerHoverKeybind error entries or hover-patch rejection appeared in it.

Tested package: `ArtificerHoverKeybind-0.1.0.zip`, SHA-256
`5e0274723f854c4bffb8b8b8d32cd1e9ea07f3e9c556e8f556b778c44a6a3f32`.
The installed DLL matches that package byte-for-byte; DLL SHA-256:
`b404d109c1d7c681e9cbd1ed3196461260694ca5466f89e5cee62c909f21a314`.

Profile: **Artificer Hover Test**, with the three direct dependencies listed above
plus BepInEx_GUI 3.0.3, FixPluginTypesSerialization 1.0.4, RoR2BepInExPack 1.43.0,
SeekersPatcher 1.4.1, and MiscFixes 1.5.9, all enabled. That earlier build had
the P shortcut embedded. The log reports Unity 2021.3.33f1; the exact game release
and Proton version have not yet been recorded.

## Game update compatibility check — 2026-10-09

Checked the updated installation at **Steam build 25475991** against the existing
0.1.0 test package. The game's `RoR2.dll` is 7,757,312 bytes, with SHA-256
`a5f7d83c7e6872fdd6099fdc299adb7d4fa03cbf465e526d6f5efcc35c2c281d`
and module MVID `1189835d-0fbe-45e7-8dc9-17f7e9a40d5b`.

- All **140 automated checks passed**, including the real-game hover patch,
  MonoMod runtime wrapper, input transitions, rejection of incompatible layouts,
  preservation of normal jump processing, and public game API access.
- All 31 direct game/hook member references in the installed plugin resolved
  against the updated game and the newly generated HookGen assembly. All 55 such
  references in Risk of Options 2.8.6 also resolved. These are static reference
  checks, not confirmation that either plugin has loaded in the updated game.
- Artificer's movement-state entry still obtains the vanilla Jet state machine;
  exit still schedules Idle for the authoritative character.
- The installed plugin DLL still matches the tested ZIP byte-for-byte, and the
  ZIP integrity check passed. No plugin source, dependency, or package changes
  were needed for these checks.

The **Artificer Hover Test** log predates this game update, so its previous
successful launch and Feather-count results do not establish post-update gameplay
compatibility. A newer **Hallowed** profile log confirms HookGen regenerated its
hooks successfully after the update. That profile does not contain this mod or
Risk of Options, and is not a substitute for launching the hover test profile.
It also reports `RoR2BepInExPack: FixNonLethalOneHP TryGotoNext failed, not applying
patch`, a separate skipped support-package patch; no hover failure can be inferred
from that message.

The [official October 8 patch notes](https://support.2k.com/hc/en-us/articles/56193476123795-Risk-of-Rain-2-Patch-Notes-October-8-2026)
add Artificer's **Tectonic Blast** utility. Include that ability in the next
gameplay check alongside Ion Surge.

Post-update acceptance remains pending: launch **Artificer Hover Test**, confirm
the hover patch success message, then repeat V hover and saved Feather jumps with
zero, one, and multiple Feathers. Also test hold mode, ability transitions, and
the multiplayer setups below. Keep the fresh log if anything fails.

## Multiplayer expectations and test procedure

Online hover is expected to work both when hosting and when joining another
player, but **multiplayer compatibility is not yet verified**. Only the player
using the dedicated hover binding is expected to need this mod and its declared
dependencies. Other players should see normal hover movement and effects without
installing it.

Code inspection of the installed game on 2026-10-08 supports this expectation:
the mod reads input only for the owning local character and preserves the vanilla
`JetpackOn`/`Idle` transitions. The game's `NetworkStateMachine` handles state
updates from the authoritative player and relays them to peers. The mod introduces
no custom network messages or entity states. This is design evidence, not a
substitute for an online test.

Run both setups, keeping the other player's game unmodified:

1. **Modded host, unmodified joining player:** launch with Artificer Hover Test
   and host a run. Test Artificer's dedicated hover with zero, one, and multiple
   Feathers in hold and toggle modes. Have the other player observe movement and
   hover effects.
2. **Modded joining player, unmodified host:** join the other player's run and
   repeat those checks. Prioritize this case because it exercises input and hover
   authority on a joining client.

In each setup, confirm that hovering preserves unused Feather jumps, normal Jump
still spends them, the other player's controls remain unchanged, and neither
player sees persistent position corrections, missing hover effects, disconnects,
or synchronization errors. Check both logs where available and record the host,
client, control mode, Feather count, and result in the acceptance table below.

The separate helper's **P → Hopoo Feather** shortcut requires server authority: it works
in single-player or for the local host, and does not grant items to a joining
client. This limitation does **not** apply to the hover binding. For the joining
client test, obtain Feathers through normal gameplay or Artifact of Command so
the host can remain unmodified.

## Manual acceptance results

Record the game version, OS/Proton version, installed dependency versions, and the
tested ZIP's SHA-256 alongside the results. Do not mark a row passed without
observing it in game.

| Scenario | Expected result | Result |
|---|---|---|
| Release ZIP without the helper | Hover loads and V works with only the declared dependencies. P grants no item | DLL and ZIP checked; fresh in-game launch pending |
| Separate helper in Artificer Hover Test | P grants one Feather per eligible keypress for the local player in single-player or as host | Input and host checks carried over; fresh in-game launch pending |
| Post-update launch and core hover; Steam build 25475991 | Patch installs; V hover and saved Feather jumps work with 0, 1, multiple Feathers | Automated checks passed 2026-10-09; fresh launch and gameplay pending |
| Clean launch | Plugin loads, no dependency/hook errors; Mod Options shows Enabled and Hover Key | Passed after correction: patch success confirmed in log; settings previously confirmed by user |
| Toggle hover with 0, 1, many Feathers | Dedicated hover works as intended across Feather counts | Passed, user report 2026-10-08; toggle mode only |
| Hold mode; 0, 1, 3 Feathers | V slows descent; release stops it; V never consumes a jump | Pending |
| Hover with jumps saved | Jump afterward still produces each unused Feather jump | Pending |
| Space without V | Ground/air jumps work normally; Space alone does not enable hover | Pending |
| V while rising / walking off ledge | No upward boost; hover begins only when falling | Pending |
| Toggle input timing | Each V press toggles once, including a quick tap; holding has no repeat/delay | Basic toggle behavior passed; quick-tap and held-key timing checks pending |
| Landing / death / respawn / new stage | Toggle resets; no stale or spontaneous hover | Pending |
| Ion Surge / leaving main state | Toggle clears; fresh press required afterward | Pending |
| Tectonic Blast utility, added in October update | No stuck hover, unexpected jump consumption, or input regression during/after the ability | Pending |
| Key, mouse, modifier rebinding | New binding works immediately, old binding stops; settings survive restart | Pending |
| Move, sprint, and attack while hovering | Unrelated held keys do not cancel the shortcut | Pending |
| Settings/chat/rebinding/focus loss | No custom activation; release and re-press required on return | Pending |
| Disable / None | Vanilla jump/hover restored immediately | Pending |
| Hold/toggle setting changed live | New mode applies without stale presses | Pending |
| Controller and switching devices | Controller keeps vanilla behavior; switching clears custom state | Pending |
| Other survivors | Their input and movement are unchanged | Pending |
| Multiplayer: modded host, unmodified peer | Local hover works, effects visible to peer; peer unaffected | Pending |
| Multiplayer: modded joining client, unmodified host | Same behavior; no disconnect or synchronization errors | Pending |

If a row fails, retain `BepInEx/LogOutput.log`, describe the steps and control mode,
fix the implementation, and rerun affected checks. Public upload is blocked until
the required gameplay and multiplayer rows pass.
