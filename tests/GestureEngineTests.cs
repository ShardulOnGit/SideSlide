using System;
using System.Collections.Generic;

namespace SideSlide.Tests
{
    internal static class Program
    {
        private static int _passed;
        private static int _failed;

        private sealed class FakeSink : IGestureSink
        {
            public readonly List<string> Events = new List<string>();
            public void OnSliderStarted(PadSide side) { Events.Add("start:" + side); }
            public void OnSliderDelta(PadSide side, double delta) { Events.Add("delta:" + side + ":" + delta.ToString("0.####")); }
            public void OnSliderEnded(PadSide side) { Events.Add("end:" + side); }
            public void Clear() { Events.Clear(); }
        }

        private static TouchContact C(int id, double x, double y)
        {
            return new TouchContact(id, x, y);
        }

        private static void Feed(GestureEngine engine, params TouchContact[] contacts)
        {
            engine.Process(contacts, contacts.Length);
        }

        private static void FeedAt(GestureEngine engine, double nowMs, params TouchContact[] contacts)
        {
            engine.Process(contacts, contacts.Length, nowMs);
        }

        private static double LastDelta(FakeSink sink)
        {
            string ev = sink.Events[sink.Events.Count - 1];
            return double.Parse(ev.Substring(ev.LastIndexOf(':') + 1), System.Globalization.CultureInfo.InvariantCulture);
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

        private static void TestLeftEdgeActivationAndUpDelta()
        {
            FakeSink sink = new FakeSink();
            GestureEngine engine = new GestureEngine(new GestureSettings(), sink);
            Feed(engine, C(1, 0.05, 0.50));      // touch down in left edge
            Feed(engine, C(1, 0.05, 0.48));      // small move, below activation distance
            Check("left: not active before threshold", sink.Events.Count == 0, string.Join(",", sink.Events.ToArray()));
            Feed(engine, C(1, 0.05, 0.45));      // 0.05 up -> activates
            Check("left: active after vertical move", engine.IsActive && engine.ActiveSide == PadSide.Left, "active=" + engine.IsActive);
            Feed(engine, C(1, 0.05, 0.40));      // +0.05 up
            Feed(engine, C(1, 0.05, 0.43));      // -0.03 down
            Feed(engine);                        // lift
            CheckEvents("left: event sequence", sink, "start:Left", "delta:Left:0.05", "delta:Left:-0.03", "end:Left");
            Check("left: inactive after lift", !engine.IsActive, "still active");
        }

        private static void TestRightEdgeAndSensitivity()
        {
            FakeSink sink = new FakeSink();
            GestureSettings settings = new GestureSettings();
            settings.Sensitivity = 2.0;
            GestureEngine engine = new GestureEngine(settings, sink);
            Feed(engine, C(7, 0.95, 0.50));
            Feed(engine, C(7, 0.95, 0.44));     // 0.06 up -> activates
            Feed(engine, C(7, 0.95, 0.34));     // +0.10 up -> delta 0.20
            Feed(engine);
            CheckEvents("right: sensitivity applied", sink, "start:Right", "delta:Right:0.2", "end:Right");
        }

        private static void TestCenterDoesNothing()
        {
            FakeSink sink = new FakeSink();
            GestureEngine engine = new GestureEngine(new GestureSettings(), sink);
            Feed(engine, C(1, 0.50, 0.50));
            Feed(engine, C(1, 0.50, 0.20));
            Feed(engine, C(1, 0.50, 0.80));
            Feed(engine);
            CheckEvents("center: ignored", sink);
            Check("center: never active", !engine.IsActive, "active");
        }

        private static void TestHorizontalFirstDisqualifies()
        {
            FakeSink sink = new FakeSink();
            GestureEngine engine = new GestureEngine(new GestureSettings(), sink);
            Feed(engine, C(1, 0.06, 0.50));
            Feed(engine, C(1, 0.01, 0.495));    // dx 0.05, dy 0.005 -> horizontal dominates
            Feed(engine, C(1, 0.03, 0.30));     // now moves vertically a lot; must not activate
            Feed(engine, C(1, 0.03, 0.10));
            Feed(engine);
            CheckEvents("horizontal-first: no activation", sink);
        }

        private static void TestDiagonalVerticalDominantActivates()
        {
            FakeSink sink = new FakeSink();
            GestureEngine engine = new GestureEngine(new GestureSettings(), sink);
            Feed(engine, C(1, 0.04, 0.50));
            Feed(engine, C(1, 0.055, 0.46));    // dx 0.015, dy 0.04 -> activates
            Feed(engine);
            CheckEvents("diagonal: vertical dominant activates", sink, "start:Left", "end:Left");
        }

        private static void TestDriftInwardEndsAndSuppresses()
        {
            FakeSink sink = new FakeSink();
            GestureEngine engine = new GestureEngine(new GestureSettings(), sink);
            Feed(engine, C(1, 0.05, 0.50));
            Feed(engine, C(1, 0.05, 0.45));     // active
            Feed(engine, C(1, 0.20, 0.40));     // drifted inward past edge+margin
            Check("drift: active ended", !engine.IsActive, "still active");
            Feed(engine, C(1, 0.05, 0.30));     // same contact back in zone -> must stay suppressed
            Check("drift: suppressed until release", !engine.IsActive, "reactivated");
            Feed(engine);                        // release clears suppression
            Feed(engine, C(2, 0.05, 0.50));
            Feed(engine, C(2, 0.05, 0.44));
            Feed(engine);
            CheckEvents("drift: events", sink, "start:Left", "end:Left", "start:Left", "end:Left");
        }

        private static void TestSecondFingerCancelsAndSuppresses()
        {
            FakeSink sink = new FakeSink();
            GestureEngine engine = new GestureEngine(new GestureSettings(), sink);
            Feed(engine, C(1, 0.05, 0.50));
            Feed(engine, C(1, 0.05, 0.45));     // active left
            Feed(engine, C(1, 0.05, 0.42), C(2, 0.60, 0.50)); // second finger
            Check("second finger: active ended", !engine.IsActive, "still active");
            Feed(engine, C(1, 0.05, 0.35));     // second finger lifted, first stays -> suppressed
            Check("second finger: remaining finger suppressed", !engine.IsActive, "reactivated");
            Feed(engine);                        // all lifted
            Feed(engine, C(1, 0.95, 0.50));
            Feed(engine, C(1, 0.95, 0.44));
            Feed(engine);
            CheckEvents("second finger: events", sink, "start:Left", "end:Left", "start:Right", "end:Right");
        }

        private static void TestTwoFingersFromStartIgnored()
        {
            FakeSink sink = new FakeSink();
            GestureEngine engine = new GestureEngine(new GestureSettings(), sink);
            Feed(engine, C(1, 0.05, 0.50), C(2, 0.95, 0.50));
            Feed(engine, C(1, 0.05, 0.30), C(2, 0.95, 0.70));
            Feed(engine, C(1, 0.05, 0.20));     // one finger remains -> suppressed
            Feed(engine, C(1, 0.05, 0.10));
            Feed(engine);
            CheckEvents("multi-touch from start: ignored", sink);
        }

        private static void TestNewContactIdReplacesCleanly()
        {
            FakeSink sink = new FakeSink();
            GestureEngine engine = new GestureEngine(new GestureSettings(), sink);
            Feed(engine, C(1, 0.05, 0.50));
            Feed(engine, C(1, 0.05, 0.45));     // active
            Feed(engine, C(2, 0.06, 0.44));     // different id with no empty frame in between
            Check("id swap: old slider ended", !engine.IsActive, "still active");
            Feed(engine, C(2, 0.06, 0.40));
            Feed(engine, C(2, 0.06, 0.36));
            Feed(engine);
            CheckEvents("id swap: suppressed until full release", sink, "start:Left", "end:Left");
        }

        private static void TestResetAbortsAndSuppresses()
        {
            FakeSink sink = new FakeSink();
            GestureEngine engine = new GestureEngine(new GestureSettings(), sink);
            Feed(engine, C(1, 0.05, 0.50));
            Feed(engine, C(1, 0.05, 0.45));
            engine.Reset();
            Check("reset: ended", !engine.IsActive && sink.Events[sink.Events.Count - 1] == "end:Left", string.Join(",", sink.Events.ToArray()));
            Feed(engine, C(1, 0.05, 0.30));
            Check("reset: finger still down stays ignored", !engine.IsActive, "reactivated");
            Feed(engine);                       // lift clears suppression
            Feed(engine, C(2, 0.05, 0.50));
            Feed(engine, C(2, 0.05, 0.45));
            Feed(engine);
            int starts = 0;
            foreach (string ev in sink.Events) if (ev.StartsWith("start:")) starts++;
            Check("reset: new gesture works after full release", starts == 2, "starts=" + starts);
        }

        private static void TestBoundaryEdges()
        {
            FakeSink sink = new FakeSink();
            GestureEngine engine = new GestureEngine(new GestureSettings(), sink);
            // Exactly at the edge-width boundary counts as the edge zone.
            Feed(engine, C(1, 0.12, 0.50));
            Feed(engine, C(1, 0.12, 0.45));
            Check("boundary: x=edgeWidth is Left", engine.ActiveSide == PadSide.Left, "side=" + engine.ActiveSide);
            Feed(engine);
            Feed(engine, C(2, 0.88, 0.50));
            Feed(engine, C(2, 0.88, 0.45));
            Check("boundary: x=1-edgeWidth is Right", engine.ActiveSide == PadSide.Right, "side=" + engine.ActiveSide);
            Feed(engine);
            Feed(engine, C(3, 0.87, 0.50));
            Feed(engine, C(3, 0.87, 0.45));
            Check("boundary: just inside is None", !engine.IsActive, "side=" + engine.ActiveSide);
        }

        private static void TestDownwardDecrease()
        {
            FakeSink sink = new FakeSink();
            GestureEngine engine = new GestureEngine(new GestureSettings(), sink);
            Feed(engine, C(1, 0.95, 0.30));
            Feed(engine, C(1, 0.95, 0.40));     // 0.10 down -> activates Right
            Feed(engine, C(1, 0.95, 0.55));     // 0.15 down -> delta -0.15
            Feed(engine);
            CheckEvents("down: negative delta", sink, "start:Right", "delta:Right:-0.15", "end:Right");
        }

        private static void TestShortTapDoesNotActivate()
        {
            FakeSink sink = new FakeSink();
            GestureEngine engine = new GestureEngine(new GestureSettings(), sink);
            Feed(engine, C(1, 0.05, 0.50));
            Feed(engine, C(1, 0.05, 0.49));
            Feed(engine, C(1, 0.05, 0.485));
            Feed(engine);
            CheckEvents("short tap: ignored", sink);
            Check("short tap: candidate cleared", !engine.HasCandidate, "candidate remains");
        }

        private static void TestAdaptiveFineControl()
        {
            // Both runs cross the activation distance with the same finger speed (0.5 pad/s
            // over 6 frames), then continue at different speeds and compare the last step.
            GestureSettings slowSettings = new GestureSettings();
            slowSettings.AdaptiveFine = true;
            FakeSink slowSink = new FakeSink();
            GestureEngine slow = new GestureEngine(slowSettings, slowSink);
            double t = 0;
            double y = 0.60;
            FeedAt(slow, t, C(1, 0.05, y));
            for (int i = 0; i < 6; i++)
            {
                t += 10;
                y -= 0.005;
                FeedAt(slow, t, C(1, 0.05, y));
            }
            Check("adaptive: slow gesture activates", slow.IsActive && slow.ActiveSide == PadSide.Left, "active=" + slow.IsActive);
            slowSink.Clear();
            for (int i = 0; i < 30; i++)
            {
                t += 10;
                y -= 0.002; // 0.2 pad/s: below FineSpeedLow, so full fine gain applies
                FeedAt(slow, t, C(1, 0.05, y));
            }
            double slowDelta = LastDelta(slowSink);
            Check("adaptive: slow slide uses fine gain (0.4x)", Math.Abs(slowDelta - 0.0008) <= 0.00011,
                "slow delta=" + slowDelta.ToString("0.#####"));
            FeedAt(slow, t + 10);

            GestureSettings fastSettings = new GestureSettings();
            fastSettings.AdaptiveFine = true;
            FakeSink fastSink = new FakeSink();
            GestureEngine fast = new GestureEngine(fastSettings, fastSink);
            t = 0;
            y = 0.60;
            FeedAt(fast, t, C(1, 0.05, y));
            for (int i = 0; i < 6; i++)
            {
                t += 10;
                y -= 0.005;
                FeedAt(fast, t, C(1, 0.05, y));
            }
            fastSink.Clear();
            for (int i = 0; i < 10; i++)
            {
                t += 10;
                y -= 0.02; // 2.0 pad/s: above FineSpeedHigh, so full sensitivity applies
                FeedAt(fast, t, C(1, 0.05, y));
            }
            double fastDelta = LastDelta(fastSink);
            Check("adaptive: fast slide keeps full sensitivity", Math.Abs(fastDelta - 0.02) <= 0.001,
                "fast delta=" + fastDelta.ToString("0.#####"));
            FeedAt(fast, t + 10);

            Check("adaptive: fine control is off by default", !new GestureSettings().AdaptiveFine,
                "AdaptiveFine defaulted to true");
        }

        private static int Main()
        {
            TestLeftEdgeActivationAndUpDelta();
            TestRightEdgeAndSensitivity();
            TestCenterDoesNothing();
            TestHorizontalFirstDisqualifies();
            TestDiagonalVerticalDominantActivates();
            TestDriftInwardEndsAndSuppresses();
            TestSecondFingerCancelsAndSuppresses();
            TestTwoFingersFromStartIgnored();
            TestNewContactIdReplacesCleanly();
            TestResetAbortsAndSuppresses();
            TestBoundaryEdges();
            TestDownwardDecrease();
            TestShortTapDoesNotActivate();
            TestAdaptiveFineControl();

            Console.WriteLine();
            Console.WriteLine("Passed: " + _passed + "  Failed: " + _failed);
            return _failed == 0 ? 0 : 1;
        }
    }
}
