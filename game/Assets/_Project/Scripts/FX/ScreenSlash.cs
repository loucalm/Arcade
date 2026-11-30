using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace Kenta.FX
{
    /// <summary>
    /// L'écran tranché en deux (niveau 9, coup final sur la Sourdine ; retour du 30/11 : « pas assez spectaculaire, je
    /// veux que ça tranche carrément l'écran en 2 ») : l'image de l'écran est figée au coup, un trait blanc la traverse
    /// en diagonale, puis les deux moitiés glissent le long de la coupe et s'écartent, et découvrent le jeu qui continue
    /// dessous (le monde retrouve ses couleurs). Le panneau de victoire suit, à la fin du morceau.
    /// Tout en interface standard : la capture d'écran (`ScreenCapture.CaptureScreenshotAsTexture`, en fin d'image),
    /// deux masques tournés (Mask + Image) qui gardent chacun un côté de la coupe, l'image dedans non tournée (les pixels
    /// restent alignés). Temps réel, ~1,6 s, aucun objet de scène (créé au premier coup).
    /// </summary>
    public class ScreenSlash : MonoBehaviour
    {
        const float Angle = 18f;              // pente de la coupe (degrés) : montante vers la droite, comme le coup
        const float DrawSeconds = 0.09f;      // le trait traverse l'écran
        const float HoldSeconds = 0.14f;      // impact : tout tient, l'image tremble
        const float SplitSeconds = 1.3f;      // les moitiés s'écartent puis sortent
        static ScreenSlash instance;

        Canvas canvas;
        RectTransform maskTop, maskBottom, line;
        RawImage shotTop, shotBottom;
        Image lineImage, flash;
        Texture2D shot;
        bool playing;

        /// <summary>Lance la coupe (sans effet si elle est déjà en cours).</summary>
        public static void Play()
        {
            if (instance == null)
            {
                var go = new GameObject("ScreenSlash");
                instance = go.AddComponent<ScreenSlash>();
                instance.Build();
            }
            if (!instance.playing) instance.StartCoroutine(instance.Run());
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
            var fg = new GameObject("Flash", typeof(RectTransform), typeof(Image));
            var fr = (RectTransform)fg.transform;
            fr.SetParent(transform, false);
            fr.anchorMin = Vector2.zero;
            fr.anchorMax = Vector2.one;
            fr.offsetMin = fr.offsetMax = Vector2.zero;
            flash = fg.GetComponent<Image>();
            flash.raycastTarget = false;
            (maskTop, shotTop) = MakeHalf("Top");
            (maskBottom, shotBottom) = MakeHalf("Bottom");
            var lg = new GameObject("Line", typeof(RectTransform), typeof(Image));
            line = (RectTransform)lg.transform;
            line.SetParent(transform, false);
            lineImage = lg.GetComponent<Image>();
            lineImage.color = Color.white;
            lineImage.raycastTarget = false;
            Hide();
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
            if (maskTop != null) maskTop.gameObject.SetActive(false);
            if (maskBottom != null) maskBottom.gameObject.SetActive(false);
            if (line != null) line.gameObject.SetActive(false);
            if (flash != null) flash.gameObject.SetActive(false);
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

        IEnumerator Run()
        {
            playing = true;
            yield return new WaitForEndOfFrame();
            if (shot != null) Destroy(shot);
            shot = ScreenCapture.CaptureScreenshotAsTexture();
            if (shot == null)
            {
                Hide();
                yield break;
            }
            shot.filterMode = FilterMode.Point;

            float w = Screen.width, h = Screen.height;
            float diag = Mathf.Sqrt(w * w + h * h) * 2f;
            Vector2 along = new(Mathf.Cos(Angle * Mathf.Deg2Rad), Mathf.Sin(Angle * Mathf.Deg2Rad));   // le long de la coupe
            Vector2 normal = new(-along.y, along.x);                                                  // vers la moitié du haut
            Place(maskTop, shotTop, diag, w, h, +1);
            Place(maskBottom, shotBottom, diag, w, h, -1);

            // le trait : du bas à gauche au haut à droite, en DrawSeconds
            line.gameObject.SetActive(true);
            line.localRotation = Quaternion.Euler(0f, 0f, Angle);
            line.pivot = new Vector2(0f, 0.5f);
            float lineLen = diag * 0.5f;
            line.anchoredPosition = -along * lineLen * 0.5f;
            float thick = Mathf.Max(4f, Mathf.Round(h / 180f) * 2f);               // 2 px d'interface
            float t = 0f;
            while (t < DrawSeconds)
            {
                t += Time.unscaledDeltaTime;
                line.sizeDelta = new Vector2(lineLen * Mathf.Clamp01(t / DrawSeconds), thick);
                yield return null;
            }
            line.sizeDelta = new Vector2(lineLen, thick * 2f);
            flash.gameObject.SetActive(true);
            flash.transform.SetSiblingIndex(0);                                // derrière les moitiés : il éclaire la fente
            flash.color = new Color(1f, 1f, 1f, 0.45f);                        // 45 % au plus (photosensibilité)

            // impact : l'image tremble, le trait s'épaissit
            t = 0f;
            float px = Mathf.Max(1f, Mathf.Round(h / 180f));                       // un pixel d'interface
            while (t < HoldSeconds)
            {
                t += Time.unscaledDeltaTime;
                Vector2 jolt = new Vector2(Random.Range(-2, 3), Random.Range(-2, 3)) * px;
                maskTop.anchoredPosition = jolt;
                maskBottom.anchoredPosition = -jolt;
                line.sizeDelta = new Vector2(lineLen, thick * (2f + 2f * t / HoldSeconds));
                yield return null;
            }

            // les moitiés glissent le long de la coupe et s'écartent ; le trait s'efface
            t = 0f;
            while (t < SplitSeconds)
            {
                t += Time.unscaledDeltaTime;
                float u = Mathf.Clamp01(t / SplitSeconds);
                float e = 1f - (1f - u) * (1f - u) * (1f - u);                     // part vite, ralentit
                float slide = e * w * 0.35f, gap = (0.04f + e * e * 0.9f) * h;
                maskTop.anchoredPosition = Snap(along * slide + normal * gap, px);
                maskBottom.anchoredPosition = Snap(-along * slide - normal * gap, px);
                var c = lineImage.color;
                c.a = 1f - Mathf.Clamp01(u * 3f);
                lineImage.color = c;
                flash.color = new Color(1f, 1f, 1f, 0.45f * (1f - Mathf.Clamp01(u * 2.5f)));   // la lumière dans la fente s'éteint
                yield return null;
            }
            Hide();
        }

        /// <summary>Un masque tourné qui couvre un côté de la coupe (side +1 : au-dessus), et l'image de l'écran dedans, droite.</summary>
        void Place(RectTransform mask, RawImage img, float size, float w, float h, int side)
        {
            mask.gameObject.SetActive(true);
            mask.anchorMin = mask.anchorMax = new Vector2(0.5f, 0.5f);
            mask.pivot = new Vector2(0.5f, side > 0 ? 0f : 1f);                   // le bord de la coupe passe par le centre
            mask.sizeDelta = new Vector2(size, size);
            mask.localRotation = Quaternion.Euler(0f, 0f, Angle);
            mask.anchoredPosition = Vector2.zero;
            img.texture = shot;
            img.color = Color.white;
            var r = img.rectTransform;
            r.anchorMin = r.anchorMax = new Vector2(0.5f, side > 0 ? 0f : 1f);    // repère : le centre de l'écran
            r.pivot = new Vector2(0.5f, 0.5f);
            r.sizeDelta = new Vector2(w, h);
            r.localRotation = Quaternion.Euler(0f, 0f, -Angle);                    // droite à l'écran
            r.anchoredPosition = Vector2.zero;
        }

        static Vector2 Snap(Vector2 v, float px) => new(Mathf.Round(v.x / px) * px, Mathf.Round(v.y / px) * px);
    }
}
