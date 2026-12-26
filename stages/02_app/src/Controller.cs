using System;

namespace MouseNap
{
    public enum Mode { Auto, AlwaysOn, AlwaysOff }

    /// Turns "is a game running?" into mouse commands. Pure logic: time and mouse come from outside.
    public class Controller
    {
        readonly IMouse mouse;
        readonly TimeSpan offDelay;
        DateTime lastGame = DateTime.MinValue, nextTry = DateTime.MinValue;
        int failures;
        volatile bool again;

        public Mode Mode = Mode.Auto;
        /// Last state confirmed by the mouse; null until it answers.
        public bool? Applied { get; private set; }
        public int AppliedDpi { get; private set; }
        public int AppliedHz { get; private set; } // as asked: 0 = the usual rate
        public bool AppliedTurbo { get; private set; }
        public bool Failing { get { return failures > 0; } }

        public Controller(IMouse mouse, int offDelaySeconds)
        {
            this.mouse = mouse;
            offDelay = TimeSpan.FromSeconds(offDelaySeconds);
        }

        /// Returns true when the mouse has just confirmed a new state.
        /// hz: the open game's own polling rate, or 0. turbo: it wants 20K FPS.
        public bool Tick(bool gameRunning, int dpi, DateTime now, int hz = 0, bool turbo = false)
        {
            if (gameRunning) lastGame = now;
            bool want = Want(gameRunning, now);
            if (Mode != Mode.Auto) { hz = 0; turbo = false; }
            else if (want && !gameRunning) { hz = AppliedHz; turbo = AppliedTurbo; } // still waiting: one change at the end, not two
            // the DPI has no delay: a game's DPI must not linger on the desktop
            if (Applied == want && AppliedDpi == dpi && AppliedHz == hz && AppliedTurbo == turbo && !again) { failures = 0; nextTry = DateTime.MinValue; return false; }
            if (now < nextTry) return false;
            again = false;
            if (mouse.Apply(want, dpi, hz, turbo))
            {
                Applied = want;
                AppliedDpi = dpi;
                AppliedHz = hz;
                AppliedTurbo = turbo;
                failures = 0;
                nextTry = DateTime.MinValue;
                return true;
            }
            again = true;
            // asleep or off: 3, 6, 12, 24, 48, 60, 60... seconds, so retries do not keep it awake
            failures++;
            nextTry = now.AddSeconds(Math.Min(60, 3 * Math.Pow(2, Math.Min(failures - 1, 5))));
            return false;
        }

        bool Want(bool gameRunning, DateTime now)
        {
            if (Mode != Mode.Auto) return Mode == Mode.AlwaysOn;
            if (gameRunning) return true;
            // a game that restarts, or a launcher handing over to it, must not switch the mode twice
            return Applied == true && lastGame != DateTime.MinValue && now - lastGame < offDelay;
        }

        public void RetryNow() { nextTry = DateTime.MinValue; }

        /// The usual values changed: send the same state again. The mouse only writes what differs.
        public void ApplyAgain() { again = true; RetryNow(); }
    }
}
