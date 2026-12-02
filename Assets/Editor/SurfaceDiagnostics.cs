#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Tools > Sous-Marin > Diagnostic · Surface et alarme
/// Cherche pourquoi l'alarme de collision se déclenche près de la surface :
///  - hauteur de la surface utilisée par chaque script ;
///  - colliders proches de la surface (nom, type, hauteur) ;
///  - simulation des sondes de l'alarme à 3, 5, 7 et 9 m sous la surface sur toute la zone jouable :
///    qu'est-ce qui est touché et passe à travers le filtre « surface » actuel ?
/// Ne déplace rien. Rapport : ClaudeDiag/surface_alarme.txt
/// </summary>
public static class SurfaceDiagnostics
{
    static readonly Vector3[] dirs = {
        Vector3.forward, Vector3.back, Vector3.left, Vector3.right, Vector3.down, Vector3.up,
        new Vector3( 1,0,1), new Vector3(-1,0,1), new Vector3(0,-1,1), new Vector3(0,1,1)
    };

    [MenuItem("Tools/Sous-Marin/Diagnostic · Surface et alarme", false, -2)]
    public static void Run()
    {
        var sb = new StringBuilder();
        var fz = Object.FindAnyObjectByType<FaunaZoneManager>(FindObjectsInactive.Include);
        var cw = Object.FindAnyObjectByType<CollisionWarningSystem>(FindObjectsInactive.Include);
        var mm = Object.FindAnyObjectByType<CockpitMinimap>(FindObjectsInactive.Include);
        var ctl = Object.FindAnyObjectByType<SubmarineController>(FindObjectsInactive.Include);
        float surf = fz ? fz.waterSurfaceY : 58.8f;
        var water = new HashSet<Collider>(Object.FindObjectsByType<Collider>(FindObjectsSortMode.None).Where(c => { var n = c.name.ToLowerInvariant(); return n.Contains("water") || n.Contains("ocean") || n.Contains("sky"); }));
        float surfRef = surf;
        foreach (var c in water) if (c.name.ToLowerInvariant().Contains("water") && c.bounds.size.x > 100f) surfRef = Mathf.Min(surfRef, c.bounds.max.y);
        sb.AppendLine($"Surface : FaunaZoneManager {(fz ? fz.waterSurfaceY.ToString("F2") : "—")} | Alarme {(cw ? cw.waterSurfaceY.ToString("F2") : "—")} (marge {(cw ? cw.surfaceMargin : 0f)} m, ignorer {(cw ? cw.ignoreWaterSurface : false)}) | Carte {(mm ? mm.waterSurfaceY.ToString("F2") : "—")} | Sous-marin {(ctl ? ctl.surfaceY.ToString("F2") : "—")}");
        if (ctl) sb.AppendLine($"Sous-marin : position {ctl.transform.position} → profondeur {surf - ctl.transform.position.y:F1} m ; limites douces min {ctl.surfaceMinDepth} m + {ctl.surfaceBrakeZone} m");
        if (cw) sb.AppendLine($"Alarme : alerte {cw.warningDistance} m, critique {cw.criticalDistance} m, masque {cw.obstacleMask.value}, forwardBias {cw.forwardBias}");

        // ---- objets d'eau / de surface
        sb.AppendLine("\n== Objets dont le nom évoque l'eau / le ciel ==");
        foreach (var t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            string n = t.name.ToLowerInvariant();
            if (!(n.Contains("water") || n.Contains("eau") || n.Contains("surface") || n.Contains("sky") || n.Contains("ocean") || n.Contains("caustic"))) continue;
            var r = t.GetComponent<Renderer>();
            var cs = t.GetComponents<Collider>();
            sb.AppendLine($"  {Path(t)}  pos.y {t.position.y:F2}  actif {t.gameObject.activeInHierarchy}  rendu {(r ? $"{r.bounds.min.y:F1}..{r.bounds.max.y:F1}" : "—")}  colliders [{string.Join(", ", cs.Select(c => $"{c.GetType().Name}{(c.isTrigger ? "(trigger)" : "")} {(c.enabled ? "" : "OFF ")}{c.bounds.min.y:F1}..{c.bounds.max.y:F1}"))}]  calque {LayerMask.LayerToName(t.gameObject.layer)}");
        }

        // ---- colliders non-trigger proches de la surface
        sb.AppendLine($"\n== Colliders solides dont le haut dépasse {surf - 12f:F1} (12 m sous la surface) ==");
        var subRoot = ctl ? ctl.transform.root : null;
        var near = Object.FindObjectsByType<Collider>(FindObjectsInactive.Exclude, FindObjectsSortMode.None)
            .Where(c => c.enabled && !c.isTrigger && (!subRoot || !c.transform.IsChildOf(subRoot)) && c.bounds.max.y > surf - 12f)
            .OrderByDescending(c => c.bounds.size.x * c.bounds.size.z).Take(40).ToList();
        foreach (var c in near)
            sb.AppendLine($"  {Path(c.transform)}  {c.GetType().Name}  y {c.bounds.min.y:F1}..{c.bounds.max.y:F1}  taille {c.bounds.size.x:F0}×{c.bounds.size.z:F0}  calque {LayerMask.LayerToName(c.gameObject.layer)}");

        // ---- simulation des sondes de l'alarme près de la surface
        sb.AppendLine($"\n== Simulation des sondes de l'alarme, NOUVELLE logique (surface de référence {surfRef:F1} ; plans d'eau ignorés ; sondes vers le haut ignorées à moins de {(cw ? cw.upwardIgnoreDepth : 10f)} m) ==");
        surf = surfRef;
        Physics.SyncTransforms();
        float range = cw ? cw.warningDistance : 8f;
        int mask = cw ? cw.obstacleMask.value : ~0;
        Vector2 pmin = ctl ? ctl.playMinXZ : new Vector2(-23, -68), pmax = ctl ? ctl.playMaxXZ : new Vector2(23, 118);
        var tally = new Dictionary<string, int>();
        var dirTally = new Dictionary<string, int>();
        foreach (float depth in new[] { 3f, 5f, 7f, 9f })
        {
            int probes = 0, alarmed = 0, alarmedSurfaceFilterOnly = 0;
            for (float x = pmin.x + 3f; x <= pmax.x - 3f; x += 6f)
                for (float z = pmin.y + 3f; z <= pmax.y - 3f; z += 8f)
                {
                    Vector3 o = new Vector3(x, surf - depth, z);
                    // on ne sonde que de l'eau libre (pas dans le terrain)
                    bool solid = Physics.RaycastAll(o + Vector3.up * 30f, Vector3.down, 30f - 0.5f, mask, QueryTriggerInteraction.Ignore)
                                        .Any(h => !water.Contains(h.collider) && (!subRoot || !h.collider.transform.IsChildOf(subRoot)) && h.point.y > o.y);
                    if (solid) continue;
                    probes++;
                    bool any = false, anyIgnoringUp = false;
                    foreach (var d in dirs)
                    {
                        if (d.normalized.y > 0.3f && depth < (cw ? cw.upwardIgnoreDepth : 10f)) continue;
                        var hits = Physics.RaycastAll(o, d.normalized, range, mask, QueryTriggerInteraction.Ignore);
                        foreach (var h in hits.OrderBy(h => h.distance))
                        {
                            if (subRoot && h.collider.transform.IsChildOf(subRoot)) continue;
                            bool filtered = water.Contains(h.collider) || h.point.y > surfRef - (cw ? cw.surfaceMargin : 1.5f);
                            if (filtered) continue;
                            any = true;
                            if (d.y <= 0.01f) anyIgnoringUp = true;
                            string key = $"{Path(h.collider.transform)} ({h.collider.GetType().Name}, impact y {Mathf.Round(h.point.y)})";
                            tally[key] = tally.TryGetValue(key, out int k) ? k + 1 : 1;
                            string dk = d.y > 0.01f ? "vers le haut" : d.y < -0.01f ? "vers le bas" : "horizontale";
                            dirTally[dk] = dirTally.TryGetValue(dk, out int k2) ? k2 + 1 : 1;
                            break;
                        }
                    }
                    if (any) alarmed++;
                    if (any && !anyIgnoringUp) alarmedSurfaceFilterOnly++;
                }
            sb.AppendLine($"  à {depth} m : {probes} points en eau libre, alarme sur {alarmed} ; dont {alarmedSurfaceFilterOnly} UNIQUEMENT à cause des sondes vers le haut");
        }
        sb.AppendLine("  Directions des sondes qui déclenchent : " + string.Join(", ", dirTally.Select(kv => $"{kv.Key} {kv.Value}")));
        sb.AppendLine("  Objets touchés (les plus fréquents) :");
        foreach (var kv in tally.OrderByDescending(kv => kv.Value).Take(15)) sb.AppendLine($"    {kv.Value,4} × {kv.Key}");

        string dir = System.IO.Path.GetFullPath(System.IO.Path.Combine(Application.dataPath, "../ClaudeDiag"));
        Directory.CreateDirectory(dir);
        File.WriteAllText(System.IO.Path.Combine(dir, "surface_alarme.txt"), sb.ToString());
        Debug.Log("[Diagnostic surface]\n" + sb);
    }

    static string Path(Transform t)
    {
        var parts = new List<string>();
        for (int i = 0; t && i < 4; i++, t = t.parent) parts.Insert(0, t.name);
        return string.Join("/", parts);
    }
}
#endif
