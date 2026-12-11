using UnityEditor;

// Icon lá bài (Resources/Icons, PNG trắng 128px từ scripts/fetch-icons.mjs): không mipmap, nén crunch → bản build chỉ nặng thêm ít
class IconImport : AssetPostprocessor
{
    void OnPreprocessTexture()
    {
        if (!assetPath.StartsWith("Assets/Resources/Icons/")) return;
        var t = (TextureImporter)assetImporter;
        t.mipmapEnabled = false;
        t.alphaIsTransparency = true;
        t.maxTextureSize = 128;
        t.textureCompression = TextureImporterCompression.Compressed;
        t.crunchedCompression = true;
        t.compressionQuality = 60;
    }
}
