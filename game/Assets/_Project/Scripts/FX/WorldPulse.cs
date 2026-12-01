using Kenta.Core;
using Kenta.Rhythm;
using UnityEngine;

namespace Kenta.FX
{
    /// <summary>
    /// Le monde vit avec la musique (retour du 30/11 : « un grand oui » au monde qui pulse, et des drops plus marqués) :
    /// - **pulsation** : sur chaque temps, la lumière et les couleurs du monde montent puis retombent (attaque de 30 ms,
    ///   puis décroissance continue : pas un cran), plus fort sur le 1er temps de la mesure et aux refrains ;
    /// - **drop** (`section_change` d'intensité ≥ 1, ou changement de monde) : onde de choc qui part du héros et traverse
    ///   l'écran, couleurs saturées pendant une mesure ;
    /// - **respiration** de la caméra aux refrains : ±1,5 px de haut en bas sur une mesure, au sous-pixel.
    /// Seulement le calque du monde (shader `Kenta/PixelDisplay`, variables globales `_KentaBeat`, `_KentaWave`) : le
    /// héros, les ennemis et l'interface ne changent pas. Créé par RunManager (aucun objet de scène).
    /// </summary>
    [DefaultExecutionOrder(-40)]   // après CameraRig (−50), avant le rendu
    public class WorldPulse : MonoBehaviour
    {
        static readonly int BeatId = Shader.PropertyToID("_KentaBeat");
        static readonly int WaveId = Shader.PropertyToID("_KentaWave");
        const float WaveSeconds = 0.75f;
        const float BreathPx = 1.5f;

        public static WorldPulse Instance { get; private set; }

        float dropAt = -99f;          // temps réel du dernier drop
        double dropBeat = -99;
        Vector2 waveCenter;

        void Awake() => Instance = this;

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
            Shader.SetGlobalVector(BeatId, Vector4.zero);
            Shader.SetGlobalVector(WaveId, Vector4.zero);
        }

        /// <summary>Force de la section (0..1) d'après son nom : refrains et tempêtes à fond, passages calmes à peine.</summary>
        public static float SectionStrength(string name)
        {
            if (string.IsNullOrEmpty(name)) return 0.5f;
            string n = name.ToLowerInvariant();
            if (n.Contains("refrain") || n.Contains("tempête") || n.Contains("montée") || n.Contains("drop")
                || n.Contains("chaos") || n.Contains("avalanche") || n.Contains("dernier") || n.Contains("final"))
                return 1f;
            if (n.Contains("intro") || n.Contains("pause") || n.Contains("blanc") || n.Contains("pont") || n == "fin")
                return 0.25f;
            return 0.5f;
        }

        /// <summary>Enveloppe d'un temps (0..1) à la position `phase` (0..1) dans le temps : attaque courte, puis retombe.</summary>
        public static float BeatEnvelope(float phase)
        {
            phase = Mathf.Repeat(phase, 1f);
            return phase < 0.06f ? phase / 0.06f : Mathf.Exp(-(phase - 0.06f) * 5f);
        }

        /// <summary>Un drop : onde de choc depuis le héros, couleurs saturées une mesure.</summary>
        public void Drop()
        {
            dropAt = Time.unscaledTime;
            dropBeat = Conductor.Instance != null ? Conductor.Instance.SongBeat : -99;
            waveCenter = HeroTexel();
        }

        Vector2 HeroTexel()
        {
            var rig = CameraRig.Instance;
            var screen = PixelScreen.Instance;
            var tex = screen != null && screen.WorldLayer != null ? screen.WorldLayer.Texture : null;
            if (rig == null || rig.Target == null || rig.Cam == null || tex == null) return new Vector2(-9999f, -9999f);
            Vector3 vp = rig.Cam.WorldToViewportPoint(rig.Target.position + Vector3.up * 0.5f);
            return new Vector2(vp.x * tex.width, vp.y * tex.height);
        }

        void LateUpdate()
        {
            var run = RunManager.Instance;
            var c = Conductor.Instance;
            var rig = CameraRig.Instance;
            if (run == null || c == null || !run.IsRunning || run.Chart == null)
            {
                Shader.SetGlobalVector(BeatId, Vector4.zero);
                Shader.SetGlobalVector(WaveId, Vector4.zero);
                if (rig != null) rig.Breath = 0f;
                return;
            }
            double beat = c.SongBeat;
            int perBar = Mathf.Max(1, c.BeatsPerBar);
            var sections = run.Chart.sections;
            string section = sections != null && sections.Length > 0 ? sections[Mathf.Clamp(run.SectionIndex, 0, sections.Length - 1)].name : "";
            float strength = SectionStrength(section);

            float env = BeatEnvelope((float)(beat - System.Math.Floor(beat)));
            bool downbeat = ((long)System.Math.Floor(beat)) % perBar == 0;
            float accent = downbeat ? 1.5f : 1f;
            float lift = 0.07f * strength * env * accent;
            float sat = 0.12f * strength * env * accent;

            // drop : couleurs saturées qui retombent sur une mesure, onde de choc en WaveSeconds
            double since = beat - dropBeat;
            if (since >= 0 && since < perBar) sat += 0.6f * Mathf.Pow(1f - (float)(since / perBar), 1.5f);
            Vector4 wave = Vector4.zero;
            float ws = Time.unscaledTime - dropAt;
            if (ws >= 0f && ws < WaveSeconds)
            {
                var screen = PixelScreen.Instance;
                var tex = screen != null && screen.WorldLayer != null ? screen.WorldLayer.Texture : null;
                float maxR = tex != null ? Mathf.Sqrt(tex.width * tex.width + tex.height * tex.height) : 800f;
                float u = ws / WaveSeconds;
                wave = new Vector4(waveCenter.x, waveCenter.y, (1f - (1f - u) * (1f - u)) * maxR, 1f - u);
            }
            Shader.SetGlobalVector(BeatId, new Vector4(lift, sat, 0f, 0f));
            Shader.SetGlobalVector(WaveId, wave);

            // la caméra respire aux refrains : une mesure pour monter et redescendre
            if (rig != null)
            {
                float breath = strength >= 1f ? BreathPx / PixelScreen.Ppu * Mathf.Sin((float)(beat / perBar * 2.0 * System.Math.PI)) : 0f;
                rig.Breath = Mathf.MoveTowards(rig.Breath, breath, Time.deltaTime * 0.5f);
            }
        }
    }
}
