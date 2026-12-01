using System;
using System.Collections;
using Kenta.Rhythm;
using Kenta.UI;
using UnityEngine;
using UnityEngine.UI;

namespace Kenta.FX
{
    /// <summary>
    /// La fin du niveau 9 : l'écran tranché en deux par le coup final sur la Sourdine (retours du 30/11 : « que ça tranche
    /// carrément l'écran en 2 », puis du 01/12 : « on coupe l'écran et ça joue encore ; il faut que ce soit waouh,
    /// propre, ralenti, flash, et la victoire qui apparaît »). La partie est arrêtée (RunManager.StartFinale), puis :
    /// 1. l'image de l'écran se fige, éclair blanc, arrêt sur image ;
    /// 2. le trait traverse l'écran au ralenti pendant que la musique ralentit et s'éteint (bande qui s'arrête) ; second
    ///    éclair quand il touche le bord ;
    /// 3. les deux moitiés glissent lentement le long de la coupe et s'écartent sur un fond de lumière qui passe du blanc
    ///    à la nuit ;
    /// 4. « VICTOIRE ! » tombe, frappe, l'écran tremble ; puis `onDone` (le niveau est gagné : écran de fin).
    /// Tout en interface standard, temps réel : la capture d'écran (`ScreenCapture.CaptureScreenshotAsTexture`, en fin
    /// d'image), deux masques tournés (Mask + Image) qui gardent chacun un côté de la coupe, l'image dedans non tournée
    /// (les pixels restent alignés), le texte en police pixel du jeu (agrandi d'un facteur entier).
    /// </summary>
    public class ScreenSlash : MonoBehaviour
    {
        const float Angle = 17f;              // pente de la coupe (degrés) : celle des moitiés du boss (sourdine_half_*, mesurée)
        const float FreezeSeconds = 0.16f;    // arrêt sur image après l'éclair
        const float DrawSeconds = 0.45f;      // le trait traverse l'écran, au ralenti
        const float SplitSeconds = 1.5f;      // les moitiés s'écartent
        const float TitleAt = 0.55f;          // « VICTOIRE ! » tombe à ce moment de l'écart (0..1)
        const float TitleFall = 0.2f;
        const float HoldSeconds = 1.3f;       // on savoure avant l'écran de fin
        const float MusicStopSeconds = 1.1f;
        static readonly Color Night = new(0.05f, 0.04f, 0.1f, 1f);
        static readonly Color Gold = new(1f, 0.82f, 0.23f, 1f);
        static ScreenSlash instance;

        Canvas canvas;
        RectTransform maskTop, maskBottom, line, titleRoot;
        RawImage shotTop, shotBottom;
        Image lineImage, flash, backdrop;
        PixelText title;
        Texture2D shot;
        bool playing;

        /// <summary>Lance la fin (sans effet si elle est déjà en cours) ; `onDone` à la fin de la séquence.</summary>
        public static void PlayFinale(Action onDone, Vector2 cutWorld)
        {
            if (instance == null)
            {
                var go = new GameObject("ScreenSlash");
                instance = go.AddComponent<ScreenSlash>();
                instance.Build();
            }
            if (!instance.playing) instance.StartCoroutine(instance.Run(onDone, cutWorld));
        }

        /// <summary>Arrête et cache tout (changement d'écran, reprise).</summary>
        public static void Stop()
        {
            if (instance == null) return;
            instance.StopAllCoroutines();
            instance.Hide();
        }

        void Build()
        {
            canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 30000;                                       // devant tout, interface comprise
            gameObject.AddComponent<CanvasScaler>().uiScaleMode = CanvasScaler.ScaleMode.ConstantPixelSize;
            backdrop = FullScreen("Backdrop");                                 // derrière les moitiés : la lumière de la fente
            (maskTop, shotTop) = MakeHalf("Top");
            (maskBottom, shotBottom) = MakeHalf("Bottom");
            var lg = new GameObject("Line", typeof(RectTransform), typeof(Image));
            line = (RectTransform)lg.transform;
            line.SetParent(transform, false);
            lineImage = lg.GetComponent<Image>();
            lineImage.color = Color.white;
            lineImage.raycastTarget = false;
            var tg = new GameObject("Title", typeof(RectTransform));
            titleRoot = (RectTransform)tg.transform;
            titleRoot.SetParent(transform, false);
            var font = FindFirstObjectByType<PixelText>(FindObjectsInactive.Include);
            if (font != null && font.Font != null)
            {
                var pg = new GameObject("Text", typeof(RectTransform));
                pg.transform.SetParent(titleRoot, false);
                title = pg.AddComponent<PixelText>();
                title.Setup(font.Font, "VICTOIRE !", Gold, PixelText.Align.Center, 3);
                title.Outline = true;
            }
            flash = FullScreen("Flash");                                       // devant tout
            Hide();
        }

        Image FullScreen(string name)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            var r = (RectTransform)go.transform;
            r.SetParent(transform, false);
            r.anchorMin = Vector2.zero;
            r.anchorMax = Vector2.one;
            r.offsetMin = r.offsetMax = Vector2.zero;
            var img = go.GetComponent<Image>();
            img.raycastTarget = false;
            return img;
        }

        (RectTransform, RawImage) MakeHalf(string name)
        {
            // le masque : un grand rectangle tourné de Angle, dont un bord passe par le centre de l'écran
            var mg = new GameObject("Mask" + name, typeof(RectTransform), typeof(Image), typeof(Mask));
            var m = (RectTransform)mg.transform;
            m.SetParent(transform, false);
            var mi = mg.GetComponent<Image>();
            mi.color = Color.white;
            mi.raycastTarget = false;
            mg.GetComponent<Mask>().showMaskGraphic = false;
            // l'image de l'écran dedans, tournée en sens inverse : elle reste droite à l'écran
            var sg = new GameObject("Shot", typeof(RectTransform), typeof(RawImage));
            var s = (RectTransform)sg.transform;
            s.SetParent(m, false);
            var raw = sg.GetComponent<RawImage>();
            raw.raycastTarget = false;
            return (m, raw);
        }

        void Hide()
        {
            playing = false;
            foreach (var go in new[] { maskTop?.gameObject, maskBottom?.gameObject, line?.gameObject, flash?.gameObject,
                                       backdrop?.gameObject, titleRoot?.gameObject })
                if (go != null) go.SetActive(false);
            if (shot != null)
            {
                Destroy(shot);
                shot = null;
            }
        }

        void OnDestroy()
        {
            if (shot != null) Destroy(shot);
            if (instance == this) instance = null;
        }

        /// <summary>Le point de la coupe à l'écran (pixels, depuis le centre) : le centre du boss, là où ses moitiés se
        /// séparent (le cadre du jeu remplit l'écran : 1920×1080 sur la borne).</summary>
        static Vector2 CutOnScreen(Vector2 world, float w, float h)
        {
            var cam = CameraRig.Instance != null ? CameraRig.Instance.Cam : null;
            if (cam == null) return Vector2.zero;
            Vector3 vp = cam.WorldToViewportPoint(world);
            var p = new Vector2((vp.x - 0.5f) * w, (vp.y - 0.5f) * h);
            return new Vector2(Mathf.Clamp(p.x, -w * 0.45f, w * 0.45f), Mathf.Clamp(p.y, -h * 0.45f, h * 0.45f));
        }

        IEnumerator Run(Action onDone, Vector2 cutWorld)
        {
            playing = true;
            yield return new WaitForEndOfFrame();
            if (shot != null) Destroy(shot);
            shot = ScreenCapture.CaptureScreenshotAsTexture();
            if (shot == null)
            {
                // capture impossible : on garde l'essentiel, la victoire
                Hide();
                onDone?.Invoke();
                yield break;
            }
            shot.filterMode = FilterMode.Point;

            float w = Screen.width, h = Screen.height;
            float px = Mathf.Max(1f, Mathf.Round(h / 180f));                    // un pixel d'interface (×6 en 1080p)
            float diag = Mathf.Sqrt(w * w + h * h) * 2f;
            Vector2 along = new(Mathf.Cos(Angle * Mathf.Deg2Rad), Mathf.Sin(Angle * Mathf.Deg2Rad));   // le long de la coupe
            Vector2 normal = new(-along.y, along.x);                                                  // vers la moitié du haut
            Vector2 cut = Snap(CutOnScreen(cutWorld, w, h), px);
            Place(maskTop, shotTop, diag, w, h, +1, cut);
            Place(maskBottom, shotBottom, diag, w, h, -1, cut);
            backdrop.gameObject.SetActive(true);
            backdrop.color = Color.white;
            flash.gameObject.SetActive(true);
            flash.color = new Color(1f, 1f, 1f, 0.5f);                          // 50 % au plus (photosensibilité)
            var conductor = Conductor.Instance;
            ActionSfx.Instance?.PlayResource("sfx_finale_slash", 1f);        // la lame : souffle, puis « shing » métallique

            // 1. arrêt sur image : l'éclair retombe, rien ne bouge
            float t = 0f;
            while (t < FreezeSeconds)
            {
                t += Time.unscaledDeltaTime;
                flash.color = new Color(1f, 1f, 1f, 0.5f * (1f - t / FreezeSeconds));
                yield return null;
            }

            // 2. le trait traverse l'écran au ralenti ; la musique ralentit et s'éteint
            line.gameObject.SetActive(true);
            line.localRotation = Quaternion.Euler(0f, 0f, Angle);
            line.pivot = new Vector2(0f, 0.5f);
            float lineLen = diag * 0.5f;
            line.anchoredPosition = cut - along * lineLen * 0.5f;
            lineImage.color = Color.white;
            float thick = 2f * px;
            float music = 0f;
            t = 0f;
            while (t < DrawSeconds)
            {
                t += Time.unscaledDeltaTime;
                music += Time.unscaledDeltaTime;
                float u = Mathf.Clamp01(t / DrawSeconds);
                float e = u * u * (3f - 2f * u);                                // part et arrive en douceur : le ralenti
                line.sizeDelta = new Vector2(Mathf.Round(lineLen * e), thick);
                FadeMusic(conductor, music);
                yield return null;
            }
            flash.color = new Color(1f, 1f, 1f, 0.45f);                         // second éclair : la coupe est faite
            CameraRig.Instance?.Shake(0.4f, 0.3f);
            ActionSfx.Instance?.PlayResource("sfx_finale_boom", 1f);         // l'écran se fend : impact sourd

            // 3. les moitiés s'écartent lentement ; le fond passe du blanc à la nuit ; « VICTOIRE ! » tombe
            t = 0f;
            bool titleShown = false, titleLanded = false;
            float landedAt = 0f;
            Vector2 titleRest = new(0f, Mathf.Round(h * 0.06f / px) * px);
            while (t < SplitSeconds + HoldSeconds)
            {
                float dt = Time.unscaledDeltaTime;
                t += dt;
                music += dt;
                FadeMusic(conductor, music);
                float u = Mathf.Clamp01(t / SplitSeconds);
                float e = u * u * u;                                            // ralenti au début, puis elles filent
                float slide = e * w * 0.45f, gap = (0.01f + e * 1.1f) * h;
                maskTop.anchoredPosition = cut + Snap(along * slide + normal * gap, px);
                maskBottom.anchoredPosition = cut + Snap(-along * slide - normal * gap, px);
                line.sizeDelta = new Vector2(lineLen, thick * (1f + 3f * Mathf.Clamp01(u * 3f)));
                lineImage.color = new Color(1f, 1f, 1f, 1f - Mathf.Clamp01((u - 0.2f) * 2.5f));
                backdrop.color = Color.Lerp(Color.white, Night, Mathf.Clamp01(u * 1.6f));
                flash.color = new Color(1f, 1f, 1f, Mathf.Max(0f, flash.color.a - dt * 2f));

                if (title != null && u >= TitleAt)
                {
                    if (!titleShown)
                    {
                        titleShown = true;
                        titleRoot.gameObject.SetActive(true);
                        float k = Mathf.Max(1f, Mathf.Round(px));               // texte de l'interface : agrandi d'un facteur entier
                        titleRoot.localScale = new Vector3(k, k, 1f);
                    }
                    float f = Mathf.Clamp01((t - TitleAt * SplitSeconds) / TitleFall);
                    Vector2 pos = titleRest + new Vector2(0f, Mathf.Round((1f - f * f) * h * 0.6f / px) * px);
                    if (f >= 1f && !titleLanded)
                    {
                        titleLanded = true;
                        landedAt = t;
                        flash.color = new Color(Gold.r, Gold.g, Gold.b, 0.35f);
                        ActionSfx.Instance?.UiConfirm();
                    }
                    if (titleLanded)
                    {
                        float s = t - landedAt;                                 // l'écran tremble à l'impact
                        float amp = s < 0.3f ? (1f - s / 0.3f) * 3f * px : 0f;
                        pos += new Vector2(Mathf.Round(UnityEngine.Random.Range(-amp, amp) / px) * px,
                                           Mathf.Round(UnityEngine.Random.Range(-amp, amp) / px) * px);
                    }
                    titleRoot.anchoredPosition = pos;
                }
                yield return null;
            }
            if (conductor != null)
            {
                conductor.Stop();
                conductor.SetPitch(1f);                                         // prête pour la suite (menus, rejouer)
                conductor.SetVolume(1f);
            }
            onDone?.Invoke();                                                   // le niveau est gagné : écran de fin
            Hide();
        }

        /// <summary>La musique ralentit et s'éteint en MusicStopSeconds (une bande qui s'arrête).</summary>
        static void FadeMusic(Conductor conductor, float t)
        {
            if (conductor == null) return;
            float u = Mathf.Clamp01(t / MusicStopSeconds);
            conductor.SetPitch(Mathf.Lerp(1f, 0.3f, u));
            conductor.SetVolume(1f - u);
        }

        /// <summary>Un masque tourné qui couvre un côté de la coupe (side +1 : au-dessus), et l'image de l'écran dedans, droite.</summary>
        void Place(RectTransform mask, RawImage img, float size, float w, float h, int side, Vector2 cut)
        {
            mask.gameObject.SetActive(true);
            mask.anchorMin = mask.anchorMax = new Vector2(0.5f, 0.5f);
            mask.pivot = new Vector2(0.5f, side > 0 ? 0f : 1f);                   // le bord de la coupe passe par le centre
            mask.sizeDelta = new Vector2(size, size);
            mask.localRotation = Quaternion.Euler(0f, 0f, Angle);
            mask.anchoredPosition = cut;                                        // le bord du masque passe par la coupe
            img.texture = shot;
            img.color = Color.white;
            var r = img.rectTransform;
            r.anchorMin = r.anchorMax = new Vector2(0.5f, side > 0 ? 0f : 1f);    // repère : la coupe (pivot du masque)
            r.pivot = new Vector2(0.5f, 0.5f);
            r.sizeDelta = new Vector2(w, h);
            r.localRotation = Quaternion.Euler(0f, 0f, -Angle);                    // droite à l'écran
            r.anchoredPosition = Quaternion.Euler(0f, 0f, -Angle) * (-cut);        // et centrée sur l'écran, pas sur la coupe
        }

        static Vector2 Snap(Vector2 v, float px) => new(Mathf.Round(v.x / px) * px, Mathf.Round(v.y / px) * px);
    }
}
