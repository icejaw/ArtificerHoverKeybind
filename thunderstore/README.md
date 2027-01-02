# Artificer Hover Keybind

> **In testing · 0.1.0** — This pre-release may contain bugs. Use a separate profile and [report issues on GitHub](https://github.com/icejaw/ArtificerHoverKeybind/issues) with your mod list and steps to reproduce.

Give Artificer's ENV Suit its own key, so you can hover without spending a Hopoo
Feather jump. Normal jumping stays on your existing jump binding.

Toggle hover has been tested in game. Hold mode and multiplayer checks are still in progress.

## Controls

- **V**: dedicated hover key by default.
- Open **Settings → Mod Options → ArtificerHoverKeybind** to change **Hover Key**
  or turn **Enabled** off. Keyboard keys, mouse buttons, and modifier shortcuts
  are supported. Choose a binding different from Jump and your other actions.
- The game's **Toggle Artificer Hover** setting controls whether to hold the new
  key or press it to toggle. There is no tap/hold delay.
- Hover begins while falling. It does not lift you upward or spend a jump.
- In toggle mode, landing, death, or leaving the normal movement state (such as
  using Ion Surge) resets hover. Press the key again afterward.
- Input is cleared while menus/chat are open or the game loses focus. Release
  the key before using it again after returning to gameplay or changing settings.
- Disabling the mod, clearing the binding to **None**, or using a controller
  restores vanilla jump/hover behavior. Controller rebinding is not included.

Settings persist in `BepInEx/config/com.icejaw.artificerhoverkeybind.cfg`.

## Installation

Install **ArtificerHoverKeybind** with r2modman or Thunderstore Mod Manager, accept the dependencies and launch the game modded.

Do not install alongside the older **ArtificerHoverBind** prototype. It uses the
same plugin GUID. Mods that replace hover input, including **ENV Toggle**, are
unsupported combinations. Artificer overhaul compatibility has not been verified.

The implementation uses the game's existing hover states, effects, and jump
processing. It is intended to operate locally without requiring other players to
install it. Host/client compatibility remains an explicit testing requirement.

If the game method changes, the mod logs a compatibility error and leaves custom
hover disabled. Check `BepInEx/LogOutput.log` if V does not work.

## Credits

By icejaw. Built with BepInEx, HookGen/MonoMod, and Risk of Options. The package
icon was generated with OpenAI's image-generation tool.
