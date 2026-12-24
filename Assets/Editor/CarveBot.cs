using UnityEngine;
using Summit;

/// <summary>
/// The test tools' rider (steerfeel: the finger is an edge, and a held drag is a steady arc). It steers by the way it
/// wants to be going: toward the line at `rate` per second (no faster than `most` m/s sideways), with the line's own
/// swing down the hill fed in; the turn that brings the way the board goes round to that in a moment is asked of the
/// finger (Rider.ThrowFor), never harder than the edge holds unless the turn is far off (so the bots carve, and skid
/// only when a carve will not make it).
/// </summary>
public static class CarveBot
{
    /// <summary>s: the bot closes on the way it wants to be going in about this long.</summary>
    public static float Tau = 0.22f;
    /// <summary>The most of its speed the bot ever asks to have across the map (the old whole drag's share).</summary>
    public static float MostAcross = 0.65f;

    /// <summary>The finger that takes the board onto the line x = line(z) (looked at `ahead` m down the hill).</summary>
    public static float Onto(Rider r, System.Func<float, float> line, float rate = 1.5f, float most = 10f, float ahead = 0f)
    {
        Vector3 v = r.Velocity; float z = r.Z + ahead;
        float want = line(z), swing = (line(z + 1f) - want) * v.z;
        return ForSide(r, Mathf.Clamp((want - r.X) * rate, -most, most) + swing);
    }

    /// <summary>The finger for going sideways over the map at `side` m/s (+x): the way that is to be going, and the
    /// turn that brings the board round to it. In the air: the drift toward it.</summary>
    public static float ForSide(Rider r, float side)
    {
        Vector3 v = r.Velocity; float flat = Mathf.Sqrt(v.x * v.x + v.z * v.z);
        if (flat < 1f) return Mathf.Clamp(side / 6f, -1f, 1f);
        // (in the air the finger only drifts the flight, AirDrift at the whole drag: ask for the drift that closes on
        // the sideways speed wanted in about a second, no more)
        if (r.Airborne) return Mathf.Clamp((side - v.x) / Mathf.Max(1f, Rider.AirDrift) / Mathf.Clamp(Rider.TurnScale, 0.25f, 4f), -1f, 1f);
        // (the way that is to be going: `side` of its speed across the map, and never more than MostAcross of it, about
        // 40 degrees off straight down, however much is asked: a line that swings wider than that is followed late, not
        // by riding across the hill)
        float way = Mathf.Asin(Mathf.Clamp(side / flat, -MostAcross, MostAcross));
        return ForWay(r, way);
    }

    /// <summary>The finger that brings the way the board goes round to `way` (rad, as Rider.Heading).</summary>
    public static float ForWay(Rider r, float way, float tau = 0f)
    {
        float err = Mathf.DeltaAngle(r.TravelHeading * Mathf.Rad2Deg, way * Mathf.Rad2Deg) * Mathf.Deg2Rad;
        // (the nose is already ahead of the way the board goes by its slip: that much of the turn is on its way)
        float rate = (err - 0.6f * r.Slip) / (tau > 0f ? tau : Tau);
        // a carve if a carve will do it; the whole throw (a skid) only when the turn asked is well past what the edge holds
        float hold = r.TurnHold(r.Speed);
        return Mathf.Abs(rate) > 2.2f * hold ? r.ThrowFor(rate) : r.CarveFor(rate);
    }
}
