using System;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using MelonLoader;

namespace Schedule1Mods.Shared
{
    /// <summary>
    /// Lets you debug a mod from its very first line. Start the game with --wait-for-debugger
    /// (the "Schedule I (wait for debugger)" run configuration in Rider does this), then in Rider
    /// use Run > Attach to Process and pick "Schedule I.exe". The game pauses until you attach.
    /// </summary>
    internal static class DebuggerWait
    {
        public const string Flag = "--wait-for-debugger";

        public static void WaitIfRequested(MelonLogger.Instance logger, int timeoutSeconds = 90)
        {
            if (Debugger.IsAttached)
                return;
            if (!Environment.GetCommandLineArgs().Any(arg => string.Equals(arg, Flag, StringComparison.OrdinalIgnoreCase)))
                return;

            logger.Warning($"{Flag}: waiting up to {timeoutSeconds}s for a debugger. " +
                           "In Rider: Run > Attach to Process (Ctrl+Alt+F5) > Schedule I.exe.");

            var timer = Stopwatch.StartNew();
            while (!Debugger.IsAttached && timer.Elapsed.TotalSeconds < timeoutSeconds)
                Thread.Sleep(100);

            logger.Msg(Debugger.IsAttached ? "Debugger attached." : "No debugger attached; continuing.");
        }
    }
}
