using System;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using System.Reflection.Emit;
using System.IO;
using BepInEx.Configuration;
using HarmonyLib;
using UnityEngine;
using UnityEngine.UI;

static class Controls
{
    static ConfigFile file;
    static ConfigEntry<bool> aiming, swap;
    static ConfigEntry<float> multiplier;
    static Toggle touch, clicks;
    static Slider slider;
    static bool swapped;
    public static bool Aiming { get; private set; } = true;
    public static float Sensitivity { get; private set; } = 1f;

    public static void Start(string folder)
    {
        try
        {
            file = new ConfigFile(Path.Combine(folder, "controls/controls.cfg"), false);
            file.SaveOnConfigSet = false;
            aiming = file.Bind("Controls", "Touch Aiming", true);
            multiplier = file.Bind("Controls", "Touch Aiming Sensitivity", 1f,
                new ConfigDescription("Multiplier on the stock camera sensitivity.",
                    new AcceptableValueRange<float>(.1f, 3f)));
            swap = file.Bind("Controls", "Swap Lock-On / Sheathe", false);
            Aiming = aiming.Value;
            Sensitivity = multiplier.Value;
            swapped = swap.Value;
            var patches = new Harmony("atlyss.dual.controls");
            PatchActions();
            patches.Patch(AccessTools.Method(typeof(SettingsManager), "Save_SettingsData"),
                postfix: new HarmonyMethod(typeof(Controls), nameof(Apply)));
            patches.Patch(AccessTools.Method(typeof(SettingsManager), "Close_SettingsMenu"),
                postfix: new HarmonyMethod(typeof(Controls), nameof(Restore)));
            patches.Patch(AccessTools.Method(typeof(SettingsManager), "Start"),
                prefix: new HarmonyMethod(typeof(Controls), nameof(AddRows)));
        }
        catch (Exception ex) { Debug.LogError("[Thor] Controls initialization: " + ex); }
    }

    // Widget changes preview immediately. Only native Apply commits them.
    static void Apply()
    {
        if (!touch || !slider || !clicks) return;
        if (aiming.Value == Aiming && multiplier.Value == Sensitivity && swap.Value == swapped) return;
        aiming.Value = Aiming;
        multiplier.Value = Sensitivity;
        swap.Value = swapped;
        try { file.Save(); }
        catch (Exception ex) { Debug.LogError("[Thor] Save controls: " + ex); }
    }

    static void Restore()
    {
        if (touch) touch.isOn = aiming.Value;
        if (slider) slider.value = Mathf.Round(multiplier.Value * 10);
        if (clicks) clicks.isOn = swap.Value;
    }

    // A global swap would also move inventory sorting, UI reset and camera recenter.
    // Limit substitution to the weapon hold and the lock-on acquire/release queries.
    static void PatchActions()
    {
        var actions = new Harmony("atlyss.dual.stickActions");
        try
        {
            var patch = new HarmonyMethod(typeof(Controls), nameof(RemapAction));
            actions.Patch(AccessTools.Method(typeof(PlayerCombat), "Client_Handle_WeaponSheatheControl"),
                transpiler: patch);
            foreach (string local in new[] { "Handle_TargetingInitControl", "EndTarget" })
            {
                // Local function ordinals change between builds.
                string prefix = "<Client_EntityTargeting>g__" + local + "|";
                var target = AccessTools.GetDeclaredMethods(typeof(PlayerTargeting))
                    .Find(method => method.Name.StartsWith(prefix, StringComparison.Ordinal));
                if (target == null) throw new MissingMethodException(prefix);
                actions.Patch(target, transpiler: patch);
            }
        }
        catch (Exception)
        {
            actions.UnpatchSelf();
            throw;
        }
    }

    static IEnumerable<CodeInstruction> RemapAction(IEnumerable<CodeInstruction> instructions,
        MethodBase __originalMethod)
    {
        bool weapon = __originalMethod.DeclaringType == typeof(PlayerCombat);
        var click = weapon ? GamepadButton.LeftStick : GamepadButton.RightStick;
        var query = AccessTools.Method(typeof(GamepadInput), weapon ? "GetButton" : "GetButtonDown");
        var code = new List<CodeInstruction>(instructions);
        int index = -1;
        for (int i = 1; i < code.Count; i++)
        {
            if (!code[i].Calls(query) || !code[i-1].LoadsConstant((long)click)) continue;
            if (index >= 0) throw new InvalidOperationException("Duplicate stick action");
            index = i;
        }
        if (index < 0) throw new MissingMethodException(__originalMethod.Name + " stick click");
        code.Insert(index, new CodeInstruction(OpCodes.Call, AccessTools.Method(typeof(Controls), nameof(Press))));
        return code;
    }

    static GamepadButton Press(GamepadButton button)
    {
        if (!swapped) return button;
        return button == GamepadButton.LeftStick ? GamepadButton.RightStick : GamepadButton.LeftStick;
    }

    // Start caches SettingsCell descendants in sibling order for native navigation.
    static void AddRows(SettingsManager __instance)
    {
        try { BuildRows(__instance); }
        catch (Exception ex) { Debug.LogError("[Thor] Cannot extend Controls: " + ex); }
    }

    static void BuildRows(SettingsManager manager)
    {
        var template = manager._invertXAxisToggle.GetComponentInParent<SettingsCell>(true);
        var parent = template.transform.parent;
        if (parent.Find("ThorAim")) return;
        var camera = parent.Find("_cell_cameraSensitivity").GetComponent<SettingsCell>();
        var last = parent.Find("_cell_invertYCameraAxis");
        int index = last.GetSiblingIndex() + 1;
        var enabled = Copy(template, "ThorAim", "Touch Aiming", index);
        var speed = Copy(camera, "ThorSpeed", "Touch Aiming Sensitivity", index + 1);
        var clicksRow = Copy(template, "ThorClicks", "Swap Lock-On / Sheathe", index + 2);

        touch = enabled._setToggle;
        clicks = clicksRow._setToggle;
        slider = speed._setSlider;
        touch.onValueChanged = new Toggle.ToggleEvent();
        clicks.onValueChanged = new Toggle.ToggleEvent();
        touch.isOn = Aiming;
        clicks.isOn = swapped;
        touch.onValueChanged.AddListener(value => Aiming = value);
        clicks.onValueChanged.AddListener(value => swapped = value);
        BindDiagram(parent);

        var label = speed.transform.Find("Text_02").GetComponent<Text>();
        slider.onValueChanged = new Slider.SliderEvent();
        slider.minValue = 1;
        slider.maxValue = 30;
        slider.wholeNumbers = true;
        speed._onButtonDownSlider = true;
        speed._sliderDragModifier = 1;
        speed._resetValue = 10;
        speed._enableResetValue = true;
        slider.value = Mathf.Round(Sensitivity * 10);
        Action show = () => label.text = (slider.value / 10f).ToString("0.0", CultureInfo.InvariantCulture) + "x";
        show();
        slider.onValueChanged.AddListener(value => { Sensitivity = value / 10f; show(); });
        var reset = speed.GetComponentInChildren<Button>(true);
        reset.onClick = new Button.ButtonClickedEvent();
        reset.onClick.AddListener(() => slider.value = speed._resetValue);
        Debug.Log("[Thor] input controls added");
    }

    static void BindDiagram(Transform parent)
    {
        var layout = parent.Find("INPUT_GAMEPAD/_gamepadLayout_01");
        if (!layout) return;
        var left = layout.Find("_refIco_leftStick_01/_text_leftStick");
        var right = layout.Find("_refIco_rightStick_01/_text_rightStick");
        if (!left || !right) return;
        var l = left.GetComponent<Text>();
        var r = right.GetComponent<Text>();
        string ls = l.text, rs = r.text;
        int a = ls.LastIndexOf('\n'), b = rs.LastIndexOf('\n');
        if (a < 0 || b < 0) return;
        var icon = (RectTransform)right.parent;
        var position = icon.anchoredPosition;
        Action update = () => {
            // Leave Movement and Reposition Camera on their original axes.
            l.text = swapped ? ls.Substring(0, a) + rs.Substring(b) : ls;
            r.text = swapped ? rs.Substring(0, b) + ls.Substring(a) : rs;
            // The longer sheathe label needs room on the right.
            icon.anchoredPosition = position + (swapped ? Vector2.left * 32 : Vector2.zero);
        };
        clicks.onValueChanged.AddListener(value => update());
        update();
    }

    static SettingsCell Copy(SettingsCell source, string name, string label, int index)
    {
        var row = UnityEngine.Object.Instantiate(source, source.transform.parent, false);
        row.name = name;
        row.transform.SetSiblingIndex(index);
        row.transform.Find("Text").GetComponent<Text>().text = label;
        row._menuPosition.y += ((RectTransform)row.transform).rect.height * (index - source.transform.GetSiblingIndex());
        return row;
    }
}
