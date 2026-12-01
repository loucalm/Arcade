using System;
using System.Collections.Generic;
using Kenta.Core;
using Kenta.Player;
using UnityEngine;

namespace Kenta.FX
{
    /// <summary>
    /// Les deux pans du bandeau (docs/da-kenta.md § 4), qui forment la traînée du héros. Refaite le 30/11 (retour : « pas
    /// propre ») :
    /// - elle part du **nœud du bandeau de l'image affichée** (`Resources/hero_knots.json`, écrit par
    ///   `tools/heros-v2/knots.py`) : avant, d'un seul point mesuré sur l'attente, elle flottait loin de la tête pendant
    ///   le saut, le salto, la frappe ou la liane ;
    /// - elle est **dessinée pixel par pixel** dans une petite texture (un seul sprite) : avant, une chaîne de carrés
    ///   semi-transparents qui se chevauchaient (taches plus sombres, marches, pointillés). Deux pans : celui du dessous
    ///   plus sombre, derrière ; celui du dessus avec un liseré clair ; contour sombre de 1 px ; 3 px près du nœud, 1 px
    ///   au bout ; ils s'écartent et ondulent de plus en plus vers le bout, qui s'efface en trame (pas de transparence) ;
    /// - sa longueur se compte en pixels de chemin (rien sous ×4, 12 px à ×4, 48 px à ×8, `TrailLength`), avec un point
    ///   tous les 1,5 px : un ruban plein à toute vitesse. Avec FX/SpeedFx, c'est
    /// l'effet de vitesse de la course. En gravité inversée, le héros est retourné (tête en bas) : la traînée part de sa
    /// tête, sous ses pieds ; le sens de la gravité est gardé avec chaque position de l'historique, pour qu'elle se
    /// retourne avec le héros au portail au lieu de sauter d'un coup.
    /// </summary>
    [DefaultExecutionOrder(10)]   // après HeroAnimator : l'image du héros (et donc son nœud) de cette image est choisie
    public class BandanaTrail : MonoBehaviour
    {
        [SerializeField] Transform target;
        [SerializeField] Sprite pixel;          // ancien ruban en carrés ; gardé pour la scène, plus utilisé
        [SerializeField] Vector2 anchor = new(-0.18f, 0.95f);
        [SerializeField] Color color = Color.white;
        [Tooltip("Multiplicateur à partir duquel la traînée s'allonge (récompense du combo) ; en dessous, elle reste courte.")]
        [SerializeField] int minMultiplier = 4;

        const int Capacity = 128;
        const int TexW = 160, TexH = 96;        // toile de la traînée (px) ; le nœud à 12 px du bord droit, à mi-hauteur
        const int HeadMargin = 12;
        const int MaxPixels = 48;               // longueur au plus (×8), comme la traînée d'origine
        const int MaxPoints = 48;               // MaxPixels / PointStep, et un peu de marge

        Vector2[] history;            // point d'attache (nœud) du héros, déjà retourné en gravité inversée
        float[] signs;                // +1 gravité normale, −1 inversée : sens des ondulations de ce point
        float[] times;
        PlayerController player;
        int head, count;

        SpriteRenderer ribbon;
        Texture2D tex;
        Color32[] buf;
        readonly Vector2Int[] pts = new Vector2Int[MaxPoints];
        readonly float[] offUp = new float[MaxPoints], offDown = new float[MaxPoints], signAt = new float[MaxPoints];
        int minX, minY, maxX, maxY;                // cadre des pixels dessinés (contour)
        int actorsLayer = -1;

        public Color Color { get => color; set => color = value; }
        /// <summary>Point d'attache depuis les pieds (u) quand l'image n'a pas de nœud mesuré (HeroSpriteSet.bandanaAnchor).</summary>
        public Vector2 Anchor { get => anchor; set => anchor = value; }
        /// <summary>Le sprite du héros : son image donne le nœud du bandeau (posé par RunManager.ApplyHero).</summary>
        public SpriteRenderer HeroSprite { get; set; }

        void Awake()
        {
            history = new Vector2[Capacity];
            signs = new float[Capacity];
            times = new float[Capacity];
            if (target != null) player = target.GetComponent<PlayerController>();
            actorsLayer = LayerMask.NameToLayer("Actors");

            tex = new Texture2D(TexW, TexH, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, name = "BandanaTrail",
            };
            buf = new Color32[TexW * TexH];
            tex.SetPixels32(buf);
            tex.Apply(false);
            var go = new GameObject("Ribbon");
            go.layer = gameObject.layer;   // calque acteurs
            go.transform.SetParent(transform, false);
            ribbon = go.AddComponent<SpriteRenderer>();
            ribbon.sprite = Sprite.Create(tex, new Rect(0, 0, TexW, TexH), Vector2.zero, PixelScreen.Ppu, 0, SpriteMeshType.FullRect);
            ribbon.sortingOrder = 19;      // juste derrière le héros (20)
            go.SetActive(false);
        }

        void OnDestroy()
        {
            if (tex != null) Destroy(tex);
        }

        /// <summary>
        /// Longueur de la traînée, en pixels de chemin derrière le nœud : rien sous ×`minMultiplier` (le bandeau dessiné
        /// suffit), 12 px à ×4, puis +9 px par cran, jusqu'à `maxPixels` : la petite traînée d'origine, récompense du combo
        /// (retour du 01/12 : le long ruban dès ×1 n'était pas ce qui était demandé).
        /// </summary>
        public static int TrailLength(int mult, int minMultiplier, int maxPixels)
        {
            int m = Mathf.Max(1, mult);
            if (m < minMultiplier) return 0;
            return Mathf.Min(maxPixels, 12 + (m - minMultiplier) * 9);
        }

        /// <summary>Pas (px de chemin) entre deux points du ruban.</summary>
        public const float PointStep = 1.5f;

        /// <summary>Point d'attache de la traînée (le nœud) : au-dessus des pieds, ou en dessous tête en bas.</summary>
        public static Vector2 AnchorPoint(Vector2 feet, Vector2 anchor, bool inverted) =>
            new(feet.x + anchor.x, feet.y + (inverted ? -anchor.y : anchor.y));

        /// <summary>Épaisseur (px) d'un pan à la position `t` (0 au nœud, 1 au bout) : 3, 2 puis 1 en haut ; 2 puis 1 en bas.</summary>
        public static int Thickness(bool upper, float t) => upper ? (t < 0.35f ? 3 : t < 0.75f ? 2 : 1) : (t < 0.5f ? 2 : 1);

        // ---- nœud du bandeau de chaque image (Resources/hero_knots.json, tools/heros-v2/knots.py)

        [Serializable] class KnotEntry { public string sprite; public float x, y; }
        [Serializable] class KnotFile { public KnotEntry[] knots; }

        static Dictionary<string, Vector2> knotsByName;
        readonly Dictionary<Sprite, Vector2> knotCache = new();
        readonly HashSet<Sprite> noKnot = new();

        /// <summary>Lit le fichier des nœuds (nom du sprite → nœud en unités depuis le pivot du sprite).</summary>
        public static Dictionary<string, Vector2> ParseKnots(string json)
        {
            var map = new Dictionary<string, Vector2>();
            if (string.IsNullOrEmpty(json)) return map;
            var file = JsonUtility.FromJson<KnotFile>(json);
            if (file?.knots == null) return map;
            foreach (var k in file.knots)
                if (!string.IsNullOrEmpty(k.sprite)) map[k.sprite] = new Vector2(k.x, k.y);
            return map;
        }

        /// <summary>Nœud de l'image affichée, sinon le point d'attache du héros. Sans allocation après le premier passage
        /// de chaque image (`Sprite.name` alloue : le résultat est gardé par sprite).</summary>
        Vector2 CurrentAnchor()
        {
            var sprite = HeroSprite != null ? HeroSprite.sprite : null;
            if (sprite == null) return anchor;
            if (knotCache.TryGetValue(sprite, out var k)) return k;
            if (noKnot.Contains(sprite)) return anchor;
            if (knotsByName == null)
            {
                var asset = Resources.Load<TextAsset>("hero_knots");
                knotsByName = ParseKnots(asset != null ? asset.text : null);
            }
            if (knotsByName.TryGetValue(sprite.name, out k))
            {
                knotCache[sprite] = k;
                return k;
            }
            noKnot.Add(sprite);
            return anchor;
        }

        float flashUntil = -1f;
        const float FlashSeconds = 0.3f;

        /// <summary>Le bandeau flashe en blanc, puis revient à sa couleur (montée du multiplicateur).</summary>
        public void Flash() => flashUntil = Time.time + FlashSeconds;

        public void Clear()
        {
            count = 0;
            if (ribbon != null) ribbon.gameObject.SetActive(false);
        }

        /// <summary>Le héros n'est pas affiché (mort, éclaté) : pas de traînée.</summary>
        bool HeroHidden() => HeroSprite != null && (!HeroSprite.enabled || !HeroSprite.gameObject.activeInHierarchy);

        void LateUpdate()
        {
            if (target == null || !target.gameObject.activeInHierarchy || HeroHidden())
            {
                Clear();
                return;
            }
            bool inverted = player != null && player.IsInverted;
            // à plus de 125 i/s (éditeur), la dernière position est remplacée tant qu'elle est à moins de 8 ms de
            // l'avant-dernière : l'historique couvre au moins 1 s, quelle que soit la cadence
            if (count > 1 && Time.time - times[(head - 2 + Capacity) % Capacity] < 0.008f)
            {
                head = (head - 1 + Capacity) % Capacity;
                count--;
            }
            history[head] = AnchorPoint(target.position, CurrentAnchor(), inverted);
            signs[head] = inverted ? -1f : 1f;
            times[head] = Time.time;
            head = (head + 1) % Capacity;
            count = Mathf.Min(count + 1, Capacity);
            if (count < 2)
            {
                ribbon.gameObject.SetActive(false);
                return;
            }

            int mult = RunManager.Instance != null ? RunManager.Instance.Multiplier : 1;
            int lengthPx = TrailLength(mult, minMultiplier, MaxPixels);
            // dans le plan du fond, le héros est dessiné avec le monde (pas de recalage d'écran), derrière le niveau
            bool front = gameObject.layer == actorsLayer;
            Vector2 shift = front && CameraRig.Instance != null ? CameraRig.Instance.ActorShift : Vector2.zero;
            ribbon.gameObject.layer = gameObject.layer;
            ribbon.sortingOrder = front ? 19 : -46;
            ribbon.color = front ? Color.white : new Color(0.62f, 0.62f, 0.78f);

            // points du ruban tous les PointStep px de chemin, en remontant l'historique (un ruban plein à toute vitesse)
            int newest = (head - 1 + Capacity) % Capacity;
            Vector2 p0 = history[newest];
            int ox = Mathf.RoundToInt((p0.x + shift.x) * PixelScreen.Ppu) - (TexW - HeadMargin);
            int oy = Mathf.RoundToInt(p0.y * PixelScreen.Ppu) - TexH / 2;
            int n = Walk(newest, lengthPx, shift, ox, oy);
            if (n < 2)
            {
                ribbon.gameObject.SetActive(false);                                 // à l'arrêt : le bandeau dessiné suffit
                return;
            }
            float now = Time.time;
            int length = Mathf.Max(1, Mathf.RoundToInt(lengthPx / PointStep));
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)length;
                float amp = 0.4f + 2.2f * t;                                         // ondule de plus en plus vers le bout
                float sign = signAt[i];
                offUp[i] = sign * (1f + 2f * t + Mathf.Sin(now * 13f - i * 0.33f) * amp);
                offDown[i] = sign * (-1f - 2.5f * t + Mathf.Sin(now * 13f - i * 0.33f + 1.3f) * amp);
            }

            Array.Clear(buf, 0, buf.Length);
            float flash = Mathf.Clamp01((flashUntil - Time.time) / FlashSeconds);   // 1 au flash, 0 ensuite
            var c0 = Color.Lerp(new Color(color.r, color.g, color.b, 1f), Color.white, flash * 0.85f);
            Color32 body = c0;
            Color32 dark = new Color(c0.r * 0.6f, c0.g * 0.6f, c0.b * 0.6f, 1f);
            Color32 light = Color.Lerp(c0, Color.white, 0.4f);
            minX = minY = int.MaxValue;
            maxX = maxY = int.MinValue;
            DrawPan(n, length, offDown, false, dark, dark);       // le pan du dessous, derrière
            DrawPan(n, length, offUp, true, body, light);         // le pan du dessus, avec son liseré clair
            Outline(new Color(color.r * 0.22f, color.g * 0.22f, color.b * 0.22f, 1f));   // contour sombre, comme les sprites
            tex.SetPixels32(buf);
            tex.Apply(false);

            ribbon.transform.position = new Vector3(ox / (float)PixelScreen.Ppu, oy / (float)PixelScreen.Ppu, 0f);
            ribbon.gameObject.SetActive(true);
        }

        /// <summary>Remonte l'historique depuis le nœud et pose un point tous les PointStep px de chemin, jusqu'à `lengthPx`
        /// (pixels de la toile dans `pts`, sens de la gravité dans `signAt`). Rend le nombre de points.</summary>
        int Walk(int newest, int lengthPx, Vector2 shift, int ox, int oy)
        {
            float ppu = PixelScreen.Ppu;
            Vector2 prev = (history[newest] + new Vector2(shift.x, 0f)) * ppu;
            pts[0] = new Vector2Int(Mathf.RoundToInt(prev.x) - ox, Mathf.RoundToInt(prev.y) - oy);
            signAt[0] = signs[newest];
            int n = 1;
            float walked = 0f, nextAt = PointStep;
            for (int k = 1; k < count && n < MaxPoints && walked < lengthPx; k++)
            {
                int idx = (newest - k + Capacity) % Capacity;
                Vector2 cur = (history[idx] + new Vector2(shift.x, 0f)) * ppu;
                float seg = Vector2.Distance(prev, cur);
                if (seg > 40f) break;                                                // reprise, portail : pas de ruban à travers l'écran
                while (seg > 0f && walked + seg >= nextAt && n < MaxPoints && nextAt <= lengthPx)
                {
                    Vector2 q = Vector2.Lerp(prev, cur, (nextAt - walked) / seg);
                    pts[n] = new Vector2Int(Mathf.RoundToInt(q.x) - ox, Mathf.RoundToInt(q.y) - oy);
                    signAt[n] = signs[idx];
                    n++;
                    nextAt += PointStep;
                }
                walked += seg;
                prev = cur;
            }
            return n;
        }

        /// <summary>Contour de 1 px autour des pixels dessinés (4 voisins), dans leur cadre seulement.</summary>
        void Outline(Color32 c)
        {
            if (maxX < minX) return;
            int x0 = Mathf.Max(0, minX - 1), x1 = Mathf.Min(TexW - 1, maxX + 1);
            int y0 = Mathf.Max(0, minY - 1), y1 = Mathf.Min(TexH - 1, maxY + 1);
            for (int y = y0; y <= y1; y++)
            {
                for (int x = x0; x <= x1; x++)
                {
                    int i = y * TexW + x;
                    if (buf[i].a != 0) continue;
                    bool near = (x > 0 && buf[i - 1].a == 255) || (x < TexW - 1 && buf[i + 1].a == 255)
                                || (y > 0 && buf[i - TexW].a == 255) || (y < TexH - 1 && buf[i + TexW].a == 255);
                    if (near) buf[i] = new Color32(c.r, c.g, c.b, 254);           // 254 : un contour ne fait pas de contour
                }
            }
        }

        void DrawPan(int n, int length, float[] offsets, bool upper, Color32 c, Color32 edge)
        {
            int px = pts[0].x, py = pts[0].y + Mathf.RoundToInt(offsets[0]);
            for (int i = 1; i < n; i++)
            {
                int x = pts[i].x, y = pts[i].y + Mathf.RoundToInt(offsets[i]);
                float t = i / (float)Mathf.Max(1, length);
                Line(px, py, x, y, Thickness(upper, t), c, edge, t > 0.8f);         // le bout s'efface en trame
                px = x;
                py = y;
            }
        }

        /// <summary>Segment de Bresenham, chaque pixel étiré en hauteur de `th` px (le haut en `edge`).</summary>
        void Line(int x0, int y0, int x1, int y1, int th, Color32 c, Color32 edge, bool dither)
        {
            int dx = Mathf.Abs(x1 - x0), dy = -Mathf.Abs(y1 - y0);
            int sx = x0 < x1 ? 1 : -1, sy = y0 < y1 ? 1 : -1;
            int err = dx + dy;
            for (int guard = 0; guard < 512; guard++)
            {
                Stamp(x0, y0, th, c, edge, dither);
                if (x0 == x1 && y0 == y1) break;
                int e2 = 2 * err;
                if (e2 >= dy) { err += dy; x0 += sx; }
                if (e2 <= dx) { err += dx; y0 += sy; }
            }
        }

        void Stamp(int x, int y, int th, Color32 c, Color32 edge, bool dither)
        {
            if (x < 0 || x >= TexW) return;
            int top = y + th / 2;
            for (int k = 0; k < th; k++)
            {
                int yy = top - k;
                if (yy < 0 || yy >= TexH) continue;
                if (dither && ((x + yy) & 1) == 0) continue;
                var px = k == 0 && th >= 2 ? edge : c;
                if (dither) px.a = 253;                                              // le bout en trame n'a pas de contour
                buf[yy * TexW + x] = px;
                if (x < minX) minX = x;
                if (x > maxX) maxX = x;
                if (yy < minY) minY = yy;
                if (yy > maxY) maxY = yy;
            }
        }
    }
}
