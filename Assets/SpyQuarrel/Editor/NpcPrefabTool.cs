#if UNITY_EDITOR
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace SpyQuarrelRuntime
{
    /// <summary>
    /// Turns the scene's networked "Npc" object into a prefab, giving it a NetworkHealthComponent
    /// first so the health lives on the prefab asset (same setup as the Spy prefab).
    /// The scene object is kept and connected to the new prefab.
    /// </summary>
    public static class NpcPrefabTool
    {
        private const string LogTag = "[NpcPrefabTool]";
        private const string NpcName = "Npc";
        private const string PrefabFolder = "Assets/SpyQuarrel/Prefabs/NPCs";
        private const string PrefabName = "NetworkNpc.prefab";
        private const string HealthFieldName = "_healthComponent";

        [MenuItem("SpyQuarrel/Make Npc Prefab")]
        public static void MakeNpcPrefab()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                Debug.LogError($"{LogTag} Exit Play mode first.");
                return;
            }

            var scene = EditorSceneManager.GetActiveScene();

            var npc = scene.GetRootGameObjects()
                .Where(go => go.name == NpcName)
                .Select(go => go.GetComponent<NPCharacter>())
                .FirstOrDefault(character => character != null);

            if (npc == null)
            {
                Debug.LogError($"{LogTag} No root '{NpcName}' object with an NPCharacter found in {scene.name}.");
                return;
            }

            if (PrefabUtility.IsPartOfPrefabInstance(npc.gameObject))
            {
                Debug.LogWarning($"{LogTag} '{NpcName}' is already a prefab instance: {PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(npc.gameObject)}", npc);
                return;
            }

            AddHealthComponent(npc);

            string path = AssetDatabase.GenerateUniqueAssetPath($"{PrefabFolder}/{PrefabName}");

            var prefab = PrefabUtility.SaveAsPrefabAssetAndConnect(npc.gameObject, path, InteractionMode.UserAction, out bool success);

            if (!success || prefab == null)
            {
                Debug.LogError($"{LogTag} Failed to save prefab at {path}.");
                return;
            }

            EditorSceneManager.MarkSceneDirty(scene);
            EditorGUIUtility.PingObject(prefab);
            Selection.activeGameObject = npc.gameObject;

            Debug.Log($"{LogTag} Saved '{NpcName}' as {path} with a NetworkHealthComponent. Save the scene to keep the prefab link.", prefab);
        }

        private static void AddHealthComponent(NPCharacter npc)
        {
            var health = npc.GetComponent<NetworkHealthComponent>();

            if (health == null)
            {
                // Same GameObject as NPCharacter, matching how SpyCharacter 1 is set up
                health = Undo.AddComponent<NetworkHealthComponent>(npc.gameObject);
                Debug.Log($"{LogTag} Added NetworkHealthComponent to '{NpcName}'.", npc);
            }

            var serializedNpc = new SerializedObject(npc);
            var healthField = serializedNpc.FindProperty(HealthFieldName);

            if (healthField == null)
            {
                Debug.LogWarning($"{LogTag} NPCharacter has no '{HealthFieldName}' field to assign.", npc);
                return;
            }

            healthField.objectReferenceValue = health;
            serializedNpc.ApplyModifiedProperties();
        }
    }
}
#endif
