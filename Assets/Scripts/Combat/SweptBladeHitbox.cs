using UnityEngine;

namespace Colosseum.Combat
{
    public enum HurtboxZone
    {
        None,
        Torso,
        LegsAnkles,
        HeadWeakSpot
    }

    public class SweptBladeHitbox : MonoBehaviour
    {
        [SerializeField] private Transform bladeBase;
        [SerializeField] private Transform bladeTip;
        [SerializeField] private float bladeRadius = 0.28f;

        private readonly Vector3[] _prevPts = new Vector3[5];
        private readonly Vector3[] _curPts = new Vector3[5];
        private bool _hasPrev;

        public Transform BladeBase => bladeBase;
        public Transform BladeTip => bladeTip;

        public void Configure(Transform baseAnchor, Transform tipAnchor, float radius = 0.28f)
        {
            bladeBase = baseAnchor;
            bladeTip = tipAnchor;
            bladeRadius = radius;
        }

        public void BeginSwing()
        {
            _hasPrev = false;
            CaptureCurrentPoints(_prevPts);
            _hasPrev = bladeBase != null && bladeTip != null;
        }

        private void CaptureCurrentPoints(Vector3[] dst)
        {
            if (bladeBase == null || bladeTip == null) return;
            Vector3 a = bladeBase.position;
            Vector3 b = bladeTip.position;
            dst[0] = a;
            dst[1] = Vector3.Lerp(a, b, 0.25f);
            dst[2] = Vector3.Lerp(a, b, 0.50f);
            dst[3] = Vector3.Lerp(a, b, 0.75f);
            dst[4] = b;
        }

        /// <summary>
        /// Evaluates swept 3D blade intersection against anatomical hurtbox capsules (Torso/Head + Left Leg + Right Leg)
        /// and returns the exact 3D surface wound/clash point plus directional cut vector.
        /// </summary>
        public bool CheckSweptHurtbox(
            Animator targetAnim,
            Vector3 targetFeetPos,
            float fallbackHeight,
            float torsoRadius,
            out Vector3 contactWorldPos,
            out Vector3 cutDirection)
        {
            return CheckSweptHurtboxZone(targetAnim, targetFeetPos, fallbackHeight, torsoRadius, out contactWorldPos, out cutDirection, out _);
        }

        public bool CheckSweptHurtboxZone(
            Animator targetAnim,
            Vector3 targetFeetPos,
            float fallbackHeight,
            float torsoRadius,
            out Vector3 contactWorldPos,
            out Vector3 cutDirection,
            out HurtboxZone hitZone)
        {
            contactWorldPos = targetFeetPos + Vector3.up * (fallbackHeight * 0.55f);
            cutDirection = transform.forward;
            hitZone = HurtboxZone.None;
            if (bladeBase == null || bladeTip == null) return false;

            CaptureCurrentPoints(_curPts);
            if (!_hasPrev)
            {
                for (int i = 0; i < 5; i++) _prevPts[i] = _curPts[i];
                _hasPrev = true;
            }

            Vector3 tipDelta = _curPts[4] - _prevPts[4];
            cutDirection = tipDelta.sqrMagnitude > 0.0004f
                ? tipDelta.normalized
                : (_curPts[4] - _curPts[0]).normalized;

            Vector3 cTorsoA = targetFeetPos + Vector3.up * (fallbackHeight * 0.30f);
            Vector3 cTorsoB = targetFeetPos + Vector3.up * (fallbackHeight * 0.78f);
            float rTorso = torsoRadius;

            bool hasHead = false;
            Vector3 cHeadA = Vector3.zero, cHeadB = Vector3.zero;
            float rHead = torsoRadius * 0.72f;

            bool hasLimbs = false;
            Vector3 cLegLA = Vector3.zero, cLegLB = Vector3.zero;
            Vector3 cLegRA = Vector3.zero, cLegRB = Vector3.zero;
            float rLimb = torsoRadius * 0.68f;

            if (targetAnim != null && targetAnim.isHuman)
            {
                Transform hips = targetAnim.GetBoneTransform(HumanBodyBones.Hips);
                Transform neck = targetAnim.GetBoneTransform(HumanBodyBones.Neck);
                Transform head = targetAnim.GetBoneTransform(HumanBodyBones.Head);
                Transform lUpLeg = targetAnim.GetBoneTransform(HumanBodyBones.LeftUpperLeg);
                Transform lFoot = targetAnim.GetBoneTransform(HumanBodyBones.LeftFoot);
                Transform rUpLeg = targetAnim.GetBoneTransform(HumanBodyBones.RightUpperLeg);
                Transform rFoot = targetAnim.GetBoneTransform(HumanBodyBones.RightFoot);

                if (hips != null && head != null)
                {
                    cTorsoA = hips.position;
                    cTorsoB = neck != null ? neck.position : Vector3.Lerp(hips.position, head.position, 0.82f);
                    hasHead = true;
                    cHeadA = head.position;
                    cHeadB = head.position + Vector3.up * (fallbackHeight * 0.09f);
                }
                if (lUpLeg != null && lFoot != null && rUpLeg != null && rFoot != null)
                {
                    hasLimbs = true;
                    cLegLA = lFoot.position; cLegLB = lUpLeg.position;
                    cLegRA = rFoot.position; cLegRB = rUpLeg.position;
                }
            }

            bool hit = false;
            float bestDistSq = float.MaxValue;
            Vector3 bestContact = contactWorldPos;

            // Prioritize Head Weak-Spot slightly when blade clips head/horns cleanly!
            if (hasHead && TestSweptAgainstCapsule(cHeadA, cHeadB, rHead, out float dHead, out Vector3 ptHead))
            {
                hit = true;
                bestDistSq = dHead * 0.75f;
                bestContact = ptHead;
                hitZone = HurtboxZone.HeadWeakSpot;
            }

            if (TestSweptAgainstCapsule(cTorsoA, cTorsoB, rTorso, out float dTorso, out Vector3 ptTorso) && (!hit || dTorso < bestDistSq))
            {
                hit = true;
                bestDistSq = dTorso;
                bestContact = ptTorso;
                hitZone = HurtboxZone.Torso;
            }

            if (hasLimbs)
            {
                if (TestSweptAgainstCapsule(cLegLA, cLegLB, rLimb, out float d1, out Vector3 pt1) && (!hit || d1 < bestDistSq))
                {
                    hit = true;
                    bestDistSq = d1;
                    bestContact = pt1;
                    hitZone = HurtboxZone.LegsAnkles;
                }
                if (TestSweptAgainstCapsule(cLegRA, cLegRB, rLimb, out float d2, out Vector3 pt2) && (!hit || d2 < bestDistSq))
                {
                    hit = true;
                    bestDistSq = d2;
                    bestContact = pt2;
                    hitZone = HurtboxZone.LegsAnkles;
                }
            }

            for (int i = 0; i < 5; i++) _prevPts[i] = _curPts[i];

            if (hit)
                contactWorldPos = bestContact;
            return hit;
        }

        public bool CheckBladeClash(SweptBladeHitbox other, float clashRadius, out Vector3 clashPoint)
        {
            clashPoint = transform.position;
            if (other == null || bladeBase == null || bladeTip == null || other.bladeBase == null || other.bladeTip == null)
                return false;

            float dSq = SegmentToSegmentClosest(bladeBase.position, bladeTip.position, other.bladeBase.position, other.bladeTip.position, out Vector3 c1, out Vector3 c2);
            if (dSq <= clashRadius * clashRadius)
            {
                clashPoint = (c1 + c2) * 0.5f;
                return true;
            }
            return false;
        }

        public bool CheckSweptHit(Vector3 targetFeetPos, float targetHeight, float targetBodyRadius, out Vector3 hitWorldPos)
        {
            return CheckSweptHurtbox(null, targetFeetPos, targetHeight, targetBodyRadius, out hitWorldPos, out _);
        }

        private bool TestSweptAgainstCapsule(Vector3 capA, Vector3 capB, float capRadius, out float bestSq, out Vector3 surfacePt)
        {
            float thresh = bladeRadius + capRadius;
            float threshSq = thresh * thresh;
            bestSq = float.MaxValue;
            surfacePt = (capA + capB) * 0.5f;
            bool hit = false;

            for (int i = 0; i < 5; i++)
            {
                float dSq = SegmentToSegmentClosest(_prevPts[i], _curPts[i], capA, capB, out Vector3 onBlade, out Vector3 onCap);
                if (dSq <= threshSq && dSq < bestSq)
                {
                    bestSq = dSq;
                    Vector3 toBlade = onBlade - onCap;
                    surfacePt = toBlade.sqrMagnitude > 0.0001f ? onCap + toBlade.normalized * Mathf.Min(capRadius, toBlade.magnitude) : onBlade;
                    hit = true;
                }
            }

            float edgeSq = SegmentToSegmentClosest(_curPts[0], _curPts[4], capA, capB, out Vector3 edgeOnBlade, out Vector3 edgeOnCap);
            if (edgeSq <= threshSq && edgeSq < bestSq)
            {
                bestSq = edgeSq;
                Vector3 toBlade = edgeOnBlade - edgeOnCap;
                surfacePt = toBlade.sqrMagnitude > 0.0001f ? edgeOnCap + toBlade.normalized * Mathf.Min(capRadius, toBlade.magnitude) : edgeOnBlade;
                hit = true;
            }

            return hit;
        }

        private static float SegmentToSegmentClosest(Vector3 p1, Vector3 q1, Vector3 p2, Vector3 q2, out Vector3 c1, out Vector3 c2)
        {
            Vector3 d1 = q1 - p1;
            Vector3 d2 = q2 - p2;
            Vector3 r = p1 - p2;
            float a = Vector3.Dot(d1, d1);
            float e = Vector3.Dot(d2, d2);
            float f = Vector3.Dot(d2, r);

            float s, t;
            if (a <= 1e-6f && e <= 1e-6f)
            {
                c1 = p1; c2 = p2;
                return (p1 - p2).sqrMagnitude;
            }
            if (a <= 1e-6f)
            {
                s = 0f;
                t = Mathf.Clamp01(f / e);
            }
            else
            {
                float c = Vector3.Dot(d1, r);
                if (e <= 1e-6f)
                {
                    t = 0f;
                    s = Mathf.Clamp01(-c / a);
                }
                else
                {
                    float b = Vector3.Dot(d1, d2);
                    float denom = a * e - b * b;
                    s = denom != 0f ? Mathf.Clamp01((b * f - c * e) / denom) : 0f;
                    t = (b * s + f) / e;
                    if (t < 0f)
                    {
                        t = 0f;
                        s = Mathf.Clamp01(-c / a);
                    }
                    else if (t > 1f)
                    {
                        t = 1f;
                        s = Mathf.Clamp01((b - c) / a);
                    }
                }
            }

            c1 = p1 + d1 * s;
            c2 = p2 + d2 * t;
            return (c1 - c2).sqrMagnitude;
        }
    }
}
