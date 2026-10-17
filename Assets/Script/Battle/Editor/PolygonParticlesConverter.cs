using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Mengubah material POLYGON Particle FX (shader Built-in: Legacy Particles,
/// Standard, Particles/Standard) ke shader URP supaya tidak pink.
/// </summary>
public static partial class PolygonParticlesConverter
{
    public const string Folder = "Assets/PolygonPackage/PolygonParticles";

    public static string Report()
    {
        var log = new StringBuilder();
        foreach (string guid in AssetDatabase.FindAssets("t:Material", new[] { Folder }))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null) continue;

            string Prop(string name) =>
                !mat.HasProperty(name) ? null :
                mat.shader.GetPropertyType(mat.shader.FindPropertyIndex(name)) switch
                {
                    UnityEngine.Rendering.ShaderPropertyType.Color => name + "=" + mat.GetColor(name),
                    UnityEngine.Rendering.ShaderPropertyType.Texture => name + "=" + (mat.GetTexture(name) != null ? mat.GetTexture(name).name : "-"),
                    _ => name + "=" + mat.GetFloat(name).ToString("0.##"),
                };

            string[] props = { "_MainTex", "_TintColor", "_Color", "_EmissionColor", "_InvFade", "_Mode", "_SrcBlend", "_DstBlend", "_Cutoff" };
            log.AppendLine(System.IO.Path.GetFileNameWithoutExtension(path) + " | " + mat.shader.name + " | q" + mat.renderQueue + " | " +
                string.Join(" ", props.Select(Prop).Where(p => p != null)) + " | " + string.Join(",", mat.shaderKeywords));
        }

        return log.ToString();
    }
}
