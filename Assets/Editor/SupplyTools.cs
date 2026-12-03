using UnityEditor;
using UnityEngine;

namespace SpartaPlanet.Editor
{
    /// <summary>Serialized reference assignment used by current scene authoring tools.</summary>
    public static class SupplyTools
    {
        public static void Ref(Object owner, string field, Object value)
        {
            var serialized = new SerializedObject(owner);
            var property = serialized.FindProperty(field);
            if (property == null)
                throw new System.ArgumentException("Missing serialized field: " + field, nameof(field));
            property.objectReferenceValue = value;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}