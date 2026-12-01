using Kenta.Core;
using Kenta.FX;
using Kenta.Rhythm;
using UnityEngine;

namespace Kenta.UI
{
    /// <summary>
    /// Fin de partie (docs/da-kenta.md § 8.5) : « GAME OVER » (ou « BRAVO ! ») tombe, puis le panneau : score, pièces,
    /// PARFAIT / BIEN / BOF, monde. Juice (30/11) : le score défile chiffre par chiffre avec un tic qui monte, puis la
    /// note (S+ … D) tombe d'en haut et secoue l'écran à l'impact ; en victoire, des feux d'artifice d'autant plus
    /// nombreux que la note est bonne (`FireworksFor`).
    /// </summary>
    public class GameOverScreen : MonoBehaviour
    {
        [SerializeField] RectTransform title;
        // titre en haut, note en grand au centre, panneau en bas (la note était coincée à gauche du panneau)
        const float TitleY = 62f;
        [SerializeField] PixelText titleText;
        [SerializeField] GameObject panel;
        [SerializeField] PixelText scoreText;
        [SerializeField] PixelText coinsText;
        [SerializeField] PixelText biomeText;
        [Tooltip("Grande lettre de note (S+ … D).")]
        [SerializeField] PixelText gradeText;
        [SerializeField] PixelText judgeText;
        [SerializeField] float dropDelay = 0.9f;
        [SerializeField] float panelDelay = 1.7f;

        [Header("Victoire : feu d'artifice dans le monde")]
        [SerializeField] float fireworkInterval = 0.4f;

        static readonly Color Gold = new(1f, 0.82f, 0.23f);
        static readonly Color[] FireworkColors =
        {
            new(1f, 0.82f, 0.23f), new(1f, 0.42f, 0.19f), new(0.44f, 0.84f, 1f), new(1f, 0.45f, 0.7f), Color.white,
        };
        static readonly int[] FireworkNotes = { -12, -9, -7, -5, -2, 0, 3, 5, 7, 10, 12, 15 };   // la mineur pentatonique, qui monte

        const float CountTime = 0.8f, GradeFall = 0.22f, ImpactShake = 0.3f;

        float t, nextFirework, landedAt = -1f, lastTick;
        int fireworks, fireworkTarget, finalScore, shownScore = -1;
        bool victory, gradeLanded;
        string grade = "D";
        Vector2 gradeBase, panelBase;
        bool basesKnown;

        /// <summary>Feux d'artifice d'une victoire selon la note : S+ 14, S 10, A 7, B 4, C 2, D 0.</summary>
        public static int FireworksFor(string grade) => grade switch
        {
            "S+" => 14, "S" => 10, "A" => 7, "B" => 4, "C" => 2, _ => 0,
        };

        /// <summary>Score affiché pendant le défilement (`u` de 0 à 1) : part vite et ralentit, toujours un entier.</summary>
        public static int CountUp(int score, float u) =>
            Mathf.RoundToInt(score * (1f - Mathf.Pow(1f - Mathf.Clamp01(u), 3f)));
        Color titleDefault = Color.white;
        bool titleDefaultRead;

        void OnEnable()
        {
            t = 0f;
            var run = RunManager.Instance;
            victory = run != null && run.Completed;
            fireworks = 0;
            nextFirework = 0f;
            landedAt = -1f;
            lastTick = 0f;
            shownScore = -1;
            gradeLanded = false;
            if (!basesKnown && gradeText != null && panel != null)
            {
                gradeBase = ((RectTransform)gradeText.transform).anchoredPosition;
                panelBase = ((RectTransform)panel.transform).anchoredPosition;
                basesKnown = true;
            }
            if (!titleDefaultRead) { titleDefault = titleText.Color; titleDefaultRead = true; }
            titleText.Color = victory ? Gold : titleDefault;
            if (victory)
            {
                CameraRig.Instance?.Flash(Gold, 0.35f);
                ActionSfx.Instance?.Checkpoint();
            }
            if (run != null)
            {
                titleText.Text = run.Completed ? "BRAVO !" : "GAME OVER";
                scoreText.Text = $"SCORE  {run.Score:D6}";
                coinsText.Text = $"PIÈCES  {run.Lums}/{run.TotalLums}";
                var b = run.CurrentBiome;
                biomeText.Text = b != null ? $"DÉCOR  {b.label}" : "";
                var j = run.JudgeStats;
                if (judgeText != null) judgeText.Text = $"PARFAIT {j.perfect}  BIEN {j.good}  BOF {j.meh}";
                if (gradeText != null) gradeText.Text = run.Grade;
                grade = run.Grade;
                finalScore = run.Score;
            }
            fireworkTarget = victory ? FireworksFor(grade) : 0;
            title.gameObject.SetActive(false);
            panel.SetActive(false);
            if (gradeText != null) gradeText.gameObject.SetActive(false);
        }

        void Update()
        {
            t += Time.unscaledDeltaTime;
            if (gradeLanded && fireworks < fireworkTarget && t >= nextFirework) LaunchFirework();
            if (t >= dropDelay)
            {
                title.gameObject.SetActive(true);
                float k = Mathf.Clamp01((t - dropDelay) / 0.35f);
                title.anchoredPosition = new Vector2(0f, Mathf.Round(Mathf.Lerp(110f, TitleY, k * k)));
            }
            if (t >= panelDelay)
            {
                panel.SetActive(true);
                // le score défile chiffre par chiffre, avec un tic qui monte (au plus 20 par seconde)
                float u = (t - panelDelay) / CountTime;
                int sc = CountUp(finalScore, u);
                if (sc != shownScore)
                {
                    shownScore = sc;
                    scoreText.Text = $"SCORE  {sc:D6}";
                    if (u < 1f && t - lastTick >= 0.05f)
                    {
                        lastTick = t;
                        ActionSfx.Instance?.UiMove(-1);
                    }
                }
                // puis la note tombe d'en haut et frappe
                float fall = t - (panelDelay + CountTime + 0.1f);
                if (gradeText != null && fall >= 0f)
                {
                    gradeText.gameObject.SetActive(true);
                    float k = Mathf.Clamp01(fall / GradeFall);
                    var gr = (RectTransform)gradeText.transform;
                    if (basesKnown) gr.anchoredPosition = gradeBase + new Vector2(0f, Mathf.Round(90f * (1f - k * k)));
                    if (k >= 1f && !gradeLanded) GradeImpact();
                }
            }
            // secousse de l'interface à l'impact de la note
            if (basesKnown && landedAt >= 0f)
            {
                float s = t - landedAt;
                float amp = s < ImpactShake ? (1f - s / ImpactShake) * (grade == "S+" || grade == "S" ? 4f : 2f) : 0f;
                var off = amp > 0f ? new Vector2(Mathf.Round(Random.Range(-amp, amp)), Mathf.Round(Random.Range(-amp, amp))) : Vector2.zero;
                ((RectTransform)panel.transform).anchoredPosition = panelBase + off;
                if (gradeText != null) ((RectTransform)gradeText.transform).anchoredPosition = gradeBase + off;
            }
        }

        /// <summary>La note frappe : secousse, éclair à la couleur de la note, son ; les feux d'artifice partent.</summary>
        void GradeImpact()
        {
            gradeLanded = true;
            landedAt = t;
            nextFirework = t + 0.1f;
            bool top = grade == "S+" || grade == "S";
            var rig = CameraRig.Instance;
            rig?.Shake(top ? 0.5f : 0.25f, 0.35f);
            rig?.Punch(top ? 0.8f : 0.4f);
            rig?.Flash(top ? Gold : Color.white, top ? 0.4f : 0.2f);
            ActionSfx.Instance?.Spring();
            if (top) ActionSfx.Instance?.UiConfirm();
        }

        /// <summary>Une gerbe dans le haut de la vue (au-dessus du panneau), une note qui monte à chaque fois.</summary>
        void LaunchFirework()
        {
            nextFirework = t + Mathf.Min(fireworkInterval, 1.6f / Mathf.Max(1, fireworkTarget));   // tous partis en ~1,6 s
            var rig = CameraRig.Instance;
            var screen = PixelScreen.Instance;
            if (rig == null || screen == null || FxPool.Instance == null) { fireworks = fireworkTarget; return; }
            Vector2 view = screen.ViewUnits;
            // positions réparties de gauche à droite en zigzag, dans le tiers haut de la vue
            float u = ((fireworks * 7) % 10 + 0.5f) / 10f;
            float v = 0.55f + 0.3f * ((fireworks * 3) % 4) / 3f;
            var pos = rig.ExactPosition + new Vector2((u - 0.5f) * view.x, (v - 0.5f) * view.y);
            var color = FireworkColors[fireworks % FireworkColors.Length];
            FxPool.Instance.Burst(pos, color, 40, 13f, 0.3f, 1.3f, 4f, 0f);
            FxPool.Instance.Burst(pos, Color.white, 12, 6f, 0.25f, 0.6f, 0f, 0f);
            ActionSfx.Instance?.LumNote(FireworkNotes[fireworks % FireworkNotes.Length]);
            fireworks++;
        }
    }
}
