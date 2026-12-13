using System.Collections.Generic;
using UnityEngine;

namespace DominoSmash.Tests
{
    /// <summary>
    /// Records the cannonball's first contacts and the physics step they happened on. Every collider the physics engine
    /// reports during the first contact step and the step after is kept: the order of its reports within a step says
    /// nothing about which collider the ball touched first, and a pass within the contact offset of one part can be
    /// reported a step before the ball lands on the next.
    /// </summary>
    public sealed class ContactProbe : MonoBehaviour
    {
        /// <summary>Steps completed so far (counted by the test after every step).</summary>
        public int Steps;

        public bool HasContact;

        /// <summary>The step of the first contact (1 = the first step after firing).</summary>
        public int Step;

        /// <summary>Every collider reported during the first contact step and the next one, in report order.</summary>
        public readonly List<Collider> Colliders = new List<Collider>();

        /// <summary>The first contact point the engine reported for each of <see cref="Colliders"/>.</summary>
        public readonly List<Vector3> Points = new List<Vector3>();

        /// <summary>The step each of <see cref="Colliders"/> was reported on.</summary>
        public readonly List<int> ReportSteps = new List<int>();

        private void OnCollisionEnter(Collision collision)
        {
            // Collision callbacks arrive during the step, before the test counts it.
            int step = Steps + 1;
            if (HasContact && step > Step + 1) return;
            if (!HasContact)
            {
                HasContact = true;
                Step = step;
            }

            Colliders.Add(collision.collider);
            Points.Add(collision.contactCount > 0 ? collision.GetContact(0).point : collision.transform.position);
            ReportSteps.Add(step);
        }
    }
}
