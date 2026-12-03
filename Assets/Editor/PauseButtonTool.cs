#if UNITY_EDITOR
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Tools > Sous-Marin > Pause · Bouton orange + pouce (installer)
///  1) La pause passe sur le BOUTON 3 du joystick (dessus de la tête, arrière gauche, le plus près du pouce).
///     La gâchette ne met plus en pause. Le bouton 3 du manche virtuel « respire » en orange.
///  2) Textes : bandeau de la carte « PAUSE : bouton orange », écran de pause « maintenez le bouton orange 2 secondes ».
///  3) Main du cockpit : quand on appuie sur le vrai bouton 3, le pouce se lève, va sur le bouton et l'enfonce.
/// Rendus de contrôle : ClaudeDiag/pouce_*.png + pause_bouton.txt
/// </summary>
public static class PauseButtonTool
{
    public const string PauseButton = "button3";
    public const string TagText = "PAUSE : bouton orange";
    public const string StopMessage =
        "<size=52><b>Expérience en pause</b></size>\n\n" +
        "Respirez calmement.\nVous pouvez retirer le casque.\n\n" +
        "<size=28>Pour reprendre : maintenez le bouton orange 2 secondes.</size>";

    static string DiagDir => Path.GetFullPath(Path.Combine(Application.dataPath, "../ClaudeDiag"));

    [MenuItem("Tools/Sous-Marin/Pause · Bouton orange + pouce (installer)", false, 0)]
    public static void Install()
    {
        Directory.CreateDirectory(DiagDir);
        var log = new StringBuilder();
        var ctl = Object.FindAnyObjectByType<SubmarineController>(FindObjectsInactive.Include);
        var cs = Object.FindAnyObjectByType<ComfortStop>(FindObjectsInactive.Include);
        var mirror = ctl ? ctl.GetComponentsInChildren<JoystickMirror>(true).FirstOrDefault() : null;
        var hand = ctl ? ctl.GetComponentsInChildren<JoystickHand>(true).FirstOrDefault() : null;
        if (!ctl || !cs || !mirror || !hand)
        {
            Debug.LogError($"[Pause bouton] Introuvable : sous-marin {(ctl ? "ok" : "NON")}, ComfortStop {(cs ? "ok" : "NON")}, manche miroir {(mirror ? "ok" : "NON")}, main {(hand ? "ok" : "NON")}.");
            return;
        }

        // ---- 1) bouton de pause
        Undo.RecordObject(cs, "Pause bouton 3");
        log.AppendLine($"Pause : '{cs.stopButtonName}' → '{PauseButton}' (bouton 3, dessus de la tête, arrière gauche)");
        cs.stopButtonName = PauseButton;
        cs.stopMessage = StopMessage;
        EditorUtility.SetDirty(cs);
        Undo.RecordObject(mirror, "Pause bouton 3");
        mirror.pauseControl = PauseButton;
        EditorUtility.SetDirty(mirror);
        log.AppendLine($"Recentrage de la vue : '{ctl.recenterButtonName}'" + (ctl.recenterButtonName == PauseButton ? "  ⚠ MÊME BOUTON QUE LA PAUSE" : ""));

        // ---- 2) bandeau de la carte
        int n = 0;
        foreach (var ph in Object.FindObjectsByType<PauseHint>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            foreach (var t in ph.GetComponentsInChildren<Text>(true).Where(x => x.name == "Texte"))
            { Undo.RecordObject(t, "Pause bouton 3"); t.text = TagText; EditorUtility.SetDirty(t); n++; }
        log.AppendLine($"Bandeau de la carte : « {TagText} » ({n} texte(s))");

        // ---- 3) pouce
        Undo.RecordObject(hand, "Pause bouton 3");
        hand.indexButton = "trigger";
        hand.pauseButton = PauseButton;
        bool ok = ThumbOnPause(hand, mirror, log);
        EditorUtility.SetDirty(hand);

        // ---- 4) rendus : repos, pouce levé, pouce qui appuie (bouton enfoncé)
        if (ok) RenderPoses(ctl, hand, mirror, log);

        EditorSceneManager.MarkSceneDirty(ctl.gameObject.scene);
        File.WriteAllText(Path.Combine(DiagDir, "pause_bouton.txt"), log.ToString());
        Debug.Log("[Pause bouton] Installé.\n" + log);
    }

    static JoystickMirror.Button PauseBtn(JoystickMirror m) => m.buttons.FirstOrDefault(b => b != null && b.control == PauseButton && b.target);

    /// <summary>Calcule les poses « pouce levé au-dessus du bouton 3 » et « pouce qui l'enfonce ».</summary>
    public static bool ThumbOnPause(JoystickHand jh, JoystickMirror mirror, StringBuilder log)
    {
        var b = PauseBtn(mirror);
        var th = jh.thumbJoints;
        var tip = jh.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "R_ThumbTip");
        if (b == null || th == null || th.Length == 0 || jh.thumbRelaxed == null || !tip)
        { log.AppendLine("⚠ Pouce : bouton 3 ou articulations du pouce introuvables"); return false; }

        var pivot = jh.transform.parent;
        Quaternion pivotRot = pivot.localRotation;
        pivot.localRotation = Quaternion.identity;
        b.target.localPosition = b.restPos; b.target.localRotation = b.restRot;
        for (int i = 0; i < th.Length; i++) th[i].localRotation = jh.thumbRelaxed[i];

        // dessus du bouton : sens d'enfoncement donné par le manche miroir
        Vector3 pressW = b.target.parent ? b.target.parent.TransformVector(b.pressOffset) : b.pressOffset;
        Vector3 upW = pressW.sqrMagnitude > 1e-10f ? -pressW.normalized : pivot.up;
        float travel = Mathf.Clamp(pressW.magnitude, 0.002f, 0.006f);
        var verts = b.target.GetComponentsInChildren<MeshFilter>(true).Where(f => f.sharedMesh)
            .SelectMany(f => f.sharedMesh.vertices.Select(v => f.transform.TransformPoint(v))).ToList();
        Vector3 centerW = verts.Count > 0 ? verts.Aggregate(Vector3.zero, (a, v) => a + v) / verts.Count : b.target.position;
        float topD = verts.Count > 0 ? verts.Max(v => Vector3.Dot(v, upW)) : Vector3.Dot(centerW, upW);
        Vector3 topW = centerW + upW * (topD - Vector3.Dot(centerW, upW));

        // le pouce vise le bord du bouton côté pouce (comme une vraie main), pas le centre
        Vector3 toThumb = Vector3.ProjectOnPlane(th[0].position - topW, upW).normalized;
        Vector3 aimW = topW + toThumb * 0.006f;
        Vector3 liftT = aimW + upW * 0.012f;
        Vector3 pressT = aimW + upW * 0.006f - upW * travel;
        float d0 = Vector3.Distance(tip.position, topW);
        float chain = 0f; for (int i = 0; i < th.Length; i++) chain += Vector3.Distance(th[i].position, i + 1 < th.Length ? th[i + 1].position : tip.position);
        float baseD = Vector3.Distance(th[0].position, topW);
        log.AppendLine($"Pouce : longueur {chain * 100f:F1} cm, base du pouce à {baseD * 100f:F1} cm du dessus du bouton 3");
        // la main remonte le long du manche juste ce qu'il faut pour que le pouce atteigne le bouton (≈ 80 % de sa longueur)
        var handT = jh.transform; Vector3 handPos0 = handT.localPosition;
        Vector3 gripUp = pivot.up; float slide = 0f;
        for (float s = 0f; s <= 0.022f; s += 0.001f) { slide = s; if (Vector3.Distance(th[0].position + gripUp * s, pressT) <= chain * 0.93f) break; }
        handT.position += gripUp * slide;
        Vector3 slideLocal = handT.localPosition - handPos0;
        log.AppendLine($"Main : remonte de {slide * 100f:F1} cm le long du manche pendant l'appui");
        Reach(th, tip, liftT, 120f);
        var lift = th.Select(t => t.localRotation).ToArray();
        float e1 = Vector3.Distance(tip.position, liftT);
        Reach(th, tip, pressT, 60f);
        var top = th.Select(t => t.localRotation).ToArray();
        float e2 = Vector3.Distance(tip.position, pressT);

        for (int i = 0; i < th.Length; i++) th[i].localRotation = jh.thumbRelaxed[i];
        handT.localPosition = handPos0;
        pivot.localRotation = pivotRot;
        jh.thumbLift = lift; jh.thumbTop = top; jh.handSlide = slideLocal;
        log.AppendLine($"Pouce : repos à {d0 * 100f:F1} cm du dessus du bouton 3 ; levé : écart {e1 * 1000f:F0} mm ; appui : écart {e2 * 1000f:F0} mm (course du bouton {travel * 1000f:F0} mm)");
        return true;
    }

    // atteinte libre (même principe que la pose de la main) : rotations limitées par articulation
    static void Reach(Transform[] joints, Transform tip, Vector3 target, float maxDeg)
    {
        var start = joints.Select(t => t.rotation).ToArray();
        for (int it = 0; it < 80; it++)
            for (int j = joints.Length - 1; j >= 0; j--)
            {
                Vector3 jp = joints[j].position;
                Vector3 a = tip.position - jp, c = target - jp;
                if (a.sqrMagnitude < 1e-8f || c.sqrMagnitude < 1e-8f) continue;
                Quaternion q = Quaternion.FromToRotation(a, c);
                q.ToAngleAxis(out float ang, out Vector3 ax);
                if (ang > 180f) ang -= 360f;
                Quaternion cand = Quaternion.AngleAxis(ang * 0.5f, ax) * joints[j].rotation;
                joints[j].rotation = Quaternion.RotateTowards(start[j], cand, maxDeg);   // bloqué à la limite de l'articulation
            }
    }

    static void RenderPoses(SubmarineController ctl, JoystickHand jh, JoystickMirror mirror, StringBuilder log)
    {
        var b = PauseBtn(mirror);
        var th = jh.thumbJoints;
        var pivot = jh.transform.parent;
        Quaternion pivotRot = pivot.localRotation;
        pivot.localRotation = Quaternion.identity;
        var sub = ctl.transform;
        Vector3 target = b.target.position;
        // gant affiché en orange vif pour les rendus seulement (le vrai gant est noir, invisible sur le manche noir)
        var smrs = jh.GetComponentsInChildren<SkinnedMeshRenderer>(true);
        var oldMats = smrs.Select(r => r.sharedMaterials).ToArray();
        var diag = new Material(Shader.Find("Universal Render Pipeline/Lit")); diag.SetColor("_BaseColor", new Color(1f, 0.55f, 0.15f));
        foreach (var r in smrs) r.sharedMaterials = r.sharedMaterials.Select(_ => diag).ToArray();
        var bRends = b.target.GetComponentsInChildren<Renderer>(true); var bMats = bRends.Select(r => r.sharedMaterials).ToArray();
        var green = new Material(diag); green.SetColor("_BaseColor", new Color(0.1f, 1f, 0.3f));
        foreach (var r in bRends) r.sharedMaterials = r.sharedMaterials.Select(_ => green).ToArray();
        // A : vue du pilote (au-dessus, en arrière, un peu à gauche) ; B : vue de profil côté gauche
        Vector3 camA = target - sub.forward * 0.16f - sub.right * 0.08f + sub.up * 0.16f;
        Vector3 camB = target - sub.right * 0.22f + sub.up * 0.04f + sub.forward * 0.02f;
        Vector3 hp0 = jh.transform.localPosition;
        void Pose(Quaternion[] q, bool pressed, string name)
        {
            jh.transform.localPosition = hp0 + (q == jh.thumbRelaxed ? Vector3.zero : jh.handSlide);
            for (int i = 0; i < th.Length; i++) th[i].localRotation = q[i];
            b.target.localPosition = b.restPos + (pressed ? b.pressOffset : Vector3.zero);
            CockpitMapInstaller.RenderTo(Path.Combine(DiagDir, $"pouce_{name}_A.png"), 700, 700, camA, Quaternion.LookRotation(target - camA, sub.up), false, 0f, 40f, false);
            CockpitMapInstaller.RenderTo(Path.Combine(DiagDir, $"pouce_{name}_B.png"), 700, 700, camB, Quaternion.LookRotation(target - camB, sub.up), false, 0f, 40f, false);
        }
        Pose(jh.thumbRelaxed, false, "1_repos");
        Pose(jh.thumbLift, false, "2_leve");
        Pose(jh.thumbTop, true, "3_appui");
        for (int i = 0; i < th.Length; i++) th[i].localRotation = jh.thumbRelaxed[i];
        b.target.localPosition = b.restPos;
        jh.transform.localPosition = hp0;
        pivot.localRotation = pivotRot;
        for (int i = 0; i < smrs.Length; i++) smrs[i].sharedMaterials = oldMats[i];
        for (int i = 0; i < bRends.Length; i++) bRends[i].sharedMaterials = bMats[i];
        Object.DestroyImmediate(green);
        Object.DestroyImmediate(diag);
        log.AppendLine("Rendus : ClaudeDiag/pouce_1_repos, 2_leve, 3_appui (A = vue du pilote, B = profil gauche)");
    }
}
#endif
