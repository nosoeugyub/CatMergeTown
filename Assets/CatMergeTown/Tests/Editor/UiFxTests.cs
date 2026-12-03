using CatMergeTown.Editor;
using CatMergeTown.UI;
using Coffee.UIEffects;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

namespace CatMergeTown.Tests
{
    /// <summary>12-03 UIEffect·UIParticle 연출 (UiFx).</summary>
    public class UiFxTests
    {
        [Test]
        public void UiFx_EditMode_DoesNothing()
        {
            var go = new GameObject("FxTarget", typeof(RectTransform));
            try
            {
                var img = go.AddComponent<Image>();
                UiFx.DissolveIn(img);
                UiFx.ShineOnce(img);
                UiFx.ShineLoop(img);
                Assert.IsNull(go.GetComponent<UIEffect>(), "에디트 모드(테스트)에서는 효과를 붙이지 않는다");
                Assert.IsNull(UiFx.SparkleBurst(go.transform, Vector3.zero, 100f, UiFx.SparkleGold));
                Assert.IsNull(UiFx.AttachTrail((RectTransform)go.transform, 100f, UiFx.SparkleGold));
                UiFx.StopShine(img);
            }
            finally { Object.DestroyImmediate(go); }
        }

        [Test]
        public void UiFx_Textures_AreBuiltInCode()
        {
            Assert.AreEqual(128, UiFx.Noise().width);
            Assert.AreEqual(64, UiFx.Gradient().width);
            Assert.AreEqual(64, UiFx.Dot().width);
            Assert.AreSame(UiFx.Dot(), UiFx.ParticleMaterial().mainTexture);
        }

        [Test]
        public void UiFx_ShaderVariants_RegisteredForPlayer()
        {
            CatMergeTownUiFxSetup.RegisterShaderVariants();
            var svc = UIEffectProjectSettings.shaderVariantCollection;
            Assert.IsNotNull(svc);
            var variants = CatMergeTownUiFxSetup.Variants();
            Assert.AreEqual(2, variants.Count, "디졸브·광택 두 변형");
            foreach (var v in variants)
                Assert.IsTrue(svc.Contains(v), $"{v.shader.name} <{string.Join(" ", v.keywords)}> 가 빌드용 목록에 있어야 한다");
        }
    }
}
