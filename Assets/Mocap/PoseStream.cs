using System;
using System.IO;
using UnityEngine;

namespace PicoMocap
{
    [Serializable]
    public class Rig
    {
        public int fps;
        public string[] names;
        public int[] parents;
        public Vector3[] positions, scales;
        public Quaternion[] rotations;

        public Rig(Transform[] bones)
        {
            int n = bones.Length;
            names = new string[n];
            parents = new int[n];
            positions = new Vector3[n];
            scales = new Vector3[n];
            rotations = new Quaternion[n];
            for (int i = 0; i < n; i++)
            {
                var t = bones[i];
                names[i] = t.name;
                parents[i] = Array.IndexOf(bones, t.parent);
                positions[i] = i == 0 ? Vector3.zero : t.localPosition;
                rotations[i] = i == 0 ? Quaternion.identity : t.localRotation;
                scales[i] = t.localScale;
            }
        }
    }

    // Header followed by fixed-size frames: source flags, then xyz + xyzw per node.
    public sealed class PoseStream : IDisposable
    {
        public const int Magic = 0x31434D50;
        readonly BinaryWriter output;
        readonly int fps;
        readonly string path;
        Pose[] last, current;
        double previous;
        int frame;
        byte lastSources;

        public PoseStream(string path, Rig rig, int rate)
        {
            this.path = path;
            rig.fps = fps = rate;
            last = new Pose[rig.names.Length];
            current = new Pose[last.Length];
            output = new BinaryWriter(new FileStream(path + ".part", FileMode.CreateNew,
                FileAccess.Write, FileShare.None, 65536));
            try
            {
                output.Write(Magic);
                output.Write(JsonUtility.ToJson(rig));
            }
            catch { Dispose(); throw; }
        }

        public void Sample(Transform[] bones, double time, byte sources)
        {
            for (int i = 0; i < bones.Length; i++)
            {
                var t = bones[i];
                current[i] = i == 0 ? new Pose(t.position, t.rotation) :
                    new Pose(t.localPosition, t.localRotation);
                var p = current[i];
                if (!(p.position.sqrMagnitude < 1e10f) || !(Quaternion.Dot(p.rotation,p.rotation) > .9f))
                    throw new InvalidDataException("Invalid pose at " + t.name);
                if (frame == 0) last[i] = p;
                else if (Quaternion.Dot(last[i].rotation, p.rotation) < 0)
                {
                    var q = p.rotation;
                    current[i].rotation = new Quaternion(-q.x,-q.y,-q.z,-q.w);
                }
            }

            while ((double)frame / fps <= time)
            {
                float u = time > previous ? (float)((frame / (double)fps - previous) / (time - previous)) : 1;
                output.Write(u >= 1 ? sources : (byte)(sources | lastSources));
                for (int i = 0; i < bones.Length; i++)
                {
                    var p = Vector3.Lerp(last[i].position, current[i].position, u);
                    var q = Quaternion.Slerp(last[i].rotation, current[i].rotation, u);
                    output.Write(p.x); output.Write(p.y); output.Write(p.z);
                    output.Write(q.x); output.Write(q.y); output.Write(q.z); output.Write(q.w);
                }
                frame++;
            }
            (last, current) = (current, last);
            previous = time;
            lastSources = sources;
        }

        public string Finish()
        {
            Dispose();
            File.Move(path + ".part", path);
            return Path.GetFileName(path);
        }

        public void Dispose() => output.Dispose();
    }
}
