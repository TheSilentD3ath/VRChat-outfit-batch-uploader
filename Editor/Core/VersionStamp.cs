// ============================================================
//  VRC Outfit Batch Uploader — version in the avatar description
//  (Editor/Core: no Unity types, tested outside Unity)
// ============================================================

using System;
using System.Linq;
using System.Text.RegularExpressions;

namespace ShiroTools
{
    internal static class VersionStamp
    {
        private static readonly Regex STAMP_LINE = new Regex(@"^[vV]\d[\w\.\-]*$");

        /// <summary>With <paramref name="append"/> the text is kept and a "v…" line is added or replaced at
        /// its end. Otherwise the description becomes the version.</summary>
        public static string Apply(string description, string version, bool append)
        {
            if (string.IsNullOrWhiteSpace(version)) return description ?? "";
            if (!append) return version;

            string stamp = version.StartsWith("v", StringComparison.OrdinalIgnoreCase) ? version : "v" + version;
            var lines = (description ?? "").Split('\n').Where(l => !STAMP_LINE.IsMatch(l.Trim())).ToList();
            while (lines.Count > 0 && string.IsNullOrWhiteSpace(lines[lines.Count - 1])) lines.RemoveAt(lines.Count - 1);
            lines.Add(stamp);
            return string.Join("\n", lines).Trim();
        }
    }
}
