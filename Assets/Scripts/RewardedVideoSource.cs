using System;
using UnityEngine;

namespace SortStreak
{
    public abstract class RewardedVideoSource : MonoBehaviour
    {
        public abstract bool IsReady { get; }

        // Call completed once on the Unity main thread after the video closes.
        // Report true only after the advertising SDK grants the reward.
        public abstract void Show(Action<bool> completed);
    }
}
