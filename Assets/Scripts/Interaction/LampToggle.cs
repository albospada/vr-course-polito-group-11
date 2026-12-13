using UnityEngine;

/// <summary>
/// REACT (3): accende/spegne una lampada (luci + materiale emissivo della lampadina).
/// Le luci collegate devono essere Realtime o Mixed: una luce Baked non cambia a runtime.
/// </summary>
public class LampToggle : Interactable
{
    [SerializeField] private Light[] lights;
    [Tooltip("Opzionale: renderer della lampadina/paralume da far brillare quando è accesa.")]
    [SerializeField] private Renderer[] bulbRenderers;
    [SerializeField] private Color bulbOnColor = new Color(1f, 0.8f, 0.5f);
    [SerializeField, Range(0f, 10f)] private float bulbOnIntensity = 3f;
    [SerializeField] private bool startOn = true;
    [SerializeField] private AudioSource clickSound;

    private bool isOn;

    public override string Prompt => isOn ? "Turn off" : "Turn on";

    protected override void Awake()
    {
        base.Awake();
        SetState(startOn);
    }

    public override void Interact()
    {
        SetState(!isOn);
        if (clickSound) clickSound.Play();
    }

    private void SetState(bool on)
    {
        // Toglie il glow prima di cambiare l'emissione e lo rimette dopo.
        SuspendGlow();

        isOn = on;
        foreach (var l in lights)
            if (l) l.enabled = on;

        foreach (var r in bulbRenderers)
        {
            if (!r) continue;
            var m = r.material;
            if (!m.HasProperty("_EmissionColor")) continue;
            m.EnableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", on ? bulbOnColor * bulbOnIntensity : Color.black);
        }

        ResumeGlow();
    }
}
