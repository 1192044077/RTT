using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace RTT.EditorTools
{
    internal static class CourtyardWallCapper
    {
        internal static void Build(Transform environment)
        {
            var stone = MaterialFor("Courtyard_Cap", new Color(0.46f, 0.46f, 0.52f));
            var ground = MaterialFor("Courtyard_Backdrop", new Color(0.145f, 0.175f, 0.22f));
            var horizon = MaterialFor("Courtyard_Horizon", RenderSettings.fogColor, true);
            Slab(environment, "OuterBackdrop", horizon, -74, 66, -70, 70, -0.05f);

            // The original ground extends 2.4 m beyond the outer wall on all sides.
            var rim = Child(environment, "OuterFoundation").transform;
            Slab(rim, "North", ground, -31.1f, 23.1f, 18.3f, 21.1f, 0.06f);
            Slab(rim, "South", ground, -31.1f, 23.1f, -21.1f, -18.3f, 0.06f);
            Slab(rim, "West", ground, -31.1f, -28.3f, -18.3f, 18.3f, 0.06f);
            Slab(rim, "East", ground, 20.3f, 23.1f, -18.3f, 18.3f, 0.06f);

            // Four-zone layout. Stop each slab at the centre of the corridor wall.
            var caps = Child(environment, "WallCaps").transform;
            Slab(caps, "West", stone, -28, -2.3f, -1.7f, 1.7f);
            Slab(caps, "Middle", stone, 2.3f, 9.7f, -1.7f, 1.7f);
            Slab(caps, "East", stone, 14.3f, 20, -1.7f, 1.7f);
            Slab(caps, "South", stone, -7.7f, -4.3f, -18, -12.3f);
            Slab(caps, "SouthInner", stone, -7.7f, -4.3f, -7.7f, -1.7f);
            Slab(caps, "NorthInner", stone, -7.7f, -4.3f, 1.7f, 7.7f);
            Slab(caps, "North", stone, -7.7f, -4.3f, 12.3f, 18);
        }

        internal static GameObject Child(Transform parent, string name, params System.Type[] components)
        {
            var existing = parent.Find(name);
            if (existing != null) return existing.gameObject;
            var go = new GameObject(name, components);
            Undo.RegisterCreatedObjectUndo(go, name);
            Undo.SetTransformParent(go.transform, parent, name);
            go.transform.localPosition = Vector3.zero;
            return go;
        }

        private static Material MaterialFor(string name, Color color, bool unlit = false)
        {
            string path = $"Assets/_Project/Settings/{name}.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat != null) return mat;
            var shader = Shader.Find(unlit ? "Universal Render Pipeline/Unlit" : "Universal Render Pipeline/Lit");
            mat = new Material(shader) { color = color };
            if (!unlit) mat.SetFloat("_Smoothness", 0.05f);
            AssetDatabase.CreateAsset(mat, path);
            return mat;
        }

        private static void Slab(Transform parent, string name, Material material,
            float left, float right, float bottom, float top, float height = 3.015f)
        {
            var go = Child(parent, name);
            var filter = CourtyardAtmosphereSetupMenu.ComponentOn<MeshFilter>(go);
            var renderer = CourtyardAtmosphereSetupMenu.ComponentOn<MeshRenderer>(go);
            var t = go.transform;
            Undo.RecordObjects(new Object[] { go, t }, name);
            go.layer = LayerMask.NameToLayer("Default");
            filter.sharedMesh = Resources.GetBuiltinResource<Mesh>("Cube.fbx");
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            t.position = new Vector3((left + right) / 2, height - 0.08f, (bottom + top) / 2);
            t.rotation = Quaternion.identity;
            t.localScale = new Vector3(right - left, 0.16f, top - bottom);
        }
    }
}
