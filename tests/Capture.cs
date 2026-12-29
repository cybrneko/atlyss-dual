// Optional UI driver for an isolated copy with throwaway saves only.
// Never include this plugin in the packages. Commands use the native menu buttons.
using System;
using System.IO;
using UnityEngine;
using UnityEngine.UI;

[BepInEx.BepInPlugin("atlyss.dual.capture", "ATLYSS menu capture driver", "1.0.0")]
public class Capture : BepInEx.BaseUnityPlugin
{
    string command;
    float next;

    void Awake()
    {
        var folder = Environment.GetEnvironmentVariable("THOR_MAP");
        if (!string.IsNullOrEmpty(folder)) command = Path.Combine(folder, "capture");
    }

    void Update()
    {
        if (command == null || Time.unscaledTime < next) return;
        next = Time.unscaledTime + .2f;
        if (!File.Exists(command)) return;
        string action = File.ReadAllText(command).Trim();
        if (action == "last")
        {
            SettingsManager._current.SelectedInputCell = 6;
            File.Delete(command);
            return;
        }
        if (action == "quit")
        {
            File.Delete(command);
            Application.Quit();
            return;
        }
        if (action == "controls") action = "Button_controlTab";
        else if (action == "settings") action = "_button_settings";
        else if (action == "back") action = "Button_cancelSettings";
        else if (action == "single") action = "_button_singleplay";
        else if (action == "select") action = "_button_select";
        else return;
        foreach (var button in FindObjectsOfType<Button>())
        {
            if (button.name != action || !button.IsInteractable()) continue;
            File.Delete(command);
            button.onClick.Invoke();
            return;
        }
    }
}
