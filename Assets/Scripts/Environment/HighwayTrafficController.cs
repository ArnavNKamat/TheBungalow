using System.Collections.Generic;
using UnityEngine;

namespace TheBungalow.Environment
{
    /// <summary>
    /// Spawns very sparse, lonely ambient traffic along Main_Highway (X = 820, Z = 0..1000).
    /// Cars emerge naturally out of the distant overcast fog, drive along their lane at realistic highway speed,
    /// and disappear back into the fog before reaching the end of the road.
    /// </summary>
    public class HighwayTrafficController : MonoBehaviour
    {
        [Header("Highway Geometry")]
        [Tooltip("Center X coordinate of Main_Highway in world space.")]
        public float highwayCenterX = 820f;

        [Tooltip("Half-lane offset from highway center (right-hand traffic: +offset northbound, -offset southbound).")]
        public float laneOffset = 2.05f;

        [Tooltip("South start/end Z coordinate (deep inside fog).")]
        public float startZ = 12f;

        [Tooltip("North start/end Z coordinate (deep inside fog).")]
        public float endZ = 988f;

        [Tooltip("Vertical offset above terrain/asphalt surface.")]
        public float roadSurfaceOffset = 0.055f;

        [Header("Sparse Traffic Timing")]
        [Tooltip("Short delay before the very first car appears so you can confirm traffic is working in Play mode.")]
        public float initialSpawnDelay = 4f;

        [Tooltip("Minimum seconds between passing cars (very sparse remote highway).")]
        public float minSpawnInterval = 28f;

        [Tooltip("Maximum seconds between passing cars.")]
        public float maxSpawnInterval = 65f;

        [Tooltip("Maximum simultaneous vehicles allowed along the entire 1km highway.")]
        public int maxActiveCars = 2;

        [Header("Vehicle Speed (m/s)")]
        public float minSpeed = 16f;
        public float maxSpeed = 23f;

        [Header("Vehicle Prefabs (URP Ready)")]
        public GameObject[] vehiclePrefabs;

        private class ActiveCar
        {
            public GameObject Go;
            public float DirectionZ; // +1 = Northbound, -1 = Southbound
            public float Speed;
            public float LaneX;
        }

        private readonly List<ActiveCar> activeCars = new List<ActiveCar>();
        private Terrain terrain;
        private float spawnTimer;

        private void Start()
        {
            // Pick the exact Terrain whose world X/Z bounds contain Main_Highway (so multi-terrain scenes
            // like East_Forest_Expansion_Terrain never cause cars to sample the wrong terrain and fly!)
            terrain = FindHighwayTerrain();
            spawnTimer = Mathf.Max(0.5f, initialSpawnDelay);
        }

        private Terrain FindHighwayTerrain()
        {
            float midZ = (startZ + endZ) * 0.5f;
            Terrain[] all = Terrain.activeTerrains;
            if (all != null)
            {
                foreach (Terrain t in all)
                {
                    if (t == null || t.terrainData == null) continue;
                    Vector3 p = t.transform.position;
                    Vector3 s = t.terrainData.size;
                    if (highwayCenterX >= p.x && highwayCenterX <= p.x + s.x &&
                        midZ >= p.z && midZ <= p.z + s.z)
                    {
                        return t;
                    }
                }
            }
            return FindAnyObjectByType<Terrain>();
        }

        private void Update()
        {
            float dt = Time.deltaTime;

            // Move active vehicles smoothly along their lane and despawn when swallowed by fog at the road ends
            for (int i = activeCars.Count - 1; i >= 0; i--)
            {
                ActiveCar car = activeCars[i];
                if (car.Go == null)
                {
                    activeCars.RemoveAt(i);
                    continue;
                }

                Vector3 pos = car.Go.transform.position;
                pos.z += car.DirectionZ * car.Speed * dt;
                pos.x = car.LaneX;
                pos.y = SampleRoadY(pos.x, pos.z);
                car.Go.transform.position = pos;

                // Orient pitch smoothly along road slope
                float aheadZ = Mathf.Clamp(pos.z + car.DirectionZ * 2.5f, startZ, endZ);
                float aheadY = SampleRoadY(pos.x, aheadZ);
                Vector3 fwd = new Vector3(0f, aheadY - pos.y, aheadZ - pos.z);
                if (fwd.sqrMagnitude > 0.0001f)
                {
                    car.Go.transform.rotation = Quaternion.LookRotation(fwd.normalized, Vector3.up);
                }

                bool reachedEnd = (car.DirectionZ > 0f && pos.z >= endZ) || (car.DirectionZ < 0f && pos.z <= startZ);
                if (reachedEnd)
                {
                    Destroy(car.Go);
                    activeCars.RemoveAt(i);
                }
            }

            // Very sparse spawn timer
            if (vehiclePrefabs == null || vehiclePrefabs.Length == 0) return;

            spawnTimer -= dt;
            if (spawnTimer <= 0f)
            {
                if (activeCars.Count < maxActiveCars)
                {
                    SpawnSparseVehicle();
                }
                spawnTimer = Random.Range(minSpawnInterval, maxSpawnInterval);
            }
        }

        private void SpawnSparseVehicle()
        {
            // Choose direction; avoid spawning right next to the active camera if camera is near one end
            float dirZ = Random.value > 0.5f ? 1f : -1f;
            Camera cam = Camera.main;
            if (cam != null)
            {
                float camZ = cam.transform.position.z;
                if (dirZ > 0f && Mathf.Abs(camZ - startZ) < 160f) dirZ = -1f;
                else if (dirZ < 0f && Mathf.Abs(camZ - endZ) < 160f) dirZ = 1f;
            }

            float laneX = dirZ > 0f ? (highwayCenterX + laneOffset) : (highwayCenterX - laneOffset);
            float spawnZ = dirZ > 0f ? startZ : endZ;

            // Ensure generous spacing from any existing vehicle in the same lane
            foreach (ActiveCar existing in activeCars)
            {
                if (existing.Go != null && Mathf.Approximately(existing.DirectionZ, dirZ))
                {
                    if (Mathf.Abs(existing.Go.transform.position.z - spawnZ) < 220f)
                    {
                        return;
                    }
                }
            }

            GameObject prefab = vehiclePrefabs[Random.Range(0, vehiclePrefabs.Length)];
            if (prefab == null) return;

            float y = SampleRoadY(laneX, spawnZ);
            Quaternion rot = dirZ > 0f ? Quaternion.identity : Quaternion.Euler(0f, 180f, 0f);
            GameObject inst = Instantiate(prefab, new Vector3(laneX, y, spawnZ), rot, transform);
            inst.name = $"Traffic_{prefab.name}";

            activeCars.Add(new ActiveCar
            {
                Go = inst,
                DirectionZ = dirZ,
                Speed = Random.Range(minSpeed, maxSpeed),
                LaneX = laneX
            });
        }

        private float SampleRoadY(float x, float z)
        {
            if (terrain != null)
            {
                return terrain.SampleHeight(new Vector3(x, 0f, z)) + terrain.transform.position.y + roadSurfaceOffset;
            }
            return 20.4f + roadSurfaceOffset;
        }
    }
}
