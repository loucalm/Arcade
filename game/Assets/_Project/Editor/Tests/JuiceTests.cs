using Kenta.Core;
using Kenta.FX;
using Kenta.UI;
using NUnit.Framework;

namespace Kenta.EditorTests
{
    /// <summary>Juice du 30/11 : suites de pièces, monde qui pulse, écran de fin.</summary>
    public class JuiceTests
    {
        // --- suites de pièces (RunManager.CoinChainStep) : l'accord final seulement si on les a toutes prises

        [Test]
        public void CoinChain_CountsAnUnbrokenRun()
        {
            int c = 0;
            for (int link = 1; link <= 5; link++) c = RunManager.CoinChainStep(c, link);
            Assert.AreEqual(5, c);
        }

        [Test]
        public void CoinChain_BreaksOnAMissedCoin()
        {
            int c = RunManager.CoinChainStep(0, 1);
            c = RunManager.CoinChainStep(c, 2);
            c = RunManager.CoinChainStep(c, 4);          // la 3 ratée
            Assert.AreEqual(0, c);
            Assert.AreEqual(0, RunManager.CoinChainStep(c, 5));
        }

        [Test]
        public void CoinChain_RestartsOnANewRun()
        {
            Assert.AreEqual(1, RunManager.CoinChainStep(0, 1));
            Assert.AreEqual(1, RunManager.CoinChainStep(3, 1));
            Assert.AreEqual(0, RunManager.CoinChainStep(2, 0));   // pièce hors suite
        }

        // --- le monde pulse (FX/WorldPulse)

        [Test]
        public void Pulse_IsStrongInRefrains_SoftInCalmParts()
        {
            Assert.AreEqual(1f, WorldPulse.SectionStrength("refrain 2"));
            Assert.AreEqual(1f, WorldPulse.SectionStrength("tempête"));
            Assert.AreEqual(0.25f, WorldPulse.SectionStrength("intro"));
            Assert.AreEqual(0.25f, WorldPulse.SectionStrength("fin"));
            Assert.AreEqual(0.5f, WorldPulse.SectionStrength("couplet"));
        }

        [Test]
        public void Pulse_RisesFast_ThenFallsSmoothly()
        {
            Assert.AreEqual(0f, WorldPulse.BeatEnvelope(0f), 1e-5f);
            Assert.AreEqual(1f, WorldPulse.BeatEnvelope(0.06f), 1e-4f);
            float prev = 1f;
            for (float p = 0.1f; p < 1f; p += 0.1f)             // décroissance continue : jamais de cran
            {
                float e = WorldPulse.BeatEnvelope(p);
                Assert.Less(e, prev);
                prev = e;
            }
        }

        // --- écran de fin (UI/GameOverScreen)

        [Test]
        public void Fireworks_FollowTheGrade()
        {
            Assert.AreEqual(14, GameOverScreen.FireworksFor("S+"));
            Assert.Greater(GameOverScreen.FireworksFor("S"), GameOverScreen.FireworksFor("A"));
            Assert.Greater(GameOverScreen.FireworksFor("A"), GameOverScreen.FireworksFor("B"));
            Assert.AreEqual(0, GameOverScreen.FireworksFor("D"));
        }

        [Test]
        public void Score_CountsUpToItsValue()
        {
            Assert.AreEqual(0, GameOverScreen.CountUp(12345, 0f));
            Assert.AreEqual(12345, GameOverScreen.CountUp(12345, 1f));
            Assert.AreEqual(12345, GameOverScreen.CountUp(12345, 2f));
            Assert.Greater(GameOverScreen.CountUp(12345, 0.5f), 12345 / 2);   // part vite, ralentit à la fin
        }
    }
}
