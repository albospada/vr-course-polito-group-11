using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Mobile (sedia, poltrona, tavolo) che si può trascinare tenendo premuto il clic.
/// - Punta il mobile: glow + prompt (come tutti gli Interactable).
/// - Tieni premuto clic sinistro / E: il mobile segue il punto che guardi, scivolando sul pavimento.
/// - Rotella del mouse (o Q / R): lo ruoti su se stesso, per rimetterlo dritto davanti al tavolo.
/// - Rilasci il tasto: lo lasci lì.
/// Resta un corpo rigido vero: lo spostiamo cambiandone la velocità, quindi urta gli altri
/// mobili e le pareti invece di attraversarli. Se era caduto, mentre lo trascini si raddrizza.
/// </summary>
[RequireComponent(typeof(Rigidbody))]
public class DragFurniture : Interactable
{
    [Header("Trascinamento")]
    [Tooltip("Quanto velocemente il mobile raggiunge il punto puntato (1/s).")]
    [SerializeField] private float followStrength = 10f;
    [Tooltip("Velocità massima mentre lo trascini (unità/s).")]
    [SerializeField] private float maxSpeed = 15f;
    [Tooltip("Se si allontana più di così (es. bloccato dietro il bancone) viene lasciato.")]
    [SerializeField] private float breakDistance = 35f;
    [Tooltip("Gradi al secondo con Q / R; ogni scatto della rotella ruota di rotateStep gradi.")]
    [SerializeField] private float rotateSpeed = 90f;
    [SerializeField] private float rotateStep = 15f;
    [Tooltip("Quanto velocemente si raddrizza se era inclinato o caduto.")]
    [SerializeField] private float uprightSpeed = 6f;

    private Rigidbody body;
    private Transform cam;
    private bool dragging;
    private Vector3 grabOffset;     // punto afferrato, nello spazio del corpo rigido
    private float grabDistance;
    private Vector3 localUp;        // l'asse del modello che deve stare verso l'alto
    private float pendingYaw;

    public override bool CanInteract => Holding == null;
    public override string Prompt => "Tieni premuto per trascinare";

    protected override void Awake()
    {
        base.Awake();
        body = GetComponent<Rigidbody>();
        // Com'è appoggiato all'inizio è "dritto" (i modelli importati hanno spesso una rotazione di base).
        localUp = Quaternion.Inverse(transform.rotation) * Vector3.up;
    }

    public override void Interact()
    {
        if (!CanInteract) return;
        cam = Camera.main != null ? Camera.main.transform : null;
        if (cam == null) return;

        // Afferra il punto esatto che stai guardando (o il baricentro se il raggio lo manca).
        Vector3 point = body.worldCenterOfMass;
        if (Physics.Raycast(cam.position, cam.forward, out RaycastHit hit, breakDistance, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
            && hit.rigidbody == body)
            point = hit.point;

        grabOffset = Quaternion.Inverse(body.rotation) * (point - body.position);
        grabDistance = Vector3.Distance(cam.position, point);
        pendingYaw = 0f;
        dragging = true;
        Holding = this;
        body.WakeUp();
    }

    private static bool HoldPressed()
    {
        // Lettura diretta dei dispositivi (Input System): il tasto è già premuto quando inizia il trascinamento.
        return (Mouse.current != null && Mouse.current.leftButton.isPressed)
            || (Keyboard.current != null && Keyboard.current.eKey.isPressed)
            || (Gamepad.current != null && Gamepad.current.buttonWest.isPressed);
    }

    private void Update()
    {
        if (!dragging) return;
        if (!HoldPressed()) { Release(); return; }

        if (Mouse.current != null)
        {
            float scroll = Mouse.current.scroll.ReadValue().y;
            if (Mathf.Abs(scroll) > 0.01f) pendingYaw += Mathf.Sign(scroll) * rotateStep;
        }
        if (Keyboard.current != null)
        {
            if (Keyboard.current.qKey.isPressed) pendingYaw -= rotateSpeed * Time.deltaTime;
            if (Keyboard.current.rKey.isPressed) pendingYaw += rotateSpeed * Time.deltaTime;
        }
    }

    private void FixedUpdate()
    {
        if (!dragging || cam == null) return;

        // Posizione: il punto afferrato insegue il punto davanti alla camera, solo in orizzontale
        // (la gravità lo tiene sul pavimento).
        Vector3 grabbed = body.position + body.rotation * grabOffset;
        Vector3 target = cam.position + cam.forward * grabDistance;
        Vector3 delta = target - grabbed;
        delta.y = 0f;
        if (delta.magnitude > breakDistance) { Release(); return; }

        Vector3 v = Vector3.ClampMagnitude(delta * followStrength, maxSpeed);
        body.linearVelocity = new Vector3(v.x, body.linearVelocity.y, v.z);

        // Rotazione: si raddrizza e gira attorno all'asse verticale se usi rotella / Q / R.
        Vector3 currentUp = body.rotation * localUp;
        Quaternion upright = Quaternion.FromToRotation(currentUp, Vector3.up) * body.rotation;
        float yawStep = Mathf.Clamp(pendingYaw, -rotateSpeed * 2f * Time.fixedDeltaTime, rotateSpeed * 2f * Time.fixedDeltaTime);
        pendingYaw -= yawStep;
        Quaternion straighter = Quaternion.Slerp(body.rotation, upright, 1f - Mathf.Exp(-uprightSpeed * Time.fixedDeltaTime));
        body.angularVelocity = Vector3.zero;
        body.MoveRotation(Quaternion.AngleAxis(yawStep, Vector3.up) * straighter);
    }

    private void Release()
    {
        dragging = false;
        if (Holding == this) Holding = null;
        // Lasciato: si ferma quasi subito invece di scivolare via.
        body.linearVelocity = new Vector3(body.linearVelocity.x * 0.2f, body.linearVelocity.y, body.linearVelocity.z * 0.2f);
    }

    private void OnGUI()
    {
        if (!dragging) return;
        var style = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.LowerCenter, fontSize = 16, fontStyle = FontStyle.Bold };
        style.normal.textColor = Color.white;
        GUI.Label(new Rect(0, Screen.height - 60, Screen.width, 30),
                  "Rilascia il clic per lasciarlo     [Rotella / Q - R] Ruota", style);
    }

    private void OnDisable()
    {
        if (dragging) Release();
    }
}
