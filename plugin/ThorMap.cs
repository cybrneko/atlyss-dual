using System;
using System.IO;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;
using TMPro;

public sealed class ThorMap : MonoBehaviour
{
    const int Size = 1024;
    const int FrameHeight = 768;
    readonly byte[] pixels = new byte[Size * FrameHeight * 4];
    FrameChannel channel;
    const int Layer = 31;
    RectTransform source;
    CanvasGroup hide;
    RawImage original, mirror;
    Camera view;
    RenderTexture frame, map;
    int width, height;
    float next;
    bool pending, visible;
    readonly RectTransform[] clock = new RectTransform[3];
    readonly Vector2[] positions = new Vector2[3];

    Image card, lowerCard;
    TextMeshProUGUI title, lowerTitle;
    CanvasGroup titleGroup;

    // The backdrop also owns the clock and peer count. Copy its graphic alone.
    void PrepareTitle(Canvas canvas)
    {
        card = source.parent.GetComponent<Image>();
        title = source.parent.Find("_mapNameCard_text").GetComponent<TextMeshProUGUI>();
        if (!card || !title || title.GetComponent<CanvasGroup>())
            throw new InvalidOperationException("Unexpected area card");
        lowerCard = new GameObject("Area name", typeof(Image)).GetComponent<Image>();
        lowerCard.transform.SetParent(canvas.transform, false);
        lowerCard.gameObject.layer = Layer;
        lowerCard.sprite = card.sprite;
        lowerCard.type = card.type;
        lowerCard.material = card.material;
        lowerCard.raycastTarget = false;
        lowerCard.rectTransform.sizeDelta = card.rectTransform.rect.size;
        lowerCard.rectTransform.localScale = Vector3.one * Scale;
        lowerCard.rectTransform.anchoredPosition = new Vector2(0, 323);
        lowerTitle = Instantiate(title, lowerCard.transform, false);
        lowerTitle.raycastTarget = false;
        foreach (var t in lowerTitle.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = Layer;
        titleGroup = title.gameObject.AddComponent<CanvasGroup>();
    }

    const float Scale = 864f / 250f;

    void SetUpperMapHidden(bool lower)
    {
        if (hide) hide.alpha = lower ? 0 : 1;
        if (titleGroup) titleGroup.alpha = lower ? 0 : 1;
        if (card) card.enabled = !lower;
        for (int i = 0; i < clock.Length; i++)
            if (clock[i]) clock[i].anchoredPosition = positions[i] + (lower ? new Vector2(-243, -8) : Vector2.zero);
    }
    public static void Attach(GameObject widget)
    {
        string path = Environment.GetEnvironmentVariable("THOR_MAP");
        if (!widget || !widget.transform.parent || !widget.transform.parent.parent || String.IsNullOrEmpty(path)) return;
        var mod = widget.transform.parent.parent.gameObject.AddComponent<ThorMap>();
        mod.source = widget.transform.parent as RectTransform;
        mod.channel = new FrameChannel(path);
    }


    void Setup()
    {
        original = source.GetComponentInChildren<RawImage>(true);
        if (!original || source.name != "_minimapOverlay" || source.childCount != 1 ||
            original.transform.parent != source || original.transform.childCount != 1)
            throw new InvalidOperationException("Unexpected minimap hierarchy");
        view = new GameObject("Thor camera", typeof(Camera)).GetComponent<Camera>();
        view.enabled = false;
        view.orthographicSize = FrameHeight * .5f;
        view.orthographic = true;
        view.cullingMask = 1 << Layer;
        view.clearFlags = CameraClearFlags.SolidColor;
        view.backgroundColor = Color.clear;
        view.allowHDR = false;
        view.transform.position = new Vector3(-20000, -20000, -20000);
        frame = new RenderTexture(Size, FrameHeight, 24, RenderTextureFormat.ARGB32);
        view.targetTexture = frame;
        var canvas = new GameObject("Thor canvas", typeof(Canvas)).GetComponent<Canvas>();
        canvas.transform.SetParent(view.transform, false);
        canvas.gameObject.layer = Layer;
        canvas.renderMode = RenderMode.WorldSpace;
        canvas.transform.localPosition = Vector3.forward * 2;
        ((RectTransform)canvas.transform).sizeDelta = new Vector2(Size, FrameHeight);
        canvas.worldCamera = view;

        var copy = Instantiate(source, canvas.transform, false);
        foreach (var t in copy.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = Layer;
        copy.anchorMin = copy.anchorMax = copy.pivot = Vector2.one * .5f;
        copy.anchoredPosition3D = Vector3.down * 57;
        copy.localScale = Vector3.one * Scale;
        copy.gameObject.SetActive(true);
        mirror = copy.GetComponentInChildren<RawImage>(true);
        string[] names = { "_dayNightPendulum", "_icon_dayNightCycle", "_text_gameTime" };
        for (int i = 0; i < clock.Length; i++)
        {
            clock[i] = source.parent.Find(names[i]) as RectTransform;
            if (clock[i]) positions[i] = clock[i].anchoredPosition;
        }
        PrepareTitle(canvas);
        hide = source.gameObject.AddComponent<CanvasGroup>();
    }

    void LateUpdate()
    {
        if (Time.unscaledTime < next || pending) return;
        next = Time.unscaledTime + .05f;
        try
        {
            if (!source) { enabled = false; return; }
            if (!channel.Ready) throw new IOException("Lower display unavailable");
            if (!view) Setup();
            if (!source.gameObject.activeInHierarchy || !original.isActiveAndEnabled ||
                source.parent.GetComponentInParent<CanvasGroup>() is CanvasGroup group && group.alpha <= 0)
            {
                if (visible) channel.Blank();
                visible = false;
                SetUpperMapHidden(false);
                return;
            }
            var rt = original.texture as RenderTexture;
            if (rt && rt != map)
            {
                Restore();
                map = rt;
                width = rt.width;
                height = rt.height;
                Resize(Size, Size);
                return;
            }
            lowerTitle.text = title.text;
            lowerTitle.color = title.color;
            lowerCard.color = card.color;
            mirror.texture = original.texture;
            mirror.uvRect = original.uvRect;
            mirror.color = original.color;
            mirror.transform.localRotation = original.transform.localRotation;
            mirror.rectTransform.anchoredPosition = original.rectTransform.anchoredPosition;
            if (!channel.CanSend(Time.unscaledTime)) return;
            if (!visible) Canvas.ForceUpdateCanvases();
            view.Render();
            pending = true;
            AsyncGPUReadback.Request(frame, 0, TextureFormat.RGBA32, Publish);
        }
        catch (Exception ex) { Fail(ex); }
    }

    void Publish(AsyncGPUReadbackRequest request)
    {
        pending = false;
        if (!this || !isActiveAndEnabled || !hide || !map) return;
        try
        {
            if (!source || !original || !original.isActiveAndEnabled || !title || !card) return;
            if (request.hasError) throw new IOException("GPU readback failed");
            request.GetData<byte>().CopyTo(pixels);
            bool retried = channel.Recovering;
            channel.Publish(pixels);
            if (retried) Debug.Log("[Thor] Lower map transfer resumed");
            if (!visible) Debug.Log("[Thor] published " + map.width + "x" + map.height);
            visible = true;
            SetUpperMapHidden(true);
        }
        catch (Exception ex) { Fail(ex); }
    }

    void Resize(int w, int h)
    {
        map.Release();
        map.width = w;
        map.height = h;
        if (!map.Create()) throw new Exception("Map texture allocation failed");
    }

    void Restore()
    {
        if (map && (map.width != width || map.height != height)) Resize(width, height);
        map = null;
    }

    void Fail(Exception ex)
    {
        pending = false;
        if (ex is IOException || ex is UnauthorizedAccessException)
        {
            if (!channel.Recovering) Debug.LogWarning("[Thor] Retrying map transfer: " + ex);
            bool fallback = channel.Retry(Time.unscaledTime);
            next = channel.RetryAt;
            if (fallback && visible)
            {
                Debug.LogWarning("[Thor] Showing upper map until the lower display recovers");
                SetUpperMapHidden(false);
                visible = false;
                ClearLower();
            }
            return;
        }
        Debug.LogError("[Thor] " + ex);
        enabled = false;
    }

    void OnDisable()
    {
        SetUpperMapHidden(false);
        if (hide) Destroy(hide);
        if (titleGroup) Destroy(titleGroup);
        if (view) Destroy(view.gameObject);
        if (frame) Destroy(frame);
        Restore();
        visible = false;
        ClearLower();
    }

    void ClearLower()
    {
        if (channel == null || !channel.Ready) return;
        try { channel.Blank(); }
        catch (IOException ex) { Debug.LogWarning(ex.Message); }
        catch (UnauthorizedAccessException ex) { Debug.LogWarning(ex.Message); }
    }
}

[BepInEx.BepInPlugin("atlyss.dual.map", "Thor Map", "0.1.0")]
public sealed class MapPlugin : BepInEx.BaseUnityPlugin
{
    InGameUI current;
    bool artworkReady;
    string folder;
    void Awake()
    {
        folder = Environment.GetEnvironmentVariable("THOR_MAP");
        if (!String.IsNullOrEmpty(folder))
        {
            Controls.Start(folder);
            TouchLook.Start(folder);
        }
    }
    void LateUpdate() { TouchLook.DiscardUnused(); }
    void OnDestroy() { TouchLook.Stop(); }
    float next;
    void Update()
    {
        if (Time.unscaledTime < next) return;
        next = Time.unscaledTime + .5f;
        if (String.IsNullOrEmpty(folder)) return;
        if (!artworkReady)
        {
            try { artworkReady = Backdrop.Prepare(folder); }
            catch (Exception ex) { Debug.LogWarning("[Thor] " + ex); artworkReady = true; }
        }
        var ui = InGameUI._current;
        if (!ui || current == ui) return;
        current = ui;
        var field = typeof(InGameUI).GetField("_minimapImage",
            System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
        ThorMap.Attach(field == null ? null : field.GetValue(ui) as GameObject);
    }
}
