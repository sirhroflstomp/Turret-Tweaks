using System.Diagnostics;

namespace TurretTweaks
{
    /// <summary>
    /// Times the plugin's own work and writes a line to the log when something takes long enough to be felt, so a
    /// log shows whether a stutter came from here or from somewhere else.
    /// </summary>
    internal static class Perf
    {
        private const double ReportOverMilliseconds = 3.0;
        private const int MaxReports = 25;

        private static int _reports;

        public static long Start()
        {
            return Stopwatch.GetTimestamp();
        }

        public static void Stop(string what, long started)
        {
            if (_reports >= MaxReports)
                return;

            double ms = (Stopwatch.GetTimestamp() - started) * 1000.0 / Stopwatch.Frequency;
            if (ms < ReportOverMilliseconds)
                return;

            _reports++;
            Plugin.Log.LogInfo("[Perf] " + what + " took " + ms.ToString("0.0") + " ms");
        }
    }
}
