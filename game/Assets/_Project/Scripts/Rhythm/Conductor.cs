using System;
using UnityEngine;

namespace Kenta.Rhythm
{
    /// <summary>
    /// Horloge maître du jeu : tout ce qui dépend du rythme lit SongTime / SongBeat ou s'abonne à OnBeat.
    ///
    /// Source de vérité = position de lecture audio (timeSamples). Sur WebGL cette position avance par
    /// paquets : on avance donc une horloge lissée avec unscaledDeltaTime et on la recale sur l'audio
    /// à chaque nouveau paquet (correction douce, ou saut si la dérive dépasse resyncThreshold).
    /// Démarrage via Play() + timeSamples : PlayScheduled/dspTime ne sont pas garantis sur WebGL.
    /// </summary>
    [RequireComponent(typeof(AudioSource))]
    public class Conductor : MonoBehaviour
    {
        public static Conductor Instance { get; private set; }

        [Tooltip("Au-delà de cette dérive (s), l'horloge lissée saute sur la position audio.")]
        [SerializeField] float resyncThreshold = 0.02f;
        [Tooltip("Part de l'erreur corrigée à chaque paquet audio sous le seuil (0..1).")]
        [SerializeField, Range(0f, 1f)] float softCorrection = 0.1f;

        /// <summary>Appelé une fois par beat entier franchi (beat 0, 1, 2…). beat % BeatsPerBar == 0 → début de mesure.</summary>
        public event Action<int> OnBeat;
        /// <summary>Appelé quand un morceau non bouclé se termine.</summary>
        public event Action OnSongEnd;

        public SongData Song { get; private set; }
        public bool IsPlaying { get; private set; }
        public float Bpm => Song != null ? Song.bpm : 120f;
        public int BeatsPerBar => Song != null ? Song.beatsPerBar : 4;
        public double SecondsPerBeat => 60.0 / Bpm;

        /// <summary>Temps du morceau en secondes, 0 = beat 0 (offset déjà retiré).</summary>
        public double SongTime => smoothedAudioTime + loopCount * clipLength - Offset;
        /// <summary>Position en beats (fractionnaire).</summary>
        public double SongBeat => SongTime / SecondsPerBeat;
        /// <summary>Dernière dérive mesurée entre horloge lissée et audio (s), pour le debug.</summary>
        public double LastDrift { get; private set; }

        AudioSource source;
        double smoothedAudioTime;
        double lastRawAudioTime = -1;
        double clipLength;
        int loopCount;
        int lastBeat = -1;
        // WebGL : le navigateur décode le clip en asynchrone. Tant que frequency/samples valent 0,
        // on ne peut ni seeker ni lire la position : on mémorise le seek et on l'applique plus tard.
        double pendingSeekBeat = double.NaN;

        double Offset => Song != null ? Song.offsetSeconds : 0.0;

        void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
            source = GetComponent<AudioSource>();
            source.playOnAwake = false;
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        /// <summary>Temps (s) d'un beat, relatif au beat 0. Position monde : x = BeatToSeconds(beat) * runSpeed.</summary>
        public double BeatToSeconds(double beat) => beat * SecondsPerBeat;
        public double SecondsToBeat(double seconds) => seconds / SecondsPerBeat;

        /// <summary>Lance un morceau à partir d'un beat donné (0 = début). loop = pour les musiques de menu.</summary>
        public void Play(SongData song, double startBeat = 0, bool loop = false, bool useRemix = false)
        {
            AudioClip clip = useRemix && song.remixClip != null ? song.remixClip : song.clip;
            if (clip == null) { Debug.LogError($"Conductor: pas de clip pour « {song.title} »."); return; }

            Song = song;
            source.clip = clip;
            source.loop = loop;
            source.pitch = 1f;                     // la fin du niveau 9 ralentit la musique (SetPitch)
            clipLength = 0;
            source.Play();
            IsPlaying = true;
            Seek(startBeat);
        }

        /// <summary>Repositionne la lecture sur un beat (checkpoint / respawn).</summary>
        public void Seek(double beat)
        {
            if (source.clip == null) return;
            lastBeat = (int)Math.Floor(beat) - 1;
            if (!IsClipReady()) { pendingSeekBeat = beat; smoothedAudioTime = 0; loopCount = 0; return; }
            pendingSeekBeat = double.NaN;

            double audioTime = Math.Max(0.0, BeatToSeconds(beat) + Offset);
            loopCount = 0;
            if (source.loop && clipLength > 0)
            {
                loopCount = (int)(audioTime / clipLength);
                audioTime -= loopCount * clipLength;
            }
            source.timeSamples = Mathf.Clamp((int)(audioTime * source.clip.frequency), 0, source.clip.samples - 1);
            smoothedAudioTime = audioTime;
            lastRawAudioTime = audioTime;
        }

        bool IsClipReady()
        {
            var clip = source.clip;
            if (clip == null || clip.frequency <= 0 || clip.samples <= 0) return false;
            if (clipLength <= 0) clipLength = (double)clip.samples / clip.frequency;
            return true;
        }

        public void Stop()
        {
            source.Stop();
            IsPlaying = false;
        }

        public void SetVolume(float volume) => source.volume = volume;

        /// <summary>Vitesse de lecture (1 = normale) : la musique qui ralentit et s'éteint à la fin du niveau 9
        /// (FX/ScreenSlash). Remise à 1 par Play.</summary>
        public void SetPitch(float pitch) => source.pitch = Mathf.Max(0.05f, pitch);

        /// <summary>
        /// Source arrêtée (hors boucle) : le morceau est fini si le temps lissé a atteint la fin du clip, ou si la
        /// dernière position audio lue en était à moins de 0,5 s (le temps lissé peut avoir un peu de retard quand la
        /// source s'arrête : sans ce second test, la fin était ratée).
        /// </summary>
        public static bool ReachedEnd(double smoothedTime, double lastRawTime, double clipLength)
            => clipLength > 0 && (smoothedTime >= clipLength - 0.05 || lastRawTime >= clipLength - 0.5);

        /// <summary>
        /// Fin d'un morceau joué une fois (pas en boucle), dans les trois cas rencontrés :
        /// 1. le temps du morceau a atteint la longueur du clip, que la source se dise arrêtée ou non : en build Web (la
        ///    borne), une source peut rester « en lecture » après la fin, sa position figée ; sans ce test, la fin n'était
        ///    jamais vue et le héros courait dans le vide jusqu'à mourir (bug du 26/11 sur la borne) ;
        /// 2. la position audio est revenue d'un coup au début alors qu'on était dans la seconde moitié du clip : c'est la
        ///    source qui a fini et repart à 0 (sinon la correction de dérive faisait recommencer le niveau) ;
        /// 3. la source s'est arrêtée juste après sa dernière position lue (temps lissé un peu en retard, voir ReachedEnd).
        /// Avant l'autorisation du son en WebGL, la source est arrêtée au début : ce n'est pas une fin.
        /// </summary>
        public static bool SongEnded(bool loop, bool sourcePlaying, double smoothedTime, double lastRawTime,
                                     double rawTime, double clipLength)
        {
            if (loop || clipLength <= 0) return false;
            if (smoothedTime >= clipLength - 0.05) return true;
            if (rawTime < lastRawTime - clipLength * 0.5) return true;
            return !sourcePlaying && ReachedEnd(smoothedTime, lastRawTime, clipLength);
        }

        void Update()
        {
            if (!IsPlaying) return;
            if (!IsClipReady()) return;
            if (!double.IsNaN(pendingSeekBeat)) Seek(pendingSeekBeat);

            // Fin de morceau (SongEnded) : sur le temps du morceau, pas sur isPlaying seul. En WebGL, isPlaying peut être
            // faux tant que le navigateur n'a pas autorisé l'audio, et rester vrai après la fin du clip.
            bool stopped = !source.isPlaying && !source.loop;
            double rawAudioTime = (double)source.timeSamples / source.clip.frequency;
            if (SongEnded(source.loop, source.isPlaying, smoothedAudioTime, lastRawAudioTime, rawAudioTime, clipLength))
            {
                IsPlaying = false;
                OnSongEnd?.Invoke();
                return;
            }

            // Bouclage du clip : la position audio repart de 0.
            if (source.loop && rawAudioTime < lastRawAudioTime - clipLength * 0.5)
            {
                loopCount++;
                smoothedAudioTime -= clipLength;
            }

            smoothedAudioTime += Time.unscaledDeltaTime * source.pitch;

            // Nouveau paquet audio → on mesure la dérive et on corrige.
            // piège : une source arrêtée en fin de clip repart à 0 ; sans ce garde, la correction recalait le temps
            // du morceau sur 0 et le niveau recommençait (fin ratée d'une image lente)
            if (rawAudioTime != lastRawAudioTime && !stopped)
            {
                double drift = rawAudioTime - smoothedAudioTime;
                LastDrift = drift;
                if (Math.Abs(drift) > resyncThreshold) smoothedAudioTime = rawAudioTime;
                else smoothedAudioTime += drift * softCorrection;
                lastRawAudioTime = rawAudioTime;
            }

            int beat = (int)Math.Floor(SongBeat);
            while (lastBeat < beat)
            {
                lastBeat++;
                if (lastBeat >= 0) OnBeat?.Invoke(lastBeat);
            }
        }
    }
}
