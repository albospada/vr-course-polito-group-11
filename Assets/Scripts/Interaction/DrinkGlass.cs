using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Bicchiere che contiene liquido. Le bottiglie ci versano dentro (AddLiquid).
/// - Clic sinistro / E per prenderlo (vuoto o pieno).
/// - In mano: clic sinistro / E su una superficie (bancone, lavandino...) per appoggiarlo lì;
///   se contiene un drink, tasto destro / Q per berlo (lo porta alla bocca e si svuota).
/// Se non assegni una mesh di liquido, ne crea una (cilindro) dentro il bicchiere.
/// </summary>
public class DrinkGlass : Interactable
{
    [Header("Liquido")]
    [Tooltip("Opzionale: mesh del liquido già pronta. Se vuoto viene creato un cilindro.")]
    [SerializeField] private Transform liquid;
    [Tooltip("Opzionale: materiale del liquido. Se vuoto viene creato un materiale URP Lit.")]
    [SerializeField] private Material liquidMaterial;
    [SerializeField, Range(0.2f, 1f)] private float maxFillHeight = 0.8f;   // frazione dell'altezza del bicchiere
    [SerializeField, Range(0.1f, 0.5f)] private float liquidRadius = 0.38f; // frazione della larghezza
    [SerializeField, Range(0f, 0.3f)] private float bottomThickness = 0.08f;
    [SerializeField] private float drinkTime = 1.2f;
    [Tooltip("Mentre si beve il bicchiere si avvicina alla bocca: posizione rispetto alla camera.")]
    [SerializeField] private Vector3 drinkOffset = new Vector3(0f, -0.12f, 0.28f);

    [Header("Ghiaccio")]
    [SerializeField] private int maxIce = 4;
    [Tooltip("Di quanto sale il livello per ogni cubetto (frazione del bicchiere).")]
    [SerializeField, Range(0f, 0.1f)] private float iceDisplacement = 0.04f;

    [Header("Resa visiva")]
    [Tooltip("Rende trasparente il vetro del bicchiere, altrimenti il liquido dentro non si vede.")]
    [SerializeField] private bool seeThroughGlass = true;
    [SerializeField, Range(0.05f, 0.8f)] private float glassAlpha = 0.25f;
    [Tooltip("Quanto il liquido \"brilla\" del suo colore (per vederlo anche al buio).")]
    [SerializeField, Range(0f, 1f)] private float liquidGlow = 0.35f;

    [Header("In mano")]
    [Tooltip("Posizione rispetto alla camera (destra, su, avanti), per un bicchiere di dimensioni reali.")]
    [SerializeField] private Vector3 holdOffset = new Vector3(-0.18f, -0.2f, 0.5f);
    [Tooltip("Distanza massima (per un bicchiere di dimensioni reali) a cui lo si può appoggiare.")]
    [SerializeField] private float placeRange = 2.5f;
    [Tooltip("Altezza di un bicchiere vero (m): se in scena è più grande, distanze e offset vengono scalati.")]
    [SerializeField] private float referenceGlassHeight = 0.15f;

    private float fill;          // 0..1
    private Color liquidColor = Color.clear;
    private Material liquidMat, surfaceMat;
    private Transform surface;      // dischetto più chiaro sulla superficie: rende evidente il livello
    private bool createdLiquid;
    private float wobble;           // piccola oscillazione mentre viene riempito
    private float maxHeight, diameter;
    private Vector3 centerOffset;   // centro dei bounds rispetto al pivot (il bicchiere non ruota mai)
    private float bottomOffset;     // fondo esterno rispetto al pivot
    private float innerBottom;      // spessore del fondo
    private bool busy;

    private float k = 1f;
    private Transform cam;
    private InputAction placeAction;
    private InputAction drinkAction;
    private Collider[] colliders;
    private Transform[] parts;
    private int[] layers;
    private int pickupFrame;
    private bool canPlace;
    private Vector3 placePoint;
    private Rigidbody placeBody;    // corpo rigido puntato (es. un tavolo): ci resta sopra se si sposta
    private Rigidbody restOn;
    private Vector3 restLocal;

    private readonly System.Collections.Generic.List<Transform> ice = new();
    private readonly System.Collections.Generic.List<float> iceYaw = new();

    private bool IsHeld => Holding == this;
    private bool HasDrink => fill > 0.01f;
    private Vector3 centerXZ => transform.position + centerOffset;
    private float bottomY => transform.position.y + bottomOffset + innerBottom;

    private static readonly System.Collections.Generic.List<DrinkGlass> all = new();

    /// <summary>Il bicchiere (appoggiato) più vicino a un punto, in orizzontale, entro un raggio.</summary>
    public static DrinkGlass FindNear(Vector3 point, float radius)
    {
        DrinkGlass best = null;
        float bestD = radius;
        foreach (var g in all)
        {
            if (g == null || g.IsHeld) continue;
            Vector3 d = g.centerXZ - point; d.y = 0f;
            float dist = d.magnitude;
            if (dist < bestD) { bestD = dist; best = g; }
        }
        return best;
    }

    private void OnEnable() => all.Add(this);

    public bool IsFull => fill >= 0.99f;
    public bool CanTakeIce => ice.Count < maxIce;
    public int IceCount => ice.Count;
    /// <summary>Diametro interno (mondo): serve alla paletta per dimensionare i cubetti.</summary>
    public float InnerDiameter => diameter;

    /// <summary>True se il punto è dentro il bicchiere (sotto il bordo, entro il diametro interno).</summary>
    public bool ContainsPoint(Vector3 p)
    {
        Vector3 d = p - centerXZ; d.y = 0f;
        return d.magnitude < diameter * 0.6f && p.y < RimPoint.y && p.y > bottomY - diameter * 0.2f;
    }

    /// <summary>Un cubetto è caduto dentro: da qui in poi lo muove il bicchiere.</summary>
    public void AddIce(Transform cube)
    {
        if (!CanTakeIce) { Destroy(cube.gameObject); return; }
        ice.Add(cube);
        iceYaw.Add(Random.Range(0f, 90f));
        wobble = 1f;
        UpdateLiquid();
    }
    private Transform lime;
    /// <summary>True se sul bordo c'è già uno spicchio di lime.</summary>
    public bool HasLime => lime != null;

    /// <summary>Uno spicchio di lime messo sul bordo: da qui in poi segue il bicchiere.</summary>
    public void AddLime(Transform wedge)
    {
        if (HasLime) { Destroy(wedge.gameObject); return; }
        lime = wedge;
        wedge.SetParent(transform, true);
    }

    public override bool CanInteract => !busy && Holding == null;
    public override string Prompt => HasDrink ? "Pick up the drink" : "Pick up";

    /// <summary>Punto (mondo) della superficie del liquido: dove arriva il getto.</summary>
    public Vector3 SurfacePoint => new Vector3(centerXZ.x, bottomY + maxHeight * fill, centerXZ.z);

    /// <summary>Bordo superiore del bicchiere (mondo).</summary>
    public Vector3 RimPoint => new Vector3(centerXZ.x, bottomY + maxHeight / maxFillHeight * (1f - bottomThickness), centerXZ.z);

    protected override void Awake()
    {
        base.Awake();
        Bounds b = GetWorldBounds();
        centerOffset = b.center - transform.position;
        bottomOffset = b.min.y - transform.position.y;
        innerBottom = b.size.y * bottomThickness;
        maxHeight = b.size.y * maxFillHeight;
        k = Mathf.Max(1f, b.size.y / Mathf.Max(0.01f, referenceGlassHeight));

        placeAction = new InputAction("PlaceGlass", InputActionType.Button);
        placeAction.AddBinding("<Mouse>/leftButton");
        placeAction.AddBinding("<Keyboard>/e");
        placeAction.AddBinding("<Gamepad>/buttonWest");
        drinkAction = new InputAction("DrinkGlass", InputActionType.Button);
        drinkAction.AddBinding("<Mouse>/rightButton");
        drinkAction.AddBinding("<Keyboard>/q");
        drinkAction.AddBinding("<Gamepad>/buttonNorth");
        diameter = Mathf.Min(b.size.x, b.size.z) * liquidRadius * 2f;

        if (liquid == null)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            go.name = name + " Liquid";
            Destroy(go.GetComponent<Collider>());
            createdLiquid = true;
            liquid = go.transform; // non è figlio del bicchiere: così non si illumina col glow e non eredita scale strane
        }

        var r = liquid.GetComponent<Renderer>();
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        liquidMat = LiquidVisuals.CreateLiquidMaterial(liquidMaterial, Color.white, liquidGlow);
        r.sharedMaterial = liquidMat;

        var top = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        top.name = name + " Liquid Surface";
        Destroy(top.GetComponent<Collider>());
        surface = top.transform;
        var tr = top.GetComponent<Renderer>();
        tr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        surfaceMat = LiquidVisuals.CreateLiquidMaterial(null, Color.white, liquidGlow);
        tr.sharedMaterial = surfaceMat;

        if (seeThroughGlass)
        {
            // Solo il vetro: se la mesh del liquido assegnata è figlia del bicchiere, la saltiamo.
            var glassRenderers = new System.Collections.Generic.List<Renderer>(GetComponentsInChildren<Renderer>());
            glassRenderers.RemoveAll(x => x.transform.IsChildOf(liquid));
            LiquidVisuals.MakeSeeThrough(glassRenderers.ToArray(), glassAlpha);
        }
        UpdateLiquid();
    }

    /// <summary>Aggiunge liquido (amount in frazione del bicchiere) mescolando il colore.</summary>
    public void AddLiquid(float amount, Color color)
    {
        if (amount <= 0f || IsFull) return;
        float added = Mathf.Min(amount, 1f - fill);
        liquidColor = fill <= 0.001f ? color : Color.Lerp(liquidColor, color, added / (fill + added));
        fill += added;
        wobble = 1f;
        UpdateLiquid();
    }

    public override void Interact()
    {
        if (!CanInteract) return;
        PickUp();
    }

    // ---------- Prendi / appoggia ----------

    private void PickUp()
    {
        cam = Camera.main != null ? Camera.main.transform : null;
        if (cam == null) return;
        Holding = this;
        pickupFrame = Time.frameCount;
        SetRestingOn(null);

        // In mano: niente collisioni e invisibile ai raggi (sensore, bottiglia, appoggio).
        colliders = GetComponentsInChildren<Collider>();
        foreach (var c in colliders) c.enabled = false;
        parts = GetComponentsInChildren<Transform>();
        layers = new int[parts.Length];
        int ignore = LayerMask.NameToLayer("Ignore Raycast");
        for (int i = 0; i < parts.Length; i++) { layers[i] = parts[i].gameObject.layer; parts[i].gameObject.layer = ignore; }
        placeAction.Enable();
        drinkAction.Enable();
    }

    private void UpdateHeld()
    {
        // Segue la camera, in basso a sinistra (la mano destra resta libera per la bottiglia).
        // Mentre beve, il bicchiere sale verso la bocca.
        Vector3 offset = busy ? drinkOffset : holdOffset;
        Vector3 target = cam.position + cam.rotation * (offset * k) - centerOffset;
        transform.position = Vector3.Lerp(transform.position, target, 1f - Mathf.Exp(-14f * Time.deltaTime));
        UpdateLiquid();

        // Dove lo appoggerei? Serve una superficie orizzontale con un collider.
        canPlace = Physics.Raycast(cam.position, cam.forward, out RaycastHit hit, placeRange * k,
                                   Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
                   && hit.normal.y > 0.6f;
        placePoint = canPlace ? hit.point : Vector3.zero;
        placeBody = canPlace ? hit.rigidbody : null;

        if (busy) return;
        if (HasDrink && drinkAction.WasPressedThisFrame()) { StartCoroutine(DrinkRoutine()); return; }
        if (canPlace && Time.frameCount != pickupFrame && placeAction.WasPressedThisFrame()) Place();
    }

    private void Place()
    {
        placeAction.Disable();
        drinkAction.Disable();
        // Il fondo del bicchiere va esattamente sul punto puntato.
        transform.position = placePoint - new Vector3(centerOffset.x, bottomOffset, centerOffset.z) + Vector3.up * 0.002f * k;
        foreach (var c in colliders) if (c) c.enabled = true;
        for (int i = 0; i < parts.Length; i++) if (parts[i]) parts[i].gameObject.layer = layers[i];
        Holding = null;
        SetRestingOn(placeBody);
        UpdateLiquid();
    }

    /// <summary>
    /// Appoggiato su un corpo rigido (tavolo, sedia): lo segue quando viene spinto.
    /// Il bicchiere non ha un Rigidbody suo, quindi ignoriamo le collisioni con il mobile
    /// (altrimenti il suo collider fermo bloccherebbe il tavolo).
    /// </summary>
    private void SetRestingOn(Rigidbody body)
    {
        if (restOn != null && colliders != null)
            foreach (var mine in colliders)
                foreach (var other in restOn.GetComponentsInChildren<Collider>())
                    if (mine && other) Physics.IgnoreCollision(mine, other, false);

        restOn = body;
        if (restOn == null) return;
        restLocal = restOn.transform.InverseTransformPoint(transform.position);
        if (colliders == null) colliders = GetComponentsInChildren<Collider>();
        foreach (var mine in colliders)
            foreach (var other in restOn.GetComponentsInChildren<Collider>())
                if (mine && other) Physics.IgnoreCollision(mine, other, true);
    }

    private void FollowRestingBody()
    {
        if (restOn == null) return;
        Vector3 target = restOn.transform.TransformPoint(restLocal);
        if ((target - transform.position).sqrMagnitude < 1e-8f) return;
        transform.position = target; // resta sempre dritto: il liquido assume che non ruoti
        UpdateLiquid();
    }

    private void OnGUI()
    {
        if (!IsHeld) return;
        var style = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.LowerCenter, fontSize = 16, fontStyle = FontStyle.Bold };
        style.normal.textColor = Color.white;
        if (busy) return;
        string text = canPlace ? "[Left click / E] Put down here" : "Aim at the counter to put the glass down";
        if (HasDrink) text += "     [Right click / Q] Drink";
        GUI.Label(new Rect(0, Screen.height - 60, Screen.width, 30), text, style);
    }

    private IEnumerator DrinkRoutine()
    {
        busy = true;
        float start = fill;
        for (float t = 0f; t < drinkTime; t += Time.deltaTime)
        {
            fill = Mathf.Lerp(start, 0f, t / drinkTime);
            UpdateLiquid();
            yield return null;
        }
        fill = 0f;
        UpdateLiquid();
        busy = false;
    }

    private void UpdateLiquid()
    {
        UpdateIce();
        bool visible = fill > 0.001f;
        liquid.gameObject.SetActive(visible);
        surface.gameObject.SetActive(visible);
        if (!visible) return;

        float h = maxHeight * DisplayFill;
        // Il cilindro di Unity è alto 2 unità e largo 1.
        liquid.SetPositionAndRotation(new Vector3(centerXZ.x, bottomY + h * 0.5f, centerXZ.z), Quaternion.identity);
        liquid.localScale = new Vector3(diameter, h * 0.5f, diameter);

        // Superficie: un disco sottile e più chiaro, leggermente inclinato mentre si riempie.
        float tiltDeg = wobble * 6f * Mathf.Sin(Time.time * 18f);
        surface.SetPositionAndRotation(new Vector3(centerXZ.x, bottomY + h, centerXZ.z), Quaternion.Euler(tiltDeg, 0f, tiltDeg * 0.6f));
        surface.localScale = new Vector3(diameter * 1.01f, 0.002f, diameter * 1.01f);

        LiquidVisuals.SetLiquidColor(liquidMat, liquidColor, liquidGlow);
        LiquidVisuals.SetLiquidColor(surfaceMat, Color.Lerp(liquidColor, Color.white, 0.35f), liquidGlow);
    }

    // Il ghiaccio fa salire un po' il livello (solo se c'è del liquido).
    private float DisplayFill => fill > 0.001f ? Mathf.Min(1f, fill + ice.Count * iceDisplacement) : 0f;

    /// <summary>Cubetti: galleggiano sulla superficie del drink, oppure stanno sul fondo se è vuoto.</summary>
    private void UpdateIce()
    {
        float liquidTop = bottomY + maxHeight * DisplayFill;
        for (int i = 0; i < ice.Count; i++)
        {
            if (ice[i] == null) continue;
            float size = ice[i].localScale.x;
            float angle = (i * 90f + 45f) * Mathf.Deg2Rad;
            float ring = ice.Count == 1 ? 0f : diameter * 0.2f;
            float bob = wobble * size * 0.15f * Mathf.Sin(Time.time * 9f + i);
            float floatY = liquidTop - size * 0.25f + bob;               // un po' sommerso
            float restY = bottomY + size * 0.5f + (i >= 4 ? size : 0f);   // sul fondo
            float y = Mathf.Max(fill > 0.001f ? floatY : restY, restY);
            ice[i].SetPositionAndRotation(
                new Vector3(centerXZ.x + Mathf.Cos(angle) * ring, y, centerXZ.z + Mathf.Sin(angle) * ring),
                Quaternion.Euler(8f * Mathf.Sin(i * 1.7f), iceYaw[i], 8f * Mathf.Cos(i * 2.3f)));
        }
    }

    private void Update()
    {
        if (IsHeld) { UpdateHeld(); return; }
        FollowRestingBody();

        // L'oscillazione della superficie si smorza da sola dopo che si smette di versare.
        if (wobble <= 0f) return;
        wobble = Mathf.Max(0f, wobble - Time.deltaTime * 1.5f);
        UpdateLiquid();
    }

    private void OnDisable()
    {
        all.Remove(this);
        if (Holding == this) Holding = null;
        placeAction?.Disable();
        drinkAction?.Disable();
        busy = false;
    }

    private void OnDestroy()
    {
        placeAction?.Dispose();
        drinkAction?.Dispose();
        if (createdLiquid && liquid) Destroy(liquid.gameObject);
        if (surface) Destroy(surface.gameObject);
        foreach (var c in ice) if (c) Destroy(c.gameObject);
    }
}
