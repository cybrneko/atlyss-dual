// Run the product transpilers against the installed game's IL. Never start Unity
// or install a live patch. Only inspect the instructions returned by each hook.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;

class Hooks
{
    static void Check(Type target, string name, string hook, string method, string callback)
    {
        var original = AccessTools.GetDeclaredMethods(target).Single(m => m.Name.StartsWith(name, StringComparison.Ordinal));
        var assembly = Assembly.Load("ThorMap");
        var input = PatchProcessor.GetOriginalInstructions(original);
        var transpiler = AccessTools.Method(assembly.GetType(hook), method);
        object[] args = hook == "TouchLook" ? new object[] { input } : new object[] { input, original };
        var result = (IEnumerable<CodeInstruction>)transpiler.Invoke(null, args);
        var output = result.ToList();
        var call = AccessTools.Method(assembly.GetType(hook), callback);
        if (output.Count(c => c.Calls(call)) != 1) throw new Exception("Bad hook: " + method);
        if (hook == "Controls")
        {
            int i = output.FindIndex(c => c.Calls(call));
            foreach (bool enabled in new[] { false, true })
            {
                AccessTools.Field(assembly.GetType(hook), "swapped").SetValue(null, enabled);
                var from = target == typeof(PlayerCombat) ? GamepadButton.LeftStick : GamepadButton.RightStick;
                var expected = (target == typeof(PlayerCombat)) == enabled ?
                    GamepadButton.RightStick : GamepadButton.LeftStick;
                if (!output[i-1].LoadsConstant((long)from) ||
                    !call.Invoke(null, new object[] {from}).Equals(expected))
                    throw new Exception("Incorrect action key: " + name);
            }
        }
        Console.WriteLine("OK: " + original.Name);
    }

    static void Main()
    {
        Check(typeof(CameraFunction), "Handle_CameraControl", "TouchLook", "Inject", "Apply");
        Check(typeof(PlayerCombat), "Client_Handle_WeaponSheatheControl", "Controls", "RemapAction", "Press");
        foreach (string action in new[] { "Handle_TargetingInitControl", "EndTarget" })
            Check(typeof(PlayerTargeting), "<Client_EntityTargeting>g__" + action + "|",
                  "Controls", "RemapAction", "Press");
    }
}
