using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.Rendering.Universal.ShaderGUI;
using UnityEngine;

/// <summary>
/// Tools > Battle > Konversi POLYGON Particles ke URP.
///
/// Shader legacy dipetakan ke "Universal Render Pipeline/Particles/Unlit" dengan
/// rumus warna yang sama:
///   Particles/Additive, Alpha Blended : warna = 2 x Tint x tekstur x warna partikel
///                                       -> Base Color = 2 x Tint, blend Additive / Alpha
///   Particles/Additive (Soft)         : tekstur x warna partikel -> Additive, Base putih
///   Particles/Multiply                : lerp(1, tekstur, alpha) -> blend Multiply URP (rumus sama)
///   Particles/Multiply (Double)       : 2 x dst x src (lingkaran ritual/portal yang terang)
///                                       -> Additive lembut (URP tidak punya double multiply)
/// Standard opaque (mesh batu, es, darah) -> URP Lit; Standard Fade/Transparent emissive
/// (jejak peluru, api, asap) -> Particles/Unlit dengan emisi HDR.
/// Prefab yang memakai material bawaan Default-Particle diganti ParticlesUnlit milik URP.
/// Soft particle tidak diaktifkan karena aset URP Mobile tidak membuat depth texture.
/// </summary>
public static partial class PolygonParticlesConverter
{
    const string UrpDefaultParticle = "Packages/com.unity.render-pipelines.universal/Runtime/Materials/ParticlesUnlit.mat";

    [MenuItem("Tools/Battle/Konversi POLYGON Particles ke URP")]
    public static void ConvertFromMenu() => Debug.Log("[Battle] " + Convert());

    public static string Convert()
    {
        Shader unlit = Shader.Find("Universal Render Pipeline/Particles/Unlit");
        Shader lit = Shader.Find("Universal Render Pipeline/Lit");
        if (unlit == null || lit == null) return "Shader URP tidak ditemukan.";

        var log = new StringBuilder();
        int converted = 0;
        foreach (string guid in AssetDatabase.FindAssets("t:Material", new[] { Folder }))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null || mat.shader == null) continue;

            string old = mat.shader.name;
            if (old.StartsWith("Universal Render Pipeline")) continue;

            if (old.StartsWith("Legacy Shaders/Particles")) ConvertLegacyParticle(mat, unlit, old);
            else if (old == "Standard" && mat.GetFloat("_Mode") >= 2f) ConvertEmissiveTransparent(mat, unlit);
            else if (old == "Standard") ConvertOpaque(mat, lit);
            else { log.AppendLine("Dilewati (shader tak dikenal): " + path + " " + old); continue; }

            EditorUtility.SetDirty(mat);
            converted++;
            log.AppendLine(System.IO.Path.GetFileNameWithoutExtension(path) + ": " + old + " -> " + mat.shader.name + " " + BlendName(mat));
        }

        log.AppendLine(converted + " material dikonversi.");
        log.Append(FixDefaultParticleMaterials());
        log.Append(FixMissingMaterials());
        AssetDatabase.SaveAssets();
        return log.ToString();
    }

    static string BlendName(Material mat) =>
        !mat.HasProperty("_Blend") || mat.GetFloat("_Surface") < 0.5f ? "(opaque)" :
        new[] { "(alpha)", "(premultiply)", "(additive)", "(multiply)" }[Mathf.Clamp((int)mat.GetFloat("_Blend"), 0, 3)];

    // Blend URP: 0 Alpha, 1 Premultiply, 2 Additive, 3 Multiply.
    static void ConvertLegacyParticle(Material mat, Shader unlit, string old)
    {
        Texture texture = mat.HasProperty("_MainTex") ? mat.GetTexture("_MainTex") : null;
        Vector2 scale = mat.HasProperty("_MainTex") ? mat.GetTextureScale("_MainTex") : Vector2.one;
        Vector2 offset = mat.HasProperty("_MainTex") ? mat.GetTextureOffset("_MainTex") : Vector2.zero;
        Color tint = mat.HasProperty("_TintColor") ? mat.GetColor("_TintColor") : new Color(0.5f, 0.5f, 0.5f, 0.5f);

        float blend;
        Color baseColor;
        if (old.Contains("Multiply (Double)"))
        {
            blend = 2f;
            baseColor = new Color(0.6f, 0.6f, 0.6f, 1f);
        }
        else if (old.Contains("Multiply"))
        {
            blend = 3f;
            baseColor = Color.white;
        }
        else if (old.Contains("Additive (Soft)"))
        {
            blend = 2f;
            baseColor = Color.white;
        }
        else
        {
            blend = old.Contains("Additive") ? 2f : 0f;
            baseColor = new Color(tint.r * 2f, tint.g * 2f, tint.b * 2f, Mathf.Clamp01(tint.a * 2f));
        }

        mat.shader = unlit;
        mat.shaderKeywords = new string[0];
        mat.SetTexture("_BaseMap", texture);
        mat.SetTextureScale("_BaseMap", scale);
        mat.SetTextureOffset("_BaseMap", offset);
        mat.SetColor("_BaseColor", baseColor);
        mat.SetFloat("_Surface", 1f);
        mat.SetFloat("_Blend", blend);
        mat.SetFloat("_ColorMode", 0f);
        mat.SetFloat("_Cull", 0f);
        mat.SetFloat("_SoftParticlesEnabled", 0f);
        mat.SetFloat("_AlphaClip", 0f);
        BaseShaderGUI.SetMaterialKeywords(mat);
    }

    // Standard Fade/Transparent dengan emisi: albedo + emisi HDR, ditutup alpha tekstur.
    static void ConvertEmissiveTransparent(Material mat, Shader unlit)
    {
        Texture texture = mat.GetTexture("_MainTex");
        Color color = mat.GetColor("_Color");
        Color emission = mat.IsKeywordEnabled("_EMISSION") ? mat.GetColor("_EmissionColor") : Color.black;
        Texture emissionMap = mat.HasProperty("_EmissionMap") ? mat.GetTexture("_EmissionMap") : null;
        bool premultiply = mat.GetFloat("_Mode") >= 3f;

        mat.shader = unlit;
        mat.shaderKeywords = new string[0];
        mat.SetTexture("_BaseMap", texture);
        // Premultiply dengan alpha 0 = hanya emisi yang tampil: jadi Additive dengan dasar hitam.
        mat.SetColor("_BaseColor", premultiply ? new Color(0f, 0f, 0f, 1f) : color);
        mat.SetFloat("_Surface", 1f);
        mat.SetFloat("_Blend", premultiply ? 2f : 0f);
        mat.SetFloat("_ColorMode", 0f);
        mat.SetFloat("_Cull", 0f);
        mat.SetFloat("_SoftParticlesEnabled", 0f);
        if (emission.maxColorComponent > 0.001f)
        {
            mat.SetColor("_EmissionColor", emission);
            mat.SetTexture("_EmissionMap", emissionMap);
            mat.EnableKeyword("_EMISSION");
        }

        BaseShaderGUI.SetMaterialKeywords(mat);
        if (emission.maxColorComponent > 0.001f) mat.EnableKeyword("_EMISSION");
    }

    static void ConvertOpaque(Material mat, Shader lit)
    {
        Texture texture = mat.GetTexture("_MainTex");
        Color color = mat.GetColor("_Color");
        Color emission = mat.IsKeywordEnabled("_EMISSION") ? mat.GetColor("_EmissionColor") : Color.black;
        float smoothness = mat.HasProperty("_Glossiness") ? mat.GetFloat("_Glossiness") : 0.5f;
        float metallic = mat.HasProperty("_Metallic") ? mat.GetFloat("_Metallic") : 0f;

        mat.shader = lit;
        mat.shaderKeywords = new string[0];
        mat.SetTexture("_BaseMap", texture);
        mat.SetColor("_BaseColor", new Color(color.r, color.g, color.b, 1f));
        mat.SetFloat("_Smoothness", smoothness);
        mat.SetFloat("_Metallic", metallic);
        mat.SetFloat("_Surface", 0f);
        mat.SetFloat("_WorkflowMode", 1f);
        if (emission.maxColorComponent > 0.001f)
        {
            mat.SetColor("_EmissionColor", emission);
            mat.EnableKeyword("_EMISSION");
        }

        BaseShaderGUI.SetMaterialKeywords(mat, LitGUI.SetMaterialKeywords);
    }

    // Renderer partikel yang memakai material bawaan Default-Particle (shader legacy).
    static string FixDefaultParticleMaterials()
    {
        var urpDefault = AssetDatabase.LoadAssetAtPath<Material>(UrpDefaultParticle);
        if (urpDefault == null) return "ParticlesUnlit.mat URP tidak ditemukan.\n";

        int fixedCount = 0;
        foreach (string guid in AssetDatabase.FindAssets("t:Prefab", new[] { Folder }))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            GameObject root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                bool changed = false;
                foreach (Renderer renderer in root.GetComponentsInChildren<Renderer>(true))
                {
                    Material[] materials = renderer.sharedMaterials;
                    for (int i = 0; i < materials.Length; i++)
                    {
                        Material material = materials[i];
                        // Material pack ini sudah URP; yang tersisa legacy adalah bawaan Unity.
                        if (material == null || material.shader == null ||
                            !material.shader.name.StartsWith("Legacy Shaders/Particles")) continue;
                        materials[i] = urpDefault;
                        changed = true;
                    }

                    if (changed) renderer.sharedMaterials = materials;
                }

                if (changed)
                {
                    PrefabUtility.SaveAsPrefabAsset(root, path);
                    fixedCount++;
                }
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }

        return fixedCount + " prefab: Default-Particle diganti ParticlesUnlit URP.\n";
    }

    /// <summary>
    /// Sebagian sub-sistem pack ini kehilangan material (slot kosong = magenta).
    /// Diisi material additive pack yang sesuai bentuknya; warna tetap dari partikel.
    /// </summary>
    public static string FixMissingMaterials()
    {
        var round = AssetDatabase.LoadAssetAtPath<Material>(Folder + "/Materials/PolygonParticleFX_Cutout_Round 1.mat");
        var plain = AssetDatabase.LoadAssetAtPath<Material>(Folder + "/Materials/PolygonParticleFX_Default_01.mat");
        if (round == null || plain == null) return "Material pengganti tidak ditemukan.\n";

        int slots = 0, prefabs = 0;
        foreach (string guid in AssetDatabase.FindAssets("t:Prefab", new[] { Folder }))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            GameObject root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                bool changed = false;
                foreach (ParticleSystemRenderer renderer in root.GetComponentsInChildren<ParticleSystemRenderer>(true))
                {
                    var system = renderer.GetComponent<ParticleSystem>();
                    if (renderer.renderMode != ParticleSystemRenderMode.None && renderer.sharedMaterial == null)
                    {
                        renderer.sharedMaterial = renderer.renderMode == ParticleSystemRenderMode.Mesh ? plain : round;
                        changed = true;
                        slots++;
                    }

                    if (system != null && system.trails.enabled && renderer.trailMaterial == null)
                    {
                        renderer.trailMaterial = plain;
                        changed = true;
                        slots++;
                    }
                }

                if (changed)
                {
                    PrefabUtility.SaveAsPrefabAsset(root, path);
                    prefabs++;
                }
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }

        return slots + " slot material kosong diisi di " + prefabs + " prefab.\n";
    }

    /// <summary>Material tiap renderer (termasuk material trail) untuk prefab tertentu.</summary>
    public static string RendererReport(params string[] prefabNames)
    {
        var log = new StringBuilder();
        foreach (string name in prefabNames)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Folder + "/Prefabs/" + name + ".prefab");
            if (prefab == null) continue;
            foreach (ParticleSystemRenderer renderer in prefab.GetComponentsInChildren<ParticleSystemRenderer>(true))
            {
                var system = renderer.GetComponent<ParticleSystem>();
                string Describe(Material m) => m == null ? "NULL" : m.name + " [" + (m.shader != null ? m.shader.name : "?") + "]";
                log.AppendLine(name + "/" + renderer.name + ": mode " + renderer.renderMode + ", mat " + Describe(renderer.sharedMaterial) +
                    ", trails " + (system != null && system.trails.enabled) + " trailMat " + Describe(renderer.trailMaterial) +
                    ", color " + (system != null ? system.main.startColor.color.ToString() : "-"));
            }
        }

        return log.ToString();
    }

    /// <summary>Daftar material yang masih memakai shader non-URP (harus kosong setelah konversi).</summary>
    public static string Leftovers()
    {
        var bad = new List<string>();
        foreach (string guid in AssetDatabase.FindAssets("t:Prefab", new[] { Folder }))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            foreach (Renderer renderer in prefab.GetComponentsInChildren<Renderer>(true))
            foreach (Material material in renderer.sharedMaterials)
            {
                if (material != null && material.shader != null && !material.shader.name.StartsWith("Universal Render Pipeline") &&
                    !material.shader.name.StartsWith("Sprites/"))
                    bad.Add(System.IO.Path.GetFileNameWithoutExtension(path) + ": " + material.name + " (" + material.shader.name + ")");
            }
        }

        return bad.Count == 0 ? "Semua material prefab sudah URP.\n" : "Masih non-URP:\n" + string.Join("\n", bad.Distinct()) + "\n";
    }
}
