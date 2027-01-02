using ArtificerHoverKeybind;
using Mono.Cecil;
using Mono.Cecil.Cil;
using MonoMod.Cil;
using MonoMod.Utils;
using System.Reflection;
using System.Runtime.Loader;

var passed = 0;
void Check(bool condition, string description)
{
    if (!condition) throw new Exception("FAIL: " + description);
    passed++;
}

HoverInputState Ready(bool toggle)
{
    var input = new HoverInputState();
    input.Sample(false, toggle, true, false);
    return input;
}

var hold = Ready(false);
hold.Sample(true, false, true, false);
Check(hold.Consume(false), "Hold requests hover while held");
Check(hold.Consume(false), "Holding survives multiple physics ticks");
hold.Sample(false, false, true, false);
Check(!hold.Consume(false), "Release stops hold hover");
hold.Sample(true, false, true, true);
Check(!hold.Consume(true), "Grounded hold cannot hover");
hold.Sample(true, false, true, false);
Check(hold.Consume(false), "Holding before walking off a ledge enables hover");

var toggle = Ready(true);
toggle.Sample(true, true, true, false);
toggle.Sample(false, true, true, false);
Check(toggle.Consume(false), "Tap entirely between physics ticks is retained");
Check(toggle.Consume(false), "One tap only toggles once");
toggle.Sample(true, true, true, false);
Check(!toggle.Consume(false), "Second press switches hover off");
toggle.Sample(true, true, true, false);
Check(!toggle.Consume(false), "Holding does not toggle repeatedly");
toggle.Sample(false, true, true, false);
toggle.Sample(true, true, true, false);
toggle.Sample(false, true, true, false);
toggle.Sample(true, true, true, false);
Check(!toggle.Consume(false), "Two complete presses cancel between physics ticks");
toggle.Sample(false, true, true, false);
toggle.Sample(true, true, true, false);
Check(toggle.Consume(false), "Third press is not lost");
Check(!toggle.Consume(true), "Landing detected in physics clears toggle");
toggle.Sample(true, true, true, false);
Check(!toggle.Consume(false), "Held key cannot retrigger toggle after landing");
toggle.Sample(false, true, true, false);
toggle.Sample(true, true, true, false);
Check(toggle.Consume(false), "Fresh airborne press after landing works");
toggle.Sample(false, true, true, true);
Check(!toggle.Consume(false), "Landing detected in Update clears toggle");

foreach (var useToggle in new[] { false, true })
{
    foreach (var reason in new[] { "menu", "chat", "rebinding", "focus loss", "death", "device switch", "ability exit", "config change" })
    {
        var input = Ready(useToggle);
        input.Sample(true, useToggle, true, false);
        Check(input.Consume(false), $"{reason}: precondition active");
        if (reason is "menu" or "chat" or "rebinding" or "focus loss" or "death")
            input.Sample(true, useToggle, false, false);
        else
            input.Reset();
        Check(!input.Consume(false), $"{reason}: clears request");
        input.Sample(true, useToggle, true, false);
        Check(!input.Consume(false), $"{reason}: held key cannot rearm");
        input.Sample(false, useToggle, true, false);
        input.Sample(true, useToggle, true, false);
        Check(input.Consume(false), $"{reason}: release and fresh press restores control");
    }
}

var mode = Ready(true);
mode.Sample(true, true, true, false);
Check(mode.Consume(false), "Mode change precondition");
mode.Sample(true, false, true, false);
Check(!mode.Consume(false), "Changing mode clears toggle and requires release");
mode.Sample(false, false, true, false);
mode.Sample(true, false, true, false);
Check(mode.Consume(false), "Hold works after mode change and rearm");

if (args.Length is < 1 or > 3 || !File.Exists(args[0]))
    throw new ArgumentException("Pass the installed game's RoR2.dll path to verify the IL patch (not the stripped NuGet DLL).");

const string mageName = "EntityStates.Mage.MageCharacterMain";
MethodDefinition GetJump(AssemblyDefinition assembly) => assembly.MainModule.Types
    .Single(t => t.FullName == mageName).Methods.Single(m => m.Name == "ProcessJump" && m.Parameters.Count == 0);

void EmitProbe(ILCursor cursor)
{
    var module = cursor.Context.Method.Module;
    var probe = new MethodReference("GetHoverRequest", module.ImportReference(typeof(bool?)),
        new TypeReference("Tests", "Probe", module, module)) { HasThis = false };
    probe.Parameters.Add(new ParameterDefinition(cursor.Context.Method.DeclaringType));
    cursor.Emit(OpCodes.Call, probe);
}

using (var assembly = AssemblyDefinition.ReadAssembly(args[0]))
{
    var method = GetJump(assembly);
    Check(method.Body.Instructions.Count > 50, "Inspecting actual implementation, not reference stubs");
    var original = method.Body.Instructions.ToArray();
    var before = original.Select(i => (i.OpCode, i.Operand)).ToArray();
    var allOtherMethods = method.DeclaringType.Methods.Where(m => m != method && m.HasBody)
        .ToDictionary(m => m, m => string.Join("\n", m.Body.Instructions));
    using var context = new ILContext(method);
    HoverIlPatch.Apply(context, EmitProbe);
    Check(method.Body.Instructions.Count > original.Length, "Custom input branch inserted");
    Check(original.Select((i, n) => i.OpCode == before[n].OpCode && Equals(i.Operand, before[n].Operand)).All(x => x),
        "Every original instruction and operand is intact, including normal jumps and state transitions");
    Check(method.Body.Instructions.Where(original.Contains).SequenceEqual(original), "Original instruction order is intact");
    Check(allOtherMethods.All(p => string.Join("\n", p.Key.Body.Instructions) == p.Value), "Other methods are untouched");
    var added = method.Body.Instructions.Except(original).ToArray();
    Check(!added.Any(i => i.Operand is MemberReference m &&
        (m.Name is "jump" or "jumpCount" or "velocity" or "jumpInputReceived")), "Patch does not write jump input/count or velocity");
    Check(added.Count(i => i.OpCode == OpCodes.Brfalse && original.Contains(i.Operand)) == 1,
        "Null callback result returns to original input selection");
    Check(added.Last().OpCode == OpCodes.Br && added.Last().Operand is Instruction destination &&
        destination.Previous.Operand is FieldReference field && field.Name == "jumpButtonState",
        "Custom result enters original airborne/falling gate");
    Check(added.Where(i => i.OpCode == OpCodes.Stfld).All(i =>
        ((FieldReference)i.Operand).DeclaringType.FullName == mageName), "Only vanilla hover bookkeeping is cleared");
}

// HookGen patches a DynamicMethodDefinition, not the original Cecil method.
// Import the real game's method without constructing objects or running Unity.
var gameDirectory = Path.GetDirectoryName(Path.GetFullPath(args[0]))!;
Assembly? ResolveGameAssembly(AssemblyLoadContext context, AssemblyName name)
{
    var path = Path.Combine(gameDirectory, name.Name + ".dll");
    return File.Exists(path) ? context.LoadFromAssemblyPath(path) : null;
}
AssemblyLoadContext.Default.Resolving += ResolveGameAssembly;
try
{
    var game = AssemblyLoadContext.Default.LoadFromAssemblyPath(Path.GetFullPath(args[0]));
    var runtimeJump = game.GetType(mageName)!.GetMethod("ProcessJump",
        BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.DeclaredOnly)!;
    using var dmd = new DynamicMethodDefinition(runtimeJump);
    var method = dmd.Definition;
    Check(method.IsStatic && method.Parameters.Count == 1 && method.Parameters[0].ParameterType.FullName == mageName,
        "Runtime wrapper passes the Mage instance as an explicit parameter");
    Check(method.DeclaringType.FullName != mageName && method.DeclaringType.Fields.Count == 0,
        "Runtime wrapper has a generated owner with no game fields");
    var original = method.Body.Instructions.ToArray();
    using var context = new ILContext(method) { ReferenceBag = RuntimeILReferenceBag.Instance };
    context.Invoke(il =>
    {
        Check(il.Instrs.Any(i => i.Operand is ILLabel), "Runtime manipulator receives MonoMod branch labels");
        HoverIlPatch.Apply(il, cursor => cursor.EmitDelegate<Func<object, bool?>>(_ => false));
    });
    Check(method.Body.Instructions.Count > original.Length, "Patch applies through the actual runtime wrapper path");
    Check(method.Body.Instructions.Where(original.Contains).SequenceEqual(original), "Runtime patch preserves original instruction order");
    Check(method.Body.Instructions.Count(i => i.OpCode == OpCodes.Call && i.Operand is MethodReference m &&
        m.DeclaringType.FullName == "EntityStates.GenericCharacterMain" && m.Name == "ProcessJump") == 1,
        "Runtime patch preserves exactly one normal jump call");
    Check(method.Body.Instructions.Where(i => i.Operand is Instruction).All(i =>
        method.Body.Instructions.Contains((Instruction)i.Operand)), "Runtime branch targets remain inside the method");
    foreach (var corruption in new[] { "receiver", "authority label", "input anchor", "field type" })
    {
        using var invalidDmd = new DynamicMethodDefinition(runtimeJump);
        using var invalidContext = new ILContext(invalidDmd.Definition);
        invalidContext.Invoke(il =>
        {
            var instructions = il.Instrs;
            var start = instructions.Single(i => i.Operand is FieldReference f && f.Name == "readOnlyLocalPlayersList");
            if (corruption == "receiver")
                il.Method.Parameters[0].ParameterType = il.Module.TypeSystem.Object;
            else if (corruption == "authority label")
                ((ILLabel)start.Previous.Operand).Target = instructions[0];
            else if (corruption == "input anchor")
                start.OpCode = OpCodes.Nop;
            else
                foreach (var field in instructions.Select(i => i.Operand).OfType<FieldReference>().Where(f => f.Name == "heldPress"))
                    field.FieldType = il.Module.TypeSystem.Int32;

            var before = instructions.Select(i => (i, i.OpCode, i.Operand)).ToArray();
            var localCount = il.Body.Variables.Count;
            bool rejected = false;
            try { HoverIlPatch.Apply(il, _ => throw new Exception("Must reject before emission")); }
            catch (InvalidOperationException) { rejected = true; }
            Check(rejected, "Runtime wrapper rejects incompatible " + corruption);
            Check(before.SequenceEqual(instructions.Select(i => (i, i.OpCode, i.Operand))) &&
                il.Body.Variables.Count == localCount, "Runtime rejection leaves IL untouched: " + corruption);
        });
    }
}
finally
{
    AssemblyLoadContext.Default.Resolving -= ResolveGameAssembly;
}

foreach (var corruption in new[] { "input anchor", "duplicate gate", "base call", "authority", "hover state", "fields" })
{
    using var assembly = AssemblyDefinition.ReadAssembly(args[0]);
    var method = GetJump(assembly);
    var instructions = method.Body.Instructions;
    if (corruption == "input anchor")
        instructions.Single(i => i.OpCode == OpCodes.Ldsfld && i.Operand is FieldReference f && f.Name == "readOnlyLocalPlayersList").OpCode = OpCodes.Nop;
    else if (corruption == "duplicate gate")
    {
        var field = method.DeclaringType.Fields.Single(f => f.Name == "jumpButtonState");
        instructions.Add(Instruction.Create(OpCodes.Ldarg_0));
        instructions.Add(Instruction.Create(OpCodes.Ldfld, field));
        instructions.Add(Instruction.Create(OpCodes.Brfalse, instructions[0]));
    }
    else if (corruption == "base call")
        instructions.Single(i => i.Operand is MethodReference m && m.Name == "ProcessJump").OpCode = OpCodes.Nop;
    else if (corruption == "authority")
        ((MethodReference)instructions.Single(i => i.Operand is MethodReference m && m.Name == "get_isAuthority").Operand).Name = "ChangedAuthority";
    else if (corruption == "hover state")
        instructions.Single(i => i.OpCode == OpCodes.Newobj && i.Operand is MethodReference m && m.DeclaringType.Name == "JetpackOn").OpCode = OpCodes.Nop;
    else
        method.DeclaringType.Fields.Remove(method.DeclaringType.Fields.Single(f => f.Name == "heldPress"));

    var before = string.Join("\n", instructions);
    var localsBefore = method.Body.Variables.Count;
    using var context = new ILContext(method);
    bool rejected = false;
    try { HoverIlPatch.Apply(context, EmitProbe); }
    catch (InvalidOperationException) { rejected = true; }
    Check(rejected, $"Reject incompatible {corruption}");
    Check(before == string.Join("\n", instructions) && method.Body.Variables.Count == localsBefore,
        $"Incompatible {corruption} leaves the method untouched");
}

// Publicized reference assemblies can compile calls to private/protected game APIs
// that fail at runtime. Check every direct game member reference against the real DLL.
var pluginPath = args.Length >= 2 ? args[1] : "src/ArtificerHoverKeybind/bin/Release/netstandard2.1/ArtificerHoverKeybind.dll";
const string helperGuid = "com.icejaw.hopoofeathertesthelper";
using (var resolver = new DefaultAssemblyResolver())
{
    resolver.AddSearchDirectory(gameDirectory);
    using var plugin = AssemblyDefinition.ReadAssembly(pluginPath, new ReaderParameters { AssemblyResolver = resolver });
    Check(!plugin.MainModule.AssemblyReferences.Any(reference => reference.Name == "HopooFeatherTestHelper") &&
        !plugin.MainModule.Types.Any(type => type.Name == "TemporaryFeatherShortcut") &&
        !plugin.MainModule.Types.SelectMany(type => type.CustomAttributes)
            .Any(attribute => attribute.AttributeType.FullName == "BepInEx.BepInDependency" &&
                attribute.ConstructorArguments[0].Value as string == helperGuid),
        "Release has no embedded or required Feather helper");
    Check(!ReadsFeatherKey(plugin), "Release has no hard-coded P shortcut");
    var members = plugin.MainModule.GetMemberReferences().Where(m => m.DeclaringType.Scope.Name == "RoR2").ToArray();
    Check(!members.Any(member =>
        (member.DeclaringType.FullName == "RoR2.Inventory" && member.Name.StartsWith("GiveItem", StringComparison.Ordinal)) ||
        (member.DeclaringType.FullName == "RoR2.RoR2Content/Items" && member.Name == "Feather")),
        "Release has no Feather grant code");
    CheckGameApi(plugin);

    if (args.Length == 3)
    {
        using var helper = AssemblyDefinition.ReadAssembly(args[2], new ReaderParameters { AssemblyResolver = resolver });
        var entry = helper.MainModule.Types.Single(type => type.BaseType?.FullName == "BepInEx.BaseUnityPlugin");
        Check(entry.CustomAttributes.Any(attribute => attribute.AttributeType.FullName == "BepInEx.BepInPlugin" &&
            attribute.ConstructorArguments[0].Value as string == helperGuid), "Helper has its own BepInEx plugin ID");
        Check(!helper.MainModule.AssemblyReferences.Any(reference => reference.Name == plugin.Name.Name) &&
            !entry.CustomAttributes.Any(attribute => attribute.AttributeType.FullName == "BepInEx.BepInDependency"),
            "Helper loads independently of the hover plugin");
        Check(ReadsFeatherKey(helper), "Helper listens for a P press");
        CheckGameApi(helper);
    }
}

bool ReadsFeatherKey(AssemblyDefinition assembly)
{
    const int keyCodeP = 112; // UnityEngine.KeyCode.P
    return assembly.MainModule.GetTypes().SelectMany(type => type.Methods).Where(method => method.HasBody)
        .SelectMany(method => method.Body.Instructions).Any(instruction =>
            instruction.Operand is MethodReference call && call.DeclaringType.FullName == "UnityEngine.Input" &&
            call.Name == "GetKeyDown" && instruction.Previous?.MatchLdcI4(keyCodeP) == true);
}

void CheckGameApi(AssemblyDefinition assembly)
{
    var gameMembers = assembly.MainModule.GetMemberReferences().Where(m => m.DeclaringType.Scope.Name == "RoR2").ToArray();
    Check(gameMembers.Length > 0, assembly.Name.Name + " has game API references to verify");
    foreach (var member in gameMembers)
    {
        Check(member switch
        {
            MethodReference method => method.Resolve() is { IsPublic: true },
            FieldReference field => field.Resolve() is { IsPublic: true },
            _ => false
        }, "Game API exists and is public: " + member.FullName);
    }
}

Console.WriteLine($"PASS: {passed} input, game-assembly, and API checks. In-game and multiplayer testing still required.");
