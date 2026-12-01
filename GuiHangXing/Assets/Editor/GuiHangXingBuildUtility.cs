using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>编辑器搭建场景时复用的材质、网格和基础对象工具。</summary>
public static class GuiHangXingBuildUtility
{
    public const string MaterialsFolder = "Assets/Materials";
    public const string MeshesFolder = "Assets/Meshes";
    public const string TexturesFolder = "Assets/Textures";

    public static void EnsureFolder(string folderPath)
    {
        if (AssetDatabase.IsValidFolder(folderPath)) return;

        string parent = Path.GetDirectoryName(folderPath);
        string folderName = Path.GetFileName(folderPath);
        if (string.IsNullOrEmpty(parent) || string.IsNullOrEmpty(folderName)) return;

        parent = parent.Replace('\\', '/');
        if (!AssetDatabase.IsValidFolder(parent)) EnsureFolder(parent);
        AssetDatabase.CreateFolder(parent, folderName);
    }

    public static Material CreateStandardMaterial(
        string materialName,
        Color color,
        float metallic = 0.1f,
        float smoothness = 0.3f)
    {
        EnsureFolder(MaterialsFolder);
        string path = MaterialsFolder + "/" + materialName + ".mat";
        Material material = AssetDatabase.LoadAssetAtPath<Material>(path);

        if (material == null)
        {
            Shader shader = Shader.Find("Standard");
            if (shader == null) shader = Shader.Find("Unlit/Color");
            if (shader == null)
            {
                Debug.LogError("GuiHangXing: 找不到 Standard Shader。");
                return null;
            }

            material = new Material(shader);
            material.name = materialName;
            AssetDatabase.CreateAsset(material, path);
        }

        material.color = color;
        if (material.HasProperty("_Metallic")) material.SetFloat("_Metallic", metallic);
        if (material.HasProperty("_Glossiness")) material.SetFloat("_Glossiness", smoothness);
        EditorUtility.SetDirty(material);
        return material;
    }

    public static Material CreateEmissiveMaterial(string materialName, Color color)
    {
        Material material = CreateStandardMaterial(materialName, color, 0f, 0.65f);
        if (material == null) return null;

        material.EnableKeyword("_EMISSION");
        if (material.HasProperty("_EmissionColor"))
        {
            material.SetColor("_EmissionColor", color * 1.5f);
        }

        EditorUtility.SetDirty(material);
        return material;
    }

    public static Material CreateParticleMaterial(
        string materialName,
        string preferredShader,
        Color tint,
        Texture2D texture)
    {
        EnsureFolder(MaterialsFolder);
        string path = MaterialsFolder + "/" + materialName + ".mat";
        Material material = AssetDatabase.LoadAssetAtPath<Material>(path);

        if (material == null)
        {
            Shader shader = Shader.Find(preferredShader);
            if (shader == null) shader = Shader.Find("Legacy Shaders/Particles/Additive");
            if (shader == null) shader = Shader.Find("Sprites/Default");
            if (shader == null)
            {
                Debug.LogError("GuiHangXing: 找不到粒子 Shader：" + preferredShader);
                return null;
            }

            material = new Material(shader);
            material.name = materialName;
            AssetDatabase.CreateAsset(material, path);
        }

        if (texture != null && material.HasProperty("_MainTex")) material.SetTexture("_MainTex", texture);
        if (material.HasProperty("_TintColor")) material.SetColor("_TintColor", tint);
        else if (material.HasProperty("_Color")) material.SetColor("_Color", tint);
        EditorUtility.SetDirty(material);
        return material;
    }

    public static Texture2D CreateSoftCircleTexture(string textureName = "SoftCircle")
    {
        EnsureFolder(TexturesFolder);
        string path = TexturesFolder + "/" + textureName + ".asset";
        Texture2D texture = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        if (texture != null) return texture;

        const int size = 128;
        texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
        texture.name = textureName;

        Color[] pixels = new Color[size * size];
        Vector2 center = new Vector2((size - 1) * 0.5f, (size - 1) * 0.5f);
        float radius = size * 0.5f;

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float distance = Vector2.Distance(new Vector2(x, y), center) / radius;
                float alpha = Mathf.Clamp01(1f - distance);
                alpha = alpha * alpha;
                pixels[y * size + x] = new Color(1f, 1f, 1f, alpha);
            }
        }

        texture.SetPixels(pixels);
        texture.Apply();
        AssetDatabase.CreateAsset(texture, path);
        return texture;
    }

    public static Mesh CreateConeMesh(string meshName, int segments = 24)
    {
        EnsureFolder(MeshesFolder);
        string path = MeshesFolder + "/" + meshName + ".asset";
        Mesh mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if (mesh != null) return mesh;

        int vertexCount = segments + 2;
        Vector3[] vertices = new Vector3[vertexCount];
        Vector2[] uv = new Vector2[vertexCount];
        int[] triangles = new int[segments * 6];

        vertices[0] = Vector3.zero;
        uv[0] = new Vector2(0.5f, 0f);
        vertices[segments + 1] = Vector3.up;
        uv[segments + 1] = new Vector2(0.5f, 1f);

        for (int i = 0; i < segments; i++)
        {
            float angle = (Mathf.PI * 2f * i) / segments;
            float x = Mathf.Cos(angle) * 0.5f;
            float z = Mathf.Sin(angle) * 0.5f;
            vertices[i + 1] = new Vector3(x, 0f, z);
            uv[i + 1] = new Vector2((float)i / segments, 0f);
        }

        int triangleIndex = 0;
        for (int i = 0; i < segments; i++)
        {
            int current = i + 1;
            int next = (i + 1) % segments + 1;

            // Side
            triangles[triangleIndex++] = current;
            triangles[triangleIndex++] = segments + 1;
            triangles[triangleIndex++] = next;

            // Base
            triangles[triangleIndex++] = 0;
            triangles[triangleIndex++] = next;
            triangles[triangleIndex++] = current;
        }

        mesh = new Mesh();
        mesh.name = meshName;
        mesh.vertices = vertices;
        mesh.uv = uv;
        mesh.triangles = triangles;
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();

        AssetDatabase.CreateAsset(mesh, path);
        return mesh;
    }

    public static GameObject CreatePrimitive(
        PrimitiveType type,
        string objectName,
        Transform parent,
        Vector3 localPosition,
        Vector3 localScale,
        Quaternion localRotation,
        Material material)
    {
        GameObject primitive = GameObject.CreatePrimitive(type);
        primitive.name = objectName;
        if (parent != null) primitive.transform.SetParent(parent, false);
        primitive.transform.localPosition = localPosition;
        primitive.transform.localRotation = localRotation;
        primitive.transform.localScale = localScale;

        Collider collider = primitive.GetComponent<Collider>();
        if (collider != null) Object.DestroyImmediate(collider);

        Renderer renderer = primitive.GetComponent<Renderer>();
        if (renderer != null && material != null) renderer.sharedMaterial = material;

        return primitive;
    }

    public static GameObject CreateMeshObject(
        string objectName,
        Mesh mesh,
        Material material,
        Transform parent,
        Vector3 localPosition,
        Vector3 localScale,
        Quaternion localRotation)
    {
        GameObject meshObject = new GameObject(objectName);
        meshObject.transform.SetParent(parent, false);
        meshObject.transform.localPosition = localPosition;
        meshObject.transform.localRotation = localRotation;
        meshObject.transform.localScale = localScale;

        MeshFilter filter = meshObject.AddComponent<MeshFilter>();
        filter.sharedMesh = mesh;
        MeshRenderer renderer = meshObject.AddComponent<MeshRenderer>();
        renderer.sharedMaterial = material;

        return meshObject;
    }

    public static GameObject CreateEmpty(string objectName, Transform parent, Vector3 localPosition)
    {
        GameObject empty = new GameObject(objectName);
        empty.transform.SetParent(parent, false);
        empty.transform.localPosition = localPosition;
        return empty;
    }
}
