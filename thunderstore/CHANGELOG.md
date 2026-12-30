# Changelog

## 0.1.0 — test build

- Fixed the startup hover patch rejecting MonoMod's generated method wrapper.
  Validate its explicit Mage receiver, handle runtime branch labels, and use
  game field references from the method body. Added regression checks using the
  installed game's method through MonoMod's wrapper and manipulator path.
- Moved the temporary Feather grant into a separate playtest helper.
- Added an independent Artificer hover shortcut, defaulting to V.
- Added live keybinding and enable/disable controls through Risk of Options.
- Follow the player's vanilla hold/toggle preference without a hold delay.
- Preserve vanilla jump processing, hover physics, and effects.
- Clear custom input on blocked control, focus loss, settings changes, and state exit.
- Retain vanilla hover for controllers, disabled mode, and an unbound shortcut.
- Added input-state tests, real-game IL compatibility checks, API-access checks,
  and validated Thunderstore packaging.
- In-game and multiplayer acceptance tests are pending.
