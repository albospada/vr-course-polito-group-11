using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Cubetto di ghiaccio versato dalla paletta: è un corpo rigido che cade con la gravità.
/// Se cade dentro il bicchiere bersaglio, il bicchiere lo "prende" (DrinkGlass.AddIce) e lo
/// fa galleggiare nel drink; se lo manca resta sul bancone e sparisce dopo un po'.
/// </summary>
public class IceCube : MonoBehaviour
{
    private DrinkGlass target;
    private float lifetime = 20f;
    private Rigidbody body;

    /// <summary>
    /// Crea la grafica di un cubetto grande "size" (lato, in unità della scena), senza collider.
    /// Se c'è un modello (es. ice_cube.glb assegnato a IceBucket) usa quello, altrimenti un cubo semplice.
    /// </summary>
    public static GameObject CreateVisual(GameObject model, float size)
    {
        GameObject go;
        if (model != null)
        {
            go = Object.Instantiate(model);
            go.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            foreach (var c in go.GetComponentsInChildren<Collider>()) Object.DestroyImmediate(c);
            Bounds b = MeshBounds(go);
            float m = Mathf.Max(b.size.x, Mathf.Max(b.size.y, b.size.z));
            go.transform.localScale *= size / Mathf.Max(m, 1e-6f);
        }
        else
        {
            go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Object.DestroyImmediate(go.GetComponent<Collider>());
            go.transform.localScale = Vector3.one * size;
            go.GetComponent<Renderer>().sharedMaterial = SharedMaterial();
        }
        go.name = "Ice Cube";
        foreach (var r in go.GetComponentsInChildren<Renderer>()) r.shadowCastingMode = ShadowCastingMode.Off;
        return go;
    }

    /// <summary>Bounds (mondo) calcolati dalle mesh: quelli dei renderer appena creati non sono ancora aggiornati.</summary>
    public static Bounds MeshBounds(GameObject go)
    {
        bool any = false;
        var b = new Bounds(go.transform.position, Vector3.zero);
        foreach (var mf in go.GetComponentsInChildren<MeshFilter>())
        {
            if (mf.sharedMesh == null) continue;
            Bounds mb = mf.sharedMesh.bounds;
            for (int i = 0; i < 8; i++)
            {
                var corner = mb.center + Vector3.Scale(mb.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                Vector3 w = mf.transform.TransformPoint(corner);
                if (!any) { b = new Bounds(w, Vector3.zero); any = true; } else b.Encapsulate(w);
            }
        }
        return b;
    }

    /// <summary>Crea un cubetto che cade, già in movimento.</summary>
    public static IceCube Spawn(Vector3 position, float size, DrinkGlass target, Vector3 velocity)
    {
        var go = CreateVisual(IceBucket.CubeModel, size);
        go.transform.SetPositionAndRotation(position, Random.rotation);
        var box = go.AddComponent<BoxCollider>();   // un collider semplice, grande come il cubetto
        Vector3 ls = go.transform.lossyScale;
        box.size = new Vector3(size / Mathf.Abs(ls.x), size / Mathf.Abs(ls.y), size / Mathf.Abs(ls.z));
        box.center = go.transform.InverseTransformPoint(MeshBounds(go).center);

        var cube = go.AddComponent<IceCube>();
        cube.target = target;
        cube.body = go.AddComponent<Rigidbody>();
        cube.body.mass = 0.03f;
        cube.body.interpolation = RigidbodyInterpolation.Interpolate;
        cube.body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
        cube.body.linearVelocity = velocity;
        cube.body.angularVelocity = Random.insideUnitSphere * 6f;

        // Il bicchiere ha un collider "pieno": il cubetto deve poterci entrare.
        if (target != null)
        {
            var mine = go.GetComponent<Collider>();
            foreach (var c in target.GetComponentsInChildren<Collider>())
                Physics.IgnoreCollision(mine, c, true);
        }
        return cube;
    }

    private void FixedUpdate()
    {
        lifetime -= Time.fixedDeltaTime;
        if (lifetime <= 0f) { Destroy(gameObject); return; }
        if (target == null) return;

        if (target.ContainsPoint(transform.position))
        {
            Destroy(body);
            Destroy(GetComponent<Collider>());
            enabled = false;
            target.AddIce(transform);
        }
    }

    private static Material shared;
    /// <summary>Ghiaccio: bianco-azzurro, semitrasparente, lucido.</summary>
    public static Material SharedMaterial()
    {
        if (shared != null) return shared;
        var shader = Shader.Find("Universal Render Pipeline/Lit");
        var m = new Material(shader != null ? shader : Shader.Find("Standard")) { name = "Ice" };
        var c = new Color(0.85f, 0.95f, 1f, 0.55f);
        m.color = c;
        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
        if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 0.95f);
        if (m.HasProperty("_Surface"))
        {
            m.SetFloat("_Surface", 1f);
            m.SetFloat("_Blend", 0f);
            m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_ZWrite", 0f);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.SetOverrideTag("RenderType", "Transparent");
            m.renderQueue = (int)RenderQueue.Transparent;
        }
        if (m.HasProperty("_EmissionColor"))
        {
            m.EnableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", new Color(0.15f, 0.2f, 0.25f));
        }
        shared = m;
        return m;
    }
}
