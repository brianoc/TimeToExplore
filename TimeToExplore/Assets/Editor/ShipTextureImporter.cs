using UnityEditor;
using UnityEngine;

namespace TimeToExplore.EditorTools
{
    /// <summary>
    /// Pins the import settings for the generated ship textures under
    /// <c>Assets/Resources/Ship</c>. The albedo map is colour and imports sRGB;
    /// the matching <c>_normal.png</c> is data and imports as a linear normal
    /// map, or the shader's bump would be decoded as colour and lit wrongly.
    /// </summary>
    public sealed class ShipTextureImporter : AssetPostprocessor
    {
        private const string ShipTextureFolder = "/Resources/Ship/";

        private void OnPreprocessTexture()
        {
            if (assetPath.IndexOf(ShipTextureFolder, System.StringComparison.Ordinal) < 0)
                return;

            bool normal = assetPath.EndsWith("_normal.png",
                System.StringComparison.OrdinalIgnoreCase);

            var importer = (TextureImporter)assetImporter;
            importer.textureType = normal
                ? TextureImporterType.NormalMap
                : TextureImporterType.Default;
            importer.sRGBTexture = !normal;
            importer.wrapMode = TextureWrapMode.Repeat;
            importer.mipmapEnabled = true;
            importer.maxTextureSize = 1024;
            importer.textureCompression = TextureImporterCompression.CompressedHQ;
        }
    }
}
