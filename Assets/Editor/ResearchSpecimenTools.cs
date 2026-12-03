using System;
using System.IO;
using System.Text.RegularExpressions;
using SpartaPlanet.Combat;
using SpartaPlanet.Economy;
using SpartaPlanet.Research;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

namespace SpartaPlanet.Editor
{
    /// <summary>Updates existing currency presentation without rebuilding the user's UI.</summary>
    [InitializeOnLoad]
    public static class ResearchSpecimenTools
    {
        private const string IconPath = "Assets/Sprites/UI_ResearchSpecimen.png";
        private const string Output = "Logs/ResearchSpecimens";

        static ResearchSpecimenTools()
        {
            EditorApplication.update += Poll;
        }

        private static void Poll()
        {
            const string path = "ResearchSpecimens.request";
            if (EditorApplication.isCompiling || EditorApplication.isUpdating || EditorApplication.isPlayingOrWillChangePlaymode || !File.Exists(path))
            {
                return;
            }
            try
            {
                string command = File.ReadAllText(path).Trim();
                File.Delete(path);
                if (command == "apply")
                {
                    Apply();
                }
                else if (command == "verify")
                {
                    var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
                    if (scene.isDirty)
                    {
                        if (string.IsNullOrEmpty(scene.path))
                        {
                            throw new InvalidOperationException("Save the unnamed scene first.");
                        }
                        Directory.CreateDirectory(Output);
                        EditorSceneManager.SaveScene(scene, Output + "/Before-Verification-" + DateTime.Now.ToString("yyyyMMdd-HHmmss") + ".unity", true);
                        EditorSceneManager.SaveScene(scene);
                    }
                    UISkinVerification.Begin();
                }
            }
            catch (Exception error)
            {
                Directory.CreateDirectory(Output);
                File.WriteAllText(Output + "/error.txt", error.ToString());
                Debug.LogException(error);
            }
        }

        [MenuItem("Tools/SpartaPlanet/Apply Research Specimen Currency")]
        public static void Apply()
        {
            var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            if (EditorApplication.isPlayingOrWillChangePlaymode || scene.path != "Assets/Scenes/SampleScene.unity")
            {
                throw new InvalidOperationException("Open SampleScene in Edit Mode first.");
            }
            Directory.CreateDirectory(Output);
            EditorSceneManager.SaveScene(scene, Output + "/Before-" + DateTime.Now.ToString("yyyyMMdd-HHmmss") + ".unity", true);

            var importer = (TextureImporter)AssetImporter.GetAtPath(IconPath);
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.alphaIsTransparency = true;
            importer.mipmapEnabled = false;
            importer.maxTextureSize = 512;
            importer.SaveAndReimport();
            var icon = AssetDatabase.LoadAssetAtPath<Sprite>(IconPath);
            var theme = AssetDatabase.LoadAssetAtPath<UITheme>("Assets/Settings/FrontierUI.asset");
            var themeData = new SerializedObject(theme);
            themeData.FindProperty("icons").GetArrayElementAtIndex(1).objectReferenceValue = icon;
            themeData.ApplyModifiedProperties();

            var wallet = UnityEngine.Object.FindAnyObjectByType<CurrencyManager>();
            var walletData = new SerializedObject(wallet);
            var accounts = walletData.FindProperty("accounts");
            for (int i = 0; i < accounts.arraySize; i++)
            {
                var account = accounts.GetArrayElementAtIndex(i);
                if (account.FindPropertyRelative("type").intValue == (int)CurrencyType.ResearchSpecimens)
                {
                    account.FindPropertyRelative("displayName").stringValue = "연구표본";
                }
            }
            walletData.ApplyModifiedProperties();

            foreach (Text text in UnityEngine.Object.FindObjectsByType<Text>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                Undo.RecordObject(text, "Rename research specimen currency");
                text.text = RenameLabel(text.text);
                PrefabUtility.RecordPrefabInstancePropertyModifications(text);
            }
            var currencyHUD = UnityEngine.Object.FindAnyObjectByType<CurrencyHUD>();
            var rows = new SerializedObject(currencyHUD).FindProperty("rows");
            for (int i = 0; i < rows.arraySize; i++)
            {
                var row = rows.GetArrayElementAtIndex(i);
                if (row.FindPropertyRelative("type").intValue != (int)CurrencyType.ResearchSpecimens)
                {
                    continue;
                }
                var label = (Text)row.FindPropertyRelative("label").objectReferenceValue;
                label.text = "연구표본";
                var image = label.transform.parent.Find("ResourceIcon" + i)?.GetComponent<Image>();
                if (image)
                {
                    image.sprite = icon;
                    image.preserveAspect = true;
                }
            }
            var inventory = UnityEngine.Object.FindAnyObjectByType<TurretInventoryManager>();
            var arsenal = UnityEngine.Object.FindAnyObjectByType<ArsenalHUD>();
            var supplyLabel = (Text)new SerializedObject(arsenal).FindProperty("supplyLabel").objectReferenceValue;
            supplyLabel.text = "보급 요청 · 연구표본 " + inventory.ResearchSpecimenCost + "개";

            var definition = AssetDatabase.LoadAssetAtPath<ResearchDefinition>("Assets/Settings/Mutation_ResearchSpecimenReward.asset");
            definition.name = "Mutation_ResearchSpecimenReward";
            definition.displayName = "연구표본 획득량";
            definition.description = "몬스터 처치 시 연구표본 획득량 증가";
            // Keep the persistent catalog ID so previously purchased levels remain associated.
            EditorUtility.SetDirty(definition);
            EditorSceneManager.MarkSceneDirty(scene);
            AssetDatabase.SaveAssets();
            EditorSceneManager.SaveScene(scene);
            File.WriteAllText(Output + "/applied.txt", "Research specimen icon, currency names and upgrade labels applied. Numeric currency ID and persistent upgrade ID retained.");
        }

        private static string RenameLabel(string value)
        {
            value = Regex.Replace(value, @"Supply\s+Points", "연구표본", RegexOptions.IgnoreCase);
            return value.Replace("보급 포인트", "연구표본").Replace("보급 점수", "연구표본")
                .Replace("연구 표본", "연구표본").Replace("보급 보상", "연구표본 획득량")
                .Replace("보급량", "연구표본 획득량").Replace("Supply reward multiplier", "연구표본 획득 배율")
                .Replace("연구표본를", "연구표본을")
                .Replace("+10% kill 연구표본 per level. Fractions carry over between kills.", "레벨당 처치 연구표본 +10%. 소수 획득량은 다음 처치에 누적됩니다.")
                .Replace("Defeat enemies to earn 연구표본.", "몬스터를 처치하여 연구표본을 획득하세요.");
        }
    }
}
