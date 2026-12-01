using System;

// 仅用于离线语法校验的最小 Unity / TMP API 桩，不参与实际项目。
namespace UnityEngine
{
    public class Object
    {
        public static void DestroyImmediate(Object obj)
        {
        }
    }

    public class Component : Object
    {
        public Transform transform { get; set; }

        public T GetComponent<T>() where T : class, new()
        {
            return new T();
        }
    }

    public class Behaviour : Component
    {
        public bool enabled { get; set; }
    }

    public class MonoBehaviour : Behaviour
    {
    }

    public class Transform : Component
    {
        public Vector3 position { get; set; }
        public Quaternion rotation { get; set; }
        public Vector3 localPosition { get; set; }
        public Vector3 localScale { get; set; }

        public void SetParent(Transform parent, bool worldPositionStays)
        {
        }
    }

    public struct Vector3
    {
        public float x;
        public float y;
        public float z;

        public Vector3(float xValue, float yValue, float zValue)
        {
            x = xValue;
            y = yValue;
            z = zValue;
        }

        public static Vector3 up
        {
            get { return new Vector3(0f, 1f, 0f); }
        }

        public static Vector3 zero
        {
            get { return new Vector3(0f, 0f, 0f); }
        }

        public static Vector3 one
        {
            get { return new Vector3(1f, 1f, 1f); }
        }

        public static Vector3 operator +(Vector3 a, Vector3 b)
        {
            return new Vector3(a.x + b.x, a.y + b.y, a.z + b.z);
        }

        public static Vector3 operator *(Vector3 a, float d)
        {
            return new Vector3(a.x * d, a.y * d, a.z * d);
        }

        public static Vector3 Lerp(Vector3 a, Vector3 b, float t)
        {
            return a;
        }
    }

    public struct Quaternion
    {
        public static Quaternion identity
        {
            get { return new Quaternion(); }
        }

        public static Quaternion Euler(float x, float y, float z)
        {
            return new Quaternion();
        }

        public static Quaternion operator *(Quaternion a, Quaternion b)
        {
            return a;
        }

        public static Quaternion Slerp(Quaternion a, Quaternion b, float t)
        {
            return a;
        }
    }

    public static class Mathf
    {
        public static float Clamp(float value, float min, float max)
        {
            return value;
        }

        public static float Abs(float value)
        {
            return value;
        }

        public static float Exp(float power)
        {
            return 0f;
        }

        public static float MoveTowards(float current, float target, float maxDelta)
        {
            return target;
        }

        public static int FloorToInt(float value)
        {
            return 0;
        }

        public static int CeilToInt(float value)
        {
            return 0;
        }
    }

    public static class Time
    {
        public static float deltaTime
        {
            get { return 0f; }
        }
    }

    public enum KeyCode
    {
        Return,
        Space,
        A,
        D,
        LeftArrow,
        RightArrow
    }

    public static class Input
    {
        public static bool GetKeyDown(KeyCode key)
        {
            return false;
        }

        public static bool GetKey(KeyCode key)
        {
            return false;
        }
    }

    public static class Debug
    {
        public static void Log(string message)
        {
        }

        public static void LogWarning(string message)
        {
        }

        public static void LogError(string message)
        {
        }
    }

    public class PropertyAttribute : Attribute
    {
    }

    public sealed class SerializeField : Attribute
    {
    }

    public sealed class HeaderAttribute : PropertyAttribute
    {
        public HeaderAttribute(string header)
        {
        }
    }

    public sealed class TooltipAttribute : PropertyAttribute
    {
        public TooltipAttribute(string tooltip)
        {
        }
    }

    public sealed class RangeAttribute : PropertyAttribute
    {
        public RangeAttribute(float min, float max)
        {
        }
    }

    public sealed class MinAttribute : PropertyAttribute
    {
        public MinAttribute(float min)
        {
        }
    }

    public sealed class DisallowMultipleComponent : Attribute
    {
    }
}

namespace TMPro
{
    public class TMP_Text : UnityEngine.MonoBehaviour
    {
        public void SetCharArray(char[] sourceText, int start, int length)
        {
        }
    }
}
