using System;
using System.Collections.Generic;
using UnityEngine;

namespace PicoMocap
{
    // Reconstruct the demo T-pose without requiring the original FBX or PICO package.
    sealed class HumanSource : IDisposable
    {
        readonly Transform[] bones;
        readonly Avatar avatar;
        internal Avatar Avatar => avatar;
        readonly HumanPoseHandler handler;
        readonly float humanScale;
        HumanPose pose;
        Quaternion previous = Quaternion.identity;

        public HumanSource(Rig rig)
        {
            bones = new Transform[rig.names.Length];
            try
            {
                var skeleton = new SkeletonBone[bones.Length];
                for (int i = 0; i < bones.Length; i++)
                {
                    var t = bones[i] = new GameObject(rig.names[i]).transform;
                    if (i > 0) t.SetParent(bones[rig.parents[i]], false);
                    t.SetLocalPositionAndRotation(rig.positions[i], rig.rotations[i]);
                    t.localScale = rig.scales[i];
                    skeleton[i] = new SkeletonBone { name = t.name, position = t.localPosition,
                        rotation = t.localRotation, scale = t.localScale };
                }
                var human = new List<HumanBone>();
                void Map(string id, string name)
                {
                    var bone = (HumanBodyBones)Enum.Parse(typeof(HumanBodyBones), id);
                    human.Add(new HumanBone { boneName = name, humanName = HumanTrait.BoneName[(int)bone],
                        limit = new HumanLimit { useDefaultValues = true } });
                }
                Map("Hips","Hips");
                Map("Spine","Spine1");
                Map("Chest","Spine2");
                Map("UpperChest","Chest");
                Map("Neck","Neck");
                Map("Head","Head");
                foreach (string side in new[] { "Left", "Right" })
                {
                    string suffix = "_" + side[0];
                    Map(side+"UpperLeg","UpLeg"+suffix);
                    Map(side+"LowerLeg","Leg"+suffix);
                    Map(side+"Foot","Foot"+suffix);
                    Map(side+"Toes","Toes"+suffix);
                    Map(side+"Shoulder","Shoulder"+suffix);
                    Map(side+"UpperArm","Arm"+suffix);
                    Map(side+"LowerArm","ForeArm"+suffix);
                    Map(side+"Hand","Hand"+suffix);
                    foreach (string finger in new[] { "Thumb","Index","Middle","Ring","Little" })
                    {
                        string prefix = (finger == "Little" ? "Pinky" : finger) + "Finger";
                        Map(side+finger+"Proximal",prefix+"1"+suffix);
                        Map(side+finger+"Intermediate",prefix+"2"+suffix);
                        Map(side+finger+"Distal",prefix+"3"+suffix);
                    }
                }
                avatar = AvatarBuilder.BuildHumanAvatar(bones[0].gameObject, new HumanDescription {
                    skeleton = skeleton, human = human.ToArray(), upperArmTwist = .5f, lowerArmTwist = .5f,
                    upperLegTwist = .5f, lowerLegTwist = .5f, armStretch = .05f, legStretch = .05f
                });
                if (!avatar || !avatar.isValid || !avatar.isHuman)
                    throw new InvalidOperationException("Failed to reconstruct the source Humanoid.");
                var animator = bones[0].gameObject.AddComponent<Animator>();
                animator.avatar = avatar;
                humanScale = animator.humanScale;
                handler = new HumanPoseHandler(avatar, bones[0]);
            }
            catch { Dispose(); throw; }
        }

        public void Convert(Pose[] sample, float[] values)
        {
            for (int i = 1; i < bones.Length; i++)
                bones[i].SetLocalPositionAndRotation(sample[i].position, sample[i].rotation);
            handler.GetHumanPose(ref pose);
            var position = sample[0].position / humanScale + sample[0].rotation * pose.bodyPosition;
            var rotation = sample[0].rotation * pose.bodyRotation;
            if (Quaternion.Dot(rotation, previous) < 0)
                rotation = new Quaternion(-rotation.x,-rotation.y,-rotation.z,-rotation.w);
            previous = rotation;
            for (int i = 0; i < 3; i++) values[i] = position[i];
            for (int i = 0; i < 4; i++) values[3+i] = rotation[i];
            pose.muscles.CopyTo(values, 7);
        }

        public void Dispose()
        {
            handler?.Dispose();
            if (avatar) UnityEngine.Object.DestroyImmediate(avatar);
            if (bones[0]) UnityEngine.Object.DestroyImmediate(bones[0].gameObject);
        }
    }
}
