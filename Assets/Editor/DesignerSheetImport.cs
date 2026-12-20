using System;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Imports the material pictures of the designer the right way by their names, so nobody has to set them by hand:
/// style_base and style_emit hold colours, style_normal is a normal map and style_mask holds plain numbers.
/// Other pictures, such as the sheet of decals, keep the settings they were saved with.
/// </summary>
public sealed class DesignerSheetImport : AssetPostprocessor
{
    private const string Folder = "Assets/Resources/Designer/";
    private const int LargestSize = 2048, SharpAtAnAngle = 8;

    private void OnPreprocessTexture()
    {
        if (!assetPath.StartsWith(Folder, StringComparison.Ordinal)) return;
        string name = System.IO.Path.GetFileNameWithoutExtension(assetPath);
        bool isColour = Is(name, "_base") || Is(name, "_emit"), isNormal = Is(name, "_normal"), isMask = Is(name, "_mask");
        if (!isColour && !isNormal && !isMask) return;
        var importer = (TextureImporter)assetImporter;
        importer.textureType = isNormal ? TextureImporterType.NormalMap : TextureImporterType.Default;
        importer.sRGBTexture = isColour;
        importer.alphaSource = isMask ? TextureImporterAlphaSource.FromInput : TextureImporterAlphaSource.None;
        importer.mipmapEnabled = true;
        importer.streamingMipmaps = false;
        importer.anisoLevel = SharpAtAnAngle;
        importer.wrapModeU = TextureWrapMode.Repeat;    // strips of panels repeat sideways
        importer.wrapModeV = TextureWrapMode.Clamp;
        importer.maxTextureSize = LargestSize;
        importer.textureCompression = TextureImporterCompression.CompressedHQ;
    }

    private static bool Is(string name, string ending) { return name.EndsWith(ending, StringComparison.Ordinal); }
}
