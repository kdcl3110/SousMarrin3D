using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Fait découvrir la carte du cockpit SANS texte à lire :
///  • Attirer : sur le grand écran, de grosses flèches qui descendent ; dans le cockpit, des chevrons lumineux
///    qui « coulent » du grand écran vers la carte ; la carte pulse et un anneau signale « VOUS ».
///  • Expliquer (quand le joueur regarde la carte) : l'anneau « VOUS » bat sur sa flèche,
///    puis les numéros des zones s'allument un par un.
/// Piloté par ExpoSession. Rempli par Tools > Sous-Marin > Carte · Guide et annonces.
/// </summary>
public class MapGuide : MonoBehaviour
{
    public enum Mode { Off, Attract, Explain }

    [Header("Carte")]
    public CockpitMinimap minimap;
    public RectTransform youRing;
    public Graphic youRingGraphic;
    public Text youLabel;
    public Text[] zoneNumbers = new Text[0];
    public Graphic[] mapFrame = new Graphic[0];

    [Header("Grand écran")]
    public GameObject panelGroup;
    public Graphic[] panelArrows = new Graphic[0];
    public GameObject stickModel;

    [Header("Chevrons dans le cockpit")]
    public GameObject cockpitArrowsRoot;
    public Graphic[] cockpitArrows = new Graphic[0];

    [Header("Réglages")]
    public Color highlight = new Color(1f, 0.82f, 0.15f, 1f);
    [Tooltip("Durée de l'explication de la carte (s).")]
    public float explainDuration = 6f;
    [Tooltip("Durée d'allumage de chaque numéro de zone (s).")]
    public float zoneStep = 0.75f;

    public Mode Current { get; private set; } = Mode.Off;
    public float ModeTime => Time.time - modeStart;

    float modeStart;
    Color[] frameBase, numBase;
    int[] numSize;
    Vector2[] panelArrowPos, cockpitArrowPos;
    Material dispMat;
    float baseBrightness = -1f;
    Camera headCam;
    static readonly int idBrightness = Shader.PropertyToID("_Brightness");

    void Awake()
    {
        frameBase = new Color[mapFrame.Length];
        for (int i = 0; i < mapFrame.Length; i++) if (mapFrame[i]) frameBase[i] = mapFrame[i].color;
        numBase = new Color[zoneNumbers.Length]; numSize = new int[zoneNumbers.Length];
        for (int i = 0; i < zoneNumbers.Length; i++) if (zoneNumbers[i]) { numBase[i] = zoneNumbers[i].color; numSize[i] = zoneNumbers[i].fontSize; }
        panelArrowPos = Positions(panelArrows);
        cockpitArrowPos = Positions(cockpitArrows);
        SetMode(Mode.Off);
    }

    static Vector2[] Positions(Graphic[] gs)
    {
        var p = new Vector2[gs.Length];
        for (int i = 0; i < gs.Length; i++) if (gs[i]) p[i] = gs[i].rectTransform.anchoredPosition;
        return p;
    }

    public void SetMode(Mode m)
    {
        Current = m;
        modeStart = Time.time;
        if (panelGroup) panelGroup.SetActive(m == Mode.Attract);
        if (stickModel) stickModel.SetActive(m == Mode.Off);
        if (cockpitArrowsRoot) cockpitArrowsRoot.SetActive(m == Mode.Attract);
        bool you = m != Mode.Off;
        if (youRing) youRing.gameObject.SetActive(you);
        if (youLabel) youLabel.gameObject.SetActive(you);
        if (m == Mode.Off) RestoreMap();
    }

    void RestoreMap()
    {
        if (frameBase != null)
            for (int i = 0; i < mapFrame.Length; i++) if (mapFrame[i]) mapFrame[i].color = frameBase[i];
        if (numBase != null)
            for (int i = 0; i < zoneNumbers.Length; i++) if (zoneNumbers[i]) { zoneNumbers[i].color = numBase[i]; zoneNumbers[i].fontSize = numSize[i]; }
        if (DisplayMat() && baseBrightness > 0f) dispMat.SetFloat(idBrightness, baseBrightness);
    }

    Material DisplayMat()
    {
        if (!dispMat && minimap && minimap.display)
        {
            dispMat = minimap.display.material;   // instance déjà créée par la carte
            if (baseBrightness < 0f && dispMat.HasProperty(idBrightness)) baseBrightness = dispMat.GetFloat(idBrightness);
        }
        return dispMat;
    }

    /// <summary>Le joueur regarde-t-il la carte (écart entre son regard et l'écran, en degrés) ?</summary>
    public bool IsLooking(float maxAngleDeg)
    {
        if (!minimap || !minimap.display) return false;
        if (!headCam || !headCam.isActiveAndEnabled)
        {
            headCam = Camera.main;
            if ((!headCam || headCam.stereoTargetEye == StereoTargetEyeMask.None) && minimap.submarine)
                foreach (var c in minimap.submarine.GetComponentsInChildren<Camera>())
                    if (c.enabled && c.stereoTargetEye != StereoTargetEyeMask.None) { headCam = c; break; }
        }
        if (!headCam) return false;
        Vector3 to = minimap.display.transform.position - headCam.transform.position;
        return Vector3.Angle(headCam.transform.forward, to) < maxAngleDeg;
    }

    void LateUpdate()
    {
        if (Current == Mode.Off) return;
        float t = ModeTime;

        // ---- anneau « VOUS » : suit la flèche du joueur, onde radar
        if (minimap && minimap.playerMarker && youRing)
        {
            Vector2 p = minimap.playerMarker.anchoredPosition;
            youRing.anchoredPosition = p;
            float f = Mathf.Repeat(t * 0.9f, 1f);
            youRing.localScale = Vector3.one * (0.8f + 1.1f * f);
            if (youRingGraphic) { var c = highlight; c.a = 1f - f; youRingGraphic.color = c; }
            if (youLabel)
            {
                float h = minimap.mapArea ? minimap.mapArea.rect.height : 400f;
                var lr = youLabel.rectTransform;
                float dy = p.y + 150f > h ? -95f : 95f;      // sous la flèche si elle est tout en haut
                lr.anchoredPosition = p + new Vector2(-lr.sizeDelta.x * 0.5f, dy - lr.sizeDelta.y * 0.5f);
                var c = highlight; c.a = 0.75f + 0.25f * Mathf.Sin(t * 6f); youLabel.color = c;
            }
        }

        if (Current == Mode.Attract)
        {
            // flèches du grand écran et chevrons du cockpit : vague lumineuse qui descend
            Wave(panelArrows, panelArrowPos, t, 18f);
            Wave(cockpitArrows, cockpitArrowPos, t, 6f);
            // la carte pulse
            float pulse = 0.5f + 0.5f * Mathf.Sin(t * 5f);
            for (int i = 0; i < mapFrame.Length; i++) if (mapFrame[i]) mapFrame[i].color = Color.Lerp(frameBase[i], highlight, pulse);
            if (DisplayMat() && baseBrightness > 0f) dispMat.SetFloat(idBrightness, baseBrightness * (1f + 0.35f * pulse));
        }
        else if (Current == Mode.Explain)
        {
            if (DisplayMat() && baseBrightness > 0f) dispMat.SetFloat(idBrightness, baseBrightness);
            for (int i = 0; i < mapFrame.Length; i++) if (mapFrame[i]) mapFrame[i].color = frameBase[i];
            // les numéros de zone s'allument un par un, puis restent légèrement soulignés
            int n = zoneNumbers.Length;
            float z = (t - 1.2f) / zoneStep;
            for (int i = 0; i < n; i++)
            {
                var tx = zoneNumbers[i]; if (!tx) continue;
                float k = Mathf.Clamp01(1f - Mathf.Abs(z - i) * 1.4f);          // allumé quand c'est son tour
                if (z > n - 0.5f) k = 0.45f + 0.25f * Mathf.Sin(t * 5f + i);       // ensuite, tous battent doucement
                tx.color = Color.Lerp(numBase[i], highlight, Mathf.Clamp01(k * 1.5f));
                tx.fontSize = Mathf.RoundToInt(numSize[i] * (1f + 0.6f * k));
            }
        }
    }

    static void Wave(Graphic[] gs, Vector2[] basePos, float t, float drop)
    {
        for (int i = 0; i < gs.Length; i++)
        {
            var g = gs[i]; if (!g) continue;
            float ph = Mathf.Repeat(t * 1.2f - i * 0.22f, 1f);
            float a = Mathf.Pow(Mathf.Max(0f, Mathf.Sin(ph * Mathf.PI)), 1.5f);
            var c = g.color; c.a = 0.18f + 0.82f * a; g.color = c;
            g.rectTransform.anchoredPosition = basePos[i] + Vector2.down * (drop * ph);
        }
    }
}
