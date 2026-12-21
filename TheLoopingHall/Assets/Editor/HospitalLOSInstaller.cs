using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using TheLoopingHall.Environment;

namespace TheLoopingHall.Editor
{
    /// <summary>
    /// Installs the real-time 2D Line-of-Sight solid-black room occlusion system
    /// into AbandonedHospital.unity without altering gameplay, lighting, or collisions.
    /// Automatically applies once after script compilation when Unity Editor is already open.
    /// </summary>
    [InitializeOnLoad]
    public static class HospitalLOSInstaller
    {
        private const string ScenePath = "Assets/Scenes/Hospital/AbandonedHospital.unity";
        private const string ShaderPath = "Assets/Art/Lighting/LineOfSightOcclusion.shader";
        private const string MaterialPath = "Assets/Art/Lighting/M_LineOfSightBlack.mat";
        private const string WallsLayerName = "Walls";
        private const int WallsLayerIndex = 6;
        private const string InstalledPrefKey = "TheLoopingHall_LOS_Installed_v1";

        static HospitalLOSInstaller()
        {
            EditorApplication.delayCall += AutoInstallOnce;
        }

        private static void AutoInstallOnce()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            if (EditorPrefs.GetBool(InstalledPrefKey, false)) return;

            Scene active = SceneManager.GetActiveScene();
            if (active.IsValid() && active.path == ScenePath)
            {
                if (GameObject.Find("LineOfSightOcclusion") != null)
                {
                    EditorPrefs.SetBool(InstalledPrefKey, true);
                    return;
                }
                InstallIntoScene(active, saveScene: true);
                EditorPrefs.SetBool(InstalledPrefKey, true);
            }
        }

        [MenuItem("Tools/The Looping Hall/Install Line-of-Sight Room Occlusion")]
        public static void InstallLineOfSight()
        {
            Debug.Log("[LOSInstaller] Installing 2D Line-of-Sight black room occlusion...");

            Scene active = SceneManager.GetActiveScene();
            Scene targetScene = (active.IsValid() && active.path == ScenePath)
                ? active
                : EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);

            if (!targetScene.IsValid())
            {
                Debug.LogError("[LOSInstaller] Failed to open scene: " + ScenePath);
                return;
            }

            InstallIntoScene(targetScene, saveScene: true);
            EditorPrefs.SetBool(InstalledPrefKey, true);
        }

        private static void InstallIntoScene(Scene scene, bool saveScene)
        {
            EnsureWallsLayerExists();
            Material mat = CreateOrLoadOcclusionMaterial();

            // Put Collision_Tilemap on dedicated Walls layer (all layers still collide in Physics2D matrix)
            GameObject wallObj = GameObject.Find("Collision_Tilemap");
            CompositeCollider2D wallComp = null;
            if (wallObj != null)
            {
                wallObj.layer = WallsLayerIndex;
                wallComp = wallObj.GetComponent<CompositeCollider2D>();
                EditorUtility.SetDirty(wallObj);
            }
            else
            {
                Debug.LogError("[LOSInstaller] Collision_Tilemap not found!");
            }

            GameObject player = GameObject.Find("Player");
            if (player == null)
            {
                Debug.LogError("[LOSInstaller] Player not found!");
            }

            GameObject existing = GameObject.Find("LineOfSightOcclusion");
            if (existing != null)
            {
                UnityEngine.Object.DestroyImmediate(existing);
            }

            GameObject losObj = new GameObject("LineOfSightOcclusion");
            losObj.AddComponent<MeshFilter>();
            var mr = losObj.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.sortingLayerName = "Decor";
            mr.sortingOrder = 10000;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;

            var los = losObj.AddComponent<PlayerLineOfSight2D>();
            los.Configure(
                player != null ? player.transform : null,
                wallComp,
                1 << WallsLayerIndex);

            EditorSceneManager.MarkSceneDirty(scene);
            if (saveScene)
            {
                EditorSceneManager.SaveScene(scene, ScenePath);
            }
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            Debug.Log($"[LOSInstaller] Installed LineOfSightOcclusion (WallsLayer={LayerMask.LayerToName(WallsLayerIndex)}, WallColliderOK={wallComp != null}, MaterialOK={mat != null}, PlayerOK={player != null})!");
        }

        private static void EnsureWallsLayerExists()
        {
            var assets = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset");
            if (assets == null || assets.Length == 0) return;

            var tagManager = new SerializedObject(assets[0]);
            var layersProp = tagManager.FindProperty("layers");
            if (layersProp != null && layersProp.arraySize > WallsLayerIndex)
            {
                var slot = layersProp.GetArrayElementAtIndex(WallsLayerIndex);
                if (string.IsNullOrEmpty(slot.stringValue))
                {
                    slot.stringValue = WallsLayerName;
                    tagManager.ApplyModifiedPropertiesWithoutUndo();
                    Debug.Log($"[LOSInstaller] Registered layer {WallsLayerIndex} as '{WallsLayerName}' in TagManager.asset.");
                }
            }
        }

        private static Material CreateOrLoadOcclusionMaterial()
        {
            Shader shader = AssetDatabase.LoadAssetAtPath<Shader>(ShaderPath);
            if (shader == null)
            {
                shader = Shader.Find("TheLoopingHall/LineOfSightOcclusion");
            }

            Material mat = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
            if (mat == null)
            {
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, MaterialPath);
            }
            else if (shader != null)
            {
                mat.shader = shader;
            }

            mat.SetColor("_Color", Color.black);
            EditorUtility.SetDirty(mat);
            return mat;
        }
    }
}
