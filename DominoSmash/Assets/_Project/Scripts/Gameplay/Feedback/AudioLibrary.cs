using System;
using DominoSmash.Physics;
using UnityEngine;

namespace DominoSmash.Gameplay
{
    /// <summary>All game audio clips. Generated offline by the editor's procedural synthesiser (original sounds).</summary>
    [CreateAssetMenu(menuName = "Domino Smash/Audio Library", fileName = "AudioLibrary")]
    public sealed class AudioLibrary : ScriptableObject
    {
        public AudioClip[] Wood = Array.Empty<AudioClip>();
        public AudioClip[] Glass = Array.Empty<AudioClip>();
        public AudioClip[] Ceramic = Array.Empty<AudioClip>();
        public AudioClip[] Stone = Array.Empty<AudioClip>();
        public AudioClip[] Metal = Array.Empty<AudioClip>();
        public AudioClip[] Crystal = Array.Empty<AudioClip>();
        public AudioClip[] Ice = Array.Empty<AudioClip>();
        public AudioClip[] Rubber = Array.Empty<AudioClip>();
        public AudioClip[] Shatter = Array.Empty<AudioClip>();
        public AudioClip Cannon;
        public AudioClip Whoosh;
        public AudioClip Pop;
        public AudioClip Spring;
        public AudioClip Plate;
        public AudioClip RopeSnap;
        public AudioClip Creak;
        public AudioClip Chime;
        public AudioClip Star;
        public AudioClip Victory;
        public AudioClip Failure;
        public AudioClip Tap;
        public AudioClip Back;
        public AudioClip Coin;
        public AudioClip Unlock;
        public AudioClip[] Music = Array.Empty<AudioClip>();

        public AudioClip[] ForImpact(ImpactSound sound)
        {
            switch (sound)
            {
                case ImpactSound.Wood: return Wood;
                case ImpactSound.Glass: return Glass;
                case ImpactSound.Ceramic: return Ceramic;
                case ImpactSound.Stone: return Stone;
                case ImpactSound.Metal: return Metal;
                case ImpactSound.Crystal: return Crystal;
                case ImpactSound.Ice: return Ice;
                case ImpactSound.Rubber: return Rubber;
                default: return Array.Empty<AudioClip>();
            }
        }
    }
}
