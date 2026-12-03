using System;
using System.IO;
using System.Linq;
using SpartaPlanet.Combat;
using UnityEditor;
using UnityEngine;

namespace SpartaPlanet.Editor
{
    /// <summary>Editor creation uses concrete components; runtime code keeps the common contracts.</summary>
    internal static class CombatEditorTypes
    {
        internal static string PrefabPath(string name)
        {
            var paths = AssetDatabase.FindAssets(name + " t:Prefab", new[] { "Assets" })
                .Select(AssetDatabase.GUIDToAssetPath)
                .Where(path => Path.GetFileNameWithoutExtension(path) == name).ToArray();
            if (paths.Length != 1)
                throw new InvalidOperationException("Expected exactly one prefab: " + name);
            return paths[0];
        }
        internal static Monster AddMonster(GameObject owner, MonsterKind kind, bool fragment)
        {
            return kind == MonsterKind.Splitter && !fragment
                ? owner.AddComponent<SplitterMonster>() : owner.AddComponent<MeleeMonster>();
        }

        internal static BaseTurret AddTurret(GameObject owner, TurretKind kind)
        {
            switch (kind)
            {
                case TurretKind.Basic: return owner.AddComponent<BasicTurret>();
                case TurretKind.Explosive: return owner.AddComponent<ExplosiveTurret>();
                case TurretKind.Chain: return owner.AddComponent<ChainTurret>();
                case TurretKind.Slow: return owner.AddComponent<SlowTurret>();
                default: throw new ArgumentOutOfRangeException(nameof(kind));
            }
        }

        internal static TurretBullet BulletPrefab(TurretKind kind)
        {
            string name;
            switch (kind)
            {
                case TurretKind.Basic: name = "TurretBullet"; break;
                case TurretKind.Explosive: name = "ExplosiveBullet"; break;
                case TurretKind.Chain: name = "ChainBullet"; break;
                default: throw new ArgumentOutOfRangeException(nameof(kind));
            }
            return AssetDatabase.LoadAssetAtPath<TurretBullet>(CombatEditorTypes.PrefabPath(name));
        }

        internal static void EnsureBulletPrefabs()
        {
            foreach (var kind in new[] { TurretKind.Explosive, TurretKind.Chain })
            {
                string name = kind == TurretKind.Explosive ? "ExplosiveBullet" : "ChainBullet";
                string path = "Assets/Prefabs/Bullet/" + name + ".prefab";
                if (AssetDatabase.LoadAssetAtPath<GameObject>(path))
                    continue;

                var root = PrefabUtility.LoadPrefabContents(CombatEditorTypes.PrefabPath("TurretBullet"));
                try
                {
                    UnityEngine.Object.DestroyImmediate(root.GetComponent<TurretBullet>());
                    root.name = name;
                    if (kind == TurretKind.Explosive) root.AddComponent<ExplosiveBullet>();
                    else root.AddComponent<ChainBullet>();
                    PrefabUtility.SaveAsPrefabAsset(root, path);
                }
                finally { PrefabUtility.UnloadPrefabContents(root); }
            }
        }

        // Used only when a setup tool creates a NEW slow prefab from a basic turret template.
        internal static SlowTurret ReplaceWithSlow(BaseTurret original)
        {
            string settings = EditorJsonUtility.ToJson(original);
            var owner = original.gameObject;
            UnityEngine.Object.DestroyImmediate(original);
            var slow = owner.AddComponent<SlowTurret>();
            EditorJsonUtility.FromJsonOverwrite(settings, slow);
            return slow;
        }
    }
}
