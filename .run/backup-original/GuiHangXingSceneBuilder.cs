using System;
using System.Collections.Generic;
using System.IO;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// 生成“桂航星”可玩原型场景：
/// 完整两级火箭、发射场、程序化天空、目标 HUD、任务简报、触控按钮和结算界面。
///
/// 首次打开工程会自动生成；也可以执行：
/// Tools > GuiHangXing > Rebuild Playable Scene
/// 或在命令行调用 GuiHangXingSceneBuilder.RebuildFromCommandLine。
/// </summary>
[InitializeOnLoad]
public static class GuiHangXingSceneBuilder
{
    private const string ScenePath = "Assets/Scenes/GuiHangXingPrototype.unity";
    private const string ScenesFolder = "Assets/Scenes";
    private const string MaterialsFolder = "Assets/Materials";
    private const string TmpImportAttemptKey = "GuiHangXing.TmpEssentialsImportAttempted";

    static GuiHangXingSceneBuilder()
    {
        EditorApplication.delayCall += AutoBuildIfNeeded;
    }

    [MenuItem("Tools/GuiHangXing/Rebuild Playable Scene", false, 10)]
    private static void RebuildPlayableSceneMenu()
    {
        RebuildScene(true);
    }

    [MenuItem("Tools/GuiHangXing/Open Playable Scene", false, 11)]
    private static void OpenPlayableSceneMenu()
    {
        if (AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath) == null)
        {
            EditorUtility.DisplayDialog(
                "GuiHangXing",
                "原型场景还没有生成。\n请先执行 Tools > GuiHangXing > Rebuild Playable Scene。",
                "OK");
            return;
        }

        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
    }

    public static void RebuildFromCommandLine()
    {
        bool success = RebuildScene(false);
        EditorApplication.Exit(success ? 0 : 1);
    }

    private static void AutoBuildIfNeeded()
    {
        if (Application.isBatchMode) return;
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;

        if (EditorApplication.isCompiling || EditorApplication.isUpdating)
        {
            EditorApplication.delayCall += AutoBuildIfNeeded;
            return;
        }

        if (AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath) != null) return;
        RebuildScene(false);
    }

    private static bool RebuildScene(bool fromMenu)
    {
        if (EditorApplication.isCompiling || EditorApplication.isUpdating)
        {
            if (fromMenu) EditorApplication.delayCall += RebuildPlayableSceneMenu;
            else EditorApplication.delayCall += AutoBuildIfNeeded;
            return false;
        }

        if (fromMenu && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return false;

        TMP_FontAsset chineseFont = LoadOrCreateChineseFont();
        if (chineseFont == null)
        {
            Debug.LogError("GuiHangXing: 中文字体资产不可用，场景生成中止。");
            return false;
        }

        Debug.Log("GuiHangXing: 场景字体 = " + chineseFont.name + "，路径 = " + AssetDatabase.GetAssetPath(chineseFont));

        GuiHangXingBuildUtility.EnsureFolder(ScenesFolder);
        GuiHangXingBuildUtility.EnsureFolder(MaterialsFolder);

        Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        RenderSettings.ambientLight = new Color(0.24f, 0.28f, 0.34f);
        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;

        Material skyMaterial;
        GameObject starfield;
        ParticleSystem starParticles;
        BuildSky(out skyMaterial, out starfield, out starParticles);

        Light sun = CreateSun();

        // 发射场。
        GameObject launchSiteRoot = BuildLaunchSite();

        // 完整火箭模型。
        GuiHangXingRocketBuilder.Result rocketResult = GuiHangXingRocketBuilder.Build(new Vector3(0f, 1.35f, 0f));

        // 相机。
        Camera camera = CreateCamera(rocketResult.root.transform);

        // 管理器和输入。
        GameObject managerObject = new GameObject("Game Manager");
        GameManager gameManager = managerObject.AddComponent<GameManager>();
        PrototypeInput prototypeInput = managerObject.AddComponent<PrototypeInput>();
        LaunchEnvironmentController environment = managerObject.AddComponent<LaunchEnvironmentController>();

        SerializedObject gameManagerData = new SerializedObject(gameManager);
        gameManagerData.FindProperty("rocket").objectReferenceValue = rocketResult.controller;
        gameManagerData.FindProperty("maxSafePitchAngle").floatValue = 30f;
        gameManagerData.ApplyModifiedPropertiesWithoutUndo();

        // 触屏压杆更易操作：15°/s 大约 2 秒压到 30°，松开后保持角度。
        SerializedObject rocketData = new SerializedObject(rocketResult.controller);
        rocketData.FindProperty("pitchRate").floatValue = 15f;
        rocketData.FindProperty("maxPitchAngle").floatValue = 85f;
        rocketData.FindProperty("gravityTurnAssist").boolValue = true;
        rocketData.FindProperty("assistTurnRate").floatValue = 12f;
        rocketData.FindProperty("dragCoefficient").floatValue = 0.8f;
        // 2.5D 航程速度很快，收紧箭体与相机的跟随，避免火箭飞出画面。
        rocketData.FindProperty("positionSmoothing").floatValue = 20f;
        rocketData.ApplyModifiedPropertiesWithoutUndo();

        SerializedObject inputData = new SerializedObject(prototypeInput);
        inputData.FindProperty("gameManager").objectReferenceValue = gameManager;
        inputData.FindProperty("rocket").objectReferenceValue = rocketResult.controller;
        inputData.FindProperty("autoStartCountdown").boolValue = false;
        inputData.ApplyModifiedPropertiesWithoutUndo();

        SerializedObject environmentData = new SerializedObject(environment);
        environmentData.FindProperty("rocket").objectReferenceValue = rocketResult.controller;
        environmentData.FindProperty("skyMaterial").objectReferenceValue = skyMaterial;
        environmentData.FindProperty("starfield").objectReferenceValue = starfield;
        environmentData.FindProperty("starParticles").objectReferenceValue = starParticles;
        environmentData.FindProperty("launchSiteRoot").objectReferenceValue = launchSiteRoot;
        environmentData.ApplyModifiedPropertiesWithoutUndo();

        // UI。
        GuiHangXingUIBuilder.Result uiResult = GuiHangXingUIBuilder.Build(
            chineseFont,
            rocketResult.controller,
            gameManager,
            prototypeInput);

        // 相机跟随参数；相机放在火箭右后方，让发射塔和箭体同时入画。
        PrototypeCameraFollow cameraFollow = camera.GetComponent<PrototypeCameraFollow>();
        SerializedObject cameraData = new SerializedObject(cameraFollow);
        cameraData.FindProperty("target").objectReferenceValue = rocketResult.root.transform;
        cameraData.FindProperty("offset").vector3Value = new Vector3(-2.5f, 3.0f, -17.5f);
        cameraData.FindProperty("followSmoothing").floatValue = 40f;
        cameraData.ApplyModifiedPropertiesWithoutUndo();

        if (sun != null && RenderSettings.sun != sun) RenderSettings.sun = sun;

        bool saved = EditorSceneManager.SaveScene(scene, ScenePath);
        if (!saved)
        {
            Debug.LogError("GuiHangXing: 场景保存失败：" + ScenePath);
            return false;
        }

        AddSceneToBuildSettings(ScenePath);
        AssetDatabase.SaveAssets();

        Selection.activeGameObject = rocketResult.root;
        Debug.Log(
            "GuiHangXing: 可玩原型场景已生成 -> " + ScenePath + "\n" +
            "完整火箭模型、任务简报、目标进度、触控按钮和结算界面已就位。");

        if (fromMenu)
        {
            EditorUtility.DisplayDialog(
                "GuiHangXing",
                "可玩原型场景已生成并打开：\n" + ScenePath + "\n\n点击 Play 运行。",
                "开始");
        }

        return true;
    }

    private static TMP_FontAsset LoadOrCreateChineseFont()
    {
        TMP_FontAsset font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(GuiHangXingFontBuilder.FontAssetPath);
        if (font != null) return font;

        // 兼容全新工程：先尝试导入 TMP Essential Resources，再生成中文 SDF 字体。
        if (AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(GuiHangXingFontBuilder.FontAssetPath) == null &&
            SessionState.GetBool(TmpImportAttemptKey, false) == false)
        {
            SessionState.SetBool(TmpImportAttemptKey, true);
            try
            {
                TMP_PackageResourceImporter.ImportResources(true, false, false);
            }
            catch (Exception exception)
            {
                Debug.LogError("GuiHangXing: 自动导入 TMP 基础资源失败：" + exception.Message);
            }
        }

        return GuiHangXingFontBuilder.BuildFontAsset();
    }

    private static Material CreateSkyMaterial()
    {
        Shader skyShader = Shader.Find("Skybox/Procedural");
        if (skyShader == null) return null;

        string path = MaterialsFolder + "/LaunchSky.mat";
        Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material == null)
        {
            material = new Material(skyShader);
            material.name = "LaunchSky";
            AssetDatabase.CreateAsset(material, path);
        }

        material.SetFloat("_AtmosphereThickness", 0.92f);
        material.SetColor("_SkyTint", new Color(0.30f, 0.48f, 0.72f));
        material.SetColor("_GroundColor", new Color(0.16f, 0.16f, 0.16f));
        material.SetFloat("_Exposure", 1.05f);
        material.SetFloat("_SunSize", 0.03f);
        material.SetFloat("_SunSizeConvergence", 4.5f);
        EditorUtility.SetDirty(material);
        return material;
    }

    private static void BuildSky(out Material skyMaterial, out GameObject starfield, out ParticleSystem starParticles)
    {
        skyMaterial = CreateSkyMaterial();
        if (skyMaterial != null) RenderSettings.skybox = skyMaterial;
        RenderSettings.fog = false;

        // 星空粒子：高空才显示，由 LaunchEnvironmentController 控制。
        starfield = new GameObject("Starfield");
        starfield.transform.position = Vector3.zero;

        Texture2D softCircle = GuiHangXingBuildUtility.CreateSoftCircleTexture();
        Material starMaterial = GuiHangXingBuildUtility.CreateParticleMaterial(
            "StarfieldMaterial", "Legacy Shaders/Particles/Additive",
            new Color(0.8f, 0.88f, 1f, 0.85f), softCircle);

        starParticles = starfield.AddComponent<ParticleSystem>();
        starParticles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        ParticleSystem.MainModule main = starParticles.main;
        main.duration = 1f;
        main.loop = false;
        main.playOnAwake = false;
        main.startLifetime = 100000f;
        main.startSpeed = 0f;
        main.startSize = new ParticleSystem.MinMaxCurve(2f, 5f);
        main.startColor = new Color(0.8f, 0.9f, 1f, 0.9f);
        main.maxParticles = 650;
        main.simulationSpace = ParticleSystemSimulationSpace.World;

        ParticleSystem.EmissionModule emission = starParticles.emission;
        emission.rateOverTime = 0f;
        emission.SetBursts(new[] { new ParticleSystem.Burst(0f, 600) });

        ParticleSystem.ShapeModule shape = starParticles.shape;
        shape.enabled = true;
        shape.shapeType = ParticleSystemShapeType.Sphere;
        shape.radius = 650f;
        shape.radiusThickness = 1f;

        ParticleSystem.ColorOverLifetimeModule color = starParticles.colorOverLifetime;
        color.enabled = false;

        ParticleSystemRenderer renderer = starfield.GetComponent<ParticleSystemRenderer>();
        renderer.renderMode = ParticleSystemRenderMode.Billboard;
        renderer.sharedMaterial = starMaterial;
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        renderer.receiveShadows = false;

        starfield.SetActive(false);
    }

    private static Light CreateSun()
    {
        GameObject lightObject = new GameObject("Sun");
        Light sun = lightObject.AddComponent<Light>();
        sun.type = LightType.Directional;
        sun.color = new Color(1f, 0.96f, 0.88f);
        sun.intensity = 1.05f;
        sun.shadows = LightShadows.Soft;
        sun.shadowStrength = 0.72f;
        lightObject.transform.rotation = Quaternion.Euler(46f, -38f, 0f);
        RenderSettings.sun = sun;
        return sun;
    }

    private static GameObject BuildLaunchSite()
    {
        Material groundMaterial = GuiHangXingBuildUtility.CreateStandardMaterial(
            "LaunchGround", new Color(0.12f, 0.15f, 0.12f), 0f, 0.15f);
        Material tarmacMaterial = GuiHangXingBuildUtility.CreateStandardMaterial(
            "Tarmac", new Color(0.22f, 0.23f, 0.23f), 0f, 0.2f);
        Material concreteMaterial = GuiHangXingBuildUtility.CreateStandardMaterial(
            "LaunchConcrete", new Color(0.42f, 0.41f, 0.38f), 0f, 0.22f);
        Material towerMaterial = GuiHangXingBuildUtility.CreateStandardMaterial(
            "TowerSteel", new Color(0.24f, 0.26f, 0.29f), 0.75f, 0.5f);
        Material warningMaterial = GuiHangXingBuildUtility.CreateEmissiveMaterial(
            "PadWarningYellow", new Color(0.95f, 0.65f, 0.08f));
        Material tankMaterial = GuiHangXingBuildUtility.CreateStandardMaterial(
            "FuelTankWhite", new Color(0.78f, 0.79f, 0.77f), 0.25f, 0.45f);
        Material tankBandMaterial = GuiHangXingBuildUtility.CreateStandardMaterial(
            "FuelTankBand", new Color(0.55f, 0.12f, 0.08f), 0.2f, 0.4f);
        Material lampMaterial = GuiHangXingBuildUtility.CreateEmissiveMaterial(
            "FloodLamp", new Color(1f, 0.92f, 0.72f));
        Material darkMaterial = GuiHangXingBuildUtility.CreateStandardMaterial(
            "SiteDark", new Color(0.08f, 0.09f, 0.1f), 0.4f, 0.3f);

        // 地面与停机坪。
        GuiHangXingBuildUtility.CreatePrimitive(
            PrimitiveType.Plane, "Ground", null,
            new Vector3(0f, 0f, 0f), new Vector3(30f, 1f, 30f),
            Quaternion.identity, groundMaterial);

        GuiHangXingBuildUtility.CreatePrimitive(
            PrimitiveType.Cube, "Tarmac", null,
            new Vector3(0f, 0.035f, 0f), new Vector3(23f, 0.07f, 23f),
            Quaternion.identity, tarmacMaterial);

        GuiHangXingBuildUtility.CreatePrimitive(
            PrimitiveType.Cube, "Launch Pad", null,
            new Vector3(0f, 0.35f, 0f), new Vector3(7.5f, 0.7f, 7.5f),
            Quaternion.identity, concreteMaterial);

        // 发射台四角警示色块。
        for (int i = 0; i < 4; i++)
        {
            float x = (i % 2 == 0) ? -3.3f : 3.3f;
            float z = (i < 2) ? -3.3f : 3.3f;
            GuiHangXingBuildUtility.CreatePrimitive(
                PrimitiveType.Cube, "Pad Marker " + i, null,
                new Vector3(x, 0.72f, z), new Vector3(0.9f, 0.05f, 0.9f),
                Quaternion.identity, warningMaterial);
        }

        BuildServiceTower(towerMaterial, warningMaterial);
        BuildFuelTanks(tankMaterial, tankBandMaterial, concreteMaterial);
        BuildFloodLights(lampMaterial, darkMaterial);

        // 把所有发射场对象收进一个根节点，升空后由环境控制器整体隐藏，
        // 避免在高空仍看到巨大的灰色地面平面。
        GameObject siteRoot = new GameObject("Launch Site");
        GameObject[] sceneRoots = SceneManager.GetActiveScene().GetRootGameObjects();
        for (int i = 0; i < sceneRoots.Length; i++)
        {
            GameObject root = sceneRoots[i];
            if (root == siteRoot) continue;
            if (root.name == "Starfield" || root.name == "Sun") continue;
            root.transform.SetParent(siteRoot.transform, true);
        }

        return siteRoot;
    }

    private static void BuildServiceTower(Material steelMaterial, Material warningMaterial)
    {
        Transform towerRoot = new GameObject("Service Tower").transform;
        float centerX = -5.8f;
        float centerZ = 0f;
        float[] levels = { 1.2f, 2.6f, 4.0f, 5.4f, 6.8f, 8.2f, 9.6f, 11.0f };

        for (int i = 0; i < 4; i++)
        {
            float x = centerX + ((i % 2 == 0) ? -0.42f : 0.42f);
            float z = centerZ + ((i < 2) ? -0.42f : 0.42f);
            GuiHangXingBuildUtility.CreatePrimitive(
                PrimitiveType.Cube, "Tower Column " + i, towerRoot,
                new Vector3(x, 5.9f, z), new Vector3(0.16f, 11.8f, 0.16f),
                Quaternion.identity, steelMaterial);
        }

        for (int i = 0; i < levels.Length; i++)
        {
            float y = levels[i];
            GuiHangXingBuildUtility.CreatePrimitive(
                PrimitiveType.Cube, "Tower Beam X " + i, towerRoot,
                new Vector3(centerX, y, centerZ - 0.42f), new Vector3(1.0f, 0.11f, 0.11f),
                Quaternion.identity, steelMaterial);
            GuiHangXingBuildUtility.CreatePrimitive(
                PrimitiveType.Cube, "Tower Beam X " + i + "b", towerRoot,
                new Vector3(centerX, y, centerZ + 0.42f), new Vector3(1.0f, 0.11f, 0.11f),
                Quaternion.identity, steelMaterial);
            GuiHangXingBuildUtility.CreatePrimitive(
                PrimitiveType.Cube, "Tower Beam Z " + i, towerRoot,
                new Vector3(centerX - 0.42f, y, centerZ), new Vector3(0.11f, 0.11f, 1.0f),
                Quaternion.identity, steelMaterial);
            GuiHangXingBuildUtility.CreatePrimitive(
                PrimitiveType.Cube, "Tower Beam Z " + i + "b", towerRoot,
                new Vector3(centerX + 0.42f, y, centerZ), new Vector3(0.11f, 0.11f, 1.0f),
                Quaternion.identity, steelMaterial);
        }

        // 两道伸向箭体的勤务臂，停在箭体安全距离以外，避免挡住火箭主体。
        GuiHangXingBuildUtility.CreatePrimitive(
            PrimitiveType.Cube, "Service Arm Lower", towerRoot,
            new Vector3(-3.65f, 4.15f, 0f), new Vector3(4.2f, 0.18f, 0.28f),
            Quaternion.identity, warningMaterial);
        GuiHangXingBuildUtility.CreatePrimitive(
            PrimitiveType.Cube, "Service Arm Upper", towerRoot,
            new Vector3(-3.65f, 6.45f, 0f), new Vector3(4.2f, 0.14f, 0.22f),
            Quaternion.identity, steelMaterial);

        // 塔顶吊臂。
        GuiHangXingBuildUtility.CreatePrimitive(
            PrimitiveType.Cube, "Crane Arm", towerRoot,
            new Vector3(-4.6f, 11.25f, 0f), new Vector3(3.0f, 0.16f, 0.2f),
            Quaternion.identity, warningMaterial);
    }

    private static void BuildFuelTanks(Material tankMaterial, Material bandMaterial, Material baseMaterial)
    {
        Transform tanksRoot = new GameObject("Fuel Farm").transform;

        GuiHangXingBuildUtility.CreatePrimitive(
            PrimitiveType.Cylinder, "LOX Tank", tanksRoot,
            new Vector3(7.2f, 2.1f, -2.5f), new Vector3(1.25f, 2.1f, 1.25f),
            Quaternion.identity, tankMaterial);
        GuiHangXingBuildUtility.CreatePrimitive(
            PrimitiveType.Cylinder, "RP-1 Tank", tanksRoot,
            new Vector3(9.4f, 1.7f, -3.6f), new Vector3(1.0f, 1.7f, 1.0f),
            Quaternion.identity, tankMaterial);

        GuiHangXingBuildUtility.CreatePrimitive(
            PrimitiveType.Cylinder, "LOX Tank Band", tanksRoot,
            new Vector3(7.2f, 2.7f, -2.5f), new Vector3(1.27f, 0.04f, 1.27f),
            Quaternion.identity, bandMaterial);
        GuiHangXingBuildUtility.CreatePrimitive(
            PrimitiveType.Cylinder, "RP-1 Tank Band", tanksRoot,
            new Vector3(9.4f, 2.1f, -3.6f), new Vector3(1.02f, 0.04f, 1.02f),
            Quaternion.identity, bandMaterial);

        GuiHangXingBuildUtility.CreatePrimitive(
            PrimitiveType.Cube, "Fuel Farm Base", tanksRoot,
            new Vector3(8.3f, 0.12f, -3.05f), new Vector3(5.0f, 0.24f, 3.5f),
            Quaternion.identity, baseMaterial);
    }

    private static void BuildFloodLights(Material lampMaterial, Material poleMaterial)
    {
        Transform lightsRoot = new GameObject("Flood Lights").transform;

        Vector3[] positions =
        {
            new Vector3(-7.5f, 0f, -6.5f),
            new Vector3(7.5f, 0f, -6.5f),
            new Vector3(-7.5f, 0f, 6.5f),
            new Vector3(7.5f, 0f, 6.5f)
        };

        for (int i = 0; i < positions.Length; i++)
        {
            Vector3 position = positions[i];
            GuiHangXingBuildUtility.CreatePrimitive(
                PrimitiveType.Cylinder, "Flood Pole " + i, lightsRoot,
                position + new Vector3(0f, 2.6f, 0f), new Vector3(0.1f, 2.6f, 0.1f),
                Quaternion.identity, poleMaterial);

            GuiHangXingBuildUtility.CreatePrimitive(
                PrimitiveType.Cube, "Flood Lamp " + i, lightsRoot,
                position + new Vector3(0f, 5.0f, 0f), new Vector3(0.65f, 0.35f, 0.5f),
                Quaternion.Euler(20f, 0f, 0f), lampMaterial);
        }
    }

    private static Camera CreateCamera(Transform rocketTransform)
    {
        GameObject cameraObject = new GameObject("Main Camera");
        cameraObject.tag = "MainCamera";

        Camera camera = cameraObject.AddComponent<Camera>();
        camera.clearFlags = RenderSettings.skybox != null ? CameraClearFlags.Skybox : CameraClearFlags.SolidColor;
        camera.backgroundColor = new Color(0.02f, 0.04f, 0.08f);
        camera.fieldOfView = 50f;
        camera.nearClipPlane = 0.1f;
        camera.farClipPlane = 5000f;
        camera.allowHDR = false;
        camera.allowMSAA = false;

        cameraObject.AddComponent<AudioListener>();
        cameraObject.transform.position = new Vector3(-2.5f, 4.35f, -17.5f);
        cameraObject.transform.rotation = Quaternion.identity;

        PrototypeCameraFollow follow = cameraObject.AddComponent<PrototypeCameraFollow>();
        SerializedObject followData = new SerializedObject(follow);
        followData.FindProperty("target").objectReferenceValue = rocketTransform;
        followData.FindProperty("offset").vector3Value = new Vector3(-2.5f, 3.0f, -17.5f);
        followData.FindProperty("followSmoothing").floatValue = 6f;
        followData.ApplyModifiedPropertiesWithoutUndo();

        return camera;
    }

    private static void AddSceneToBuildSettings(string scenePath)
    {
        List<EditorBuildSettingsScene> scenes = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
        for (int i = 0; i < scenes.Count; i++)
        {
            if (scenes[i].path == scenePath)
            {
                scenes[i].enabled = true;
                EditorBuildSettings.scenes = scenes.ToArray();
                return;
            }
        }

        scenes.Insert(0, new EditorBuildSettingsScene(scenePath, true));
        EditorBuildSettings.scenes = scenes.ToArray();
    }
}
