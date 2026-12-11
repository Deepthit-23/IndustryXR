using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR.Hands;

namespace TwinSight
{
    public sealed class QuestTrackedHandVisual : MonoBehaviour
    {
        static readonly XRHandJointID[] Joints =
        {
            XRHandJointID.Wrist, XRHandJointID.Palm,
            XRHandJointID.ThumbMetacarpal, XRHandJointID.ThumbProximal, XRHandJointID.ThumbDistal, XRHandJointID.ThumbTip,
            XRHandJointID.IndexMetacarpal, XRHandJointID.IndexProximal, XRHandJointID.IndexIntermediate, XRHandJointID.IndexDistal, XRHandJointID.IndexTip,
            XRHandJointID.MiddleMetacarpal, XRHandJointID.MiddleProximal, XRHandJointID.MiddleIntermediate, XRHandJointID.MiddleDistal, XRHandJointID.MiddleTip,
            XRHandJointID.RingMetacarpal, XRHandJointID.RingProximal, XRHandJointID.RingIntermediate, XRHandJointID.RingDistal, XRHandJointID.RingTip,
            XRHandJointID.LittleMetacarpal, XRHandJointID.LittleProximal, XRHandJointID.LittleIntermediate, XRHandJointID.LittleDistal, XRHandJointID.LittleTip
        };

        static readonly int[] Parents =
        {
            -1, 0, 0, 2, 3, 4, 1, 6, 7, 8, 9, 1, 11,
            12, 13, 14, 1, 16, 17, 18, 19, 1, 21, 22, 23, 24
        };

        public Transform xrOrigin;
        public QuestVoiceInput voiceInput;
        XRHandSubsystem subsystem;
        readonly List<XRHandSubsystem> subsystems = new List<XRHandSubsystem>();
        HandVisual left;
        HandVisual right;
        float startedAt;
        bool warningShown;

        sealed class HandVisual
        {
            public Transform root;
            public Transform[] joints;
            public Transform[] bones;
        }

        void Start()
        {
            startedAt = Time.unscaledTime;
            FindSubsystem();
            left = CreateVisual("Tracked Left Hand", new Color(.1f, .7f, 1f));
            right = CreateVisual("Tracked Right Hand", new Color(1f, .55f, .08f));
        }

        void Update()
        {
            if (subsystem == null || !subsystem.running) FindSubsystem();
            if (subsystem == null || !subsystem.running)
            {
                Show(left, false); Show(right, false); WarnIfNeeded(); return;
            }
            UpdateVisual(subsystem.leftHand, left);
            UpdateVisual(subsystem.rightHand, right);
            if (!subsystem.leftHand.isTracked && !subsystem.rightHand.isTracked) WarnIfNeeded();
        }

        void FindSubsystem()
        {
            subsystems.Clear();
            SubsystemManager.GetSubsystems(subsystems);
            foreach (var candidate in subsystems)
            {
                if (!candidate.running) candidate.Start();
                if (candidate.running) { subsystem = candidate; return; }
            }
        }

        void WarnIfNeeded()
        {
            if (warningShown || Time.unscaledTime - startedAt < 3f) return;
            warningShown = true;
            if (voiceInput && voiceInput.assistant)
                voiceInput.assistant.SetStatus("HANDS NOT TRACKED · USE CONTROLLERS, OR PUT THEM DOWN TO USE HANDS");
        }

        void UpdateVisual(XRHand hand, HandVisual visual)
        {
            Show(visual, hand.isTracked);
            if (!hand.isTracked) return;
            bool[] valid = new bool[Joints.Length];
            for (int i = 0; i < Joints.Length; i++)
            {
                Vector3 point;
                valid[i] = TryWorldPoint(hand, Joints[i], out point);
                visual.joints[i].gameObject.SetActive(valid[i]);
                if (valid[i]) visual.joints[i].position = point;
            }
            for (int i = 0; i < Parents.Length; i++)
            {
                int parent = Parents[i];
                if (parent < 0) continue;
                bool active = valid[i] && valid[parent];
                visual.bones[i].gameObject.SetActive(active);
                if (!active) continue;
                Vector3 from = visual.joints[parent].position;
                Vector3 to = visual.joints[i].position;
                Vector3 direction = to - from;
                if (direction.sqrMagnitude < .000001f) continue;
                visual.bones[i].position = (from + to) * .5f;
                visual.bones[i].rotation = Quaternion.FromToRotation(Vector3.up, direction.normalized);
                visual.bones[i].localScale = new Vector3(.0045f, direction.magnitude * .5f, .0045f);
            }
        }

        bool TryWorldPoint(XRHand hand, XRHandJointID jointId, out Vector3 point)
        {
            point = Vector3.zero;
            Pose pose;
            if (!hand.isTracked || !hand.GetJoint(jointId).TryGetPose(out pose)) return false;
            point = xrOrigin ? xrOrigin.TransformPoint(pose.position) : pose.position;
            return true;
        }

        static HandVisual CreateVisual(string name, Color color)
        {
            var visual = new HandVisual
            {
                root = new GameObject(name).transform,
                joints = new Transform[Joints.Length],
                bones = new Transform[Joints.Length]
            };
            var material = new Material(Shader.Find("Standard"));
            material.name = name + " Material";
            material.color = color;
            material.EnableKeyword("_EMISSION");
            material.SetColor("_EmissionColor", color * .18f);
            for (int i = 0; i < Joints.Length; i++)
            {
                var joint = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                joint.name = Joints[i].ToString();
                joint.transform.SetParent(visual.root, true);
                joint.transform.localScale = Vector3.one * ((i < 2) ? .022f : .016f);
                DisableCollider(joint);
                joint.GetComponent<Renderer>().sharedMaterial = material;
                visual.joints[i] = joint.transform;
                if (Parents[i] < 0) continue;
                var bone = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                bone.name = Joints[i] + " Bone";
                bone.transform.SetParent(visual.root, true);
                DisableCollider(bone);
                bone.GetComponent<Renderer>().sharedMaterial = material;
                visual.bones[i] = bone.transform;
            }
            visual.root.gameObject.SetActive(false);
            return visual;
        }

        static void DisableCollider(GameObject value)
        {
            var collider = value.GetComponent<Collider>();
            if (!collider) return;
            collider.enabled = false;
            Destroy(collider);
        }

        static void Show(HandVisual visual, bool active)
        {
            if (visual != null && visual.root && visual.root.gameObject.activeSelf != active)
                visual.root.gameObject.SetActive(active);
        }
    }
}
