#if UNITY_EDITOR
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Tools > Sous-Marin > Pause et décompte (installer)
///  1) Indication de pause DANS la carte (bas à droite) : nette (rendue dans la texture de la carte),
///     toujours au même endroit, jamais dans une paroi. Jauge pendant l'appui sur le bouton orange (bouton 3).
///     (supprime l'ancienne plaque flottante sur le support du joystick)
///  2) Décompte de fin 5 → 0 en grand devant le pilote, avec bips.
/// Rendus de contrôle : ClaudeDiag/pause_carte.png, decompte_vue.png
/// </summary>
public static class PauseHintInstaller
{
    static readonly Color Amber = new Color(1f, 0.62f, 0.15f, 1f);
    static readonly Color Cyan = new Color(0.35f, 0.9f, 1f, 1f);

    [MenuItem("Tools/Sous-Marin/Pause et décompte (installer)", false, 0)]
    public static void Install()
    {
        var ctl = Object.FindAnyObjectByType<SubmarineController>(FindObjectsInactive.Include);
        var mm = Object.FindAnyObjectByType<CockpitMinimap>(FindObjectsInactive.Include);
        var sess = Object.FindAnyObjectByType<ExpoSession>(FindObjectsInactive.Include);
        if (!ctl || !mm || !sess) { Debug.LogError("[Pause/décompte] Sous-marin, carte ou session introuvable."); return; }
        string dir = Path.GetFullPath(Path.Combine(Application.dataPath, "../ClaudeDiag"));
        Directory.CreateDirectory(dir);
        var log = new System.Text.StringBuilder();

        // ---- 0) ancienne plaque flottante : supprimée
        var jm = ctl.GetComponentsInChildren<JoystickMount>(true).FirstOrDefault();
        var oldPlate = jm ? jm.transform.Find("Plaque_Pause") : null;
        if (oldPlate) { Undo.DestroyObjectImmediate(oldPlate.gameObject); log.AppendLine("Ancienne plaque sur le support : supprimée"); }

        // ---- 1) indication de pause dans la carte, sur la ligne du bas, à droite
        var root = (RectTransform)mm.transform;
        var legend = root.GetComponentsInChildren<Text>(true).FirstOrDefault(t => t.name == "Legende");
        if (!legend) { Debug.LogError("[Pause/décompte] Ligne « Legende » de la carte introuvable."); return; }
        var old = root.Find("Pause_Tag"); if (old) Undo.DestroyObjectImmediate(old.gameObject);
        var lrt = legend.rectTransform;
        // la légende garde les 60 % de gauche (elle porte aussi les zones et le temps pendant l'exploration)
        float x0 = lrt.anchoredPosition.x, y0 = lrt.anchoredPosition.y, rowW = lrt.sizeDelta.x, rowH = lrt.sizeDelta.y;
        if (rowW > 1300f) { Undo.RecordObject(lrt, "Légende"); lrt.sizeDelta = new Vector2(rowW * 0.60f, rowH); }
        else rowW = rowW / 0.60f;
        Undo.RecordObject(legend, "Légende");
        legend.text = "Flèche jaune : vous    ○ départ    1-5 : zones";
        float tagX = x0 + rowW * 0.615f, tagW = rowW * 0.385f;

        var tag = new GameObject("Pause_Tag", typeof(RectTransform));
        Undo.RegisterCreatedObjectUndo(tag, "Pause");
        tag.layer = root.gameObject.layer;
        var trt = (RectTransform)tag.transform; trt.SetParent(root, false);
        trt.anchorMin = trt.anchorMax = Vector2.zero; trt.pivot = Vector2.zero;
        trt.anchoredPosition = new Vector2(tagX, y0 + 4f); trt.sizeDelta = new Vector2(tagW, rowH - 8f);
        var grp = tag.AddComponent<CanvasGroup>(); grp.interactable = false; grp.blocksRaycasts = false;
        float w = tagW, h = rowH - 8f;
        Img("Fond", trt, 0, 0, w, h, new Color(0.10f, 0.06f, 0.01f, 0.85f));
        var c1 = Img("Cadre_H", trt, 0, h - 3f, w, 3f, Amber); var c2 = Img("Cadre_B", trt, 0, 0, w, 3f, Amber);
        var c3 = Img("Cadre_G", trt, 0, 0, 3f, h, Amber); var c4 = Img("Cadre_D", trt, w - 3f, 0, 3f, h, Amber);
        float bh = h * 0.55f, by = (h - bh) * 0.5f + 3f;
        var b1 = Img("Pause_1", trt, 18f, by, 11f, bh, Amber);
        var b2 = Img("Pause_2", trt, 36f, by, 11f, bh, Amber);
        var txt = Txt("Texte", trt, 62f, 6f, w - 70f, h - 6f, PauseButtonTool.TagText, 32, Amber, FontStyle.Bold, TextAnchor.MiddleLeft);
        Img("Jauge_Fond", trt, 6f, 6f, w - 12f, 6f, new Color(Amber.r, Amber.g, Amber.b, 0.25f));
        var fill = Img("Jauge", trt, 6f, 6f, 0f, 6f, Amber);
        // l'alerte « HORS ZONE » passe toujours par-dessus
        var warnBar = root.Find("Alerte_Fond"); var warnTxt = root.Find("Alerte");
        if (warnBar) warnBar.SetAsLastSibling(); if (warnTxt) warnTxt.SetAsLastSibling();
        var hint = tag.AddComponent<PauseHint>();
        hint.group = grp; hint.fill = fill.rectTransform; hint.fillWidth = w - 12f;
        hint.accents = new Graphic[] { c1, c2, c3, c4, b1, b2, txt, fill };
        EditorUtility.SetDirty(hint);
        log.AppendLine($"Indication de pause : ligne du bas de la carte, à droite ({w:F0} × {h:F0} px sur {root.sizeDelta.x:F0})");

        // ---- 2) décompte de fin devant le pilote
        var oldCd = Object.FindObjectsByType<EndCountdown>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        foreach (var o in oldCd) Undo.DestroyObjectImmediate(o.gameObject);
        Transform parent = mm.display ? mm.display.transform.parent : ctl.transform;
        Vector3 eye = Eye(ctl.transform), up = ctl.transform.up;
        Vector3 fwd = Vector3.ProjectOnPlane(ctl.transform.forward, up).normalized;
        Vector3 dir2 = Quaternion.AngleAxis(-3f, Vector3.Cross(up, fwd)) * fwd;    // à hauteur des yeux, au-dessus de la carte
        var cd = new GameObject("Decompte_Fin", typeof(RectTransform));
        Undo.RegisterCreatedObjectUndo(cd, "Décompte");
        cd.layer = 0;
        var cv = cd.AddComponent<Canvas>(); cv.renderMode = RenderMode.WorldSpace; cv.sortingOrder = 10;
        cd.AddComponent<CanvasScaler>().dynamicPixelsPerUnit = 6f;
        var crt = (RectTransform)cd.transform;
        crt.SetPositionAndRotation(eye + dir2 * 1.0f, Quaternion.LookRotation(dir2, up));
        crt.SetParent(parent, true);
        crt.sizeDelta = new Vector2(400f, 360f);                                // mm
        var ps = parent.lossyScale; crt.localScale = new Vector3(0.001f / ps.x, 0.001f / ps.y, 0.001f / ps.z);
        var cgrp = cd.AddComponent<CanvasGroup>(); cgrp.interactable = false; cgrp.blocksRaycasts = false; cgrp.alpha = 0f;
        var fond = Img("Fond", crt, 0f, 0f, 400f, 360f, new Color(0.02f, 0.05f, 0.08f, 0.55f));
        var fc = new Color(Cyan.r, Cyan.g, Cyan.b, 0.85f);
        Img("Cadre_B", crt, 0f, 0f, 400f, 3f, fc); Img("Cadre_H", crt, 0f, 357f, 400f, 3f, fc);
        Img("Cadre_G", crt, 0f, 0f, 3f, 360f, fc); Img("Cadre_D", crt, 397f, 0f, 3f, 360f, fc);
        var cap = Txt("Legende", crt, 0f, 296f, 400f, 50f, "FIN DE LA PLONGÉE", 32, Cyan, FontStyle.Bold, TextAnchor.MiddleCenter);
        var capOl = cap.gameObject.AddComponent<Outline>(); capOl.effectColor = new Color(0, 0, 0, 0.8f); capOl.effectDistance = new Vector2(1.5f, -1.5f);
        var pulse = new GameObject("Pulse", typeof(RectTransform)); pulse.layer = 0;
        var prt = (RectTransform)pulse.transform; prt.SetParent(crt, false);
        prt.anchorMin = prt.anchorMax = Vector2.zero; prt.pivot = new Vector2(0.5f, 0.5f);
        prt.anchoredPosition = new Vector2(200f, 145f); prt.sizeDelta = new Vector2(380f, 280f);
        var dig = Txt("Chiffre", prt, 0f, 0f, 152f, 112f, "3", 100, Color.white, FontStyle.Bold, TextAnchor.MiddleCenter);
        var dOl = dig.gameObject.AddComponent<Outline>(); dOl.effectColor = new Color(Cyan.r, Cyan.g, Cyan.b, 0.9f); dOl.effectDistance = new Vector2(1.2f, -1.2f); dig.rectTransform.localScale = Vector3.one * 2.5f;   // grand chiffre net (police plafonnée)
        var dSh = dig.gameObject.AddComponent<Shadow>(); dSh.effectColor = new Color(0, 0, 0, 0.6f); dSh.effectDistance = new Vector2(2f, -2f);
        var src = cd.AddComponent<AudioSource>(); src.playOnAwake = false; src.spatialBlend = 0f; src.bypassReverbZones = true;
        var ec = cd.AddComponent<EndCountdown>();
        ec.group = cgrp; ec.digit = dig; ec.caption = cap; ec.pulse = prt; ec.audioSource = src;
        ec.tick = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Sounds/Voix/decompte_tick.wav");
        ec.last = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Sounds/Voix/decompte_fin.wav");
        Undo.RecordObject(sess, "Décompte");
        sess.countdown = ec;
        EditorUtility.SetDirty(sess); EditorUtility.SetDirty(ec);
        log.AppendLine($"Décompte : à 1 m devant le pilote, à hauteur des yeux, chiffre de ~18 cm ; sons {(ec.tick ? "ok" : "MANQUANTS")}");

        // ---- 3) rendus de contrôle
        Canvas.ForceUpdateCanvases();
        var cam = mm.renderCamera;
        var texMap = CockpitMapInstaller.RenderTexture2D(mm.textureWidth, mm.textureHeight, cam.transform.position, cam.transform.rotation, true, cam.orthographicSize, 60f, false, cam.farClipPlane);
        File.WriteAllBytes(Path.Combine(dir, "pause_carte.png"), texMap.EncodeToPNG());
        var mapMat = mm.display.sharedMaterial; var oldTex = mapMat.GetTexture("_MainTex");
        mapMat.SetTexture("_MainTex", texMap);
        cgrp.alpha = 1f;
        var accDisp = sess.panel ? sess.panel.display : null;
        bool accOn = accDisp && accDisp.gameObject.activeSelf; if (accDisp) accDisp.gameObject.SetActive(false);
        CockpitMapInstaller.RenderTo(Path.Combine(dir, "decompte_vue.png"), 1400, 1100, eye, Quaternion.LookRotation(Quaternion.AngleAxis(14f, Vector3.Cross(up, fwd)) * fwd, up), false, 0f, 100f, false);
        if (accDisp) accDisp.gameObject.SetActive(accOn);
        cgrp.alpha = 0f;
        mapMat.SetTexture("_MainTex", oldTex);
        Object.DestroyImmediate(texMap);

        EditorSceneManager.MarkSceneDirty(ctl.gameObject.scene);
        File.WriteAllText(Path.Combine(dir, "pause_decompte.txt"), log.ToString());
        Debug.Log("[Pause/décompte] Installé.\n" + log);
    }

    static Image Img(string n, RectTransform p, float x, float y, float w, float h, Color c)
    {
        var g = new GameObject(n, typeof(RectTransform)); g.layer = p.gameObject.layer;
        var r = (RectTransform)g.transform; r.SetParent(p, false);
        r.anchorMin = r.anchorMax = Vector2.zero; r.pivot = Vector2.zero;
        r.anchoredPosition = new Vector2(x, y); r.sizeDelta = new Vector2(w, h);
        var im = g.AddComponent<Image>(); im.color = c; im.raycastTarget = false;
        return im;
    }

    static Text Txt(string n, RectTransform p, float x, float y, float w, float h, string s, int size, Color c, FontStyle st, TextAnchor a)
    {
        var g = new GameObject(n, typeof(RectTransform)); g.layer = p.gameObject.layer;
        var r = (RectTransform)g.transform; r.SetParent(p, false);
        r.anchorMin = r.anchorMax = Vector2.zero; r.pivot = Vector2.zero;
        r.anchoredPosition = new Vector2(x, y); r.sizeDelta = new Vector2(w, h);
        var t = g.AddComponent<Text>();
        t.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        t.text = s; t.fontSize = size; t.color = c; t.fontStyle = st; t.alignment = a;
        t.horizontalOverflow = HorizontalWrapMode.Overflow; t.verticalOverflow = VerticalWrapMode.Overflow;
        t.raycastTarget = false;
        return t;
    }

    static Vector3 Eye(Transform sub)
    {
        var origin = sub.GetComponentsInChildren<Unity.XR.CoreUtils.XROrigin>(true).FirstOrDefault();
        if (!origin) return Camera.main ? Camera.main.transform.position : sub.position;
        var off = origin.CameraFloorOffsetObject ? origin.CameraFloorOffsetObject.transform.localPosition : Vector3.zero;
        off.y = 0f;
        return origin.transform.TransformPoint(off);
    }
}
#endif
