using System;
using UnityEngine;

namespace Kenta.Rhythm
{
    /// <summary>
    /// Sons d'action quantifiés à la double-croche (invariant n°4) : un son déclenché un peu avant
    /// la double-croche suivante est retardé pour tomber pile dessus. Le joueur « joue la musique ».
    /// Pool de sources pour les sons qui se chevauchent.
    /// </summary>
    public class ActionSfx : MonoBehaviour
    {
        public static ActionSfx Instance { get; private set; }

        [SerializeField] AudioClip jump, hit, kill, lum, land, hurt, checkpoint;
        [Tooltip("Mort du héros (die and retry, ADR-049) : explosion chiptune de tools/gen-sfx.py. Vide = le son « hurt ».")]
        [SerializeField] AudioClip death;
        [Tooltip("Tremplin et cuirassé (ADR-050) : « boing » de ressort de tools/gen-sfx.py. Vide = le son de saut.")]
        [SerializeField] AudioClip spring;
        [Tooltip("Note pincée d'un ennemi tué (un la à 440 Hz, une octave sous la pièce), tools/gen-sfx.py.")]
        [SerializeField] AudioClip enemyNote;
        [Tooltip("Mêmes sons, plus graves (la 440 et 220 Hz pour la pièce, 110 Hz pour l'ennemi) : le jeu prend le plus proche de la note (ADR-051).")]
        [SerializeField] AudioClip lumMid, lumLow, enemyNoteLow;
        [Tooltip("Version chiptune (morceaux 8-bit, chart `sfx: chip`) : pièce en onde pulse 880 / 440 / 220 Hz, ennemi en triangle 440 / 110 Hz.")]
        [SerializeField] AudioClip lumChip, lumChipMid, lumChipLow, enemyNoteChip, enemyNoteChipLow;
        [Tooltip("Volume des pièces (0,55 jusqu'au 29/11 : trop fort, couvrait la musique).")]
        [SerializeField, Range(0f, 1f)] float lumGain = 0.3f;
        [SerializeField, Min(1)] int voices = 12;
        [Tooltip("Grille de quantification en beats (0,25 = double-croche).")]
        [SerializeField] float quantizeBeats = 0.25f;
        [SerializeField, Range(0f, 1f)] float volume = 0.8f;

        // Gamme pentatonique (demi-tons) : les lignes de lums jouent une petite mélodie.
        static readonly int[] Pentatonic = { 0, 2, 4, 7, 9, 12, 14, 16, 19, 21, 24 };

        AudioSource[] pool;
        int next;

        void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
            pool = new AudioSource[voices];
            for (int i = 0; i < voices; i++)
            {
                pool[i] = gameObject.AddComponent<AudioSource>();
                pool[i].playOnAwake = false;
            }
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        public void Jump() => Play(jump, 1f, 0.7f);
        /// <summary>Son de frappe du héros choisi (null : son commun).</summary>
        public AudioClip HeroHit { get; set; }

        public void Hit() => Play(HeroHit != null ? HeroHit : hit, 1f, 0.6f);
        public void Kill(float gain = 1f) => Play(kill, 1f, 0.9f * gain);

        /// <summary>
        /// Ennemi tué ou écrasé : la note de la mélodie à son temps (`semitones` par rapport au la de la pièce, comme les
        /// pièces), en note pincée une octave plus bas, jouée sur le temps de l'ennemi (retour du 29/11 : des sons qui
        /// viennent de la musique). Sans note ou sans son : rien.
        /// </summary>
        public void EnemyNote(int semitones, double beat, float gain = 0f)
        {
            if (Soft) return;                                            // timbre « soft » (Givre) : pas de note
            bool chip = Chip && enemyNoteChip != null;
            // une octave sous la pièce : la 440 Hz = -12, la 110 Hz = -36 dans le repère de la pièce (la 880 Hz)
            var clip = chip ? Pick(semitones - 12, enemyNoteChip, -12, enemyNoteChipLow, -36, null, 0, out float pitch)
                            : Pick(semitones - 12, enemyNote, -12, enemyNoteLow, -36, null, 0, out pitch);
            if (clip != null) PlayAtBeat(clip, pitch, 0.45f * (gain > 0f ? gain : 1f), beat);
        }
        public void Land() => Play(land, 1f, 0.5f, quantized: false);
        public void Hurt() => Play(hurt, 1f, 0.9f, quantized: false);
        public void Death() => Play(death != null ? death : hurt, 1f, 1f, quantized: false);
        public void Spring() => Play(spring != null ? spring : jump, 1f, 0.8f);
        public void Checkpoint() => Play(checkpoint, 1f, 0.8f);

        /// <summary>Lum n°index d'une ligne : la note monte dans la gamme.</summary>
        public void Lum(int index) =>
            Play(lum, Mathf.Pow(2f, Pentatonic[Mathf.Clamp(index, 0, Pentatonic.Length - 1)] / 12f), 0.55f);

        /// <summary>Pièce qui joue une note de la mélodie : `semitones` par rapport au la du son de pièce.</summary>
        public void LumNote(int semitones) => Play(lum, Mathf.Pow(2f, Mathf.Clamp(semitones, -24, 24) / 12f), lumGain);

        /// <summary>
        /// Note de la pièce posée au temps `beat` de la chart, jouée sur ce temps-là (2026-11-27). On ramasse une pièce
        /// dès qu'on passe à moins du rayon de ramassage, soit environ 0,3 temps avant elle : la quantification à la
        /// double-croche la plus proche la faisait sonner une double-croche trop tôt, à chaque pièce.
        /// </summary>
        /// <summary>Timbre du niveau : chiptune pour un morceau 8-bit (RunManager, d'après la chart), sinon kalimba.</summary>
        public bool Chip { get; set; }
        /// <summary>Timbre « guitar » (la Forge, 01/12) : les pièces jouent un coup de guitare saturé (Resources/Sfx).</summary>
        public bool Guitar { get; set; }
        /// <summary>Timbre « soft » (le Givre, 01/12) : pièces en tic discret sur la croche, ennemis sans note.</summary>
        public bool Soft { get; set; }

        /// <summary>Règle le timbre d'après le champ `sfx` de la chart : "chip", "guitar", "soft" ou vide (kalimba).</summary>
        public void SetTimbre(string sfx)
        {
            Chip = sfx == "chip";
            Guitar = sfx == "guitar";
            Soft = sfx == "soft";
        }

        AudioClip guitar, guitarMid, guitarLow;
        bool guitarLoaded;

        bool LoadGuitar()
        {
            if (!guitarLoaded)
            {
                guitarLoaded = true;
                guitar = Resources.Load<AudioClip>("Sfx/sfx_lum_guitar");
                guitarMid = Resources.Load<AudioClip>("Sfx/sfx_lum_guitar_mid");
                guitarLow = Resources.Load<AudioClip>("Sfx/sfx_lum_guitar_low");
            }
            return guitar != null || guitarMid != null || guitarLow != null;
        }

        /// <summary>
        /// Pièce : note de l'accord qui sonne (`semitones` par rapport au la 880 Hz), sur son temps, au volume du morceau à
        /// ce moment (`gain` 0…1 ; 0 = plein), dans le timbre du niveau (ADR-051).
        /// </summary>
        public void LumNote(int semitones, double beat, float gain = 0f)
        {
            if (Soft)
            {
                // timbre « soft » (01/12, le Givre : « les sons me desservent, pas sur le rythme ») : un tic sans note,
                // discret, sur la croche la plus proche
                PlayAtBeat(hit, 1.7f, 0.16f, System.Math.Round(beat * 2.0) / 2.0);
                return;
            }
            if (Guitar && LoadGuitar())
            {
                var g = Pick(semitones, guitar, 0, guitarMid, -12, guitarLow, -24, out float gp);
                PlayAtBeat(g, gp, 0.85f * lumGain * (gain > 0f ? gain : 1f), beat);
                return;
            }
            bool chip = Chip && lumChip != null;
            var clip = chip ? Pick(semitones, lumChip, 0, lumChipMid, -12, lumChipLow, -24, out float pitch)
                            : Pick(semitones, lum, 0, lumMid, -12, lumLow, -24, out pitch);
            PlayAtBeat(clip, pitch, lumGain * (gain > 0f ? gain : 1f), beat);
        }

        /// <summary>
        /// Montée du multiplicateur (30/11) : arpège de trois notes (fondamentale, quinte, octave) sur la note de la dernière
        /// pièce `root` (donc dans le ton), à la croche à partir de la croche qui suit `beat`, un peu plus haut à chaque cran.
        /// </summary>
        public void MultiplierUp(int root, int multiplier, double beat)
        {
            int r = root + (multiplier >= 6 ? 12 : 0);                  // les derniers crans, une octave plus haut
            double start = System.Math.Ceiling(beat * 2.0 + 0.01) / 2.0;
            LumNote(r, start, 0.8f);
            LumNote(r + 7, start + 0.5, 0.8f);
            LumNote(r + 12, start + 1.0, 0.9f);
        }

        /// <summary>Accord final d'une suite de pièces prise sans raté (30/11) : deux notes de l'accord sous la dernière pièce,
        /// sur son temps, un peu moins fort qu'elle.</summary>
        public void LumChord(int a, int b, double beat, float gain = 0f)
        {
            float g = gain > 0f ? gain : 1f;
            LumNote(a, beat, g * 0.75f);
            LumNote(b, beat, g * 0.6f);
        }

        /// <summary>
        /// Le son le plus proche de la note (`semitones` par rapport au la 880 Hz) parmi trois versions à des octaves
        /// différentes (`baseA` … : leur note dans ce repère), et la transposition qui reste à faire. Une version absente
        /// est ignorée.
        /// </summary>
        public static AudioClip Pick(int semitones, AudioClip a, int baseA, AudioClip b, int baseB, AudioClip c, int baseC, out float pitch)
        {
            semitones = Mathf.Clamp(semitones, -40, 24);
            AudioClip best = null;
            int bestBase = 0;
            void Try(AudioClip clip, int bs)              // sans tableau : appelé à chaque pièce, rien n'est alloué
            {
                if (clip == null) return;
                if (best == null || Mathf.Abs(semitones - bs) < Mathf.Abs(semitones - bestBase)) { best = clip; bestBase = bs; }
            }
            Try(a, baseA);
            Try(b, baseB);
            Try(c, baseC);
            pitch = Mathf.Pow(2f, (semitones - bestBase) / 12f);
            return best;
        }

        /// <summary>Délai (s) jusqu'au temps `beat` (0 s'il est passé ou trop loin : plus d'une demi-mesure).</summary>
        public static double DelayUntil(double nowBeat, double beat, double secondsPerBeat, double maxBeats = 2.0)
        {
            double ahead = beat - nowBeat;
            return ahead > 0 && ahead <= maxBeats ? ahead * secondsPerBeat : 0;
        }

        /// <summary>Joue un son sur un temps précis de la chart ; s'il est déjà passé, tout de suite (quantifié).</summary>
        public void PlayAtBeat(AudioClip clip, float pitch, float gain, double beat)
        {
            var conductor = Conductor.Instance;
            if (conductor == null || !conductor.IsPlaying) { Play(clip, pitch, gain); return; }
            double delay = DelayUntil(conductor.SongBeat, beat, conductor.SecondsPerBeat);
            if (delay <= 0) { Play(clip, pitch, gain); return; }
            if (clip == null || pool == null) return;
            var source = pool[next];
            next = (next + 1) % pool.Length;
            source.Stop();
            source.clip = clip;
            source.pitch = pitch;
            source.volume = gain * volume;
            source.PlayDelayed((float)delay);
        }

        readonly System.Collections.Generic.Dictionary<string, AudioClip> resourceClips = new();

        /// <summary>Son rangé dans Resources/Sfx (fin du niveau 9…), joué tout de suite, chargé une fois.</summary>
        public void PlayResource(string name, float gain = 1f)
        {
            if (!resourceClips.TryGetValue(name, out var clip))
            {
                clip = Resources.Load<AudioClip>("Sfx/" + name);
                resourceClips[name] = clip;
            }
            if (clip != null) Play(clip, 1f, gain, quantized: false);
        }

        /// <summary>Menus (30/11) : petit « tic » chiptune au déplacement, un peu plus aigu vers le haut de la liste.</summary>
        public void UiMove(int direction) => Play(UiClip, direction < 0 ? 1.12f : 0.94f, 0.3f, quantized: false);

        /// <summary>Menus : validation, un arpège majeur rapide qui monte (do, mi, sol, do).</summary>
        public void UiConfirm()
        {
            var clip = UiClip;
            PlayAfter(clip, 1f, 0.45f, 0f);
            PlayAfter(clip, 1.26f, 0.45f, 0.06f);
            PlayAfter(clip, 1.5f, 0.5f, 0.12f);
            PlayAfter(clip, 2f, 0.55f, 0.18f);
        }

        AudioClip UiClip => lumChipMid != null ? lumChipMid : lumChip != null ? lumChip : lumMid != null ? lumMid : lum;

        void PlayAfter(AudioClip clip, float pitch, float gain, float delay)
        {
            if (clip == null || pool == null) return;
            var source = pool[next];
            next = (next + 1) % pool.Length;
            source.Stop();
            source.clip = clip;
            source.pitch = pitch;
            source.volume = gain * volume;
            if (delay > 0.004f) source.PlayDelayed(delay);
            else source.Play();
        }

        public void Play(AudioClip clip, float pitch = 1f, float gain = 1f, bool quantized = true)
        {
            if (clip == null || pool == null) return;
            var source = pool[next];
            next = (next + 1) % pool.Length;
            source.Stop();
            source.clip = clip;
            source.pitch = pitch;
            source.volume = gain * volume;

            double delay = 0;
            var conductor = Conductor.Instance;
            if (quantized && conductor != null && conductor.IsPlaying)
            {
                double beat = conductor.SongBeat;
                double target = Math.Round(beat / quantizeBeats) * quantizeBeats;
                if (target > beat) delay = (target - beat) * conductor.SecondsPerBeat;
            }

            if (delay > 0.004) source.PlayDelayed((float)delay);
            else source.Play();
        }
    }
}
