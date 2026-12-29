using System;
using System.Collections.Generic;

namespace SideSlide.Tests
{
    internal static class TopActionProgram
    {
        private static int _passed;
        private static int _failed;

        private sealed class FakeSink : ITopActionSink
        {
            public readonly List<string> Events = new List<string>();
            public void OnPickerOpened(int index) { Events.Add("open:" + index); }
            public void OnPickerSelectionChanged(int index) { Events.Add("select:" + index); }
            public void OnPickerCommitted(int index) { Events.Add("commit:" + index); }
            public void OnPickerCancelled() { Events.Add("cancel"); }
        }

        private static TouchContact C(int id, double x, double y)
        {
            return new TouchContact(id, x, y);
        }

        private static TouchContact[] F(params TouchContact[] contacts)
        {
            return contacts;
        }

        private static void Feed(TopActionEngine engine, params TouchContact[] contacts)
        {
            engine.Process(contacts, contacts.Length);
        }

        private static void Lift(TopActionEngine engine)
        {
            engine.Process(new TouchContact[0], 0);
        }

        private static void Check(string name, bool condition, string detail)
        {
            if (condition)
            {
                _passed++;
                Console.WriteLine("PASS  " + name);
            }
            else
            {
                _failed++;
                Console.WriteLine("FAIL  " + name + " :: " + detail);
            }
        }

        private static void CheckEvents(string name, FakeSink sink, params string[] expected)
        {
            string actual = string.Join(",", sink.Events.ToArray());
            string want = string.Join(",", expected);
            Check(name, actual == want, "expected [" + want + "] got [" + actual + "]");
        }

        private static void TestOpensAfterHorizontalSwipe()
        {
            FakeSink sink = new FakeSink();
            TopActionEngine engine = new TopActionEngine(new TopActionSettings(), sink);

            Feed(engine, C(1, 0.10, 0.05)); // touch down in the top band
            Check("swipe: candidate owns the gesture", engine.OwnsGesture && !engine.IsOpen, "owns=" + engine.OwnsGesture);
            Feed(engine, C(1, 0.13, 0.05)); // 0.03 travel: below open distance
            Check("swipe: below threshold does not open", sink.Events.Count == 0 && !engine.IsOpen,
                string.Join(",", sink.Events.ToArray()));
            Feed(engine, C(1, 0.16, 0.05)); // 0.06 travel: opens
            CheckEvents("swipe: opens on horizontal travel", sink, "open:0");
            Check("swipe: IsOpen and SelectedIndex", engine.IsOpen && engine.SelectedIndex == 0 && engine.OwnsGesture,
                "open=" + engine.IsOpen + " selected=" + engine.SelectedIndex);
            Lift(engine);
            CheckEvents("swipe: lift commits selected slot", sink, "open:0", "commit:0");
            Check("swipe: idle after commit", !engine.OwnsGesture && !engine.IsOpen, "owns=" + engine.OwnsGesture);
        }

        private static void TestVerticalMoveDoesNotOpen()
        {
            FakeSink sink = new FakeSink();
            TopActionEngine engine = new TopActionEngine(new TopActionSettings(), sink);

            Feed(engine, C(1, 0.50, 0.05));
            Feed(engine, C(1, 0.50, 0.12));
            Feed(engine, C(1, 0.50, 0.20));
            Feed(engine, C(1, 0.50, 0.29));
            Check("vertical: stays candidate, no events", sink.Events.Count == 0 && engine.OwnsGesture && !engine.IsOpen,
                string.Join(",", sink.Events.ToArray()));
            Lift(engine);
            CheckEvents("vertical: lift before open does nothing", sink);
            Check("vertical: idle after lift", !engine.OwnsGesture, "still owns");
        }

        private static void TestHorizontalBias()
        {
            FakeSink sink = new FakeSink();
            TopActionEngine engine = new TopActionEngine(new TopActionSettings(), sink);

            Feed(engine, C(1, 0.30, 0.04));
            Feed(engine, C(1, 0.38, 0.11)); // dx 0.08, dy 0.07: not horizontal enough
            Check("bias: diagonal move below bias does not open", sink.Events.Count == 0 && !engine.IsOpen,
                string.Join(",", sink.Events.ToArray()));
            Feed(engine, C(1, 0.45, 0.05)); // dx 0.15, dy 0.01: opens in slot 2
            CheckEvents("bias: clearly horizontal move opens", sink, "open:2");
            Lift(engine);
            CheckEvents("bias: lift commits", sink, "open:2", "commit:2");
        }

        private static void TestAbsoluteSlotMapping()
        {
            FakeSink sink = new FakeSink();
            TopActionEngine engine = new TopActionEngine(new TopActionSettings(), sink);

            Feed(engine, C(2, 0.05, 0.04));
            Feed(engine, C(2, 0.25, 0.04)); // opens at slot 1
            Feed(engine, C(2, 0.45, 0.04)); // slot 2
            Feed(engine, C(2, 0.65, 0.04)); // slot 3
            Feed(engine, C(2, 0.85, 0.04)); // slot 4
            Feed(engine, C(2, 0.10, 0.04)); // slot 0
            CheckEvents("mapping: highlight follows finger across all five slots", sink,
                "open:1", "select:2", "select:3", "select:4", "select:0");
            Lift(engine);
            CheckEvents("mapping: lift commits last highlighted slot", sink,
                "open:1", "select:2", "select:3", "select:4", "select:0", "commit:0");
        }

        private static void TestHysteresis()
        {
            FakeSink sink = new FakeSink();
            TopActionEngine engine = new TopActionEngine(new TopActionSettings(), sink);

            Feed(engine, C(3, 0.05, 0.04));
            Feed(engine, C(3, 0.12, 0.04)); // opens at slot 0
            Feed(engine, C(3, 0.22, 0.04)); // raw slot 1, but inside the dead band (0.20..0.225)
            Check("hysteresis: boundary dead band keeps slot", sink.Events.Count == 1 && engine.SelectedIndex == 0,
                string.Join(",", sink.Events.ToArray()));
            Feed(engine, C(3, 0.24, 0.04)); // clearly in slot 1
            Feed(engine, C(3, 0.19, 0.04)); // raw slot 0, but inside the dead band (0.175..0.20)
            Check("hysteresis: does not flip back at the boundary", engine.SelectedIndex == 1 && sink.Events.Count == 2,
                string.Join(",", sink.Events.ToArray()));
            Feed(engine, C(3, 0.16, 0.04)); // clearly back in slot 0
            Feed(engine, C(3, 0.74, 0.04)); // far jump to slot 3
            CheckEvents("hysteresis: switches only past the boundary", sink, "open:0", "select:1", "select:0", "select:3");
            Lift(engine);
        }

        private static void TestLiftBeforeOpenDoesNothing()
        {
            FakeSink sink = new FakeSink();
            TopActionEngine engine = new TopActionEngine(new TopActionSettings(), sink);

            Feed(engine, C(1, 0.50, 0.05));
            Lift(engine);
            CheckEvents("tap: lift before the swipe opens nothing", sink);
            Check("tap: candidate cleared", !engine.OwnsGesture, "still owns");

            Feed(engine, C(1, 0.50, 0.05));
            Feed(engine, C(1, 0.58, 0.05));
            CheckEvents("tap: next swipe still works", sink, "open:2");
            Lift(engine);
        }

        private static void TestSecondFingerCancelsOpen()
        {
            FakeSink sink = new FakeSink();
            TopActionEngine engine = new TopActionEngine(new TopActionSettings(), sink);

            Feed(engine, C(1, 0.50, 0.05));
            Feed(engine, C(1, 0.58, 0.05)); // open:2
            Feed(engine, F(C(1, 0.58, 0.05), C(2, 0.70, 0.06))); // second finger
            CheckEvents("second finger: cancels open picker", sink, "open:2", "cancel");
            Check("second finger: suppressed, owns until release", engine.OwnsGesture && !engine.IsOpen, "owns=" + engine.OwnsGesture);
            Feed(engine, C(1, 0.10, 0.05)); // single finger still down: ignored
            Feed(engine, C(1, 0.20, 0.05));
            CheckEvents("second finger: ignored until full release", sink, "open:2", "cancel");
            Lift(engine);
            Check("second finger: released", !engine.OwnsGesture, "still owns");

            Feed(engine, C(1, 0.50, 0.05));
            Feed(engine, C(1, 0.58, 0.05));
            CheckEvents("second finger: new swipe works after release", sink, "open:2", "cancel", "open:2");
            Lift(engine);
        }

        private static void TestSecondFingerDuringCandidate()
        {
            FakeSink sink = new FakeSink();
            TopActionEngine engine = new TopActionEngine(new TopActionSettings(), sink);

            Feed(engine, C(1, 0.50, 0.05));
            Feed(engine, F(C(1, 0.50, 0.05), C(2, 0.60, 0.05)));
            Feed(engine, C(1, 0.70, 0.05));
            CheckEvents("multi-finger from candidate: no events and stays suppressed", sink);
            Lift(engine);
            Feed(engine, C(5, 0.10, 0.05));
            Feed(engine, C(5, 0.16, 0.05));
            CheckEvents("multi-finger from candidate: release resets", sink, "open:0");
            Lift(engine);
        }

        private static void TestIdSwapCancels()
        {
            FakeSink sink = new FakeSink();
            TopActionEngine engine = new TopActionEngine(new TopActionSettings(), sink);

            Feed(engine, C(1, 0.30, 0.05));
            Feed(engine, C(1, 0.36, 0.05)); // opens in slot 1
            Feed(engine, C(2, 0.36, 0.05)); // different contact without an empty frame
            CheckEvents("id swap: cancels open picker", sink, "open:1", "cancel");
            Feed(engine, C(2, 0.10, 0.05));
            CheckEvents("id swap: stays suppressed until release", sink, "open:1", "cancel");
            Lift(engine);
            Check("id swap: released", !engine.OwnsGesture, "still owns");
        }

        private static void TestDropCancelsOpen()
        {
            FakeSink sink = new FakeSink();
            TopActionSettings settings = new TopActionSettings();
            TopActionEngine engine = new TopActionEngine(settings, sink);
            double dropLimit = settings.BandHeight + settings.CancelDrop;

            Feed(engine, C(1, 0.50, 0.05));
            Feed(engine, C(1, 0.60, 0.05)); // open:3
            Feed(engine, C(1, 0.60, 0.25)); // vertical drift within tolerance
            Check("drop: small downward drift keeps picker open", engine.IsOpen && sink.Events.Count == 1,
                string.Join(",", sink.Events.ToArray()));
            Feed(engine, C(1, 0.60, dropLimit + 0.03)); // past band + cancel drop
            CheckEvents("drop: large downward drift cancels", sink, "open:3", "cancel");
            Check("drop: suppressed until release", engine.OwnsGesture && !engine.IsOpen, "owns=" + engine.OwnsGesture);
            Lift(engine);
            Check("drop: released", !engine.OwnsGesture, "still owns");
        }

        private static void TestCandidateDriftBeyondBand()
        {
            FakeSink sink = new FakeSink();
            TopActionSettings settings = new TopActionSettings();
            TopActionEngine engine = new TopActionEngine(settings, sink);
            double dropLimit = settings.BandHeight + settings.CancelDrop;

            Feed(engine, C(1, 0.50, 0.05));
            Feed(engine, C(1, 0.52, dropLimit + 0.02)); // slides down without swiping horizontally
            Check("drop: candidate drift far below band gives no events", sink.Events.Count == 0, string.Join(",", sink.Events.ToArray()));
            Check("drop: candidate drift stays suppressed until release", engine.OwnsGesture, "owns=" + engine.OwnsGesture);
            Feed(engine, C(1, 0.52, 0.05));
            Check("drop: snapping back does not revive the candidate", sink.Events.Count == 0 && engine.OwnsGesture,
                string.Join(",", sink.Events.ToArray()));
            Lift(engine);
            Check("drop: idle after lift", !engine.OwnsGesture, "still owns");
        }

        private static void TestBandBoundary()
        {
            FakeSink sink = new FakeSink();
            TopActionSettings settings = new TopActionSettings();
            TopActionEngine engine = new TopActionEngine(settings, sink);
            double band = settings.BandHeight;

            Feed(engine, C(1, 0.50, band + 0.01)); // just below the top band
            Check("band: touch below the band is ignored", !engine.OwnsGesture && sink.Events.Count == 0, "owns=" + engine.OwnsGesture);
            Feed(engine, C(1, 0.60, 0.05)); // moves up into the band mid-touch
            Feed(engine, C(1, 0.70, 0.05));
            Check("band: a touch that started outside never becomes a picker", sink.Events.Count == 0, string.Join(",", sink.Events.ToArray()));

            Feed(engine, C(2, 0.50, band)); // exactly on the boundary counts
            Feed(engine, C(2, 0.60, band));
            CheckEvents("band: y == band height starts a candidate that opens", sink, "open:3");
            Lift(engine);
        }

        private static void TestSameContactIdAfterLift()
        {
            FakeSink sink = new FakeSink();
            TopActionSettings settings = new TopActionSettings();
            TopActionEngine engine = new TopActionEngine(settings, sink);
            double belowBand = settings.BandHeight + 0.05;

            // Many Precision Touchpads always report contact id 0 for a single finger.
            Feed(engine, C(0, 0.50, belowBand)); // lands below the strip
            Feed(engine, C(0, 0.60, belowBand)); // horizontal movement outside the strip
            Check("band: movement below the band is ignored", !engine.OwnsGesture && sink.Events.Count == 0,
                "owns=" + engine.OwnsGesture + " events=" + string.Join(",", sink.Events.ToArray()));
            Lift(engine);

            Feed(engine, C(0, 0.50, 0.05)); // fresh touch in the strip with the same id
            Feed(engine, C(0, 0.60, 0.05));
            CheckEvents("band: same contact id opens after the earlier touch lifted", sink, "open:3");
            Lift(engine);
            CheckEvents("band: lift commits and returns to idle", sink, "open:3", "commit:3");
        }

        private static void TestMultiTouchFromIdle()
        {
            FakeSink sink = new FakeSink();
            TopActionEngine engine = new TopActionEngine(new TopActionSettings(), sink);

            Feed(engine, F(C(1, 0.20, 0.05), C(2, 0.70, 0.05)));
            Check("idle multi-touch: owns to shield the sequence", engine.OwnsGesture && sink.Events.Count == 0, "owns=" + engine.OwnsGesture);
            Feed(engine, C(1, 0.10, 0.05));
            Feed(engine, C(1, 0.30, 0.05));
            CheckEvents("idle multi-touch: no picker after a finger lifts", sink);
            Lift(engine);
            Check("idle multi-touch: release returns to idle", !engine.OwnsGesture, "still owns");
        }

        private static void TestRightEdgeStart()
        {
            FakeSink sink = new FakeSink();
            TopActionEngine engine = new TopActionEngine(new TopActionSettings(), sink);

            Feed(engine, C(1, 0.95, 0.05));
            Feed(engine, C(1, 0.90, 0.05)); // opens in the rightmost slot
            CheckEvents("right edge: starts on the slot under the finger", sink, "open:4");
            Feed(engine, C(1, 0.40, 0.05));
            CheckEvents("right edge: swipe left changes selection", sink, "open:4", "select:2");
            Lift(engine);
            CheckEvents("right edge: lift commits", sink, "open:4", "select:2", "commit:2");
        }

        private static void TestResetBehavior()
        {
            FakeSink sink = new FakeSink();
            TopActionEngine engine = new TopActionEngine(new TopActionSettings(), sink);

            engine.Reset();
            CheckEvents("reset: idle reset emits nothing", sink);
            Feed(engine, C(1, 0.50, 0.05));
            Feed(engine, C(1, 0.60, 0.05));
            engine.Reset();
            CheckEvents("reset: aborts open picker with cancel", sink, "open:3", "cancel");
            Check("reset: idle and does not swallow the next touch", !engine.OwnsGesture && !engine.IsOpen, "owns=" + engine.OwnsGesture);
            Feed(engine, C(1, 0.50, 0.05));
            Feed(engine, C(1, 0.60, 0.05));
            CheckEvents("reset: next swipe works immediately", sink, "open:3", "cancel", "open:3");
            Lift(engine);
        }

        private static void TestCancelAndSuppress()
        {
            FakeSink sink = new FakeSink();
            TopActionEngine engine = new TopActionEngine(new TopActionSettings(), sink);

            Feed(engine, C(1, 0.50, 0.05));
            Feed(engine, C(1, 0.60, 0.05));
            engine.CancelAndSuppress();
            CheckEvents("timeout cancel: cancels open picker", sink, "open:3", "cancel");
            Check("timeout cancel: owns until release", engine.OwnsGesture && !engine.IsOpen, "owns=" + engine.OwnsGesture);
            Feed(engine, C(1, 0.10, 0.05));
            Feed(engine, C(1, 0.20, 0.05));
            CheckEvents("timeout cancel: ignores frames until release", sink, "open:3", "cancel");
            Lift(engine);
            Check("timeout cancel: idle after release", !engine.OwnsGesture, "still owns");
        }

        private static int Main()
        {
            TestOpensAfterHorizontalSwipe();
            TestVerticalMoveDoesNotOpen();
            TestHorizontalBias();
            TestAbsoluteSlotMapping();
            TestHysteresis();
            TestLiftBeforeOpenDoesNothing();
            TestSecondFingerCancelsOpen();
            TestSecondFingerDuringCandidate();
            TestIdSwapCancels();
            TestDropCancelsOpen();
            TestCandidateDriftBeyondBand();
            TestBandBoundary();
            TestSameContactIdAfterLift();
            TestMultiTouchFromIdle();
            TestRightEdgeStart();
            TestResetBehavior();
            TestCancelAndSuppress();

            Console.WriteLine();
            Console.WriteLine("Passed: " + _passed + "  Failed: " + _failed);
            return _failed == 0 ? 0 : 1;
        }
    }
}
