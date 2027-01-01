using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace GTA.Tests.EditMode
{
    /// <summary>Soft sun shadows and light through the leaves: what the shaders need is in place.</summary>
    public class SoftLightTests
    {
        const string Rendering = "Assets/_Project/Settings/Rendering/", City = "Assets/_Project/Art/City/";

        [TestCase("PC_Renderer", true)]
        [TestCase("Ultra_Renderer", true)]
        [TestCase("Mobile_Renderer", false)]      // Bas keeps the plain, cheaper shadows
        public void PenumbraShaderIsInstalled(string renderer, bool expected)
        {
            Object feature = null;
            foreach (var o in AssetDatabase.LoadAllAssetsAtPath(Rendering + renderer + ".asset")) if (o != null && o.GetType().Name == "ScreenSpaceShadows") feature = o;
            Assert.AreEqual(expected, feature != null);
            if (!expected) return;
            var so = new SerializedObject(feature);
            Assert.IsTrue(so.FindProperty("m_Active").boolValue);
            Assert.AreEqual("Hidden/GTA/Soft Sun Shadows", ((Shader)so.FindProperty("m_Shader").objectReferenceValue).name);
        }

        [TestCase("PC_Renderer")]
        [TestCase("Ultra_Renderer")]
        [TestCase("Mobile_Renderer")]
        public void LightInTheAirIsInstalled(string renderer)
        {
            GTA.City.AirLight air = null;
            foreach (var o in AssetDatabase.LoadAllAssetsAtPath(Rendering + renderer + ".asset")) if (o is GTA.City.AirLight a) air = a;
            Assert.IsTrue(air != null && air.isActive); Assert.AreEqual("Hidden/GTA/Air Light", air.shader.name); Assert.IsNotNull(air.gaps);
        }

        [TestCase("Hidden/GTA/Air Light")]
        [TestCase("GTA/Tyre Dust")]
        [TestCase("GTA/Blown Leaf")]
        [TestCase("Hidden/GTA/Soft Sun Shadows")]
        [TestCase("GTA/Weathered")]
        public void ShaderHasNoError(string shader)
        {
            var s = Shader.Find(shader);
            Assert.IsNotNull(s);
            Assert.IsFalse(ShaderUtil.ShaderHasError(s));
        }

        [TestCase("Prop_Palm_1", false)]
        [TestCase("Prop_Ficus_1", true)]
        public void LeavesLetTheSunThrough(string material, bool opens)
        {
            var m = AssetDatabase.LoadAssetAtPath<Material>(City + "Materials/" + material + ".mat");
            Assert.IsTrue(m.IsKeywordEnabled("_SURF_LEAF"));
            Assert.AreEqual(opens, m.IsKeywordEnabled("_FOLIAGE"));
        }

        [Test]
        public void PalmFrondsHaveTheirStemInTheMiddle()
        {
            var mesh = AssetDatabase.LoadAssetAtPath<GameObject>(City + "Props/Palm.fbx").GetComponentInChildren<MeshFilter>().sharedMesh;
            Assert.IsTrue(mesh.HasVertexAttribute(UnityEngine.Rendering.VertexAttribute.TexCoord0));
            using var data = MeshUtility.AcquireReadOnlyMeshData(mesh);
            using var uv = new Unity.Collections.NativeArray<Vector2>(data[0].vertexCount, Unity.Collections.Allocator.Temp);
            data[0].GetUVs(0, uv);
            int middle = 0; float longest = 0;
            foreach (var p in uv) { if (Mathf.Abs(p.x - 0.5f) < 0.001f) middle++; longest = Mathf.Max(longest, p.y); }
            Assert.Greater(middle, 14 * 7);                  // 14 fronds, 7 rows
            Assert.That(longest, Is.InRange(3.2f, 4.0f));    // metres
        }
    }
}
