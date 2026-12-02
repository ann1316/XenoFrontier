using System;
using System.IO;
using SpartaPlanet.Combat;
using SpartaPlanet.Economy;
using SpartaPlanet.Research;
using SpartaPlanet.World;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

namespace SpartaPlanet.Editor
{
    [InitializeOnLoad]
    public static class ProgressionTools
    {
        public const string Output = "C:/Users/FORYOUCOM/Documents/Codex/2026-11-28/referenced-chatgpt-conversation-this-is-an/outputs/StageGrowth";
        public const string PhaseKey = "SpartaPlanet.Growth.Phase";
        static ProgressionTools()
        {
            EditorApplication.update += Poll;
            EditorApplication.playModeStateChanged += state =>
            {
                if (state == PlayModeStateChange.EnteredPlayMode && SessionState.GetInt(PhaseKey, 0) > 0)
                    ProgressionVerification.Begin();
                if (state == PlayModeStateChange.EnteredEditMode && SessionState.GetInt(PhaseKey, 0) > 0)
                    EditorApplication.delayCall += () =>
                    {
                        SessionState.SetBool(ResearchTools.TestKey, true);
                        SessionState.SetBool(SaveTools.TestKey, true);
                        EditorApplication.isPlaying = true;
                    };
            };
        }

        private static void Poll()
        {
            if (EditorApplication.isCompiling || EditorApplication.isUpdating || EditorApplication.isPlayingOrWillChangePlaymode || !File.Exists("Growth.request"))
                return;
            string command = File.ReadAllText("Growth.request").Trim();
            File.Delete("Growth.request");
            try
            {
                if (command == "setup") Setup();
                if (command == "verify") Verify();
                if (command == "polish") Polish();
            }
            catch (Exception exception)
            {
                Directory.CreateDirectory(Output);
                File.WriteAllText(Output + "/error.txt", exception.ToString());
                Debug.LogException(exception);
            }
        }

        private static T Find<T>() where T : UnityEngine.Object => UnityEngine.Object.FindAnyObjectByType<T>();
        internal static bool WarnLegacyVerification()
        {
            if (!Find<RunUpgradeManager>())
                return false;
            Debug.LogWarning("This legacy suite expects retired research. Use Tools/SpartaPlanet/Verify Stage Growth and Mutations for the current progression rules.");
            return true;
        }
        private static void Ref(UnityEngine.Object owner, string field, UnityEngine.Object value) => SupplyTools.Ref(owner, field, value);

        private static ResearchDefinition Definition(string name, string id, string label, string description, ResearchEffectKind kind, float effect, int cost, int increase)
        {
            string path = "Assets/Settings/" + name + ".asset";
            var definition = AssetDatabase.LoadAssetAtPath<ResearchDefinition>(path);
            if (definition)
                return definition;
            definition = ScriptableObject.CreateInstance<ResearchDefinition>();
            definition.id = id;
            definition.displayName = label;
            definition.description = description;
            definition.maxLevel = 0;
            definition.initialCost = cost;
            definition.costPerLevel = increase;
            definition.requiredRepeatLevels = 0;
            definition.effects = new[] { new ResearchEffect { kind = kind, amountPerLevel = effect } };
            AssetDatabase.CreateAsset(definition, path);
            return definition;
        }

        private static void SetCatalog(UpgradeManager manager, ResearchDefinition[] definitions)
        {
            var settings = new SerializedObject(manager);
            var catalog = settings.FindProperty("catalog");
            catalog.arraySize = definitions.Length;
            for (int i = 0; i < definitions.Length; i++)
                catalog.GetArrayElementAtIndex(i).objectReferenceValue = definitions[i];
            settings.ApplyModifiedPropertiesWithoutUndo();
            manager.RebuildCatalog();
        }

        private static void AddPointReward(GameObject target, int points)
        {
            var reward = target.GetComponent<CStagePointReward>() ?? target.AddComponent<CStagePointReward>();
            var settings = new SerializedObject(reward);
            settings.FindProperty("pointsPerUnit").intValue = points;
            settings.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void AddProjectile(GameObject target, SingleTargetBullet prefab)
        {
            var component = target.GetComponent<CAdditionalProjectile>() ?? target.AddComponent<CAdditionalProjectile>();
            Ref(component, "projectilePrefab", prefab);
        }

        [MenuItem("Tools/SpartaPlanet/Set Up Stage Growth and Mutations")]
        public static void Setup()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Stop Play Mode first.");
            var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            if (scene.path != "Assets/Scenes/SampleScene.unity")
                throw new InvalidOperationException("Open SampleScene first.");
            if (Find<RunUpgradeManager>())
                throw new InvalidOperationException("Stage growth is already installed; existing settings preserved.");
            Directory.CreateDirectory(Output);
            EditorSceneManager.SaveScene(scene, Output + "/Before-LiveScene.unity", true);

            var wallet = Find<CurrencyManager>();
            var construction = Find<TurretConstructionManager>();
            var permanent = Find<PermanentUpgradeManager>();
            var run = new GameObject("RunUpgradeManager").AddComponent<RunUpgradeManager>();
            Ref(run, "wallet", wallet);
            Ref(run, "construction", construction);
            var runDefinitions = new[]
            {
                Definition("Run_AllDamage", "run_all_damage", "All turret damage", "+10% damage per level for every turret. Resets on planet travel.", ResearchEffectKind.AllTurretDamage, .1f, 20, 10),
                Definition("Run_AllFireRate", "run_all_fire_rate", "All turret attack speed", "+10% attack speed per level for every turret. Resets on planet travel.", ResearchEffectKind.AllTurretFireRate, .1f, 20, 10),
                Definition("Run_MiningSpeed", "run_mining_speed", "Mining speed", "+10% mining speed per level. Resets on planet travel.", ResearchEffectKind.MiningSpeed, .1f, 20, 10)
            };
            var mutations = new[]
            {
                Definition("Mutation_AdditionalProjectile", "mutation_additional_projectile", "Additional projectile", "Each turret fires an extra single-target shot. Damage: 25% per level.", ResearchEffectKind.AdditionalProjectileDamage, .25f, 3, 2),
                Definition("Mutation_SupplyReward", "mutation_supply_reward", "Supply reward multiplier", "+10% kill Supply Points per level. Fractions carry over between kills.", ResearchEffectKind.SupplyReward, .1f, 3, 2)
            };
            SetCatalog(run, runDefinitions);
            SetCatalog(permanent, mutations);
            var researchHUD = Find<ResearchHUD>();
            Ref(researchHUD, "runManager", run);

            var currencySettings = new SerializedObject(wallet);
            var accounts = currencySettings.FindProperty("accounts");
            for (int i = 0; i < accounts.arraySize; i++)
            {
                var account = accounts.GetArrayElementAtIndex(i);
                if (account.FindPropertyRelative("type").intValue == 4)
                    account.FindPropertyRelative("displayName").stringValue = "Mutation Points";
            }
            currencySettings.ApplyModifiedPropertiesWithoutUndo();
            var buildSettings = new SerializedObject(construction);
            var plans = buildSettings.FindProperty("plans");
            for (int i = 0; i < plans.arraySize; i++)
                plans.GetArrayElementAtIndex(i).FindPropertyRelative("requiredResearch").objectReferenceValue = null;
            buildSettings.ApplyModifiedPropertiesWithoutUndo();

            string[] monsters = { "Normal", "Heavy", "Splitter", "Fragment" };
            int[] points = { 10, 25, 15, 3 };
            for (int i = 0; i < monsters.Length; i++)
            {
                string path = ArsenalSetup.PrefabPath("Monster_" + monsters[i]);
                var root = PrefabUtility.LoadPrefabContents(path);
                try
                {
                    AddPointReward(root, points[i]);
                    var reward = new SerializedObject(root.GetComponent<CReward>());
                    var extras = reward.FindProperty("additionalRewards");
                    for (int j = extras.arraySize - 1; j >= 0; j--)
                        if (extras.GetArrayElementAtIndex(j).FindPropertyRelative("currency").intValue == 4)
                            extras.DeleteArrayElementAtIndex(j);
                    reward.ApplyModifiedPropertiesWithoutUndo();
                    PrefabUtility.SaveAsPrefabAsset(root, path);
                }
                finally { PrefabUtility.UnloadPrefabContents(root); }
            }

            AddPointReward(Find<ResourceCollector>().gameObject, 1);
            var bullet = AssetDatabase.LoadAssetAtPath<SingleTargetBullet>("Assets/Prefabs/Bullet/TurretBullet.prefab");
            foreach (string name in new[] { "Basic", "Explosive", "Chain", "Slow" })
            {
                string path = "Assets/Prefabs/Turret/Turret_" + name + ".prefab";
                var root = PrefabUtility.LoadPrefabContents(path);
                try { AddProjectile(root, bullet); PrefabUtility.SaveAsPrefabAsset(root, path); }
                finally { PrefabUtility.UnloadPrefabContents(root); }
            }
            AddProjectile(Find<DefenseBase>().GetComponentInChildren<BaseTurret>().gameObject, bullet);
            ConfigureUI(researchHUD, runDefinitions, mutations);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            File.WriteAllText(Output + "/setup.txt", "Run upgrades 3 / mutation upgrades 2; stage points, rewards, scaling, extra projectile and scene UI configured.");
        }

        private static void ConfigureUI(ResearchHUD hud, ResearchDefinition[] run, ResearchDefinition[] mutations)
        {
            var settings = new SerializedObject(hud);
            var content = (RectTransform)settings.FindProperty("content").objectReferenceValue;
            var prefab = (ResearchRow)settings.FindProperty("rowPrefab").objectReferenceValue;
            foreach (var old in content.GetComponentsInChildren<ResearchRow>(true))
                UnityEngine.Object.DestroyImmediate(old.gameObject);
            for (int i = 0; i < run.Length + mutations.Length; i++)
            {
                var definition = i < run.Length ? run[i] : mutations[i - run.Length];
                var row = (GameObject)PrefabUtility.InstantiatePrefab(prefab.gameObject, content);
                ((RectTransform)row.transform).anchoredPosition = new Vector2(0, -108 * i);
                Ref(row.GetComponent<ResearchRow>(), "definition", definition);
                row.transform.Find("Title").GetComponent<Text>().text = (i < run.Length ? "[RUN] " : "[MUTATION] ") + definition.displayName;
                row.transform.Find("Description").GetComponent<Text>().text = definition.description;
                row.transform.Find("Status").GetComponent<Text>().text = "Cost: " + definition.initialCost + (i < run.Length ? " MINERALS" : " MP");
            }
            content.sizeDelta = new Vector2(content.sizeDelta.x, 108 * (run.Length + mutations.Length));
            ((Button)settings.FindProperty("attackMode").objectReferenceValue).gameObject.SetActive(false);
            var manage = (Button)settings.FindProperty("manageTurret").objectReferenceValue;
            var rect = (RectTransform)manage.transform;
            rect.anchoredPosition = new Vector2(20, -478);
            rect.sizeDelta = new Vector2(520, 34);
            manage.GetComponentInChildren<Text>().text = "SELECT BASE TURRET";
            ((Text)settings.FindProperty("summary").objectReferenceValue).text = "BASE UPGRADES / MINERALS\nMUTATION UPGRADES / MP";
            ((Text)settings.FindProperty("message").objectReferenceValue).text = "RUN: resets each planet / MUTATION: permanent. Scroll for more.";
            var notice = Find<StageHUD>().transform.Find("StagePanel/ResetNotice");
            if (notice) notice.GetComponent<Text>().text = "Keep turrets + mutations / Reset stage + run upgrades";
            var walletHUD = Find<CurrencyHUD>().transform.Find("ResourcePanel/Name2");
            if (walletHUD) walletHUD.GetComponent<Text>().text = "Mutation Points";
        }

        private static void Polish()
        {
            var hud = Find<ResearchHUD>();
            var panel = (RectTransform)hud.transform.Find("ResearchPanel");
            panel.sizeDelta = new Vector2(panel.sizeDelta.x, 520);
            panel.anchoredPosition = new Vector2(0, -34);
            panel.Find("Hint").gameObject.SetActive(false);
            foreach (var row in panel.GetComponentsInChildren<ResearchRow>(true))
                row.PurchaseButton.GetComponentInChildren<Text>().text = "UPGRADE";
            EditorSceneManager.MarkSceneDirty(hud.gameObject.scene);
            EditorSceneManager.SaveScene(hud.gameObject.scene);
        }

        [MenuItem("Tools/SpartaPlanet/Verify Stage Growth and Mutations")]
        public static void Verify()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                return;
            if (!Find<RunUpgradeManager>())
                throw new InvalidOperationException("Install stage growth first.");
            Directory.CreateDirectory(Output);
            string save = Path.Combine(Application.persistentDataPath, "SpartaPlanet.Progress.v1.Verification.json");
            foreach (string suffix in new[] { "", ".bak", ".tmp", ".reset" })
                if (File.Exists(save + suffix)) File.Delete(save + suffix);
            PlayerPrefs.DeleteKey("SpartaPlanet.Turrets.v1.Verification");
            PlayerPrefs.DeleteKey("SpartaPlanet.Research.v1.Verification");
            SessionState.SetInt(ResearchTools.PhaseKey, 0);
            SessionState.SetInt(SaveTools.PhaseKey, 0);
            SessionState.SetBool(ResearchTools.TestKey, true);
            SessionState.SetBool(SaveTools.TestKey, true);
            SessionState.SetString("SpartaPlanet.Growth.Checks", "");
            SessionState.SetInt(PhaseKey, 1);
            EditorApplication.isPlaying = true;
        }
    }
}
