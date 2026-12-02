#if UNITY_EDITOR
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Tools > Sous-Marin > Diagnostic · Profil du canyon
/// Hauteur du fond (rochers + terrain) en coupe, pour savoir où finissent les parois de pierre.
/// Rapport : ClaudeDiag/canyon_profil.txt
/// </summary>
public static class CanyonProfile
{
    [MenuItem("Tools/Sous-Marin/Diagnostic · Profil du canyon", false, -1)]
    public static void Run()
    {
        var sb = new StringBuilder();
        var ctl = Object.FindAnyObjectByType<SubmarineController>(FindObjectsInactive.Include);
        var subRoot = ctl ? ctl.transform.root : null;
        Physics.SyncTransforms();
        float Top(float x, float z)
        {
            var hs = Physics.RaycastAll(new Vector3(x, 120f, z), Vector3.down, 300f, ~0, QueryTriggerInteraction.Ignore)
                .Where(h => { var n = h.collider.name.ToLowerInvariant(); return !n.Contains("water") && !n.Contains("sky") && (!subRoot || !h.collider.transform.IsChildOf(subRoot)); })
                .OrderBy(h => h.distance).ToList();
            return hs.Count > 0 ? hs[0].point.y : float.NaN;
        }
        Vector2 pmin = ctl ? ctl.playMinXZ : new Vector2(-23.25f, -68f), pmax = ctl ? ctl.playMaxXZ : new Vector2(23.25f, 118f);
        sb.AppendLine($"Zone jouable X {pmin.x}..{pmax.x}  Z {pmin.y}..{pmax.y}  — surface visible 58,8 / plan invisible 55,8");
        sb.AppendLine("Coupes en travers (hauteur du dessus du fond, m) ; colonnes = X");
        var xs = Enumerable.Range(0, 31).Select(i => -60f + i * 4f).ToArray();
        sb.AppendLine("   Z \\ X " + string.Join("", xs.Select(x => $"{x,5:F0}")));
        for (float z = pmin.y - 16f; z <= pmax.y + 16f; z += 8f)
            sb.AppendLine($"{z,8:F0} " + string.Join("", xs.Select(x => { float t = Top(x, z); return float.IsNaN(t) ? "    ·" : $"{t,5:F0}"; })));
        string dir = Path.GetFullPath(Path.Combine(Application.dataPath, "../ClaudeDiag"));
        Directory.CreateDirectory(dir);
        File.WriteAllText(Path.Combine(dir, "canyon_profil.txt"), sb.ToString());
        Debug.Log("[Profil canyon]\n" + sb);
    }
}
#endif
