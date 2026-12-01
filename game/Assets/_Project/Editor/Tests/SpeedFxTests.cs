using Kenta.FX;
using Kenta.Player;
using NUnit.Framework;

namespace Kenta.EditorTests
{
    /// <summary>Effet de vitesse de la course (30/11) : cadence des jambes, bandeau dès ×1, dosage des couches.</summary>
    public class SpeedFxTests
    {
        // --- cadence de course (HeroAnimator.CadenceScale) : au plus 3 cycles de 8 images par seconde (24 i/s)

        [Test]
        public void Cadence_IsUntouched_AtLevel1Speed()
        {
            // 6,4 u/s, foulée 2,4 u : 2,7 cycles par seconde, sous le plafond
            Assert.AreEqual(1f, HeroAnimator.CadenceScale(6.4f, 2.4f, 3f), 1e-5f);
        }

        [Test]
        public void Cadence_IsCapped_AtLevel9Speed()
        {
            float k = HeroAnimator.CadenceScale(15f, 2.4f, 3f);
            float framesPerSecond = 15f / (2.4f * k) * 8f;
            Assert.AreEqual(24f, framesPerSecond, 1e-3f);
        }

        [Test]
        public void Cadence_IgnoresBadInput()
        {
            Assert.AreEqual(1f, HeroAnimator.CadenceScale(0f, 2.4f, 3f));
            Assert.AreEqual(1f, HeroAnimator.CadenceScale(-4f, 2.4f, 3f));
            Assert.AreEqual(1f, HeroAnimator.CadenceScale(15f, 0f, 3f));
            Assert.AreEqual(1f, HeroAnimator.CadenceScale(15f, 2.4f, 0f));
        }

        // --- bandeau (BandanaTrail.TrailLength) : visible dès ×1

        [Test]
        public void Bandana_OnlyFromX4()
        {
            Assert.AreEqual(0, BandanaTrail.TrailLength(1, 4, 48));    // sous ×4 : le bandeau dessiné suffit (01/12)
            Assert.AreEqual(0, BandanaTrail.TrailLength(3, 4, 48));
            Assert.AreEqual(12, BandanaTrail.TrailLength(4, 4, 48));   // px de chemin derrière le nœud
        }

        [Test]
        public void Bandana_GrowsWithCombo_WithoutJump()
        {
            int previous = 0;
            for (int m = 4; m <= 8; m++)
            {
                int length = BandanaTrail.TrailLength(m, 4, 48);
                Assert.Greater(length, previous, $"×{m}");
                previous = length;
            }
            Assert.AreEqual(48, BandanaTrail.TrailLength(8, 4, 48));
        }

        [Test]
        public void Bandana_TapersFromKnotToTip()
        {
            Assert.AreEqual(3, BandanaTrail.Thickness(true, 0f));
            Assert.AreEqual(2, BandanaTrail.Thickness(true, 0.5f));
            Assert.AreEqual(1, BandanaTrail.Thickness(true, 0.9f));
            Assert.AreEqual(2, BandanaTrail.Thickness(false, 0f));
            Assert.AreEqual(1, BandanaTrail.Thickness(false, 0.9f));
        }

        [Test]
        public void Bandana_ReadsKnotOfEachSprite()
        {
            var map = BandanaTrail.ParseKnots("{\"knots\":[{\"sprite\":\"hero_ryo_jump_4\",\"x\":0.1,\"y\":0.3}]}");
            Assert.AreEqual(1, map.Count);
            Assert.AreEqual(0.1f, map["hero_ryo_jump_4"].x, 1e-5f);
            Assert.AreEqual(0.3f, map["hero_ryo_jump_4"].y, 1e-5f);
            Assert.AreEqual(0, BandanaTrail.ParseKnots(null).Count);
        }

        [Test]
        public void Bandana_KnotFileCoversTheJumps()
        {
            // tools/heros-v2/knots.py : chaque image du saut des 3 héros a son nœud (le salto surtout)
            var asset = UnityEngine.Resources.Load<UnityEngine.TextAsset>("hero_knots");
            Assert.IsNotNull(asset, "Resources/hero_knots.json manquant : lancer tools/heros-v2/knots.py");
            var map = BandanaTrail.ParseKnots(asset.text);
            foreach (var hero in new[] { "kenta", "aiko", "ryo" })
                for (int k = 0; k < 8; k++)
                    Assert.IsTrue(map.ContainsKey($"hero_{hero}_jump_{k}"), $"{hero} jump_{k}");
        }

        // --- couches de SpeedFx

        [Test]
        public void Ghosts_OnlyFromX6()
        {
            Assert.AreEqual(0f, SpeedFx.GhostStrength(6.4f, 1));     // niveau 1, sans combo : rien
            Assert.AreEqual(0f, SpeedFx.GhostStrength(15f, 5));      // niveau 9 sous ×6 : rien (sinon un nuage permanent)
            Assert.AreEqual(0.7f, SpeedFx.GhostStrength(6.4f, 6), 1e-4f);
            Assert.AreEqual(1f, SpeedFx.GhostStrength(15f, 8));
        }

        [Test]
        public void Lines_GetDenserAndLonger_WithSpeed()
        {
            Assert.AreEqual(6f, SpeedFx.LineRate(6.4f), 1e-4f);
            Assert.AreEqual(24f, SpeedFx.LineRate(15f), 1e-4f);
            Assert.AreEqual(6, SpeedFx.LineLength(6.4f, 0f));
            Assert.AreEqual(24, SpeedFx.LineLength(15f, 1f));
        }
    }
}
