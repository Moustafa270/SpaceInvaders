using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Builds the full HUD in code (Canvas + legacy UI Text) so no inspector
/// wiring is needed: score / high score / wave / lives / centre messages.
/// </summary>
[RequireComponent(typeof(Canvas))]
public class HUD : MonoBehaviour
{
    private Text scoreText;
    private Text highText;
    private Text waveText;
    private Text livesText;
    private Text shotText;
    private Text messageText;
    private Text subMessageText;
    private GameObject bossRoot;
    private RectTransform bossFill;
    private Text bossNameText;

    private void Awake()
    {
        if (Application.isPlaying) Build();
    }

    private void Build()
    {
        Canvas canvas = GetComponent<Canvas>();
        if (canvas == null) canvas = gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 10;

        CanvasScaler scaler = GetComponent<CanvasScaler>();
        if (scaler == null) scaler = gameObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);

        if (GetComponent<GraphicRaycaster>() == null) gameObject.AddComponent<GraphicRaycaster>();

        Font font = Font.CreateDynamicFontFromOSFont(new[] { "Arial", "Helvetica", "sans-serif" }, 42);

        scoreText = CreateText("ScoreText", font, 38, Color.white, TextAnchor.UpperLeft,
            new Vector2(0f, 1f), new Vector2(28f, -34f), new Vector2(480f, 60f));
        highText = CreateText("HighText", font, 34, new Color(1f, 0.85f, 0.35f), TextAnchor.UpperCenter,
            new Vector2(0.5f, 1f), new Vector2(0f, -34f), new Vector2(520f, 60f));
        waveText = CreateText("WaveText", font, 38, new Color(1f, 0.55f, 0.95f), TextAnchor.UpperRight,
            new Vector2(1f, 1f), new Vector2(-28f, -34f), new Vector2(480f, 60f));
        livesText = CreateText("LivesText", font, 34, new Color(0.45f, 0.95f, 1f), TextAnchor.LowerLeft,
            new Vector2(0f, 0f), new Vector2(28f, 16f), new Vector2(480f, 56f));
        shotText = CreateText("ShotText", font, 34, new Color(1f, 0.7f, 0.3f), TextAnchor.LowerRight,
            new Vector2(1f, 0f), new Vector2(-28f, 16f), new Vector2(480f, 56f));
        CreateText("HintText", font, 22, new Color(1f, 1f, 1f, 0.55f), TextAnchor.LowerCenter,
            new Vector2(0.5f, 0f), new Vector2(0f, 14f), new Vector2(1100f, 44f))
            .text = "A/D or ←/→ move · SPACE fire · ESC pause · R restart";

        // Boss HP bar (top-center, below hi-score).
        bossRoot = new GameObject("BossBar");
        bossRoot.transform.SetParent(transform, false);
        RectTransform brt = bossRoot.AddComponent<RectTransform>();
        brt.anchorMin = new Vector2(0.5f, 1f);
        brt.anchorMax = new Vector2(0.5f, 1f);
        brt.pivot = new Vector2(0.5f, 1f);
        brt.anchoredPosition = new Vector2(0f, -92f);
        brt.sizeDelta = new Vector2(520f, 22f);
        Image bg = bossRoot.AddComponent<Image>();
        bg.color = new Color(0f, 0f, 0f, 0.55f);
        bg.raycastTarget = false;

        GameObject fillGo = new("BossFill");
        fillGo.transform.SetParent(bossRoot.transform, false);
        bossFill = fillGo.AddComponent<RectTransform>();
        bossFill.anchorMin = Vector2.zero;
        bossFill.anchorMax = Vector2.one;
        bossFill.pivot = new Vector2(0f, 0.5f);
        bossFill.offsetMin = Vector2.zero;
        bossFill.offsetMax = Vector2.zero;
        Image fillImg = fillGo.AddComponent<Image>();
        fillImg.color = new Color(1f, 0.35f, 0.6f);
        fillImg.raycastTarget = false;

        bossNameText = CreateText("BossNameText", font, 24, new Color(1f, 0.6f, 0.75f), TextAnchor.LowerCenter,
            new Vector2(0.5f, 1f), new Vector2(0f, -122f), new Vector2(520f, 30f));
        bossRoot.SetActive(false);

        messageText = CreateText("MessageText", font, 72, Color.white, TextAnchor.MiddleCenter,
            new Vector2(0.5f, 0.64f), Vector2.zero, new Vector2(1200f, 110f));
        subMessageText = CreateText("SubMessageText", font, 30, new Color(0.85f, 0.95f, 1f), TextAnchor.MiddleCenter,
            new Vector2(0.5f, 0.53f), Vector2.zero, new Vector2(1200f, 70f));
        ClearMessage();
    }

    private Text CreateText(string objName, Font font, int size, Color color, TextAnchor alignment,
        Vector2 anchor, Vector2 offset, Vector2 rectSize)
    {
        GameObject go = new(objName);
        go.transform.SetParent(transform, false);
        RectTransform rt = go.AddComponent<RectTransform>();
        rt.anchorMin = anchor;
        rt.anchorMax = anchor;
        rt.pivot = anchor == new Vector2(0f, 1f) ? new Vector2(0f, 1f)
            : anchor == new Vector2(1f, 1f) ? new Vector2(1f, 1f)
            : anchor == new Vector2(0f, 0f) ? new Vector2(0f, 0f)
            : anchor == new Vector2(0.5f, 0f) ? new Vector2(0.5f, 0f)
            : anchor == new Vector2(1f, 0f) ? new Vector2(1f, 0f)
            : new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = offset;
        rt.sizeDelta = rectSize;

        Text text = go.AddComponent<Text>();
        text.font = font;
        text.fontSize = size;
        text.fontStyle = FontStyle.Bold;
        text.color = color;
        text.alignment = alignment;
        text.horizontalOverflow = HorizontalWrapMode.Overflow;
        text.verticalOverflow = VerticalWrapMode.Overflow;
        text.raycastTarget = false;

        Outline outline = go.AddComponent<Outline>();
        outline.effectColor = new Color(0f, 0f, 0f, 0.9f);
        outline.effectDistance = new Vector2(1.6f, -1.6f);
        return text;
    }

    public void SetScore(int score)
    {
        if (scoreText != null) scoreText.text = "SCORE " + score.ToString("D4");
    }

    public void SetHighScore(int score)
    {
        if (highText != null) highText.text = "HI-SCORE " + score.ToString("D4");
    }

    public void SetWave(int wave)
    {
        if (waveText != null) waveText.text = "WAVE " + wave;
    }

    public void SetLives(int lives)
    {
        if (livesText != null) livesText.text = "LIVES " + Mathf.Max(0, lives);
    }

    public void SetWeaponDisplay(WeaponType weapon, int level)
    {
        if (shotText == null) return;
        shotText.text = WeaponInfo.NameFor(weapon) + " ×" + Mathf.Clamp(level, 1, 5);
        shotText.color = Color.Lerp(WeaponInfo.ColorFor(weapon), Color.white, 0.25f);
    }

    /// <summary>Boss bar: fraction 0..1 (0 hides), name shown above the bar.</summary>
    public void SetBossHealth(float fraction, string bossName)
    {
        if (bossRoot == null) return;
        bool visible = fraction > 0f && !string.IsNullOrEmpty(bossName);
        if (bossRoot.activeSelf != visible) bossRoot.SetActive(visible);
        if (!visible) return;
        if (bossFill != null) bossFill.localScale = new Vector3(Mathf.Clamp01(fraction), 1f, 1f);
        if (bossNameText != null && bossNameText.text != bossName) bossNameText.text = bossName;
    }

    public void ShowMessage(string main, string sub)
    {
        if (messageText != null) messageText.text = main;
        if (subMessageText != null) subMessageText.text = sub ?? string.Empty;
    }

    public void ClearMessage()
    {
        if (messageText != null) messageText.text = string.Empty;
        if (subMessageText != null) subMessageText.text = string.Empty;
    }
}
