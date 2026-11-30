using System.Linq;
using UnityEditor;
using UnityEditor.PackageManager;
using UnityEditor.PackageManager.Requests;
using UnityEngine;

// Instala os pacotes base do projeto (URP + XR para Quest via OpenXR).
// Uso: menu Gemeo Digital > Setup > Instalar pacotes XR
// ou CLI: Unity.exe -batchmode -projectPath . -executeMethod ProjectSetup.InstallPackagesBatch
public static class ProjectSetup
{
    static readonly string[] Packages =
    {
        "com.unity.render-pipelines.universal",
        "com.unity.ugui",
        "com.unity.inputsystem",
        "com.unity.xr.management",
        "com.unity.xr.openxr",
        "com.unity.xr.interaction.toolkit",
        "com.unity.xr.arfoundation",
        "com.unity.xr.meta-openxr",
    };

    static AddAndRemoveRequest _request;
    static bool _exitWhenDone;

    [MenuItem("Gemeo Digital/Setup/Instalar pacotes XR")]
    public static void InstallPackages()
    {
        _request = Client.AddAndRemove(Packages, null);
        EditorApplication.update += Poll;
        Debug.Log("[ProjectSetup] Instalando: " + string.Join(", ", Packages));
    }

    public static void InstallPackagesBatch()
    {
        _exitWhenDone = true;
        InstallPackages();
    }

    static void Poll()
    {
        if (!_request.IsCompleted) return;
        EditorApplication.update -= Poll;

        if (_request.Status == StatusCode.Success)
        {
            foreach (var p in _request.Result.Where(p => Packages.Contains(p.name)))
                Debug.Log($"[ProjectSetup] OK {p.name}@{p.version}");
        }
        else
        {
            Debug.LogError("[ProjectSetup] Falhou: " + _request.Error?.message);
        }

        if (_exitWhenDone)
            EditorApplication.Exit(_request.Status == StatusCode.Success ? 0 : 1);
    }
}
