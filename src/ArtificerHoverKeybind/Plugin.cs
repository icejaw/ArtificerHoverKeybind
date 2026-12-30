using System;
using System.Collections.Generic;
using BepInEx;
using BepInEx.Configuration;
using EntityStates.Mage;
using MonoMod.Cil;
using RiskOfOptions;
using RiskOfOptions.Options;
using RoR2;
using RoR2.UI;
using UnityEngine;

namespace ArtificerHoverKeybind;

[BepInPlugin(PluginGuid, PluginName, PluginVersion)]
[BepInProcess("Risk of Rain 2.exe")]
[BepInDependency("com.rune580.riskofoptions", "2.8.6")]
public sealed class Plugin : BaseUnityPlugin
{
    public const string PluginGuid = "com.icejaw.artificerhoverkeybind";
    public const string PluginName = "ArtificerHoverKeybind";
    public const string PluginVersion = "0.1.0";

    private ConfigEntry<bool> modEnabled = null!;
    private ConfigEntry<KeyboardShortcut> hoverKey = null!;
    private readonly Dictionary<MageCharacterMain, Controller> controllers = new();
    private readonly List<MageCharacterMain> staleControllers = new();
    private bool hooksRegistered;
    private bool patchHealthy;
    private bool reportedPatchFailure;

    private sealed class Controller
    {
        public readonly LocalUser User;
        public readonly CharacterBody Body;
        public readonly HoverInputState Input = new();
        public bool CustomActive;
        public bool ToggleMode;

        public Controller(LocalUser user, CharacterBody body)
        {
            User = user;
            Body = body;
            ToggleMode = user.userProfile.toggleArtificerHover;
        }
    }

    private void Awake()
    {
        modEnabled = Config.Bind("Controls", "Enabled", true,
            "Use a separate hover binding for keyboard/mouse Artificer. Disable to restore vanilla controls.");
        hoverKey = Config.Bind("Controls", "Hover Key", new KeyboardShortcut(KeyCode.V),
            "Dedicated hover key or mouse button. Follows Toggle Artificer Hover in the game's settings. " +
            "Choose a binding different from Jump. None restores vanilla controls. Controllers keep vanilla controls.");
        ModSettingsManager.SetModDescription("Separate Artificer's hover from Jump without spending Hopoo Feather jumps.");
        ModSettingsManager.AddOption(new CheckBoxOption(modEnabled));
        ModSettingsManager.AddOption(new KeyBindOption(hoverKey));
        modEnabled.SettingChanged += OnSettingsChanged;
        hoverKey.SettingChanged += OnSettingsChanged;

        try
        {
            IL.EntityStates.Mage.MageCharacterMain.ProcessJump += PatchHover;
            On.EntityStates.Mage.MageCharacterMain.OnEnter += OnMageEnter;
            On.EntityStates.Mage.MageCharacterMain.OnExit += OnMageExit;
            hooksRegistered = true;
        }
        catch (Exception exception)
        {
            RemoveHooks();
            ReportPatchFailure(exception);
        }
        Logger.LogInfo($"{PluginName} {PluginVersion} loaded.");
    }

    private void PatchHover(ILContext il)
    {
        var instructionCount = il.Body.Instructions.Count;
        var localCount = il.Body.Variables.Count;
        try
        {
            HoverIlPatch.Apply(il, cursor => cursor.EmitDelegate<Func<MageCharacterMain, bool?>>(GetHoverRequest));
            patchHealthy = true;
            Logger.LogInfo("Artificer hover input patch applied successfully.");
        }
        catch (Exception exception)
        {
            ReportPatchFailure(exception);
            // A rejected layout is untouched and can safely remain vanilla. An emission
            // failure must propagate so HookGen never installs a partially emitted method.
            if (il.Body.Instructions.Count != instructionCount || il.Body.Variables.Count != localCount)
                throw;
        }
    }

    private void ReportPatchFailure(Exception exception)
    {
        patchHealthy = false;
        if (reportedPatchFailure) return;
        reportedPatchFailure = true;
        Logger.LogError("Hover patch could not be applied; custom hover is disabled. " +
            "Check game/mod compatibility. " + exception);
    }

    private void OnMageEnter(On.EntityStates.Mage.MageCharacterMain.orig_OnEnter orig, MageCharacterMain self)
    {
        orig(self);
        FindController(self);
    }

    private void OnMageExit(On.EntityStates.Mage.MageCharacterMain.orig_OnExit orig, MageCharacterMain self)
    {
        controllers.Remove(self);
        orig(self);
    }

    private Controller? FindController(MageCharacterMain state)
    {
        if (controllers.TryGetValue(state, out var existing)) return existing;
        if (!state.outer) return null;
        var body = state.outer.GetComponent<CharacterBody>();
        if (!body || !body.hasEffectiveAuthority) return null;
        foreach (var user in LocalUserManager.readOnlyLocalUsersList)
        {
            if (user.cachedBody != body) continue;
            var controller = new Controller(user, body);
            controllers.Add(state, controller);
            return controller;
        }
        return null;
    }

    private bool UseCustomInput(Controller controller)
    {
        var key = hoverKey.Value;
        return patchHealthy && modEnabled.Value && key.MainKey != KeyCode.None &&
            key.MainKey < KeyCode.JoystickButton0 &&
            controller.User.eventSystem &&
            controller.User.eventSystem.currentInputSource == MPEventSystem.InputSource.MouseAndKeyboard;
    }

    private static bool CanReadInput(MageCharacterMain state, Controller controller)
    {
        var user = controller.User;
        var body = controller.Body;
        return Application.isFocused && Time.timeScale > 0f &&
            state.outer && state.outer.state == state &&
            body && body == user.cachedBody && body.hasEffectiveAuthority &&
            body.healthComponent && body.healthComponent.alive && body.characterMotor &&
            user.eventSystem && !user.isUIFocused && !user.eventSystem.isCursorVisible &&
            user.cameraRigController && user.cameraRigController.isControlAllowed;
    }

    private bool ShortcutHeld()
    {
        var shortcut = hoverKey.Value;
        if (!Input.GetKey(shortcut.MainKey)) return false;
        // KeyboardShortcut.IsPressed rejects unrelated held keys; movement must remain usable.
        foreach (var modifier in shortcut.Modifiers)
            if (!Input.GetKey(modifier)) return false;
        return true;
    }

    private void Update()
    {
        staleControllers.Clear();
        foreach (var pair in controllers)
        {
            var controller = pair.Value;
            if (!pair.Key.outer || pair.Key.outer.state != pair.Key ||
                !controller.Body || controller.User.cachedBody != controller.Body)
            {
                controller.Input.Reset();
                staleControllers.Add(pair.Key);
                continue;
            }
            var active = UseCustomInput(controller);
            var toggle = controller.User.userProfile.toggleArtificerHover;
            if (active != controller.CustomActive || toggle != controller.ToggleMode)
                controller.Input.Reset();
            controller.CustomActive = active;
            controller.ToggleMode = toggle;
            var allowed = active && CanReadInput(pair.Key, controller);
            controller.Input.Sample(allowed && ShortcutHeld(), toggle, allowed,
                controller.Body && controller.Body.characterMotor && controller.Body.characterMotor.isGrounded);
        }
        foreach (var state in staleControllers) controllers.Remove(state);
    }

    private bool? GetHoverRequest(MageCharacterMain state)
    {
        var controller = FindController(state);
        if (controller == null) return null;
        if (!UseCustomInput(controller))
        {
            controller.Input.Reset();
            controller.CustomActive = false;
            return null;
        }

        // Recheck eligibility in physics so menus/death/settings changes cannot use stale input.
        if (!controller.CustomActive || !CanReadInput(state, controller) ||
            controller.ToggleMode != controller.User.userProfile.toggleArtificerHover)
        {
            controller.Input.Reset();
            return false;
        }
        return controller.Input.Consume(controller.Body.characterMotor.isGrounded);
    }

    private void OnSettingsChanged(object sender, EventArgs args)
    {
        foreach (var controller in controllers.Values)
            controller.Input.Reset();
    }

    private void OnApplicationFocus(bool focused)
    {
        if (!focused) OnSettingsChanged(this, EventArgs.Empty);
    }

    private void RemoveHooks()
    {
        IL.EntityStates.Mage.MageCharacterMain.ProcessJump -= PatchHover;
        On.EntityStates.Mage.MageCharacterMain.OnEnter -= OnMageEnter;
        On.EntityStates.Mage.MageCharacterMain.OnExit -= OnMageExit;
        hooksRegistered = false;
        patchHealthy = false;
    }

    private void OnDestroy()
    {
        if (hooksRegistered) RemoveHooks();
        if (modEnabled != null) modEnabled.SettingChanged -= OnSettingsChanged;
        if (hoverKey != null) hoverKey.SettingChanged -= OnSettingsChanged;
        controllers.Clear();
        staleControllers.Clear();
    }
}
