using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Pooled score popup (+20, +300...): legacy UI Text on the HUD canvas
/// (the same rendering path HUD uses), positioned by converting the world
/// position to screen/canvas coordinates. Rises and fades over ~1.1s.
/// </summary>
[RequireComponent(typeof(RectTransform))]
public class FloatingText : MonoBehaviour
{
    private Text txt;
    private RectTransform rt;
    private float life;
    private bool playing;
    private Color baseColor;

    public bool IsFree => !playing;

    public void Build()
    {
        if (txt != null) return;
        rt = GetComponent<RectTransform>();
        if (rt == null) rt = gameObject.AddComponent<RectTransform>();
        rt.anchorMin = new Vector2(0.5f, 0.5f);
        rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.sizeDelta = new Vector2(300f, 64f);

        txt = gameObject.AddComponent<Text>();
        Font font = Font.CreateDynamicFontFromOSFont(new[] { "Arial", "Helvetica", "sans-serif" }, 42);
        if (font != null)
        {
            font.RequestCharactersInTexture("+0123456789", 32, FontStyle.Bold);
            txt.font = font;
        }
        txt.fontSize = 32;
        txt.fontStyle = FontStyle.Bold;
        txt.alignment = TextAnchor.MiddleCenter;
        txt.horizontalOverflow = HorizontalWrapMode.Overflow;
        txt.verticalOverflow = VerticalWrapMode.Overflow;
        txt.raycastTarget = false;
        Outline outline = gameObject.AddComponent<Outline>();
        outline.effectColor = new Color(0f, 0f, 0f, 0.9f);
        outline.effectDistance = new Vector2(1.5f, -1.5f);
        gameObject.SetActive(false);
    }

    public void Play(Vector3 worldPosition, string content, Color color)
    {
        Build();
        Camera cam = Camera.main;
        Vector3 sp = cam != null ? cam.WorldToScreenPoint(worldPosition) : Vector3.zero;
        float x = (sp.x / Mathf.Max(1f, Screen.width) - 0.5f) * 1920f;
        float y = (sp.y / Mathf.Max(1f, Screen.height) - 0.5f) * 1080f;
        rt.anchoredPosition = new Vector2(x, y);
        if (txt.font != null) txt.font.RequestCharactersInTexture(content, 32, FontStyle.Bold);
        txt.text = content;
        baseColor = color;
        txt.color = color;
        life = 1.1f;
        playing = true;
        gameObject.SetActive(true);
    }

    private void Update()
    {
        if (!playing) return;
        life -= Time.deltaTime;
        rt.anchoredPosition += Vector2.up * (130f * Time.deltaTime);
        float t = Mathf.Clamp01(life / 1.1f);
        Color c = baseColor;
        c.a = t;
        txt.color = c;
        if (life <= 0f)
        {
            playing = false;
            gameObject.SetActive(false);
        }
    }
}
