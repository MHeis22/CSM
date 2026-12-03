using CSM.API;
using CSM.Commands;
using CSM.Commands.Data.Internal;
using UnityEngine;

namespace CSM.Helpers
{
    /// <summary>
    ///     This class takes care of slowing the game down if another player's game runs too slow.
    ///     This happens by keeping track of dropped frames on the slower client and also
    ///     dropping them on the other clients.
    /// </summary>
    public static class SlowdownHelper
    {
        private static int _locallyDroppedFrames = 0;
        private static readonly object _localDropLock = new object();

        private static int _framesToDrop = 0;
        private static readonly object _toDropLock = new object();
        private static int _dropInterval;
        private static int _curTickInc = 0;

        // Frames this machine dropped itself in the last reporting window. Frames another
        // player dropped are only dropped here as far as they exceed these, otherwise both
        // machines would lose the same lag twice.
        private static int _recentLocalDrops = 0;

        // Minimum number of ticks between two forced drops. Dropping every tick
        // (interval 0) froze the game completely until the queue was drained.
        private const int MinDropInterval = 2;
        
        /// <summary>
        ///     Called by the TickLoopHandler when a frame was dropped.
        ///     Increases the queued dropped frame count that will later be sent to other clients.
        /// </summary>
        public static void FrameDropped()
        {
            lock (_localDropLock)
            {
                _locallyDroppedFrames++;
            }
        }

        /// <summary>
        ///     Send queued dropped frame count to other clients.
        /// </summary>
        public static void SendDroppedFrames()
        {
            int dropped;
            lock (_localDropLock)
            {
                dropped = _locallyDroppedFrames;
                _locallyDroppedFrames = 0;
            }

            lock (_toDropLock)
            {
                _recentLocalDrops = dropped;
            }

            if (dropped > 0)
            {
                Log.Debug($"{dropped} dropped frames!");
                CommandInternal.Instance.SendToAll(new SlowdownCommand()
                {
                    DroppedFrames = dropped
                });
            }
        }

        /// <summary>
        ///     Adds a number of frames to drop (they were dropped on another client).
        ///     Also computes the _dropInterval at which the frames will be dropped.
        ///     It is chosen so that the queued frames are evenly dropped within ten seconds.
        /// </summary>
        /// <param name="frames">The number of frames.</param>
        public static void AddDropFrames(int frames)
        {
            int ticksUntil = (int) (10 * (1 / Time.fixedDeltaTime)); // 10 seconds * ticks per second (1/tick interval)
            lock (_toDropLock)
            {
                // Don't drop frames we already lost locally in the same window
                int alreadyDropped = System.Math.Min(_recentLocalDrops, frames);
                _recentLocalDrops -= alreadyDropped;
                frames -= alreadyDropped;
                if (frames <= 0)
                {
                    return;
                }

                // Cap the queue so the game is slowed down smoothly (at most every
                // MinDropInterval-th tick is dropped) instead of stopping completely.
                int maxQueued = ticksUntil / MinDropInterval;
                _framesToDrop = System.Math.Min(_framesToDrop + frames, maxQueued);
                if (_framesToDrop > 0)
                {
                    _dropInterval = System.Math.Max(MinDropInterval, ticksUntil / _framesToDrop);
                }
            }
            Log.Debug($"Dropping {_framesToDrop} frames in the next 10 seconds (drop every {_dropInterval} frames)");
        }

        /// <summary>
        ///     Clears all frames that are queued for dropping (e.g. when paused)
        /// </summary>
        public static void ClearDropFrames()
        {
            lock (_toDropLock)
            {
                _framesToDrop = 0;
            }
        }

        /// <summary>
        ///     Clears all locally collected dropped frames so they are never send out.
        /// </summary>
        public static void ClearLocalDropFrames()
        {
            lock (_localDropLock)
            {
                _locallyDroppedFrames = 0;
            }
        }

        /// <summary>
        ///     Checks if a frame needs to be dropped.
        ///     Every _dropInterval a frame is dropped.
        /// </summary>
        /// <returns>If the current frame needs to be dropped.</returns>
        public static bool CheckDropAndReduce()
        {
            _curTickInc++;
            lock (_toDropLock)
            {
                if (_framesToDrop > 0 && _curTickInc >= _dropInterval)
                {
                    _framesToDrop--;
                    _curTickInc = 0;
                    return true;
                }
                return false;
            }
        }
    }
}
