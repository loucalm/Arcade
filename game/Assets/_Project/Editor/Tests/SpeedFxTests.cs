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
        public void Bandana_IsVisibleFromX1()
        {
            Assert.AreEqual(10, BandanaTrail.TrailLength(1, 4, 48));
            Assert.AreEqual(10, BandanaTrail.TrailLength(0, 4, 48));
        }

        [Test]
        public void Bandana_GrowsWithCombo_WithoutJump()
        {
            int previous = 0;
            for (int m = 1; m <= 8; m++)
            {
                int length = BandanaTrail.TrailLength(m, 4, 48);
                Assert.GreaterOrEqual(length, previous, $"×{m}");
                previous = length;
            }
            Assert.AreEqual(12, BandanaTrail.TrailLength(4, 4, 48));
            Assert.AreEqual(48, BandanaTrail.TrailLength(8, 4, 48));
        }

        [Test]
        public void Bandana_StaysSolid_AtHighSpeed()
        {
            Assert.AreEqual(0.0032f, BandanaTrail.SegmentSpacing(6.4f, 0.0032f), 1e-6f);   // niveau 1 : inchangé
            Assert.AreEqual(0.0032f, BandanaTrail.SegmentSpacing(0f, 0.0032f), 1e-6f);     // à l'arrêt
            float jump = BandanaTrail.SegmentSpacing(25f, 0.0032f);                         // saut au niveau 9
            Assert.LessOrEqual(25f * jump * 40f, 1.5f + 1e-4f);
        }

        // --- couches de SpeedFx

        [Test]
        public void Ghosts_OnlyAtHighSpeed_OrHighCombo()
        {
            Assert.AreEqual(0f, SpeedFx.GhostStrength(6.4f, 1));     // niveau 1, sans combo : rien
            Assert.AreEqual(1f, SpeedFx.GhostStrength(6.4f, 4));     // ×4 : partout
            Assert.AreEqual(1f, SpeedFx.GhostStrength(15f, 1));      // niveau 9 : toujours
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
