#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

/// <summary>
/// Tools > Sous-Marin > Carte · Guide et annonces
///  1) Guide de la carte : anneau + « VOUS » sur la carte, grosses flèches sur le grand écran,
///     chevrons lumineux dans le cockpit entre le grand écran et la carte.
///  2) Petit écran d'annonces juste AU-DESSUS de la carte (nouvelle zone, dernière minute…).
///  3) Branche le tout sur la session d'expo, puis fait des rendus de contrôle.
/// À relancer si on réinstalle la carte ou l'écran d'accueil.
/// </summary>
public static class MapGuideInstaller
{
    const string AnnRoot = "Annonce_Rendu", AnnDisplay = "Annonce_Ecran", Arrows3D = "Guide_Fleches";
    const string Dir = "Assets/Accueil";
    static readonly Vector3 AnnOrigin = new Vector3(0f, -3400f, 0f);
    const int AW = 1400, AH = 230;
    const float AnnWidthM = 0.30f;   // bandeau discret : ne doit pas boucher la vue
    static readonly Color Cyan = new Color(0.35f, 0.9f, 1f, 1f);
    static readonly Color Back = new Color(0.015f, 0.05f, 0.09f, 1f);
    static readonly Color Yellow = new Color(1f, 0.82f, 0.15f, 1f);
    static string DiagDir => Path.GetFullPath(Path.Combine(Application.dataPath, "../ClaudeDiag"));

    [MenuItem("Tools/Sous-Marin/Carte · Guide et annonces (installer)", false, -5)]
    public static void Install()
    {
        Directory.CreateDirectory(DiagDir);
        var log = new StringBuilder();
        var sess = Object.FindAnyObjectByType<ExpoSession>(FindObjectsInactive.Include);
        var mm = Object.FindAnyObjectByType<CockpitMinimap>(FindObjectsInactive.Include);
        var ctl = Object.FindAnyObjectByType<SubmarineController>(FindObjectsInactive.Include);
        if (!sess || !mm || !ctl || !mm.display || !mm.mapArea || !sess.panel)
        { Debug.LogError("[Guide carte] Il faut d'abord la carte (Carte cockpit · Installer) et l'écran d'accueil (Accueil · Installer)."); return; }
        var sub = ctl.transform;
        var mapRoot = (RectTransform)mm.transform;
        var map = mm.mapArea;
        var accRoot = (RectTransform)sess.panel.transform;
        var mapScreen = mm.display.transform;
        var accScreen = sess.panel.display.transform;
        Transform cockpitParent = mapScreen.parent ? mapScreen.parent : sub;

        // ---- nettoyage des versions précédentes
        foreach (var n in new[] { AnnRoot, AnnDisplay, Arrows3D })
            for (var o = Find(n); o; o = Find(n)) Undo.DestroyObjectImmediate(o.gameObject);
        foreach (var n in new[] { "Guide_Anneau", "Guide_Vous" }) { var o = map.Find(n); if (o) Undo.DestroyObjectImmediate(o.gameObject); }
        { var o = accRoot.Find("Indice_Carte"); if (o) Undo.DestroyObjectImmediate(o.gameObject); }
        var oldGuide = sess.GetComponent<MapGuide>();
        if (oldGuide) Undo.DestroyObjectImmediate(oldGuide);

        // ---- 1) sur la carte : anneau radar + « VOUS » qui suivent la flèche du joueur
        Vector2 pp = mm.playerMarker ? mm.playerMarker.anchoredPosition : map.rect.center;
        var ring = Shape("Guide_Anneau", map, pp, 120f, 120f, MinimapShape.Shape.Ring, Yellow);
        ring.ringThickness = 0.16f; ring.segments = 40;
        var you = Txt("Guide_Vous", map, pp.x - 110f, pp.y + 60f, 220f, 70f, "VOUS", 56, Yellow, FontStyle.Bold, TextAnchor.MiddleCenter);
        var ol = you.gameObject.AddComponent<Outline>(); ol.effectColor = new Color(0, 0, 0, 0.95f); ol.effectDistance = new Vector2(3f, -3f);
        // les marqueurs du joueur passent au-dessus de l'anneau
        if (mm.playerMarker) mm.playerMarker.SetAsLastSibling();
        you.transform.SetAsLastSibling();
        var numbers = map.GetComponentsInChildren<Text>(true).Where(t => t.name.StartsWith("Numero_"))
                         .OrderBy(t => int.TryParse(t.name.Substring(7), out int k) ? k : 99).ToArray();
        var cadre = mapRoot.Find("Cadre");
        var frame = cadre ? cadre.GetComponentsInChildren<Image>(true).Cast<Graphic>().ToArray() : new Graphic[0];
        log.AppendLine($"Carte : anneau + « VOUS », {numbers.Length} numéros de zone, {frame.Length} bords de cadre");

        // ---- 2) grand écran : « VOTRE CARTE » + grosses flèches vers le bas + « Baissez les yeux »
        float W = accRoot.sizeDelta.x, H = accRoot.sizeDelta.y;
        var grp = new GameObject("Indice_Carte", typeof(RectTransform)); grp.layer = 5;
        var g = (RectTransform)grp.transform; g.SetParent(accRoot, false);
        g.anchorMin = g.anchorMax = Vector2.zero; g.pivot = Vector2.zero; g.anchoredPosition = Vector2.zero; g.sizeDelta = new Vector2(W, H);
        Img("Fond", g, 0, 0, W, H, Back);
        Img("Cadre_B", g, 0, 0, W, 8, Cyan); Img("Cadre_H", g, 0, H - 8, W, 8, Cyan);
        Img("Cadre_G", g, 0, 0, 8, H, Cyan); Img("Cadre_D", g, W - 8, 0, 8, H, Cyan);
        Txt("Titre", g, 0, H - 190, W, 130, "VOTRE CARTE", 104, Cyan, FontStyle.Bold, TextAnchor.MiddleCenter);
        var pArrows = new List<Graphic>();
        for (int i = 0; i < 3; i++)
        {
            var a = Shape($"Fleche_{i + 1}", g, new Vector2(W * 0.5f, H - 300f - i * 135f), 300f, 150f, MinimapShape.Shape.Arrow, Cyan);
            a.rectTransform.localEulerAngles = new Vector3(0f, 0f, 180f);   // pointe vers le bas
            pArrows.Add(a);
        }
        Txt("Consigne", g, 0, 40, W, 110, "Baissez les yeux", 76, Color.white, FontStyle.Bold, TextAnchor.MiddleCenter);
        grp.transform.SetAsLastSibling();
        grp.SetActive(false);
        var stickModel = sess.stick ? sess.stick.gameObject : null;

        // ---- géométrie de la vue : œil, carte, grand écran
        Vector3 eye = EyePosition(sub), up = sub.up;
        float Down(Vector3 p) => Mathf.Asin(Vector3.Dot((p - eye).normalized, -up)) * Mathf.Rad2Deg;
        float mapD = (mapScreen.position - eye).magnitude;
        float mapH = mapScreen.lossyScale.y, mapW = mapScreen.lossyScale.x;
        float mapTop = Down(mapScreen.position) - Mathf.Atan2(mapH * 0.5f, mapD) * Mathf.Rad2Deg;
        float accD = (accScreen.position - eye).magnitude;
        float accBottom = Down(accScreen.position) + Mathf.Atan2(accScreen.lossyScale.y * 0.5f, accD) * Mathf.Rad2Deg;
        Vector3 fwd = Vector3.ProjectOnPlane(mapScreen.position - eye, up).normalized;
        Vector3 right = Vector3.Cross(up, fwd).normalized;
        log.AppendLine($"Vue : bas du grand écran {accBottom:F1}° sous l'horizon, haut de la carte {mapTop:F1}° (carte à {mapD:F2} m, {mapW:F2} × {mapH:F3} m)");

        // ---- 3) chevrons dans le cockpit, entre le grand écran et la carte
        float midDeg = (accBottom + mapTop) * 0.5f, chevD = 0.55f;
        float stepDeg = Mathf.Clamp((mapTop - accBottom) / 3.2f, 2.5f, 6f);
        Vector3 cdir = Quaternion.AngleAxis(midDeg, right) * fwd;
        var cgo = new GameObject(Arrows3D, typeof(RectTransform));
        Undo.RegisterCreatedObjectUndo(cgo, "Guide carte");
        cgo.layer = 0;
        var ccv = cgo.AddComponent<Canvas>(); ccv.renderMode = RenderMode.WorldSpace;
        var crt = (RectTransform)cgo.transform;
        crt.SetPositionAndRotation(eye + cdir * chevD, Quaternion.LookRotation(cdir, up));
        crt.SetParent(cockpitParent, true);
        crt.sizeDelta = new Vector2(200f, 200f);                       // unités = mm
        var pls = cockpitParent.lossyScale;
        crt.localScale = new Vector3(0.001f / pls.x, 0.001f / pls.y, 0.001f / pls.z);
        float stepMm = Mathf.Tan(stepDeg * Mathf.Deg2Rad) * chevD * 1000f;
        var cArrows = new List<Graphic>();
        for (int i = 0; i < 3; i++)
        {
            var a = Shape($"Chevron_{i + 1}", crt, new Vector2(100f, 100f + stepMm * (1 - i)), 64f, Mathf.Min(34f, stepMm * 0.8f), MinimapShape.Shape.Arrow, new Color(Cyan.r, Cyan.g, Cyan.b, 0.9f));
            a.rectTransform.localEulerAngles = new Vector3(0f, 0f, 180f);
            a.gameObject.layer = 0;
            cArrows.Add(a);
        }
        cgo.SetActive(false);
        log.AppendLine($"Chevrons : centre {midDeg:F1}° sous l'horizon à {chevD:F2} m, écart {stepDeg:F1}° ({stepMm:F0} mm)");

        // ---- 4) petit écran d'annonces au-dessus de la carte
        var aroot = new GameObject(AnnRoot, typeof(RectTransform));
        Undo.RegisterCreatedObjectUndo(aroot, "Annonces");
        aroot.layer = 5;
        var acv = aroot.AddComponent<Canvas>(); acv.renderMode = RenderMode.WorldSpace;
        aroot.AddComponent<CanvasScaler>().dynamicPixelsPerUnit = 1.5f;
        var art = (RectTransform)aroot.transform;
        art.SetPositionAndRotation(AnnOrigin, Quaternion.identity);
        art.sizeDelta = new Vector2(AW, AH);
        art.localScale = Vector3.one * 0.01f;
        Img("Fond", art, 0, 0, AW, AH, Back);
        Img("Cadre_B", art, 0, 0, AW, 7, Cyan); Img("Cadre_H", art, 0, AH - 7, AW, 7, Cyan);
        Img("Cadre_G", art, 0, 0, 7, AH, Cyan); Img("Cadre_D", art, AW - 7, 0, 7, AH, Cyan);
        // bandeau sur deux lignes : petit titre + compteur en haut, nom de la zone dessous
        var aTitle = Txt("Titre", art, 40, AH - 88, AW * 0.62f, 70, "NOUVELLE ZONE", 52, Cyan, FontStyle.Bold, TextAnchor.MiddleLeft);
        var aDetail = Txt("Detail", art, AW * 0.5f, AH - 88, AW * 0.5f - 40, 70, "2 / 5", 46, new Color(0.78f, 0.9f, 1f, 0.95f), FontStyle.Bold, TextAnchor.MiddleRight);
        var aText = Txt("Texte", art, 0, 18, AW, 118, "Le jardin de corail", 82, Color.white, FontStyle.Bold, TextAnchor.MiddleCenter);
        aText.horizontalOverflow = HorizontalWrapMode.Overflow;
        var acamGo = new GameObject("Annonce_Camera");
        acamGo.transform.SetParent(art, false);
        acamGo.transform.SetPositionAndRotation(AnnOrigin - Vector3.forward * 5f, Quaternion.identity);
        var acam = acamGo.AddComponent<Camera>();
        acam.orthographic = true; acam.orthographicSize = AH * 0.01f * 0.5f;
        acam.nearClipPlane = 1f; acam.farClipPlane = 10f;
        acam.clearFlags = CameraClearFlags.SolidColor; acam.backgroundColor = Back;
        acam.cullingMask = 1 << 5; acam.depth = -48; acam.allowHDR = false; acam.allowMSAA = false; acam.useOcclusionCulling = false;
        acam.stereoTargetEye = StereoTargetEyeMask.None;
        var aucd = acam.GetUniversalAdditionalCameraData();
        aucd.renderPostProcessing = false; aucd.antialiasing = AntialiasingMode.None; aucd.renderShadows = false;
        acam.enabled = false;
        // les autres caméras d'écran ne doivent pas voir ce canvas (et inversement) : elles sont loin les unes des autres
        // (−3000 / −3200 / −3400) et leur plan lointain est court, donc rien à régler.

        float annW = AnnWidthM, annH = AnnWidthM * AH / AW, gapM = 0.008f;
        float upDeg = Mathf.Atan2(mapH * 0.5f + gapM + annH * 0.5f, mapD) * Mathf.Rad2Deg;
        Vector3 mdir = (mapScreen.position - eye).normalized;
        Vector3 adir = Quaternion.AngleAxis(-upDeg, right) * mdir;
        Vector3 apos = eye + adir * mapD;
        var shader = Shader.Find("SousMarin/MinimapHologram");
        var amat = AssetDatabase.LoadAssetAtPath<Material>(Dir + "/Annonce_Ecran.mat");
        if (!amat) { amat = new Material(shader); AssetDatabase.CreateAsset(amat, Dir + "/Annonce_Ecran.mat"); }
        amat.shader = shader; amat.renderQueue = 4002;
        var adisp = GameObject.CreatePrimitive(PrimitiveType.Quad);
        adisp.name = AnnDisplay;
        Object.DestroyImmediate(adisp.GetComponent<Collider>());
        Undo.RegisterCreatedObjectUndo(adisp, "Annonces");
        var amr = adisp.GetComponent<MeshRenderer>();
        amr.sharedMaterial = amat; amr.shadowCastingMode = ShadowCastingMode.Off; amr.receiveShadows = false;
        amr.lightProbeUsage = LightProbeUsage.Off; amr.reflectionProbeUsage = ReflectionProbeUsage.Off;
        adisp.transform.SetPositionAndRotation(apos, Quaternion.LookRotation(apos - eye, up));
        adisp.transform.SetParent(cockpitParent, true);
        adisp.transform.localScale = new Vector3(annW / pls.x, annH / pls.y, 1f / pls.z);
        var aholo = aroot.AddComponent<HoloDisplay>();
        aholo.renderCamera = acam; aholo.display = amr; aholo.textureWidth = AW; aholo.textureHeight = AH;
        aholo.startVisible = false; aholo.fadeSpeed = 4f; aholo.renderRate = 30f; aholo.maxOpacity = 0.85f;
        log.AppendLine($"Annonces : {annW:F2} × {annH:F3} m, {Down(apos):F1}° sous l'horizon, juste au-dessus de la carte");

        // ---- 5) branchements
        var guide = Undo.AddComponent<MapGuide>(sess.gameObject);
        guide.minimap = mm; guide.youRing = ring.rectTransform; guide.youRingGraphic = ring; guide.youLabel = you;
        guide.zoneNumbers = numbers; guide.mapFrame = frame;
        guide.panelGroup = grp; guide.panelArrows = pArrows.ToArray(); guide.stickModel = stickModel;
        guide.cockpitArrowsRoot = cgo; guide.cockpitArrows = cArrows.ToArray();
        ring.gameObject.SetActive(false); you.gameObject.SetActive(false);
        Undo.RecordObject(sess, "Guide carte");
        sess.guide = guide;
        sess.annonce = aholo; sess.annonceTitle = aTitle; sess.annonceText = aText; sess.annonceDetail = aDetail;
        EditorUtility.SetDirty(sess); EditorUtility.SetDirty(guide);

        // ---- 6) rendus de contrôle
        bool fog = RenderSettings.fog; RenderSettings.fog = false;
        Texture2D Snap(Camera c, int w, int h) { Canvas.ForceUpdateCanvases(); return CockpitMapInstaller.RenderTexture2D(w, h, c.transform.position, c.transform.rotation, true, c.orthographicSize, 60f, false, c.farClipPlane); }
        // a) grand écran en mode « carte »
        grp.SetActive(true); if (stickModel) stickModel.SetActive(false);
        var texAcc = Snap(sess.panel.renderCamera, (int)W, (int)H);
        // b) carte : anneau + VOUS + zone 2 allumée
        ring.gameObject.SetActive(true); you.gameObject.SetActive(true);
        ring.rectTransform.localScale = Vector3.one * 1.3f;
        Text lit = numbers.Length > 1 ? numbers[1] : null; int litSize = lit ? lit.fontSize : 0; Color litCol = lit ? lit.color : Color.white;
        if (lit) { lit.fontSize = Mathf.RoundToInt(litSize * 1.6f); lit.color = Yellow; }
        var legend = mapRoot.GetComponentsInChildren<Text>(true).FirstOrDefault(t => t.name == "Legende");
        string legendOld = legend ? legend.text : null;
        if (legend) legend.text = $"{Mathf.Max(1, numbers.Length)} zones à découvrir";
        var texMap = Snap(mm.renderCamera, mm.textureWidth, mm.textureHeight);
        // c) annonce
        var texAnn = Snap(acam, AW, AH);
        RenderSettings.fog = fog;
        File.WriteAllBytes(Path.Combine(DiagDir, "guide_grand_ecran.png"), texAcc.EncodeToPNG());
        File.WriteAllBytes(Path.Combine(DiagDir, "guide_carte.png"), texMap.EncodeToPNG());
        File.WriteAllBytes(Path.Combine(DiagDir, "guide_annonce.png"), texAnn.EncodeToPNG());
        // aperçu figé de l'annonce dans son matériau (vu dans l'éditeur)
        File.WriteAllBytes(Path.GetFullPath(Dir + "/Annonce_Apercu.png"), texAnn.EncodeToPNG());
        AssetDatabase.ImportAsset(Dir + "/Annonce_Apercu.png", ImportAssetOptions.ForceUpdate);
        amat.SetTexture("_MainTex", AssetDatabase.LoadAssetAtPath<Texture2D>(Dir + "/Annonce_Apercu.png"));
        EditorUtility.SetDirty(amat);

        // d) vues du pilote : grand écran en mode carte + chevrons ; puis carte + annonce
        var accMat = sess.panel.display.sharedMaterial; var accOld = accMat.GetTexture("_MainTex");
        var mapMat = mm.display.sharedMaterial; var mapOld = mapMat.GetTexture("_MainTex");
        accMat.SetTexture("_MainTex", texAcc); mapMat.SetTexture("_MainTex", texMap);
        cgo.SetActive(true);
        adisp.SetActive(false);
        CockpitMapInstaller.RenderTo(Path.Combine(DiagDir, "guide_vue_pilote.png"), 1400, 1100, eye, Quaternion.LookRotation(Quaternion.AngleAxis(14f, right) * fwd, up), false, 0f, 100f, false);
        cgo.SetActive(false);
        adisp.SetActive(true);
        sess.panel.display.gameObject.SetActive(false);
        CockpitMapInstaller.RenderTo(Path.Combine(DiagDir, "guide_annonce_vue.png"), 1400, 1100, eye, Quaternion.LookRotation(Quaternion.AngleAxis(24f, right) * fwd, up), false, 0f, 90f, false);
        sess.panel.display.gameObject.SetActive(true);
        accMat.SetTexture("_MainTex", accOld); mapMat.SetTexture("_MainTex", mapOld);

        // remise au repos
        grp.SetActive(false); if (stickModel) stickModel.SetActive(true);
        ring.gameObject.SetActive(false); you.gameObject.SetActive(false); ring.rectTransform.localScale = Vector3.one;
        if (lit) { lit.fontSize = litSize; lit.color = litCol; }
        if (legend) legend.text = legendOld;
        Object.DestroyImmediate(texAcc); Object.DestroyImmediate(texMap); Object.DestroyImmediate(texAnn);

        EditorSceneManager.MarkSceneDirty(sub.gameObject.scene);
        AssetDatabase.SaveAssets();
        File.WriteAllText(Path.Combine(DiagDir, "guide.txt"), log.ToString());
        Selection.activeGameObject = sess.gameObject;
        Debug.Log("[Guide carte] Installé.\n" + log);
    }

    // Œil en jeu : XR Origin + décalage horizontal du Camera Offset (mode Device, Camera Y Offset = 0)
    static Vector3 EyePosition(Transform sub)
    {
        var origin = sub.GetComponentsInChildren<Unity.XR.CoreUtils.XROrigin>(true).FirstOrDefault();
        if (!origin) return Camera.main ? Camera.main.transform.position : sub.position;
        var off = origin.CameraFloorOffsetObject ? origin.CameraFloorOffsetObject.transform.localPosition : Vector3.zero;
        off.y = 0f;
        return origin.transform.TransformPoint(off);
    }

    // ================================================================== UI helpers
    static Image Img(string n, RectTransform p, float x, float y, float w, float h, Color c)
    {
        var go = new GameObject(n, typeof(RectTransform)); go.layer = p.gameObject.layer;
        var rt = (RectTransform)go.transform; rt.SetParent(p, false);
        rt.anchorMin = rt.anchorMax = Vector2.zero; rt.pivot = Vector2.zero;
        rt.anchoredPosition = new Vector2(x, y); rt.sizeDelta = new Vector2(w, h);
        var im = go.AddComponent<Image>(); im.color = c; im.raycastTarget = false;
        return im;
    }

    static Text Txt(string n, RectTransform p, float x, float y, float w, float h, string s, int size, Color c, FontStyle st, TextAnchor a)
    {
        var go = new GameObject(n, typeof(RectTransform)); go.layer = p.gameObject.layer;
        var rt = (RectTransform)go.transform; rt.SetParent(p, false);
        rt.anchorMin = rt.anchorMax = Vector2.zero; rt.pivot = Vector2.zero;
        rt.anchoredPosition = new Vector2(x, y); rt.sizeDelta = new Vector2(w, h);
        var t = go.AddComponent<Text>();
        t.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        t.text = s; t.fontSize = size; t.color = c; t.fontStyle = st; t.alignment = a;
        t.horizontalOverflow = HorizontalWrapMode.Wrap; t.verticalOverflow = VerticalWrapMode.Overflow;
        t.raycastTarget = false;
        return t;
    }

    static MinimapShape Shape(string name, RectTransform parent, Vector2 at, float w, float h, MinimapShape.Shape s, Color c)
    {
        var go = new GameObject(name, typeof(RectTransform)); go.layer = parent.gameObject.layer;
        var rt = (RectTransform)go.transform;
        rt.SetParent(parent, false);
        rt.anchorMin = rt.anchorMax = Vector2.zero;
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = at;
        rt.sizeDelta = new Vector2(w, h);
        var g = go.AddComponent<MinimapShape>(); g.shape = s; g.color = c; g.raycastTarget = false;
        return g;
    }

    static Transform Find(string n)
    {
        foreach (var r in EditorSceneManager.GetActiveScene().GetRootGameObjects())
            foreach (var t in r.GetComponentsInChildren<Transform>(true))
                if (t.name == n) return t;
        return null;
    }
}
#endif
