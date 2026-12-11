using UnityEditor;

// Mô hình Kenney là nhà tĩnh: không nhập hoạt hình / rig / camera / đèn / blend shape (bớt dữ liệu thừa trong bản build)
class KenneyImport : AssetPostprocessor
{
    void OnPreprocessModel()
    {
        if (!assetPath.StartsWith("Assets/Resources/Kenney/")) return;
        var m = (ModelImporter)assetImporter;
        m.animationType = ModelImporterAnimationType.None;
        m.importAnimation = false;
        m.importCameras = false;
        m.importLights = false;
        m.importBlendShapes = false;
    }
}
