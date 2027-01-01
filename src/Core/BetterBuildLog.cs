// Better Build - fan-made mod for The Sims 3 by Jojobou.
// Not affiliated with or endorsed by Electronic Arts or Maxis.
// The Sims is a trademark of Electronic Arts Inc.

using System;
using System.Collections.Generic;
using System.Text;
using Sims3.Gameplay.Utilities;
using Sims3.SimIFace;
using Sims3.UI;

namespace BetterBuildByJojobou
{
    /*
     * Better Build error log.
     *
     * When a Better Build feature throws, call:
     *
     *     BetterBuildLog.Error("CatalogSearch.Attach", exception);
     *
     * The error is kept in memory, then written a moment later to
     *
     *     Documents\Electronic Arts\The Sims 3\BetterBuild_Log_<date>.xml
     *
     * through the same engine API EA uses for ScriptError files (the game's
     * Mono runtime has no normal file access).
     *
     * Design rules:
     * Two levels:
     *
     *     BetterBuildLog.Error(...)  a real failure of a feature. Written
     *                                to the file AND announced once in game.
     *     BetterBuildLog.Quiet(...)  a failure that is caught on purpose
     *                                (a control missing from a layout, a
     *                                probe that may not work). Written to
     *                                the file, never announced in game.
     *
     *  - Nothing is written when there is no error: no file, no cost.
     *  - The same error (same place + same message) is only detailed once;
     *    afterwards only its counter goes up. A handler failing every frame
     *    therefore cannot flood the file or slow the game down.
     *  - At most MaxFilesPerSession files per game session.
     *  - Logging must never throw: every entry point swallows its own errors.
     */
    public static class BetterBuildLog
    {
        public const string ModVersion =
            "V4.1";

        private const string FilePrefix =
            "BetterBuild_Log";

        private const string NotificationKey =
            "Jojobou/BetterBuild/Log:Written";

        // Delay between the first new error and the file write, so a burst
        // of related errors lands in one file.
        private const float FlushDelayMs =
            3000f;

        private const int MaxDistinctErrors =
            50;

        private const int MaxFilesPerSession =
            5;

        private const int ChunkSize =
            4096;

        /*
         * true  : a Quiet error is enough to produce a log file (best while
         *         developing: shows what the silent catch blocks swallow).
         * false : Quiet errors are only added to a file that a real Error
         *         produces anyway.
         */
        public static readonly bool QuietErrorsCreateFile =
            false;

        private sealed class Entry
        {
            public string Context;
            public string Type;
            public string Message;
            public string Details;
            public string FirstSeen;
            public int Count;
            public bool Quiet;
        }

        private static readonly Dictionary<string, Entry> sEntries =
            new Dictionary<string, Entry>();

        private static readonly List<Entry> sOrder =
            new List<Entry>();

        private static readonly List<string> sInfoLines =
            new List<string>();

        private static bool sDirty;
        private static bool sFlushScheduled;
        private static bool sNotified;
        private static bool sHasLoudError;
        private static int sFilesWritten;

        /// <summary>
        /// Records an exception. Safe to call from anywhere, including
        /// per-frame handlers.
        /// </summary>
        public static void Error(
            string context,
            Exception exception)
        {
            Record(context, exception, false);
        }

        /// <summary>
        /// Records an exception that is caught on purpose. Same file, but
        /// the player is never told in game.
        /// </summary>
        public static void Quiet(
            string context,
            Exception exception)
        {
            Record(context, exception, true);
        }

        private static void Record(
            string context,
            Exception exception,
            bool quiet)
        {
            try
            {
                if (exception == null)
                {
                    return;
                }

                // The simulator uses this exception to unwind tasks when a
                // world is unloaded: it is not a bug.
                if (exception is ResetException)
                {
                    return;
                }

                if (context == null)
                {
                    context = "Unknown";
                }

                string type =
                    exception.GetType().FullName;

                string message =
                    exception.Message ?? string.Empty;

                string key =
                    context + "|" + type + "|" + message;

                Entry entry;

                if (sEntries.TryGetValue(key, out entry))
                {
                    // Known error: count it, write nothing new.
                    entry.Count++;

                    // First seen quietly, now reported as a real error.
                    if (entry.Quiet && !quiet)
                    {
                        entry.Quiet = false;
                        sHasLoudError = true;
                        sDirty = true;
                        ScheduleFlush();
                    }

                    return;
                }

                if (sOrder.Count >= MaxDistinctErrors)
                {
                    return;
                }

                entry =
                    new Entry();

                entry.Context = context;
                entry.Type = type;
                entry.Message = message;
                entry.Details = exception.ToString();
                entry.FirstSeen = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");
                entry.Count = 1;
                entry.Quiet = quiet;

                sEntries[key] = entry;
                sOrder.Add(entry);

                if (!quiet)
                {
                    sHasLoudError = true;
                }

                if (!quiet ||
                    QuietErrorsCreateFile)
                {
                    sDirty = true;
                    ScheduleFlush();
                }
            }
            catch
            {
                // The logger must never be the cause of a crash.
            }
        }

        /// <summary>
        /// Adds a context line (for example "Buy mode attached") that is
        /// only written if an error file is produced. Costs almost nothing.
        /// </summary>
        public static void Info(
            string message)
        {
            try
            {
                if (message == null)
                {
                    return;
                }

                // Keep only the most recent lines.
                if (sInfoLines.Count >= 40)
                {
                    sInfoLines.RemoveAt(0);
                }

                sInfoLines.Add(
                    DateTime.Now.ToString("HH:mm:ss") +
                    "  " +
                    message
                );
            }
            catch
            {
            }
        }

        /// <summary>
        /// Runs a Better Build feature so that a failure is logged instead
        /// of breaking the EA method that called it.
        /// </summary>
        public static void Run(
            string context,
            Sims3.Gameplay.Function action)
        {
            try
            {
                action();
            }
            catch (ResetException)
            {
                throw;
            }
            catch (Exception exception)
            {
                Error(context, exception);
            }
        }

        private static void ScheduleFlush()
        {
            if (sFlushScheduled ||
                sFilesWritten >= MaxFilesPerSession)
            {
                return;
            }

            sFlushScheduled = true;

            Simulator.AddObject(
                new Sims3.Gameplay.OneShotFunctionTask(
                    new Sims3.Gameplay.Function(Flush),
                    StopWatch.TickStyles.Milliseconds,
                    FlushDelayMs
                )
            );
        }

        private static void Flush()
        {
            sFlushScheduled = false;

            try
            {
                if (!sDirty ||
                    sFilesWritten >= MaxFilesPerSession)
                {
                    return;
                }

                sDirty = false;

                string fileName =
                    Export(FilePrefix, BuildReport());

                if (fileName == null)
                {
                    return;
                }

                sFilesWritten++;

                // Quiet errors alone never show a message in game.
                if (sHasLoudError)
                {
                    NotifyOnce(fileName);
                }
            }
            catch
            {
            }
        }

        /// <summary>
        /// Writes a text file to the documents folder (prefix_date.xml), through
        /// the engine's export files. Returns the file's name, null if no file
        /// could be made. Throws what the engine throws.
        /// </summary>
        internal static string Export(
            string prefix,
            string text)
        {
            uint handle = 0U;

            string fileName =
                Simulator.CreateExportFile(
                    ref handle,
                    prefix
                );

            if (handle == 0U)
            {
                return null;
            }

            try
            {
                WriteText(handle, text);
            }
            finally
            {
                Simulator.CloseScriptErrorFile(handle);
            }

            return fileName ?? string.Empty;
        }

        private static string BuildReport()
        {
            StringBuilder text =
                new StringBuilder(4096);

            string newLine =
                "\r\n";

            text.Append("<?xml version=\"1.0\" encoding=\"utf-8\"?>");
            text.Append(newLine);
            text.Append("<BetterBuildLog Version=\"");
            text.Append(Escape(ModVersion));
            text.Append("\" Written=\"");
            text.Append(DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
            text.Append("\" Errors=\"");
            text.Append(sOrder.Count);
            text.Append("\">");
            text.Append(newLine);

            for (int i = 0; i < sOrder.Count; i++)
            {
                Entry entry =
                    sOrder[i];

                text.Append("  <Error Level=\"");
                text.Append(entry.Quiet ? "Quiet" : "Error");
                text.Append("\" Where=\"");
                text.Append(Escape(entry.Context));
                text.Append("\" Type=\"");
                text.Append(Escape(entry.Type));
                text.Append("\" FirstSeen=\"");
                text.Append(entry.FirstSeen);
                text.Append("\" Count=\"");
                text.Append(entry.Count);
                text.Append("\">");
                text.Append(newLine);
                text.Append(Escape(entry.Details));
                text.Append(newLine);
                text.Append("  </Error>");
                text.Append(newLine);
            }

            if (sInfoLines.Count > 0)
            {
                text.Append("  <Trace>");
                text.Append(newLine);

                for (int i = 0; i < sInfoLines.Count; i++)
                {
                    text.Append(Escape(sInfoLines[i]));
                    text.Append(newLine);
                }

                text.Append("  </Trace>");
                text.Append(newLine);
            }

            text.Append("</BetterBuildLog>");
            text.Append(newLine);

            return
                text.ToString();
        }

        /*
         * The engine expects a null-terminated char buffer, exactly like
         * EA's CustomXmlWriter.FlushBufferToFile.
         */
        private static void WriteText(
            uint handle,
            string text)
        {
            char[] buffer =
                new char[ChunkSize + 1];

            int position = 0;

            while (position < text.Length)
            {
                int count =
                    Math.Min(
                        ChunkSize,
                        text.Length - position
                    );

                text.CopyTo(position, buffer, 0, count);
                buffer[count] = '\0';

                Simulator.AppendToScriptErrorFile(handle, buffer);

                position += count;
            }
        }

        internal static string Escape(
            string text)
        {
            if (string.IsNullOrEmpty(text))
            {
                return string.Empty;
            }

            StringBuilder result =
                new StringBuilder(text.Length + 16);

            for (int i = 0; i < text.Length; i++)
            {
                char c = text[i];

                switch (c)
                {
                    case '&':
                        result.Append("&amp;");
                        break;

                    case '<':
                        result.Append("&lt;");
                        break;

                    case '>':
                        result.Append("&gt;");
                        break;

                    case '"':
                        result.Append("&quot;");
                        break;

                    case '\0':
                        // Would end the engine's buffer early.
                        break;

                    default:
                        result.Append(c);
                        break;
                }
            }

            return
                result.ToString();
        }

        private static void NotifyOnce(
            string fileName)
        {
            if (sNotified)
            {
                return;
            }

            sNotified = true;

            try
            {
                string message =
                    Localization.LocalizeString(
                        NotificationKey,
                        new object[0]
                    );

                // No translation in the STBL yet: fall back to English.
                if (string.IsNullOrEmpty(message) ||
                    message.IndexOf(NotificationKey) >= 0)
                {
                    message =
                        "Better Build ran into an error. A log file was " +
                        "saved in your Sims 3 documents folder:";
                }

                if (!string.IsNullOrEmpty(fileName))
                {
                    message +=
                        "\n" + fileName;
                }

                StyledNotification.Show(
                    new StyledNotification.Format(
                        message,
                        StyledNotification.NotificationStyle
                            .kSystemMessage
                    )
                );
            }
            catch
            {
            }
        }
    }
}
