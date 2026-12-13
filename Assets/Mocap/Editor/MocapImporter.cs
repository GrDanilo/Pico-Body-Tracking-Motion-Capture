using System;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace PicoMocap
{
    public sealed class MocapImporter : EditorWindow
    {
        GameObject target;
        string file;
        [MenuItem("Tools/Motion Capture/Import Recording")]
        static void Open() => GetWindow<MocapImporter>("Motion Capture");

        void OnGUI()
        {
            if (GUILayout.Button("Choose recording"))
                file = EditorUtility.OpenFilePanel("Motion Capture", "", "pmocap");
            GUILayout.Label(Path.GetFileName(file));
            target = (GameObject)EditorGUILayout.ObjectField("Target model",target,typeof(GameObject),true);
            EditorGUILayout.HelpBox(IsHuman(target) ? "Humanoid muscles and root motion" :
                "Generic model with matching RIG hierarchy", MessageType.Info);
            using (new EditorGUI.DisabledScope(!target || !File.Exists(file)))
            {
                if (!GUILayout.Button("Save Animation Clip")) return;
                var path = EditorUtility.SaveFilePanelInProject("Save clip",
                    Path.GetFileNameWithoutExtension(file), "anim", "Choose a destination");
                if (string.IsNullOrEmpty(path)) return;
                try
                {
                    var clip = Read(file, target);
                    AssetDatabase.CreateAsset(clip, AssetDatabase.GenerateUniqueAssetPath(path));
                    AssetDatabase.SaveAssets();
                    Selection.activeObject = clip;
                }
                catch (Exception e) { EditorUtility.DisplayDialog("Import failed",e.Message,"OK"); }
            }
        }

        static bool IsHuman(GameObject model)
        {
            var a = model ? model.GetComponent<Animator>() : null;
            return a && a.avatar && a.avatar.isHuman && a.avatar.isValid;
        }

        static string Muscle(string name)
        {
            // Animator uses e.g. LeftHand.Index.1 Stretched instead of Left Index 1 Stretched.
            var words = name.Split(' ');
            if (words.Length >= 3 && Array.IndexOf(new[]{"Thumb","Index","Middle","Ring","Little"},words[1]) >= 0)
                return words[0] + "Hand." + words[1] + "." + string.Join(" ",words,2,words.Length-2);
            return name;
        }

        public static AnimationClip Read(string file, GameObject target)
        {
            using var input = new BinaryReader(File.OpenRead(file));
            if (input.ReadInt32() != PoseStream.Magic) throw new InvalidDataException("Unknown recording format.");
            var rig = JsonUtility.FromJson<Rig>(input.ReadString());
            int count = rig.names.Length;
            if (count < 2 || count > 1024 || (rig.fps != 30 && rig.fps != 60))
                throw new InvalidDataException("Invalid skeleton or frame rate.");
            long bytes = input.BaseStream.Length - input.BaseStream.Position;
            int stride = count * 28 + 1;
            if (bytes < stride || bytes % stride != 0) throw new InvalidDataException("Incomplete recording.");
            int frames = checked((int)(bytes / stride));
            bool human = IsHuman(target);
            var paths = new string[count];
            paths[0] = "";
            for (int i = 1; i < count; i++)
            {
                int parent = rig.parents[i];
                if (parent < 0 || parent >= i) throw new InvalidDataException("Invalid hierarchy.");
                paths[i] = (parent == 0 ? "" : paths[parent] + "/") + rig.names[i];
                if (!human && !target.transform.Find(paths[i]))
                    throw new InvalidDataException("Missing bone: " + paths[i] + ". Select the model root or a Humanoid.");
            }
            using var source = human ? new HumanSource(rig) : null;
            int channels = human ? 7 + HumanTrait.MuscleCount : count * 7;
            var samples = new Pose[count];
            var values = new float[channels];
            var first = new float[channels];
            var tracks = new float[channels][];
            int sources = 0;
            for (int frame = 0; frame < frames; frame++)
            {
                sources |= input.ReadByte();
                for (int i = 0; i < count; i++)
                {
                    var p = new Vector3(input.ReadSingle(),input.ReadSingle(),input.ReadSingle());
                    var q = new Quaternion(input.ReadSingle(),input.ReadSingle(),input.ReadSingle(),input.ReadSingle());
                    if (!(p.sqrMagnitude < 1e10f) || !(Mathf.Abs(Quaternion.Dot(q,q)-1) < .01f))
                        throw new InvalidDataException("Invalid pose at frame " + frame);
                    samples[i] = new Pose(p,q);
                    if (human) continue;
                    for (int j = 0; j < 3; j++) values[i*7+j] = p[j];
                    for (int j = 0; j < 4; j++) values[i*7+3+j] = q[j];
                }
                source?.Convert(samples,values);
                for (int c = 0; c < channels; c++)
                {
                    if (frame == 0) first[c] = values[c];
                    if (tracks[c] == null && first[c] != values[c])
                    {
                        tracks[c] = new float[frames];
                        for (int j = 0; j < frame; j++) tracks[c][j] = first[c];
                    }
                    if (tracks[c] != null) tracks[c][frame] = values[c];
                }
            }

            var bindings = new EditorCurveBinding[channels];
            var curves = new AnimationCurve[channels];
            var muscles = HumanTrait.MuscleName;
            for (int c = 0; c < channels; c++)
            {
                int axis = c % 7;
                string suffix = "." + "xyzxyzw"[axis];
                string property = human ? c >= 7 ? Muscle(muscles[c-7]) : (axis < 3 ? "RootT" : "RootQ") + suffix
                    : (axis < 3 ? "m_LocalPosition" : "m_LocalRotation") + suffix;
                bindings[c] = EditorCurveBinding.FloatCurve(human ? "" : paths[c/7],
                    human ? typeof(Animator) : typeof(Transform), property);
                var track = tracks[c];
                if (track == null)
                {
                    curves[c] = AnimationCurve.Constant(0,(frames-1f)/rig.fps,first[c]);
                    continue;
                }
                var keys = new Keyframe[frames];
                for (int j = 0; j < frames; j++)
                {
                    float incoming = j == 0 ? 0 : (track[j]-track[j-1])*rig.fps;
                    float outgoing = j == frames-1 ? 0 : (track[j+1]-track[j])*rig.fps;
                    keys[j] = new Keyframe((float)j/rig.fps,track[j],incoming,outgoing);
                }
                curves[c] = new AnimationCurve(keys);
            }
            var clip = new AnimationClip { frameRate = rig.fps, name = Path.GetFileNameWithoutExtension(file) };
            AnimationUtility.SetEditorCurves(clip, bindings, curves);
            clip.EnsureQuaternionContinuity();
            Debug.Log($"Imported {frames} frames at {rig.fps} FPS. Hand source mask 0x{sources:X2}.");
            return clip;
        }
    }
}
