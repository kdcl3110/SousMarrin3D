#if UNITY_EDITOR
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Tools > Sous-Marin > Recentrage · Bouton bleu (installer)
///  1) Le recentrage de la vue passe sur le BOUTON 4 du joystick (dessus de la tête, arrière droit, à côté du bouton orange).
///     (la touche C du clavier recentre toujours, à tout moment)
///  2) Sur le manche du cockpit, le bouton 4 garde une lueur BLEUE (plus forte pendant l'étape du tutoriel).
///  3) Tutoriel : l'étape 1 montre le bouton bleu du joystick de démonstration et l'enfonce en boucle.
/// Rendus de contrôle : ClaudeDiag/recentrage_manche.png, recentrage_tutoriel.png + recentrage.txt
/// </summary>
public static class RecenterButtonTool
{
    public const string RecenterButton = "button4";
    static string DiagDir => Path.GetFullPath(Path.Combine(Application.dataPath, "../ClaudeDiag"));

    [MenuItem("Tools/Sous-Marin/Recentrage · Bouton bleu (installer)", false, 0)]
    public static void Install()
    {
        Directory.CreateDirectory(DiagDir);
        var log = new StringBuilder();
        var ctl = Object.FindAnyObjectByType<SubmarineController>(FindObjectsInactive.Include);
        var mirror = ctl ? ctl.GetComponentsInChildren<JoystickMirror>(true).FirstOrDefault() : null;
        var hand = ctl ? ctl.GetComponentsInChildren<JoystickHand>(true).FirstOrDefault() : null;
        var sess = Object.FindAnyObjectByType<ExpoSession>(FindObjectsInactive.Include);
        var demo = sess && sess.stick ? sess.stick : Object.FindAnyObjectByType<TutorialStick>(FindObjectsInactive.Include);
        if (!ctl || !mirror) { Debug.LogError("[Recentrage] Sous-marin ou manche du cockpit introuvable."); return; }

        // ---- 1) bouton
        Undo.RecordObject(ctl, "Recentrage bouton 4");
        log.AppendLine($"Recentrage : '{ctl.recenterButtonName}' → '{RecenterButton}' (bouton 4, dessus de la tête, arrière droit)");
        ctl.recenterButtonName = RecenterButton;
        EditorUtility.SetDirty(ctl);
        var cs = Object.FindAnyObjectByType<ComfortStop>(FindObjectsInactive.Include);
        if (cs && cs.stopButtonName == RecenterButton) log.AppendLine("  ⚠ la pause utilise aussi le bouton 4 !");
        log.AppendLine($"Pause : '{(cs ? cs.stopButtonName : "?")}'");

        // ---- 2) lueur bleue sur le manche du cockpit
        Undo.RecordObject(mirror, "Recentrage bouton 4");
        mirror.recenterHintGlow = true; mirror.recenterControl = RecenterButton;
        EditorUtility.SetDirty(mirror);
        bool hasBtn = mirror.buttons.Any(b => b != null && b.control == RecenterButton && b.target);
        log.AppendLine($"Manche du cockpit : bouton 4 {(hasBtn ? "trouvé, lueur bleue" : "INTROUVABLE")}");

        // la main : le pouce ne s'anime plus sur le recentrage (il reste lié au bouton gris du flanc, le 2)
        if (hand) { Undo.RecordObject(hand, "Recentrage bouton 4"); hand.thumbButton = "button2"; EditorUtility.SetDirty(hand); }

        // ---- 3) joystick de démonstration du tutoriel
        if (demo && demo.stickPivot)
        {
            var heads = demo.stickPivot.GetComponentsInChildren<Transform>(true).Where(t => t.name == "Bouton_Tete").ToList();
            var b4 = heads.FirstOrDefault(t => t.localPosition.x > 0f && t.localPosition.z <= 0.19f);   // arrière droit (même repère que le manche du cockpit)
            Undo.RecordObject(demo, "Recentrage bouton 4");
            demo.recenterButton = b4;
            demo.recenterRenderers = b4 ? b4.GetComponentsInChildren<Renderer>(true) : new Renderer[0];
            EditorUtility.SetDirty(demo);
            log.AppendLine($"Tutoriel : bouton 4 du joystick de démonstration {(b4 ? "trouvé" : "INTROUVABLE")} ({heads.Count} boutons sur la tête)");
        }
        else log.AppendLine("⚠ Tutoriel : joystick de démonstration introuvable");

        EditorSceneManager.MarkSceneDirty(ctl.gameObject.scene);

        // ---- 4) rendus
        try { Renders(ctl, mirror, sess, demo, log); }
        catch (System.Exception e) { log.AppendLine("⚠ Rendus : " + e.Message); }
        File.WriteAllText(Path.Combine(DiagDir, "recentrage.txt"), log.ToString());
        Debug.Log("[Recentrage] Installé.\n" + log);
    }

    static void Renders(SubmarineController ctl, JoystickMirror mirror, ExpoSession sess, TutorialStick demo, StringBuilder log)
    {
        // a) manche du cockpit vu par le pilote : orange = pause (3), bleu = recentrage (4)
        var b4 = mirror.buttons.FirstOrDefault(b => b != null && b.control == RecenterButton && b.target);
        if (b4 != null)
        {
            var sub = ctl.transform;
            Vector3 target = b4.target.position;
            Vector3 cam = target - sub.forward * 0.20f - sub.right * 0.06f + sub.up * 0.20f;
            mirror.PreviewHintGlows(true);
            CockpitMapInstaller.RenderTo(Path.Combine(DiagDir, "recentrage_manche.png"), 800, 700, cam, Quaternion.LookRotation(target - cam, sub.up), false, 0f, 40f, false);
            mirror.PreviewHintGlows(false);
        }

        // b) écran du tutoriel, étape 1
        var camT = Object.FindObjectsByType<Camera>(FindObjectsInactive.Include, FindObjectsSortMode.None).FirstOrDefault(c => c.name == "Accueil_Camera");
        if (!camT || !sess || !demo) { log.AppendLine("Rendu du tutoriel : caméra de l'écran d'accueil introuvable"); return; }
        int W = camT.targetTexture ? camT.targetTexture.width : 1600, H = camT.targetTexture ? camT.targetTexture.height : 1000;
        string i0 = sess.instructionText ? sess.instructionText.text : null, h0 = sess.hintText ? sess.hintText.text : null, s0 = sess.stepText ? sess.stepText.text : null;
        if (sess.instructionText) sess.instructionText.text = "Regardez droit devant,\npuis appuyez sur le bouton\nbleu en haut du manche";
        if (sess.hintText) sess.hintText.text = "Le bouton de droite, le plus proche de vous.\nVotre vue se recentre dans le cockpit.";
        if (sess.stepText) sess.stepText.text = "ÉTAPE 1 / 4";
        Quaternion turn0 = demo.turntable ? demo.turntable.localRotation : Quaternion.identity;
        if (demo.turntable) demo.turntable.localRotation = Quaternion.Euler(0f, demo.playerViewYaw, 0f);
        var mpb = new MaterialPropertyBlock();
        foreach (var r in demo.recenterRenderers ?? new Renderer[0]) { r.GetPropertyBlock(mpb); mpb.SetColor("_EmissionColor", demo.recenterColor * 1.8f); r.SetPropertyBlock(mpb); }
        Canvas.ForceUpdateCanvases();
        bool fog = RenderSettings.fog; RenderSettings.fog = false;
        var tex = CockpitMapInstaller.RenderTexture2D(W, H, camT.transform.position, camT.transform.rotation, camT.orthographic, camT.orthographicSize, camT.fieldOfView, false, camT.farClipPlane);
        RenderSettings.fog = fog;
        File.WriteAllBytes(Path.Combine(DiagDir, "recentrage_tutoriel.png"), tex.EncodeToPNG());
        Object.DestroyImmediate(tex);
        foreach (var r in demo.recenterRenderers ?? new Renderer[0]) r.SetPropertyBlock(null);
        if (demo.turntable) demo.turntable.localRotation = turn0;
        if (sess.instructionText) sess.instructionText.text = i0;
        if (sess.hintText) sess.hintText.text = h0;
        if (sess.stepText) sess.stepText.text = s0;
        Canvas.ForceUpdateCanvases();
        log.AppendLine("Rendus : ClaudeDiag/recentrage_manche.png (orange = pause, bleu = recentrage), recentrage_tutoriel.png");
    }
}
#endif
