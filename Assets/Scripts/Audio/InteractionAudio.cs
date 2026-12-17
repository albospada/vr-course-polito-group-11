using UnityEngine;

/// <summary>
/// L'audio RISPONDE all'interazione (A4).
/// Va sullo stesso oggetto di un Interactable: si iscrive al suo evento Reacted e,
/// per ogni reazione annunciata ("pickup", "place", "drink"...), suona il clip collegato
/// con PlayOneShot dalla propria AudioSource (Output = gruppo SFX del mixer, 3D).
/// Opzionale: un suono in loop che parte e si ferma con due reazioni (es. il getto
/// della bottiglia: "pour-start" / "pour-stop", la sedia: "grab" / "release").
/// </summary>
[RequireComponent(typeof(AudioSource))]
public class InteractionAudio : MonoBehaviour
{
    [System.Serializable]
    public class Cue
    {
        [Tooltip("Nome della reazione annunciata dall'Interactable, es. pickup, place, drink, ice.")]
        public string reaction;
        public AudioClip clip;
        [Range(0f, 1f)] public float volume = 1f;
        [Tooltip("Secondi minimi tra due ripetizioni (es. 3 cubetti che cadono insieme = un solo suono).")]
        public float cooldown = 0f;
        [System.NonSerialized] public float lastPlayed = -100f;
    }

    [SerializeField] private Interactable target;
    [SerializeField] private Cue[] cues;

    [Header("Loop (opzionale)")]
    [SerializeField] private AudioClip loopClip;
    [SerializeField] private string loopStartReaction;
    [SerializeField] private string loopStopReaction;
    [SerializeField, Range(0f, 1f)] private float loopVolume = 1f;

    [Tooltip("Variazione casuale dell'intonazione: lo stesso suono ripetuto non sembra registrato.")]
    [SerializeField, Range(0f, 0.3f)] private float pitchVariation = 0.06f;

    private AudioSource source;
    private AudioSource loopSource;

    // Quando si aggiunge il componente: impostazioni di partenza per un suono nel mondo.
    private void Reset()
    {
        var s = GetComponent<AudioSource>();
        s.playOnAwake = false;
        s.spatialBlend = 1f;
        s.dopplerLevel = 0f;
        s.minDistance = 8f;     // la scena è in scala ~9x: 8 unità ≈ 1 m reale
        s.maxDistance = 150f;
    }

    private void Awake()
    {
        if (target == null) target = GetComponent<Interactable>();
        source = GetComponent<AudioSource>();
        source.playOnAwake = false;

        if (loopClip != null)
        {
            // Seconda sorgente con le stesse impostazioni, solo per il loop.
            loopSource = gameObject.AddComponent<AudioSource>();
            loopSource.outputAudioMixerGroup = source.outputAudioMixerGroup;
            loopSource.spatialBlend = source.spatialBlend;
            loopSource.rolloffMode = source.rolloffMode;
            loopSource.minDistance = source.minDistance;
            loopSource.maxDistance = source.maxDistance;
            loopSource.dopplerLevel = source.dopplerLevel;
            loopSource.playOnAwake = false;
            loopSource.loop = true;
            loopSource.clip = loopClip;
            loopSource.volume = loopVolume;
        }
    }

    private void OnEnable()
    {
        if (target != null) target.Reacted += OnReacted;
    }

    private void OnDisable()
    {
        if (target != null) target.Reacted -= OnReacted;
        if (loopSource != null) loopSource.Stop();
    }

    private void OnReacted(string reaction)
    {
        if (loopSource != null)
        {
            if (reaction == loopStartReaction && !loopSource.isPlaying) loopSource.Play();
            else if (reaction == loopStopReaction) loopSource.Stop();
        }

        if (cues == null) return;
        foreach (var cue in cues)
        {
            if (cue.clip == null || cue.reaction != reaction) continue;
            if (Time.time - cue.lastPlayed < cue.cooldown) continue;
            cue.lastPlayed = Time.time;
            source.pitch = 1f + Random.Range(-pitchVariation, pitchVariation);
            source.PlayOneShot(cue.clip, cue.volume);
        }
    }
}
