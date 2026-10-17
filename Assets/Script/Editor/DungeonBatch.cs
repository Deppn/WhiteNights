using System;
using System.IO;
using UnityEngine;

/// <summary>
/// Entry point untuk Unity batch mode (-executeMethod), saat editor tidak
/// sedang terbuka. Unity menghapus folder Temp saat batch mode selesai, jadi
/// preview disimpan ke -previewOut &lt;folder&gt; atau Library/DungeonPreview.
/// </summary>
internal static class DungeonBatch
{
    private static string PreviewFolder
    {
        get
        {
            string[] args = Environment.GetCommandLineArgs();
            int index = Array.IndexOf(args, "-previewOut");

            return index >= 0 && index + 1 < args.Length
                ? args[index + 1]
                : Path.GetFullPath(Path.Combine(Application.dataPath, "../Library/DungeonPreview"));
        }
    }

    public static void InspectAndCapture()
    {
        DungeonBuilder.ReportKit();
        DungeonBuilder.CapturePreviews(PreviewFolder);
    }

    public static void BuildAndCapture()
    {
        DungeonBuilder.BuildArea("terima");

        try
        {
            DungeonBuilder.ValidateImmersiveArea();
        }
        catch (Exception exception)
        {
            Debug.LogError("[Dungeon] Validasi gagal: " + exception.Message);
        }

        DungeonBuilder.CapturePreviews(PreviewFolder);
    }
}
