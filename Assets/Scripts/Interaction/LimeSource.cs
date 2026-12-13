using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Vaschetta dei lime: una fonte che non si svuota. Clic/E prende uno spicchio in mano
/// (una copia di uno degli spicchi del modello). Con lo spicchio in mano:
/// tasto destro/Q su un bicchiere lo infila sul bordo, clic/E lo rimette nella vaschetta.
/// </summary>
public class LimeSource : Interactable
{
    [Header("Spicchio")]
    [Tooltip("Modello dello spicchio. Vuoto = copia il primo spicchio di questo oggetto.")]
    [SerializeField] private GameObject wedgeModel;
    [Tooltip("Dimensione dello spicchio rispetto a quelli nella vaschetta.")]
    [SerializeField] private float wedgeScale = 0.8f;

    [Header("In mano")]
    [SerializeField] private Vector3 holdOffset = new Vector3(0.1f, -0.12f, 0.4f);
    [SerializeField] private float reach = 2.5f;
    [Tooltip("Rapporto tra la scena e la realtà (la scena è circa 10 volte più grande).")]
    [SerializeField] private float sceneScale = 10f;

    [Header("Sul bordo del bicchiere")]
    [Tooltip("Rotazione dello spicchio sul bordo (gradi, nello spazio del modello).")]
    [SerializeField] private Vector3 rimRotation = Vector3.zero;
    [Tooltip("Quanto lo spicchio scende sotto il bordo (frazione della sua altezza).")]
    [SerializeField] private float rimSink = 0.35f;

    private InputAction useAction, placeAction;
    private Transform cam;
    private GameObject held;
    private Quaternion meshFix = Quaternion.identity;
    private DrinkGlass aimedGlass;
    private bool busy;
    private int pickupFrame;
    private float k = 10f;

    private bool IsHeld => Holding == this;
    public override bool CanInteract => !busy && Holding == null;
    public override string Prompt => "Take a lime wedge";

    protected override void Awake()
    {
        base.Awake();
        k = Mathf.Max(1f, sceneScale);
        useAction = new InputAction("PutLime", InputActionType.Button);
        useAction.AddBinding("<Mouse>/rightButton");
        useAction.AddBinding("<Keyboard>/q");
        useAction.AddBinding("<Gamepad>/buttonNorth");
        placeAction = new InputAction("PutLimeBack", InputActionType.Button);
        placeAction.AddBinding("<Mouse>/leftButton");
        placeAction.AddBinding("<Keyboard>/e");
        placeAction.AddBinding("<Gamepad>/buttonWest");
    }

    public override void Interact()
    {
        if (!CanInteract) return;
        cam = Camera.main != null ? Camera.main.transform : null;
        if (cam == null) return;

        held = MakeWedge();
        if (held == null) return;
        Holding = this;
        pickupFrame = Time.frameCount;
        useAction.Enable();
        placeAction.Enable();
    }

    /// <summary>Copia di uno spicchio, senza collider, con la stessa dimensione nel mondo.</summary>
    private GameObject MakeWedge()
    {
        Transform src = null;
        if (wedgeModel != null) src = wedgeModel.transform;
        else
        {
            var mf = GetComponentInChildren<MeshFilter>();
            if (mf != null) src = mf.transform;
        }
        if (src == null) return null;

        var go = Instantiate(src.gameObject, src.position, src.rotation);
        go.name = "Lime Wedge";
        foreach (var c in go.GetComponentsInChildren<Collider>()) Destroy(c);
        Vector3 ls = src.lossyScale * wedgeScale;
        go.transform.localScale = ls;
        int ignore = LayerMask.NameToLayer("Ignore Raycast");
        foreach (var t in go.GetComponentsInChildren<Transform>()) t.gameObject.layer = ignore;
        // Rotazione di partenza dello spicchio nella vaschetta, rispetto a questo oggetto:
        // in mano lo teniamo con lo stesso orientamento rispetto alla camera.
        meshFix = Quaternion.Inverse(transform.rotation) * src.rotation;
        return go;
    }

    private void Update()
    {
        if (!IsHeld || held == null || busy) return;

        Vector3 target = cam.position + cam.rotation * (holdOffset * k);
        Quaternion rot = cam.rotation * Quaternion.Euler(-20f, 30f, 0f) * meshFix;
        float t = 1f - Mathf.Exp(-14f * Time.deltaTime);
        held.transform.SetPositionAndRotation(Vector3.Lerp(held.transform.position, target, t), Quaternion.Slerp(held.transform.rotation, rot, t));

        aimedGlass = null;
        if (Physics.Raycast(cam.position, cam.forward, out RaycastHit hit, reach * k * 1.5f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
        {
            aimedGlass = hit.collider.GetComponentInParent<DrinkGlass>();
            if (aimedGlass == null) aimedGlass = DrinkGlass.FindNear(hit.point, 0.15f * k);
        }

        if (useAction.WasPressedThisFrame() && aimedGlass != null && !aimedGlass.HasLime)
            StartCoroutine(PutOnRim(aimedGlass));
        else if (Time.frameCount != pickupFrame && placeAction.WasPressedThisFrame())
            StartCoroutine(PutBack());
    }

    private IEnumerator PutOnRim(DrinkGlass glass)
    {
        busy = true;
        // Punto del bordo verso il giocatore, spicchio "a cavallo" del vetro, buccia verso l'esterno.
        Vector3 rim = glass.RimPoint;
        Vector3 toPlayer = cam.position - rim; toPlayer.y = 0f;
        toPlayer = toPlayer.sqrMagnitude < 1e-6f ? Vector3.back : toPlayer.normalized;
        Vector3 tangent = Vector3.Cross(Vector3.up, toPlayer);

        var mf = held.GetComponentInChildren<MeshFilter>();
        float h = mf != null && mf.sharedMesh != null ? mf.sharedMesh.bounds.size.y * Mathf.Abs(held.transform.lossyScale.y) : 0.02f * k;
        Vector3 endPos = rim + toPlayer * glass.InnerDiameter * 0.5f - Vector3.up * h * rimSink;
        // asse X del modello lungo il bordo, Y verso l'alto, Z verso l'esterno
        Quaternion endRot = Quaternion.LookRotation(toPlayer, Vector3.up) * Quaternion.Euler(rimRotation);

        Vector3 p0 = held.transform.position; Quaternion r0 = held.transform.rotation;
        Vector3 above = endPos + Vector3.up * 0.05f * k;
        for (float t = 0f; t < 1f; t += Time.deltaTime / 0.3f)
        {
            float e = Mathf.SmoothStep(0f, 1f, t);
            held.transform.SetPositionAndRotation(Vector3.Lerp(p0, above, e), Quaternion.Slerp(r0, endRot, e));
            yield return null;
        }
        for (float t = 0f; t < 1f; t += Time.deltaTime / 0.15f)
        {
            held.transform.position = Vector3.Lerp(above, endPos, Mathf.SmoothStep(0f, 1f, t));
            yield return null;
        }
        held.transform.SetPositionAndRotation(endPos, endRot);
        glass.AddLime(held.transform);
        held = null;
        Release();
        busy = false;
    }

    private IEnumerator PutBack()
    {
        busy = true;
        Vector3 p0 = held.transform.position;
        Vector3 home = GetWorldBounds().center;
        for (float t = 0f; t < 1f; t += Time.deltaTime / 0.3f)
        {
            held.transform.position = Vector3.Lerp(p0, home, Mathf.SmoothStep(0f, 1f, t));
            yield return null;
        }
        Destroy(held);
        held = null;
        Release();
        busy = false;
    }

    private void Release()
    {
        useAction.Disable();
        placeAction.Disable();
        if (Holding == this) Holding = null;
    }

    private void OnGUI()
    {
        if (!IsHeld || busy) return;
        string text = aimedGlass == null ? "Aim at a glass"
                    : aimedGlass.HasLime ? "This glass already has a lime"
                    : "[Right click / Q] Put the lime on the rim";
        var style = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.LowerCenter, fontSize = 16, fontStyle = FontStyle.Bold };
        style.normal.textColor = Color.white;
        GUI.Label(new Rect(0, Screen.height - 60, Screen.width, 30), text + "     [Left click / E] Put back", style);
    }

    private void OnDisable()
    {
        if (Holding == this) Holding = null;
        useAction?.Disable();
        placeAction?.Disable();
    }

    private void OnDestroy()
    {
        useAction?.Dispose();
        placeAction?.Dispose();
    }
}
