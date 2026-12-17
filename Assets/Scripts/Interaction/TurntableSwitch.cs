using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// A4 - Animazione in sequenza: giradischi.
/// Lo script cambia solo i parametri dell'Animator; la sequenza la decide il controller:
///   Idle --(playing)--> ArmDown --(fine clip)--> Playing (piatto che gira, loop)
///   Playing --(next o !playing)--> ArmUp --(fine clip)--> ArmDown (se playing) / Idle (se no)
/// Gli Animation Event chiamano NeedleDown() (fine di ArmDown) e NeedleUp() (inizio di ArmUp):
/// lì parte/si ferma la musica e l'oggetto annuncia "needle-down"/"needle-up" per i suoni.
/// E = suona / traccia successiva. Destro o Q (mentre lo punti) = stop.
/// </summary>
[RequireComponent(typeof(Animator))]
public class TurntableSwitch : Interactable
{
    static readonly int PlayingId = Animator.StringToHash("playing");
    static readonly int NextId = Animator.StringToHash("next");

    [Header("Musica")]
    [Tooltip("AudioSource della musica (oggetto Music, gruppo Music del mixer, Play On Awake spento).")]
    [SerializeField] private AudioSource musicSource;
    [SerializeField] private AudioClip[] tracks;

    private Animator animator;
    private bool playing;
    private int index;

    public override string Prompt => playing ? "Next record     [Q / Right click]  Stop" : "Play a record";

    protected override void Awake()
    {
        base.Awake();
        animator = GetComponent<Animator>();
        if (musicSource) { musicSource.playOnAwake = false; musicSource.loop = true; musicSource.Stop(); }
    }

    public override void Interact()
    {
        if (tracks == null || tracks.Length == 0) return;
        if (!playing)
        {
            playing = true;
            animator.SetBool(PlayingId, true);
            Announce("start");
        }
        else
        {
            index = (index + 1) % tracks.Length;
            animator.SetTrigger(NextId);
            Announce("next");
        }
    }

    void Update()
    {
        // Comando secondario, solo mentre il giocatore punta il giradischi.
        if (!playing || !IsHighlighted) return;
        bool stop = (Keyboard.current != null && Keyboard.current.qKey.wasPressedThisFrame)
                 || (Mouse.current != null && Mouse.current.rightButton.wasPressedThisFrame);
        if (!stop) return;
        playing = false;
        animator.SetBool(PlayingId, false);
        animator.ResetTrigger(NextId);
        Announce("stop");
    }

    // ---- Animation Events ----

    /// <summary>Fine della clip ArmDown: la puntina tocca il disco, parte la traccia.</summary>
    public void NeedleDown()
    {
        Announce("needle-down");
        if (musicSource && tracks.Length > 0)
        {
            musicSource.clip = tracks[index];
            musicSource.Play();
        }
    }

    /// <summary>Inizio della clip ArmUp: la puntina si alza, la musica si ferma.</summary>
    public void NeedleUp()
    {
        Announce("needle-up");
        if (musicSource) musicSource.Stop();
    }
}
