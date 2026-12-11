using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// REACT: bottiglia che si prende in mano e versa.
/// - Clic sinistro (tramite InteractionSensor): la prendi, resta davanti alla camera.
/// - Tasto destro premuto: la inclini; tenendolo premuto, una volta inclinata, versa.
///   Se stai guardando un DrinkGlass la bottiglia si porta sopra il bicchiere e lo
///   riempie del colore del suo liquido.
/// - Clic sinistro di nuovo: la lasci andare (cade con la fisica).
/// Il liquido dentro la bottiglia viene creato da questo script e cala mentre versi.
/// </summary>
public class BottlePour : Interactable
{
    [Header("Liquido")]
    [SerializeField] private Color liquidColor = new Color(0.85f, 0.45f, 0.1f, 0.85f);
    [Tooltip("Quanti bicchieri pieni contiene la bottiglia.")]
    [SerializeField] private float capacityInGlasses = 3f;
    [Tooltip("Frazione di bicchiere versata al secondo.")]
    [SerializeField] private float pourRate = 0.3f;
    [Tooltip("Spessore del filo di liquido che esce dal collo (metri).")]
    [SerializeField] private float streamThickness = 0.022f;
    [Tooltip("Opzionale: materiale del liquido. Se vuoto viene creato un URP Lit.")]
    [SerializeField] private Material liquidMaterial;
    [SerializeField, Range(0.2f, 0.9f)] private float liquidBodyHeight = 0.6f;  // fino a dove arriva il liquido (frazione altezza)
    [SerializeField, Range(0.2f, 0.95f)] private float liquidWidth = 0.75f;     // frazione della larghezza della bottiglia
    [Tooltip("Quanto il liquido \"brilla\" del suo colore (per vederlo anche al buio).")]
    [SerializeField, Range(0f, 1f)] private float liquidGlow = 0.35f;
    [Tooltip("Rende trasparente il vetro della bottiglia, così si vede il liquido dentro che cala.")]
    [SerializeField] private bool seeThroughBottle = true;
    [SerializeField, Range(0.1f, 0.9f)] private float bottleAlpha = 0.45f;

    [Header("In mano")]
    [Tooltip("Posizione rispetto alla camera (destra, su, avanti).")]
    [SerializeField] private Vector3 holdOffset = new Vector3(0.22f, -0.22f, 0.55f);
    [SerializeField] private float pourTilt = 115f;
    [SerializeField] private float tiltSpeed = 250f;     // gradi al secondo
    [SerializeField] private float glassRange = 2f;      // distanza max per versare in un bicchiere
    [SerializeField] private float sideOffset = 0.06f;   // collo rispetto al centro del bicchiere
    [SerializeField] private AudioSource pourSound;
    [Tooltip("Lasciandola, la bottiglia torna da sola al suo posto sullo scaffale. " +
             "Se disattivo cade con la fisica (serve un collider sul bancone).")]
    [SerializeField] private bool returnToShelf = true;
    [SerializeField] private float returnTime = 0.5f;
    [Tooltip("Altezza di una bottiglia vera (m). Se in scena la bottiglia è più grande (scena in scala), " +
             "distanze e spessori in mano vengono moltiplicati in proporzione.")]
    [SerializeField] private float referenceBottleHeight = 0.3f;

    private InputAction tiltAction, releaseAction;
    private Transform cam;
    private LineRenderer stream;
    private Collider[] colliders;
    private int[] layers;
    private Transform[] parts;
    private Rigidbody body;

    private Quaternion uprightRot; // rotazione al momento della presa (dritta)
    private Vector3 offset0;       // dal centro dei bounds al pivot, bottiglia dritta
    private float halfH;
    private Vector3 center;        // centro attuale della bottiglia
    private float tilt;
    private int pickupFrame;

    private float remaining;       // in bicchieri
    private Transform liquidPivot; // pivot sul fondo: scalando la sua Y il livello cala
    private Vector3 liquidFullScale;
    private Material liquidMat;

    private const int StreamPoints = 12;
    private Vector3 homePos;       // posa iniziale sullo scaffale (mondo)
    private Quaternion homeRot;
    private bool returning;
    private float k = 1f;          // fattore di scala della scena (1 = bottiglia di dimensioni reali)
    private float streamGrow;      // 0..1: il getto "cade" dal collo fino al bersaglio quando inizia

    private bool IsHeld => Holding == this;
    public bool IsEmpty => remaining <= 0.001f;

    public override bool CanInteract => Holding == null && !returning;
    public override string Prompt => IsEmpty ? "Prendi (vuota)" : "Prendi";

    protected override void Awake()
    {
        base.Awake();   // renderer e collider vengono letti PRIMA di creare liquido e getto

        tiltAction = new InputAction("TiltPour", InputActionType.Button);
        tiltAction.AddBinding("<Mouse>/rightButton");
        tiltAction.AddBinding("<Keyboard>/q");          // alternativa da tastiera (es. touchpad)
        tiltAction.AddBinding("<Gamepad>/rightTrigger");
        releaseAction = new InputAction("Release", InputActionType.Button);
        releaseAction.AddBinding("<Mouse>/leftButton");
        releaseAction.AddBinding("<Keyboard>/e");
        releaseAction.AddBinding("<Gamepad>/buttonWest");

        homePos = transform.position;
        homeRot = transform.rotation;
        k = Mathf.Max(1f, GetWorldBounds().size.y / Mathf.Max(0.01f, referenceBottleHeight));
        CreateStream();
        CreateLiquid();
        if (seeThroughBottle)
        {
            var glassRenderers = new System.Collections.Generic.List<Renderer>(GetComponentsInChildren<Renderer>());
            glassRenderers.RemoveAll(x => x.transform.IsChildOf(liquidPivot));
            LiquidVisuals.MakeSeeThrough(glassRenderers.ToArray(), bottleAlpha);
        }
        remaining = capacityInGlasses;
        UpdateLiquidLevel();
    }

    // ---------- Presa (chiamato dal sensore) ----------

    public override void Interact()
    {
        if (!CanInteract) return;
        cam = Camera.main != null ? Camera.main.transform : null;
        if (cam == null) return;

        Holding = this;
        pickupFrame = Time.frameCount;

        if (body != null && !body.isKinematic) { body.linearVelocity = Vector3.zero; body.angularVelocity = Vector3.zero; body.isKinematic = true; }

        // La prendiamo "raddrizzata": mantiene solo la rotazione attorno all'asse verticale.
        uprightRot = UprightRotation();
        transform.rotation = uprightRot;
        Bounds b = GetWorldBounds();
        offset0 = transform.position - b.center;
        halfH = b.extents.y;
        center = b.center;
        tilt = 0f;

        // In mano: niente collisioni col player e invisibile al raggio del sensore.
        colliders = GetComponentsInChildren<Collider>();
        foreach (var c in colliders) c.enabled = false;
        parts = GetComponentsInChildren<Transform>();
        layers = new int[parts.Length];
        int ignore = LayerMask.NameToLayer("Ignore Raycast");
        for (int i = 0; i < parts.Length; i++) { layers[i] = parts[i].gameObject.layer; parts[i].gameObject.layer = ignore; }

        tiltAction.Enable();
        releaseAction.Enable();
    }

    private void Update()
    {
        if (!IsHeld) return;

        // Clic sinistro di nuovo: la lasci andare (non nello stesso frame della presa).
        if (Time.frameCount != pickupFrame && releaseAction.WasPressedThisFrame()) { Release(); return; }

        bool tilting = tiltAction.IsPressed();
        tilt = Mathf.MoveTowards(tilt, tilting ? pourTilt : 0f, tiltSpeed * Time.deltaTime);

        // Direzione "avanti" orizzontale della camera: il collo si inclina da quella parte.
        Vector3 fwd = cam.forward; fwd.y = 0f;
        if (fwd.sqrMagnitude < 1e-4f) fwd = cam.up;
        fwd.Normalize();
        Quaternion tiltQ = Quaternion.AngleAxis(tilt, Vector3.Cross(Vector3.up, fwd));

        // Stai guardando un bicchiere vicino?
        // Bicchiere bersaglio: quello puntato, oppure il più vicino al punto puntato
        // (così non serve centrare esattamente un bicchiere piccolo e trasparente).
        DrinkGlass aimed = null;
        if (Physics.Raycast(cam.position, cam.forward, out RaycastHit hit, glassRange * k * 1.5f))
        {
            aimed = hit.collider.GetComponentInParent<DrinkGlass>();
            if (aimed == null) aimed = DrinkGlass.FindNear(hit.point, 0.15f * k);
        }
        SetTargetGlass(aimed);   // il bicchiere bersaglio si illumina già prima di versare
        DrinkGlass glass = tilting ? aimed : null;
        noGlassHint = tilting && aimed == null;

        Vector3 target;
        if (glass != null)
        {
            Vector3 neckTarget = glass.RimPoint - fwd * sideOffset * k + Vector3.up * 0.04f * k;
            target = neckTarget - tiltQ * (Vector3.up * halfH);
        }
        else
        {
            target = cam.position + cam.rotation * (holdOffset * k);
        }
        center = Vector3.Lerp(center, target, 1f - Mathf.Exp(-12f * Time.deltaTime));
        transform.SetPositionAndRotation(center + tiltQ * offset0, tiltQ * uprightRot);

        // Versa solo se è quasi del tutto inclinata e c'è ancora liquido.
        bool flowing = tilting && tilt > pourTilt * 0.7f && !IsEmpty;
        stream.enabled = flowing;
        if (!flowing) streamGrow = 0f;
        if (flowing)
        {
            float amount = pourRate * Time.deltaTime;
            Vector3 neck = center + tiltQ * (Vector3.up * halfH);
            Vector3 end;
            if (glass != null && !glass.IsFull)
            {
                glass.AddLiquid(amount, liquidColor);
                end = glass.SurfacePoint;
            }
            else
            {
                end = Physics.Raycast(neck, Vector3.down, out RaycastHit floor, 3f * k) ? floor.point : neck + Vector3.down * 1.5f * k;
            }
            remaining = Mathf.Max(0f, remaining - amount);
            UpdateLiquidLevel();
            UpdateStream(neck, end, fwd);
            if (pourSound && !pourSound.isPlaying) pourSound.Play();
        }
        else if (pourSound && pourSound.isPlaying) pourSound.Stop();
    }

    private void Release()
    {
        stream.enabled = false;
        if (pourSound) pourSound.Stop();
        tiltAction.Disable();
        releaseAction.Disable();
        SetTargetGlass(null);
        noGlassHint = false;
        Holding = null;

        if (returnToShelf) StartCoroutine(ReturnToShelf());
        else DropWithPhysics();
    }

    /// <summary>La bottiglia vola dolcemente al suo posto sullo scaffale, dritta.</summary>
    private IEnumerator ReturnToShelf()
    {
        returning = true;
        Vector3 fromPos = transform.position;
        Quaternion fromRot = transform.rotation;
        for (float t = 0f; t < returnTime; t += Time.deltaTime)
        {
            float u = Mathf.SmoothStep(0f, 1f, t / returnTime);
            transform.SetPositionAndRotation(Vector3.Lerp(fromPos, homePos, u), Quaternion.Slerp(fromRot, homeRot, u));
            yield return null;
        }
        transform.SetPositionAndRotation(homePos, homeRot);
        RestoreCollidersAndLayers(false);
        returning = false;
    }

    private void RestoreCollidersAndLayers(bool forPhysics)
    {
        foreach (var c in colliders)
        {
            if (!c) continue;
            if (forPhysics && c is MeshCollider mc) mc.convex = true;   // necessario per un Rigidbody
            c.enabled = true;
        }
        for (int i = 0; i < parts.Length; i++) if (parts[i]) parts[i].gameObject.layer = layers[i];
    }

    private void DropWithPhysics()
    {
        RestoreCollidersAndLayers(true);
        if (body == null)
        {
            body = gameObject.AddComponent<Rigidbody>();
            body.mass = 0.8f;
            body.interpolation = RigidbodyInterpolation.Interpolate;
            body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
        }
        body.isKinematic = false;
        body.linearVelocity = Vector3.zero;
        body.angularVelocity = Vector3.zero;
    }

    private Quaternion UprightRotation()
    {
        // liquidPivot.up è l'asse che all'avvio puntava in alto (bottiglia dritta):
        // ruotiamo la bottiglia in modo che torni verticale, anche se era caduta di lato.
        return Quaternion.FromToRotation(liquidPivot.up, Vector3.up) * transform.rotation;
    }

    // ---------- Liquido dentro la bottiglia ----------

    private void CreateLiquid()
    {
        // Bounds della bottiglia dritta (com'è in scena all'avvio).
        Bounds b = GetWorldBounds();
        float bottom = b.min.y + b.size.y * 0.04f;
        float height = b.size.y * liquidBodyHeight;
        float diameter = Mathf.Min(b.size.x, b.size.z) * liquidWidth;

        // Pivot sul fondo, dritto nel mondo; poi lo agganciamo alla bottiglia mantenendo la posa.
        liquidPivot = new GameObject("Liquid").transform;
        liquidPivot.SetPositionAndRotation(new Vector3(b.center.x, bottom, b.center.z), Quaternion.identity);
        liquidPivot.localScale = new Vector3(diameter, height, diameter);

        var cyl = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        Destroy(cyl.GetComponent<Collider>());
        cyl.name = "LiquidMesh";
        cyl.transform.SetParent(liquidPivot, false);
        cyl.transform.localPosition = new Vector3(0f, 0.5f, 0f);   // il cilindro di Unity è alto 2: così va da 0 a 1
        cyl.transform.localScale = new Vector3(1f, 0.5f, 1f);

        liquidPivot.SetParent(transform, true);
        liquidFullScale = liquidPivot.localScale;

        liquidMat = LiquidVisuals.CreateLiquidMaterial(liquidMaterial, liquidColor, liquidGlow);
        var cr = cyl.GetComponent<Renderer>();
        cr.sharedMaterial = liquidMat;
        cr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
    }

    private void UpdateLiquidLevel()
    {
        float level = capacityInGlasses > 0f ? remaining / capacityInGlasses : 0f;
        liquidPivot.gameObject.SetActive(level > 0.001f);
        liquidPivot.localScale = new Vector3(liquidFullScale.x, liquidFullScale.y * level, liquidFullScale.z);
    }

    // ---------- Getto ----------

    private void CreateStream()
    {
        var go = new GameObject(name + " Stream");
        stream = go.AddComponent<LineRenderer>();
        stream.positionCount = StreamPoints;
        stream.numCapVertices = 4;     // estremi arrotondati
        stream.numCornerVertices = 2;
        stream.widthCurve = new AnimationCurve(
            new Keyframe(0f, 1f), new Keyframe(0.5f, 0.75f), new Keyframe(1f, 0.6f));   // si assottiglia cadendo
        stream.widthMultiplier = streamThickness * k;
        stream.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        stream.receiveShadows = false;
        stream.sharedMaterial = LiquidVisuals.CreateUnlitMaterial(liquidColor);
        stream.enabled = false;
    }

    /// <summary>
    /// Filo di liquido: una curva che esce in avanti dal collo e scende verso il bersaglio.
    /// All'inizio "cade" progressivamente; lo spessore pulsa un po' per sembrare vivo.
    /// </summary>
    private void UpdateStream(Vector3 neck, Vector3 end, Vector3 fwd)
    {
        streamGrow = Mathf.MoveTowards(streamGrow, 1f, Time.deltaTime / 0.15f);
        // Punto di controllo: un po' avanti rispetto al collo, così il getto fa un piccolo arco.
        Vector3 control = neck + fwd * 0.05f * k;
        control.y = Mathf.Max(neck.y, end.y);
        for (int i = 0; i < StreamPoints; i++)
        {
            float t = i / (float)(StreamPoints - 1) * streamGrow;
            Vector3 a = Vector3.Lerp(neck, control, t);
            Vector3 b = Vector3.Lerp(control, end, t);
            stream.SetPosition(i, Vector3.Lerp(a, b, t));
        }
        stream.widthMultiplier = streamThickness * k * (1f + 0.15f * Mathf.Sin(Time.time * 35f));
    }

    // ---------- HUD ----------

    private DrinkGlass targetGlass;
    private bool noGlassHint;

    private void SetTargetGlass(DrinkGlass g)
    {
        if (g == targetGlass) return;
        if (targetGlass != null) targetGlass.SetHighlighted(false);
        targetGlass = g;
        if (targetGlass != null) targetGlass.SetHighlighted(true);
    }

    private void OnGUI()
    {
        if (!IsHeld) return;
        var style = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.LowerCenter, fontSize = 16, fontStyle = FontStyle.Bold };
        style.normal.textColor = Color.white;
        string state = IsEmpty ? "  (vuota)" : $"  ({remaining / capacityInGlasses:P0})";
        if (noGlassHint)
            GUI.Label(new Rect(0, Screen.height - 90, Screen.width, 30), "Punta un bicchiere per versarci dentro", style);
        GUI.Label(new Rect(0, Screen.height - 60, Screen.width, 30),
                  "[Tasto destro / Q] Inclina / tieni premuto per versare     [Clic sinistro] " + (returnToShelf ? "Rimetti a posto" : "Lascia") + state, style);
    }

    private void OnDisable()
    {
        if (Holding == this) Holding = null;
        tiltAction?.Disable();
        releaseAction?.Disable();
    }

    private void OnDestroy()
    {
        if (stream) Destroy(stream.gameObject);
        tiltAction?.Dispose();
        releaseAction?.Dispose();
    }
}
