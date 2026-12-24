using UnityEngine;

namespace Summit
{
    /// <summary>
    /// The hands (hands): what closes the fingers round what they hold. The clips say how much a hand grips but only
    /// bend it half shut (they were made for mittens); a clip's grip is carried on here to a proper fist, so poles,
    /// handlebars, the paddle and the board's edge are held. Poses made outside the clips (the camp's mug, stick, phone)
    /// turn the palm and close the hand with Palm, Fist and Close.
    /// </summary>
    public partial class HeroRig
    {
        class Finger { public Transform t; public Quaternion bind, fist; public bool thumb; }
        readonly Finger[][] fingers = new Finger[2][];
        readonly Vector3[] alongL = new Vector3[2], palmL = new Vector3[2], thumbL = new Vector3[2];   // in the hand's frame: wrist to knuckles, out of the palm, toward the thumb
        const float ClipFist = 35f;    // deg: how far a clip's full grip bends the first joint (MakeHero.py)

        void FindFingers()
        {
            if (!Ok) return;
            for (int s = 0; s < 2; s++)
            {
                string sd = s == 0 ? "Left" : "Right";
                var names = new[] { "IndexProximal", "IndexIntermediate", "IndexDistal", "ThumbProximal", "ThumbIntermediate", "ThumbDistal" };
                var deg = new[] { 78f, 95f, 55f, 26f, 40f, 42f };
                var set = new Finger[6];
                bool all = Hand[s] != null;
                for (int i = 0; i < 6; i++) { if (!byName.TryGetValue(sd + names[i], out var t)) { all = false; break; } set[i] = new Finger { t = t, bind = MadeRotation(t), thumb = i >= 3 }; }
                if (!all) continue;
                // measured with the hand as it was made: the closet's rider is copied off one already standing in some pose
                var was = new Quaternion[6];
                for (int i = 0; i < 6; i++) { was[i] = set[i].t.localRotation; set[i].t.localRotation = set[i].bind; }
                Vector3 wr = Hand[s].position, f = (set[0].t.position - wr).normalized;
                Vector3 a = Vector3.ProjectOnPlane(set[5].t.position - wr, f).normalized, p = Vector3.Cross(f, a);
                if (s == 1) p = -p;   // (the palm's side: mirrored on the right hand)
                Vector3 td = (set[5].t.position - set[3].t.position).normalized, over = (p * 0.8f - a * 0.5f + f * 0.1f).normalized;
                for (int i = 0; i < 6; i++)
                {
                    Vector3 axis = set[i].thumb ? Vector3.Cross(td, over) : Vector3.Cross(f, p);
                    set[i].fist = Quaternion.AngleAxis(deg[i], Quaternion.Inverse(set[i].t.parent.rotation) * axis.normalized) * set[i].bind;
                }
                var inv = Quaternion.Inverse(Hand[s].rotation);
                for (int i = 0; i < 6; i++) set[i].t.localRotation = was[i];
                alongL[s] = inv * f; palmL[s] = inv * p; thumbL[s] = inv * a;
                fingers[s] = set;
            }
        }

        /// <summary>A bone's own turn in the pose the model was made in, out of its skin's bind poses (now, if no skin has it).</summary>
        static Quaternion MadeRotation(Transform t)
        {
            foreach (var smr in t.root.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if (smr.sharedMesh == null) continue;
                var bones = smr.bones; int b = System.Array.IndexOf(bones, t), p = System.Array.IndexOf(bones, t.parent);
                if (b < 0 || p < 0) continue;
                var made = smr.sharedMesh.bindposes;
                return (made[p] * made[b].inverse).rotation;
            }
            return t.localRotation;
        }

        /// <summary>After the clips: a hand they have gripping something closes all the way round it.</summary>
        void ClipGrip()
        {
            for (int s = 0; s < 2; s++)
            {
                if (fingers[s] == null) continue;
                float g = Quaternion.Angle(fingers[s][0].t.localRotation, fingers[s][0].bind) / ClipFist;
                Close(s, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.45f, 0.95f, g)));
            }
        }

        /// <summary>Close a hand (0 left, 1 right): 1 a fist round a pole, about 0.4 round a mug. The thumb by itself, if it's told.</summary>
        public void Close(int s, float k, float thumb = -1f)
        {
            if (!Ok || fingers[s] == null) return;
            foreach (var f in fingers[s])
            {
                float w = f.thumb && thumb >= 0f ? thumb : k;
                if (w <= 0.001f) continue;
                // (a set amount, never more on top of the last: someone whose clips rest a frame would end up in a fist)
                var to = Quaternion.Slerp(f.bind, f.fist, w);
                if (Quaternion.Angle(f.t.localRotation, f.bind) < Quaternion.Angle(to, f.bind)) f.t.localRotation = to;
            }
        }

        /// <summary>Turn a hand so the fingers point one way and the palm faces another (as nearly as it's square to them).</summary>
        public void Palm(int s, Vector3 along, Vector3 palm, float w = 1f)
        {
            if (!Ok || fingers[s] == null || w <= 0f) return;
            palm = Vector3.ProjectOnPlane(palm, along);
            if (along.sqrMagnitude < 1e-6f || palm.sqrMagnitude < 1e-6f) return;
            var to = Quaternion.LookRotation(along, palm) * Quaternion.Inverse(Quaternion.LookRotation(alongL[s], palmL[s]));
            Hand[s].rotation = Quaternion.Slerp(Hand[s].rotation, to, w);
            TwistForearm(s);
        }

        /// <summary>A fist round a bar that runs along `bar`, out past the thumb: the wrist bends to it no more than a wrist can.</summary>
        public void Fist(int s, Vector3 bar, float w = 1f)
        {
            if (!Ok || fingers[s] == null || w <= 0f) return;
            Vector3 arm = (Hand[s].position - LowerArm[s].position).normalized; bar.Normalize();
            Vector3 along = Vector3.ProjectOnPlane(arm, bar);
            if (along.sqrMagnitude < 1e-4f) along = Vector3.ProjectOnPlane(Vector3.down, bar);
            along = Vector3.RotateTowards(arm, along.normalized, 50f * Mathf.Deg2Rad, 0f);
            Vector3 thumb = Vector3.ProjectOnPlane(bar, along);
            if (thumb.sqrMagnitude < 1e-6f) return;
            // the palm is square to the fingers and the thumb, on the side this hand has it
            Vector3 palm = Vector3.Cross(along, thumb) * Mathf.Sign(Vector3.Dot(Vector3.Cross(alongL[s], thumbL[s]), palmL[s]));
            Palm(s, along, palm, w);
            Close(s, w);
        }

        /// <summary>Where a closed hand has hold of a bar: under the knuckles, against the palm.</summary>
        public Vector3 Held(int s)
        {
            if (!Ok || fingers[s] == null) return Hand[s] != null ? Hand[s].position : Vector3.zero;
            float scale = (fingers[s][0].t.position - Hand[s].position).magnitude / 0.095f;   // (measured: the file's bones have a scale of their own)
            return Hand[s].position + (Hand[s].rotation * alongL[s]) * (0.080f * scale) + (Hand[s].rotation * palmL[s]) * (0.030f * scale);
        }
    }
}
