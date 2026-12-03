using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using Unity.XR.CoreUtils; // XROrigin

/// <summary>
/// Pilotage du sous-marin au joystick Logitech Extreme 3D Pro.
/// - Déplacement par Rigidbody (inertie physique + télémétrie pour la plateforme motion).
/// - Cockpit fixe autour du joueur : le XR Origin doit être ENFANT de ce GameObject.
/// - Confort VR : tangage limité, pas de retournement possible, roulis auto-stabilisé.
/// À placer sur le GameObject "Submarine" (qui porte le Rigidbody).
/// </summary>
[RequireComponent(typeof(Rigidbody))]
public class SubmarineController : MonoBehaviour
{
    [Header("Références")]
    [Tooltip("Le XR Origin (rig VR), qui doit être un enfant de ce sous-marin.")]
    public XROrigin xrOrigin;
    [Tooltip("Repère placé à hauteur des yeux, dans le siège, orienté vers le hublot (enfant du sous-marin).")]
    public Transform seatAnchor;

    [Header("Puissance de pilotage")]
    [Tooltip("Poussée avant (contrôlée par la manette des gaz).")]
    public float thrustPower = 8f;
    [Tooltip("Vitesse MAXIMALE du sous-marin (m/s). Baisse-la pour un pilotage plus lent et confortable.")]
    public float maxSpeed = 5f;
    [Tooltip("Vitesse de tangage (°/s) — piquer / cabrer.")]
    public float pitchSpeed = 30f;
    [Tooltip("Vitesse de rotation cap (°/s) — tourner à gauche/droite.")]
    public float yawSpeed = 35f;
    [Tooltip("Angle de tangage maximal (°) — empêche de se retrouver la tête en bas.")]
    public float maxPitch = 40f;
    [Tooltip("Inclinaison de roulis visuelle max en virage (°).")]
    public float maxBank = 20f;
    [Tooltip("Vitesse de retour du roulis vers l'horizontale (°/s).")]
    public float bankReturnSpeed = 40f;
    [Tooltip("Lissage de la rotation (plus haut = plus réactif). Garde-le doux pour le confort VR.")]
    public float rotationSmooth = 4f;

    [Header("Réglage du joystick (Logitech Extreme 3D Pro)")]
    [Tooltip("Contrôle de la torsion du manche = le cap. Sur l'Extreme 3D Pro : 'rz'.")]
    public string yawControlName = "rz";
    [Tooltip("Coche si la torsion est lue de 0 à 1 (centre 0.5) au lieu de -1 à +1. VRAI pour l'Extreme 3D Pro (format BYTE).")]
    public bool yawCenteredAtZero = true;
    [Tooltip("Contrôle de la manette des gaz. Sur l'Extreme 3D Pro : 'slider'.")]
    public string throttleControlName = "slider";
    [Tooltip("Bouton qui déclenche le recentrage de la vue. Extreme 3D Pro : 'button4' = bouton bleu du dessus de la tête, arrière droit.")]
    public string recenterButtonName = "button4";
    [Tooltip("Décoché : le bouton du joystick ne recentre plus la vue (la touche C du clavier marche toujours).")]
    public bool joystickRecenterEnabled = true;
    [Tooltip("Zone morte appliquée aux axes (évite la dérive quand le manche est au centre).")]
    [Range(0f, 0.3f)] public float deadzone = 0.08f;

    [Header("Options")]
    [Tooltip("Pousser le manche vers l'avant fait plonger (convention pilote).")]
    public bool invertPitch = true;
    [Tooltip("Coche si la manette des gaz est lue de -1 à +1 (au lieu de 0 à 1).")]
    public bool throttleCenteredAtZero = false;
    [Tooltip("Inverse le sens de la manette des gaz si 'à fond' correspond à la position basse.")]
    public bool invertThrottle = false;
    [Tooltip("Permet de piloter au clavier si aucun joystick (I/K tangage, J/L cap, U/O gaz, R recentrer).")]
    public bool enableKeyboardFallback = true;

    /// <summary>
    /// Sous-marin immobile mais commandes actives (tutoriel) : les entrées sont lues (gaz, manche, recentrage),
    /// le sous-marin ne bouge pas. Piloté par la session d'expo.
    /// </summary>
    [System.NonSerialized] public bool holdPosition;
    [Header("Sous-marin immobile (tutoriel) : il se penche en douceur avec le manche")]
    [Tooltip("Tangage max quand on pousse / tire le manche (°).")]
    public float tutorialPitchTilt = 5f;
    [Tooltip("Le nez pivote un peu quand on tourne (°).")]
    public float tutorialYawTilt = 4f;
    [Tooltip("Inclinaison dans le virage (°).")]
    public float tutorialRollTilt = 6f;
    [Tooltip("Temps pour atteindre l'inclinaison (s) : plus long = plus doux, comme en conduite.")]
    public float tutorialTiltTime = 0.9f;
    float holdP, holdY, holdR, holdPv, holdYv, holdRv;

    [Header("Limites douces (surface et bords de la carte)")]
    [Tooltip("Le sous-marin est freiné et ramené en douceur au lieu de crever la surface ou de sortir du canyon.")]
    public bool softLimits = true;
    [Tooltip("Hauteur de la surface VISIBLE (Y monde). Lue dans FaunaZoneManager au démarrage.")]
    public float surfaceY = 58.8f;
    [Tooltip("Profondeur minimale sous la surface (m) : on ne remonte pas plus haut. Le haut de la coque reste juste sous l'eau.")]
    public float surfaceMinDepth = 1.6f;
    [Tooltip("Épaisseur de la zone de freinage sous cette limite (m). Petit = on peut s'approcher tout près de la surface.")]
    public float surfaceBrakeZone = 2.4f;
    [Tooltip("Zone jouable (X/Z monde). Lue sur la mini-map au démarrage.")]
    public Vector2 playMinXZ = new Vector2(-23.25f, -68f), playMaxXZ = new Vector2(23.25f, 118f);
    [Tooltip("Côtés (X) : distance au-delà de la zone jouable où l'on va librement (m). 18 m = on passe les parois de pierre (~±36) et on va 5 m au-delà.")]
    public float sideFreeMargin = 18f;
    [Tooltip("Côtés (X) : distance où le sous-marin est arrêté (m). Entre les deux : freinage + voix.")]
    public float sideStopMargin = 24f;
    [Tooltip("Avant / arrière du canyon (Z) : distance libre au-delà de la zone jouable (m).")]
    public float endFreeMargin = 10f;
    [Tooltip("Avant / arrière du canyon (Z) : distance d'arrêt (m). Le décor s'arrête peu après.")]
    public float endStopMargin = 16f;
    [Tooltip("Force de rappel max (m/s²) — plus forte que la poussée pour qu'on ne puisse pas forcer le passage.")]
    public float limitPush = 11f;

    /// <summary>0 = loin de la surface, 1 = à la profondeur minimale (au-delà : &gt; 1).</summary>
    public float SurfaceProximity { get; private set; }
    /// <summary>0 = zone libre (canyon + marge) ; 1 = à la distance d'arrêt (au-delà : &gt; 1).</summary>
    public float EdgeProximity { get; private set; }
    public bool OutsidePlayArea { get; private set; }

    [Header("Recentrage automatique")]
    [Tooltip("Place automatiquement les yeux du joueur sur le repère du siège au démarrage, quelle que soit sa position réelle sur la chaise.")]
    public bool recenterOnStart = true;
    [Tooltip("Délai avant ce recentrage (le temps que le casque soit suivi).")]
    public float recenterDelay = 1.0f;

    [Header("Direction")]
    [Tooltip("Pencher le manche gauche/droite fait TOURNER le sous-marin (en plus de la torsion). Plus intuitif sous l'eau.")]
    public bool steerWithLean = true;
    [Tooltip("Coche si pencher à gauche fait tourner à droite (inverse le sens).")]
    public bool invertLeanSteer = false;

    // --- Valeurs d'entrée exposées (pour le manche virtuel qui bouge dans le cockpit) ---
    public float PitchInput => pitchAxis;   // manche avant/arrière
    public float LeanInput  => rollAxis;    // manche gauche/droite
    public float TwistInput => twistAxis;   // torsion du manche
    public float ThrottleInput => throttleInput; // manette des gaz (0..1)
    public bool RecenterPressedThisFrame { get; private set; } // bouton de recentrage (pour le tutoriel)

    // --- État interne ---
    Rigidbody rb;
    float currentPitch, currentYaw, currentRoll;
    float pitchAxis, yawAxis, rollAxis, twistAxis, throttleInput;
    float kbThrottle;
    bool recenterRequested;
    AxisControl throttleControl;
    AxisControl yawControl;
    ButtonControl recenterControl;
    Joystick cachedJoystick;
    bool warnedNoJoystick;

    void Awake()
    {
        rb = GetComponent<Rigidbody>();
        rb.useGravity = false;                    // sous l'eau : pas de chute
        rb.interpolation = RigidbodyInterpolation.Interpolate; // rendu VR plus lisse

        Vector3 e = transform.eulerAngles;
        currentYaw = e.y;                         // on démarre dans l'orientation actuelle
        currentPitch = 0f;
        currentRoll = 0f;
    }

    System.Collections.IEnumerator Start()
    {
        var fz = FindAnyObjectByType<FaunaZoneManager>();
        if (fz) surfaceY = fz.waterSurfaceY;
        // La scène a un second plan d'eau INVISIBLE 3 m sous la surface (55,8 m) : un plafond qui empêche
        // de s'approcher de la surface et de passer au-dessus des parois. Le sous-marin le traverse ;
        // c'est la limite douce qui le retient juste sous la vraie surface.
        var mine = GetComponentsInChildren<Collider>(true);
        foreach (var c in FindObjectsByType<Collider>(FindObjectsSortMode.None))
        {
            if (!c.name.ToLowerInvariant().Contains("water") || c.bounds.size.x < 100f) continue;
            if (c.bounds.max.y < surfaceY - 0.5f)
                foreach (var m in mine) if (m) Physics.IgnoreCollision(m, c, true);
        }
        var mm = FindAnyObjectByType<CockpitMinimap>();
        if (mm) { playMinXZ = mm.playMinXZ; playMaxXZ = mm.playMaxXZ; }
        if (!recenterOnStart) yield break;
        yield return new WaitForSeconds(recenterDelay);
        // position seulement : on ne tourne pas la vue si le joueur regarde ailleurs à cet instant
        Recenter(false);
    }

    void Update()
    {
        RecenterPressedThisFrame = false;
        ReadInputs();

        if (recenterRequested)
        {
            Recenter();
            recenterRequested = false;
        }
    }

    void FixedUpdate()
    {
        if (holdPosition)
        {
            if (!rb.isKinematic)
            {
                rb.linearVelocity = Vector3.zero; rb.angularVelocity = Vector3.zero;
                rb.isKinematic = true;
            }
            // Immobile, mais le sous-marin se penche avec le manche (on voit que les commandes répondent) :
            // inclinaison autour de la position de départ, qui revient au neutre quand on lâche le manche.
            // entrées sans marche (pas de zone morte « en escalier ») puis amorties : départ et arrêt progressifs
            float ip = Soft(invertPitch ? -pitchAxis : pitchAxis), iy = Soft(yawAxis);
            float dt = Time.fixedDeltaTime, st = Mathf.Max(0.05f, tutorialTiltTime);
            holdP = Mathf.SmoothDamp(holdP, ip * tutorialPitchTilt, ref holdPv, st, Mathf.Infinity, dt);
            holdY = Mathf.SmoothDamp(holdY, iy * tutorialYawTilt, ref holdYv, st, Mathf.Infinity, dt);
            holdR = Mathf.SmoothDamp(holdR, -iy * tutorialRollTilt, ref holdRv, st, Mathf.Infinity, dt);
            rb.MoveRotation(Quaternion.Euler(currentPitch + holdP, currentYaw + holdY, currentRoll + holdR));
            return;
        }

        // --- Rotation (construite explicitement : jamais de tonneau involontaire) ---
        currentYaw   += Dz(yawAxis) * yawSpeed * Time.fixedDeltaTime;

        float pitchDir = invertPitch ? -pitchAxis : pitchAxis;
        currentPitch += Dz(pitchDir) * pitchSpeed * Time.fixedDeltaTime;
        currentPitch  = Mathf.Clamp(currentPitch, -maxPitch, maxPitch);

        // Le sous-marin "penche dans le tournant" : l'inclinaison visuelle suit le virage.
        float targetRoll = -Dz(yawAxis) * maxBank;
        currentRoll = Mathf.MoveTowards(currentRoll, targetRoll, bankReturnSpeed * Time.fixedDeltaTime);

        Quaternion target = Quaternion.Euler(currentPitch, currentYaw, currentRoll);
        rb.MoveRotation(Quaternion.Slerp(rb.rotation, target, rotationSmooth * Time.fixedDeltaTime));

        // --- Poussée avant (inertie via le Rigidbody) ---
        float thrust01 = Mathf.Clamp01(throttleInput);
        rb.AddRelativeForce(Vector3.forward * thrust01 * thrustPower, ForceMode.Acceleration);

        // --- Limites douces : surface et bords ---
        if (softLimits) ApplySoftLimits();

        // --- Plafond de vitesse ---
        Vector3 v = rb.linearVelocity;            // ancienne API Unity : rb.velocity
        if (v.magnitude > maxSpeed) rb.linearVelocity = v.normalized * maxSpeed;
    }

    // Comme un amortisseur : plus on s'approche de la limite, plus on est freiné puis ramené.
    // Jamais de mur sec, jamais de blocage : le joueur peut toujours repartir dans l'autre sens.
    void ApplySoftLimits()
    {
        float dt = Time.fixedDeltaTime;
        Vector3 p = rb.position, v = rb.linearVelocity;

        // ---- surface : on ne remonte pas au-dessus de minDepth
        float depth = surfaceY - p.y;
        float ks = Mathf.Clamp((surfaceMinDepth + surfaceBrakeZone - depth) / Mathf.Max(0.1f, surfaceBrakeZone), 0f, 2f);
        SurfaceProximity = ks;
        if (ks > 0f)
        {
            float k = Mathf.SmoothStep(0f, 1f, Mathf.Min(1f, ks)) + Mathf.Max(0f, ks - 1f);
            if (v.y > 0f) v.y = Mathf.MoveTowards(v.y, 0f, k * 6f * dt);   // la montée s'essouffle
            v.y -= k * limitPush * 0.35f * dt;                             // puis on redescend doucement
            // le nez se remet doucement à plat s'il pointe vers le haut (tangage négatif = nez en haut)
            if (currentPitch < 0f) currentPitch = Mathf.MoveTowards(currentPitch, 0f, k * 25f * dt);
        }

        // ---- bords du canyon (X et Z) : libre jusqu'à edgeFreeMargin au-delà du bord, freinage, arrêt à edgeStopMargin
        float ke = 0f;
        Vector3 inward = Vector3.zero;
        void Axis(float pos, float min, float max, Vector3 axis, float free, float stop)
        {
            float span = Mathf.Max(0.5f, stop - free);
            float outMin = min - pos, outMax = pos - max;           // > 0 = hors du canyon de ce côté
            if (outMin > free) { float k = (outMin - free) / span; inward += axis * k; ke = Mathf.Max(ke, k); }
            if (outMax > free) { float k = (outMax - free) / span; inward -= axis * k; ke = Mathf.Max(ke, k); }
        }
        Axis(p.x, playMinXZ.x, playMaxXZ.x, Vector3.right, sideFreeMargin, sideStopMargin);
        Axis(p.z, playMinXZ.y, playMaxXZ.y, Vector3.forward, endFreeMargin, endStopMargin);
        EdgeProximity = ke;
        OutsidePlayArea = p.x < playMinXZ.x || p.x > playMaxXZ.x || p.z < playMinXZ.y || p.z > playMaxXZ.y;
        if (ke > 0f)
        {
            Vector3 n = inward.normalized;
            float k = Mathf.SmoothStep(0f, 1f, Mathf.Min(1f, ke)) + Mathf.Max(0f, ke - 1f) * 3f;
            float outward = -Vector3.Dot(v, n);                               // vitesse vers l'extérieur
            if (outward > 0f) v += n * Mathf.Min(outward, k * 8f * dt);       // on freine la sortie
            v += n * (k * limitPush * dt);                                    // puis on ramène vers le canyon (plus fort que les gaz)
        }
        rb.linearVelocity = v;
    }

    void ReadInputs()
    {
        pitchAxis = 0f; yawAxis = 0f; rollAxis = 0f; twistAxis = 0f;
        bool haveJoystickThrottle = false;

        var js = Joystick.current;

        // Si la manette a été recréée (Play/recompile/reconnexion), on oublie les
        // contrôles mémorisés : sinon on lirait un appareil qui n'existe plus (NullReferenceException).
        if (js != cachedJoystick)
        {
            cachedJoystick = js;
            yawControl = null;
            throttleControl = null;
            recenterControl = null;
        }

        if (js != null)
        {
            Vector2 stick = js.stick.ReadValue();
            rollAxis  = stick.x;   // manche gauche/droite -> sert à TOURNER (voir plus bas)
            pitchAxis = stick.y;   // manche avant/arrière -> tangage

            // Cap : torsion du manche (contrôle 'rz' sur l'Extreme 3D Pro).
            if (yawControl == null)
                yawControl = js.TryGetChildControl<AxisControl>(yawControlName) ?? js.twist;
            if (yawControl != null)
            {
                float rawYaw = yawControl.ReadValue();
                yawAxis = yawCenteredAtZero ? (rawYaw * 2f - 1f) : rawYaw; // 0..1 -> -1..1
                twistAxis = yawAxis;   // torsion seule (pour le manche visuel), avant d'y ajouter la penchée
            }

            // Pencher le manche gauche/droite tourne AUSSI le sous-marin (en plus de la torsion).
            if (steerWithLean)
            {
                float lean = invertLeanSteer ? -rollAxis : rollAxis;
                yawAxis = Mathf.Clamp(yawAxis + lean, -1f, 1f);
            }

            // Gaz : manette des gaz (contrôle 'slider').
            if (throttleControl == null)
                throttleControl = js.TryGetChildControl<AxisControl>(throttleControlName);
            if (throttleControl != null)
            {
                float raw = throttleControl.ReadValue();
                float thr = throttleCenteredAtZero ? Mathf.InverseLerp(-1f, 1f, raw) : raw;
                if (invertThrottle) thr = 1f - thr;
                throttleInput = thr;
                haveJoystickThrottle = true;
            }

            if (recenterControl == null)
                recenterControl = js.TryGetChildControl<ButtonControl>(recenterButtonName);
            if (joystickRecenterEnabled && recenterControl != null && recenterControl.wasPressedThisFrame)
            {
                recenterRequested = true;
                RecenterPressedThisFrame = true;
            }
        }
        else if (!warnedNoJoystick)
        {
            Debug.LogWarning("[Submarine] Aucun joystick détecté. Vérifie l'Input Debugger, ou utilise le pilotage clavier (option activée).");
            warnedNoJoystick = true;
        }

        // --- Repli clavier (pour tester sans le joystick) ---
        if (enableKeyboardFallback && Keyboard.current != null)
        {
            var k = Keyboard.current;
            if (k.iKey.isPressed) pitchAxis = 1f;
            if (k.kKey.isPressed) pitchAxis = -1f;
            if (k.lKey.isPressed) { yawAxis = 1f; twistAxis = 1f; }
            if (k.jKey.isPressed) { yawAxis = -1f; twistAxis = -1f; }
            if (k.oKey.isPressed) kbThrottle += Time.deltaTime;
            if (k.uKey.isPressed) kbThrottle -= Time.deltaTime;
            kbThrottle = Mathf.Clamp01(kbThrottle);
            if (k.rKey.wasPressedThisFrame) { recenterRequested = true; RecenterPressedThisFrame = true; }

            if (!haveJoystickThrottle) throttleInput = kbThrottle;
        }
    }

    /// <summary>Réaligne la vue VR sur le siège (position + cap vers le hublot). Bulletproof, indépendant du runtime.</summary>
    void Recenter() => Recenter(true);

    /// <summary>Replace les yeux du joueur sur le siège (position seulement). Utilisé au début de chaque session d'expo.</summary>
    public void RecenterView() => Recenter(false);

    /// <summary>Recentrage complet demandé par l'opérateur (touche C) : yeux sur le siège + regard vers l'avant.
    /// Marche à tout moment, même en pause ; compte aussi comme l'étape « recentrer » du tutoriel.</summary>
    public void RecenterFromOperator() { Recenter(true); RecenterPressedThisFrame = true; }

    /// <summary>Remet le sous-marin à une pose donnée, immobile (début de session d'expo).</summary>
    public void ResetPose(Vector3 position, Quaternion rotation)
    {
        if (rb == null) rb = GetComponent<Rigidbody>();
        bool kin = rb.isKinematic;
        if (!kin) { rb.linearVelocity = Vector3.zero; rb.angularVelocity = Vector3.zero; }
        rb.position = position; rb.rotation = rotation;
        transform.SetPositionAndRotation(position, rotation);
        Vector3 e = rotation.eulerAngles;
        currentYaw = e.y; currentPitch = 0f; currentRoll = 0f;
        holdP = holdY = holdR = holdPv = holdYv = holdRv = 0f;
        kbThrottle = 0f;
    }

    void Recenter(bool alignYaw)
    {
        if (xrOrigin == null || seatAnchor == null || xrOrigin.Camera == null) return;

        // 1) Aligner le cap : on tourne le rig pour que le regard pointe vers le hublot.
        Transform cam = xrOrigin.Camera.transform;
        Vector3 camFwd = cam.forward;  camFwd.y = 0f;
        Vector3 seatFwd = seatAnchor.forward; seatFwd.y = 0f;
        if (alignYaw && camFwd.sqrMagnitude > 0.001f && seatFwd.sqrMagnitude > 0.001f)
        {
            float yaw = Vector3.SignedAngle(camFwd, seatFwd, Vector3.up);
            xrOrigin.RotateAroundCameraUsingOriginUp(yaw);
        }

        // 2) Placer les yeux du joueur exactement sur le repère du siège.
        xrOrigin.MoveCameraToWorldLocation(seatAnchor.position);
    }

    float Dz(float v) => Mathf.Abs(v) < deadzone ? 0f : v;
    // zone morte continue (0 au centre, puis progressif jusqu'à 1) : pas d'à-coup à la sortie de la zone morte
    float Soft(float v) => Mathf.Sign(v) * Mathf.Clamp01((Mathf.Abs(v) - deadzone) / Mathf.Max(1e-3f, 1f - deadzone));
}