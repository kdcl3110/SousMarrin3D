#if UNITY_EDITOR
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Tools > Sous-Marin > Son · Voix de bord (installer)
/// Installe la voix de bord sur le sous-marin et la branche sur la session d'expo.
/// Les phrases sont les fichiers Assets/Sounds/Voix/voix_*.wav (remplaçables par de vrais enregistrements, même nom).
/// </summary>
public static class VoiceInstaller
{
    const string Dir = "Assets/Sounds/Voix";
    static string DiagDir => Path.GetFullPath(Path.Combine(Application.dataPath, "../ClaudeDiag"));

    // clé, délai de répétition (s), priorité
    static readonly (string key, float cd, int prio)[] Table =
    {
        ("surface_1", 20f, 2), ("surface_2", 20f, 2),
        ("bord_1", 20f, 3), ("obstacle", 30f, 2),
        ("carte", 0f, 4), ("depart", 0f, 4),
        ("toutes", 0f, 5), ("minute", 0f, 4), ("fin", 0f, 5),
    };

    [MenuItem("Tools/Sous-Marin/Son · Voix de bord (installer)", false, -3)]
    public static void Install()
    {
        Directory.CreateDirectory(DiagDir);
        var log = new StringBuilder();
        AssetDatabase.Refresh();
        var ctl = Object.FindAnyObjectByType<SubmarineController>(FindObjectsInactive.Include);
        if (!ctl) { Debug.LogError("[Voix] SubmarineController introuvable."); return; }

        // ---- import des sons : mono, décompressés au chargement (aucune latence au déclenchement)
        foreach (var guid in AssetDatabase.FindAssets("t:AudioClip", new[] { Dir }))
        {
            var path = AssetDatabase.GUIDToAssetPath(guid);
            if (AssetImporter.GetAtPath(path) is AudioImporter ai)
            {
                var st = ai.defaultSampleSettings;
                st.loadType = AudioClipLoadType.DecompressOnLoad;
                st.compressionFormat = AudioCompressionFormat.Vorbis;
                st.quality = 0.85f;
                ai.defaultSampleSettings = st;
                ai.forceToMono = true;
                ai.loadInBackground = false;
                ai.SaveAndReimport();
            }
        }

        // ---- composant + sources audio (2D : la voix sort du « haut-parleur » du cockpit, nette dans le casque)
        var go = ctl.gameObject;
        var voice = go.GetComponent<ShipVoice>();
        bool fresh = !voice;
        if (fresh) voice = Undo.AddComponent<ShipVoice>(go);
        Undo.RecordObject(voice, "Voix de bord");
        var holder = ctl.transform.Find("Voix_Bord");
        if (!holder)
        {
            var h = new GameObject("Voix_Bord");
            Undo.RegisterCreatedObjectUndo(h, "Voix de bord");
            h.transform.SetParent(ctl.transform, false);
            holder = h.transform;
        }
        AudioSource Src(string n, int prio)
        {
            var t = holder.Find(n);
            if (!t) { var g = new GameObject(n); g.transform.SetParent(holder, false); t = g.transform; }
            var a = t.GetComponent<AudioSource>();
            if (!a) a = t.gameObject.AddComponent<AudioSource>();
            a.playOnAwake = false; a.loop = false; a.spatialBlend = 0f; a.priority = prio;
            a.bypassReverbZones = true; a.dopplerLevel = 0f;
            return a;
        }
        voice.voiceSource = Src("Voix", 0);
        voice.beepSource = Src("Bip_Sonar", 10);
        voice.submarine = ctl;
        voice.collision = go.GetComponent<CollisionWarningSystem>();
        if (!voice.collision) voice.collision = Object.FindAnyObjectByType<CollisionWarningSystem>(FindObjectsInactive.Include);
        voice.session = Object.FindAnyObjectByType<ExpoSession>(FindObjectsInactive.Include);
        voice.sonarBeep = AssetDatabase.LoadAssetAtPath<AudioClip>($"{Dir}/sonar_doux.wav");
        if (fresh) { voice.voiceVolume = 0.5f; voice.beepVolume = 0.25f; }   // on garde les réglages faits à la main

        voice.lines.Clear();
        foreach (var (key, cd, prio) in Table)
        {
            var clip = AssetDatabase.LoadAssetAtPath<AudioClip>($"{Dir}/voix_{key}.wav");
            voice.lines.Add(new ShipVoice.Line { key = key, clip = clip, cooldown = cd, priority = prio });
            log.AppendLine($"  {key,-10} {(clip ? $"{clip.length:F1} s" : "MANQUANT")}  délai {cd:F0} s  priorité {prio}");
        }
        EditorUtility.SetDirty(voice);
        PrefabUtility.RecordPrefabInstancePropertyModifications(voice);

        if (voice.session)
        {
            Undo.RecordObject(voice.session, "Voix de bord");
            voice.session.voice = voice;
            EditorUtility.SetDirty(voice.session);
        }
        var listener = Object.FindAnyObjectByType<AudioListener>(FindObjectsInactive.Include);
        log.Insert(0, $"Voix de bord installée sur {go.name} ; alarme de collision {(voice.collision ? "reliée" : "absente")} ; session {(voice.session ? "reliée" : "absente")} ; " +
                      $"bip sonar {(voice.sonarBeep ? "ok" : "MANQUANT")} ; écouteur audio {(listener ? listener.name : "AUCUN")}\n");
        log.AppendLine($"Limites douces : {(ctl.softLimits ? "actives" : "désactivées")} — profondeur mini {ctl.surfaceMinDepth} m (+{ctl.surfaceBrakeZone} m de freinage), côtés : libre {ctl.sideFreeMargin} m / arrêt {ctl.sideStopMargin} m, bouts : libre {ctl.endFreeMargin} m / arrêt {ctl.endStopMargin} m ; surface de référence {ctl.surfaceY:F1}");

        EditorSceneManager.MarkSceneDirty(go.scene);
        AssetDatabase.SaveAssets();
        File.WriteAllText(Path.Combine(DiagDir, "voix.txt"), log.ToString());
        Selection.activeGameObject = go;
        Debug.Log("[Voix] Installée.\n" + log);
    }
}
#endif
