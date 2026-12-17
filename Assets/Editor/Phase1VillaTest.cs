using System.Collections.Generic;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace TheBungalow.Editor
{
    /// <summary>
    /// TEMPORARY helper: copies the assembled Villa objects from the package's sample scene into World_Main
    /// (under one parent called TEMP_VillaTest) so we can compare their footprint with the clearing.
    /// Run "Remove Test Villas" to delete them again. Nothing in the package is modified.
    /// </summary>
    public static class Phase1VillaTest
    {
        private const string SourceScene = "Assets/Flooded_Grounds/Scenes/PreAsembeld_Buildings.unity";
        private const string ParentName = "TEMP_VillaTest";

        [MenuItem("TheBungalow/Phase 1/Place Test Villas In Clearing")]
        public static void PlaceTestVillas()
        {
            Scene world = SceneManager.GetActiveScene();
            if (!world.path.EndsWith("World_Main.unity"))
            {
                Debug.LogError("[VillaTest] Please open Assets/Scenes/World_Main.unity first.");
                return;
            }

            RemoveTestVillas();

            Terrain terrain = Object.FindAnyObjectByType<Terrain>();
            Vector3 center = new Vector3(245f, 0f, 725f);
            float groundY = terrain != null ? terrain.SampleHeight(center) : 24.5f;

            Scene src = EditorSceneManager.OpenScene(SourceScene, OpenSceneMode.Additive);
            List<GameObject> sources = new List<GameObject>();
            foreach (GameObject root in src.GetRootGameObjects())
            {
                CollectVillas(root.transform, sources);
            }

            GameObject parent = new GameObject(ParentName);
            SceneManager.MoveGameObjectToScene(parent, world);
            parent.transform.position = Vector3.zero;

            StringBuilder report = new StringBuilder("[VillaTest] Villa footprints (width X, height Y, depth Z in metres):\n");
            float cursorX = center.x - 45f;

            sources.Sort((a, b) => string.CompareOrdinal(a.name, b.name));
            foreach (GameObject s in sources)
            {
                Bounds b = GetBounds(s);
                GameObject copy = Object.Instantiate(s);
                copy.name = s.name + "_TEST";
                SceneManager.MoveGameObjectToScene(copy, world);
                copy.transform.SetParent(parent.transform, true);

                // Put the villa's centre at cursorX, base on the ground, facing the road (south side)
                Bounds cb = GetBounds(copy);
                Vector3 offset = new Vector3(cursorX - cb.center.x, groundY - cb.min.y, center.z - cb.center.z);
                copy.transform.position += offset;
                cursorX += b.size.x + 8f;

                report.AppendLine($"  {s.name}: {b.size.x:F1} x {b.size.y:F1} x {b.size.z:F1}");
            }

            EditorSceneManager.CloseScene(src, true);
            EditorSceneManager.MarkSceneDirty(world);
            Debug.Log(report.ToString());
            Debug.Log($"[VillaTest] Placed {sources.Count} test villas. Clearing is ~104m x 104m. Use 'Remove Test Villas' to delete them.");
        }

        [MenuItem("TheBungalow/Phase 1/Remove Test Villas")]
        public static void RemoveTestVillas()
        {
            GameObject existing = GameObject.Find(ParentName);
            while (existing != null)
            {
                Object.DestroyImmediate(existing);
                existing = GameObject.Find(ParentName);
            }
            EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
        }

        private static void CollectVillas(Transform t, List<GameObject> result)
        {
            if (t.name.StartsWith("Pref_Villa"))
            {
                result.Add(t.gameObject);
                return;
            }
            foreach (Transform child in t)
            {
                CollectVillas(child, result);
            }
        }

        private static Bounds GetBounds(GameObject go)
        {
            Renderer[] renderers = go.GetComponentsInChildren<Renderer>();
            if (renderers.Length == 0) return new Bounds(go.transform.position, Vector3.one);
            Bounds b = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++) b.Encapsulate(renderers[i].bounds);
            return b;
        }
    }
}
