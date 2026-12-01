using System;
using UnityEngine;

namespace OpenSekai.Shared.UI
{
    /// <summary>
    /// The playback-rate mark in the live's lower right corner (「2x」), shown while a live does not play at 1x:
    /// practice, clips and 段位 songs at a rate. The library-styled mark lives in the App assembly, which
    /// registers its factory at startup; without one the live shows none.
    /// </summary>
    public static class LiveRateBadges
    {
        /// <summary>Builds the mark under the parent: the rate to show each frame, and whether the judgement windows follow it.</summary>
        public static Action<Transform, Func<double>, bool> Factory { get; set; }

        public static void Create(Transform parent, Func<double> rate, bool judgmentFollows)
        {
            if (Factory == null) return;
            try
            {
                Factory(parent, rate, judgmentFollows);
            }
            catch (Exception exception)
            {
                Debug.LogException(exception);
            }
        }
    }
}
