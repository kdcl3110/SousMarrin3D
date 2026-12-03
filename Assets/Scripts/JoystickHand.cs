using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;

/// <summary>
/// Main du pilote posée sur le manche virtuel. La pose « au repos » et la pose « bouton enfoncé »
/// de l'index (gâchette) et du pouce (bouton du pouce) sont préparées dans l'éditeur
/// (Tools > Sous-Marin > Main · 4) Poser la main sur le manche) ; ce script passe de l'une à l'autre
/// quand le joueur appuie sur les vrais boutons du joystick.
/// La main est enfant du pivot du manche : elle suit aussi les inclinaisons et la torsion.
/// Bouton de PAUSE (bouton 3, dessus de la tête, arrière gauche) : le pouce se lève, va sur le bouton et l'enfonce
/// (poses préparées par Tools > Sous-Marin > Pause · Bouton orange + pouce).
/// </summary>
public class JoystickHand : MonoBehaviour
{
    [Header("Boutons du joystick")]
    [Tooltip("Bouton sous l'index (Input Debugger). Sur l'Extreme 3D Pro : 'trigger'.")]
    public string indexButton = "trigger";
    [Tooltip("Bouton sous le pouce. Sur l'Extreme 3D Pro : 'button2'.")]
    public string thumbButton = "button2";
    [Tooltip("Vitesse d'enfoncement / de relâchement des doigts.")]
    public float speed = 14f;

    [Header("Articulations (remplies par l'outil)")]
    public Transform[] indexJoints;
    public Quaternion[] indexRelaxed, indexPressed;
    public Transform[] thumbJoints;
    public Quaternion[] thumbRelaxed, thumbPressed;

    [Header("Pouce sur le bouton de pause (dessus de la tête)")]
    [Tooltip("Bouton de pause (Input Debugger). Extreme 3D Pro : 'button3' = arrière gauche de la tête.")]
    public string pauseButton = "button3";
    [Tooltip("Vitesse du pouce qui monte appuyer sur le bouton de pause.")]
    public float pauseSpeed = 5f;
    public Quaternion[] thumbLift, thumbTop;   // pouce levé au-dessus du bouton, puis pouce qui appuie
    [Tooltip("La main remonte un peu le long du manche pour que le pouce atteigne le bouton (repère du parent).")]
    public Vector3 handSlide;

    float indexT, thumbT, pauseT;
    Vector3 handRest; bool restSet;
    Joystick cached;
    ButtonControl indexCtl, thumbCtl, pauseCtl;

    void Awake() { handRest = transform.localPosition; restSet = true; }

    void Update()
    {
        var js = Joystick.current;
        if (js != cached) { cached = js; indexCtl = thumbCtl = pauseCtl = null; }
        if (js != null)
        {
            if (indexCtl == null) indexCtl = js.TryGetChildControl<ButtonControl>(indexButton);
            if (thumbCtl == null) thumbCtl = js.TryGetChildControl<ButtonControl>(thumbButton);
            if (pauseCtl == null && !string.IsNullOrEmpty(pauseButton)) pauseCtl = js.TryGetChildControl<ButtonControl>(pauseButton);
        }
        bool ip = indexCtl != null && indexCtl.isPressed;
        bool tp = thumbCtl != null && thumbCtl.isPressed;
        bool pp = pauseCtl != null && pauseCtl.isPressed;
        var kb = Keyboard.current; // test au clavier : Alt+I = index, Alt+O = pouce, Alt+P = pouce sur le bouton de pause
        if (kb != null && kb.leftAltKey.isPressed) { ip |= kb.iKey.isPressed; tp |= kb.oKey.isPressed; pp |= kb.pKey.isPressed; }

        indexT = Mathf.MoveTowards(indexT, ip ? 1f : 0f, speed * Time.deltaTime);
        thumbT = Mathf.MoveTowards(thumbT, tp ? 1f : 0f, speed * Time.deltaTime);
        Apply(indexJoints, indexRelaxed, indexPressed, indexT);
        Apply(thumbJoints, thumbRelaxed, thumbPressed, thumbT);

        // pouce vers le bouton de pause : il se lève (65 % du trajet), puis descend appuyer ; même chemin au retour
        pauseT = Mathf.MoveTowards(pauseT, pp ? 1f : 0f, pauseSpeed * Time.deltaTime);
        if (restSet) transform.localPosition = handRest + handSlide * Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(pauseT / 0.65f));
        if (pauseT > 0.001f && thumbJoints != null && thumbLift != null && thumbTop != null)
        {
            const float split = 0.65f;
            for (int i = 0; i < thumbJoints.Length && i < thumbLift.Length && i < thumbTop.Length; i++)
            {
                if (!thumbJoints[i]) continue;
                thumbJoints[i].localRotation = pauseT < split
                    ? Quaternion.Slerp(thumbJoints[i].localRotation, thumbLift[i], Mathf.SmoothStep(0f, 1f, pauseT / split))
                    : Quaternion.Slerp(thumbLift[i], thumbTop[i], Mathf.SmoothStep(0f, 1f, (pauseT - split) / (1f - split)));
            }
        }
    }

    static void Apply(Transform[] j, Quaternion[] a, Quaternion[] b, float t)
    {
        if (j == null || a == null || b == null) return;
        for (int i = 0; i < j.Length && i < a.Length && i < b.Length; i++)
            if (j[i]) j[i].localRotation = Quaternion.Slerp(a[i], b[i], t);
    }
}
