using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.SceneManagement;
using UnityEngine;

// Menu Citadels → Build WebGL: tạo scene trống (Client tự dựng mọi thứ lúc chạy) rồi build vào ../public,
// để server Node / Cloudflare phục vụ luôn ở trang chính — cùng địa chỉ với WebSocket /ws.
// Dòng lệnh: Unity.exe -batchmode -quit -projectPath unity -buildTarget WebGL -executeMethod CitadelsBuild.Build
[InitializeOnLoad]
public static class CitadelsBuild
{
    static CitadelsBuild() => EditorApplication.delayCall += Apply;

    // Project tạo tay nên đặt thiết lập ở đây: màu tuyến tính, chạy nền (tab không focus vẫn nhận tin), bản build Web nhỏ
    // (theo skill optimize-web / tài liệu "Recommended Player settings to optimize your Web build")
    static void Apply()
    {
        if (PlayerSettings.colorSpace != ColorSpace.Linear) PlayerSettings.colorSpace = ColorSpace.Linear;
        PlayerSettings.runInBackground = true;
        // Brotli không kèm bộ giải nén JS: server gửi Content-Encoding: br (server/index.js, cf/worker.js) →
        // trình duyệt tự giải nén và biên dịch WASM ngay trong lúc tải
        PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Brotli;
        PlayerSettings.WebGL.decompressionFallback = false;
        var web = NamedBuildTarget.WebGL;
        PlayerSettings.SetManagedStrippingLevel(web, ManagedStrippingLevel.High);
        PlayerSettings.SetIl2CppCodeGeneration(web, Il2CppCodeGeneration.OptimizeSize);
        PlayerSettings.stripUnusedMeshComponents = true;
        PlayerSettings.WebGL.wasm2023 = true; // ngoại lệ WASM gốc, rẻ hơn; Explicitly Thrown giữ nguyên vì code có try/catch
        UnityEditor.WebGL.UserBuildSettings.codeOptimization = UnityEditor.WebGL.WasmCodeOptimization.DiskSizeLTO; // lưu ở Library/ (theo máy)
        PlayerSettings.WebGL.template = "PROJECT:Citadels"; // Assets/WebGLTemplates/Citadels: canvas phủ cả màn, nền tối
        PlayerSettings.productName = "Citadels";
        PlayerSettings.SplashScreen.show = false; // Unity 6 cho tắt màn "Made with Unity" ở bản Personal
        // Vật liệu gốc cho khối 3D: nằm trong Resources nên shader Standard luôn được đưa vào bản build
        // (vật liệu mặc định của CreatePrimitive bị cắt khi build WebGL → hiện màu hồng)
        const string mat = "Assets/Resources/Base.mat";
        if (!File.Exists(mat)) AssetDatabase.CreateAsset(new Material(Shader.Find("Standard")), mat);
        AssetDatabase.SaveAssets(); // không lưu thì thiết lập chỉ nằm trong bộ nhớ Editor, không vào ProjectSettings.asset
    }

    [MenuItem("Citadels/Build WebGL → public")]
    public static void Build() => Build(true);

    // Build nhanh khi đang làm: bỏ LTO (link nhanh hơn nhiều, WASM to hơn chút) — bản phát hành dùng Build()
    [MenuItem("Citadels/Build WebGL nhanh (không LTO)")]
    public static void BuildFast() => Build(false);

    static void Build(bool lto)
    {
        Apply(); // chạy -batchmode thì delayCall có thể chưa kịp chạy
        if (!lto) UnityEditor.WebGL.UserBuildSettings.codeOptimization = UnityEditor.WebGL.WasmCodeOptimization.DiskSize;
        const string scene = "Assets/Main.unity";
        if (!File.Exists(scene))
        {
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            EditorSceneManager.SaveScene(EditorSceneManager.NewScene(NewSceneSetup.EmptyScene), scene);
        }
        var output = Path.GetFullPath(Path.Combine(Application.dataPath, "../../public"));
        var report = BuildPipeline.BuildPlayer(new[] { scene }, output, BuildTarget.WebGL, BuildOptions.None);
        Debug.Log($"Build {report.summary.result} → {output} — chạy npm start rồi mở http://localhost:3000/");
        if (Application.isBatchMode && report.summary.result != UnityEditor.Build.Reporting.BuildResult.Succeeded) EditorApplication.Exit(1);
    }
}
