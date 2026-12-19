using System;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Imports the material pictures of the designer the right way by their names, so nobody has to set them by hand:
/// style_base and style_emit hold colours, style_normal is a normal map and style_mask holds plain numbers.
/// </summary>
public sealed class DesignerSheetImport : AssetPostprocessor
{
    private const string Folder = "Assets/Resources/Designer/";
    private const int LargestSize = 2048, SharpAtAnAngle = 8;

    private void OnPreprocessTexture()
    {
        if (!assetPath.StartsWith(Folder, StringComparison.Ordinal)) return;
        var importer = (TextureImporter)assetImporter;
        string name = System.IO.Path.GetFileNameWithoutExtension(assetPath);
        importer.textureType = name.EndsWith("_normal", StringComparison.Ordinal) ? TextureImporterType.NormalMap : TextureImporterType.Default;
        importer.sRGBTexture = name.EndsWith("_base", StringComparison.Ordinal) || name.EndsWith("_emit", StringComparison.Ordinal);
        importer.alphaSource = name.EndsWith("_mask", StringComparison.Ordinal) ? TextureImporterAlphaSource.FromInput : TextureImporterAlphaSource.None;
        importer.mipmapEnabled = true;
        importer.streamingMipmaps = false;
        importer.anisoLevel = SharpAtAnAngle;
        importer.wrapModeU = TextureWrapMode.Repeat;    // strips of panels repeat sideways
        importer.wrapModeV = TextureWrapMode.Clamp;
        importer.maxTextureSize = LargestSize;
        importer.textureCompression = TextureImporterCompression.CompressedHQ;
    }
}
