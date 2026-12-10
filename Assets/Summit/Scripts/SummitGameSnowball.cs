using System.Collections.Generic;
using UnityEngine;

namespace Summit
{
    /// <summary>
    /// (snowball) The game's side of the snowball: what its hits sound and feel like, the run's tally (SnowballScore),
    /// a burst as a fall, the finish bonus, and the end screen's breakdown. The rules are Snowball.cs's, the rolling and
    /// the hits RiderSnowball.cs's, the wreckage SnowballWreck's.
    /// </summary>
    public partial class SummitGame
    {
        readonly SnowballScore ballScore = new SnowballScore();
        SnowballWreck wreck;
        /// <summary>What the snowball run wrecked (the test tools).</summary>
        public SnowballWreck Wreck => wreck;
        /// <summary>The run that just ended was its ride's best (the test tools).</summary>
        public bool LastRecord { get; private set; }

        void BuildSnowball()
        {
            if (wreck != null) return;
            wreck = new GameObject("SnowballWreck").AddComponent<SnowballWreck>();
            wreck.Build(fx, smasher, Mats.LitShader);
            rider.BallStruck += OnBallStruck;
            rider.BallShed += share => { if (state == State.Riding) audioFx.PlayTree(Sfx.SnowDump, 0.6f + 2f * share, rider.Speed); };
            rider.BallBurst += at => { if (state == State.Riding) { audioFx.PlayTree(Sfx.SnowDump, 1f, 30f); audioFx.Play(Sfx.Thump, 1f); audioFx.BallBurstSound(SoundMix.BallBig(rider.BallDiameter)); } };
            // (snowlook) down from an air: the whump of a ball its size (on top of the landing any ride makes)
            rider.Landed += impact => { if (state == State.Riding && rider.Snowball && !rider.Crashed) { audioFx.BallLand(SoundMix.BallBig(rider.BallDiameter), impact);
                // (snowcam) and the view shakes a little with it, by how big the ball is and how hard it came down
                hurtShake = Mathf.Max(hurtShake, 0.6f * Mathf.Clamp01(rider.BallDiameter / 7f) * Mathf.Clamp01((impact - 3f) / 9f)); } };
            combo.BankedNow += (total, pot, mult) => { if (rider.Snowball) ballScore.Banked(total); };
            combo.Dropped += total => { if (rider.Snowball) ballScore.Dropped(); };
        }

        /// <summary>The ball met something: the sound of what it was (the forest's trees and rocks, the signs and the
        /// fences have their own, as they go down), the jolt, and the snow knocked off the ball.</summary>
        void OnBallStruck(BallHit kind, Vector3 at, bool broke, float share, int pts)
        {
            if (state != State.Riding) return;
            float sp = rider.Speed;
            // (snowlook) every hit: the ball's own snow crunching, and the thing by what it is made of
            audioFx.BallHit(BallSoundOf(kind), SoundMix.BallBig(rider.BallDiameter), sp, broke);
            if (!broke)
            {
                // too small for it, or it never breaks: a thud, and the ball's own snow
                audioFx.Play(Sfx.Thump, 1f);
                audioFx.PlayTree(Sfx.SnowDump, 0.8f, sp);
                if (kind == BallHit.Rail || kind == BallHit.Box || kind == BallHit.SnowGun || kind == BallHit.Hydrant) audioFx.Play(Sfx.Clack, 1f);
                fx?.Impact(at, 9f, rider.Velocity * 0.2f);
                hurtShake = Mathf.Max(hurtShake, 0.55f);
                return;
            }
            switch (kind)
            {
                case BallHit.Person:
                    audioFx.Play(Sfx.Thump, Mathf.Clamp01(sp / 8f));
                    fx?.Impact(at, 7f, rider.Velocity * 0.2f);
                    break;
                case BallHit.Hydrant: case BallHit.SnowGun: case BallHit.Rail: case BallHit.Box: case BallHit.LampPost:
                    audioFx.Play(Sfx.Clack, 1f); audioFx.Play(Sfx.SmashRock, 0.7f);
                    break;
                case BallHit.SkiRack: case BallHit.WindFence:
                    audioFx.Play(Sfx.SmashWood, 1f); audioFx.Play(Sfx.Clack, 0.8f);
                    break;
                case BallHit.Log:
                    audioFx.PlayTree(Sfx.TrunkCrack, 0.9f, sp); audioFx.Play(Sfx.SmashWood, 0.9f);
                    break;
            }
            hurtShake = Mathf.Max(hurtShake, Mathf.Clamp(0.15f + 2.5f * share, 0.15f, 0.5f));
        }

        /// <summary>(snowlook) What a thing sounds like, hit by the ball.</summary>
        static SoundMix.BallSound BallSoundOf(BallHit kind)
        {
            switch (kind)
            {
                case BallHit.Fence: case BallHit.Sign: case BallHit.Sapling: case BallHit.YoungFir: case BallHit.Fir: case BallHit.BigFir:
                case BallHit.Log: case BallHit.SkiRack: case BallHit.WindFence: return SoundMix.BallSound.Wood;
                case BallHit.Hydrant: case BallHit.SnowGun: case BallHit.Rail: case BallHit.Box: case BallHit.LampPost: case BallHit.Flag: return SoundMix.BallSound.Metal;
                case BallHit.Person: case BallHit.Animal: return SoundMix.BallSound.Soft;
                case BallHit.Banner: return SoundMix.BallSound.Cloth;
                case BallHit.Boulder: case BallHit.Solid: return SoundMix.BallSound.Rock;
                default: return SoundMix.BallSound.Snow;
            }
        }

        void SnowballRunReset()
        {
            ballScore.Reset();
            body.BallNewRun();
            wreck?.RestoreAll();
        }

        /// <summary>
        /// The ball burst (or went into a crevasse, or off a cliff): a fall as the game counts any other, with nobody
        /// thrown, hurt or billed. The combo in hand is lost; a tap rolls a new small ball on; the last fall ends the run.
        /// </summary>
        void SnowballCrash(string why)
        {
            if (why == Avalanche.Cause)
            {
                // the slide caught it: it bursts under it, and is buried with it (no fall counted, no getting up: the
                // run ends when the slide has done, ToBuried; nothing billed, the slip is the snowball's own)
                combo.Drop();
                ballScore.Bursts++;
                audioFx.Play(Sfx.SlideHit);
                audioFx.PlayTree(Sfx.SnowDump, 1f, 30f);
                wreck?.Burst(rider.BallCentre, rider.Velocity, Mathf.Max(rider.BallDiameter, Snowballs.StartDiameter));
                hurtShake = Mathf.Max(hurtShake, 0.6f);
#if UNITY_IOS || UNITY_ANDROID
                Handheld.Vibrate();
#endif
                return;
            }
            combo.Drop();
            falls++;
            ballScore.Bursts++;
            int left = Progress.Falls(MaxFalls) - falls;
            if (why != Rider.BurstCause) { audioFx.PlayTree(Sfx.SnowDump, 1f, 30f); audioFx.Play(Sfx.Thump, 1f); audioFx.BallBurstSound(SoundMix.BallBig(rider.BallDiameter)); wreck?.Burst(rider.BallCentre, rider.Velocity, Mathf.Max(rider.BallDiameter, Snowballs.StartDiameter)); }
            if (why.StartsWith("Crevasse")) audioFx.Play(Sfx.Nooo);
            hurtShake = Mathf.Max(hurtShake, 0.6f);
            if (left <= 0) { wipeoutTimer = 2.0f; endTitle = "WIPED OUT"; rider.StayDown = true; }
#if UNITY_IOS || UNITY_ANDROID
            Handheld.Vibrate();
#endif
        }

        readonly List<(string name, int points, bool good)> ballRows = new List<(string, int, bool)>();

        /// <summary>
        /// The end screen's slip for a snowball run: its rank, and what the points were for, row by row. They add up to
        /// the score: the distance, what it knocked down, the sizes it reached, its airs, its speeds, the kinds of thing
        /// it knocked down, anything else (close calls), what the chains' multipliers added, and the finish.
        /// </summary>
        void SnowballEnd(int score)
        {
            var s = ballScore;
            s.Wrecked = rider.BallBroken; s.Blocked = rider.BallBlocked; s.Biggest = rider.BallBiggest; s.Fastest = rider.BallFastest;
            ballRows.Clear();
            void Row(string name, int pts, bool good = false) { if (pts > 0) ballRows.Add((name, pts, good)); }
            int dist = Mathf.RoundToInt(rider.Distance);
            Row("Distance  " + dist.ToString("N0") + " m", dist);
            Row("Wrecked  x" + rider.BallBroken, s.Of(SnowballScore.Cat.Wreck));
            Row(rider.BallKinds + " kinds", s.Of(SnowballScore.Cat.Variety));
            Row("Biggest  " + rider.BallBiggest.ToString("0.0") + " m", s.Of(SnowballScore.Cat.Size));
            Row("Air", s.Of(SnowballScore.Cat.Air));
            Row("Top speed  " + Mathf.RoundToInt(rider.BallFastest * 3.6f) + " km/h", s.Of(SnowballScore.Cat.Speed));
            Row("Close calls", s.Of(SnowballScore.Cat.Other));
            Row("Chains  best x" + combo.BestLinks, s.Chains);
            Row("Shields", s.Shields);
            Row("Finish line", s.FinishLine);
            Row("Finish  " + s.FinishDiameter.ToString("0.0") + " m ball", s.Finish, true);
            hud.ScoreEnd("SNOWBALL  ·  " + Snowballs.Rank(score), ballRows, score);
        }

        /// <summary>The rows of the last snowball run's breakdown (the test tools: they add up to the score).</summary>
        public IReadOnlyList<(string name, int points, bool good)> BallRows => ballRows;
    }
}
