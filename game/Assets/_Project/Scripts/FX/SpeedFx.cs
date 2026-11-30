using Kenta.Core;
using Kenta.Player;
using UnityEngine;

namespace Kenta.FX
{
    /// <summary>
    /// L'effet de vitesse de la course (30/11, plan « héros : animations et juice ») : la course doit se lire comme une
    /// course rapide dès ×1, et plus encore aux niveaux rapides. Trois couches, toutes sur la grille de pixels, sans
    /// rotation ni échelle fractionnaire, derrière le héros :
    /// - images rémanentes : 3 silhouettes du héros à la couleur de son bandeau, en retard de quelques centièmes de
    ///   seconde (à partir de ×6 de combo) ;
    /// - lignes de vitesse : des traits de 1 px qui naissent dans le dos du héros et restent sur place pendant qu'il
    ///   avance, plus nombreux et plus longs avec la vitesse, à la couleur du bandeau éclaircie ;
    /// - poussière : un petit nuage à chaque pose de pied (HeroAnimator.FootDown), plus gros à l'atterrissage.
    /// Créé par RunManager (aucun objet de scène) ; au plus ~30 sprites (borne : GPU intégré).
    /// </summary>
    [DefaultExecutionOrder(20)]   // après HeroAnimator : l'image du héros de cette image est déjà choisie
    public class SpeedFx : MonoBehaviour
    {
        const int Ghosts = 3;
        static readonly float[] GhostDelay = { 0.025f, 0.05f, 0.075f };   // 15, 30, 45 px derrière au niveau 9
        static readonly float[] GhostAlpha = { 0.3f, 0.17f, 0.08f };   // discrètes : plus fortes, elles faisaient un nuage orange
        const int MaxLines = 24;
        const float LineLife = 0.28f;
        /// <summary>Vitesses de course (u/s) : lente (niveau 1, ~6,4) et rapide (niveau 9, ~15).</summary>
        public const float SlowSpeed = 7f, FastSpeed = 15f;
        /// <summary>Combo qui donne les images rémanentes (récompense ; avant : dès 10 u/s ou ×4, un nuage orange permanent
        /// au niveau 9, retour du 30/11).</summary>
        public const int GhostMultiplier = 6;
        const int HistoryCap = 32;
        const float RecordStep = 0.008f;   // une position gardée toutes les 8 ms au plus : 32 couvrent 0,25 s à toute cadence
        static readonly Color Dust = new(0.88f, 0.85f, 0.78f, 0.85f);

        struct Frame
        {
            public float time;
            public Vector3 pos, scale;
            public Quaternion rot;
            public Sprite sprite;
            public bool flipX, flipY;
        }

        HeroAnimator anim;
        PlayerController player;
        SpriteRenderer hero;
        Sprite pixel;
        Color accent = Color.white, lineTint = Color.white;
        readonly Frame[] history = new Frame[HistoryCap];
        int head, count;
        SpriteRenderer[] ghosts;
        SpriteRenderer[] lines;
        readonly float[] lineBorn = new float[MaxLines];
        readonly int[] lineLength = new int[MaxLines];
        readonly Vector2[] linePos = new Vector2[MaxLines];
        int nextLine;
        float lineDebt, lastX;
        bool wasGrounded = true;

        /// <summary>Couleur des images rémanentes : celle du bandeau du héros (HeroProfile.accent).</summary>
        public Color Accent
        {
            set
            {
                accent = value;
                lineTint = Color.Lerp(value, Color.white, 0.45f);   // blanches, elles disparaissaient sur un ciel clair
            }
        }

        /// <summary>Intensité de la vitesse, 0 (niveau 1) à 1 (niveau 9).</summary>
        public static float SpeedIntensity(float speed) => Mathf.InverseLerp(SlowSpeed, FastSpeed, speed);

        /// <summary>Force des images rémanentes (0..1) : seulement à partir de ×6, un peu plus marquées aux niveaux rapides.</summary>
        public static float GhostStrength(float speed, int multiplier) =>
            multiplier < GhostMultiplier ? 0f : Mathf.Lerp(0.7f, 1f, SpeedIntensity(speed));

        /// <summary>Lignes de vitesse par seconde : 6 au niveau 1, 24 au niveau 9.</summary>
        public static float LineRate(float speed) => Mathf.Lerp(6f, 24f, SpeedIntensity(speed));

        /// <summary>Longueur d'une ligne (px) : 6 à 12 au niveau 1, jusqu'au double à pleine vitesse.</summary>
        public static int LineLength(float speed, float random01) =>
            Mathf.RoundToInt(Mathf.Lerp(6f, 12f, random01) * (1f + SpeedIntensity(speed)));

        public static SpeedFx Create(HeroAnimator anim, PlayerController player, Sprite pixel, Material silhouette)
        {
            if (anim == null || player == null || anim.Target == null || pixel == null) return null;
            var go = new GameObject("SpeedFx");
            go.layer = anim.Target.gameObject.layer;                  // calque acteurs, comme le héros
            var fx = go.AddComponent<SpeedFx>();
            fx.Setup(anim, player, pixel, silhouette);
            return fx;
        }

        void Setup(HeroAnimator a, PlayerController p, Sprite px, Material silhouette)
        {
            anim = a;
            player = p;
            hero = a.Target;
            pixel = px;
            ghosts = new SpriteRenderer[Ghosts];
            for (int i = 0; i < Ghosts; i++)
            {
                ghosts[i] = Make("Ghost" + i, hero.sortingOrder - 1 - i);
                if (silhouette != null) ghosts[i].sharedMaterial = silhouette;
            }
            lines = new SpriteRenderer[MaxLines];
            for (int i = 0; i < MaxLines; i++)
            {
                lines[i] = Make("Line" + i, hero.sortingOrder - 5);
                lines[i].sprite = pixel;
            }
            anim.FootDown += OnFootDown;
        }

        SpriteRenderer Make(string name, int order)
        {
            var go = new GameObject(name);
            go.layer = gameObject.layer;
            go.transform.SetParent(transform, false);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sortingLayerID = hero.sortingLayerID;
            sr.sortingOrder = order;
            go.SetActive(false);
            return sr;
        }

        void OnDestroy()
        {
            if (anim != null) anim.FootDown -= OnFootDown;
        }

        void OnFootDown(Vector3 feet)
        {
            if (!Active()) return;
            int n = 2 + Mathf.RoundToInt(2f * SpeedIntensity(anim.RunSpeed));
            FxPool.Instance?.Burst(feet, Dust, n, 2.2f, 0.075f, 0.22f, 3f, 0.7f);
        }

        bool Active()
        {
            var run = RunManager.Instance;
            return run != null && run.IsRunning && player != null && !player.IsDead && hero != null && hero.gameObject.activeInHierarchy;
        }

        public void Clear()
        {
            count = 0;
            if (ghosts != null) foreach (var g in ghosts) g.gameObject.SetActive(false);
            if (lines != null) foreach (var l in lines) l.gameObject.SetActive(false);
        }

        void LateUpdate()
        {
            if (anim == null) return;
            if (!Active())
            {
                Clear();
                return;
            }
            float x = player.transform.position.x;
            // reprise (en arrière, ou loin devant) : rien ne traîne depuis l'ancien endroit ; une image longue (à-coup) à
            // 15 u/s avance de 4 u, ce n'est pas une reprise
            if (x < lastX - 0.5f || x > lastX + 10f) Clear();
            lastX = x;
            Record();

            float speed = anim.RunSpeed;
            int mult = RunManager.Instance.Multiplier;
            UpdateGhosts(GhostStrength(speed, mult));
            UpdateLines(speed);

            bool grounded = player.IsGrounded;
            if (grounded && !wasGrounded)                             // atterrissage : un nuage plus franc
                FxPool.Instance?.Burst(player.transform.position, Dust, 5, 3f, 0.075f, 0.28f, 3f, 0.6f);
            wasGrounded = grounded;
        }

        void Record()
        {
            // à plus de 125 i/s (éditeur), la dernière position est remplacée tant qu'elle est à moins de 8 ms de l'avant-dernière
            if (count > 1 && Time.time - history[(head - 2 + HistoryCap) % HistoryCap].time < RecordStep)
            {
                head = (head - 1 + HistoryCap) % HistoryCap;
                count--;
            }
            var t = hero.transform;
            history[head] = new Frame
            {
                time = Time.time, pos = t.position - (Vector3)Shift(), rot = t.rotation, scale = t.lossyScale,   // pos : sans le recalage d'écran
                sprite = hero.sprite, flipX = hero.flipX, flipY = hero.flipY,
            };
            head = (head + 1) % HistoryCap;
            count = Mathf.Min(count + 1, HistoryCap);
        }

        bool Sample(float delay, out Frame f)
        {
            float wanted = Time.time - delay;
            for (int k = 0; k < count; k++)
            {
                var c = history[(head - 1 - k + HistoryCap) % HistoryCap];
                if (c.time <= wanted) { f = c; return true; }
            }
            f = default;
            return false;
        }

        /// <summary>Recalage du calque des acteurs sur la grille de l'écran (CameraRig.ActorShift), comme le bandeau.</summary>
        static Vector2 Shift() => CameraRig.Instance != null ? CameraRig.Instance.ActorShift : Vector2.zero;

        void UpdateGhosts(float strength)
        {
            Vector2 shift = Shift();
            for (int i = 0; i < Ghosts; i++)
            {
                var g = ghosts[i];
                if (strength <= 0.01f || !Sample(GhostDelay[i], out var f) || f.sprite == null)
                {
                    g.gameObject.SetActive(false);
                    continue;
                }
                g.gameObject.SetActive(true);
                g.sprite = f.sprite;
                g.flipX = f.flipX;
                g.flipY = f.flipY;
                g.transform.SetPositionAndRotation(new Vector3(PixelScreen.Snap(f.pos.x + shift.x), PixelScreen.Snap(f.pos.y), f.pos.z), f.rot);
                g.transform.localScale = f.scale;
                g.color = new Color(accent.r, accent.g, accent.b, GhostAlpha[i] * strength);
            }
        }

        void UpdateLines(float speed)
        {
            // nouvelles lignes, au rythme de la vitesse : dans le dos du héros, sur la hauteur de son corps
            lineDebt += LineRate(speed) * Time.deltaTime;
            bool inverted = player.IsInverted;
            Vector3 feet = player.transform.position;
            while (lineDebt >= 1f)
            {
                lineDebt -= 1f;
                int i = nextLine;
                nextLine = (nextLine + 1) % MaxLines;
                lineBorn[i] = Time.time;
                lineLength[i] = LineLength(speed, Random.value);
                float up = Random.Range(0.15f, 1.2f) * (inverted ? -1f : 1f);
                float back = 0.3f + Random.Range(0f, 0.3f);
                linePos[i] = new Vector2(feet.x - back, PixelScreen.Snap(feet.y + up));
                lines[i].gameObject.SetActive(true);
            }
            // les lignes restent sur place, raccourcissent et s'effacent
            Vector2 shift = Shift();
            for (int i = 0; i < MaxLines; i++)
            {
                var l = lines[i];
                if (!l.gameObject.activeSelf) continue;
                float age = (Time.time - lineBorn[i]) / LineLife;
                if (age >= 1f)
                {
                    l.gameObject.SetActive(false);
                    continue;
                }
                int px = Mathf.Max(1, Mathf.RoundToInt(lineLength[i] * (1f - age * 0.6f)));   // longueur entière en pixels
                l.transform.position = new Vector3(PixelScreen.Snap(linePos[i].x + shift.x), linePos[i].y, 0f);
                l.transform.localScale = new Vector3(px, 1f, 1f);
                l.color = new Color(lineTint.r, lineTint.g, lineTint.b, 0.8f * (1f - age));
            }
        }
    }
}
