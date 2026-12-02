using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// VOIX DE BORD — l'ordinateur du sous-marin parle au pilote (voix féminine, effet haut-parleur de cockpit).
///
/// • Alertes (pendant l'exploration seulement) :
///     surface trop proche → bip sonar doux + « Replongez pour observer les créatures »
///     trop loin du canyon → bip sonar doux + « Vous sortez du canyon. Faites demi-tour. Regardez la carte… » (une seule phrase)
///     obstacle tout près  → « Attention, obstacle proche »
/// • Déroulé de la session (appelé par ExpoSession) : carte, départ, nouvelle zone, dernière minute, fin.
///
/// Règles anti-agacement : une phrase ne revient pas avant son délai, jamais deux voix en même temps,
/// un petit silence entre deux messages, l'alarme de collision baisse pendant que la voix parle.
/// Les fichiers sont dans Assets/Sounds/Voix : on peut les remplacer par de vrais enregistrements
/// (même nom de fichier) sans rien toucher d'autre.
/// </summary>
public class ShipVoice : MonoBehaviour
{
    [Serializable]
    public class Line
    {
        public string key;
        public AudioClip clip;
        [Tooltip("Délai minimal avant de répéter cette phrase, compté après la fin de la phrase (s).")]
        public float cooldown = 20f;
        [Tooltip("Plus haut = plus important (peut couper une phrase moins importante).")]
        public int priority = 1;
    }

    [Header("Références")]
    public SubmarineController submarine;
    public CollisionWarningSystem collision;
    public ExpoSession session;
    public AudioSource voiceSource;
    public AudioSource beepSource;
    public AudioClip sonarBeep;

    [Header("Phrases")]
    public List<Line> lines = new List<Line>();

    [Header("Réglages")]
    [Range(0f, 1f)] public float voiceVolume = 0.5f;
    [Range(0f, 1f)] public float beepVolume = 0.25f;
    [Tooltip("Volume de l'alarme de collision pendant que la voix parle.")]
    [Range(0f, 1f)] public float duckAlarm = 0.25f;
    [Tooltip("Silence minimal entre deux messages (s).")]
    public float gapBetween = 1.5f;
    [Tooltip("Pas d'alerte pendant les premières secondes de l'exploration (s).")]
    public float graceAfterStart = 6f;

    readonly Dictionary<string, Line> byKey = new Dictionary<string, Line>();
    readonly Dictionary<string, float> lastSaid = new Dictionary<string, float>();
    Line current;
    float busyUntil, nextBeep, obstacleTime, exploreSince = -1f;
    int surfaceAlt;
    float duck = 1f;

    void Awake()
    {
        foreach (var l in lines) if (l != null && !string.IsNullOrEmpty(l.key)) byKey[l.key] = l;
        if (!submarine) submarine = FindAnyObjectByType<SubmarineController>();
        if (!collision) collision = FindAnyObjectByType<CollisionWarningSystem>();
        if (!session) session = FindAnyObjectByType<ExpoSession>();
    }

    public bool Has(string key) => byKey.TryGetValue(key, out var l) && l.clip;

    /// <summary>Fait parler la voix. force = ignore le délai de répétition (événements de la session).</summary>
    public bool Say(string key, bool force = false)
    {
        if (!voiceSource || !byKey.TryGetValue(key, out var line) || !line.clip) return false;
        float now = Time.time;
        if (!force && lastSaid.TryGetValue(key, out float t) && now - t < line.cooldown) return false;
        bool speaking = voiceSource.isPlaying;
        if (speaking && current != null && line.priority <= current.priority) return false;   // on ne coupe pas plus important
        if (!speaking && now < busyUntil && !force) return false;                               // petit silence entre deux messages
        voiceSource.Stop();
        voiceSource.clip = line.clip;
        voiceSource.volume = voiceVolume;
        voiceSource.Play();
        current = line;
        lastSaid[key] = now + line.clip.length;   // le délai de répétition compte à partir de la FIN de la phrase
        busyUntil = now + line.clip.length + gapBetween;
        return true;
    }

    /// <summary>Annonce d'une nouvelle zone (nom de la zone si la phrase existe).</summary>
    public void SayZone(int index)
    {
        if (!Say($"zone_{index + 1}", true)) Say("zone", true);
    }

    void Update()
    {
        // pause confort : silence complet, rien ne se déclenche
        var cs = ComfortStop.Active;
        if (cs && cs.IsStopped)
        {
            if (voiceSource && voiceSource.isPlaying) voiceSource.Stop();
            obstacleTime = 0f;
            return;
        }

        // alarme de collision baissée pendant que la voix parle
        bool speaking = voiceSource && voiceSource.isPlaying;
        duck = Mathf.MoveTowards(duck, speaking ? duckAlarm : 1f, Time.deltaTime * 3f);
        if (collision) collision.volumeScale = duck;

        bool exploring = session ? session.Current == ExpoSession.State.Exploration : true;
        if (!exploring || !submarine) { exploreSince = -1f; return; }
        if (exploreSince < 0f) exploreSince = Time.time;
        if (Time.time - exploreSince < graceAfterStart) return;

        float sp = submarine.SurfaceProximity, ep = submarine.EdgeProximity;

        // ---- bip sonar doux : de plus en plus rapide en approchant de la surface ou de l'arrêt hors du canyon
        float near = Mathf.Max(sp > 0.25f ? sp : 0f, ep > 0f ? 0.2f + 0.8f * ep : 0f);
        if (near > 0.15f && beepSource && sonarBeep && Time.time >= nextBeep && !speaking)
        {
            beepSource.PlayOneShot(sonarBeep, beepVolume);
            nextBeep = Time.time + Mathf.Lerp(1.8f, 0.7f, Mathf.Clamp01((near - 0.15f) / 0.85f));
        }

        // ---- phrases
        // trop loin du canyon (au-delà de la marge libre) : UNE seule phrase, un seul délai de répétition
        if (ep > 0f) Say("bord_1");
        // surface : seulement quand on est vraiment tout près (moins de ~3 m sous l'eau), au milieu du freinage
        bool nearSurface = sp > 0.5f;
        if (nearSurface) { if (Say(surfaceAlt == 0 ? "surface_1" : "surface_2")) surfaceAlt ^= 1; }

        // obstacle : jamais près de la surface (c'est la voix « surface » qui parle là)
        if (!nearSurface && collision && collision.WarningLevel > 0.85f) obstacleTime += Time.deltaTime; else obstacleTime = 0f;
        if (obstacleTime > 0.6f) Say("obstacle");
    }
}
