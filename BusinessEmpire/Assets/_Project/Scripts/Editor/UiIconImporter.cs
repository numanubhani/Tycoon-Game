using UnityEditor;
using UnityEngine;

namespace BusinessEmpire.EditorTools
{
    /// <summary>Imports everything in Resources/UI/Icons as crisp UI sprites ("Rounded" gets a 9-slice border).</summary>
    public class UiIconImporter : AssetPostprocessor
    {
        void OnPreprocessTexture()
        {
            if (!assetPath.Contains("/Resources/UI/Icons/")) return;
            var ti = (TextureImporter)assetImporter;
            ti.textureType = TextureImporterType.Sprite;
            ti.spriteImportMode = SpriteImportMode.Single;
            ti.alphaIsTransparency = true;
            ti.mipmapEnabled = false;
            ti.filterMode = FilterMode.Bilinear;
            ti.textureCompression = TextureImporterCompression.Uncompressed; // tiny files, sharp edges
            ti.maxTextureSize = 256;
            if (assetPath.EndsWith("Rounded.png")) ti.spriteBorder = new Vector4(22f, 22f, 22f, 22f);
        }
    }
}
