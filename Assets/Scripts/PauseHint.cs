using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Bandeau « PAUSE : bouton orange » en bas à droite de la carte.
/// Visible seulement quand la pause est possible ; une jauge se remplit pendant l'appui sur le bouton orange (bouton 3).
/// Construit par Tools > Sous-Marin > Pause et décompte (installer).
/// </summary>
public class PauseHint : MonoBehaviour
{
    public CanvasGroup group;
    public RectTransform fill;
    public float fillWidth = 92f;
    public Graphic[] accents = new Graphic[0];
    public Color accent = new Color(1f, 0.62f, 0.15f, 1f);
    public Color active = new Color(1f, 0.85f, 0.4f, 1f);

    float alpha = -1f;

    void Update()
    {
        var cs = ComfortStop.Active;
        bool show = cs && cs.joystickStopEnabled && cs.allowStop && !cs.IsStopped;
        float target = show ? 1f : 0f;
        alpha = alpha < 0f ? target : Mathf.MoveTowards(alpha, target, Time.unscaledDeltaTime * 3f);
        if (group) group.alpha = alpha;

        float p = cs ? cs.HoldProgress : 0f;
        if (fill) fill.sizeDelta = new Vector2(fillWidth * p, fill.sizeDelta.y);
        Color c = p > 0f ? Color.Lerp(accent, active, 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 20f)) : accent;
        foreach (var g in accents) if (g) g.color = new Color(c.r, c.g, c.b, g.color.a);
    }
}
