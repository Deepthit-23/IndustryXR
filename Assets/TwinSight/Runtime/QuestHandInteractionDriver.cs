using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR.Hands;

namespace TwinSight
{
    public sealed class QuestHandInteractionDriver : MonoBehaviour
    {
        public Transform xrOrigin;
        public QuestVoiceInput voiceInput;
        public float pinchStartDistance = .04f;
        public float pinchReleaseDistance = .065f;
        public float reachRadius = .16f;
        public float pokeRadius = .028f;
        public float voiceGestureHoldSeconds = .6f;

        XRHandSubsystem hands;
        readonly List<XRHandSubsystem> handSubsystems = new List<XRHandSubsystem>();
        readonly Collider[] overlap = new Collider[32];
        HandInteractionBridge leftActive;
        HandInteractionBridge rightActive;
        HandInteractionBridge leftPoke;
        HandInteractionBridge rightPoke;
        bool leftPinching;
        bool rightPinching;
        bool voiceLatched;
        float voiceGestureStarted = -1f;
        Transform leftTipVisual;
        Transform rightTipVisual;

        public bool IsHandTracked(bool left)
        {
            return hands != null && hands.running && (left ? hands.leftHand : hands.rightHand).isTracked;
        }

        void Start()
        {
            SubsystemManager.GetSubsystems(handSubsystems);
            foreach (var subsystem in handSubsystems)
            {
                if (!subsystem.running) subsystem.Start();
                if (subsystem.running) { hands = subsystem; break; }
            }
            leftTipVisual = null;
            rightTipVisual = null;
        }

        void Update()
        {
            if (hands == null || !hands.running)
            {
                SubsystemManager.GetSubsystems(handSubsystems);
                foreach (var subsystem in handSubsystems) if (subsystem.running) { hands = subsystem; break; }
                if (hands == null) return;
            }

            bool voiceGesture = UpdateVoiceGesture(hands.leftHand);
            UpdatePoke(hands.leftHand, true);
            UpdatePoke(hands.rightHand, false);
            UpdateHand(hands.leftHand, true, voiceGesture);
            UpdateHand(hands.rightHand, false, false);
        }

        bool UpdateVoiceGesture(XRHand hand)
        {
            Vector3 thumb = Vector3.zero;
            Vector3 middle = Vector3.zero;
            bool tracked = JointWorld(hand, XRHandJointID.ThumbTip, out thumb) && JointWorld(hand, XRHandJointID.MiddleTip, out middle);
            bool touching = tracked && Vector3.Distance(thumb, middle) <= pinchStartDistance;
            if (!touching)
            {
                voiceGestureStarted = -1f;
                voiceLatched = false;
                return false;
            }
            if (voiceGestureStarted < 0f) voiceGestureStarted = Time.unscaledTime;
            if (!voiceLatched && Time.unscaledTime - voiceGestureStarted >= voiceGestureHoldSeconds)
            {
                voiceLatched = true;
                if (voiceInput) voiceInput.ToggleRecording();
            }
            return true;
        }

        void UpdateHand(XRHand hand, bool left, bool suppressGrab)
        {
            Vector3 thumb = Vector3.zero;
            Vector3 index = Vector3.zero;
            bool tracked = JointWorld(hand, XRHandJointID.ThumbTip, out thumb) && JointWorld(hand, XRHandJointID.IndexTip, out index);
            Transform visual = left ? leftTipVisual : rightTipVisual;
            if (visual)
            {
                visual.gameObject.SetActive(tracked);
                if (tracked) visual.position = index;
            }

            HandInteractionBridge active = left ? leftActive : rightActive;
            bool pinching = left ? leftPinching : rightPinching;
            float distance = tracked ? Vector3.Distance(thumb, index) : float.MaxValue;
            Vector3 point = tracked ? (thumb + index) * .5f : Vector3.zero;

            if (suppressGrab && active)
            {
                active.EndHandInteraction(point);
                active = null;
                pinching = false;
            }
            else if (!pinching && tracked && distance <= pinchStartDistance)
            {
                active = HandInteractionBridge.FindNearest(point, reachRadius, overlap, false);
                pinching = true;
                if (active) active.BeginHandInteraction(point);
            }
            else if (pinching && (!tracked || distance >= pinchReleaseDistance))
            {
                if (active) active.EndHandInteraction(point);
                active = null;
                pinching = false;
            }
            else if (pinching && active && tracked) active.UpdateHandInteraction(point);

            if (left) { leftActive = active; leftPinching = pinching; }
            else { rightActive = active; rightPinching = pinching; }
        }

        void UpdatePoke(XRHand hand, bool left)
        {
            Vector3 index = Vector3.zero;
            HandInteractionBridge previous = left ? leftPoke : rightPoke;
            HandInteractionBridge current = JointWorld(hand, XRHandJointID.IndexTip, out index) ? HandInteractionBridge.FindNearest(index, pokeRadius, overlap, true) : null;
            if (current != previous)
            {
                if (previous) previous.EndHandInteraction(index);
                if (current) current.BeginHandInteraction(index);
            }
            if (left) leftPoke = current; else rightPoke = current;
        }

        bool JointWorld(XRHand hand, XRHandJointID id, out Vector3 world)
        {
            world = Vector3.zero;
            if (!hand.isTracked) return false;
            Pose pose;
            if (!hand.GetJoint(id).TryGetPose(out pose)) return false;
            world = xrOrigin ? xrOrigin.TransformPoint(pose.position) : pose.position;
            return true;
        }

        Transform MakeTip(string name, Color color)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            go.name = name;
            go.transform.localScale = Vector3.one * .018f;
            Destroy(go.GetComponent<Collider>());
            var renderer = go.GetComponent<Renderer>();
            renderer.material.color = color;
            go.SetActive(false);
            return go.transform;
        }
    }
}
