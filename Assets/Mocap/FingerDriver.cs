using System;
using UnityEngine;
using UnityEngine.XR;
using Unity.XR.PXR;

namespace PicoMocap
{
    // One nibble per hand: optical, controller estimate, or no input.
    sealed class FingerDriver
    {
        readonly Transform wrist;
        readonly Transform[,] joints = new Transform[5,5];
        readonly Quaternion[,] rest = new Quaternion[5,4];
        readonly Vector3[,] axes = new Vector3[5,4];
        readonly bool left;
        readonly Quaternion palmInWrist;
        readonly Vector3[] points = new Vector3[26];
        readonly bool[] tracked = new bool[26];
        HandJointLocations data;
        public int Source { get; private set; }
        public string Status => Source == 1 ? "Optical" : Source == 2 ? "Controller estimate" :
            Source == 3 ? "Optical + estimate" : Source == 5 ? "Partial optical" : "Off";

        public FingerDriver(Transform[] bones, bool left)
        {
            this.left = left;
            string suffix = left ? "_L" : "_R";
            wrist = Array.Find(bones, b => b.name == "Hand" + suffix);
            string[] fingers = { "Thumb", "Index", "Middle", "Ring", "Pinky" };
            for (int f = 0; f < 5; f++)
            {
                for (int j = 0; j < 5; j++)
                {
                    string name = fingers[f] + "Finger" + j + suffix;
                    joints[f,j] = Array.Find(bones, b => b.name == name);
                }
                for (int j = 0; j < 4; j++)
                {
                    var t = joints[f,j];
                    rest[f,j] = t.localRotation;
                    Vector3 toward = f == 0 ? wrist.root.TransformDirection(Vector3.back) : Vector3.down;
                    axes[f,j] = t.InverseTransformDirection(Vector3.Cross(joints[f,j+1].position - t.position, toward)).normalized;
                }
            }
            palmInWrist = Quaternion.Inverse(wrist.rotation) * Palm(wrist.position,
                joints[1,1].position, joints[2,1].position, joints[4,1].position);
        }

        static Quaternion Palm(Vector3 origin, Vector3 index, Vector3 middle, Vector3 little) =>
            Quaternion.LookRotation(middle - origin, index - little);

        bool ReadHand()
        {
            if (!PXR_HandTracking.GetJointLocations(left ? HandType.HandLeft : HandType.HandRight, ref data)
                || data.isActive == 0 || data.jointCount < 26 || data.jointLocations == null) return false;
            const HandLocationStatus mask = HandLocationStatus.PositionValid | HandLocationStatus.PositionTracked;
            for (int i = 1; i < 26; i++)
            {
                var joint = data.jointLocations[i];
                tracked[i] = (joint.locationStatus & mask) == mask;
                points[i] = joint.pose.Position.ToVector3();
            }
            return tracked[1] && tracked[7] && tracked[12] && tracked[22] &&
                Vector3.Cross(points[12]-points[1], points[7]-points[22]).sqrMagnitude > 1e-8f;
        }

        public void Apply()
        {
            var device = InputDevices.GetDeviceAtXRNode(left ? XRNode.LeftHand : XRNode.RightHand);
            bool triggerAvailable = device.TryGetFeatureValue(CommonUsages.trigger, out float trigger);
            bool gripAvailable = device.TryGetFeatureValue(CommonUsages.grip, out float grip);
            device.TryGetFeatureValue(PXR_Usages.triggerTouch, out bool index);
            device.TryGetFeatureValue(CommonUsages.primary2DAxisTouch, out bool stick);
            device.TryGetFeatureValue(CommonUsages.primaryTouch, out bool primary);
            device.TryGetFeatureValue(CommonUsages.secondaryTouch, out bool secondary);
            bool controller = triggerAvailable || gripAvailable;
            bool optical = ReadHand();
            Source = 0;
            var map = optical ? wrist.rotation * palmInWrist *
                Quaternion.Inverse(Palm(points[1], points[7], points[12], points[22])) : Quaternion.identity;
            for (int f = 0; f < 5; f++)
            {
                float curl = f == 0 ? (stick ? .55f : primary || secondary ? .85f : 0) :
                    f == 1 ? Mathf.Max(index ? .12f : 0, trigger) : grip;
                for (int j = 0; j < 4; j++)
                {
                    var t = joints[f,j];
                    t.localRotation = rest[f,j];
                    // PICO has only three thumb segments. Keep the extra base at rest.
                    if (optical && f == 0 && j == 0) continue;
                    int k = f * 5 + 1 + j;
                    if (optical && tracked[k] && tracked[k+1])
                    {
                        Source |= 1;
                        var direction = map * (points[k+1] - points[k]);
                        t.rotation = Quaternion.FromToRotation(joints[f,j+1].position - t.position, direction) * t.rotation;
                    }
                    else if (controller)
                    {
                        Source |= 2;
                        float degrees = j == 0 ? 6 : j == 2 ? 72 : 48;
                        t.localRotation *= Quaternion.AngleAxis(degrees * curl * (f == 0 ? .55f : 1), axes[f,j]);
                    }
                    else if (optical) Source |= 4;
                }
            }
        }
    }
}
