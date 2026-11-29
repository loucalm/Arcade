using System.Collections;
using UnityEngine;

namespace Kenta.FX
{
    /// <summary>
    /// Mort du héros façon arcade (die and retry, ADR-049) : la chute à la renverse sur 6 images était molle pour une mort
    /// qu'on voit à chaque essai. Au coup : arrêt sur image (le monde se fige 70 ms sur l'image du coup), puis le héros
    /// éclate en un anneau d'éclats de pixels à ses couleurs, avec une onde de choc de pixels qui s'élargit. À la reprise,
    /// des éclats se rassemblent sur lui. Tout est en pixels entiers (pas de rotation ni d'échelle fractionnaire), calque
    /// des acteurs (lisible quand le monde passe en négatif), temps réel (indépendant de l'arrêt sur image). Pool créé une
    /// fois : rien n'est alloué pendant le jeu.
    /// </summary>
    public class DeathBurst : MonoBehaviour
    {
        // réglé après capture en jeu (29/11) : à 4 px, les éclats se lisaient comme de la poussière
        const int RingCount = 16, InnerCount = 12, WaveCount = 32, CoreCount = 1, GatherCount = 16;
        const int PoolSize = RingCount + InnerCount + WaveCount + CoreCount;
        const float HitStopSeconds = 0.07f;
        const float BurstSeconds = 0.55f, WaveSeconds = 0.32f, CoreSeconds = 0.12f, GatherSeconds = 0.24f;
        const int Order = 40;                           // devant le héros, le niveau et les pièces

        public static DeathBurst Instance { get; private set; }

        struct Shard
        {
            public SpriteRenderer sr;
            public Vector2 dir;
            public float speed, startPx, endPx;
            public Color color;
            public int kind;                            // 0 = anneau, 1 = éclat intérieur, 2 = onde de choc, 3 = éclair au centre
        }

        readonly Shard[] shards = new Shard[PoolSize];
        readonly SpriteRenderer[] gather = new SpriteRenderer[GatherCount];
        readonly Color[] palette = new Color[3];
        Vector2 center;
        float burstAt = -1f, gatherAt = -1f;
        Transform gatherTarget;
        Vector2 gatherOffset;
        bool hitStopActive;

        /// <summary>Crée l'effet une fois (sous `parent`) ; `pixel` = sprite d'un pixel du monde (LevelTheme.pixel).</summary>
        public static DeathBurst Ensure(Transform parent, Sprite pixel)
        {
            if (Instance != null || pixel == null) return Instance;
            var go = new GameObject("DeathBurst");
            go.transform.SetParent(parent, false);
            Instance = go.AddComponent<DeathBurst>();
            Instance.Build(pixel);
            return Instance;
        }

        void Build(Sprite pixel)
        {
            int layer = Mathf.Max(0, LayerMask.NameToLayer("Actors"));
            gameObject.layer = layer;
            SpriteRenderer Make(string name)
            {
                var g = new GameObject(name) { layer = layer };
                g.transform.SetParent(transform, false);
                var sr = g.AddComponent<SpriteRenderer>();
                sr.sprite = pixel;
                sr.sortingOrder = Order;
                g.SetActive(false);
                return sr;
            }
            for (int i = 0; i < PoolSize; i++) shards[i].sr = Make($"Shard_{i}");
            for (int i = 0; i < GatherCount; i++) gather[i] = Make($"Gather_{i}");
        }

        void OnDisable()
        {
            if (hitStopActive) { Time.timeScale = 1f; hitStopActive = false; }    // jamais de jeu figé si on quitte au milieu
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        /// <summary>
        /// La mort : arrêt sur image, puis l'éclatement autour de `at` (centre du corps). `onBurst` est appelé à l'instant
        /// de l'éclatement (cacher le héros). `accent` = couleur du héros (bandeau) ; s'y ajoutent le blanc et une encre.
        /// </summary>
        public void Explode(Vector2 at, Color accent, System.Action onBurst)
        {
            center = at;
            palette[0] = accent;
            palette[1] = Color.white;
            palette[2] = new Color(0.11f, 0.08f, 0.17f);
            StopAllCoroutines();
            StartCoroutine(HitStopThenBurst(onBurst));
        }

        IEnumerator HitStopThenBurst(System.Action onBurst)
        {
            hitStopActive = true;
            Time.timeScale = 0f;                        // l'image du coup reste à l'écran : on sent l'impact
            yield return new WaitForSecondsRealtime(HitStopSeconds);
            Time.timeScale = 1f;
            hitStopActive = false;
            onBurst?.Invoke();
            StartBurst();
        }

        void StartBurst()
        {
            burstAt = Time.unscaledTime;
            int k = 0;
            for (int i = 0; i < RingCount; i++, k++)        // anneau régulier : la signature de la mort
            {
                float a = i * Mathf.PI * 2f / RingCount;
                shards[k] = Set(shards[k], new Vector2(Mathf.Cos(a), Mathf.Sin(a)), 15f, 8f, 3f, palette[i % 2], 0);
            }
            for (int i = 0; i < InnerCount; i++, k++)       // éclats plus lents, décalés d'un demi-pas, aux trois couleurs
            {
                float a = (i + 0.5f) * Mathf.PI * 2f / InnerCount;
                shards[k] = Set(shards[k], new Vector2(Mathf.Cos(a), Mathf.Sin(a)), 8f, 6f, 2f, palette[i % 3], 1);
            }
            for (int i = 0; i < WaveCount; i++, k++)        // onde de choc : un cercle de pixels blancs qui s'élargit
            {
                float a = i * Mathf.PI * 2f / WaveCount;
                shards[k] = Set(shards[k], new Vector2(Mathf.Cos(a), Mathf.Sin(a)), 0f, 4f, 2f, Color.white, 2);
            }
            shards[k] = Set(shards[k], Vector2.zero, 0f, 24f, 2f, Color.white, 3); // éclair blanc au centre, qui se résorbe
        }

        static Shard Set(Shard s, Vector2 dir, float speed, float startPx, float endPx, Color c, int kind)
        {
            s.dir = dir;
            s.speed = speed;
            s.startPx = startPx;
            s.endPx = endPx;
            s.color = c;
            s.kind = kind;
            s.sr.gameObject.SetActive(true);
            return s;
        }

        /// <summary>Reprise : des éclats se rassemblent sur le héros (qui court déjà), puis disparaissent.</summary>
        public void Gather(Transform target, Vector2 offset, Color accent)
        {
            gatherTarget = target;
            gatherOffset = offset;
            gatherAt = Time.unscaledTime;
            for (int i = 0; i < GatherCount; i++)
            {
                gather[i].color = i % 2 == 0 ? accent : Color.white;
                gather[i].gameObject.SetActive(true);
            }
        }

        static float Snap(float v) => Mathf.Round(v * PixelScreen.Ppu) / PixelScreen.Ppu;

        void LateUpdate()
        {
            if (burstAt >= 0f) UpdateBurst(Time.unscaledTime - burstAt);
            if (gatherAt >= 0f) UpdateGather(Time.unscaledTime - gatherAt);
        }

        void UpdateBurst(float t)
        {
            if (t > BurstSeconds)
            {
                for (int i = 0; i < PoolSize; i++) shards[i].sr.gameObject.SetActive(false);
                burstAt = -1f;
                return;
            }
            for (int i = 0; i < PoolSize; i++)
            {
                ref var s = ref shards[i];
                float k, dist, alpha;
                if (s.kind == 3)
                {
                    k = Mathf.Clamp01(t / CoreSeconds);
                    dist = 0f;
                    alpha = k < 1f ? 1f : 0f;
                }
                else if (s.kind == 2)
                {
                    k = Mathf.Clamp01(t / WaveSeconds);
                    dist = 0.3f + 4.2f * (1f - (1f - k) * (1f - k));
                    alpha = 1f - k;
                }
                else
                {
                    k = Mathf.Clamp01(t / BurstSeconds);
                    // vitesse qui retombe vite : un « pop » net puis les éclats flottent
                    dist = s.speed * (1f - Mathf.Exp(-6f * t)) / 6f;
                    alpha = k < 0.6f ? 1f : 1f - (k - 0.6f) / 0.4f;
                }
                float px = Mathf.Max(1f, Mathf.Round(Mathf.Lerp(s.startPx, s.endPx, k)));
                var p = center + s.dir * dist;
                s.sr.transform.position = new Vector3(Snap(p.x), Snap(p.y), 0f);
                s.sr.transform.localScale = new Vector3(px, px, 1f);
                var c = s.color;
                c.a = Mathf.Clamp01(alpha);
                s.sr.color = c;
            }
        }

        void UpdateGather(float t)
        {
            if (t > GatherSeconds || gatherTarget == null)
            {
                for (int i = 0; i < GatherCount; i++) gather[i].gameObject.SetActive(false);
                gatherAt = -1f;
                return;
            }
            float k = t / GatherSeconds;
            float e = k * k;                                 // accélère vers le héros
            Vector2 c = (Vector2)gatherTarget.position + gatherOffset;
            float r = Mathf.Lerp(2.6f, 0f, e);
            for (int i = 0; i < GatherCount; i++)
            {
                float a = i * Mathf.PI * 2f / GatherCount + k * 1.2f;
                var p = c + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r;
                gather[i].transform.position = new Vector3(Snap(p.x), Snap(p.y), 0f);
                float px = Mathf.Max(1f, Mathf.Round(Mathf.Lerp(6f, 2f, k)));
                gather[i].transform.localScale = new Vector3(px, px, 1f);
            }
        }
    }
}
