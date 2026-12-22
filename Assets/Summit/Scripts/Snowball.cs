using System.Collections.Generic;
using UnityEngine;

namespace Summit
{
    /// <summary>What a snowball can run into, by how it is met (Snowballs.Of has each one's rule). New ones go on the end.</summary>
    public enum BallHit { Flag, Banner, Fence, Sign, Sapling, YoungFir, Fir, BigFir, Boulder, Person, Animal, Hydrant, SnowGun, Log, Rail, Box, Solid, SkiRack, WindFence, LampPost }

    /// <summary>
    /// (snowball) The snowball's rules, in one place: how it grows, what it can knock down at what size, what each
    /// thing costs it and pays, and the run's bonuses. The rider's side is RiderSnowball.cs, the look RiderBodySnowball.cs,
    /// what is left of a thing it wrecks SnowballWreck.cs, the run's tally SnowballScore (below).
    ///
    /// Size is its diameter in metres. It grows with the distance rolled on snow: the square of the diameter goes up
    /// by GrowRate a metre on groomed snow (so it grows fast small and steadily after), more in powder and slush, less on
    /// crust, hardly at all on ice, not on rock, a roof, a rail, or in the air. It never passes MaxDiameter.
    ///
    /// Everything it meets is one of the kinds below. Each has the size it takes to knock it down (Rule.min), the
    /// share of the ball's snow that costs (Rule.cost), and what it pays (Rule.points, times SizeFactor: a bigger ball
    /// pays more for the same thing). One rule covers a ball too small for what it met: it is not knocked down, it
    /// costs TooSmallTimes as much (never more than MostLoss), pays nothing, and the ball bounces off. Things that never
    /// break (a cabin, a lift tower, a crag: Solid) cost Rule.cost and it bounces off. Under BurstDiameter it bursts:
    /// a fall, as any rider's, and it starts again from StartDiameter.
    /// </summary>
    public static class Snowballs
    {
        // ---- the feel's own numbers (the TUNE tab: Tuning.cs)
        /// <summary>The diameter it starts a run at (and after a burst), the most it grows to, and the size under which it bursts (m).</summary>
        public static float StartDiameter = 0.5f, MaxDiameter = 9.5f, BurstDiameter = 0.34f;
        /// <summary>m² of diameter squared gained per metre rolled on groomed snow.</summary>
        public static float GrowRate = 0.028f;
        /// <summary>On every hit's share of the ball (1: as the table has it).</summary>
        public static float LossScale = 1f;
        /// <summary>How soon the ball gets heavy as it grows (1: fully heavy at HeavyAt m; 0: always as light as it starts).</summary>
        public static float Heaviness = 1f;
        public const float HeavyAt = 8f;

        public struct Rule
        {
            public string name;
            /// <summary>The diameter (m) it takes to knock it down; 0: any ball does. Negative: nothing does.</summary>
            public float min;
            /// <summary>The share of the ball's snow knocking it down costs, 0..1.</summary>
            public float cost;
            public int points;
        }

        static readonly Rule[] rules =
        {
            new Rule { name = "Marker", min = 0f, cost = 0.01f, points = 40 },        // Flag: a piste pole, a fall flag
            new Rule { name = "Banner", min = 0f, cost = 0.015f, points = 60 },
            new Rule { name = "Fence", min = 0f, cost = 0.03f, points = 120 },
            new Rule { name = "Sign", min = 0f, cost = 0.04f, points = 150 },
            new Rule { name = "Sapling", min = 0.7f, cost = 0.03f, points = 100 },    // a tree under 3.5 m
            new Rule { name = "Young Fir", min = 1.5f, cost = 0.05f, points = 250 },  // under 7 m
            new Rule { name = "Fir", min = 2.8f, cost = 0.08f, points = 500 },        // under 12 m
            new Rule { name = "Big Fir", min = 4.6f, cost = 0.12f, points = 900 },
            new Rule { name = "Boulder", min = 3.6f, cost = 0.10f, points = 600 },
            new Rule { name = "Skier", min = 0f, cost = 0.02f, points = 240 },   // (snowlook: 300 while the ball was narrower: a 7 m ball takes a whole lift queue at once)
            new Rule { name = "Bear", min = 2.0f, cost = 0.05f, points = 700 },
            new Rule { name = "Hydrant", min = 1.5f, cost = 0.05f, points = 250 },
            new Rule { name = "Snow Gun", min = 3.4f, cost = 0.10f, points = 800 },
            new Rule { name = "Log", min = 3.4f, cost = 0.10f, points = 700 },
            new Rule { name = "Rail", min = 2.0f, cost = 0.06f, points = 350 },
            new Rule { name = "Box", min = 2.6f, cost = 0.08f, points = 450 },
            new Rule { name = "Solid", min = -1f, cost = 0.35f, points = 0 },
            // (snowlook) what only a big ball flattens: they were Solid (never broke) while the ball stopped at 6 m
            new Rule { name = "Ski Rack", min = 2.5f, cost = 0.06f, points = 500 },
            new Rule { name = "Wind Fence", min = 3.5f, cost = 0.08f, points = 600 },
            new Rule { name = "Lamp Post", min = 5.5f, cost = 0.12f, points = 1200 },
        };
        public static int Kinds => rules.Length;
        public static Rule Of(BallHit k) => rules[(int)k];

        /// <summary>A ball too small for what it met loses this many times the thing's cost, never more than MostLoss of itself.</summary>
        public const float TooSmallTimes = 3f, MostLoss = 0.5f;

        /// <summary>Does a ball this size knock it down?</summary>
        public static bool Breaks(BallHit k, float diameter) { float m = rules[(int)k].min; return m >= 0f && diameter >= m; }

        /// <summary>The share of itself the ball loses to it (before LossScale): its cost knocked down, TooSmallTimes that when not.</summary>
        public static float Loss(BallHit k, bool broke)
        {
            var r = rules[(int)k];
            return broke || r.min < 0f ? r.cost : Mathf.Min(MostLoss, r.cost * TooSmallTimes);
        }

        /// <summary>What the same thing pays a ball this size: half at nothing, 0.7 at 1 m, twice at 7.5 m, 2.4 times at 9.5 m
        /// (snowlook: it was 0.5 + 0.5 a metre while the ball stopped at 6 m; the ball is half as big again now).</summary>
        public static float SizeFactor(float diameter) => 0.5f + 0.2f * Mathf.Max(0f, diameter);

        /// <summary>The points for knocking it down with a ball this size (to the nearest 5).</summary>
        public static int Points(BallHit k, float diameter) => Mathf.RoundToInt(rules[(int)k].points * SizeFactor(diameter) / 5f) * 5;

        /// <summary>A tree by how tall it stands out of the snow (m).</summary>
        public static BallHit TreeKind(float height) => height < 3.5f ? BallHit.Sapling : height < 7f ? BallHit.YoungFir : height < 12f ? BallHit.Fir : BallHit.BigFir;

        /// <summary>How fast it grows on this snow, against groomed (1): deep and wet snow sticks, crust and ice do not.</summary>
        public static float Growth(in SnowMix m) => Mathf.Max(0f, 1f + 0.6f * m.powder + 0.4f * m.Deep + 0.3f * m.slush + 0.1f * m.crud - 0.3f * m.crust - 0.9f * m.ice);

        // ---- the run's bonuses

        /// <summary>The sizes that pay as the ball first reaches them (m), and what each pays.</summary>
        public static readonly float[] Milestones = { 1f, 1.5f, 2f, 2.5f, 3f, 3.5f, 4f, 4.5f, 5f, 5.5f, 6f, 6.5f, 7f, 7.5f, 8f, 8.5f, 9f, 9.5f };
        public static int MilestonePoints(float d) => Mathf.Max(50, Mathf.RoundToInt(60f * d * d / 50f) * 50);
        public static string MilestoneName(float d) => d.ToString("0.#") + " m Snowball";

        /// <summary>The speeds that pay as the ball first reaches them (km/h): four points a km/h.</summary>
        public static readonly int[] Speeds = { 60, 80, 100, 120, 140, 160 };
        public static int SpeedPoints(int kmh) => kmh * 4;

        /// <summary>The n-th different kind of thing knocked down in a run (from the second on).</summary>
        public static int VarietyPoints(int kinds) => kinds < 2 ? 0 : 100 * kinds;
        public static string VarietyName(int kinds) => kinds + " Kinds";

        /// <summary>The finish: steep in the diameter the ball crosses the line with (380 times its cube: 5 m pays 47,500, 7.5 m 160,300, 9.5 m 325,800; it was 1,200 times while a clean run ended under 5 m).</summary>
        public static int FinishBonus(float diameter) => Mathf.RoundToInt(FinishPerCube * diameter * diameter * diameter / 50f) * 50;
        public const float FinishPerCube = 380f;

        static readonly string[] rankName = { "SLUSH", "SNOWBALL", "ROLLER", "BOULDER", "WRECKER", "JUGGERNAUT", "MOUNTAIN EATER" };
        static readonly int[] rankFrom = { 0, 50000, 120000, 200000, 290000, 380000, 480000 };
        /// <summary>The run's rank, by its score.</summary>
        public static string Rank(int score)
        {
            int r = 0;
            for (int i = 0; i < rankFrom.Length; i++) if (score >= rankFrom[i]) r = i;
            return rankName[r];
        }
        public static int RankCount => rankName.Length;
        public static string RankName(int i) => rankName[i];
        public static int RankFrom(int i) => rankFrom[i];
    }

    /// <summary>
    /// (snowball) A snowball run's tally, for the end screen: what the points were for. Every link that goes into the
    /// combo is noted by what it was (Linked); when the combo banks, those go into their rows and whatever the
    /// multiplier added on top goes into CHAINS; a combo lost to a burst is lost here too. No Unity objects, no clock.
    /// </summary>
    public class SnowballScore
    {
        public enum Cat { Wreck, Size, Air, Speed, Variety, Other }
        public const int Cats = 6;
        readonly int[] pending = new int[Cats], banked = new int[Cats];
        /// <summary>What the multipliers added over the links' own points.</summary>
        public int Chains { get; private set; }
        /// <summary>The finish bonus (0 until the line is crossed).</summary>
        public int Finish { get; private set; }
        public float FinishDiameter { get; private set; }
        /// <summary>What any ride is paid for crossing the finish (SummitGame.FinishLinePoints), and for shields picked up
        /// with all of them already on (SHIELDS FULL): banked straight into the score, not through the combo.</summary>
        public int FinishLine, Shields;
        /// <summary>Things knocked down, things it was too small for, and how many different kinds went down.</summary>
        public int Wrecked, Blocked;
        readonly HashSet<BallHit> kinds = new HashSet<BallHit>();
        /// <summary>The biggest it got (m), and the fastest (m/s).</summary>
        public float Biggest, Fastest;
        public int Bursts;

        public void Reset()
        {
            System.Array.Clear(pending, 0, Cats); System.Array.Clear(banked, 0, Cats);
            Chains = 0; Finish = 0; FinishDiameter = 0f; FinishLine = 0; Shields = 0; Wrecked = 0; Blocked = 0; kinds.Clear(); Biggest = 0f; Fastest = 0f; Bursts = 0;
        }

        public int Of(Cat c) => banked[(int)c];

        /// <summary>What a link is for, by its kind and how the snowball names it.</summary>
        public static Cat CatOf(in TrickLink l)
        {
            if (l.kind == LinkKind.Smash) return Cat.Wreck;
            if (l.kind == LinkKind.Air) return Cat.Air;
            if (l.name == null) return Cat.Other;
            if (l.name.EndsWith(" m Snowball")) return Cat.Size;
            if (l.name.EndsWith(" km/h")) return Cat.Speed;
            if (l.name.EndsWith(" Kinds")) return Cat.Variety;
            return Cat.Other;
        }

        /// <summary>A link went into the combo.</summary>
        public void Linked(in TrickLink l) { pending[(int)CatOf(l)] += l.points; }

        /// <summary>The combo banked `total`.</summary>
        public void Banked(int total)
        {
            int sum = 0;
            for (int i = 0; i < Cats; i++) { sum += pending[i]; banked[i] += pending[i]; pending[i] = 0; }
            Chains += total - sum;
        }

        /// <summary>The combo was lost.</summary>
        public void Dropped() { System.Array.Clear(pending, 0, Cats); }

        /// <summary>Something knocked down: true if it is the first of its kind this run.</summary>
        public bool Knocked(BallHit k) { Wrecked++; return kinds.Add(k); }

        /// <summary>Across the line with a ball this big: the bonus.</summary>
        public int Finished(float diameter) { FinishDiameter = diameter; Finish = Snowballs.FinishBonus(diameter); return Finish; }

        /// <summary>Everything in the rows (the run's score less its distance).</summary>
        public int Sum { get { int s = Chains + Finish + FinishLine + Shields; for (int i = 0; i < Cats; i++) s += banked[i]; return s; } }
    }

    /// <summary>
    /// The best score on each ride (snowball: "top score per rider"), kept in PlayerPrefs under "summit_best_" and the
    /// ride's own key (Key): "summit_best_snowboard", "summit_best_skis" ... "summit_best_snowball", "summit_best_tube".
    /// The one best there was before ("summit_best") is still kept as the best on anything (Overall), and only as that:
    /// it is given to no ride, since which ride it was set on was never saved. (Saves split before this was settled gave
    /// it to the snowboard, once, noted under "summit_best_split": what they hold is left as it is.)
    /// </summary>
    public static class TopScores
    {
        public const string Prefix = "summit_best_", OverallKey = "summit_best", SplitKey = "summit_best_split";
        static bool migrated;

        /// <summary>How many rides there are to score: each of Ride.cs's, and the snow tube.</summary>
        public static int Count => Rides.Count + 1;
        /// <summary>The slot of what is being ridden (the tube is the last).</summary>
        public static int Slot(RideKind k, bool tube) => tube ? Rides.Count : Mathf.Clamp((int)k, 0, Rides.Count - 1);
        public static string Name(int slot) => slot >= Rides.Count ? "SNOW TUBE" : Rides.Of((RideKind)slot).Name;
        public static string Key(int slot) => Prefix + (slot >= Rides.Count ? "tube" : ((RideKind)slot).ToString().ToLowerInvariant());
        /// <summary>Every key this keeps (the test tools pin them).</summary>
        public static IEnumerable<string> Keys() { for (int i = 0; i < Count; i++) yield return Key(i); yield return SplitKey; }

        /// <summary>
        /// The bests kept apart from here on (noted under SplitKey, once). The old single best stays the best on
        /// anything and is given to no ride. (A save split before this gave it to the snowboard: left as it is.)
        /// </summary>
        public static void Migrate()
        {
            if (migrated) return;
            migrated = true;
            if (PlayerPrefs.GetInt(SplitKey, 0) == 1) return;
            if (DeviceTest.HoldSave(SplitKey + "=1")) return;
            PlayerPrefs.SetInt(SplitKey, 1);
            PlayerPrefs.Save();
        }

        /// <summary>The test tools: read what is saved again (they clear and set the keys themselves).</summary>
        public static void Forget() { migrated = false; }

        public static int Best(int slot) { Migrate(); return PlayerPrefs.GetInt(Key(slot), 0); }
        public static int Best(RideKind k, bool tube) => Best(Slot(k, tube));

        /// <summary>The best on anything.</summary>
        public static int Overall
        {
            get { Migrate(); int b = PlayerPrefs.GetInt(OverallKey, 0); for (int i = 0; i < Count; i++) b = Mathf.Max(b, PlayerPrefs.GetInt(Key(i), 0)); return b; }
        }

        /// <summary>A run's score on a ride: kept if it is that ride's best (true), and as the best on anything if it is that too.</summary>
        public static bool Submit(int slot, int score)
        {
            Migrate();
            bool record = score > PlayerPrefs.GetInt(Key(slot), 0);
            if (DeviceTest.NoSave)   // (a device test's run: told, not kept)
            {
                int was = PlayerPrefs.GetInt(Key(slot), 0), wasAll = PlayerPrefs.GetInt(OverallKey, 0);
                if (record) DeviceTest.HoldSave($"{Key(slot)}={score} (saved best {was})");
                if (score > wasAll) DeviceTest.HoldSave($"{OverallKey}={score} (saved best {wasAll})");
                return record;
            }
            if (record) PlayerPrefs.SetInt(Key(slot), score);
            if (score > PlayerPrefs.GetInt(OverallKey, 0)) PlayerPrefs.SetInt(OverallKey, score);
            if (record) PlayerPrefs.Save();
            return record;
        }
    }
}
