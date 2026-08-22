using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

public class BuildEditor : EditorWindow
{
    private enum BuildGameMode
    {
        Arena = 0,
        Training = 1
    }

    private BuildGameMode gameMode;
    private int clientAmount = 1;
    private bool isDevelopmentBuild;

    [MenuItem("Build/Build")]
    public static void ShowWindow()
    {
        EditorWindow.GetWindow<BuildEditor>("Build");
    }


    private void OnGUI()
    {

        GUILayout.Label("Build Settings");
        EditorGUILayout.Space();
        isDevelopmentBuild = GUILayout.Toggle(isDevelopmentBuild, "Is Development Build");

        if (GUILayout.Button("Build Server"))
        {
            BuildServer();
        }

        if (GUILayout.Button("Build Client"))
        {
            BuildClient();
        }

        EditorGUILayout.Space(30);
        gameMode = (BuildGameMode)EditorGUILayout.EnumPopup("Gamemode", gameMode);
        if (GUILayout.Button("Run Server"))
        {
            StartServer();
        }

        if (GUILayout.Button("Run Client"))
        {
            StartClient();
        }

        EditorGUILayout.Space(30);
        clientAmount = EditorGUILayout.IntField("# of Clients", clientAmount);
        if (GUILayout.Button($"Build & Run All (Server + {clientAmount} Clients)"))
        {
            BuildAndRunAll();
        }
    }

    private void BuildAndRunAll()
    {
        BuildServer();
        StartServer();

        BuildClient();
        for (int i = 0; i < clientAmount; i++)
        {
            StartClient();
        }
    }

    private void StartServer()
    {
        // Look for any .exe inside the Server folder
        string serverFolder = Path.Combine(Directory.GetCurrentDirectory(), "Server");
        string serverExe = Path.Combine(serverFolder, "DungeonKeeperServer.exe");

        UnityEngine.Debug.Log("Starting server: " + serverExe);

        Process process = new Process();
        process.StartInfo.FileName = serverExe;
        process.StartInfo.Arguments = "-batchmode -nographics -gameMode " + (int)gameMode;
        process.StartInfo.UseShellExecute = true;
        process.Start();
    }

    private void StartClient()
    {
        // Look for the client .exe inside the Build folder
        string buildFolder = Path.Combine(Directory.GetCurrentDirectory(), "Build");
        string clientExe = Path.Combine(buildFolder, "DungeonKeeper.exe");

        UnityEngine.Debug.Log("Starting client: " + clientExe);

        Process process = new Process();
        process.StartInfo.FileName = clientExe;
        process.StartInfo.UseShellExecute = true;
        process.Start();
    }

    private void BuildClient()
    {
        string outputPath = "Build/DungeonKeeper.exe";
        Build(BuildTarget.StandaloneWindows64, StandaloneBuildSubtarget.Player, outputPath, isDevelopmentBuild);
    }

    private void BuildServer()
    {
        string outputPath = "Server/DungeonKeeperServer.exe";
        Build(BuildTarget.StandaloneWindows64, StandaloneBuildSubtarget.Server, outputPath, isDevelopmentBuild);
    }

    private void Build(BuildTarget target, StandaloneBuildSubtarget subTarget, string outputPath, bool development)
    {
        BuildPlayerOptions buildPlayerOptions = new BuildPlayerOptions();
        string scenePath = Path.Combine("Assets", "Scenes");
        string[] scenes = new[]
        {
            "StartScene.unity",
            "Arena.unity",
            "Training Area.unity"
        };
        buildPlayerOptions.scenes = scenes.ToList().Select(x => Path.Combine(scenePath, x)).ToArray();
        buildPlayerOptions.locationPathName = outputPath;
        buildPlayerOptions.target = target;
        UnityEngine.Debug.Log("Current Build Sub Target: " + subTarget + " (" + (int)subTarget + ")");
        buildPlayerOptions.subtarget = (int)subTarget;
        if (development)
            buildPlayerOptions.options = BuildOptions.Development;

        EditorUserBuildSettings.standaloneBuildSubtarget = subTarget;
        BuildReport report = BuildPipeline.BuildPlayer(buildPlayerOptions);
        BuildSummary summary = report.summary;

        UnityEngine.Debug.Log("[Build]: Output Path " + outputPath);
        if (summary.result == BuildResult.Succeeded)
        {
            UnityEngine.Debug.Log("Build succeeded: " + summary.totalSize + " bytes");
        }

        if (summary.result == BuildResult.Failed)
        {
            UnityEngine.Debug.Log("Build failed [" + summary.platform + "]");
        }
    }
}