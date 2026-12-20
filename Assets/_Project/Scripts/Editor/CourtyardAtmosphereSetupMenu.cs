using RTT.Data;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using static RTT.EditorTools.CourtyardWallCapper;

namespace RTT.EditorTools
{
    internal static class CourtyardAtmosphereSetupMenu
    {
        private const string Title = "配置庭院氛围";
        private const string ProfilePath = "Assets/_Project/Settings/Courtyard_PostProcess.asset";

        [MenuItem("Tools/RTT/氛围/一键配置后处理与光影")]
        private static void Apply()
        {
            var scene = SceneManager.GetActiveScene();
            if (Application.isPlaying || SceneManager.sceneCount != 1 ||
                scene.path != "Assets/_Project/Scenes/Level_Courtyard_4Zone.scene")
            {
                Debug.LogWarning("请在编辑模式单独打开四区庭院。");
                return;
            }

            var environment = GameObject.Find("Environment");
            var sun = GameObject.Find("Directional Light")?.GetComponent<Light>();
            var camera = Camera.main;
            var data = camera != null ? camera.GetComponent<UniversalAdditionalCameraData>() : null;
            var config = AssetDatabase.LoadAssetAtPath<CameraConfigSO>(
                "Assets/_Project/Data/Courtyard_CameraConfig.asset");
            if (!environment || !sun || !data || !config || environment.transform.lossyScale != Vector3.one)
            {
                Debug.LogError("检查 Environment 的缩放、主光、主相机 URP 组件和相机配置。");
                return;
            }

            Undo.IncrementCurrentGroup();
            int group = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName(Title);
            try
            {
                var root = environment.transform;
                var volume = ComponentOn<Volume>(Child(root, "Global Volume"));
                volume.isGlobal = true;
                volume.sharedProfile = MakeProfile();
                Undo.RecordObjects(new Object[] { camera, data }, Title);
                data.renderPostProcessing = true;
                data.volumeLayerMask |= 1 << volume.gameObject.layer;
                camera.clearFlags = CameraClearFlags.SolidColor;
                camera.backgroundColor = new Color32(27, 32, 40, 255);
                var settings = new SerializedObject(config);
                settings.FindProperty("_edgeInset").floatValue = 3f;
                settings.ApplyModifiedProperties();

                Lighting(root, sun, camera.backgroundColor);
                Build(root);
                AssetDatabase.SaveAssetIfDirty(config);
                AssetDatabase.SaveAssetIfDirty(volume.sharedProfile);
                Undo.CollapseUndoOperations(group);
            }
            catch
            {
                Undo.RevertAllDownToGroup(group);
                throw;
            }
        }

        internal static T ComponentOn<T>(GameObject go) where T : Component
        {
            if (!go.TryGetComponent<T>(out var component)) component = Undo.AddComponent<T>(go);
            Undo.RecordObject(component, Title);
            return component;
        }

        private static VolumeProfile MakeProfile()
        {
            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(ProfilePath);
            if (!profile)
            {
                profile = ScriptableObject.CreateInstance<VolumeProfile>();
                AssetDatabase.CreateAsset(profile, ProfilePath);
            }
            Effect<Tonemapping>(profile).mode.Override(TonemappingMode.ACES);
            var bloom = Effect<Bloom>(profile);
            bloom.threshold.Override(0.92f);
            bloom.intensity.Override(0.28f);
            bloom.scatter.Override(0.65f);
            var vignette = Effect<Vignette>(profile);
            vignette.intensity.Override(0.22f);
            vignette.smoothness.Override(0.45f);
            var color = Effect<ColorAdjustments>(profile);
            color.contrast.Override(9f);
            color.saturation.Override(6f);
            EditorUtility.SetDirty(profile);
            return profile;
        }

        private static T Effect<T>(VolumeProfile profile) where T : VolumeComponent
        {
            if (!profile.TryGet(out T effect))
            {
                effect = profile.Add<T>();
                effect.name = typeof(T).Name;
                AssetDatabase.AddObjectToAsset(effect, profile);
            }
            else Undo.RecordObject(effect, Title);
            effect.active = true;
            EditorUtility.SetDirty(effect);
            return effect;
        }

        private static void Lighting(Transform root, Light sun, Color fog)
        {
            Undo.RecordObjects(new Object[] { sun, sun.transform }, Title);
            sun.transform.rotation = Quaternion.Euler(33, 322, 0);
            sun.color = new Color(0.73f, 0.82f, 1f);
            sun.intensity = 1.12f;
            sun.shadows = LightShadows.Soft;
            sun.shadowBias = 0.045f;
            sun.shadowNormalBias = 0.32f;

            Undo.RecordObjects(Resources.FindObjectsOfTypeAll<RenderSettings>(), Title);
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.58f, 0.64f, 0.8f);
            RenderSettings.ambientEquatorColor = new Color(0.44f, 0.46f, 0.56f);
            RenderSettings.ambientGroundColor = new Color(0.36f, 0.29f, 0.3f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = fog;
            RenderSettings.fogStartDistance = 32f;
            RenderSettings.fogEndDistance = 65f;

            var lamps = Child(root, "PassageLights").transform;
            Lamp(lamps, "Entrance", -9, -9);
            Lamp(lamps, "WestPassage", -1, -2.5f);
            Lamp(lamps, "EastPassage", 13, 2.5f);
            Lamp(lamps, "InnerCourt", -9, 11);
            Lamp(lamps, "Extraction", -25, 10);
        }

        private static void Lamp(Transform parent, string name, float x, float z)
        {
            var light = ComponentOn<Light>(Child(parent, name, typeof(Light), typeof(UniversalAdditionalLightData)));
            Undo.RecordObject(light.transform, Title);
            light.transform.position = new Vector3(x, 2.7f, z);
            light.type = LightType.Point;
            light.shadows = LightShadows.None;
            light.range = 7.5f;
            light.color = new Color(1f, 0.59f, 0.28f);
            light.intensity = 8f;
        }
    }
}
