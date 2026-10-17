using System.Collections.Generic;
using UnityEditor;
using UnityEditor.Rendering.Universal.ShaderGUI;
using UnityEngine;

/// <summary>
/// Converts Built-in pipeline materials (Standard, Standard Specular, Legacy transparent,
/// Legacy particles) to URP so they stop rendering pink.
/// Use: select one or more folders/materials in the Project window, then
/// Tools/Rendering/Convert Selected Materials to URP.
/// </summary>
public static class BuiltinToUrpMaterialConverter
{
    const string DefaultFolder = "Assets/Stylized Top-Down Interiors";

    [MenuItem("Tools/Rendering/Convert Stylized Interiors to URP")]
    static void ConvertInteriorsPackage()
    {
        ConvertFolders(new[] { DefaultFolder });
    }

    [MenuItem("Tools/Rendering/Convert POLYGON Dungeon to URP")]
    public static void ConvertPolygonDungeon()
    {
        ConvertFolders(new[] { "Assets/PolygonDungeon" });
    }

    [MenuItem("Tools/Rendering/Convert Selected Materials to URP")]
    static void ConvertSelection()
    {
        var folders = new List<string>();
        var materials = new List<Material>();
        foreach (Object obj in Selection.objects)
        {
            string path = AssetDatabase.GetAssetPath(obj);
            if (AssetDatabase.IsValidFolder(path)) folders.Add(path);
            else if (obj is Material mat) materials.Add(mat);
        }

        if (folders.Count > 0) materials.AddRange(LoadMaterials(folders.ToArray()));
        Convert(materials);
    }

    static void ConvertFolders(string[] folders)
    {
        Convert(LoadMaterials(folders));
    }

    static List<Material> LoadMaterials(string[] folders)
    {
        var result = new List<Material>();
        foreach (string guid in AssetDatabase.FindAssets("t:Material", folders))
        {
            var mat = AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GUIDToAssetPath(guid));
            if (mat != null) result.Add(mat);
        }
        return result;
    }

    static void Convert(List<Material> materials)
    {
        Shader lit = Shader.Find("Universal Render Pipeline/Lit");
        Shader particles = Shader.Find("Universal Render Pipeline/Particles/Unlit");
        if (lit == null || particles == null)
        {
            Debug.LogError("[URP Converter] URP shaders not found. Is URP installed and active?");
            return;
        }

        int converted = 0;
        foreach (Material mat in materials)
        {
            string shaderName = mat.shader != null ? mat.shader.name : string.Empty;
            if (shaderName.StartsWith("Universal Render Pipeline")) continue;

            Undo.RecordObject(mat, "Convert to URP");
            if (shaderName.Contains("Particles")) ConvertParticle(mat, particles);
            else ConvertToLit(mat, lit, shaderName);

            EditorUtility.SetDirty(mat);
            converted++;
            Debug.Log($"[URP Converter] {AssetDatabase.GetAssetPath(mat)}: {shaderName} -> {mat.shader.name}");
        }

        AssetDatabase.SaveAssets();
        Debug.Log($"[URP Converter] Done. {converted} material(s) converted.");
    }

    static void ConvertToLit(Material mat, Shader lit, string oldShader)
    {
        Texture mainTex = GetTex(mat, "_MainTex");
        Texture bump = GetTex(mat, "_BumpMap");
        Texture occlusion = GetTex(mat, "_OcclusionMap");
        Texture specGloss = GetTex(mat, "_SpecGlossMap");
        Texture metallicGloss = GetTex(mat, "_MetallicGlossMap");
        Texture emission = GetTex(mat, "_EmissionMap");
        Vector2 scale = mat.HasProperty("_MainTex") ? mat.GetTextureScale("_MainTex") : Vector2.one;
        Vector2 offset = mat.HasProperty("_MainTex") ? mat.GetTextureOffset("_MainTex") : Vector2.zero;
        Color color = mat.HasProperty("_Color") ? mat.GetColor("_Color") : Color.white;
        Color specColor = mat.HasProperty("_SpecColor") ? mat.GetColor("_SpecColor") : Color.black;
        Color emissionColor = mat.HasProperty("_EmissionColor") ? mat.GetColor("_EmissionColor") : Color.black;
        float bumpScale = GetFloat(mat, "_BumpScale", 1f);
        float occlusionStrength = GetFloat(mat, "_OcclusionStrength", 1f);
        float glossiness = GetFloat(mat, "_Glossiness", 0.5f);
        float metallic = GetFloat(mat, "_Metallic", 0f);
        float cutoff = GetFloat(mat, "_Cutoff", 0.5f);
        float mode = GetFloat(mat, "_Mode", 0f);
        bool specularWorkflow = oldShader.Contains("Specular");
        bool legacyTransparent = oldShader.Contains("Transparent");

        mat.shader = lit;

        mat.SetTexture("_BaseMap", mainTex);
        mat.SetTextureScale("_BaseMap", scale);
        mat.SetTextureOffset("_BaseMap", offset);
        mat.SetColor("_BaseColor", color);
        mat.SetTexture("_BumpMap", bump);
        mat.SetFloat("_BumpScale", bumpScale);
        mat.SetTexture("_OcclusionMap", occlusion);
        mat.SetFloat("_OcclusionStrength", occlusionStrength);
        mat.SetFloat("_Smoothness", glossiness);
        mat.SetFloat("_Cutoff", cutoff);

        if (specularWorkflow)
        {
            mat.SetFloat("_WorkflowMode", 0f);
            mat.SetTexture("_SpecGlossMap", specGloss);
            mat.SetColor("_SpecColor", specColor);
        }
        else
        {
            mat.SetFloat("_WorkflowMode", 1f);
            mat.SetTexture("_MetallicGlossMap", metallicGloss);
            mat.SetFloat("_Metallic", metallic);
        }

        if (emission != null || emissionColor.maxColorComponent > 0.001f)
        {
            mat.SetTexture("_EmissionMap", emission);
            mat.SetColor("_EmissionColor", emissionColor);
            mat.EnableKeyword("_EMISSION");
        }

        // Standard _Mode: 0 Opaque, 1 Cutout, 2 Fade, 3 Transparent
        bool transparent = legacyTransparent || mode >= 2f;
        mat.SetFloat("_AlphaClip", mode == 1f ? 1f : 0f);
        mat.SetFloat("_Surface", transparent ? 1f : 0f);
        mat.SetFloat("_Blend", 0f);

        BaseShaderGUI.SetMaterialKeywords(mat, LitGUI.SetMaterialKeywords);
    }

    static void ConvertParticle(Material mat, Shader particles)
    {
        Texture mainTex = GetTex(mat, "_MainTex");
        Color tint = mat.HasProperty("_TintColor") ? mat.GetColor("_TintColor")
                   : mat.HasProperty("_Color") ? mat.GetColor("_Color") : Color.white;
        bool additive = mat.shader != null && mat.shader.name.Contains("Additive");

        mat.shader = particles;
        mat.SetTexture("_BaseMap", mainTex);
        mat.SetColor("_BaseColor", tint);
        mat.SetFloat("_Surface", 1f);
        mat.SetFloat("_Blend", additive ? 2f : 0f);

        BaseShaderGUI.SetMaterialKeywords(mat);
    }

    static Texture GetTex(Material mat, string name) => mat.HasProperty(name) ? mat.GetTexture(name) : null;
    static float GetFloat(Material mat, string name, float fallback) => mat.HasProperty(name) ? mat.GetFloat(name) : fallback;
}
