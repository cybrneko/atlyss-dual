using System.IO;
using UnityEngine;
using UnityEngine.UI;

// Paint static backgrounds once, while the menu artwork is resident.
// SDL retains both textures across Unity scene unloads.
static class Backdrop
{
    const int Width = 1240, Height = 1080;
    public static bool Prepare(string directory)
    {
        Image eye = null;
        Sprite stone = null;
        foreach (var image in Resources.FindObjectsOfTypeAll<Image>())
        {
            if (image.name == "_charSelect_illuminatiEye") eye = image;
            if (!stone && image.sprite && image.sprite.name == "bk_04") stone = image.sprite;
            if (eye && stone) break;
        }
        if (!eye || !stone) return false;

        var camera = new GameObject("Lower display artwork", typeof(Camera)).GetComponent<Camera>();
        var target = RenderTexture.GetTemporary(Width, Height, 0, RenderTextureFormat.ARGB32);
        var previous = RenderTexture.active;
        var texture = new Texture2D(Width, Height, TextureFormat.RGBA32, false);
        try
        {
            camera.enabled = false;
            camera.orthographic = true;
            camera.orthographicSize = Height / 2;
            camera.cullingMask = 1 << 31;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color32(28, 24, 34, 255);
            camera.allowHDR = false;
            camera.transform.position = new Vector3(-18000, -18000, -18000);
            camera.targetTexture = target;
            var canvas = new GameObject("Backdrop", typeof(Canvas)).GetComponent<Canvas>();
            canvas.gameObject.layer = 31;
            canvas.transform.SetParent(camera.transform, false);
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.transform.localPosition = Vector3.forward * 2;
            ((RectTransform)canvas.transform).sizeDelta = new Vector2(Width, Height);
            var panel = Graphic(canvas.transform, stone, new Vector2(Width, Height));
            panel.type = Image.Type.Sliced;
            panel.pixelsPerUnitMultiplier = .32f;
            panel.color = new Color32(49, 43, 52, 255);
            Save(camera, texture, directory + "/stone");

            var center = Graphic(canvas.transform, eye.sprite, eye.rectTransform.rect.size);
            center.preserveAspect = eye.preserveAspect;
            center.rectTransform.localScale = Vector3.one * 1.85f;
            center.color = new Color(.86f, .81f, .76f, .46f);
            foreach (var part in eye.GetComponentsInChildren<Image>(true))
            {
                if (part.transform.parent != eye.transform || !part.sprite || part.sprite.name != "icoDec_eye00") continue;
                var detail = Graphic(center.transform, part.sprite, part.rectTransform.rect.size);
                detail.rectTransform.anchoredPosition = part.rectTransform.anchoredPosition;
                detail.rectTransform.localRotation = part.rectTransform.localRotation;
                detail.rectTransform.localScale = part.rectTransform.localScale;
                detail.color = center.color;
            }
            Save(camera, texture, directory + "/idle");
            Debug.Log("[Thor] lower backdrop " + stone.name + " / " + eye.sprite.name);
            return true;
        }
        finally
        {
            RenderTexture.active = previous;
            camera.targetTexture = null;
            RenderTexture.ReleaseTemporary(target);
            Object.Destroy(texture);
            Object.Destroy(camera.gameObject);
        }
    }

    static Image Graphic(Transform parent, Sprite sprite, Vector2 size)
    {
        var image = new GameObject(sprite.name, typeof(Image)).GetComponent<Image>();
        image.gameObject.layer = 31;
        image.transform.SetParent(parent, false);
        image.rectTransform.sizeDelta = size;
        image.sprite = sprite;
        return image;
    }

    static void Save(Camera camera, Texture2D pixels, string file)
    {
        Canvas.ForceUpdateCanvases();
        camera.Render();
        RenderTexture.active = camera.targetTexture;
        pixels.ReadPixels(new Rect(0, 0, Width, Height), 0, 0, false);
        File.WriteAllBytes(file + ".part", pixels.GetRawTextureData());
        File.Move(file + ".part", file);
    }
}
