using BepInEx;
using RoR2;
using RoR2.UI;
using UnityEngine;
using UnityEngine.Networking;

namespace HopooFeatherTestHelper;

[BepInPlugin("com.icejaw.hopoofeathertesthelper", "Hopoo Feather Test Helper", "0.1.0")]
[BepInProcess("Risk of Rain 2.exe")]
public sealed class Plugin : BaseUnityPlugin
{
    private void Update()
    {
        if (!Application.isFocused || Time.timeScale <= 0f || !Run.instance ||
            !Input.GetKeyDown(KeyCode.P)) return;

        foreach (var user in LocalUserManager.readOnlyLocalUsersList)
        {
            var body = user.cachedBody;
            if (!body || !body.hasEffectiveAuthority || !body.inventory ||
                !body.healthComponent || !body.healthComponent.alive ||
                !user.eventSystem || user.isUIFocused || user.eventSystem.isCursorVisible ||
                user.eventSystem.currentInputSource != MPEventSystem.InputSource.MouseAndKeyboard ||
                !user.cameraRigController || !user.cameraRigController.isControlAllowed) continue;

            if (!NetworkServer.active)
            {
                Logger.LogWarning("Test Feather shortcut requires single-player or hosting the run.");
                return;
            }

            body.inventory.GiveItemPermanent(RoR2Content.Items.Feather, 1);
            Logger.LogInfo("Test shortcut: added one Hopoo Feather to the local player's inventory.");
        }
    }
}
