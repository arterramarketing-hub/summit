using UnityEngine;

namespace Summit
{
    /// <summary>
    /// What the player keeps between runs: the points balance, the upgrades bought with it and the
    /// outfit and the ride (snowboard, skis or toboggan) picked. Everything lives in PlayerPrefs, so it survives quitting and app updates.
    /// Gameplay code asks the query helpers (GripScale, Falls, PowerUpTime, HeadStart, Has) and
    /// never reads the levels itself, so a balance change happens in one place.
    /// </summary>
    public static class Progress
    {
        // ---------------------------------------------------------------- the shop's stock

        public enum Up { Grip, Helmet, Fizz, HeadStart, FirePit, Flags, Lights, Snowman }

        public class Item
        {
            public Up id; public string title, blurb; public int[] cost;   // one price per level
            public bool decor;                                              // shows up in the camp
            public int Max => cost.Length;
        }

        public static readonly Item[] Shop =
        {
            new Item { id = Up.Grip, title = "SHARP EDGES", blurb = "the edge holds harder in a carve", cost = new[] { 250, 450, 700, 1000, 1400, 1900, 2500, 3200, 4000, 5000 } },
            new Item { id = Up.Helmet, title = "SPARE HELMET", blurb = "a 4th fall before the run ends", cost = new[] { 2000 } },
            new Item { id = Up.Fizz, title = "EXTRA FIZZ", blurb = "power-ups last longer", cost = new[] { 200, 350, 550, 800, 1100, 1500, 2000, 2600, 3300, 4100 } },
            new Item { id = Up.HeadStart, title = "EARLY WARNING", blurb = "the avalanche starts further back", cost = new[] { 250, 400, 650, 950, 1300, 1750, 2300, 2900, 3600, 4400 } },
            new Item { id = Up.FirePit, title = "FIRE PIT", blurb = "a campfire in the middle of camp", cost = new[] { 400 }, decor = true },
            new Item { id = Up.Flags, title = "PRAYER FLAGS", blurb = "strings of flags over the camp", cost = new[] { 250 }, decor = true },
            new Item { id = Up.Lights, title = "STRING LIGHTS", blurb = "warm bulbs from the lodge", cost = new[] { 350 }, decor = true },
            new Item { id = Up.Snowman, title = "SNOWMAN", blurb = "a friend by the lookout", cost = new[] { 200 }, decor = true },
        };

        public static Item Find(Up id) { foreach (var it in Shop) if (it.id == id) return it; return null; }

        // outfits (the closet's stock is Wardrobe's): the colours and names of the jackets and boards, for the camp's
        // board rack and the older callers
        public static Color[] Boards => Colours(Wardrobe.Cat.Board);
        static Color[] Colours(Wardrobe.Cat c) { var it = Wardrobe.Items(c); var r = new Color[it.Length]; for (int i = 0; i < r.Length; i++) r[i] = it[i].a; return r; }

        // ---------------------------------------------------------------- state

        static bool loaded;
        static int points, lifetime;
        static readonly int[] levels = new int[System.Enum.GetValues(typeof(Up)).Length];
        static int ride;
        // device testing: SUMMIT_RIDE=<ride> (snowboard, skis, toboggan, kayak, car, bear, bike, snowball, or tube) rides
        // that for this launch and never saves it: what the player picked (savedRide) is what Save writes. -1: not set,
        // or a ride picked by hand since (PickRide, PickTube).
        static int envRide = -1, savedRide;
        static bool envTube;
        // (DeviceTest.NoSave) the tube put on or taken off this launch, held here instead of written; -1: as saved
        static int tubeHeld = -1;
        // per closet category: what is worn, and a bit for each item owned (the first is everyone's). The jackets and
        // boards keep the keys they had before the closet, so old saves carry over; the ride has its own key
        static readonly int[] worn = new int[Wardrobe.Count], owned = new int[Wardrobe.Count];
        static string WornKey(Wardrobe.Cat c) => c == Wardrobe.Cat.Jacket ? "summit_jacket" : c == Wardrobe.Cat.Board ? "summit_boardcol" : "summit_wear_" + c;
        // Each set of clothes keeps its own colours: the jacket, trousers and boots picked for the summit kit stay with
        // the kit, and pyjamas are as they were made until you dye them. What the sets not on now were last worn in:
        static readonly Wardrobe.Cat[] Dyes = { Wardrobe.Cat.Jacket, Wardrobe.Cat.Pants, Wardrobe.Cat.Boots };
        static readonly int[,] kept = new int[8, 3];   // (room for sets of clothes yet to come)   // [set of clothes, which of Dyes]
        static string KeptKey(int set, int k) => "summit_set" + set + "_" + Dyes[k];
        /// <summary>Test tools: every key the sets' own colours are saved under.</summary>
        public static System.Collections.Generic.IEnumerable<string> SetKeys()
        {
            for (int o = 0; o < kept.GetLength(0); o++) for (int k = 0; k < Dyes.Length; k++) yield return KeptKey(o, k);
        }
        // The board's graphic is each rider's own: Paul keeps his skis' print, Breanna hers. Worn[Graphic] is the one of
        // whoever is riding now; what the others last had on is kept here, a row of GRAPHICS for each RIDER row.
        static int[] graphicBy = new int[0];
        static string GraphicKey(int rider) => "summit_wear_Graphic_r" + rider;
        /// <summary>Test tools: every key the riders' own graphics are saved under.</summary>
        public static System.Collections.Generic.IEnumerable<string> RiderKeys()
        {
            for (int r = 0; r < Wardrobe.Items(Wardrobe.Cat.Rider).Length; r++) yield return GraphicKey(r);
        }
        /// <summary>The graphic a rider (a RIDER row) rides with.</summary>
        public static int GraphicFor(int rider) { Load(); return rider >= 0 && rider < graphicBy.Length ? graphicBy[rider] : 0; }
        static string OwnedKey(Wardrobe.Cat c) => c == Wardrobe.Cat.Jacket ? "summit_jackets" : c == Wardrobe.Cat.Board ? "summit_boards" : "summit_own_" + c;

        static void Load()
        {
            if (loaded) return;
            loaded = true;
            points = PlayerPrefs.GetInt("summit_points", 0);
            lifetime = PlayerPrefs.GetInt("summit_points_life", 0);
            for (int i = 0; i < levels.Length; i++) levels[i] = PlayerPrefs.GetInt("summit_up_" + (Up)i, 0);
            ride = Mathf.Clamp(PlayerPrefs.GetInt("summit_ride", 0), 0, Rides.Count - 1);
            EnvRide();
            if (Tube) ride = (int)RideKind.Snowboard;   // (camproll: the tube goes over the board; see PickTube)
            for (int c = 0; c < Wardrobe.Count; c++)
            {
                var cat = (Wardrobe.Cat)c;
                if (cat == Wardrobe.Cat.Ride) continue;
                owned[c] = PlayerPrefs.GetInt(OwnedKey(cat), 1) | 1;
                int w = PlayerPrefs.GetInt(WornKey(cat), 0);
                worn[c] = w >= 0 && w < Wardrobe.Items(cat).Length && (Wardrobe.Free(cat) || (owned[c] & (1 << w)) != 0) ? w : 0;
            }
            for (int o = 0; o < kept.GetLength(0); o++)
                for (int k = 0; k < Dyes.Length; k++)
                {
                    int w = PlayerPrefs.GetInt(KeptKey(o, k), 0);
                    kept[o, k] = w > 0 && w < Wardrobe.Items(Dyes[k]).Length && (owned[(int)Dyes[k]] & (1 << w)) != 0 ? w : 0;
                }
            int gi = (int)Wardrobe.Cat.Graphic;
            graphicBy = new int[Wardrobe.Items(Wardrobe.Cat.Rider).Length];
            for (int r = 0; r < graphicBy.Length; r++)
            {
                int w = PlayerPrefs.GetInt(GraphicKey(r), 0);
                graphicBy[r] = w > 0 && w < Wardrobe.Items(Wardrobe.Cat.Graphic).Length && (owned[gi] & (1 << w)) != 0 ? w : 0;
            }
            worn[gi] = GraphicFor(worn[(int)Wardrobe.Cat.Rider]);
        }

        /// <summary>SUMMIT_RIDE: a ride's name (any case), its number, or "tube". Unknown names are ignored.</summary>
        static void EnvRide()
        {
            var env = System.Environment.GetEnvironmentVariable("SUMMIT_RIDE");
            if (string.IsNullOrEmpty(env)) return;
            env = env.Trim();
            bool tube = env.Equals("tube", System.StringComparison.OrdinalIgnoreCase);
            int k = -1;
            if (tube) k = (int)RideKind.Snowboard;   // (the tube goes over the board: PickTube)
            else if (System.Enum.TryParse(env, true, out RideKind named) && System.Enum.IsDefined(typeof(RideKind), named)) k = (int)named;
            if (k < 0 || k >= Rides.Count) { Debug.Log("SUMMIT RIDE '" + env + "' is not a ride: the saved one is ridden"); return; }
            savedRide = ride; ride = envRide = k; envTube = tube;
            Debug.Log("SUMMIT RIDE " + (tube ? "tube" : ((RideKind)k).ToString()) + " for this launch (from SUMMIT_RIDE; not saved)");
        }

        static void Save()
        {
            if (DeviceTest.HoldSave($"progress: summit_points={points} summit_points_life={lifetime} summit_ride={(envRide >= 0 ? savedRide : ride)} upgrades=[{string.Join(",", levels)}] (and the outfit)")) return;
            PlayerPrefs.SetInt("summit_points", points);
            PlayerPrefs.SetInt("summit_points_life", lifetime);
            for (int i = 0; i < levels.Length; i++) PlayerPrefs.SetInt("summit_up_" + (Up)i, levels[i]);
            PlayerPrefs.SetInt("summit_ride", envRide >= 0 ? savedRide : ride);   // (SUMMIT_RIDE's is never saved)
            for (int c = 0; c < Wardrobe.Count; c++)
            {
                var cat = (Wardrobe.Cat)c;
                if (cat == Wardrobe.Cat.Ride) continue;
                PlayerPrefs.SetInt(WornKey(cat), worn[c]);
                PlayerPrefs.SetInt(OwnedKey(cat), owned[c]);
            }
            for (int o = 0; o < kept.GetLength(0); o++) for (int k = 0; k < Dyes.Length; k++) PlayerPrefs.SetInt(KeptKey(o, k), kept[o, k]);
            for (int r = 0; r < graphicBy.Length; r++) PlayerPrefs.SetInt(GraphicKey(r), graphicBy[r]);
            PlayerPrefs.Save();
        }

        /// <summary>Raised whenever the balance or anything owned changes (the camp redresses itself).</summary>
        public static System.Action Changed;

        public static int Points { get { Load(); return points; } }

        public static void Add(int pts)
        {
            Load();
            if (pts <= 0) return;
            points += pts; lifetime += pts;
            Save(); Changed?.Invoke();
        }

        static bool Spend(int cost)
        {
            Load();
            if (cost > points) return false;
            points -= cost;
            return true;
        }

        public static int Level(Up u) { Load(); return levels[(int)u]; }
        public static bool Has(Up u) => Level(u) > 0;
        public static bool Maxed(Up u) => Level(u) >= Find(u).Max;
        public static int NextCost(Up u) { var it = Find(u); int l = Level(u); return l < it.Max ? it.cost[l] : 0; }

        /// <summary>Buy the next level of an upgrade; false if it is maxed or you are short.</summary>
        public static bool Buy(Up u)
        {
            if (Maxed(u) || !Spend(NextCost(u))) return false;
            levels[(int)u]++;
            Save(); Changed?.Invoke();
            return true;
        }

        public static int Jacket => Worn(Wardrobe.Cat.Jacket);
        public static int Board => Worn(Wardrobe.Cat.Board);
        public static bool PickJacket(int i) => Wear(Wardrobe.Cat.Jacket, i);

        /// <summary>The item worn in a closet category (the ride: what you ride).</summary>
        public static int Worn(Wardrobe.Cat c) { Load(); return c == Wardrobe.Cat.Ride ? (Tube ? Rides.Count : ride) : worn[(int)c]; }   // (the RIDE list's last row is the snow tube)
        /// <summary>Who is riding and in which clothes, as the one number the rider's model is built from (Wardrobe.Look).</summary>
        public static int RiderLook => Wardrobe.Look(Wardrobe.Worn());

        public static bool Owns(Wardrobe.Cat c, int i)
        {
            Load();
            if (Wardrobe.Free(c) || i == 0) return true;
            return i > 0 && i < 31 && (owned[(int)c] & (1 << i)) != 0;
        }

        /// <summary>Wear something from the closet, buying it first if needed; false if you can't afford it.</summary>
        public static bool Wear(Wardrobe.Cat c, int i)
        {
            Load();
            if (i < 0 || i >= Wardrobe.Items(c).Length) return false;
            if (c == Wardrobe.Cat.Ride) { PickRide((RideKind)i); return true; }
            if (!Owns(c, i)) { if (!Spend(Wardrobe.Items(c)[i].cost)) return false; owned[(int)c] |= 1 << i; }
            // a rider arrives in their own clothes (the OUTFIT tab then puts them in anyone's), and a set of clothes
            // comes in the colours it was last worn in
            if (c == Wardrobe.Cat.Rider) PutOn(Wardrobe.OwnOutfit(i));
            // Paul is a skier: picking him puts him on his skis (the RIDE tab still changes it)
            if (c == Wardrobe.Cat.Rider && i == Wardrobe.PaulRow && worn[(int)c] != i) ride = (int)RideKind.Skis;
            if (c == Wardrobe.Cat.Outfit) PutOn(i); else worn[(int)c] = i;
            // the graphic goes with the rider: each keeps their own; a plain colour picked under BOARDS takes it off
            int g = (int)Wardrobe.Cat.Graphic, who = worn[(int)Wardrobe.Cat.Rider];
            if (c == Wardrobe.Cat.Rider) worn[g] = GraphicFor(i);
            if (c == Wardrobe.Cat.Graphic && who < graphicBy.Length) graphicBy[who] = i;
            if (c == Wardrobe.Cat.Board) { worn[g] = 0; if (who < graphicBy.Length) graphicBy[who] = 0; }
            Save(); Changed?.Invoke();
            return true;
        }

        static void PutOn(int set)
        {
            int was = worn[(int)Wardrobe.Cat.Outfit];
            if (set == was || set < 0 || set >= kept.GetLength(0)) return;
            for (int k = 0; k < Dyes.Length; k++) { kept[was, k] = worn[(int)Dyes[k]]; worn[(int)Dyes[k]] = kept[set, k]; }
            worn[(int)Wardrobe.Cat.Outfit] = set;
        }

        /// <summary>What a set of clothes is worn with (the jacket, trousers or boots row), now or when it was last worn.</summary>
        public static int SetWorn(int set, Wardrobe.Cat c)
        {
            Load();
            int k = System.Array.IndexOf(Dyes, c);
            if (k < 0 || set < 0 || set >= kept.GetLength(0)) return 0;
            return set == worn[(int)Wardrobe.Cat.Outfit] ? worn[(int)c] : kept[set, k];
        }

        /// <summary>The closet's try-on: this set of clothes on an outfit, in the colours it was last worn in.</summary>
        public static void TryOutfit(int[] o, int set)
        {
            Load();
            if (o == null || set < 0 || set >= kept.GetLength(0)) return;
            bool on = set == worn[(int)Wardrobe.Cat.Outfit];
            for (int k = 0; k < Dyes.Length; k++) o[(int)Dyes[k]] = on ? worn[(int)Dyes[k]] : kept[set, k];
            o[(int)Wardrobe.Cat.Outfit] = set;
        }

        /// <summary>What the rider rides. Every ride is free and there from the start: it is a way to play, not a prize.</summary>
        public static RideKind Ride { get { Load(); return (RideKind)ride; } }

        public static void PickRide(RideKind k)
        {
            Load();
            ride = Mathf.Clamp((int)k, 0, Rides.Count - 1);
            envRide = -1;   // (picked by hand: SUMMIT_RIDE's is forgotten)
            // (camproll) a ride picked is the ride ridden: not the snow tube any more. (It stayed on: the toboggan picked
            // in the closet with the tube on was ridden as the tube, and no toboggan showed before the run)
            SetTube(false);
            Save(); Changed?.Invoke();
        }

        /// <summary>(camproll) The snow tube: a way of riding over the ride picked (Rider.Tube), the RIDE list's last row.</summary>
        public const string TubeKey = "summit_tube";
        public static bool Tube { get { Load(); return envRide >= 0 ? envTube : tubeHeld >= 0 ? tubeHeld == 1 : PlayerPrefs.GetInt(TubeKey, 0) == 1; } }
        static void SetTube(bool on)
        {
            if (DeviceTest.HoldSave(TubeKey + "=" + (on ? 1 : 0))) tubeHeld = on ? 1 : 0;
            else { tubeHeld = -1; PlayerPrefs.SetInt(TubeKey, on ? 1 : 0); }
        }
        /// <summary>The tube picked. The ride under it is the snowboard's: stepped to from the snowball (the RIDE button's
        /// last ride), the tube was put on over the ball, which drew the ball and rolled as one, and no tube showed.</summary>
        public static void PickTube()
        {
            Load();
            ride = (int)RideKind.Snowboard;
            envRide = -1;
            SetTube(true);
            Save(); Changed?.Invoke();
        }

        // ---------------------------------------------------------------- what the upgrades do (the hooks)

        /// <summary>Multiplier on the edge's grip (Rider.SideGrip: how much quicker the board answers the finger's push).</summary>
        public static float GripScale => 1f + 0.035f * Level(Up.Grip);   // ten levels, up to +35%
        /// <summary>Falls allowed in a run, given the base rule.</summary>
        public static int Falls(int baseFalls) => baseFalls + Level(Up.Helmet);
        /// <summary>Multiplier on how long power-ups last.</summary>
        public static float PowerUpTime => 1f + 0.1f * Level(Up.Fizz);   // ten levels, up to twice as long
        /// <summary>Extra metres between you and the avalanche at the start.</summary>
        public static float HeadStart => 6f * Level(Up.HeadStart);   // ten levels, up to 60 m

        static float grip0 = -1f;
        /// <summary>Set the rider's tuning from the upgrades (called as a run starts).</summary>
        public static void ApplyRider()
        {
            if (grip0 < 0f) grip0 = Rider.SideGrip;   // the stock value, once
            Rider.SideGrip = grip0 * GripScale;
        }

        // ---------------------------------------------------------------- what a run earns

        public const int ScoreKnee = 50000;
        public struct Reward { public int fromScore, fromDistance, fromTricks, fromFinish, fromMissions, tricks; public int Total => fromScore + fromDistance + fromTricks + fromFinish + fromMissions; }

        /// <summary>Points for a finished run. Mission rewards were paid as they completed; they are listed, not paid twice.</summary>
        public static Reward EndRun(int score, float metres, int tricks, bool finished, int missionPoints)
        {
            var r = new Reward
            {
                // (a fiftieth of the score, as ever, up to 50,000; a long combo can bank several times that in one go now, and
                // past it the camp pays a 250th, so one jackpot run is a good day and not the whole shop)
                fromScore = Mathf.Min(Mathf.Max(0, score), ScoreKnee) / 50 + Mathf.Max(0, score - ScoreKnee) / 250,
                fromDistance = Mathf.FloorToInt(Mathf.Max(0f, metres) / 50f),
                fromTricks = tricks * 4,
                fromFinish = finished ? 150 : 0,
                fromMissions = missionPoints,
                tricks = tricks,
            };
            Add(r.Total - missionPoints);
            return r;
        }

        /// <summary>Forget everything (test tools only).</summary>
        public static void ResetAll()
        {
            Load();
            points = lifetime = 0;
            for (int i = 0; i < levels.Length; i++) levels[i] = 0;
            ride = 0; envRide = -1; SetTube(false);
            for (int c = 0; c < Wardrobe.Count; c++) { worn[c] = 0; owned[c] = 1; }
            System.Array.Clear(kept, 0, kept.Length);
            System.Array.Clear(graphicBy, 0, graphicBy.Length);
            Save(); Changed?.Invoke();
        }

        /// <summary>Set the balance and levels directly (test tools only).</summary>
        public static void Grant(int pts, params Up[] owned)
        {
            Load();
            points = pts;
            foreach (var u in owned) levels[(int)u] = Mathf.Max(levels[(int)u], 1);
            Save(); Changed?.Invoke();
        }
    }

    /// <summary>
    /// The device checks' launch switches (rounds/round.sh and fps.sh start the phone app with them in its environment).
    /// SUMMIT_AUTOPLAY=1: the game plays itself, silent (SummitGame.Awake mutes the listener), and nothing it does is
    /// written to the player's save (NoSave): no best, points, mission progress, ride or outfit pick, the camp's talk,
    /// the clock or the tree look. Each write held back is logged as "SUMMIT NOSAVE ..." so a run shows what it would
    /// have changed. (A run's points, missions and so on still count in memory for the end screen; they are simply
    /// gone at the next launch.) SUMMIT_RIDE: Progress.EnvRide.
    /// </summary>
    public static class DeviceTest
    {
        public static readonly bool Autoplay = System.Environment.GetEnvironmentVariable("SUMMIT_AUTOPLAY") == "1";
        /// <summary>Nothing is written to PlayerPrefs (test tools may set it to try the guards).</summary>
        public static bool NoSave = Autoplay;
        /// <summary>True (and the write logged) when a save must be held back: `if (DeviceTest.HoldSave("what")) return;`.</summary>
        public static bool HoldSave(string what)
        {
            if (!NoSave) return false;
            Debug.LogFormat(LogType.Log, LogOption.NoStacktrace, null, "{0}", "SUMMIT NOSAVE " + what);
            return true;
        }
    }
}
