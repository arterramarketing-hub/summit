using UnityEngine;

namespace Summit
{
    /// <summary>
    /// (snowlook) The snowball's own sounds, all of them recordings the game already has, layered and pitched (none made
    /// here, and no voice: a snowball has no throat, SoundMix.RiderSilent):
    ///  - rolling: three loops under the board's own snow layers, deeper and heavier the bigger the ball, louder and a
    ///    little higher the faster it goes: lumps of snow thrown about (powder.wav), a ski's edge crunching through snow
    ///    (skid.wav), both slowed; and, for a big ball only, the low end of a rockfall (avalanche_near.wav), slowed, as
    ///    its weight;
    ///  - packing: boots crunching into snow (Audio/Steps, the camp's footsteps), one each third of a turn of the ball
    ///    (never more than six a second), lower the bigger it is: the snow it rolls up being pressed onto it;
    ///  - a hit (BallHit): that crunch and a dump of snow on every one, and by what was hit: wood cracking (a limb, and a
    ///    trunk under a big ball), metal ringing (clank, clack), a soft thud, cloth tearing;
    ///  - a landing (BallLand): a thud into the snow (the trees' own, tree_thud) and a thump, lower and louder the
    ///    bigger the ball; a big ball landing hard, a snow bank collapsing under it (buried.wav);
    ///  - the burst (BallBurstSound): snow lumps thrown, a dump of snow, a thump, and the collapse.
    /// Its numbers are its own (never Unity's shared ones: a run's people are placed by those).
    /// </summary>
    public partial class SoundMix
    {
        Layer ballRoll, ballGrind, ballWeight;
        AudioSource[] ballShots; int nextBallShot;
        AudioClip[] crunches;
        float crunchPhase, crunchWait;
        int lastCrunch = -1;
        uint ballRng = 362436069u;

        /// <summary>What the ball met, by its sound.</summary>
        public enum BallSound { Snow, Wood, Metal, Soft, Cloth, Rock }

        /// <summary>The test tools: how loud the rolling loop is now (0 silent), and how many packing crunches and ball
        /// one-shots have been started.</summary>
        public float BallRollLevel => ballRoll != null ? ballRoll.vol : 0f;
        public float BallRollPitch => ballRoll != null ? ballRoll.pitch : 0f;
        public bool BallRollPlaying => ballRoll != null && ballRoll.src != null && ballRoll.src.clip != null && ballRoll.src.isPlaying;
        public static int BallCrunches, BallShotsPlayed;
        public static string LastBallClip = "";

        float BallRnd() { ballRng ^= ballRng << 13; ballRng ^= ballRng >> 17; ballRng ^= ballRng << 5; return (ballRng & 0xFFFFFF) / 16777216f; }
        float BallRr(float a, float b) => a + (b - a) * BallRnd();
        AudioClip BallTake(AudioClip[] set) => set == null || set.Length == 0 ? null : set[Mathf.Min(set.Length - 1, (int)(BallRnd() * set.Length))];

        void BuildBall()
        {
            ballRoll = Loop("powder"); ballGrind = Loop("skid"); ballWeight = Loop("avalanche_near");
            crunches = Resources.LoadAll<AudioClip>("Audio/Steps");
            ballShots = new AudioSource[4];
            for (int i = 0; i < ballShots.Length; i++) { ballShots[i] = gameObject.AddComponent<AudioSource>(); ballShots[i].playOnAwake = false; ballShots[i].spatialBlend = 0f; }
        }

        /// <summary>How big the ball is, for its sounds: 0 as it starts .. 1 at 8 m and over.</summary>
        public static float BallBig(float diameter) => Mathf.Clamp01(Mathf.InverseLerp(Snowballs.StartDiameter, 8f, diameter));

        void BallShot(AudioClip c, float vol, float pitch)
        {
            if (c == null || vol <= 0.001f || ballShots == null) return;
            var s = ballShots[nextBallShot]; nextBallShot = (nextBallShot + 1) % ballShots.Length;
            s.pitch = Mathf.Clamp(pitch, 0.3f, 2f);
            s.PlayOneShot(c, Mathf.Min(1f, vol));
            BallShotsPlayed++; LastBallClip = c.name;
        }

        /// <summary>A packing crunch: a boot into snow, slowed by the ball's size.</summary>
        void BallCrunch(float big, float level)
        {
            if (crunches == null || crunches.Length == 0) return;
            int k = Mathf.Min(crunches.Length - 1, (int)(BallRnd() * crunches.Length));
            if (k == lastCrunch) k = (k + 1) % crunches.Length;
            lastCrunch = k;
            BallShot(crunches[k], level, Mathf.Lerp(1.12f, 0.58f, big) * BallRr(0.93f, 1.07f));
            BallCrunches++;
        }

        /// <summary>SoundMix.Set's part: the rolling loops and the packing crunches, from the ball's size (m, 0: no ball), its
        /// speed (0..1 of 36 m/s) and its turning (rad/s).</summary>
        void SetBall(RideSound r, float dt)
        {
            if (ballRoll == null) return;
            float s = Mathf.Clamp01(r.speed), big = BallBig(r.ball);
            bool on = r.ball > 0f && r.onSnow && r.riding;
            float moving = Mathf.Clamp01(s * 5f);
            Mix(ballRoll, on ? moving * (0.16f + 0.42f * s) * (0.65f + 0.35f * big) : 0f, Mathf.Lerp(0.95f, 0.5f, big) * (0.82f + 0.36f * s), 14f, 10f, dt);
            Mix(ballGrind, on ? moving * s * (0.10f + 0.26f * big) : 0f, Mathf.Lerp(0.85f, 0.48f, big) * (0.85f + 0.3f * s), 10f, 8f, dt);
            Mix(ballWeight, on ? moving * big * big * (0.08f + 0.22f * s) : 0f, 0.55f + 0.2f * s, 5f, 4f, dt);
            crunchWait -= dt;
            if (!on) { crunchPhase = 0.5f; return; }
            crunchPhase += Mathf.Abs(r.ballSpin) * dt / (2f * Mathf.PI) * 3f;
            if (crunchPhase >= 1f && crunchWait <= 0f)
            {
                crunchPhase = 0f; crunchWait = 0.16f;
                BallCrunch(big, (0.16f + 0.3f * big) * (0.5f + 0.5f * Mathf.Clamp01(s * 2.5f)));
            }
        }

        /// <summary>The test tools: a frame of the ball's rolling sounds with a frame time of their own (a batch run's is 0).</summary>
        public void TestBall(RideSound r, float dt) => SetBall(r, dt);
        /// <summary>The test tools: the clips the ball's sounds are made of (none of them a voice).</summary>
        public System.Collections.Generic.IEnumerable<AudioClip> BallClips()
        {
            yield return ballRoll.src.clip; yield return ballGrind.src.clip; yield return ballWeight.src.clip;
            foreach (var c in crunches) yield return c;
            if (twigs == null) MakeTreeSounds();
            foreach (var set in new[] { snowDumps, limbs, trunks, thuds, thumps, lands }) foreach (var c in set) yield return c;
            yield return hitTree; yield return hitRock; yield return clank; yield return clack; yield return buried;
        }
        /// <summary>Is this clip one of the voices (the rider's cries, the buddy's lines, the screams)?</summary>
        public bool IsVoiceClip(AudioClip c)
        {
            if (c == null) return false;
            foreach (var set in new[] { screams, grunts, yelps, bigScreams }) if (set != null && System.Array.IndexOf(set, c) >= 0) return true;
            if (c == groan || c == nooo) return true;
            string n = c.name.ToLowerInvariant();
            return n.StartsWith("pb_") || n.Contains("scream") || n.Contains("grunt") || n.Contains("yelp") || n.Contains("groan") || n.StartsWith("user_");
        }

        /// <summary>The ball met something: its own snow crunching and dumping, and the thing by what it is made of.
        /// big: BallBig; speed in m/s; broke: it went down (not: the ball bounced off it, harder).</summary>
        public void BallHit(BallSound what, float big, float speed, bool broke)
        {
            if (ballShots == null) return;
            if (twigs == null) MakeTreeSounds();
            float hard = Mathf.Clamp01((speed - 3f) / 25f), low = Mathf.Lerp(1.1f, 0.68f, big);
            BallCrunch(big, 0.4f + 0.3f * hard + 0.2f * big);
            BallShot(BallTake(snowDumps), (0.25f + 0.35f * Mathf.Max(big, hard)) * (broke ? 1f : 1.2f), low * BallRr(0.94f, 1.06f));
            switch (what)
            {
                case BallSound.Wood:
                    BallShot(BallTake(big > 0.45f ? trunks : limbs), 0.45f + 0.4f * hard, low * BallRr(0.95f, 1.08f));
                    if (!broke) BallShot(hitTree, 0.7f, low);
                    break;
                case BallSound.Metal:
                    BallShot(clank, 0.5f + 0.4f * hard, Mathf.Lerp(1.15f, 0.72f, big) * BallRr(0.94f, 1.06f));
                    BallShot(clack, 0.35f + 0.3f * hard, Mathf.Lerp(0.9f, 0.6f, big) * BallRr(0.9f, 1.1f));
                    break;
                case BallSound.Soft:
                    BallShot(BallTake(thumps), 0.45f + 0.35f * hard, Mathf.Lerp(0.95f, 0.6f, big) * BallRr(0.92f, 1.08f));
                    break;
                case BallSound.Cloth:
                    if (clothRips == null) clothRips = ClothClips();
                    BallShot(BallTake(clothRips), 0.3f + 0.3f * hard, low * BallRr(0.95f, 1.1f));
                    break;
                case BallSound.Rock:
                    BallShot(hitRock, broke ? 0.45f : 0.8f, low * BallRr(0.92f, 1.05f));
                    break;
            }
        }

        /// <summary>Down from an air: the whump of it into the snow. impact in m/s.</summary>
        public void BallLand(float big, float impact)
        {
            if (ballShots == null || impact < 2f) return;
            if (twigs == null) MakeTreeSounds();
            float hard = Mathf.Clamp01((impact - 2f) / 16f);
            BallShot(BallTake(thuds), (0.3f + 0.6f * hard) * (0.55f + 0.45f * big), Mathf.Lerp(1.1f, 0.6f, big) * BallRr(0.94f, 1.06f));
            BallShot(BallTake(thumps), (0.2f + 0.5f * hard) * (0.5f + 0.5f * big), Mathf.Lerp(0.9f, 0.5f, big) * BallRr(0.93f, 1.07f));
            if (big > 0.35f && hard > 0.35f) BallShot(buried, 0.5f * big * hard, Mathf.Lerp(1.1f, 0.8f, big));
            if (hard > 0.5f) BallCrunch(big, 0.5f * hard);
        }

        /// <summary>The ball bursts: its lumps thrown, its snow dumped, the thump, and the heap collapsing.</summary>
        public void BallBurstSound(float big)
        {
            if (ballShots == null) return;
            if (twigs == null) MakeTreeSounds();
            float low = Mathf.Lerp(1.05f, 0.65f, big);
            BallShot(lands != null && lands.Length > 1 ? lands[1] : null, 0.7f + 0.3f * big, low * BallRr(0.95f, 1.05f));
            BallShot(BallTake(snowDumps), 0.6f + 0.4f * big, low * BallRr(0.92f, 1.05f));
            BallShot(BallTake(thumps), 0.6f + 0.3f * big, low * 0.85f);
            BallShot(buried, 0.3f + 0.45f * big, Mathf.Lerp(1.2f, 0.85f, big));
        }
    }
}
