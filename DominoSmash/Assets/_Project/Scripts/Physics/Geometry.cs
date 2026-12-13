using UnityEngine;

namespace DominoSmash.Physics
{
    public static class Geometry
    {
        /// <summary>Squared distance between segments [p1,q1] and [p2,q2] (Ericson, Real-Time Collision Detection 5.1.9).</summary>
        public static float SegmentSegmentDistanceSq(Vector3 p1, Vector3 q1, Vector3 p2, Vector3 q2)
        {
            Vector3 d1 = q1 - p1;
            Vector3 d2 = q2 - p2;
            Vector3 r = p1 - p2;
            float a = Vector3.Dot(d1, d1);
            float e = Vector3.Dot(d2, d2);
            float f = Vector3.Dot(d2, r);
            float s;
            float t;
            const float eps = 1e-8f;
            if (a <= eps && e <= eps) return r.sqrMagnitude;
            if (a <= eps)
            {
                s = 0f;
                t = Mathf.Clamp01(f / e);
            }
            else
            {
                float c = Vector3.Dot(d1, r);
                if (e <= eps)
                {
                    t = 0f;
                    s = Mathf.Clamp01(-c / a);
                }
                else
                {
                    float b = Vector3.Dot(d1, d2);
                    float denom = a * e - b * b;
                    s = denom > eps ? Mathf.Clamp01((b * f - c * e) / denom) : 0f;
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

            Vector3 c1 = p1 + d1 * s;
            Vector3 c2 = p2 + d2 * t;
            return (c1 - c2).sqrMagnitude;
        }

        /// <summary>Orients a unit-height Y-axis cylinder transform so it spans from <paramref name="a"/> to <paramref name="b"/>.</summary>
        public static void Span(Transform t, Vector3 a, Vector3 b, float thickness = 1f)
        {
            Vector3 d = b - a;
            float length = d.magnitude;
            t.position = (a + b) * 0.5f;
            t.rotation = length > 1e-5f ? Quaternion.FromToRotation(Vector3.up, d / length) : Quaternion.identity;
            t.localScale = new Vector3(thickness, Mathf.Max(0.001f, length), thickness);
        }
    }
}
