using Kenta.Level;
using Kenta.Player;
using Kenta.Rhythm;
using UnityEngine;

namespace Kenta.FX
{
    /// <summary>
    /// La Sourdine, boss du niveau 9 (tools/gemini-niveau9/PROMPT.md, phase 4) : une masse d'encre qui flotte à droite de
    /// l'écran et monte et descend sur le rythme (corps flottant, 27/11 : l'ancien mur collé au bord était lourd), deux
    /// yeux à pupille rouge qui suivent le héros et une bouche en touches de piano. Avant un laser, elle descend (laser bas :
    /// sauter) ou monte (laser haut : rester au sol) à la hauteur du tir : son vol annonce l'attaque. Au dernier coup du
    /// niveau, elle fond sur le chemin devant le héros (cible `LevelBuilder.BossTarget`) ; le katana qui la frappe la fend
    /// en deux (les moitiés s'écartent et s'effacent), puis la couleur revient. Elle entre et sort
    /// (événement `boss`), tire des lasers sur toute la largeur de l'écran (`laser`) et crache des notes noires (ennemis
    /// en vol de variante « note »). Visuel seulement : la collision du laser est dans PlayerController.CheckLasers.
    /// Chronologie, en temps de jeu (beats) :
    ///   laser à b : annonce de b − 3,5 à b dans le calque des acteurs (ligne de visée constante + deux rails qui convergent
    ///   sur b + badge « ! » à gauche près du héros avec chevron ▲ sauter / ▼ rester bas, toujours rouge vif même en
    ///   négatif) ; tir de b à b + 0,3 (le faisceau traverse l'écran) ; brûle jusqu'à b + 0,3 + durée ; s'éteint en 0,2 temps.
    ///   Pool de 4 emplacements : deux lasers rapprochés (2 temps d'écart) gardent chacun toute leur annonce sans se masquer.
    ///   note frappée à h : crachée à h − 3, elle vole de la bouche à sa place et y arrive à h − 1,2.
    /// </summary>
    [DefaultExecutionOrder(10)]   // après CameraRig (−50) : la caméra est déjà placée
    public class SourdineBoss : MonoBehaviour
    {
        const int Order = 5;                        // devant le sol (0-4), derrière les ennemis (10) et les pièces (14)
        const int PoolSize = 4;                     // jusqu'à 4 lasers annoncés ou en feu simultanément
        const float EnterBeats = 4f;                // glisse depuis la droite
        public const float WarnBeats = 4.5f;        // ~0,96 s à 280 BPM (3,5 jusqu'au 29/11 : trop court, on ne comprenait pas)
        // Annonce sonore (29/11) : un « tic » sur les temps du morceau avant le tir (la grille du niveau 9 est à 280 BPM, le
        // morceau à 140 : un temps du morceau = 2 temps de grille), puis le « zap » pile sur le tir. Tic aigu = laser haut
        // (rester au sol), grave = laser bas (sauter) : le timing et la consigne s'entendent sans regarder.
        static readonly float[] TickBeats = { -4f, -2f };
        const float TickHighPitch = 1.5f, TickLowPitch = 0.75f;
        const float FireBeats = LaserFire;
        const float LaserFire = PlayerController.LaserStart;
        const float NoteSpit = 3f, NoteArrive = 1.2f;
        const float LowLaserY = 0.2f, HighLaserY = 1.5f;   // centre du faisceau au-dessus du sol (bas : aux pieds ; haut : à la tête)
        // vol (corps flottant) : centre du corps au-dessus du sol, à l'écart du bord droit
        const float HoverHeight = 3.4f, HoverAmp = 0.7f, HoverPeriod = 8f, EdgeGap = 2.6f;
        const float LowLaserRoot = 1.5f, HighLaserRoot = 2.3f;   // centre du corps pour un tir bas / haut (bouche à hauteur)
        const float SwoopBeats = 2.5f, SlainBeats = 3f;           // piqué vers le dernier coup ; moitiés qui s'écartent
        static readonly Vector2 FloatEyeL = new(-1.1f, 0.6f), FloatEyeR = new(1.1f, 0.6f);
        const float FloatMouthTop = -0.1f;                          // haut de la bouche, depuis le centre du corps

        static readonly Color WarnRed = new(1f, 0.16f, 0.29f, 1f);
        static readonly Color WarnHot = new(1f, 0.92f, 0.94f, 1f);
        static readonly Color JumpTint = new(1f, 0.92f, 0.28f, 1f);
        static readonly Color StayTint = new(0.45f, 0.95f, 1f, 1f);

        struct LaserSlot
        {
            public Transform warnRoot, badgeRoot, chevronRoot, beamRoot;
            public SpriteRenderer corridor, centerLine, railTop, railBottom, charge;
            public SpriteRenderer badgeFill;
            public SpriteRenderer[] chevronPx;
            public SpriteRenderer beamSr, muzzleSr;
            public double lastShookBeat;
        }

        LevelBuilder level;
        SourdineSprites art;
        Sprite pixelSprite;
        Transform root;
        SpriteRenderer body, mouth, halfTop, halfBottom;
        readonly LaserSlot[] slots = new LaserSlot[PoolSize];
        bool floating, slain;
        double slainBeat;
        Vector3 slainPos;
        readonly SpriteRenderer[] eyes = new SpriteRenderer[2];
        readonly SpriteRenderer[] pupils = new SpriteRenderer[2];
        Vector2[] noteTargets;
        // repères sonores des lasers, triés : beat, son (0 = tic, 1 = zap, 2 = charge qui monte), laser haut ; curseur recalé après une reprise
        double[] cueBeats;
        byte[] cueKinds;
        bool[] cueHigh;
        int cueCursor;
        double lastCueCheck = double.NegativeInfinity;

        static readonly Vector2 EyeL = new(-3.55f, 1.9f), EyeR = new(-1.75f, 1.9f), Mouth = new(-2.65f, 0.35f);
        public static SourdineBoss Instance { get; private set; }

        /// <summary>Le boss d'un niveau qui en a un (lasers, notes ou entrée) ; sinon rien n'est créé.</summary>
        public static void Setup(LevelBuilder builder, Transform parent)
        {
            bool needed = builder.BossEvents.Count > 0 || builder.Lasers.Count > 0 || builder.Notes.Count > 0 || builder.BossTarget != null;
            var art = builder.Theme != null ? builder.Theme.sourdine : null;
            var px = builder.Theme != null ? builder.Theme.pixel : null;
            if (Instance == null)
            {
                if (!needed || art == null || art.body == null) return;
                var go = new GameObject("Sourdine");
                go.transform.SetParent(parent, false);
                Instance = go.AddComponent<SourdineBoss>();
                Instance.Build(art, px);
            }
            Instance.level = builder;
            Instance.ResetSlain();
            Instance.gameObject.SetActive(needed);
            if (!needed) return;
            Instance.BuildCues();
            var notes = builder.Notes;
            Instance.noteTargets = new Vector2[notes.Count];
            for (int i = 0; i < notes.Count; i++)
                Instance.noteTargets[i] = notes[i].view != null ? (Vector2)notes[i].view.transform.position : notes[i].bounds.center;
        }

        void BuildCues()
        {
            var lasers = level.Lasers;
            int n = lasers.Count * (TickBeats.Length + 2);
            var list = new System.Collections.Generic.List<(double beat, byte kind, bool high)>(n);
            foreach (var l in lasers)
            {
                list.Add((l.beat + TickBeats[0], 2, l.lane == 1));            // charge qui monte jusqu'au ZAP
                foreach (var tb in TickBeats) list.Add((l.beat + tb, 0, l.lane == 1));
                list.Add((l.beat, 1, l.lane == 1));
            }
            list.Sort((a, b) => a.beat.CompareTo(b.beat));
            cueBeats = new double[list.Count];
            cueKinds = new byte[list.Count];
            cueHigh = new bool[list.Count];
            for (int i = 0; i < list.Count; i++) { cueBeats[i] = list[i].beat; cueKinds[i] = list[i].kind; cueHigh[i] = list[i].high; }
            cueCursor = 0;
            lastCueCheck = double.NegativeInfinity;
        }

        /// <summary>Programme sur leur temps exact les tics et zaps qui arrivent dans le temps qui vient (rien par image).</summary>
        void ScheduleCues(double beat)
        {
            if (cueBeats == null || art == null || ActionSfx.Instance == null) return;
            if (beat < lastCueCheck - 0.5)                                    // reprise plus tôt dans le morceau : on recale
            {
                cueCursor = 0;
                while (cueCursor < cueBeats.Length && cueBeats[cueCursor] < beat) cueCursor++;
            }
            lastCueCheck = beat;
            while (cueCursor < cueBeats.Length && cueBeats[cueCursor] - beat <= 1.0)
            {
                int i = cueCursor++;
                if (cueBeats[i] < beat - 0.15) continue;                         // déjà passé (départ en cours de niveau)
                if (cueKinds[i] == 2)
                    ActionSfx.Instance.PlayAtBeat(art.laserCharge, 1f, 0.55f, cueBeats[i]);
                else if (cueKinds[i] == 0)
                    ActionSfx.Instance.PlayAtBeat(art.laserTick, cueHigh[i] ? TickHighPitch : TickLowPitch, 0.75f, cueBeats[i]);
                else
                    ActionSfx.Instance.PlayAtBeat(art.laserFire, 1f, 0.85f, cueBeats[i]);
            }
        }

        /// <summary>Le badge clignote en blanc sur chaque tic (un huitième de temps de grille).</summary>
        static bool OnTick(float t)
        {
            foreach (var tb in TickBeats) if (t >= tb && t < tb + 0.35f) return true;
            return false;
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        SpriteRenderer Part(string name, Transform parent, Sprite sprite, Vector2 pos, int order, int layer = 0)
        {
            var go = new GameObject(name);
            go.layer = layer;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            sr.sortingOrder = Order + order;
            return sr;
        }

        SpriteRenderer Box(string name, Transform parent, Color color, Vector2 pos, Vector2 sizePx, int order, int layer)
        {
            var sr = Part(name, parent, pixelSprite, pos, order, layer);
            sr.color = color;
            sr.transform.localScale = new Vector3(sizePx.x, sizePx.y, 1f);
            return sr;
        }

        void Build(SourdineSprites s, Sprite px)
        {
            art = s;
            pixelSprite = px;
            int actorsLayer = Mathf.Max(0, LayerMask.NameToLayer("Actors"));

            root = new GameObject("Body").transform;
            root.SetParent(transform, false);
            floating = s.floatBody != null;
            body = floating ? Part("Mass", root, s.floatBody, Vector2.zero, 0)                     // centre du corps sur l'origine
                            : Part("Mass", root, s.body, new Vector2(-s.body.rect.width / 80f, 0f), 0);   // bord droit sur l'origine
            var e0 = s.eyes != null && s.eyes.Length > 0 ? s.eyes[0] : null;
            var p1 = s.pupils != null && s.pupils.Length > 1 ? s.pupils[1] : null;
            eyes[0] = Part("EyeL", root, e0, floating ? FloatEyeL : EyeL, 1);
            eyes[1] = Part("EyeR", root, e0, floating ? FloatEyeR : EyeR, 1);
            eyes[1].flipX = true;
            pupils[0] = Part("PupilL", eyes[0].transform, p1, Vector2.zero, 2);
            pupils[1] = Part("PupilR", eyes[1].transform, p1, Vector2.zero, 2);
            mouth = Part("Mouth", root, s.mouths != null && s.mouths.Length > 0 ? s.mouths[0] : null, Mouth, 1);

            for (int i = 0; i < PoolSize; i++)
                slots[i] = BuildLaserSlot(i, s, actorsLayer);

            halfTop = Part("HalfTop", transform, s.halfTop, Vector2.zero, 6);
            halfBottom = Part("HalfBottom", transform, s.halfBottom, Vector2.zero, 6);
            halfTop.gameObject.SetActive(false);
            halfBottom.gameObject.SetActive(false);
        }

        LaserSlot BuildLaserSlot(int index, SourdineSprites s, int actorsLayer)
        {
            var slot = new LaserSlot { lastShookBeat = -999.0 };

            // Annonce dans le calque des acteurs (derrière le héros et les pièces, devant tout le monde) :
            // reste rouge franc / blanc même pendant fx_invert et la corruption du monde.
            var wRoot = new GameObject($"LaserWarn_{index}");
            wRoot.layer = actorsLayer;
            wRoot.transform.SetParent(transform, false);
            slot.warnRoot = wRoot.transform;

            if (pixelSprite != null)
            {
                slot.corridor = Box("Corridor", slot.warnRoot, new Color(0.08f, 0.01f, 0.03f, 0.35f), Vector2.zero, new Vector2(1f, 12f), 1, actorsLayer);
                slot.railTop = Box("RailTop", slot.warnRoot, WarnRed, Vector2.zero, new Vector2(1f, 2f), 2, actorsLayer);
                slot.railBottom = Box("RailBottom", slot.warnRoot, WarnRed, Vector2.zero, new Vector2(1f, 2f), 2, actorsLayer);
            }

            slot.centerLine = Part("CenterLine", slot.warnRoot, s.beamWarning, Vector2.zero, 3, actorsLayer);
            slot.centerLine.drawMode = SpriteDrawMode.Tiled;
            slot.charge = Part("Charge", slot.warnRoot, s.muzzle, Vector2.zero, 4, actorsLayer);

            // Badge d'alerte « ! » placé côté gauche (colonne du héros) à la hauteur exacte du tir + chevron directionnel
            if (pixelSprite != null)
            {
                var badgeGo = new GameObject("Badge");
                badgeGo.layer = actorsLayer;
                badgeGo.transform.SetParent(slot.warnRoot, false);
                badgeGo.transform.localScale = new Vector3(2f, 2f, 1f);         // ×2 entier (29/11) : lisible de loin sur la borne
                slot.badgeRoot = badgeGo.transform;

                Box("RimBlack", slot.badgeRoot, Color.black, Vector2.zero, new Vector2(16f, 16f), 4, actorsLayer);
                Box("RimWhite", slot.badgeRoot, Color.white, Vector2.zero, new Vector2(14f, 14f), 5, actorsLayer);
                slot.badgeFill = Box("Fill", slot.badgeRoot, WarnRed, Vector2.zero, new Vector2(12f, 12f), 6, actorsLayer);
                // Point d'exclamation « ! » en pixels entiers (barre 2×6 + point 2×2)
                Box("BangBar", slot.badgeRoot, Color.white, new Vector2(0f, 2f / PixelScreen.Ppu), new Vector2(2f, 6f), 7, actorsLayer);
                Box("BangDot", slot.badgeRoot, Color.white, new Vector2(0f, -4f / PixelScreen.Ppu), new Vector2(2f, 2f), 7, actorsLayer);

                // Chevron de consigne (▲ sauter au-dessus du badge pour laser bas ; ▼ rester en bas pour laser haut)
                var chevGo = new GameObject("Chevron");
                chevGo.layer = actorsLayer;
                chevGo.transform.SetParent(slot.badgeRoot, false);
                slot.chevronRoot = chevGo.transform;
                slot.chevronPx = new SpriteRenderer[6];
                // 3 marches × (contour noir + cœur lumineux)
                for (int k = 0; k < 3; k++)
                {
                    slot.chevronPx[k * 2] = Box($"ChevRim_{k}", slot.chevronRoot, Color.black, Vector2.zero, new Vector2(6f - k * 2f + 2f, 4f), 5, actorsLayer);
                    slot.chevronPx[k * 2 + 1] = Box($"Chev_{k}", slot.chevronRoot, Color.white, Vector2.zero, new Vector2(6f - k * 2f, 2f), 6, actorsLayer);
                }
            }

            // Faisceau actif (aussi dans le calque des acteurs pour garder son rouge incandescent sous fx_invert)
            var bRoot = new GameObject($"LaserBeam_{index}");
            bRoot.layer = actorsLayer;
            bRoot.transform.SetParent(transform, false);
            slot.beamRoot = bRoot.transform;
            slot.beamSr = Part("Ray", slot.beamRoot, s.beam, Vector2.zero, 6, actorsLayer);
            slot.beamSr.drawMode = SpriteDrawMode.Tiled;
            slot.muzzleSr = Part("Muzzle", slot.beamRoot, s.muzzle, Vector2.zero, 7, actorsLayer);

            wRoot.SetActive(false);
            bRoot.SetActive(false);
            return slot;
        }

        void ResetSlain()
        {
            slain = false;
            if (halfTop != null) halfTop.gameObject.SetActive(false);
            if (halfBottom != null) halfBottom.gameObject.SetActive(false);
            for (int i = 0; i < PoolSize; i++)
            {
                if (slots[i].warnRoot != null) slots[i].warnRoot.gameObject.SetActive(false);
                if (slots[i].beamRoot != null) slots[i].beamRoot.gameObject.SetActive(false);
                slots[i].lastShookBeat = -999.0;
            }
        }

        static float Smooth(float t)
        {
            t = Mathf.Clamp01(t);
            return t * t * (3f - 2f * t);
        }

        static float LaserDuration(ChartEvent l) =>
            l.@params != null && l.@params.length > 0 ? l.@params.length : PlayerController.LaserLength;

        static float Snap(float v) => Mathf.Round(v * PixelScreen.Ppu) / PixelScreen.Ppu;

        /// <summary>Présence de la Sourdine à ce beat : 0 (hors écran, à droite) … 1 (en place).</summary>
        float Presence(double beat)
        {
            float k = 0f;
            foreach (var e in level.BossEvents)
            {
                if (e.beat > beat) break;
                float t = Mathf.Clamp01((float)(beat - e.beat) / EnterBeats);
                t = 1f - (1f - t) * (1f - t);
                k = e.lane == 1 ? t : 1f - t;
            }
            return k;
        }

        void LateUpdate()
        {
            var rig = CameraRig.Instance;
            var screen = PixelScreen.Instance;
            if (level == null || rig == null || screen == null || Conductor.Instance == null) return;
            if (art == null || root == null || body == null || slots[0].beamSr == null || slots[0].centerLine == null) return;
            double beat = Conductor.Instance.SongBeat;
            Vector2 view = screen.ViewUnits;
            Vector3 cam = rig.transform.position;
            float right = cam.x + view.x * 0.5f, left = cam.x - view.x * 0.5f;

            float presence = Presence(beat);
            var hero = Kenta.Core.RunManager.Instance != null ? Kenta.Core.RunManager.Instance.PlayerTransform : null;
            float ground = hero != null ? level.HeightOnPlane(hero.position.x, 0) : cam.y;
            var target = level.BossTarget;
            if (target != null && target.alive && slain) ResetSlain();                 // reprise avant le dernier coup
            if (target != null && !target.alive && !slain && beat >= target.beat - 1.0) Slay(beat);
            if (slain)
            {
                UpdateSlain(beat);
                root.gameObject.SetActive(false);
                for (int i = 0; i < PoolSize; i++)
                {
                    slots[i].warnRoot.gameObject.SetActive(false);
                    slots[i].beamRoot.gameObject.SetActive(false);
                }
                return;
            }
            root.gameObject.SetActive(presence > 0f || (target != null && beat >= target.beat - SwoopBeats - 0.5));
            float bx, by;
            if (floating)
            {
                // flotte à droite, monte et descend ; avant un tir, glisse à la hauteur du prochain laser imminent
                bx = right - EdgeGap + (1f - presence) * 6.5f;
                by = ground + HoverHeight + HoverAmp * Mathf.Sin((float)(beat * 2.0 * Mathf.PI / HoverPeriod));
                ChartEvent aimLaser = null;
                for (int i = 0; i < level.Lasers.Count; i++)
                {
                    var l = level.Lasers[i];
                    float t = (float)(beat - l.beat);
                    if (t < -WarnBeats) break;
                    if (t <= LaserFire + LaserDuration(l)) { aimLaser = l; break; }
                }
                if (aimLaser != null)
                {
                    float t = (float)(beat - aimLaser.beat);
                    float w = Smooth((t + WarnBeats) / 1.2f);
                    by = Mathf.Lerp(by, ground + (aimLaser.lane == 1 ? HighLaserRoot : LowLaserRoot), w);
                }
                if (target != null && beat >= target.beat - SwoopBeats - 0.5)
                {
                    // le dernier coup : elle fond sur le chemin, juste devant le héros, et attend le katana
                    float k = Smooth((float)(beat - (target.beat - SwoopBeats - 0.5)) / SwoopBeats);
                    float tx = target.bounds.center.x + 1.4f;
                    float ty = level.HeightOnPlane(target.bounds.center.x, 0) + 2.0f;
                    bx = Mathf.Lerp(bx, tx, k);
                    by = Mathf.Lerp(by, ty, k);
                }
            }
            else
            {
                bx = right + (1f - presence) * 6.5f;
                by = cam.y;
            }
            root.position = new Vector3(Snap(bx), Snap(by), 0f);

            if (presence > 0f) ScheduleCues(beat);

            // Mise à jour indépendante de tous les lasers actifs dans la fenêtre [-WarnBeats, FireBeats + len + 0,2]
            float muzzleX = floating ? root.position.x - 1.4f : bx - 4.6f;
            bool anyWarning = false, anyFiring = false;
            int used = 0;
            if (presence > 0.35f)
            {
                for (int i = 0; i < level.Lasers.Count && used < PoolSize; i++)
                {
                    var l = level.Lasers[i];
                    float t = (float)(beat - l.beat);
                    if (t < -WarnBeats) break;
                    float len = LaserDuration(l);
                    if (t > FireBeats + len + 0.2f) continue;

                    ref var slot = ref slots[used++];
                    float ly = Snap(ground + (l.lane == 1 ? HighLaserY : LowLaserY));
                    if (t < 0f)
                    {
                        anyWarning = true;
                        slot.beamRoot.gameObject.SetActive(false);
                        UpdateLaserWarning(ref slot, l.lane == 1, t, beat, left, muzzleX, view.x, ly);
                    }
                    else
                    {
                        anyFiring = true;
                        slot.warnRoot.gameObject.SetActive(false);
                        UpdateLaserBeam(ref slot, l, t, len, left, muzzleX, ly, rig);
                    }
                }
            }
            for (int i = used; i < PoolSize; i++)
            {
                slots[i].warnRoot.gameObject.SetActive(false);
                slots[i].beamRoot.gameObject.SetActive(false);
            }

            // visage : yeux, pupilles qui suivent le héros, bouche
            bool spitting = false;
            if (noteTargets != null)
                for (int i = 0; i < level.Notes.Count; i++)
                {
                    float t = (float)(beat - (level.Notes[i].beat - NoteSpit));
                    if (t >= 0f && t < 0.6f) spitting = true;
                }
            int eye = anyWarning || anyFiring ? 3 : BlinkFrame(beat);
            int pupil = anyWarning || anyFiring ? 2 : 1;
            int mouthFrame = anyWarning || anyFiring ? 2 : spitting ? 1 : 0;
            for (int i = 0; i < 2; i++)
            {
                eyes[i].sprite = Pick(art.eyes, eye);
                pupils[i].sprite = Pick(art.pupils, pupil);
                pupils[i].enabled = eye == 0 || eye == 3;
                Vector2 look = Vector2.zero;
                if (hero != null)
                {
                    Vector2 d = (Vector2)hero.position - (Vector2)eyes[i].transform.position;
                    look = d.normalized * 0.15f;
                }
                pupils[i].transform.localPosition = new Vector3(Snap(i == 1 ? -look.x : look.x), Snap(look.y), 0f);
            }
            mouth.sprite = Pick(art.mouths, mouthFrame);
            if (floating && mouth.sprite != null)                           // bouche accrochée par le haut (hauteurs différentes)
                mouth.transform.localPosition = new Vector3(0f, Snap(FloatMouthTop - mouth.sprite.rect.height / 80f), 0f);

            // notes noires : crachées par la bouche, elles volent jusqu'à leur place
            if (noteTargets != null)
            {
                Vector2 from = (Vector2)mouth.transform.position;
                for (int i = 0; i < level.Notes.Count; i++)
                {
                    var o = level.Notes[i];
                    if (o.view == null || !o.view.activeInHierarchy || !o.alive) continue;
                    float t = (float)(beat - (o.beat - NoteSpit)) / (NoteSpit - NoteArrive);
                    Vector2 to = noteTargets[i];
                    Vector2 p = t <= 0f || presence <= 0f ? to : Vector2.Lerp(from, to, 1f - (1f - Mathf.Clamp01(t)) * (1f - Mathf.Clamp01(t)));
                    if (t > 0f && t < 1f) p.y += Mathf.Sin(Mathf.Clamp01(t) * Mathf.PI) * 0.8f;   // en cloche
                    o.view.transform.position = new Vector3(Snap(p.x), Snap(p.y), 0f);
                }
            }
        }

        void UpdateLaserWarning(ref LaserSlot slot, bool high, float t, double beat, float left, float muzzleX, float viewW, float ly)
        {
            slot.warnRoot.gameObject.SetActive(true);
            slot.warnRoot.position = Vector3.zero;

            float progress = Mathf.Clamp01(1f + t / WarnBeats);             // 0 au début de l'annonce → 1 pile sur le temps d'action
            bool imminent = t >= -0.6f;                                     // dernière ligne droite avant l'appui
            float pulse = 0.78f + 0.22f * Mathf.Sin((float)beat * Mathf.PI * 6f);
            float w = Snap(Mathf.Max(0.2f, muzzleX - left));
            float cx = Snap(left + w * 0.5f);
            float wPx = w * PixelScreen.Ppu;

            // Couloir sombre + ligne centrale pointillée toujours visible (jamais éteinte)
            if (slot.corridor != null)
            {
                slot.corridor.transform.position = new Vector3(cx, ly, 0f);
                slot.corridor.transform.localScale = new Vector3(wPx, 12f, 1f);
                slot.corridor.color = new Color(0.06f, 0.01f, 0.02f, Mathf.Lerp(0.22f, 0.48f, progress));
            }

            slot.centerLine.transform.position = new Vector3(cx, ly, 0f);
            slot.centerLine.size = new Vector2(w, art.beamWarning.rect.height / PixelScreen.Ppu);
            Color lineCol = imminent ? Color.Lerp(WarnRed, WarnHot, Mathf.Clamp01((t + 0.6f) / 0.6f)) : WarnRed;
            lineCol.a = Mathf.Lerp(0.72f, 1f, progress) * pulse;
            slot.centerLine.color = lineCol;

            // Deux rails horizontaux qui se resserrent sur ly à t = 0 (repère visuel exact du moment où sauter)
            if (slot.railTop != null && slot.railBottom != null)
            {
                float spread = Snap(Mathf.Lerp(0.38f, 0.05f, progress * progress));
                Color railCol = imminent ? WarnHot : WarnRed;
                railCol.a = Mathf.Lerp(0.45f, 0.98f, progress);
                slot.railTop.transform.position = new Vector3(cx, Snap(ly + spread), 0f);
                slot.railBottom.transform.position = new Vector3(cx, Snap(ly - spread), 0f);
                slot.railTop.transform.localScale = new Vector3(wPx, imminent ? 3f : 2f, 1f);
                slot.railBottom.transform.localScale = new Vector3(wPx, imminent ? 3f : 2f, 1f);
                slot.railTop.color = railCol;
                slot.railBottom.color = railCol;
            }

            // Boule d'énergie qui s'intensifie à la bouche de la Sourdine
            if (slot.charge != null)
            {
                slot.charge.transform.position = new Vector3(Snap(muzzleX), ly, 0f);
                slot.charge.color = new Color(1f, imminent ? 0.95f : 0.45f, imminent ? 0.95f : 0.55f, Mathf.Lerp(0.35f, 1f, progress));
            }

            // Badge « ! » côté gauche (près de la colonne du héros, sans le couvrir) + chevron directionnel
            if (slot.badgeRoot != null)
            {
                float badgeX = Snap(left + Mathf.Min(1.6f, viewW * 0.11f));
                slot.badgeRoot.position = new Vector3(badgeX, ly, 0f);
                slot.badgeFill.color = OnTick(t) ? Color.white : imminent ? Color.Lerp(WarnRed, Color.white, 0.45f) : WarnRed;

                // Laser bas (high == false) : chevron ▲ jaune au-dessus (« saute ! »)
                // Laser haut (high == true) : chevron ▼ cyan en dessous (« reste au sol ! »)
                float dir = high ? -1f : 1f;
                float bob = Snap(dir * (0.30f + 0.05f * Mathf.Abs(Mathf.Sin((float)beat * Mathf.PI * 4f))));
                slot.chevronRoot.localPosition = new Vector3(0f, bob, 0f);
                Color chevCol = high ? StayTint : JumpTint;
                for (int k = 0; k < 3; k++)
                {
                    float py = dir * (k * 2f) / PixelScreen.Ppu;
                    slot.chevronPx[k * 2].transform.localPosition = new Vector3(0f, py, 0f);
                    slot.chevronPx[k * 2 + 1].transform.localPosition = new Vector3(0f, py, 0f);
                    slot.chevronPx[k * 2 + 1].color = chevCol;
                }
            }
        }

        void UpdateLaserBeam(ref LaserSlot slot, ChartEvent laser, float laserT, float len, float left, float muzzleX, float ly, CameraRig rig)
        {
            slot.beamRoot.gameObject.SetActive(true);
            slot.beamRoot.position = Vector3.zero;
            float reach = Mathf.Clamp01(laserT / FireBeats);                    // le faisceau traverse l'écran
            float fade = laserT > FireBeats + len ? 1f - (laserT - FireBeats - len) / 0.2f : 1f;
            float w = Snap(Mathf.Max(0.1f, (muzzleX - left) * reach));
            slot.beamSr.transform.position = new Vector3(Snap(muzzleX - w * 0.5f), ly, 0f);
            slot.beamSr.size = new Vector2(w, art.beam.rect.height / PixelScreen.Ppu);
            slot.beamSr.color = new Color(1f, 1f, 1f, Mathf.Clamp01(fade));
            slot.muzzleSr.transform.position = new Vector3(Snap(muzzleX), ly, 0f);
            slot.muzzleSr.color = new Color(1f, 1f, 1f, Mathf.Clamp01(fade));
            if (laserT < 0.06f && System.Math.Abs(slot.lastShookBeat - laser.beat) > 0.01)
            {
                slot.lastShookBeat = laser.beat;
                rig.Shake(0.12f, 0.15f);
            }
        }

        /// <summary>Le katana la touche : flash, secousse, gerbe noire et blanche ; elle se fend en deux.</summary>
        void Slay(double beat)
        {
            slain = true;
            slainBeat = beat;
            slainPos = root.position;
            foreach (var h in new[] { halfTop, halfBottom })
                if (h != null)
                {
                    h.gameObject.SetActive(true);
                    h.color = Color.white;
                    h.transform.position = slainPos;
                }
            var rig = CameraRig.Instance;
            if (rig != null)
            {
                rig.Flash(Color.white, 0.5f);                                   // 50 % au plus (photosensibilité)
                rig.Shake(0.5f, 0.6f);
                rig.Punch(0.8f);
            }
            FxPool.Instance?.Burst(slainPos, Color.white, 40, 9f, 0.22f, 0.7f, 8f, 0.4f);
            FxPool.Instance?.Burst(slainPos, Color.black, 30, 7f, 0.25f, 0.8f, 10f, 0.2f);
        }

        /// <summary>Les deux moitiés s'écartent le long de la coupe (le haut monte vers la droite, le bas tombe), clignotent
        /// un instant, puis s'effacent en SlainBeats temps.</summary>
        void UpdateSlain(double beat)
        {
            float t = Mathf.Clamp01((float)(beat - slainBeat) / SlainBeats);
            bool show = t < 1f && (t > 0.25f || Mathf.Repeat((float)(beat - slainBeat) * 8f, 1f) < 0.6f);
            float a = 1f - Smooth((t - 0.5f) * 2f);
            float e = 1f - (1f - t) * (1f - t);                            // écart vif au coup, puis ralenti : la coupe se lit tout de suite
            if (halfTop != null)
            {
                halfTop.gameObject.SetActive(show);
                halfTop.transform.position = new Vector3(Snap(slainPos.x + 0.4f + 5.5f * e), Snap(slainPos.y + 0.3f + 3.2f * e), 0f);
                halfTop.color = new Color(1f, 1f, 1f, a);
            }
            if (halfBottom != null)
            {
                halfBottom.gameObject.SetActive(show);
                halfBottom.transform.position = new Vector3(Snap(slainPos.x - 0.4f - 2f * e), Snap(slainPos.y - 0.3f - 6f * t * t), 0f);
                halfBottom.color = new Color(1f, 1f, 1f, a);
            }
        }

        static Sprite Pick(Sprite[] list, int i) => list != null && list.Length > 0 ? list[Mathf.Clamp(i, 0, list.Length - 1)] : null;

        /// <summary>Clignement : toutes les 8 temps, mi-clos, fermé, mi-clos (un quart de temps chacun).</summary>
        static int BlinkFrame(double beat)
        {
            float t = (float)(beat % 8.0);
            return t < 7.25f ? 0 : t < 7.5f ? 1 : t < 7.75f ? 2 : 1;
        }
    }
}
