/*
 * Greenshot - a free and open source screenshot tool
 * Copyright (C) 2007-2026 Thomas Braun, Jens Klingen, Robin Krom
 *
 * For more information see: https://getgreenshot.org/
 * The Greenshot project is hosted on GitHub https://github.com/greenshot/greenshot
 *
 * This program is free software: you can redistribute it and/or modify
 * it under the terms of the GNU General Public License as published by
 * the Free Software Foundation, either version 3 of the License, or
 * (at your option) any later version.
 *
 * This program is distributed in the hope that it will be useful,
 * but WITHOUT ANY WARRANTY; without even the implied warranty of
 * MERCHANTABILITY or FITNESS FOR A PARTICULAR PURPOSE.  See the
 * GNU General Public License for more details.
 *
 * You should have received a copy of the GNU General Public License
 * along with this program.  If not, see <https://www.gnu.org/licenses/>.
 */

using System;
using System.Collections.Generic;
using System.Linq;
using Greenshot.Base.Interfaces;

namespace Greenshot.Base.Core
{
    /// <summary>
    /// The order the user sees the destinations in (menus, picker, settings): the order of the user (<see cref="ICoreConfiguration.DestinationOrder"/>),
    /// a destination which isn't in it goes in after the destination before it in the default order (<see cref="DestinationComparer"/>, the priority it asks for).
    /// Exports and recipes keep the default order.
    /// </summary>
    public static class DestinationOrdering
    {
        /// <summary>
        /// The destinations in the order of the user
        /// </summary>
        /// <param name="destinations">The destinations, in any order</param>
        /// <param name="order">Designations in the order of the user, null or empty for the default order</param>
        public static List<IDestination> Sort(IEnumerable<IDestination> destinations, IEnumerable<string> order)
        {
            var defaultOrder = (destinations ?? Enumerable.Empty<IDestination>()).Where(d => d != null).OrderBy(d => d, DestinationComparer.Instance).ToList();
            var byDesignation = new Dictionary<string, IDestination>(StringComparer.OrdinalIgnoreCase);
            foreach (var destination in defaultOrder)
            {
                if (destination.Designation != null && !byDesignation.ContainsKey(destination.Designation))
                {
                    byDesignation.Add(destination.Designation, destination);
                }
            }

            var merged = Merge(Names(order).Where(byDesignation.ContainsKey).ToList(), byDesignation.Keys.ToList());
            var sorted = merged.Select(designation => byDesignation[designation]).ToList();
            // Destinations without a designation (or a second one with the same) stay at the end, in the default order
            sorted.AddRange(defaultOrder.Where(d => d.Designation == null || !ReferenceEquals(byDesignation[d.Designation], d)));
            return sorted;
        }

        /// <summary>
        /// The destinations in the order of the configuration
        /// </summary>
        public static List<IDestination> Sort(IEnumerable<IDestination> destinations, ICoreConfiguration configuration) =>
            Sort(destinations, configuration?.DestinationOrder);

        /// <summary>
        /// Combine two orders of designations: <paramref name="primary"/> decides, a name which is only in <paramref name="secondary"/>
        /// goes in right after the name before it in <paramref name="secondary"/>, at the start when there is none.
        /// Names compare ignoring the case, the first of the same name counts.
        /// </summary>
        public static List<string> Merge(IReadOnlyList<string> primary, IReadOnlyList<string> secondary)
        {
            var result = new List<string>();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var name in Names(primary))
            {
                if (seen.Add(name))
                {
                    result.Add(name);
                }
            }

            string previous = null;
            foreach (var name in Names(secondary))
            {
                if (seen.Add(name))
                {
                    // The name before it is in the result already: every earlier name of secondary was in primary or was put in
                    int index = previous == null ? 0 : result.FindIndex(n => string.Equals(n, previous, StringComparison.OrdinalIgnoreCase)) + 1;
                    result.Insert(index, name);
                }
                previous = name;
            }

            return result;
        }

        /// <summary>
        /// The order to store when the user arranged <paramref name="arranged"/>: empty when it is the default order, so the destinations keep asking
        /// for their position. Names of the stored order which aren't arranged (e.g. of a plugin which isn't loaded) stay, after the name before them.
        /// </summary>
        /// <param name="arranged">The designations in the order of the user</param>
        /// <param name="defaultOrder">The same designations in the default order</param>
        /// <param name="stored">The stored order, can be null</param>
        public static List<string> OrderToStore(IReadOnlyList<string> arranged, IReadOnlyList<string> defaultOrder, IReadOnlyList<string> stored)
        {
            var arrangedNames = Names(arranged).ToList();
            if (arrangedNames.SequenceEqual(Names(defaultOrder), StringComparer.OrdinalIgnoreCase))
            {
                return new List<string>();
            }

            return Merge(arrangedNames, stored ?? Array.Empty<string>());
        }

        private static IEnumerable<string> Names(IEnumerable<string> names) =>
            (names ?? Enumerable.Empty<string>()).Select(name => name?.Trim()).Where(name => !string.IsNullOrEmpty(name));
    }
}
