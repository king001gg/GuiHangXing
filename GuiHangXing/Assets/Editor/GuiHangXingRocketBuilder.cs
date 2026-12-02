using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// 用基础几何体搭出完整的二级运载火箭原型：
/// 芯一级、上面级、整流罩、四个尾翼、两个助推器、发动机喷管、火焰和粒子尾迹。
/// 不加载外部模型，全部资源在工程内生成并复用。
/// </summary>
public static class GuiHangXingRocketBuilder
{
    public sealed class Result
    {
        public GameObject root;
        public RocketController controller;
        public RocketVisualController visualController;
        public RocketBoosterVisuals boosterVisuals;
        public DetachedStage detachedStage;
        public Transform flameRoot;
        public Light engineGlow;
        public ParticleSystem exhaustParticles;
        public ParticleSystem launchDust;
        public ParticleSystem separationSmoke;
    }

    public static Result Build(Vector3 worldPosition)
    {
        Material white = GuiHangXingBuildUtility.CreateStandardMaterial(
            "RocketWhite", new Color(0.94f, 0.93f, 0.89f), 0.15f, 0.55f);
        Material red = GuiHangXingBuildUtility.CreateStandardMaterial(
            "RocketRed", new Color(0.68f, 0.08f, 0.055f), 0.1f, 0.5f);
        Material dark = GuiHangXingBuildUtility.CreateStandardMaterial(
            "RocketDarkMetal", new Color(0.07f, 0.08f, 0.09f), 0.8f, 0.55f);
        Material silver = GuiHangXingBuildUtility.CreateStandardMaterial(
            "RocketSilver", new Color(0.43f, 0.45f, 0.48f), 0.9f, 0.7f);
        Material concrete = GuiHangXingBuildUtility.CreateStandardMaterial(
            "PadConcrete", new Color(0.33f, 0.32f, 0.30f), 0f, 0.15f);

        // 面板线法线 + 材质区分：箭体哑光白、金属件高反射、红色件略塑料。
        Texture2D panelNormal = GuiHangXingProceduralTextures.GetOrCreatePanelNormal();
        if (panelNormal != null)
        {
            ApplyPanelNormal(white, panelNormal, 0.38f, new Vector2(4f, 9f));
            ApplyPanelNormal(red, panelNormal, 0.3f, new Vector2(5f, 8f));
        }
        dark.SetFloat("_Metallic", 0.88f);
        dark.SetFloat("_Glossiness", 0.62f);
        silver.SetFloat("_Metallic", 0.96f);
        silver.SetFloat("_Glossiness", 0.82f);
        red.SetFloat("_Metallic", 0.05f);
        red.SetFloat("_Glossiness", 0.42f);
        white.SetFloat("_Metallic", 0.06f);
        white.SetFloat("_Glossiness", 0.34f);
        EditorUtility.SetDirty(dark);
        EditorUtility.SetDirty(silver);
        EditorUtility.SetDirty(red);
        EditorUtility.SetDirty(white);

        Texture2D softCircle = GuiHangXingBuildUtility.CreateSoftCircleTexture();
        Material flameOuterMaterial = GuiHangXingBuildUtility.CreateParticleMaterial(
            "EngineFlameOuter", "Legacy Shaders/Particles/Additive",
            new Color(1f, 0.42f, 0.08f, 0.9f), softCircle);
        Material flameInnerMaterial = GuiHangXingBuildUtility.CreateParticleMaterial(
            "EngineFlameInner", "Legacy Shaders/Particles/Additive",
            new Color(1f, 0.9f, 0.45f, 1f), softCircle);
        Material smokeMaterial = GuiHangXingBuildUtility.CreateParticleMaterial(
            "ExhaustSmoke", "Legacy Shaders/Particles/Alpha Blended",
            new Color(0.42f, 0.39f, 0.35f, 0.45f), softCircle);
        Material dustMaterial = GuiHangXingBuildUtility.CreateParticleMaterial(
            "LaunchDust", "Legacy Shaders/Particles/Alpha Blended",
            new Color(0.55f, 0.50f, 0.42f, 0.35f), softCircle);
        Material cryoMaterial = GuiHangXingBuildUtility.CreateParticleMaterial(
            "CryogenicVent", "Legacy Shaders/Particles/Alpha Blended",
            new Color(0.86f, 0.92f, 1f, 0.22f), softCircle);

        // P3 程序化细节：熏黑 / 流痕 / 铭牌贴图与材质。
        Material sootMaterial;
        Material plaqueMaterial;
        Material cloudMaterial;
        GuiHangXingProceduralTextures.EnsureWeatheringAssets(
            out sootMaterial, out plaqueMaterial, out cloudMaterial);

        Mesh coneMesh = GuiHangXingBuildUtility.CreateConeMesh("Cone");

        GameObject root = new GameObject("Rocket");
        root.transform.position = worldPosition;

        RocketController controller = root.AddComponent<RocketController>();
        RocketVisualController visual = root.AddComponent<RocketVisualController>();

        GameObject stage1 = GuiHangXingBuildUtility.CreateEmpty("First Stage", root.transform, Vector3.zero);
        DetachedStage detachedStage = stage1.AddComponent<DetachedStage>();

        // 一级芯体。
        GuiHangXingBuildUtility.CreatePrimitive(
            PrimitiveType.Cylinder, "Stage 1 Tank", stage1.transform,
            new Vector3(0f, 2.1f, 0f), new Vector3(1.3f, 1.9f, 1.3f),
            Quaternion.identity, white);
        GuiHangXingBuildUtility.CreatePrimitive(
            PrimitiveType.Cylinder, "Stage 1 Skirt", stage1.transform,
            new Vector3(0f, 0.12f, 0f), new Vector3(1.1f, 0.26f, 1.1f),
            Quaternion.identity, dark);
        GuiHangXingBuildUtility.CreatePrimitive(
            PrimitiveType.Cylinder, "Stage 1 Red Band", stage1.transform,
            new Vector3(0f, 3.55f, 0f), new Vector3(1.34f, 0.035f, 1.34f),
            Quaternion.identity, red);
        GuiHangXingBuildUtility.CreatePrimitive(
            PrimitiveType.Cylinder, "Stage 1 Interstage", stage1.transform,
            new Vector3(0f, 4.0f, 0f), new Vector3(1.18f, 0.1f, 1.18f),
            Quaternion.identity, dark);

        // 一级主发动机喷管。
        GuiHangXingBuildUtility.CreateMeshObject(
            "Main Engine Bell", coneMesh, dark, stage1.transform,
            new Vector3(0f, 0.1f, 0f), new Vector3(0.72f, 0.55f, 0.72f),
            Quaternion.Euler(180f, 0f, 0f));

        // 四个尾翼。
        for (int i = 0; i < 4; i++)
        {
            float angle = i * 90f;
            float radians = angle * Mathf.Deg2Rad;
            Vector3 finPosition = new Vector3(Mathf.Cos(radians) * 0.98f, 0.78f, Mathf.Sin(radians) * 0.98f);
            GameObject fin = GuiHangXingBuildUtility.CreatePrimitive(
                PrimitiveType.Cube, "Stage 1 Fin " + (i + 1), stage1.transform,
                finPosition, new Vector3(0.66f, 0.95f, 0.06f),
                Quaternion.Euler(0f, -angle, 0f), red);
            fin.transform.localPosition = finPosition;
        }

        // 箭体细节：底部熏黑、垂直流痕、GHX-01 铭牌。
        AddWeathering(stage1.transform, sootMaterial, plaqueMaterial);

        // 四个侧助推器分成两组：2 助推构型显示主组，4 助推构型再显示增程组。
        GameObject[] boosters = new GameObject[4];
        boosters[0] = BuildBooster(stage1.transform, -1.0f, 0f, "Booster Left", white, red, dark, coneMesh);
        boosters[1] = BuildBooster(stage1.transform, 1.0f, 0f, "Booster Right", white, red, dark, coneMesh);
        boosters[2] = BuildBooster(stage1.transform, -1.0f, -0.85f, "Booster Outer Left", white, red, dark, coneMesh);
        boosters[3] = BuildBooster(stage1.transform, 1.0f, -0.85f, "Booster Outer Right", white, red, dark, coneMesh);

        // 上面级和整流罩。
        GameObject stage2 = GuiHangXingBuildUtility.CreateEmpty("Upper Stage", root.transform, Vector3.zero);
        GuiHangXingBuildUtility.CreatePrimitive(
            PrimitiveType.Cylinder, "Upper Stage Tank", stage2.transform,
            new Vector3(0f, 4.95f, 0f), new Vector3(1.08f, 0.9f, 1.08f),
            Quaternion.identity, white);
        GuiHangXingBuildUtility.CreatePrimitive(
            PrimitiveType.Cylinder, "Separation Ring", stage2.transform,
            new Vector3(0f, 4.08f, 0f), new Vector3(1.12f, 0.07f, 1.12f),
            Quaternion.identity, silver);
        GuiHangXingBuildUtility.CreatePrimitive(
            PrimitiveType.Cylinder, "Upper Stage Red Band", stage2.transform,
            new Vector3(0f, 5.42f, 0f), new Vector3(1.1f, 0.03f, 1.1f),
            Quaternion.identity, red);
        GuiHangXingBuildUtility.CreateMeshObject(
            "Payload Fairing", coneMesh, white, stage2.transform,
            new Vector3(0f, 5.82f, 0f), new Vector3(1.08f, 1.75f, 1.08f),
            Quaternion.identity);
        GuiHangXingBuildUtility.CreatePrimitive(
            PrimitiveType.Cylinder, "Fairing Ring", stage2.transform,
            new Vector3(0f, 5.84f, 0f), new Vector3(1.1f, 0.025f, 1.1f),
            Quaternion.identity, dark);
        GuiHangXingBuildUtility.CreateMeshObject(
            "Fairing Tip", coneMesh, red, stage2.transform,
            new Vector3(0f, 7.45f, 0f), new Vector3(1.08f, 0.22f, 1.08f),
            Quaternion.identity);

        // 上面级 RCS 姿态喷口。
        for (int i = 0; i < 4; i++)
        {
            float radians = i * Mathf.PI * 0.5f;
            GuiHangXingBuildUtility.CreatePrimitive(
                PrimitiveType.Cube, "RCS Thruster " + (i + 1), stage2.transform,
                new Vector3(Mathf.Cos(radians) * 0.56f, 5.55f, Mathf.Sin(radians) * 0.56f),
                new Vector3(0.12f, 0.12f, 0.2f),
                Quaternion.Euler(0f, -i * 90f, 0f), silver);
        }

        // 发射台固定支架，给完整火箭一个落地支点。
        for (int i = 0; i < 4; i++)
        {
            float radians = (45f + i * 90f) * Mathf.Deg2Rad;
            GuiHangXingBuildUtility.CreatePrimitive(
                PrimitiveType.Cube, "Pad Clamp " + (i + 1), stage1.transform,
                new Vector3(Mathf.Cos(radians) * 0.95f, 0.12f, Mathf.Sin(radians) * 0.95f),
                new Vector3(0.2f, 0.16f, 0.35f),
                Quaternion.Euler(0f, -45f - i * 90f, 0f), concrete);
        }

        // 火焰模型：外焰 + 内焰。
        GameObject flameRoot = GuiHangXingBuildUtility.CreateEmpty("Engine Flames", root.transform, new Vector3(0f, 0.15f, 0f));
        GuiHangXingBuildUtility.CreateMeshObject(
            "Flame Outer", coneMesh, flameOuterMaterial, flameRoot.transform,
            Vector3.zero, new Vector3(0.9f, 1.2f, 0.9f), Quaternion.Euler(180f, 0f, 0f));
        GuiHangXingBuildUtility.CreateMeshObject(
            "Flame Inner", coneMesh, flameInnerMaterial, flameRoot.transform,
            new Vector3(0f, 0.04f, 0f), new Vector3(0.5f, 0.85f, 0.5f), Quaternion.Euler(180f, 0f, 0f));
        flameRoot.gameObject.SetActive(false);

        // 发动机点光，提升点火时的画面层次。
        GameObject glowObject = new GameObject("Engine Glow");
        glowObject.transform.SetParent(root.transform, false);
        glowObject.transform.localPosition = new Vector3(0f, 0.3f, 0f);
        Light engineGlow = glowObject.AddComponent<Light>();
        engineGlow.type = LightType.Point;
        engineGlow.color = new Color(1f, 0.45f, 0.15f);
        engineGlow.range = 9f;
        engineGlow.intensity = 0f;
        engineGlow.shadows = LightShadows.None;
        engineGlow.enabled = false;

        ParticleSystem exhaust = CreateExhaustParticles(root.transform, smokeMaterial);
        ParticleSystem separationSmoke = CreateSeparationSmoke(root.transform, smokeMaterial);
        ParticleSystem launchDust = CreateLaunchDust(dustMaterial);
        CreateCryoVent(root.transform, cryoMaterial);

        // 绑定视觉控制器引用。
        SerializedObject visualData = new SerializedObject(visual);
        visualData.FindProperty("rocket").objectReferenceValue = controller;
        visualData.FindProperty("detachedStage").objectReferenceValue = detachedStage;
        visualData.FindProperty("flameRoot").objectReferenceValue = flameRoot.transform;
        visualData.FindProperty("engineGlow").objectReferenceValue = engineGlow;
        visualData.FindProperty("exhaustParticles").objectReferenceValue = exhaust;
        visualData.FindProperty("launchDust").objectReferenceValue = launchDust;
        visualData.FindProperty("separationSmoke").objectReferenceValue = separationSmoke;
        visualData.ApplyModifiedPropertiesWithoutUndo();

        RocketBoosterVisuals boosterVisuals = root.AddComponent<RocketBoosterVisuals>();
        SerializedObject boosterData = new SerializedObject(boosterVisuals);
        SerializedProperty boosterArray = boosterData.FindProperty("boosters");
        boosterArray.arraySize = boosters.Length;
        for (int i = 0; i < boosters.Length; i++)
        {
            boosterArray.GetArrayElementAtIndex(i).objectReferenceValue = boosters[i];
        }
        boosterData.ApplyModifiedPropertiesWithoutUndo();

        Result result = new Result();
        result.root = root;
        result.controller = controller;
        result.visualController = visual;
        result.boosterVisuals = boosterVisuals;
        result.detachedStage = detachedStage;
        result.flameRoot = flameRoot.transform;
        result.engineGlow = engineGlow;
        result.exhaustParticles = exhaust;
        result.launchDust = launchDust;
        result.separationSmoke = separationSmoke;
        return result;
    }

    private static void ApplyPanelNormal(Material material, Texture2D normalMap, float scale, Vector2 tiling)
    {
        if (material == null || normalMap == null) return;
        material.EnableKeyword("_NORMALMAP");
        material.SetTexture("_BumpMap", normalMap);
        material.SetFloat("_BumpScale", scale);
        material.SetTextureScale("_BumpMap", tiling);
        EditorUtility.SetDirty(material);
    }

    private static void AddHardwareDetail(Transform parent, Material dark, Material silver, Material red)
    {
        // 底部四根推进剂管线。
        for (int i = 0; i < 4; i++)
        {
            float radians = (45f + i * 90f) * Mathf.Deg2Rad;
            Vector3 position = new Vector3(Mathf.Cos(radians) * 0.74f, 0.92f, Mathf.Sin(radians) * 0.74f);
            GuiHangXingBuildUtility.CreatePrimitive(
                PrimitiveType.Cylinder, "Feed Line " + (i + 1), parent,
                position, new Vector3(0.035f, 0.8f, 0.035f),
                Quaternion.identity, i % 2 == 0 ? silver : dark);
        }

        // 环向加强筋 / 接缝。
        GuiHangXingBuildUtility.CreatePrimitive(
            PrimitiveType.Cylinder, "Body Rib A", parent,
            new Vector3(0f, 2.35f, 0f), new Vector3(1.345f, 0.022f, 1.345f),
            Quaternion.identity, dark);
        GuiHangXingBuildUtility.CreatePrimitive(
            PrimitiveType.Cylinder, "Body Rib B", parent,
            new Vector3(0f, 3.1f, 0f), new Vector3(1.34f, 0.018f, 1.34f),
            Quaternion.identity, dark);

        // 箭体侧壁的小检修口 / 阀门盒。
        for (int i = 0; i < 6; i++)
        {
            float radians = (i * 60f) * Mathf.Deg2Rad;
            float height = 1.45f + (i % 3) * 0.72f;
            Vector3 position = new Vector3(Mathf.Cos(radians) * 0.655f, height, Mathf.Sin(radians) * 0.655f);
            GuiHangXingBuildUtility.CreatePrimitive(
                PrimitiveType.Cube, "Greeble Box " + (i + 1), parent,
                position, new Vector3(0.16f, 0.12f, 0.07f),
                Quaternion.Euler(0f, -i * 60f, 0f), i % 3 == 0 ? silver : dark);
        }

        // 底部红色警示条。
        for (int i = 0; i < 2; i++)
        {
            GuiHangXingBuildUtility.CreatePrimitive(
                PrimitiveType.Cube, "Warning Stripe " + (i + 1), parent,
                new Vector3(Mathf.Cos(i * Mathf.PI) * 0.67f, 1.1f + i * 0.22f, Mathf.Sin(i * Mathf.PI) * 0.67f),
                new Vector3(0.18f, 0.06f, 0.02f),
                Quaternion.Euler(0f, -i * 180f, 0f), red);
        }
    }

    private static void CreateCryoVent(Transform parent, Material material)
    {
        GameObject ventObject = new GameObject("Cryogenic Vent");
        ventObject.transform.SetParent(parent, false);
        ventObject.transform.localPosition = new Vector3(0f, 0.35f, 0f);

        ParticleSystem particles = ventObject.AddComponent<ParticleSystem>();
        ParticleSystem.MainModule main = particles.main;
        main.startLifetime = new ParticleSystem.MinMaxCurve(3.5f, 5.5f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.18f, 0.42f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.45f, 0.9f);
        main.startColor = new Color(0.82f, 0.90f, 1f, 0.20f);
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = 80;
        main.gravityModifier = -0.025f;
        main.playOnAwake = true;

        ParticleSystem.EmissionModule emission = particles.emission;
        emission.rateOverTime = 12f;

        ParticleSystem.ShapeModule shape = particles.shape;
        shape.shapeType = ParticleSystemShapeType.Sphere;
        shape.radius = 0.72f;

        ParticleSystem.VelocityOverLifetimeModule velocity = particles.velocityOverLifetime;
        velocity.enabled = true;
        velocity.y = new ParticleSystem.MinMaxCurve(-0.06f);

        ParticleSystem.SizeOverLifetimeModule size = particles.sizeOverLifetime;
        size.enabled = true;
        size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 0.5f, 1f, 1.7f));

        ParticleSystem.ColorOverLifetimeModule color = particles.colorOverLifetime;
        color.enabled = true;
        Gradient gradient = new Gradient();
        gradient.SetKeys(
            new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(0.22f, 0f), new GradientAlphaKey(0.10f, 0.6f), new GradientAlphaKey(0f, 1f) });
        color.color = new ParticleSystem.MinMaxGradient(gradient);

        ParticleSystem.NoiseModule noise = particles.noise;
        noise.enabled = true;
        noise.strength = 0.12f;
        noise.frequency = 0.3f;

        ParticleSystemRenderer renderer = ventObject.GetComponent<ParticleSystemRenderer>();
        renderer.renderMode = ParticleSystemRenderMode.Billboard;
        renderer.sharedMaterial = material;
        particles.Play();
    }

    private static GameObject BuildBooster(
        Transform stage1,
        float xOffset,
        float zOffset,
        string name,
        Material white,
        Material red,
        Material dark,
        Mesh coneMesh)
    {
        GameObject group = GuiHangXingBuildUtility.CreateEmpty(
            name, stage1, new Vector3(xOffset, 0f, zOffset));

        GuiHangXingBuildUtility.CreatePrimitive(
            PrimitiveType.Cylinder, "Booster Tank", group.transform,
            new Vector3(0f, 1.42f, 0f), new Vector3(0.52f, 1.22f, 0.52f),
            Quaternion.identity, white);
        GuiHangXingBuildUtility.CreatePrimitive(
            PrimitiveType.Cylinder, "Booster Red Band", group.transform,
            new Vector3(0f, 2.05f, 0f), new Vector3(0.54f, 0.03f, 0.54f),
            Quaternion.identity, red);
        GuiHangXingBuildUtility.CreateMeshObject(
            "Booster Nose", coneMesh, white, group.transform,
            new Vector3(0f, 2.64f, 0f), new Vector3(0.52f, 0.58f, 0.52f),
            Quaternion.identity);
        GuiHangXingBuildUtility.CreateMeshObject(
            "Booster Nozzle", coneMesh, dark, group.transform,
            new Vector3(0f, 0.16f, 0f), new Vector3(0.34f, 0.4f, 0.34f),
            Quaternion.Euler(180f, 0f, 0f));

        return group;
    }

    private static void AddWeathering(Transform parent, Material soot, Material plaque)
    {
        if (soot == null || plaque == null) return;

        // 发动机附近的熏黑环。
        GuiHangXingBuildUtility.CreatePrimitive(
            PrimitiveType.Cylinder, "Soot Ring Lower", parent,
            new Vector3(0f, 0.55f, 0f), new Vector3(1.36f, 0.2f, 1.36f),
            Quaternion.identity, soot);
        GuiHangXingBuildUtility.CreatePrimitive(
            PrimitiveType.Cylinder, "Soot Ring Upper", parent,
            new Vector3(0f, 1.0f, 0f), new Vector3(1.34f, 0.1f, 1.34f),
            Quaternion.identity, soot);

        // 四条垂直流痕（贴着一级箭体外壁）。
        for (int i = 0; i < 4; i++)
        {
            float angle = i * 90f;
            float radians = angle * Mathf.Deg2Rad;
            Vector3 position = new Vector3(Mathf.Sin(radians) * 0.657f, 1.42f, Mathf.Cos(radians) * 0.657f);
            Quaternion rotation = Quaternion.Euler(0f, 180f - angle, 0f);
            GuiHangXingBuildUtility.CreatePrimitive(
                PrimitiveType.Quad, "Soot Streak " + i, parent,
                position, new Vector3(0.42f, 1.5f, 1f), rotation, soot);
        }

        // 正/背两面小铭牌。
        GuiHangXingBuildUtility.CreatePrimitive(
            PrimitiveType.Quad, "Plaque Front", parent,
            new Vector3(0f, 2.78f, 0.652f), new Vector3(0.62f, 0.31f, 1f),
            Quaternion.Euler(0f, 180f, 0f), plaque);
        GuiHangXingBuildUtility.CreatePrimitive(
            PrimitiveType.Quad, "Plaque Back", parent,
            new Vector3(0f, 2.78f, -0.652f), new Vector3(0.62f, 0.31f, 1f),
            Quaternion.identity, plaque);
    }

    private static ParticleSystem CreateExhaustParticles(Transform parent, Material material)
    {
        GameObject particleObject = new GameObject("Engine Exhaust");
        particleObject.transform.SetParent(parent, false);
        particleObject.transform.localPosition = new Vector3(0f, -0.25f, 0f);
        particleObject.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);

        ParticleSystem particles = particleObject.AddComponent<ParticleSystem>();
        particles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        ParticleSystem.MainModule main = particles.main;
        main.duration = 1f;
        main.loop = true;
        main.playOnAwake = false;
        main.startLifetime = 1.1f;
        main.startSpeed = 13f;
        main.startSize = new ParticleSystem.MinMaxCurve(0.5f, 1.5f);
        main.startColor = new Color(1f, 0.55f, 0.15f, 0.8f);
        main.maxParticles = 350;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.gravityModifier = 0.02f;
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);

        ParticleSystem.EmissionModule emission = particles.emission;
        emission.rateOverTime = 75f;

        ParticleSystem.ShapeModule shape = particles.shape;
        shape.enabled = true;
        shape.shapeType = ParticleSystemShapeType.Cone;
        shape.radius = 0.28f;
        shape.angle = 7f;

        ParticleSystem.ColorOverLifetimeModule color = particles.colorOverLifetime;
        color.enabled = true;
        Gradient gradient = new Gradient();
        gradient.SetKeys(
            new[]
            {
                new GradientColorKey(new Color(1f, 0.8f, 0.4f), 0f),
                new GradientColorKey(new Color(0.9f, 0.35f, 0.08f), 0.35f),
                new GradientColorKey(new Color(0.18f, 0.16f, 0.14f), 1f)
            },
            new[]
            {
                new GradientAlphaKey(0.85f, 0f),
                new GradientAlphaKey(0.45f, 0.4f),
                new GradientAlphaKey(0f, 1f)
            });
        color.color = gradient;

        ParticleSystem.SizeOverLifetimeModule size = particles.sizeOverLifetime;
        size.enabled = true;
        AnimationCurve sizeCurve = new AnimationCurve();
        sizeCurve.AddKey(0f, 0.35f);
        sizeCurve.AddKey(0.3f, 1f);
        sizeCurve.AddKey(1f, 0.1f);
        size.size = new ParticleSystem.MinMaxCurve(1f, sizeCurve);

        ParticleSystemRenderer renderer = particleObject.GetComponent<ParticleSystemRenderer>();
        renderer.renderMode = ParticleSystemRenderMode.Billboard;
        renderer.sharedMaterial = material;
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        renderer.receiveShadows = false;

        return particles;
    }

    private static ParticleSystem CreateSeparationSmoke(Transform parent, Material material)
    {
        GameObject particleObject = new GameObject("Separation Smoke");
        particleObject.transform.SetParent(parent, false);
        particleObject.transform.localPosition = new Vector3(0f, 3.9f, 0f);

        ParticleSystem particles = particleObject.AddComponent<ParticleSystem>();
        particles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        ParticleSystem.MainModule main = particles.main;
        main.duration = 1.5f;
        main.loop = false;
        main.playOnAwake = false;
        main.startLifetime = 2.4f;
        main.startSpeed = 4.5f;
        main.startSize = new ParticleSystem.MinMaxCurve(0.8f, 2.1f);
        main.startColor = new Color(0.65f, 0.62f, 0.56f, 0.45f);
        main.maxParticles = 160;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.gravityModifier = -0.02f;

        ParticleSystem.EmissionModule emission = particles.emission;
        emission.rateOverTime = 0f;
        emission.SetBursts(new[] { new ParticleSystem.Burst(0f, 55) });

        ParticleSystem.ShapeModule shape = particles.shape;
        shape.enabled = true;
        shape.shapeType = ParticleSystemShapeType.Sphere;
        shape.radius = 0.8f;

        ParticleSystem.ColorOverLifetimeModule color = particles.colorOverLifetime;
        color.enabled = true;
        Gradient gradient = new Gradient();
        gradient.SetKeys(
            new[]
            {
                new GradientColorKey(new Color(0.8f, 0.76f, 0.65f), 0f),
                new GradientColorKey(new Color(0.4f, 0.39f, 0.37f), 1f)
            },
            new[]
            {
                new GradientAlphaKey(0.5f, 0f),
                new GradientAlphaKey(0f, 1f)
            });
        color.color = gradient;

        ParticleSystemRenderer renderer = particleObject.GetComponent<ParticleSystemRenderer>();
        renderer.renderMode = ParticleSystemRenderMode.Billboard;
        renderer.sharedMaterial = material;
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        renderer.receiveShadows = false;

        return particles;
    }

    private static ParticleSystem CreateLaunchDust(Material material)
    {
        GameObject particleObject = new GameObject("Launch Dust");
        particleObject.transform.position = new Vector3(0f, 0.45f, 0f);

        ParticleSystem particles = particleObject.AddComponent<ParticleSystem>();
        particles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        ParticleSystem.MainModule main = particles.main;
        main.duration = 1.5f;
        main.loop = false;
        main.playOnAwake = false;
        main.startLifetime = 3f;
        main.startSpeed = 7f;
        main.startSize = new ParticleSystem.MinMaxCurve(1f, 3.4f);
        main.startColor = new Color(0.7f, 0.65f, 0.55f, 0.4f);
        main.maxParticles = 220;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.gravityModifier = -0.03f;

        ParticleSystem.EmissionModule emission = particles.emission;
        emission.rateOverTime = 0f;
        emission.SetBursts(new[] { new ParticleSystem.Burst(0f, 90) });

        ParticleSystem.ShapeModule shape = particles.shape;
        shape.enabled = true;
        shape.shapeType = ParticleSystemShapeType.Sphere;
        shape.radius = 0.8f;

        ParticleSystem.ColorOverLifetimeModule color = particles.colorOverLifetime;
        color.enabled = true;
        Gradient gradient = new Gradient();
        gradient.SetKeys(
            new[]
            {
                new GradientColorKey(new Color(0.76f, 0.7f, 0.58f), 0f),
                new GradientColorKey(new Color(0.45f, 0.43f, 0.39f), 1f)
            },
            new[]
            {
                new GradientAlphaKey(0.4f, 0f),
                new GradientAlphaKey(0f, 1f)
            });
        color.color = gradient;

        ParticleSystemRenderer renderer = particleObject.GetComponent<ParticleSystemRenderer>();
        renderer.renderMode = ParticleSystemRenderMode.Billboard;
        renderer.sharedMaterial = material;
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        renderer.receiveShadows = false;

        return particles;
    }
}
