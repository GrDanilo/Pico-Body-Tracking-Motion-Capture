using System;
using System.Collections;
using System.IO;
using BodyTrackingDemo;
using Unity.XR.PXR;
using UnityEngine;

namespace PicoMocap
{
    [DefaultExecutionOrder(10000)]
    public sealed class MocapRecorder : MonoBehaviour
    {
        BodyTrackerSampler sampler;
        Rig rig;
        Transform[] bones;
        FingerDriver left, right;
        PoseStream stream;
        double start, nextCheck, lastGood;
        bool connected, stopping;
        string path;
        int fps;
        public bool Ready { get; private set; }
        public bool Busy => path != null;
        public bool Recording => stream != null;
        public string Message { get; private set; } = "Ready";
        public double Elapsed { get; private set; }
        public string Hands => "L " + left.Status + "   R " + right.Status;
        byte Sources => (byte)(left.Source | right.Source << 4);
        public int TrackingFlags => Sources | (Ready ? 256 : 0);
        static double Now => Time.realtimeSinceStartupAsDouble;

        public void Setup(GameObject avatar, GameObject canvas)
        {
            sampler = avatar.GetComponent<BodyTrackerSampler>();
            bones = Skeleton(avatar.transform);
            rig = new Rig(bones);
            left = new FingerDriver(bones, true);
            right = new FingerDriver(bones, false);
            var menu = canvas.GetComponentInChildren<DancePadUIManager>(true);
            menu.gameObject.AddComponent<MocapPanel>().Build(this);
        }

        public static Transform[] Skeleton(Transform root)
        {
            var result = new System.Collections.Generic.List<Transform> { root };
            void Visit(Transform node)
            {
                if (node.name.StartsWith("FX_", StringComparison.Ordinal)) return;
                result.Add(node);
                foreach (Transform child in node) Visit(child);
            }
            Visit(root.Find("RIG"));
            return result.ToArray();
        }

        public void Begin(string title, int rate)
        {
            if (Busy) return;
            if (!Ready) { Message = "Body tracking unavailable"; return; }
            if (string.IsNullOrWhiteSpace(title)) { Message = "Enter an animation name"; return; }
            string name = System.Text.RegularExpressions.Regex.Replace(title.Trim(), @"[^\p{L}\p{N}_-]", "_");
            path = Path.Combine(Application.persistentDataPath, "PicoMocap",
                $"{name}_{DateTime.Now:yyyyMMdd_HHmmss_fff}_{Guid.NewGuid().ToString("N").Substring(0,6)}.pmocap");
            fps = rate;
            start = Now + 3;
            Elapsed = 0;
            Message = "Starting in 3";
        }

        public void Stop() => stopping = Busy;

        void LateUpdate()
        {
            if (Now >= nextCheck)
            {
                nextCheck = Now + .25;
                var state = new MotionTrackerConnectState();
                connected = PXR_MotionTracking.GetMotionTrackerConnectStateWithSN(ref state) == 0 &&
                    state.trackerSum >= 2;
                bool tracking = false;
                var body = new BodyTrackingState();
                if (PXR_MotionTracking.GetBodyTrackingState(ref tracking, ref body) == 0)
                    connected &= tracking && body.stateCode != BodyTrackingStatusCode.BT_INVALID;
            }
            Ready = connected && sampler.isActiveAndEnabled && sampler.LastPoseFrame == Time.frameCount;
            if (sampler.isActiveAndEnabled)
            {
                left.Apply();
                right.Apply();
            }
        }

        IEnumerator Start()
        {
            var end = new WaitForEndOfFrame();
            while (true)
            {
                yield return end;
                if (!Busy) continue;
                try { Tick(Now); }
                catch (Exception e) { Fail(e); }
            }
        }

        void Tick(double now)
        {
            if (stream == null)
            {
                if (stopping || !Ready)
                {
                    Finish(stopping ? "Cancelled" : "Body tracking unavailable");
                    return;
                }
                if (now < start)
                {
                    Message = "Starting in " + Math.Ceiling(start - now);
                    return;
                }
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                stream = new PoseStream(path, rig, fps);
                start = lastGood = now;
            }
            if (!connected || now - lastGood > .5)
            {
                Finish("Body tracking interrupted");
                return;
            }
            if (Ready)
            {
                lastGood = now;
                Elapsed = now - start;
                stream.Sample(bones, Elapsed, Sources);
                Message = "Recording";
            }
            else Message = "Waiting for body tracking";
            if (stopping) Finish("");
        }

        void Finish(string reason)
        {
            if (!Busy) return;
            try
            {
                Message = stream == null ? reason : reason + "  Saved " + stream.Finish();
                ResetState();
            }
            catch (Exception e) { Fail(e); }
        }

        void Fail(Exception error)
        {
            Debug.LogException(error);
            Message = "Recording failed: " + error.Message;
            try { stream?.Dispose(); } catch (Exception e) { Debug.LogException(e); }
            ResetState();
        }

        void ResetState()
        {
            path = null;
            stream = null;
            stopping = false;
        }

        void OnApplicationPause(bool paused) { if (paused) Finish("Paused"); }
        void OnDisable() => Finish("Stopped");
    }
}
