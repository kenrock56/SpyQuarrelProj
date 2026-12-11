using System.Collections.Generic;
using System.Linq;
using AutoSingleton;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace SpyQuarrelRuntime
{
    [Singleton]
    public class PatrolManager : NetworkBehaviour
    {
        public static PatrolManager Instance => Singleton<PatrolManager>.Instance;
        public static bool HasInstance => Singleton<PatrolManager>.HasInstance;

        public IEnumerable<PatrolRoute> PatrolPoints => Routes;
        public IReadOnlyList<PatrolRoute> Routes
        {
            get
            {
                EnsureRoutes();
                return _patrolRoutes;
            }
        }

        [SerializeField]private List<PatrolRoute> _patrolRoutes =  new List<PatrolRoute>();

        [Header("Route Selection")]
        [Tooltip("Extra distance (m) a route is treated as being away for every NPC already on it")]
        [SerializeField] private float _crowdingPenalty = 8f;
        [Tooltip("How many of the closest routes an NPC picks between when it switches")]
        [SerializeField, Min(1)] private int _nearbyRouteCount = 3;

        // Server only: how many NPCs are walking each route
        private readonly Dictionary<PatrolRoute, int> _routeOccupancy = new Dictionary<PatrolRoute, int>();

        private void Awake()
        {
            // This singleton is created before the scene loads, so routes are gathered on scene load instead
            SceneManager.sceneLoaded += OnSceneLoaded;
            SceneManager.sceneUnloaded += OnSceneUnloaded;
            RefreshRoutes();
        }

        public override void OnDestroy()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneUnloaded -= OnSceneUnloaded;
            base.OnDestroy();
        }

        private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            RefreshRoutes();
        }

        private void OnSceneUnloaded(Scene scene)
        {
            RefreshRoutes();
        }

        public void RefreshRoutes()
        {
            // Sorted by name so route indices match on every machine
            _patrolRoutes = FindObjectsByType<PatrolRoute>(FindObjectsInactive.Exclude, FindObjectsSortMode.None)
                .Where(route => route.PatrolPoints != null && route.PatrolPoints.Length > 0)
                .OrderBy(route => route.name)
                .ToList();

            var stale = _routeOccupancy.Keys.Where(route => route == null || !_patrolRoutes.Contains(route)).ToList();
            foreach (var route in stale)
            {
                _routeOccupancy.Remove(route);
            }
        }

        private void EnsureRoutes()
        {
            if (_patrolRoutes == null || _patrolRoutes.Count == 0 || _patrolRoutes.Any(route => route == null))
            {
                RefreshRoutes();
            }
        }

        public bool TryGetRandomRoute(PatrolRoute exception, out PatrolRoute route)
        {
            route = null;
            EnsureRoutes();

            if (_patrolRoutes == null || _patrolRoutes.Count == 0)
                return false;

            var availableRoutes = _patrolRoutes.ToList();

            if (exception != null)
            {
                availableRoutes.Remove(exception);
            }

            if (availableRoutes.Count == 0)
                return false;

            var randomIndex = Random.Range(0, availableRoutes.Count);

            route = availableRoutes[randomIndex];

            return true;
        }

        public bool TryGetIndexOfRoute(PatrolRoute route, out int index)
        {
            index = -1;
            if (route == null)
                return false;

            EnsureRoutes();

            if (_patrolRoutes.Contains(route))
            {
                index = _patrolRoutes.IndexOf(route);
                return true;
            }

            return false;

        }

        public bool TryGetRouteFromIndex(int index, out PatrolRoute route)
        {
            route = null;
            EnsureRoutes();

            if (_patrolRoutes == null || index < 0 || index >= _patrolRoutes.Count)
                return false;

            route = _patrolRoutes[index];
            return route != null;
        }

        #region Occupancy

        public int GetOccupancy(PatrolRoute route)
        {
            if (route == null)
                return 0;

            return _routeOccupancy.TryGetValue(route, out int count) ? count : 0;
        }

        public void AddOccupant(PatrolRoute route)
        {
            if (route == null)return;

            _routeOccupancy[route] = GetOccupancy(route) + 1;
        }

        public void RemoveOccupant(PatrolRoute route)
        {
            if (route == null)return;

            int count = GetOccupancy(route) - 1;

            if (count <= 0)
            {
                _routeOccupancy.Remove(route);
                return;
            }

            _routeOccupancy[route] = count;
        }

        public void ClearOccupancy()
        {
            _routeOccupancy.Clear();
        }

        #endregion

        #region Route Selection

        /// <summary>
        /// Best route to join from a position: close by, preferring routes with fewer NPCs.
        /// </summary>
        public bool TryGetStartingRoute(Vector3 position, out PatrolRoute route)
        {
            route = null;
            EnsureRoutes();

            if (_patrolRoutes.Count == 0)
                return false;

            route = _patrolRoutes
                .OrderBy(candidate => GetDistanceToRoute(candidate, position) + GetOccupancy(candidate) * _crowdingPenalty)
                .First();

            return true;
        }

        /// <summary>
        /// Random route among the closest few to a position (not the current one), weighted towards quieter routes.
        /// </summary>
        public bool TryGetNearbyRoute(PatrolRoute current, Vector3 position, out PatrolRoute route)
        {
            route = null;
            EnsureRoutes();

            var candidates = _patrolRoutes
                .Where(candidate => candidate != current)
                .OrderBy(candidate => GetDistanceToRoute(candidate, position))
                .Take(_nearbyRouteCount)
                .ToList();

            if (candidates.Count == 0)
                return false;

            var weights = candidates.Select(candidate => 1f / (1f + GetOccupancy(candidate))).ToList();
            float roll = Random.Range(0f, weights.Sum());

            for (int i = 0; i < candidates.Count; i++)
            {
                roll -= weights[i];

                if (roll > 0f)continue;

                route = candidates[i];
                return true;
            }

            route = candidates[candidates.Count - 1];
            return true;
        }

        public float GetDistanceToRoute(PatrolRoute route, Vector3 position)
        {
            if (route == null || route.PatrolPoints == null)
                return float.PositiveInfinity;

            float closest = float.PositiveInfinity;
            var flatPosition = new Vector2(position.x, position.z);

            foreach (var point in route.PatrolPoints)
            {
                if (point == null)continue;

                var pointPosition = point.transform.position;
                float distance = Vector2.Distance(flatPosition, new Vector2(pointPosition.x, pointPosition.z));

                if (distance < closest)
                {
                    closest = distance;
                }
            }

            return closest;
        }

        #endregion
    }
}
