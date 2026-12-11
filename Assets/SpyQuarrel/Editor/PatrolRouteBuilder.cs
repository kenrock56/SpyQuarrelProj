#if UNITY_EDITOR
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;

namespace SpyQuarrelRuntime
{
    /// <summary>
    /// Rebuilds the patrol routes in SampleScene as looping routes around the plaza's landmarks.
    /// Replaces every route under the "PatrolRoutes" object (undoable), snaps points onto the NavMesh
    /// and checks every leg of every loop can be walked. Bake the NavMesh Surface first.
    /// </summary>
    public static class PatrolRouteBuilder
    {
        private const string LogTag = "[PatrolRouteBuilder]";
        private const string RoutesRootName = "PatrolRoutes";
        private const string PointsFieldName = "_patrolPoints";

        // Ground cube (Environment/Cube (5)) top surface
        private const float FloorY = 0.5f;
        private const float NavMeshSnapRadius = 1.5f;

        // Loops of (x, z) world positions, walked in order and back to the first point
        private static readonly (string Name, Vector2[] Points)[] Layout =
        {
            ("Route_StageAudience", new[]
            {
                new Vector2(-16.5f, -5.5f), new Vector2(-16.5f, 5.5f), new Vector2(-13.5f, 7f),
                new Vector2(-9f, 4f), new Vector2(-9f, -4.5f), new Vector2(-13.5f, -6f),
            }),
            ("Route_Fountain", new[]
            {
                new Vector2(-13.5f, -9.3f), new Vector2(-12f, -13.5f), new Vector2(-8.2f, -15f), new Vector2(-4.4f, -13.5f),
                new Vector2(-2.9f, -9.3f), new Vector2(-4.4f, -5.2f), new Vector2(-8.2f, -3.9f), new Vector2(-12f, -5.2f),
            }),
            ("Route_SouthWest", new[]
            {
                new Vector2(-21.5f, -9.5f), new Vector2(-21.5f, -21.5f), new Vector2(-14.5f, -21.5f),
                new Vector2(-14.5f, -16f), new Vector2(-18f, -12.5f),
            }),
            ("Route_FoodStalls", new[]
            {
                new Vector2(-1f, -17f), new Vector2(3f, -19.8f), new Vector2(14.8f, -19.8f),
                new Vector2(15.4f, -16.8f), new Vector2(12f, -14.8f), new Vector2(4f, -14.5f),
            }),
            ("Route_Cafe", new[]
            {
                new Vector2(7.3f, -0.6f), new Vector2(12.4f, -0.6f), new Vector2(18.9f, -0.9f),
                new Vector2(18.9f, -8.6f), new Vector2(12.6f, -7.6f), new Vector2(7.3f, -7.6f),
            }),
            ("Route_EastWall", new[]
            {
                new Vector2(21.2f, -10.5f), new Vector2(21.2f, -2.2f), new Vector2(19.6f, 2f),
                new Vector2(21.2f, 8.6f), new Vector2(19.4f, 9.4f), new Vector2(19.6f, -9.8f),
            }),
            ("Route_FountainSquare", new[]
            {
                new Vector2(4.6f, 3.6f), new Vector2(9f, 6.6f), new Vector2(15f, 6.2f),
                new Vector2(15f, 9.2f), new Vector2(8.2f, 9f), new Vector2(3.6f, 8.4f),
            }),
            ("Route_NorthWest", new[]
            {
                new Vector2(-21.5f, 9.5f), new Vector2(-21.5f, 20.3f), new Vector2(-14.2f, 20.3f), new Vector2(-14.6f, 10.6f),
            }),
            ("Route_NorthCentre", new[]
            {
                new Vector2(-10.2f, 9.6f), new Vector2(-10.2f, 20.3f), new Vector2(-4f, 21.2f),
                new Vector2(0.4f, 18f), new Vector2(0.4f, 10.6f), new Vector2(-5f, 8.6f),
            }),
            ("Route_NorthEast", new[]
            {
                new Vector2(1.2f, 14.8f), new Vector2(1.2f, 21.4f), new Vector2(8.8f, 21.4f), new Vector2(8.8f, 13.8f),
            }),
        };

        [MenuItem("SpyQuarrel/Build Patrol Routes")]
        public static void BuildPatrolRoutes()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                Debug.LogError($"{LogTag} Exit Play mode first.");
                return;
            }

            var scene = EditorSceneManager.GetActiveScene();
            var root = scene.GetRootGameObjects().FirstOrDefault(go => go.name == RoutesRootName);

            if (root == null)
            {
                root = new GameObject(RoutesRootName);
                Undo.RegisterCreatedObjectUndo(root, "Build Patrol Routes");
            }

            Undo.RecordObject(root.transform, "Build Patrol Routes");
            root.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            root.transform.localScale = Vector3.one;

            // Old routes go, anything referencing them (e.g. an NPC's starting route) is reassigned at runtime
            var oldRoutes = root.transform.Cast<Transform>().Select(child => child.gameObject).ToList();
            foreach (var oldRoute in oldRoutes)
            {
                Undo.DestroyObjectImmediate(oldRoute);
            }

            bool hasNavMesh = NavMesh.CalculateTriangulation().vertices.Length > 0;
            if (!hasNavMesh)
            {
                Debug.LogWarning($"{LogTag} No baked NavMesh found, points were not snapped or checked. Bake the NavMesh Surface and run this again.");
            }

            int warnings = 0;

            foreach (var (routeName, points) in Layout)
            {
                warnings += BuildRoute(root.transform, routeName, points, hasNavMesh);
            }

            EditorSceneManager.MarkSceneDirty(scene);
            Selection.activeGameObject = root;

            Debug.Log($"{LogTag} Built {Layout.Length} routes ({Layout.Sum(route => route.Points.Length)} points) with {warnings} warnings. Save the scene to keep them.");
        }

        private static int BuildRoute(Transform root, string routeName, Vector2[] points, bool hasNavMesh)
        {
            int warnings = 0;

            var routeObject = new GameObject(routeName);
            Undo.RegisterCreatedObjectUndo(routeObject, "Build Patrol Routes");
            routeObject.transform.SetParent(root, false);

            var center = new Vector3(points.Average(point => point.x), FloorY, points.Average(point => point.y));
            routeObject.transform.position = center;

            var route = routeObject.AddComponent<PatrolRoute>();
            var patrolPoints = new List<PatrolPoint>();

            for (int i = 0; i < points.Length; i++)
            {
                var position = new Vector3(points[i].x, FloorY, points[i].y);

                if (hasNavMesh)
                {
                    if (NavMesh.SamplePosition(position, out NavMeshHit hit, NavMeshSnapRadius, NavMesh.AllAreas))
                    {
                        position = hit.position;
                    }
                    else
                    {
                        Debug.LogWarning($"{LogTag} {routeName} point {i} at {points[i]} is not near the NavMesh.");
                        warnings++;
                    }
                }

                var pointObject = new GameObject($"Point [{i}]");
                pointObject.transform.SetParent(routeObject.transform, false);
                pointObject.transform.position = position;

                patrolPoints.Add(pointObject.AddComponent<PatrolPoint>());
            }

            var serializedRoute = new SerializedObject(route);
            var pointsField = serializedRoute.FindProperty(PointsFieldName);

            if (pointsField == null)
            {
                Debug.LogError($"{LogTag} PatrolRoute has no '{PointsFieldName}' field.");
                return warnings + 1;
            }

            pointsField.arraySize = patrolPoints.Count;
            for (int i = 0; i < patrolPoints.Count; i++)
            {
                pointsField.GetArrayElementAtIndex(i).objectReferenceValue = patrolPoints[i];
            }

            serializedRoute.ApplyModifiedPropertiesWithoutUndo();

            if (!hasNavMesh)
                return warnings;

            // Every leg of the loop, including last point back to the first
            var path = new NavMeshPath();
            for (int i = 0; i < patrolPoints.Count; i++)
            {
                var from = patrolPoints[i].transform.position;
                var to = patrolPoints[(i + 1) % patrolPoints.Count].transform.position;

                if (NavMesh.CalculatePath(from, to, NavMesh.AllAreas, path) && path.status == NavMeshPathStatus.PathComplete)
                    continue;

                Debug.LogWarning($"{LogTag} {routeName} can't walk from point {i} to point {(i + 1) % patrolPoints.Count}.", routeObject);
                warnings++;
            }

            return warnings;
        }
    }
}
#endif
