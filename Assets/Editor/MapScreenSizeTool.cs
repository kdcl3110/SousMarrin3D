#if UNITY_EDITOR
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Agrandit l'écran de la mini-map du cockpit SANS le déplacer (même centre, même orientation),
/// puis replace le petit écran d'annonces et les chevrons du guide autour de la nouvelle taille.
/// La largeur est absolue : relancer l'outil ne l'agrandit pas une seconde fois.
/// </summary>
public static class MapScreenSizeTool
{
    public const float WidthM = 0.53f;   // 0,44 m à l'origine → +20 %

    [MenuItem("Tools/Sous-Marin/Carte cockpit · Écran agrandi (53 cm)", false, -4)]
    public static void Apply()
    {
        var mm = Object.FindAnyObjectByType<CockpitMinimap>(FindObjectsInactive.Include);
        if (!mm || !mm.display) { Debug.LogError("[Carte] Écran de la mini-map introuvable."); return; }
        var t = mm.display.transform;
        float aspect = mm.textureHeight / (float)mm.textureWidth;
        var ps = t.parent ? t.parent.lossyScale : Vector3.one;
        float oldW = t.lossyScale.x;
        Undo.RecordObject(t, "Agrandir la carte");
        t.localScale = new Vector3(WidthM / ps.x, WidthM * aspect / ps.y, t.localScale.z);   // le quad grandit autour de son centre
        EditorSceneManager.MarkSceneDirty(t.gameObject.scene);
        Debug.Log($"[Carte] Écran de la mini-map : {oldW * 100f:F0} cm → {WidthM * 100f:F0} cm de large (position inchangée).");

        // le guide et les annonces se recalent sur la nouvelle taille (annonces juste au-dessus de la carte)
        if (Object.FindAnyObjectByType<ExpoSession>(FindObjectsInactive.Include))
            MapGuideInstaller.Install();
    }
}
#endif
