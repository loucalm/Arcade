using Kenta.Core;
using Kenta.Player;
using UnityEngine;

namespace Kenta.FX
{
    /// <summary>
    /// Les deux pans du bandeau (docs/da-kenta.md § 4) : ils s'allongent avec le multiplicateur de combo et forment la
    /// traînée. Chaîne de carrés de 2 px (un ruban plein) qui suivent l'historique des positions du héros, sur la grille
    /// de pixels, plus épaisse (3 px) près de la tête. Courte dès ×1 (10 à 12 px : la course se lit comme une course,
    /// 30/11), elle s'allonge à partir de ×minMultiplier (`TrailLength`). Avec FX/SpeedFx (images rémanentes, lignes de
    /// vitesse, poussière), c'est l'effet de vitesse de la course.
    /// En gravité inversée, le héros est retourné (tête en bas) : la traînée part de sa tête, sous ses pieds. Le sens de
    /// la gravité est gardé avec chaque position de l'historique, pour que la traînée se retourne avec le héros au
    /// portail au lieu de sauter d'un coup.
    /// </summary>
    public class BandanaTrail : MonoBehaviour
    {
        [SerializeField] Transform target;
        [SerializeField] Sprite pixel;
        [SerializeField] Vector2 anchor = new(-0.18f, 0.95f);
        [SerializeField] int maxSegments = 48;
        [Tooltip("Retard (s) entre deux pixels de la traînée : 1 px à la vitesse de course.")]
        [SerializeField] float segmentSpacing = 0.0032f;
        [SerializeField] Color color = Color.white;
        [Tooltip("Multiplicateur à partir duquel la traînée s'allonge (récompense du combo) ; en dessous, elle reste courte.")]
        [SerializeField] int minMultiplier = 4;

        SpriteRenderer[] segs;
        Vector2[] history;            // point d'attache (tête) du héros, déjà retourné en gravité inversée
        float[] signs;                // +1 gravité normale, −1 inversée : sens des ondulations de ce point
        float[] times;
        PlayerController player;
        int head, count;
        const int Capacity = 128;

        public Color Color { get => color; set => color = value; }
        /// <summary>Point d'attache depuis les pieds (u) : l'arrière du bandeau du héros (HeroSpriteSet.bandanaAnchor).</summary>
        public Vector2 Anchor { get => anchor; set => anchor = value; }

        void Awake()
        {
            segs = new SpriteRenderer[maxSegments * 2];
            for (int i = 0; i < segs.Length; i++)
            {
                var go = new GameObject("B");
                go.layer = gameObject.layer;   // calque acteurs
                go.transform.SetParent(transform, false);
                var sr = go.AddComponent<SpriteRenderer>();
                sr.sprite = pixel;
                sr.sortingOrder = 19;
                go.SetActive(false);
                segs[i] = sr;
            }
            history = new Vector2[Capacity];
            signs = new float[Capacity];
            times = new float[Capacity];
            if (target != null) player = target.GetComponent<PlayerController>();
        }

        /// <summary>
        /// Longueur de la traînée (segments d'environ 1 px) : courte dès ×1 (10 à 12 px, la course se lit comme une course),
        /// puis elle s'allonge de 9 px par cran à partir de ×`minMultiplier`, jusqu'à `maxSegments` (30/11 : avant, rien
        /// sous ×4).
        /// </summary>
        /// <summary>Retard (s) entre deux carrés : `maxSpacing`, ou moins si le héros va vite (saut, niveau 9), pour garder
        /// au plus 1,5 px de chemin entre deux carrés de 2 px : un ruban plein, jamais des pointillés.</summary>
        public static float SegmentSpacing(float pathSpeed, float maxSpacing) =>
            pathSpeed <= 0f ? maxSpacing : Mathf.Min(maxSpacing, 1.5f / PixelScreen.Ppu / pathSpeed);

        public static int TrailLength(int mult, int minMultiplier, int maxSegments)
        {
            int m = Mathf.Max(1, mult);
            int length = m < minMultiplier ? 10 + (m - 1) : 12 + (m - minMultiplier) * 9;
            return Mathf.Min(maxSegments, length);
        }

        /// <summary>Point d'attache de la traînée (la tête) : au-dessus des pieds, ou en dessous tête en bas.</summary>
        public static Vector2 AnchorPoint(Vector2 feet, Vector2 anchor, bool inverted) =>
            new(feet.x + anchor.x, feet.y + (inverted ? -anchor.y : anchor.y));

        public void Clear()
        {
            count = 0;
            foreach (var s in segs) s.gameObject.SetActive(false);
        }

        void LateUpdate()
        {
            if (target == null || !target.gameObject.activeInHierarchy)
            {
                Clear();
                return;
            }
            bool inverted = player != null && player.IsInverted;
            history[head] = AnchorPoint(target.position, anchor, inverted);
            signs[head] = inverted ? -1f : 1f;
            times[head] = Time.time;
            head = (head + 1) % Capacity;
            count = Mathf.Min(count + 1, Capacity);

            int mult = RunManager.Instance != null ? RunManager.Instance.Multiplier : 1;
            Vector2 shift = CameraRig.Instance != null ? CameraRig.Instance.ActorShift : Vector2.zero;
            int length = TrailLength(mult, minMultiplier, maxSegments);
            // pas entre deux carrés : au plus 1,5 px du chemin parcouru (sinon, en saut rapide au niveau 9, des pointillés)
            Vector2 recent = SampleAt(Time.time - 0.05f, out _);
            float spacing = SegmentSpacing((history[(head - 1 + Capacity) % Capacity] - recent).magnitude / 0.05f, segmentSpacing);
            for (int pan = 0; pan < 2; pan++)
            {
                for (int i = 0; i < maxSegments; i++)
                {
                    var sr = segs[pan * maxSegments + i];
                    if (i >= length || i >= count) { sr.gameObject.SetActive(false); continue; }
                    float wanted = Time.time - (i + 1) * spacing;
                    Vector2 p = SampleAt(wanted, out float sign);
                    float wave = Mathf.Sin(Time.time * 14f - i * 0.18f) * 0.035f * (i / (float)maxSegments);
                    float tilt = pan == 0 ? 0.045f : -0.02f;
                    // calque acteurs : recalé sur la grille de l'écran comme le héros (CameraRig.ActorShift)
                    var pos = new Vector3(PixelScreen.Snap(p.x + shift.x), PixelScreen.Snap(p.y + sign * (tilt + wave)), 0f);
                    sr.transform.position = pos;
                    float fade = 1f - i / (float)maxSegments * 0.7f;
                    sr.color = new Color(color.r, color.g, color.b, fade);
                    sr.transform.localScale = Vector3.one * (pan == 0 && i < length / 3 ? 3f : 2f);   // plus épais près de la tête
                    sr.gameObject.SetActive(true);
                }
            }
        }

        /// <summary>Point d'attache à l'instant `time` (interpolé entre deux images), pour une traînée continue ; `sign` :
        /// sens de la gravité à cet instant.</summary>
        Vector2 SampleAt(float time, out float sign)
        {
            for (int k = 1; k < count; k++)
            {
                int newer = (head - k + Capacity * 2) % Capacity;
                int older = (head - 1 - k + Capacity * 2) % Capacity;
                if (times[older] <= time)
                {
                    float span = Mathf.Max(0.0001f, times[newer] - times[older]);
                    sign = signs[newer];
                    return Vector2.Lerp(history[older], history[newer], Mathf.Clamp01((time - times[older]) / span));
                }
            }
            int oldest = (head - count + Capacity) % Capacity;
            sign = signs[oldest];
            return history[oldest];
        }
    }
}
