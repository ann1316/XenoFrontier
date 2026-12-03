using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace SpartaPlanet.Editor
{
    // Shared UI authoring helpers and isolated verification keys.
    // The retired research installer and its automatic request handlers were removed.
    [InitializeOnLoad]
    public static class ResearchTools
    {
        public const string TestKey = "SpartaPlanet.Research.Test";
        public const string PhaseKey = "SpartaPlanet.Research.Phase";
        static ResearchTools()
        {
            EditorApplication.playModeStateChanged += state =>
            {
                if (state == PlayModeStateChange.EnteredEditMode)
                    SessionState.SetBool(TestKey, false);
            };
        }

        internal static void Ref(UnityEngine.Object owner, string property, UnityEngine.Object value)
            => SupplyTools.Ref(owner, property, value);

        internal static RectTransform Rect(string name, Transform parent, float x, float y, float w, float h)
        {
            var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0, 1);
            rect.anchoredPosition = new Vector2(x, -y);
            rect.sizeDelta = new Vector2(w, h);
            return rect;
        }

        internal static Text Label(string name, Transform parent, float x, float y, float w, float h, string value, int size = 14)
        {
            var text = Rect(name, parent, x, y, w, h).gameObject.AddComponent<Text>();
            text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            text.fontSize = size;
            text.color = Color.white;
            text.text = value;
            text.raycastTarget = false;
            text.alignment = TextAnchor.MiddleLeft;
            return text;
        }

        internal static Button Button(string name, Transform parent, float x, float y, float w, float h, string value)
        {
            var rect = Rect(name, parent, x, y, w, h);
            var image = rect.gameObject.AddComponent<Image>();
            image.color = new Color(.12f, .28f, .36f);
            var button = rect.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            var text = Label("Label", rect, 4, 0, w - 8, h, value, 12);
            text.alignment = TextAnchor.MiddleCenter;
            return button;
        }

    }
}
