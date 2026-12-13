using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Paletta del ghiaccio.
/// - Clic sinistro / E (tramite InteractionSensor): la prendi dal secchiello.
/// - In mano, punta il secchiello (IceBucket) e premi tasto destro / Q: la riempi di cubetti.
/// - Punta un bicchiere e premi tasto destro / Q: la paletta va sopra il bicchiere, si inclina
///   e i cubetti cadono dentro come corpi rigidi.
/// - Clic sinistro / E: la rimetti nel secchiello.
/// Se l'oggetto non ha un modello ne crea uno semplice (manico + pala).
/// </summary>
[ExecuteAlways]   // il modello viene creato anche in Edit, così si vede e si salva nella scena
public class IceScoop : Interactable
{
    [Header("Ghiaccio")]
    [SerializeField] private int capacity = 3;
    [Tooltip("Lato di un cubetto vero (m).")]
    [SerializeField] private float cubeSize = 0.025f;

    [Header("In mano")]
    [SerializeField] private Vector3 holdOffset = new Vector3(0.2f, -0.2f, 0.5f);
    [Tooltip("Distanza massima (in metri veri) a cui raggiunge secchiello e bicchiere.")]
    [SerializeField] private float reach = 2.5f;
    [Tooltip("Scala della scena rispetto alla realtà (il bar è circa 10 volte più grande del vero).")]
    [SerializeField] private float sceneScale = 10f;
    [SerializeField] private bool buildDefaultModel = true;
    [Header("Modello importato")]
    [Tooltip("Rotazione da aggiungere perché la pala guardi in avanti (asse Z) con il manico verso di te.")]
    [SerializeField] private Vector3 modelRotation = Vector3.zero;
    [Tooltip("Dove stanno i cubetti sulla pala, in coordinate locali della paletta.")]
    [SerializeField] private Vector3 cubesOffset = new Vector3(0f, 0.04f, 0.4f);

    private float k;
    private Transform cam;
    private InputAction useAction, placeAction;
    private Collider[] colliders;
    private Transform[] parts;
    private int[] layers;
    private int pickupFrame;
    private Vector3 homePos;
    private Quaternion homeRot;
    private bool busy;              // animazione in corso (riempi / versa / torna al posto)
    private int cubes;
    private Transform[] cubeVisuals;
    private IceBucket aimedBucket;
    private DrinkGlass aimedGlass;
    private Vector3 animPos;        // posizione/rotazione imposte durante le animazioni
    private Quaternion animRot;
    private bool animating;

    private bool IsHeld => Holding == this;
    public override bool CanInteract => Holding == null && !busy;
    public override string Prompt => "Pick up the ice scoop";

    private void OnEnable()
    {
        if (Application.isPlaying || !buildDefaultModel || GetComponentInChildren<Renderer>() != null) return;
        BuildModel();
#if UNITY_EDITOR
        UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(gameObject.scene);
#endif
    }

    [ContextMenu("Ricostruisci modello")]
    private void Rebuild()
    {
        for (int i = transform.childCount - 1; i >= 0; i--) DestroyImmediate(transform.GetChild(i).gameObject);
        foreach (var c in GetComponents<Collider>()) DestroyImmediate(c);
        BuildModel();
#if UNITY_EDITOR
        if (!Application.isPlaying) UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(gameObject.scene);
#endif
    }

    protected override void Awake()
    {
        if (!Application.isPlaying) return;
        k = Mathf.Max(1f, sceneScale);
        if (buildDefaultModel && GetComponentInChildren<Renderer>() == null) BuildModel();
        base.Awake();   // dopo il modello: così il glow e il collider lo vedono

        homePos = transform.position;
        homeRot = transform.rotation;

        useAction = new InputAction("UseScoop", InputActionType.Button);
        useAction.AddBinding("<Mouse>/rightButton");
        useAction.AddBinding("<Keyboard>/q");
        useAction.AddBinding("<Gamepad>/buttonNorth");
        placeAction = new InputAction("PutScoopBack", InputActionType.Button);
        placeAction.AddBinding("<Mouse>/leftButton");
        placeAction.AddBinding("<Keyboard>/e");
        placeAction.AddBinding("<Gamepad>/buttonWest");
        SetCubes(0);
    }

    private void BuildModel()
    {
        float s = sceneScale;
        var metal = IceBucket.Metal();

        // Manico lungo l'asse Z locale, pala davanti.
        var handle = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        DestroyImmediate(handle.GetComponent<Collider>());   // subito: base.Awake deve poi crearne uno unico
        handle.name = "Handle";
        handle.transform.SetParent(transform, false);
        handle.transform.localPosition = new Vector3(0f, 0f, -0.06f * s);
        handle.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
        handle.transform.localScale = new Vector3(0.018f * s, 0.05f * s, 0.018f * s);
        handle.GetComponent<Renderer>().sharedMaterial = metal;

        // Pala: fondo + due sponde, aperta davanti e sopra.
        void Part(string n, Vector3 pos, Vector3 size)
        {
            var p = GameObject.CreatePrimitive(PrimitiveType.Cube);
            DestroyImmediate(p.GetComponent<Collider>());
            p.name = n;
            p.transform.SetParent(transform, false);
            p.transform.localPosition = pos * s;
            p.transform.localScale = size * s;
            p.GetComponent<Renderer>().sharedMaterial = metal;
        }
        Part("Scoop Bottom", new Vector3(0f, -0.012f, 0.05f), new Vector3(0.07f, 0.004f, 0.1f));
        Part("Scoop Side L", new Vector3(-0.035f, 0f, 0.05f), new Vector3(0.004f, 0.028f, 0.1f));
        Part("Scoop Side R", new Vector3(0.035f, 0f, 0.05f), new Vector3(0.004f, 0.028f, 0.1f));
        Part("Scoop Back", new Vector3(0f, 0f, 0f), new Vector3(0.07f, 0.028f, 0.004f));

        // Un collider unico (un po' abbondante, così è facile puntarla). Lo creiamo qui in
        // coordinate locali: i bounds dei renderer appena creati non sono ancora aggiornati.
        var box = gameObject.AddComponent<BoxCollider>();
        box.center = new Vector3(0f, 0f, -0.005f) * s;
        box.size = new Vector3(0.09f, 0.05f, 0.23f) * s;
    }

    private void SetCubes(int n)
    {
        cubes = n;
        if (cubeVisuals == null)
        {
            cubeVisuals = new Transform[capacity];
            for (int i = 0; i < capacity; i++)
            {
                float size = IceBucket.CubeWorldSize > 0f ? IceBucket.CubeWorldSize : cubeSize * sceneScale;
                var c = IceCube.CreateVisual(IceBucket.CubeModel, size);
                c.name = "Scoop Ice";
                c.transform.SetParent(transform, true);   // tiene la dimensione giusta anche se la paletta è scalata
                c.transform.localPosition = cubesOffset + new Vector3((i - (capacity - 1) * 0.5f) * size * 0.9f, 0f, (i % 2) * size * 0.8f) / Mathf.Max(1e-5f, Mathf.Abs(transform.lossyScale.x));
                c.transform.localRotation = Quaternion.Euler(0f, i * 25f, 0f);
                cubeVisuals[i] = c.transform;
            }
        }
        for (int i = 0; i < cubeVisuals.Length; i++) cubeVisuals[i].gameObject.SetActive(i < cubes);
    }

    public override void Interact()
    {
        if (!CanInteract) return;
        cam = Camera.main != null ? Camera.main.transform : null;
        if (cam == null) return;
        Holding = this;
        pickupFrame = Time.frameCount;

        colliders = GetComponentsInChildren<Collider>();
        foreach (var c in colliders) c.enabled = false;
        parts = GetComponentsInChildren<Transform>(true);
        layers = new int[parts.Length];
        int ignore = LayerMask.NameToLayer("Ignore Raycast");
        for (int i = 0; i < parts.Length; i++) { layers[i] = parts[i].gameObject.layer; parts[i].gameObject.layer = ignore; }
        useAction.Enable();
        placeAction.Enable();
    }

    private void Update()
    {
        if (!Application.isPlaying || !IsHeld) return;

        if (animating)
        {
            transform.SetPositionAndRotation(
                Vector3.Lerp(transform.position, animPos, 1f - Mathf.Exp(-16f * Time.deltaTime)),
                Quaternion.Slerp(transform.rotation, animRot, 1f - Mathf.Exp(-16f * Time.deltaTime)));
            return;
        }

        // In mano, in basso a destra, leggermente inclinata verso l'alto.
        Vector3 target = cam.position + cam.rotation * (holdOffset * k);
        Quaternion rot = cam.rotation * Quaternion.Euler(-15f, 0f, 0f) * Quaternion.Euler(modelRotation);
        float t = 1f - Mathf.Exp(-14f * Time.deltaTime);
        transform.SetPositionAndRotation(Vector3.Lerp(transform.position, target, t), Quaternion.Slerp(transform.rotation, rot, t));

        // Cosa sto puntando? Secchiello o bicchiere.
        aimedBucket = null; aimedGlass = null;
        if (Physics.Raycast(cam.position, cam.forward, out RaycastHit hit, reach * k * 1.5f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
        {
            aimedBucket = hit.collider.GetComponentInParent<IceBucket>();
            if (aimedBucket == null)
            {
                aimedGlass = hit.collider.GetComponentInParent<DrinkGlass>();
                if (aimedGlass == null) aimedGlass = DrinkGlass.FindNear(hit.point, 0.15f * k);
            }
        }

        if (busy) return;
        if (useAction.WasPressedThisFrame())
        {
            if (aimedBucket != null && cubes < capacity) StartCoroutine(FillRoutine(aimedBucket));
            else if (aimedGlass != null && cubes > 0 && aimedGlass.CanTakeIce) StartCoroutine(PourRoutine(aimedGlass));
        }
        else if (Time.frameCount != pickupFrame && placeAction.WasPressedThisFrame())
        {
            StartCoroutine(ReturnRoutine());
        }
    }

    private IEnumerator FillRoutine(IceBucket bucket)
    {
        busy = true; animating = true;
        // La paletta "affonda" nel secchiello e risale piena.
        Vector3 top = bucket.TopCenter;
        Quaternion flat = Quaternion.LookRotation(Flat(cam.forward), Vector3.up);
        animRot = flat * Quaternion.Euler(25f, 0f, 0f) * Quaternion.Euler(modelRotation);
        animPos = top + Vector3.up * 0.03f * k - Flat(cam.forward) * 0.04f * k;
        yield return new WaitForSeconds(0.25f);
        animPos = top - Vector3.up * 0.01f * k;
        yield return new WaitForSeconds(0.2f);
        SetCubes(capacity);
        animRot = flat * Quaternion.Euler(-10f, 0f, 0f) * Quaternion.Euler(modelRotation);
        animPos = top + Vector3.up * 0.08f * k;
        yield return new WaitForSeconds(0.2f);
        animating = false; busy = false;
    }

    private IEnumerator PourRoutine(DrinkGlass glass)
    {
        busy = true; animating = true;
        Vector3 dir = Flat(cam.forward);
        Quaternion flat = Quaternion.LookRotation(dir, Vector3.up);
        Vector3 rim = glass.RimPoint;
        // Sopra il bicchiere, con la punta della pala sul centro.
        animRot = flat * Quaternion.Euler(modelRotation);
        animPos = rim + Vector3.up * 0.06f * k - dir * 0.06f * k;
        yield return new WaitForSeconds(0.3f);
        animRot = flat * Quaternion.Euler(55f, 0f, 0f) * Quaternion.Euler(modelRotation);   // si inclina in avanti
        yield return new WaitForSeconds(0.2f);

        float size = Mathf.Min(IceBucket.CubeWorldSize > 0f ? IceBucket.CubeWorldSize : cubeSize * sceneScale, glass.InnerDiameter * 0.42f);
        while (cubes > 0 && glass.CanTakeIce)
        {
            Vector3 spawn = rim + Vector3.up * 0.04f * k + Random.insideUnitSphere * glass.InnerDiameter * 0.1f;
            spawn.y = rim.y + 0.04f * k;
            IceCube.Spawn(spawn, size, glass, Vector3.down * 0.5f * k);
            SetCubes(cubes - 1);
            yield return new WaitForSeconds(0.15f);
        }
        animRot = flat * Quaternion.Euler(modelRotation);
        yield return new WaitForSeconds(0.2f);
        animating = false; busy = false;
    }

    private IEnumerator ReturnRoutine()
    {
        busy = true;
        useAction.Disable();
        placeAction.Disable();
        Holding = null;
        Vector3 p0 = transform.position; Quaternion r0 = transform.rotation;
        for (float t = 0f; t < 1f; t += Time.deltaTime / 0.5f)
        {
            float e = Mathf.SmoothStep(0f, 1f, t);
            transform.SetPositionAndRotation(Vector3.Lerp(p0, homePos, e), Quaternion.Slerp(r0, homeRot, e));
            yield return null;
        }
        transform.SetPositionAndRotation(homePos, homeRot);
        foreach (var c in colliders) if (c) c.enabled = true;
        for (int i = 0; i < parts.Length; i++) if (parts[i]) parts[i].gameObject.layer = layers[i];
        busy = false;
    }

    private static Vector3 Flat(Vector3 v) { v.y = 0f; return v.sqrMagnitude < 1e-6f ? Vector3.forward : v.normalized; }

    private void OnGUI()
    {
        if (!Application.isPlaying || !IsHeld || busy) return;
        string text;
        if (aimedBucket != null) text = cubes < capacity ? "[Right click / Q] Scoop ice" : "Scoop is full";
        else if (aimedGlass != null) text = cubes == 0 ? "The scoop is empty: aim at the ice"
                                          : aimedGlass.CanTakeIce ? "[Right click / Q] Add ice" : "The glass is full of ice";
        else text = cubes == 0 ? "Aim at the ice to fill the scoop" : "Aim at a glass";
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
