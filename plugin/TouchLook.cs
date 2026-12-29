using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Reflection.Emit;
using HarmonyLib;
using UnityEngine;

static class TouchLook
{
    // ATLYSS applies its live camera sensitivity after combining both inputs.
    const float UnitsPerPixel = .025f;
    const int PacketSize = 36;
    static readonly byte[] packet = new byte[PacketSize];
    static byte[] token;
    static Socket receiver;
    static bool accepted;

    public static void Start(string folder)
    {
        try
        {
            var target = AccessTools.Method(typeof(CameraFunction), "Handle_CameraControl");
            new Harmony("atlyss.dual.touch").Patch(target, transpiler:
                new HarmonyMethod(typeof(TouchLook), nameof(Inject)));
            receiver = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp);
            receiver.Bind(new IPEndPoint(IPAddress.Loopback, 0));
            receiver.Blocking = false;
            token = Guid.NewGuid().ToByteArray();
            string key = BitConverter.ToString(token).Replace("-", "");
            File.WriteAllText(folder + "/touch.part", ((IPEndPoint)receiver.LocalEndPoint).Port + " " + key);
            File.Move(folder + "/touch.part", folder + "/touch");
            Debug.Log("[Thor] touch camera ready");
        }
        catch (Exception ex)
        {
            Stop();
            Debug.LogWarning("[Thor] touch camera unavailable: " + ex.Message);
        }
    }

    public static void Stop()
    {
        if (receiver != null) receiver.Dispose();
        receiver = null;
        accepted = false;
    }

    // Insert immediately before the game adds final vertical input to pitch.
    // Both axis assignment and the stock menu/dialog gates have already run.
    static IEnumerable<CodeInstruction> Inject(IEnumerable<CodeInstruction> instructions)
    {
        var codes = new List<CodeInstruction>(instructions);
        var pitch = AccessTools.Field(typeof(CameraFunction), "_RotX");
        var horizontal = AccessTools.Field(typeof(CameraFunction), "finalInputX");
        var vertical = AccessTools.Field(typeof(CameraFunction), "finalInputZ");
        var apply = AccessTools.Method(typeof(TouchLook), nameof(Apply));
        int insertion = -1;
        for (int i = 0; i + 5 < codes.Count; i++)
        {
            if (codes[i].opcode != OpCodes.Ldarg_0 || codes[i + 1].opcode != OpCodes.Ldarg_0 ||
                !codes[i + 2].LoadsField(pitch) || codes[i + 3].opcode != OpCodes.Ldarg_0 ||
                !codes[i + 4].LoadsField(vertical)) continue;
            if (insertion >= 0) throw new InvalidOperationException("Ambiguous ATLYSS camera input");
            insertion = i;
        }
        if (insertion < 0) throw new InvalidOperationException("ATLYSS camera input has changed");
        var first = new CodeInstruction(OpCodes.Ldarg_0);
        first.labels.AddRange(codes[insertion].labels);
        codes[insertion].labels.Clear();
        codes.InsertRange(insertion, new[] {
            first,
            new CodeInstruction(OpCodes.Ldarg_0),
            new CodeInstruction(OpCodes.Ldflda, horizontal),
            new CodeInstruction(OpCodes.Ldarg_0),
            new CodeInstruction(OpCodes.Ldflda, vertical),
            new CodeInstruction(OpCodes.Call, apply)
        });
        return codes;
    }

    static void Apply(CameraFunction camera, ref float horizontal, ref float vertical)
    {
        bool available = Controls.Aiming && camera == CameraFunction._current && camera._CameraFollowObj &&
            !camera._unlockedCamera && !camera._initCameraOverride &&
            Application.isFocused && Time.timeScale > 0 &&
            TabMenu._current && !TabMenu._current._isOpen &&
            Player._mainPlayer && !Player._mainPlayer._inChat &&
            SettingsManager._current && !SettingsManager._current._isOpen &&
            camera.inputSensitivity > 0;
        Vector2 delta = Drain(available);
        if (!available || delta == Vector2.zero) return;
        var input = InputControlManager.current;

        float gain = UnitsPerPixel * Controls.Sensitivity;
        horizontal += delta.x * gain * (input._invert_altHoriz ? -1 : 1);
        vertical += delta.y * gain * (input._invert_vertHoriz ? -1 : 1);
    }

    // LateUpdate also drains frames in which the camera never reached Apply.
    public static void DiscardUnused()
    {
        if (lastCameraFrame != Time.frameCount) Drain(false);
    }

    static int lastCameraFrame = -1;

    static Vector2 Drain(bool available)
    {
        if (!available) accepted = false;
        if (receiver == null) return Vector2.zero;
        if (available) lastCameraFrame = Time.frameCount;
        Vector2 delta = Vector2.zero;
        long now = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        try
        {
            for (int i = 0; i < 128 && receiver.Available > 0; i++)
            {
                if (receiver.Receive(packet) != PacketSize) continue;
                if (!MatchesToken()) continue;
                long age = now - BitConverter.ToInt64(packet, 16);
                int kind = BitConverter.ToInt32(packet, 24);
                if (kind == 0) accepted = available && age >= -5 && age <= 85;
                else if (kind == 2) accepted = false;
                else if (kind == 1 && accepted && age >= -5 && age <= 85)
                {
                    float x = BitConverter.ToSingle(packet, 28);
                    float y = BitConverter.ToSingle(packet, 32);
                    if (Mathf.Abs(x) <= 1240 && Mathf.Abs(y) <= 1080)
                        delta += new Vector2(x, y);
                }
            }
        }
        catch (SocketException ex)
        {
            if (ex.SocketErrorCode != SocketError.WouldBlock)
            {
                Debug.LogWarning("[Thor] touch receiver closed: " + ex.Message);
                Stop();
            }
        }
        return delta;
    }

    static bool MatchesToken()
    {
        for (int i = 0; i < token.Length; i++)
            if (packet[i] != token[i]) return false;
        return true;
    }
}
