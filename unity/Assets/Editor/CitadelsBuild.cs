using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Menu Citadels → Build WebGL: tạo scene trống (Client tự dựng mọi thứ lúc chạy) rồi build vào ../public/unity,
// để server Node / Cloudflare phục vụ luôn tại /unity/ — cùng địa chỉ với WebSocket /ws.
// Dòng lệnh: Unity.exe -batchmode -quit -projectPath unity -buildTarget WebGL -executeMethod CitadelsBuild.Build
[InitializeOnLoad]
public static class CitadelsBuild
{
    static CitadelsBuild() => EditorApplication.delayCall += Apply;

    // Project tạo tay nên đặt thiết lập ở đây: màu tuyến tính, chạy nền (tab không focus vẫn nhận tin),
    // nén gzip giải ở trình duyệt (server không cần header Content-Encoding)
    static void Apply()
    {
        if (PlayerSettings.colorSpace != ColorSpace.Linear) PlayerSettings.colorSpace = ColorSpace.Linear;
        PlayerSettings.runInBackground = true;
        PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Gzip;
        PlayerSettings.WebGL.decompressionFallback = true;
    }

    [MenuItem("Citadels/Build WebGL → public/unity")]
    public static void Build()
    {
        Apply(); // chạy -batchmode thì delayCall có thể chưa kịp chạy
        const string scene = "Assets/Main.unity";
        if (!File.Exists(scene))
        {
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            EditorSceneManager.SaveScene(EditorSceneManager.NewScene(NewSceneSetup.EmptyScene), scene);
        }
        var output = Path.GetFullPath(Path.Combine(Application.dataPath, "../../public/unity"));
        var report = BuildPipeline.BuildPlayer(new[] { scene }, output, BuildTarget.WebGL, BuildOptions.None);
        Debug.Log($"Build {report.summary.result} → {output} — chạy npm start rồi mở http://localhost:3000/unity/");
        if (Application.isBatchMode && report.summary.result != UnityEditor.Build.Reporting.BuildResult.Succeeded) EditorApplication.Exit(1);
    }
}
