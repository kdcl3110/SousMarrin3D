using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Décompte de fin de plongée : 5, 4, 3, 2, 1, 0 en grand devant le pilote, avec un petit bip à chaque seconde.
/// Piloté par ExpoSession. Construit par Tools > Sous-Marin > Pause et décompte (installer).
/// </summary>
public class EndCountdown : MonoBehaviour
{
    public CanvasGroup group;
    public Text digit;
    public Text caption;
    public RectTransform pulse;
    public AudioSource audioSource;
    public AudioClip tick, last;
    [Range(0f, 1f)] public float volume = 0.6f;

    int shown = -1;
    float shownAt, hideAt = -1f, alpha;

    void Awake() { if (group) group.alpha = 0f; }

    public void Show(int n)
    {
        if (n == shown) return;
        shown = n;
        shownAt = Time.unscaledTime;
        hideAt = n == 0 ? Time.unscaledTime + 1.1f : -1f;
        if (digit) digit.text = n.ToString();
        if (audioSource) { var c = n == 0 ? last : tick; if (c) audioSource.PlayOneShot(c, volume); }
    }

    public void Hide() { shown = -1; hideAt = -1f; }

    void Update()
    {
        if (hideAt > 0f && Time.unscaledTime > hideAt) Hide();
        float target = shown >= 0 ? 1f : 0f;
        alpha = Mathf.MoveTowards(alpha, target, Time.unscaledDeltaTime * (target > alpha ? 6f : 3f));
        if (group) group.alpha = alpha;
        if (shown >= 0 && pulse)
        {
            float t = Time.unscaledTime - shownAt;
            pulse.localScale = Vector3.one * (1f + 0.35f * Mathf.Exp(-t * 7f));   // chaque chiffre « tombe » en place
        }
    }
}
