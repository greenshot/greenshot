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
using Greenshot.Base.Core;

namespace Greenshot.Settings.ViewModels
{
    /// <summary>
    /// The order of the destinations on the Destinations tab: the user moves the tiles of the registered destinations (drag and drop, Alt and the arrow keys),
    /// OK stores it in DestinationOrder, see <see cref="DestinationOrdering"/>. The rows of destinations which aren't registered stay at the end.
    /// </summary>
    public partial class SettingsViewModel
    {
        /// <summary>
        /// The order when the window opened, OK without a move leaves the setting alone
        /// </summary>
        private List<string> _initialDestinationOrder = new List<string>();

        /// <summary>
        /// The rows which can be moved: the registered destinations, they come first
        /// </summary>
        private List<DestinationViewModel> OrderableDestinations() =>
            Destinations?.Where(item => item.Destination != null).ToList() ?? new List<DestinationViewModel>();

        private static List<string> Designations(IEnumerable<DestinationViewModel> items) => items.Select(item => item.Designation).ToList();

        private List<string> DefaultDestinationOrder() =>
            Designations(OrderableDestinations().OrderBy(item => item.Destination, DestinationComparer.Instance));

        /// <summary>
        /// Called after the rows are filled
        /// </summary>
        private void InitializeDestinationOrder()
        {
            _initialDestinationOrder = Designations(OrderableDestinations());
            DestinationOrderChanged();
        }

        /// <summary>
        /// The numbers and the up / down buttons of the tiles follow the order
        /// </summary>
        private void DestinationOrderChanged()
        {
            var orderable = OrderableDestinations();
            foreach (var item in Destinations ?? Enumerable.Empty<DestinationViewModel>())
            {
                int index = orderable.IndexOf(item);
                item.Position = index + 1;
                item.CanMoveUp = index > 0;
                item.CanMoveDown = index >= 0 && index < orderable.Count - 1;
            }
            OnPropertyChanged(nameof(CanResetDestinationOrder));
        }

        /// <summary>
        /// The order isn't the default one, reset can do something
        /// </summary>
        public bool CanResetDestinationOrder =>
            !Designations(OrderableDestinations()).SequenceEqual(DefaultDestinationOrder(), StringComparer.OrdinalIgnoreCase);

        /// <summary>
        /// Move a registered destination to the place of another one (drag and drop)
        /// </summary>
        /// <returns>true when it moved</returns>
        public bool MoveDestination(DestinationViewModel item, DestinationViewModel target)
        {
            var orderable = OrderableDestinations();
            if (item == null || target == null || ReferenceEquals(item, target) || !orderable.Contains(item) || !orderable.Contains(target))
            {
                return false;
            }

            Destinations.Move(Destinations.IndexOf(item), Destinations.IndexOf(target));
            DestinationOrderChanged();
            return true;
        }

        /// <summary>
        /// Move a registered destination one place up (negative) or down (positive)
        /// </summary>
        /// <returns>true when it moved, false at the start or the end</returns>
        public bool MoveDestination(DestinationViewModel item, int offset)
        {
            var orderable = OrderableDestinations();
            int index = orderable.IndexOf(item);
            int newIndex = index + Math.Sign(offset);
            if (index < 0 || offset == 0 || newIndex < 0 || newIndex >= orderable.Count)
            {
                return false;
            }

            return MoveDestination(item, orderable[newIndex]);
        }

        /// <summary>
        /// Back to the order the destinations ask for
        /// </summary>
        public void ResetDestinationOrder()
        {
            var defaultOrder = OrderableDestinations().OrderBy(item => item.Destination, DestinationComparer.Instance).ToList();
            for (int i = 0; i < defaultOrder.Count; i++)
            {
                int current = Destinations.IndexOf(defaultOrder[i]);
                if (current != i)
                {
                    Destinations.Move(current, i);
                }
            }
            DestinationOrderChanged();
        }

        /// <summary>
        /// Store the order, only when the user moved something: the default order stores an empty list
        /// </summary>
        public void SaveDestinationOrder()
        {
            var arranged = Designations(OrderableDestinations());
            if (arranged.SequenceEqual(_initialDestinationOrder, StringComparer.OrdinalIgnoreCase))
            {
                return;
            }

            CoreConfiguration.DestinationOrder = DestinationOrdering.OrderToStore(arranged, DefaultDestinationOrder(), CoreConfiguration.DestinationOrder);
        }
    }
}
