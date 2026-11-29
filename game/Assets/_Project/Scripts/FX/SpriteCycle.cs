using UnityEngine;

namespace Kenta.FX
{
    /// <summary>Anime un SpriteRenderer en boucle à vitesse fixe (pièce qui tourne), phase décalée par objet.</summary>
    [RequireComponent(typeof(SpriteRenderer))]
    public class SpriteCycle : MonoBehaviour
    {
        [SerializeField] Sprite[] frames;
        [SerializeField, Min(0.5f)] float fps = 8f;

        SpriteRenderer sr;
        float phase;

        /// <summary>`startPhase` négatif : phase au hasard (pièces) ; sinon la même pour tous (tuiles qui se raccordent).</summary>
        public void Setup(Sprite[] list, float framesPerSecond = 8f, float startPhase = -1f)
        {
            frames = list;
            fps = framesPerSecond;
            phase = startPhase < 0f ? Random.value * 4f : startPhase;
            if (sr == null) sr = GetComponent<SpriteRenderer>();
            if (frames != null && frames.Length > 0) sr.sprite = frames[0];
        }

        void Awake() => sr = GetComponent<SpriteRenderer>();

        // optimisation (près de 400 pièces dans le niveau 01) : on n'anime que ce qui est à l'écran
        void Start() => enabled = sr != null && sr.isVisible;
        void OnBecameVisible() => enabled = true;
        void OnBecameInvisible() => enabled = false;

        void Update()
        {
            if (frames == null || frames.Length == 0) return;
            sr.sprite = frames[(int)((Time.unscaledTime * fps + phase) % frames.Length)];
        }
    }
}
