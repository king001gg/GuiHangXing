using System;
using UnityEngine;

// 仅用于离线语法校验的 UnityEditor / UGUI / TMP API 桩。
namespace UnityEngine
{
    public class GameObject : Object
    {
        public string name { get; set; }
        public string tag { get; set; }
        public Transform transform { get; private set; }

        public GameObject(string objectName)
        {
            name = objectName;
            transform = new Transform();
        }

        public GameObject(string objectName, params Type[] components)
        {
            name = objectName;
            transform = new Transform();
        }

        public static GameObject CreatePrimitive(PrimitiveType type)
        {
            return new GameObject(type.ToString());
        }

        public T AddComponent<T>() where T : new()
        {
            return new T();
        }

        public T GetComponent<T>() where T : class, new()
        {
            return new T();
        }
    }

    public enum PrimitiveType
    {
        Plane,
        Cube,
        Cylinder,
        Sphere,
        Capsule
    }

    public class Collider : Component
    {
    }

    public class Renderer : Component
    {
        public Material sharedMaterial { get; set; }
    }

    public class Material : Object
    {
        public string name { get; set; }
        public Color color { get; set; }

        public Material(Shader shader)
        {
        }

        public bool HasProperty(string propertyName)
        {
            return true;
        }

        public void SetFloat(string propertyName, float value)
        {
        }
    }

    public class Shader : Object
    {
        public static Shader Find(string name)
        {
            return new Shader();
        }
    }

    public struct Color
    {
        public float r;
        public float g;
        public float b;
        public float a;

        public Color(float rValue, float gValue, float bValue)
        {
            r = rValue;
            g = gValue;
            b = bValue;
            a = 1f;
        }

        public Color(float rValue, float gValue, float bValue, float aValue)
        {
            r = rValue;
            g = gValue;
            b = bValue;
            a = aValue;
        }

        public static Color white
        {
            get { return new Color(1f, 1f, 1f, 1f); }
        }
    }

    public struct Vector2
    {
        public float x;
        public float y;

        public Vector2(float xValue, float yValue)
        {
            x = xValue;
            y = yValue;
        }
    }

    public enum CameraClearFlags
    {
        SolidColor
    }

    public class Camera : MonoBehaviour
    {
        public CameraClearFlags clearFlags { get; set; }
        public Color backgroundColor { get; set; }
        public float fieldOfView { get; set; }
        public float nearClipPlane { get; set; }
        public float farClipPlane { get; set; }
        public bool allowHDR { get; set; }
        public bool allowMSAA { get; set; }
    }

    public class AudioListener : MonoBehaviour
    {
    }

    public enum LightType
    {
        Directional
    }

    public enum LightShadows
    {
        None
    }

    public class Light : MonoBehaviour
    {
        public LightType type { get; set; }
        public float intensity { get; set; }
        public LightShadows shadows { get; set; }
    }

    public static class RenderSettings
    {
        public static Color ambientLight { get; set; }
    }

    public static class Application
    {
        public static bool isBatchMode
        {
            get { return false; }
        }
    }

    public class Canvas : MonoBehaviour
    {
        public RenderMode renderMode { get; set; }
    }

    public enum RenderMode
    {
        ScreenSpaceOverlay
    }

    public class RectTransform : Transform
    {
        public Vector2 anchorMin { get; set; }
        public Vector2 anchorMax { get; set; }
        public Vector2 pivot { get; set; }
        public Vector2 anchoredPosition { get; set; }
        public Vector2 sizeDelta { get; set; }
    }

    public class Scene
    {
        public bool isDirty { get; set; }
    }
}

namespace UnityEngine.SceneManagement
{
    public static class SceneManager
    {
        public static UnityEngine.Scene GetActiveScene()
        {
            return new UnityEngine.Scene();
        }
    }
}

namespace UnityEngine.UI
{
    public class CanvasScaler : MonoBehaviour
    {
        public enum ScaleMode
        {
            ScaleWithScreenSize
        }

        public enum ScreenMatchMode
        {
            MatchWidthOrHeight
        }

        public ScaleMode uiScaleMode { get; set; }
        public Vector2 referenceResolution { get; set; }
        public ScreenMatchMode screenMatchMode { get; set; }
        public float matchWidthOrHeight { get; set; }
    }

    public class Image : MonoBehaviour
    {
        public Color color { get; set; }
        public bool raycastTarget { get; set; }
    }
}

namespace TMPro
{
    public enum TextAlignmentOptions
    {
        TopLeft,
        Center
    }

    public class TMP_FontAsset : UnityEngine.Object
    {
    }

    public class TextMeshProUGUI : TMP_Text
    {
        public TMP_FontAsset font { get; set; }
        public float fontSize { get; set; }
        public string text { get; set; }
        public Color color { get; set; }
        public TextAlignmentOptions alignment { get; set; }
        public bool raycastTarget { get; set; }
    }

    public static class TMP_PackageResourceImporter
    {
        public static void ImportResources(bool importEssentials, bool importExamples, bool interactive)
        {
        }
    }
}

namespace UnityEditor
{
    [AttributeUsage(AttributeTargets.Class)]
    public sealed class InitializeOnLoadAttribute : Attribute
    {
    }

    [AttributeUsage(AttributeTargets.Method)]
    public sealed class MenuItemAttribute : Attribute
    {
        public MenuItemAttribute(string itemName, bool isValidateFunction, int priority)
        {
        }
    }

    public static class EditorApplication
    {
        public static Action delayCall;
        public static bool isPlayingOrWillChangePlaymode;
        public static bool isCompiling;
        public static bool isUpdating;
    }

    public static class EditorUtility
    {
        public static bool DisplayDialog(string title, string message, string ok)
        {
            return true;
        }
    }

    public class SceneAsset : UnityEngine.Object
    {
    }

    public static class AssetDatabase
    {
        public static T LoadAssetAtPath<T>(string assetPath) where T : UnityEngine.Object
        {
            return null;
        }

        public static string[] FindAssets(string filter)
        {
            return new string[0];
        }

        public static string GUIDToAssetPath(string guid)
        {
            return string.Empty;
        }

        public static void CreateAsset(UnityEngine.Object asset, string path)
        {
        }

        public static void SaveAssets()
        {
        }

        public static bool IsValidFolder(string path)
        {
            return true;
        }

        public static string CreateFolder(string parentFolder, string newFolderName)
        {
            return string.Empty;
        }
    }

    public class SerializedProperty
    {
        public UnityEngine.Object objectReferenceValue { get; set; }
        public Vector3 vector3Value { get; set; }
    }

    public class SerializedObject
    {
        public SerializedObject(UnityEngine.Object obj)
        {
        }

        public SerializedProperty FindProperty(string propertyPath)
        {
            return new SerializedProperty();
        }

        public void ApplyModifiedPropertiesWithoutUndo()
        {
        }
    }

    public static class SessionState
    {
        public static bool GetBool(string key, bool defaultValue)
        {
            return defaultValue;
        }

        public static void SetBool(string key, bool value)
        {
        }
    }

    public class EditorBuildSettingsScene
    {
        public string path { get; set; }
        public bool enabled { get; set; }

        public EditorBuildSettingsScene(string scenePath, bool isEnabled)
        {
            path = scenePath;
            enabled = isEnabled;
        }
    }

    public static class EditorBuildSettings
    {
        private static EditorBuildSettingsScene[] _scenes = new EditorBuildSettingsScene[0];

        public static EditorBuildSettingsScene[] scenes
        {
            get { return _scenes; }
            set { _scenes = value; }
        }
    }

    public static class Selection
    {
        public static GameObject activeGameObject { get; set; }
    }
}

namespace UnityEditor.SceneManagement
{
    public enum NewSceneSetup
    {
        EmptyScene
    }

    public enum NewSceneMode
    {
        Single
    }

    public enum OpenSceneMode
    {
        Single
    }

    public static class EditorSceneManager
    {
        public static UnityEngine.Scene NewScene(NewSceneSetup setup, NewSceneMode mode)
        {
            return new UnityEngine.Scene();
        }

        public static bool SaveScene(UnityEngine.Scene scene, string dstScenePath)
        {
            return true;
        }

        public static bool SaveCurrentModifiedScenesIfUserWantsTo()
        {
            return true;
        }

        public static UnityEngine.Scene OpenScene(string scenePath, OpenSceneMode mode)
        {
            return new UnityEngine.Scene();
        }
    }
}
