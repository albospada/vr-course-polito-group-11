using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Contratto condiviso dell'interazione (classe base astratta).
/// Il sensore conosce SOLO questa classe: per aggiungere un nuovo oggetto
/// interagibile basta creare una sottoclasse e implementare Interact(),
/// senza toccare InteractionSensor.
/// Si occupa anche del segnale visivo (glow) quando l'oggetto è puntato.
/// </summary>
public abstract class Interactable : MonoBehaviour
{
    [Header("Prompt")]
    [SerializeField] private string prompt = "Interact";

    [Header("Segnale (glow)")]
    [SerializeField] private Color highlightColor = new Color(1f, 0.72f, 0.3f);
    [Tooltip("Intensità del glow quando il giocatore punta l'oggetto.")]
    [SerializeField, Range(0f, 3f)] private float highlightIntensity = 0.2f;

    // Nomi della proprietà di emissione: URP Lit, glTFast, HDRP-like.
    private static readonly string[] EmissionProps = { "_EmissionColor", "emissiveFactor", "_EmissiveColor" };

    private Renderer[] renderers;
    private Material[] materials;
    private readonly List<(Material mat, string prop, Color original, bool keyword)> saved = new();

    /// <summary>True mentre il sensore sta puntando questo oggetto.</summary>
    protected bool IsHighlighted { get; private set; }

    private bool glowApplied;
    private int glowSuspended;

    /// <summary>
    /// Oggetto che il giocatore ha in mano in questo momento (null se nessuno).
    /// Finché c'è qualcosa in mano il sensore non invoca altre interazioni:
    /// l'oggetto in mano gestisce da solo i propri comandi.
    /// </summary>
    public static Interactable Holding
    {
        get => holding;
        protected set { holding = value; holdChangedFrame = Time.frameCount; }
    }
    private static Interactable holding;
    private static int holdChangedFrame = -1;

    /// <summary>True nel frame in cui qualcosa è stato preso o lasciato: quel clic è già "usato".</summary>
    public static bool HoldChangedThisFrame => holdChangedFrame == Time.frameCount;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() { holding = null; holdChangedFrame = -1; }   // utile se il Domain Reload è disattivato

    /// <summary>Testo mostrato a schermo quando l'oggetto è puntato.</summary>
    public virtual string Prompt => prompt;

    /// <summary>False mentre l'oggetto sta già reagendo (es. animazione in corso).</summary>
    public virtual bool CanInteract => true;

    /// <summary>Reazione specifica di ogni oggetto.</summary>
    public abstract void Interact();

    /// <summary>
    /// ANNOUNCE (A4): la reazione annuncia cosa è appena successo ("pickup", "place", "drink"...).
    /// Chi deve rispondere (es. InteractionAudio) si iscrive all'evento: il codice
    /// dell'interazione non sa niente di audio, l'audio non sa niente dell'interazione.
    /// </summary>
    public event System.Action<string> Reacted;

    /// <summary>Da chiamare nelle sottoclassi nel momento esatto in cui avviene qualcosa.</summary>
    protected void Announce(string what) => Reacted?.Invoke(what);

    protected virtual void Awake()
    {
        renderers = GetComponentsInChildren<Renderer>();
        EnsureCollider();
    }

    /// <summary>Glow: l'oggetto è puntato. Chiamato dal sensore.</summary>
    public void SetHighlighted(bool on)
    {
        if (on == IsHighlighted) return;
        IsHighlighted = on;
        RefreshGlow();
    }

    /// <summary>
    /// Da usare nelle sottoclassi che cambiano l'emissione dei propri materiali
    /// (es. una lampada): SuspendGlow() prima della modifica, ResumeGlow() dopo.
    /// </summary>
    protected void SuspendGlow() { glowSuspended++; RefreshGlow(); }
    protected void ResumeGlow() { glowSuspended = Mathf.Max(0, glowSuspended - 1); RefreshGlow(); }

    private void RefreshGlow()
    {
        float intensity = glowSuspended > 0 ? 0f
                        : IsHighlighted ? highlightIntensity : 0f;

        // Torna sempre allo stato originale, poi applica il livello richiesto.
        if (glowApplied)
        {
            foreach (var e in saved)
            {
                e.mat.SetColor(e.prop, e.original);
                if (!e.keyword) e.mat.DisableKeyword("_EMISSION");
            }
            saved.Clear();
            glowApplied = false;
        }
        if (intensity <= 0f) return;

        if (materials == null)
        {
            // .materials crea istanze per questo oggetto: gli altri oggetti con lo stesso materiale non si illuminano.
            var list = new List<Material>();
            foreach (var r in renderers) list.AddRange(r.materials);
            materials = list.ToArray();
        }

        foreach (var m in materials)
        {
            foreach (var p in EmissionProps)
            {
                if (!m.HasProperty(p)) continue;
                Color original = m.GetColor(p);
                saved.Add((m, p, original, m.IsKeywordEnabled("_EMISSION")));
                m.EnableKeyword("_EMISSION");
                m.SetColor(p, original + highlightColor * intensity);
                break;
            }
        }
        glowApplied = true;
    }

    /// <summary>Bounds di tutti i renderer figli, in coordinate mondo.</summary>
    protected Bounds GetWorldBounds()
    {
        if (renderers == null || renderers.Length == 0)
            return new Bounds(transform.position, Vector3.zero);

        Bounds b = renderers[0].bounds;
        for (int i = 1; i < renderers.Length; i++) b.Encapsulate(renderers[i].bounds);
        return b;
    }

    /// <summary>
    /// Suggerimento dei comandi in basso al centro, su una fascia scura. Si adatta alla
    /// dimensione della Game view (a capo se serve) e resta sempre dentro lo schermo.
    /// </summary>
    protected static void DrawHint(params string[] lines)
    {
        string text = string.Join("\n", System.Array.FindAll(lines, l => !string.IsNullOrEmpty(l)));
        if (text.Length == 0) return;
        var style = new GUIStyle(GUI.skin.label)
        {
            alignment = TextAnchor.MiddleCenter,
            fontSize = Mathf.Clamp(Mathf.RoundToInt(Screen.height / 32f), 11, 22),
            fontStyle = FontStyle.Bold,
            wordWrap = true
        };
        style.normal.textColor = Color.white;
        float w = Mathf.Min(Screen.width - 20f, 900f);
        float h = style.CalcHeight(new GUIContent(text), w - 16f) + 10f;
        var rect = new Rect((Screen.width - w) * 0.5f, Screen.height - h - Mathf.Max(16f, Screen.height * 0.08f), w, h);
        Color old = GUI.color;
        GUI.color = new Color(0f, 0f, 0f, 0.55f);
        GUI.DrawTexture(rect, Texture2D.whiteTexture);
        GUI.color = old;
        GUI.Label(new Rect(rect.x + 8f, rect.y + 5f, rect.width - 16f, rect.height - 10f), text, style);
    }

    // I modelli importati (GLB/DAE) spesso non hanno collider: senza, il raycast non li vede.
    private void EnsureCollider()
    {
        if (GetComponentInChildren<Collider>() != null || renderers.Length == 0) return;

        // Box nelle coordinate locali dell'oggetto, dagli angoli delle mesh: funziona anche
        // se l'oggetto è ruotato (es. GLB con rotazione -90 su X).
        bool any = false;
        Vector3 min = Vector3.zero, max = Vector3.zero;
        foreach (var r in renderers)
        {
            var mf = r.GetComponent<MeshFilter>();
            Bounds mb;
            Transform t;
            if (mf != null && mf.sharedMesh != null) { mb = mf.sharedMesh.bounds; t = r.transform; }
            else { mb = r.bounds; t = null; }
            for (int i = 0; i < 8; i++)
            {
                Vector3 c = mb.center + Vector3.Scale(mb.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                if (t != null) c = t.TransformPoint(c);
                c = transform.InverseTransformPoint(c);
                if (!any) { min = max = c; any = true; }
                else { min = Vector3.Min(min, c); max = Vector3.Max(max, c); }
            }
        }
        var box = gameObject.AddComponent<BoxCollider>();
        box.center = (min + max) * 0.5f;
        box.size = max - min;
    }
}
