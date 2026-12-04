using System;
using System.Collections.Generic;

namespace OpenSekai.NextSekai
{
    /// <summary>
    /// Autoplay for the Next SEKAI play mode, which has none of its own (upstream autoplay is the separate watch
    /// mode). After <see cref="SonolusPlayRuntime.Prepare"/> every scored note has its judgment time and hitbox in
    /// memory; this plans touches that land on those hitboxes at those times and feeds them through the same path
    /// as the player's fingers, so the engine judges them itself.
    /// </summary>
    /// <remarks>
    /// A slide is one finger from its first scored note to its last, visiting each scored note of the slide (its
    /// ticks, hidden ticks and attached notes) at its time. Taps and releases off a slide get a finger of their own.
    /// A flick gets three short touches swiping 120° apart: the engine checks the swipe angle against the note's
    /// direction turned by the stage, so one of the three is always within its 90° tolerance.
    /// Touch times are the notes' own times, so every hit is exact. Plans once; a frame allocates nothing.
    /// </remarks>
    public sealed class SonolusAutoplay
    {
        /// <summary>Entity data index of a note's judgment time in the pinned engine (BaseNote.target_time).</summary>
        public const int NOTE_TARGET_TIME = 26;

        /// <summary>Entity shared-memory index of a note's hitbox quad (bl, tl, tr, br) in the pinned engine.</summary>
        public const int NOTE_HITBOX_BOUNDS = 19;

        private const double FLICK_SPEED = 1000.0;
        private const double FLICK_STEP = 1e-4;
        private const int MAXIMUM_TOUCHES = 32;
        private const int FLICK_SWIPES = 3;

        private readonly Contact[] _contacts;
        private readonly double[] _times;
        private readonly double[] _xs;
        private readonly double[] _ys;

        private readonly int[] _active;
        private int _activeCount;
        private int _next;
        private int _nextId = 1;
        private readonly SonolusTouch[] _touches = new SonolusTouch[MAXIMUM_TOUCHES];

        private struct Contact
        {
            public int First;
            public int Count;
            public double Angle;
            public bool ReleaseAtEnd;

            // Playing state.
            public int Id;
            public int Cursor;
            public bool Ending;
            public double X;
            public double Y;
        }

        private struct Waypoint
        {
            public double Time;
            public double X;
            public double Y;
        }

        private sealed class Plan
        {
            public readonly List<Contact> Contacts = new List<Contact>();
            public readonly List<Waypoint> Waypoints = new List<Waypoint>();

            public void Add(IReadOnlyList<Waypoint> path, double angle, bool releaseAtEnd)
            {
                Contacts.Add(new Contact
                {
                    First = Waypoints.Count, Count = path.Count, Angle = angle, ReleaseAtEnd = releaseAtEnd,
                });
                Waypoints.AddRange(path);
            }
        }

        [Flags]
        private enum Input
        {
            None = 0,
            Press = 1,
            Release = 2,
            Flick = 4,
            Follow = 8,
        }

        /// <param name="runtime">A runtime after Prepare and before its first step.</param>
        public SonolusAutoplay(SonolusPlayRuntime runtime)
        {
            if (runtime == null) throw new ArgumentNullException(nameof(runtime));
            var plan = BuildPlan(runtime);
            // By start time; at the same time plain touches before flick swipes, since the engine reads only its
            // first INPUT_SLOTS touches.
            var order = new int[plan.Contacts.Count];
            for (int i = 0; i < order.Length; i++) order[i] = i;
            Array.Sort(order, (a, b) =>
            {
                var first = plan.Contacts[a];
                var second = plan.Contacts[b];
                int byTime = plan.Waypoints[first.First].Time.CompareTo(plan.Waypoints[second.First].Time);
                if (byTime != 0) return byTime;
                int bySwipe = double.IsNaN(second.Angle).CompareTo(double.IsNaN(first.Angle));
                return bySwipe != 0 ? bySwipe : a.CompareTo(b);
            });

            _contacts = new Contact[order.Length];
            for (int i = 0; i < order.Length; i++) _contacts[i] = plan.Contacts[order[i]];
            _times = new double[plan.Waypoints.Count];
            _xs = new double[plan.Waypoints.Count];
            _ys = new double[plan.Waypoints.Count];
            for (int i = 0; i < plan.Waypoints.Count; i++)
            {
                _times[i] = plan.Waypoints[i].Time;
                _xs[i] = plan.Waypoints[i].X;
                _ys[i] = plan.Waypoints[i].Y;
            }

            _active = new int[_contacts.Length];
        }

        /// <summary>Touches planned, slide fingers and flick swipes included.</summary>
        public int ContactCount => _contacts.Length;

        /// <summary>
        /// This frame's touches. Call once per step with the time passed to Step; time must not go back. The
        /// returned span is valid until the next call.
        /// </summary>
        public ReadOnlySpan<SonolusTouch> Touches(double time, double deltaTime)
        {
            int count = 0;
            int kept = 0;
            for (int i = 0; i < _activeCount; i++)
            {
                int c = _active[i];
                // Past the slot limit a finger skips a frame rather than lifting.
                if (count >= MAXIMUM_TOUCHES || Continue(ref _contacts[c], time, deltaTime, ref _touches[count++]))
                {
                    _active[kept++] = c;
                }
            }

            _activeCount = kept;
            while (_next < _contacts.Length && _times[_contacts[_next].First] <= time)
            {
                int c = _next++;
                if (count >= MAXIMUM_TOUCHES) continue;
                if (Start(ref _contacts[c], ref _touches[count])) _active[_activeCount++] = c;
                count++;
            }

            return new ReadOnlySpan<SonolusTouch>(_touches, 0, count);
        }

        /// <summary>The touch's first frame; false when it also ends in this frame.</summary>
        private bool Start(ref Contact contact, ref SonolusTouch touch)
        {
            int w = contact.First;
            contact.Id = _nextId++;
            contact.Cursor = w + 1;
            contact.X = _xs[w];
            contact.Y = _ys[w];
            touch = new SonolusTouch
            {
                Id = contact.Id, Started = true, Time = _times[w], StartTime = _times[w],
                X = _xs[w], Y = _ys[w], StartX = _xs[w], StartY = _ys[w],
            };
            if (!double.IsNaN(contact.Angle))
            {
                double dx = Math.Cos(contact.Angle);
                double dy = Math.Sin(contact.Angle);
                touch.DeltaX = dx * FLICK_STEP;
                touch.DeltaY = dy * FLICK_STEP;
                touch.VelocityX = dx * FLICK_SPEED;
                touch.VelocityY = dy * FLICK_SPEED;
                touch.Speed = FLICK_SPEED;
                touch.Angle = contact.Angle;
            }

            return !Finish(ref contact, ref touch, _times[w]);
        }

        /// <summary>A later frame; false when the touch ends in this frame.</summary>
        private bool Continue(ref Contact contact, double time, double deltaTime, ref SonolusTouch touch)
        {
            int start = contact.First;
            double x = contact.X;
            double y = contact.Y;
            double touchTime = time;
            if (!contact.Ending)
            {
                int k = contact.Cursor;
                if (_times[k] <= time)
                {
                    // One waypoint a frame: a tick is judged by a touch inside it on any frame at or after its time.
                    x = _xs[k];
                    y = _ys[k];
                    contact.Cursor = k + 1;
                }
                else
                {
                    double span = _times[k] - _times[k - 1];
                    double f = span > 0 ? (time - _times[k - 1]) / span : 1.0;
                    x = _xs[k - 1] + (_xs[k] - _xs[k - 1]) * f;
                    y = _ys[k - 1] + (_ys[k] - _ys[k - 1]) * f;
                }
            }

            double dx = x - contact.X;
            double dy = y - contact.Y;
            touch = new SonolusTouch
            {
                Id = contact.Id, Ended = contact.Ending, Time = touchTime, StartTime = _times[start],
                X = x, Y = y, StartX = _xs[start], StartY = _ys[start], DeltaX = dx, DeltaY = dy,
            };
            if (deltaTime > 0)
            {
                touch.VelocityX = dx / deltaTime;
                touch.VelocityY = dy / deltaTime;
                touch.Speed = Math.Sqrt(touch.VelocityX * touch.VelocityX + touch.VelocityY * touch.VelocityY);
                touch.Angle = Math.Atan2(dy, dx);
            }

            contact.X = x;
            contact.Y = y;
            if (contact.Ending) return false;
            return !Finish(ref contact, ref touch, touchTime);
        }

        /// <summary>
        /// After the last waypoint: a release lifts in the same frame at the release note's time, anything else
        /// lifts in the next frame, so the note sees a finger on it at or after its time. True when it lifted now.
        /// </summary>
        private bool Finish(ref Contact contact, ref SonolusTouch touch, double time)
        {
            int last = contact.First + contact.Count - 1;
            if (contact.Cursor <= last) return false;
            if (contact.ReleaseAtEnd)
            {
                touch.Ended = true;
                touch.Time = Math.Max(_times[last], touch.StartTime);
                return true;
            }

            contact.Ending = true;
            return false;
        }

        // Planning --------------------------------------------------------------------------------------------------

        private static Plan BuildPlan(SonolusPlayRuntime runtime)
        {
            var engine = runtime.Engine;
            int count = runtime.LevelEntityCount;
            var input = new Input[count];
            var next = new int[count];
            var attachHead = new int[count];
            var isNext = new bool[count];
            for (int e = 0; e < count; e++)
            {
                var archetype = engine.Archetypes[runtime.ArchetypeOf(e)];
                next[e] = Reference(runtime, e, archetype, "next", count);
                attachHead[e] = Reference(runtime, e, archetype, "attachHead", count);
                if (next[e] >= 0) isNext[next[e]] = true;
                if (archetype.HasInput) input[e] = InputOf(archetype.Name);
            }

            var attached = new List<int>[count];
            for (int e = 0; e < count; e++)
            {
                if (input[e] == Input.None || attachHead[e] < 0) continue;
                (attached[attachHead[e]] ??= new List<int>()).Add(e);
            }

            var plan = new Plan();
            var covered = new bool[count];
            var path = new List<Waypoint>();
            var members = new List<int>();
            var visited = new bool[count];
            for (int root = 0; root < count; root++)
            {
                if (next[root] < 0 || isNext[root]) continue;
                members.Clear();
                for (int e = root; e >= 0 && !visited[e]; e = next[e])
                {
                    visited[e] = true;
                    if (input[e] != Input.None) members.Add(e);
                    if (attached[e] != null) members.AddRange(attached[e]);
                }

                if (members.Count < 2) continue;
                members.Sort((a, b) => TargetTime(runtime, a).CompareTo(TargetTime(runtime, b)));
                path.Clear();
                for (int i = 0; i < members.Count; i++)
                {
                    int e = members[i];
                    path.Add(WaypointOf(runtime, e));
                    var kind = input[e];
                    covered[e] = i == 0
                        ? (kind & Input.Release) == 0
                        : (kind & Input.Press) == 0 && ((kind & Input.Release) == 0 || i == members.Count - 1);
                }

                bool releaseAtEnd = (input[members[members.Count - 1]] & Input.Release) != 0;
                plan.Add(path, double.NaN, releaseAtEnd);
            }

            var single = new Waypoint[1];
            for (int e = 0; e < count; e++)
            {
                var kind = input[e];
                if (kind == Input.None) continue;
                single[0] = WaypointOf(runtime, e);
                if ((kind & Input.Flick) != 0)
                {
                    for (int swipe = 0; swipe < FLICK_SWIPES; swipe++) plan.Add(single, swipe * 2 * Math.PI / FLICK_SWIPES, false);
                    continue;
                }

                if (!covered[e]) plan.Add(single, double.NaN, (kind & Input.Release) != 0);
            }

            return plan;
        }

        /// <summary>What a note asks of a finger, from its archetype name; damage notes ask for none.</summary>
        private static Input InputOf(string name)
        {
            if (name.Contains("Damage")) return Input.None;
            if (name.Contains("Release")) return Input.Release;
            bool flick = name.Contains("Flick");
            bool follow = name.Contains("Trace") || name.Contains("Tick") || flick && name.Contains("Tail");
            var kind = follow ? Input.Follow : Input.Press;
            return flick ? kind | Input.Flick : kind;
        }

        private static int Reference(SonolusPlayRuntime runtime, int entity, SonolusArchetype archetype, string name, int count)
        {
            int index = archetype.ImportIndex(name);
            if (index < 0) return -1;
            double value = runtime.EntityData(entity, index);
            return value > 0 && value < count ? (int)value : -1;
        }

        private static double TargetTime(SonolusPlayRuntime runtime, int entity) => runtime.EntityData(entity, NOTE_TARGET_TIME);

        private static Waypoint WaypointOf(SonolusPlayRuntime runtime, int entity)
        {
            double x = 0;
            double y = 0;
            for (int corner = 0; corner < 4; corner++)
            {
                x += runtime.EntitySharedMemory(entity, NOTE_HITBOX_BOUNDS + corner * 2);
                y += runtime.EntitySharedMemory(entity, NOTE_HITBOX_BOUNDS + corner * 2 + 1);
            }

            return new Waypoint { Time = TargetTime(runtime, entity), X = x / 4, Y = y / 4 };
        }
    }
}
