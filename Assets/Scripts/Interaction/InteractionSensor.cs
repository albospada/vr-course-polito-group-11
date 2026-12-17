using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// SENSE + SIGNAL + INVOKE.
/// Va sul player (insieme a FirstPersonDesktop). Ogni frame lancia un raggio
/// dal centro della camera: se colpisce un Interactable lo evidenzia e mostra
/// il prompt; quando il giocatore preme Interact (Input System) chiama
/// Interact() sul bersaglio, senza sapere di che tipo di oggetto si tratta.
/// </summary>
public class InteractionSensor : MonoBehaviour
{
    [SerializeField] private Camera viewCamera;
    [SerializeField] private float maxDistance = 2.5f;
    [SerializeField] private LayerMask layers = ~0;

    [Tooltip("Opzionale. Se vuoto viene creata un'azione con clic sinistro / tasto E / tasto ovest del gamepad.")]
    [SerializeField] private InputActionReference interactAction;

    private InputAction action;
    private Interactable current;

    private void Awake()
    {
        if (viewCamera == null) viewCamera = GetComponentInChildren<Camera>();
        if (viewCamera == null) viewCamera = Camera.main;

        if (interactAction != null)
        {
            action = interactAction.action;
        }
        else
        {
            action = new InputAction("Interact", InputActionType.Button);
            action.AddBinding("<Keyboard>/e");
            action.AddBinding("<Mouse>/leftButton");
            action.AddBinding("<Gamepad>/buttonWest");
        }
    }

    private void OnEnable() => action.Enable();

    private void OnDisable()
    {
        action.Disable();
        SetCurrent(null);
    }

    private void Update()
    {
        // SENSE: cosa sta guardando il giocatore?
        Interactable target = null;
        var ray = new Ray(viewCamera.transform.position, viewCamera.transform.forward);
        if (Physics.Raycast(ray, out RaycastHit hit, maxDistance, layers, QueryTriggerInteraction.Ignore))
            target = hit.collider.GetComponentInParent<Interactable>();

        if (target != null && !target.CanInteract) target = null;

        // SIGNAL: il glow segue il sensore.
        SetCurrent(target);

        // INVOKE: stessa chiamata per tutti, reazione diversa per ciascuno.
        // Se hai già qualcosa in mano, i comandi li gestisce l'oggetto in mano.
        if (current != null && Interactable.Holding == null && !Interactable.HoldChangedThisFrame && action.WasPressedThisFrame())
            current.Interact();
    }

    private void SetCurrent(Interactable next)
    {
        if (next == current) return;
        if (current != null) current.SetHighlighted(false);
        current = next;
        if (current != null) current.SetHighlighted(true);
    }

    // Mirino + prompt, senza bisogno di Canvas in scena.
    private void OnGUI()
    {
        float cx = Screen.width * 0.5f, cy = Screen.height * 0.5f;
        bool onTarget = current != null && Interactable.Holding == null;
        const float size = 4f;

        Color old = GUI.color;
        GUI.color = new Color(1f, 1f, 1f, 0.6f);   // il mirino resta neutro: l'unico segnale è il glow + il prompt
        GUI.DrawTexture(new Rect(cx - size / 2, cy - size / 2, size, size), Texture2D.whiteTexture);
        GUI.color = old;

        if (!onTarget) return;
        var style = new GUIStyle(GUI.skin.label)
        {
            alignment = TextAnchor.UpperCenter,
            fontSize = 18,
            fontStyle = FontStyle.Bold,
            wordWrap = true
        };
        style.normal.textColor = Color.white;
        // Larghezza e altezza calcolate sul testo: i prompt lunghi vanno a capo invece di essere tagliati.
        string text = "[Left click / E]  " + current.Prompt;
        float w = Mathf.Min(Screen.width - 20f, 900f);
        float h = style.CalcHeight(new GUIContent(text), w);
        GUI.Label(new Rect(cx - w / 2, cy + 18, w, h), text, style);
    }
}
