using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Piccole funzioni di supporto per la resa del liquido, usate da BottlePour e DrinkGlass.
/// Tutto viene creato da codice: niente asset da preparare.
/// </summary>
public static class LiquidVisuals
{
    /// <summary>
    /// Materiale del liquido: URP Lit con un po' di emissione del suo stesso colore,
    /// così si vede bene anche nelle zone buie del bar.
    /// </summary>
    public static Material CreateLiquidMaterial(Material template, Color color, float glow)
    {
        Material m;
        if (template != null) m = new Material(template);
        else
        {
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            m = new Material(shader != null ? shader : Shader.Find("Standard"));
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 0.9f);
        }
        SetLiquidColor(m, color, glow);
        return m;
    }

    public static void SetLiquidColor(Material m, Color color, float glow)
    {
        color.a = 1f;
        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", color);
        m.color = color;
        if (glow > 0f && m.HasProperty("_EmissionColor"))
        {
            m.EnableKeyword("_EMISSION");
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            m.SetColor("_EmissionColor", color * glow);
        }
    }

    /// <summary>Materiale piatto (non illuminato) per il getto.</summary>
    public static Material CreateUnlitMaterial(Color color)
    {
        var shader = Shader.Find("Universal Render Pipeline/Unlit");
        var m = new Material(shader != null ? shader : Shader.Find("Sprites/Default"));
        color.a = 1f;
        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", color);
        m.color = color;
        return m;
    }

    /// <summary>
    /// Rende "di vetro" (trasparenti) i renderer dati, sostituendo i loro materiali con
    /// un URP Lit trasparente che tiene il colore e la texture originali.
    /// Serve perché con un vetro opaco il liquido all'interno non si vede.
    /// </summary>
    public static void MakeSeeThrough(Renderer[] renderers, float alpha)
    {
        var shader = Shader.Find("Universal Render Pipeline/Lit");
        if (shader == null || renderers == null) return;

        foreach (var r in renderers)
        {
            if (r == null || r is LineRenderer || r is ParticleSystemRenderer) continue;
            var src = r.sharedMaterials;
            var dst = new Material[src.Length];
            for (int i = 0; i < src.Length; i++)
            {
                var m = new Material(shader) { name = (src[i] ? src[i].name : "Glass") + " (see-through)" };

                Color c = Color.white;
                Texture tex = null;
                if (src[i] != null)
                {
                    if (src[i].HasProperty("_BaseColor")) c = src[i].GetColor("_BaseColor");
                    else if (src[i].HasProperty("baseColorFactor")) c = src[i].GetColor("baseColorFactor");   // glTFast
                    else if (src[i].HasProperty("_Color")) c = src[i].GetColor("_Color");
                    if (src[i].HasProperty("_BaseMap")) tex = src[i].GetTexture("_BaseMap");
                    else if (src[i].HasProperty("baseColorTexture")) tex = src[i].GetTexture("baseColorTexture");
                    else if (src[i].HasProperty("_MainTex")) tex = src[i].GetTexture("_MainTex");
                }
                c.a = alpha;
                m.SetColor("_BaseColor", c);
                if (tex != null) m.SetTexture("_BaseMap", tex);
                m.SetFloat("_Smoothness", 0.9f);

                // URP Lit -> Surface Type: Transparent, Blend: Alpha
                m.SetFloat("_Surface", 1f);
                m.SetFloat("_Blend", 0f);
                m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
                m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
                if (m.HasProperty("_SrcBlendAlpha")) m.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
                if (m.HasProperty("_DstBlendAlpha")) m.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
                m.SetFloat("_ZWrite", 0f);
                m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                m.DisableKeyword("_ALPHATEST_ON");
                m.SetOverrideTag("RenderType", "Transparent");
                m.renderQueue = (int)RenderQueue.Transparent + 10;   // dopo il liquido (che è opaco)
                dst[i] = m;
            }
            r.sharedMaterials = dst;
            r.shadowCastingMode = ShadowCastingMode.Off;
        }
    }
}
