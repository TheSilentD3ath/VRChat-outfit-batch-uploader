// ============================================================
//  VRC Outfit Batch Uploader — search in the outfit list
//  (Editor/Core: no Unity types, tested outside Unity)
// ============================================================

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace ShiroTools
{
    internal static class OutfitSearch
    {
        /// <summary>Every word of the query has to occur, in any order. Case and accents do not matter.</summary>
        public static bool Matches(string name, string query)
        {
            if (string.IsNullOrWhiteSpace(query)) return true;
            var compare = CultureInfo.InvariantCulture.CompareInfo;
            return query.Split((char[])null, StringSplitOptions.RemoveEmptyEntries).All(word =>
                compare.IndexOf(name ?? "", word, CompareOptions.IgnoreCase | CompareOptions.IgnoreNonSpace) >= 0);
        }

        /// <summary>Keeps an outfit when it or one of its variants matches, and a variant when it or its
        /// outfit matches, so a hit never loses the entry it belongs to.</summary>
        public static List<T> Filter<T>(IReadOnlyList<T> all, string query, Func<T, string> name, Func<T, string> baseName)
        {
            if (string.IsNullOrWhiteSpace(query)) return all.ToList();

            var hits = new HashSet<string>(all.Where(o => Matches(name(o), query)).Select(o => baseName(o) ?? name(o)));
            return all.Where(o =>
                Matches(name(o), query) ||
                (baseName(o) == null ? hits.Contains(name(o)) : Matches(baseName(o), query))).ToList();
        }
    }
}
