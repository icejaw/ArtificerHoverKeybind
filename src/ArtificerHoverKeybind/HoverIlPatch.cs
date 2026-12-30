using System;
using System.Linq;
using Mono.Cecil;
using Mono.Cecil.Cil;
using MonoMod.Cil;

namespace ArtificerHoverKeybind;

internal static class HoverIlPatch
{
    private const string Mage = "EntityStates.Mage.MageCharacterMain";

    // The emitter takes the Mage instance and leaves bool? on the stack:
    // null = vanilla, false = custom hover off, true = custom hover requested.
    public static void Apply(ILContext il, Action<ILCursor> emitRequest)
    {
        var method = il.Method;
        var instructions = method.Body.Instructions;
        // MonoMod copies instance methods into a generated static wrapper with an
        // explicit receiver. Its generated name/owner do not identify the game type.
        var originalSignature = method.HasThis && method.DeclaringType?.FullName == Mage &&
            method.Name == "ProcessJump" && method.Parameters.Count == 0;
        var wrapperSignature = method.IsStatic && method.Parameters.Count == 1 &&
            method.Parameters[0].ParameterType.FullName == Mage;
        if ((!originalSignature && !wrapperSignature) ||
            method.ReturnType.MetadataType != MetadataType.Void || method.Body.HasExceptionHandlers)
            throw new InvalidOperationException("Unexpected Artificer ProcessJump signature: " + method.FullName);

        var starts = instructions.Where(i => i.OpCode == OpCodes.Ldsfld &&
            i.Operand is FieldReference f && f.DeclaringType?.FullName == "RoR2.NetworkUser" &&
            f.Name == "readOnlyLocalPlayersList").ToArray();
        var gates = instructions.Where(i => i.OpCode == OpCodes.Ldfld &&
            i.Operand is FieldReference f && f.DeclaringType?.FullName == Mage &&
            f.Name == "jumpButtonState" && i.Previous?.OpCode == OpCodes.Ldarg_0 &&
            (i.Next?.OpCode == OpCodes.Brfalse || i.Next?.OpCode == OpCodes.Brfalse_S)).ToArray();
        var baseCalls = instructions.Where(i => i.OpCode == OpCodes.Call &&
            i.Operand is MethodReference m && m.DeclaringType.FullName == "EntityStates.GenericCharacterMain" &&
            m.Name == "ProcessJump" && m.Parameters.Count == 0).ToArray();

        if (starts.Length != 1 || gates.Length != 1 || baseCalls.Length != 1)
            throw new InvalidOperationException("Artificer hover input anchors did not match uniquely.");

        var start = starts[0];
        var gate = gates[0];
        var startIndex = instructions.IndexOf(start);
        var gateIndex = instructions.IndexOf(gate);
        var baseIndex = instructions.IndexOf(baseCalls[0]);
        if (startIndex >= gateIndex || gateIndex >= baseIndex ||
            (start.Previous?.OpCode != OpCodes.Brfalse && start.Previous?.OpCode != OpCodes.Brfalse_S) ||
            BranchTarget(start.Previous?.Operand) != baseCalls[0].Previous ||
            start.Previous?.Previous?.Operand is not MethodReference authority || authority.Name != "get_isAuthority")
            throw new InvalidOperationException("Artificer authority/hover/jump layout has changed.");

        var tail = instructions.Skip(gateIndex).Take(baseIndex - gateIndex).ToArray();
        if (!tail.Any(i => i.Operand is FieldReference f && f.DeclaringType.FullName == "UnityEngine.Vector3" && f.Name == "y") ||
            !tail.Any(i => i.Operand is MethodReference m && m.Name == "get_isGrounded") ||
            !tail.Any(i => i.OpCode == OpCodes.Newobj && i.Operand is MethodReference m && m.DeclaringType.FullName == "EntityStates.Mage.JetpackOn") ||
            !tail.Any(i => i.OpCode == OpCodes.Newobj && i.Operand is MethodReference m && m.DeclaringType.FullName == "EntityStates.Idle"))
            throw new InvalidOperationException("Vanilla hover state transitions were not found.");

        var resetNames = new[] { "jumpButtonState", "heldPress", "oldJumpHeldTime", "jumpButtonHeldTime" };
        // A generated wrapper owns no Mage fields. Use the game's field references
        // already present in the validated body, without resolving the wrapper type.
        var resetFields = resetNames.Select(name => instructions.Select(i => i.Operand).OfType<FieldReference>()
            .Where(f => f.DeclaringType?.FullName == Mage && f.Name == name)
            .GroupBy(f => f.FullName).Select(group => group.First()).SingleOrDefault()).ToArray();
        if (resetFields.Where((field, index) => field == null || field.FieldType.MetadataType !=
            (index < 2 ? MetadataType.Boolean : MetadataType.Single)).Any())
            throw new InvalidOperationException("Vanilla hover input fields have changed.");

        // Resolve every anchor before making any changes. Keep the original instructions intact.
        var module = method.Module;
        var result = new VariableDefinition(module.ImportReference(typeof(bool?)));
        var hasValue = module.ImportReference(typeof(bool?).GetProperty("HasValue")!.GetGetMethod());
        var getValue = module.ImportReference(typeof(bool?).GetMethod("GetValueOrDefault", Type.EmptyTypes));
        method.Body.Variables.Add(result);
        method.Body.InitLocals = true;
        var cursor = new ILCursor(il) { Index = startIndex };
        cursor.Emit(OpCodes.Ldarg_0);
        emitRequest(cursor);
        cursor.Emit(OpCodes.Stloc, result);
        cursor.Emit(OpCodes.Ldloca, result);
        cursor.Emit(OpCodes.Call, hasValue);
        cursor.Emit(OpCodes.Brfalse, start);

        // Keep vanilla's latch clean for a later return to controller/disabled mode.
        // The custom request goes directly to the existing gate, not into jump input.
        foreach (var field in resetFields)
        {
            cursor.Emit(OpCodes.Ldarg_0);
            if (field!.FieldType.MetadataType == MetadataType.Single)
                cursor.Emit(OpCodes.Ldc_R4, 0f);
            else
                cursor.Emit(OpCodes.Ldc_I4_0);
            cursor.Emit(OpCodes.Stfld, field);
        }
        cursor.Emit(OpCodes.Ldloca, result);
        cursor.Emit(OpCodes.Call, getValue);
        cursor.Emit(OpCodes.Br, gate.Next);
    }

    private static Instruction? BranchTarget(object? operand) => operand switch
    {
        Instruction instruction => instruction,
        ILLabel label => label.Target,
        _ => null
    };
}
