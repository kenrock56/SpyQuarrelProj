#if UNITY_EDITOR
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace SpyQuarrelRuntime
{
    /// <summary>
    /// Dresses the SampleScene courtyard as a street festival plaza using the Simple* art packs.
    /// Everything goes under one root object so it can be undone, deleted or re-run.
    /// Placements are skipped (and logged) if they would block a patrol route, a spawn point,
    /// the singing stage, an existing object, or leave the walled area.
    /// </summary>
    public static class PlazaDresser
    {
        private const string RootName = "PlazaDressing";
        private const string LogTag = "[PlazaDresser]";

        private const string PropsPath = "Assets/SimpleProps/_Prefabs/";
        private const string InteriorsPath = "Assets/SimpleInteriorsHouses/Prefabs/";

        // Ground cube (Environment/Cube (5)) top surface
        private const float FloorY = 0.5f;

        // Walls sit at +-25, keep everything inside their inner face
        private const float AreaHalfSize = 24.3f;

        // Keep NPC patrol lanes and player spawns walkable
        private const float CorridorRadius = 1.25f;
        private const float SpawnClearRadius = 2.5f;
        private const float CorridorSampleStep = 0.25f;

        // Singing stand and the space right in front of it stays untouched
        private static readonly Rect StageZone = Rect.MinMaxRect(-24.5f, -8.5f, -14f, 8.5f);

        private struct DressingEntry
        {
            public string Group;
            public string PrefabPath;
            public Vector2 Position;
            public float Yaw;

            public DressingEntry(string group, string prefabPath, float x, float z, float yaw = 0f)
            {
                Group = group;
                PrefabPath = prefabPath;
                Position = new Vector2(x, z);
                Yaw = yaw;
            }
        }

        // Yaw assumes each prefab faces +Z. 0 = faces north, 90 = east, 180 = south, 270 = west
        private static readonly DressingEntry[] Layout =
        {
            // Fountain square, east of the plaza centre
            new("Fountain Square", PropsPath + "Fountain_Full.prefab", 6f, 6f),
            new("Fountain Square", PropsPath + "Park_bench_01.prefab", 6f, 11f, 180f),
            new("Fountain Square", PropsPath + "Park_bench_01.prefab", 2.2f, 7.5f, 90f),
            new("Fountain Square", PropsPath + "ParkPlanter_Round.prefab", 11.5f, 3f),

            // Little square in the open middle band between the patrol lanes
            new("Centre Square", PropsPath + "ParkPlanter_Square.prefab", -8f, -1f),
            new("Centre Square", PropsPath + "Park_bench_01.prefab", -8f, 2.4f, 180f),
            new("Centre Square", PropsPath + "Park_bench_01.prefab", -8f, -4.4f),

            // Food stalls along the south wall
            new("Food Stalls", PropsPath + "Cart_HotDog.prefab", 4f, -21.5f),
            new("Food Stalls", PropsPath + "Cart_IceCream.prefab", 8.5f, -21.5f),
            new("Food Stalls", PropsPath + "Cart_Donut.prefab", 13f, -21.5f),
            new("Food Stalls", PropsPath + "SignFolding_01.prefab", 6.3f, -18.5f, 20f),
            new("Food Stalls", PropsPath + "SignFolding_02.prefab", 10.8f, -18.5f, -20f),
            new("Food Stalls", PropsPath + "ParkBin_Metal.prefab", 15.3f, -19f),

            // Cafe planters next to the existing table set
            new("Cafe", PropsPath + "Planter_01.prefab", 17.5f, -6f),
            new("Cafe", PropsPath + "Planter_01.prefab", 17.5f, 1f),

            // Street furniture along the east wall
            new("East Wall", PropsPath + "VendingMachine_01_A.prefab", 23.4f, -9f, 270f),
            new("East Wall", PropsPath + "VendingMachine_02_B.prefab", 23.4f, -7.2f, 270f),
            new("East Wall", PropsPath + "ATM_A.prefab", 23.4f, -4.8f, 270f),
            new("East Wall", PropsPath + "PhoneBooth_Uk.prefab", 23.3f, 3f, 270f),
            new("East Wall", PropsPath + "PostBox.prefab", 23.4f, 6f, 270f),
            new("East Wall", PropsPath + "ParkBin_Metal.prefab", 23.4f, 8f, 270f),

            // Bus stop and benches along the north wall
            new("North Wall", PropsPath + "busStop.prefab", -14.5f, 23f, 180f),
            new("North Wall", PropsPath + "Park_bench_01.prefab", -20.5f, 23.3f, 180f),
            new("North Wall", PropsPath + "bench_Large.prefab", -8.5f, 23.3f, 180f),
            new("North Wall", PropsPath + "Planter_02.prefab", -11.3f, 23.5f),
            new("North Wall", PropsPath + "Planter_02.prefab", -17.3f, 23.5f),

            // Speaker beside the stage, facing the audience
            // (the north side of the stage is full of NPC patrol lanes, so it's left clear)
            new("Stage Dressing", InteriorsPath + "Prop_Speaker_01.prefab", -17.5f, -9.3f, 90f),

            // Street lights
            new("Lighting", PropsPath + "ParkLight_Double.prefab", 2.5f, -3f),
            new("Lighting", PropsPath + "ParkLight_Double.prefab", 2.5f, 13f),
            new("Lighting", PropsPath + "ParkLight_Double.prefab", 13f, -12f),
            new("Lighting", PropsPath + "ParkLight_Double.prefab", 21f, 0f),
            new("Lighting", PropsPath + "ParkLight_Double.prefab", -20f, -9.6f),
            new("Lighting", PropsPath + "ParkLight_Single.prefab", -2.5f, 23.4f),
            new("Lighting", PropsPath + "ParkLight_Single.prefab", -23.6f, 23.4f),
        };

        // Extra copies of the existing scene "TableSet" (table + 4 chairs)
        private const string TableSetName = "TableSet";
        private static readonly Vector2[] TableSetCopies =
        {
            new Vector2(14.5f, -2.5f),
            new Vector2(9.2f, -10f),
        };

        [MenuItem("SpyQuarrel/Dress Plaza")]
        public static void DressPlaza()
        {
            var scene = EditorSceneManager.GetActiveScene();

            var oldRoot = scene.GetRootGameObjects().FirstOrDefault(go => go.name == RootName);
            if (oldRoot != null)
            {
                Undo.DestroyObjectImmediate(oldRoot);
            }

            var root = new GameObject(RootName);
            Undo.RegisterCreatedObjectUndo(root, "Dress Plaza");

            var corridors = GetPatrolSegments();
            var spawns = GetSpawnPositions();
            var occupied = GetOccupiedBounds(root.transform);
            var groups = new Dictionary<string, Transform>();

            int placed = 0;
            int skipped = 0;

            foreach (var entry in Layout)
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(entry.PrefabPath);
                if (prefab == null)
                {
                    Debug.LogWarning($"{LogTag} Missing prefab: {entry.PrefabPath}");
                    skipped++;
                    continue;
                }

                var parent = GetGroup(root.transform, groups, entry.Group);
                var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);

                if (TryPlace(instance, entry.Position, entry.Yaw, corridors, spawns, occupied, out string reason))
                {
                    placed++;
                    continue;
                }

                Debug.Log($"{LogTag} Skipped {prefab.name} at {entry.Position}: {reason}");
                Object.DestroyImmediate(instance);
                skipped++;
            }

            var tableSet = scene.GetRootGameObjects().FirstOrDefault(go => go.name == TableSetName);
            if (tableSet != null)
            {
                var parent = GetGroup(root.transform, groups, "Cafe");

                foreach (var position in TableSetCopies)
                {
                    var copy = Object.Instantiate(tableSet, parent);
                    copy.name = TableSetName;

                    if (TryPlace(copy, position, tableSet.transform.eulerAngles.y, corridors, spawns, occupied, out string reason))
                    {
                        placed++;
                        continue;
                    }

                    Debug.Log($"{LogTag} Skipped {TableSetName} copy at {position}: {reason}");
                    Object.DestroyImmediate(copy);
                    skipped++;
                }
            }
            else
            {
                Debug.LogWarning($"{LogTag} No root '{TableSetName}' found, skipping cafe tables.");
            }

            EditorSceneManager.MarkSceneDirty(scene);
            Selection.activeGameObject = root;

            Debug.Log($"{LogTag} Placed {placed}, skipped {skipped}. Rebake the NavMesh Surface so NPCs path around the new props.");
        }

        private static Transform GetGroup(Transform root, Dictionary<string, Transform> groups, string groupName)
        {
            if (groups.TryGetValue(groupName, out var group))
                return group;

            group = new GameObject(groupName).transform;
            group.SetParent(root, false);
            groups.Add(groupName, group);

            return group;
        }

        private static bool TryPlace(
            GameObject instance,
            Vector2 position,
            float yaw,
            List<(Vector2 a, Vector2 b)> corridors,
            List<Vector2> spawns,
            List<Bounds> occupied,
            out string reason)
        {
            instance.transform.SetPositionAndRotation(
                new Vector3(position.x, FloorY, position.y),
                Quaternion.Euler(0f, yaw, 0f));

            if (!TryGetBounds(instance, out Bounds bounds))
            {
                reason = "no renderers";
                return false;
            }

            // Sit the prop on the floor whatever its pivot is
            float lift = FloorY - bounds.min.y;
            instance.transform.position += Vector3.up * lift;
            bounds.center += Vector3.up * lift;

            var footprint = Rect.MinMaxRect(bounds.min.x, bounds.min.z, bounds.max.x, bounds.max.z);

            if (footprint.xMin < -AreaHalfSize || footprint.xMax > AreaHalfSize ||
                footprint.yMin < -AreaHalfSize || footprint.yMax > AreaHalfSize)
            {
                reason = "outside the walls";
                return false;
            }

            if (footprint.Overlaps(StageZone))
            {
                reason = "inside the singing stage zone";
                return false;
            }

            if (spawns.Any(spawn => Expand(footprint, SpawnClearRadius).Contains(spawn)))
            {
                reason = "too close to a player spawn";
                return false;
            }

            if (corridors.Any(segment => SegmentHitsRect(segment.a, segment.b, Expand(footprint, CorridorRadius))))
            {
                reason = "blocks an NPC patrol route";
                return false;
            }

            if (occupied.Any(other => FlatOverlap(bounds, other)))
            {
                reason = "overlaps an existing object";
                return false;
            }

            occupied.Add(bounds);
            reason = null;
            return true;
        }

        private static bool TryGetBounds(GameObject instance, out Bounds bounds)
        {
            bounds = default;
            var renderers = instance.GetComponentsInChildren<Renderer>();

            if (renderers.Length == 0)
                return false;

            bounds = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++)
            {
                bounds.Encapsulate(renderers[i].bounds);
            }

            return true;
        }

        private static List<(Vector2 a, Vector2 b)> GetPatrolSegments()
        {
            var segments = new List<(Vector2 a, Vector2 b)>();
            var routes = Object.FindObjectsByType<PatrolRoute>(FindObjectsInactive.Include, FindObjectsSortMode.None);

            foreach (var route in routes)
            {
                var points = route.PatrolPoints != null && route.PatrolPoints.Length > 0
                    ? route.PatrolPoints
                    : route.GetComponentsInChildren<PatrolPoint>(true);

                var flat = points
                    .Where(point => point != null)
                    .Select(point => new Vector2(point.transform.position.x, point.transform.position.z))
                    .ToList();

                // NPCs loop back from the last point to the first, so include the closing segment
                for (int i = 0; i < flat.Count; i++)
                {
                    segments.Add((flat[i], flat[(i + 1) % flat.Count]));
                }
            }

            if (segments.Count == 0)
            {
                Debug.LogWarning($"{LogTag} No patrol routes found, nothing will be kept clear for NPCs.");
            }

            return segments;
        }

        private static List<Vector2> GetSpawnPositions()
        {
            return Object.FindObjectsByType<PlayerSpawnPoint>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                .Select(spawn => new Vector2(spawn.transform.position.x, spawn.transform.position.z))
                .ToList();
        }

        private static List<Bounds> GetOccupiedBounds(Transform ignoreRoot)
        {
            var occupied = new List<Bounds>();
            var renderers = Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None);

            foreach (var renderer in renderers)
            {
                if (!renderer.enabled)continue;
                if (renderer.transform.IsChildOf(ignoreRoot))continue;

                var bounds = renderer.bounds;

                // Ignore the ground, the walls and flat things like rugs
                if (bounds.size.x > 30f || bounds.size.z > 30f)continue;
                if (bounds.max.y <= FloorY + 0.15f)continue;

                occupied.Add(bounds);
            }

            return occupied;
        }

        private static bool FlatOverlap(Bounds a, Bounds b)
        {
            return a.min.x < b.max.x && a.max.x > b.min.x &&
                   a.min.z < b.max.z && a.max.z > b.min.z;
        }

        private static Rect Expand(Rect rect, float amount)
        {
            return Rect.MinMaxRect(rect.xMin - amount, rect.yMin - amount, rect.xMax + amount, rect.yMax + amount);
        }

        private static bool SegmentHitsRect(Vector2 a, Vector2 b, Rect rect)
        {
            float length = Vector2.Distance(a, b);
            int steps = Mathf.Max(1, Mathf.CeilToInt(length / CorridorSampleStep));

            for (int i = 0; i <= steps; i++)
            {
                if (rect.Contains(Vector2.Lerp(a, b, (float)i / steps)))
                    return true;
            }

            return false;
        }
    }
}
#endif
