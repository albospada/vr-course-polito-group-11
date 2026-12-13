using UnityEngine;

/// <summary>
/// Sorgente del ghiaccio da cui la paletta (IceScoop) prende i cubetti. Non si svuota mai.
/// Non è un Interactable: si usa con la paletta in mano, puntandolo e premendo tasto destro / Q.
/// Se l'oggetto non ha un modello ne crea uno semplice: una montagnetta di cubetti
/// (da mettere in uno scomparto del bancone) oppure un secchiello metallico.
/// </summary>
[ExecuteAlways]   // il modello viene creato anche in Edit, così si vede e si salva nella scena
public class IceBucket : MonoBehaviour
{
    [Tooltip("Scala della scena rispetto alla realtà (il bar è circa 10 volte più grande del vero).")]
    [SerializeField] private float sceneScale = 10f;
    [SerializeField] private bool buildDefaultModel = true;
    [Tooltip("Montagnetta di cubetti (es. in uno scomparto del bancone) invece del secchiello.")]
    [SerializeField] private bool mound = true;
    [Tooltip("Larghezza e profondità della montagnetta (metri veri, poi moltiplicati per la scala).")]
    [SerializeField] private Vector2 moundSize = new Vector2(0.14f, 0.14f);
    [SerializeField] private float moundHeight = 0.06f;
    [Tooltip("Opzionale: modello di un cubetto (es. ice_cube.glb). Se c'è, la montagnetta, la paletta e i cubetti che cadono usano lui.")]
    [SerializeField] private GameObject cubeModel;
    [Tooltip("Lato di un cubetto vero (m).")]
    [SerializeField] private float cubeSize = 0.025f;

    /// <summary>Il modello del cubetto, condiviso con IceScoop e IceCube.</summary>
    public static GameObject CubeModel { get; private set; }
    /// <summary>Lato del cubetto in unità della scena.</summary>
    public static float CubeWorldSize { get; private set; }

    /// <summary>Centro della superficie dei cubetti (mondo).</summary>
    public Vector3 TopCenter
    {
        get
        {
            Bounds b = WorldBounds();
            return new Vector3(b.center.x, b.max.y, b.center.z);
        }
    }

    private void OnEnable()
    {
        if (!Application.isPlaying) EnsureModel();
    }

    /// <summary>In Edit: se manca il modello lo crea come oggetti veri della scena.</summary>
    private void EnsureModel()
    {
        if (!buildDefaultModel || GetComponentInChildren<Renderer>() != null) return;
        if (mound) BuildMound(); else BuildModel();
        MarkDirty();
    }

    [ContextMenu("Ricostruisci modello")]
    private void Rebuild()
    {
        for (int i = transform.childCount - 1; i >= 0; i--) DestroyImmediate(transform.GetChild(i).gameObject);
        foreach (var c in GetComponents<Collider>()) DestroyImmediate(c);
        if (mound) BuildMound(); else BuildModel();
        MarkDirty();
    }

    private void MarkDirty()
    {
#if UNITY_EDITOR
        if (!Application.isPlaying) UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(gameObject.scene);
#endif
    }

    private void Awake()
    {
        if (!Application.isPlaying) return;
        CubeModel = cubeModel;
        CubeWorldSize = cubeSize * sceneScale;
        if (buildDefaultModel && GetComponentInChildren<Renderer>() == null)
        {
            if (mound) BuildMound(); else BuildModel();
        }
        if (GetComponentInChildren<Collider>() == null)
        {
            Bounds b = WorldBounds();
            var box = gameObject.AddComponent<BoxCollider>();
            box.center = transform.InverseTransformPoint(b.center);
            box.size = b.size; // il secchiello non è scalato: basta così
        }
    }

    private Bounds WorldBounds()
    {
        var rs = GetComponentsInChildren<Renderer>();
        if (rs.Length == 0) return new Bounds(transform.position, Vector3.one * 0.2f * sceneScale);
        Bounds b = rs[0].bounds;
        foreach (var r in rs) b.Encapsulate(r.bounds);
        return b;
    }

    private void BuildMound()
    {
        float s = sceneScale;
        float w = moundSize.x * s, d = moundSize.y * s, h = moundHeight * s;
        float cube = cubeSize * s;
        var rng = new System.Random(7);   // sempre la stessa forma
        float R() => (float)rng.NextDouble();

        // Strati di cubetti, sempre più stretti verso l'alto: una piccola cupola.
        int layers = Mathf.Max(1, Mathf.RoundToInt(h / (cube * 0.8f)));
        for (int l = 0; l < layers; l++)
        {
            float shrink = 1f - (float)l / layers * 0.75f;
            int count = Mathf.Max(1, Mathf.RoundToInt(w * d * shrink * shrink / (cube * cube) * 0.55f));
            for (int i = 0; i < count; i++)
            {
                var c = IceCube.CreateVisual(cubeModel, cube * (0.85f + R() * 0.3f));
                c.transform.SetParent(transform, true);
                c.transform.localPosition = new Vector3((R() - 0.5f) * (w - cube) * shrink, cube * 0.5f + l * cube * 0.8f, (R() - 0.5f) * (d - cube) * shrink);
                c.transform.localRotation = Quaternion.Euler(R() * 40f - 20f, R() * 90f, R() * 40f - 20f);
            }
        }
        // Un solo collider per tutta la montagnetta: la paletta la "vede" con il raggio.
        var box = gameObject.AddComponent<BoxCollider>();
        box.center = new Vector3(0f, h * 0.5f, 0f);
        box.size = new Vector3(w, h, d);
    }

    private void BuildModel()
    {
        float s = sceneScale;
        float radius = 0.09f * s, height = 0.18f * s;

        var body = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        body.name = "Bucket";
        body.transform.SetParent(transform, false);
        body.transform.localPosition = new Vector3(0f, height * 0.5f, 0f);
        body.transform.localScale = new Vector3(radius * 2f, height * 0.5f, radius * 2f);
        body.GetComponent<Renderer>().sharedMaterial = Metal();

        // Cubetti in cima, solo decorativi (nessun collider).
        var iceMat = IceCube.SharedMaterial();
        float cube = 0.028f * s;
        for (int i = 0; i < 9; i++)
        {
            var c = GameObject.CreatePrimitive(PrimitiveType.Cube);
            DestroyImmediate(c.GetComponent<Collider>());
            c.name = "Ice";
            c.transform.SetParent(transform, false);
            float a = i * 40f * Mathf.Deg2Rad, r = (i == 0 ? 0f : radius * 0.55f);
            c.transform.localPosition = new Vector3(Mathf.Cos(a) * r, height + cube * 0.25f, Mathf.Sin(a) * r);
            c.transform.localRotation = Quaternion.Euler(Random.Range(-20f, 20f), Random.Range(0f, 90f), Random.Range(-20f, 20f));
            c.transform.localScale = Vector3.one * cube;
            c.GetComponent<Renderer>().sharedMaterial = iceMat;
        }
    }

    private static Material metal;
    public static Material Metal()
    {
        if (metal != null) return metal;
        var shader = Shader.Find("Universal Render Pipeline/Lit");
        metal = new Material(shader != null ? shader : Shader.Find("Standard")) { name = "Ice Bucket Metal" };
        metal.color = new Color(0.75f, 0.77f, 0.8f);
        if (metal.HasProperty("_BaseColor")) metal.SetColor("_BaseColor", metal.color);
        if (metal.HasProperty("_Metallic")) metal.SetFloat("_Metallic", 0.9f);
        if (metal.HasProperty("_Smoothness")) metal.SetFloat("_Smoothness", 0.75f);
        return metal;
    }
}
