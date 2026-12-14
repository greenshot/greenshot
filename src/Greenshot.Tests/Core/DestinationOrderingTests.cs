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

using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Greenshot.Base.Core;
using Greenshot.Base.Interfaces;
using Xunit;

namespace Greenshot.Tests.Core
{
    public class DestinationOrderingTests
    {
        private sealed class TestDestination : DestinationBase
        {
            public TestDestination(string designation, int priority)
            {
                Designation = designation;
                Descriptor = new DestinationDescriptor(designation, priority);
            }

            public override string Designation { get; }

            public override DestinationDescriptor Descriptor { get; }

            public override Task<ExportResult> ExportAsync(ExportRequest request, CancellationToken cancellationToken) => Task.FromResult(ExportResult.Declined);
        }

        // Default order: Editor (1), Clipboard (2), File (3), Printer (4)
        private static readonly IDestination[] Destinations =
        {
            new TestDestination("Printer", 4),
            new TestDestination("File", 3),
            new TestDestination("Editor", 1),
            new TestDestination("Clipboard", 2)
        };

        private static List<string> Sorted(params string[] order) =>
            DestinationOrdering.Sort(Destinations, order).Select(d => d.Designation).ToList();

        [Fact]
        public void Sort_WithoutOrder_IsTheDefaultOrder()
        {
            Assert.Equal(new[] { "Editor", "Clipboard", "File", "Printer" }, Sorted());
            Assert.Equal(new[] { "Editor", "Clipboard", "File", "Printer" }, DestinationOrdering.Sort(Destinations, (IEnumerable<string>)null).Select(d => d.Designation));
        }

        [Fact]
        public void Sort_FollowsTheOrderOfTheUser()
        {
            Assert.Equal(new[] { "Printer", "File", "Clipboard", "Editor" }, Sorted("Printer", "File", "Clipboard", "Editor"));
        }

        [Fact]
        public void Sort_IgnoresCaseUnknownNamesAndDoubles()
        {
            Assert.Equal(new[] { "Printer", "Editor", "Clipboard", "File" }, Sorted("printer", "Box", "EDITOR", "Printer", " ", "Clipboard", "File"));
        }

        [Fact]
        public void Sort_PutsANewDestinationAfterItsDefaultPredecessor()
        {
            // File isn't in the order (e.g. its plugin was installed later): after Clipboard, as by default
            Assert.Equal(new[] { "Printer", "Clipboard", "File", "Editor" }, Sorted("Printer", "Clipboard", "Editor"));
        }

        [Fact]
        public void Sort_PutsANewFirstDestinationAtTheStart()
        {
            Assert.Equal(new[] { "Editor", "Printer", "File", "Clipboard" }, Sorted("Printer", "File", "Clipboard"));
        }

        [Fact]
        public void Sort_WithTheConfiguration_UsesDestinationOrder()
        {
            TestEnvironment.EnsureInitialized();
            var config = new CoreConfigurationImpl();
            config.ResetToDefaults();
            config.DestinationOrder = new List<string> { "File", "Editor" };
            // Clipboard follows Editor by default, Printer follows File
            Assert.Equal(new[] { "File", "Printer", "Editor", "Clipboard" }, DestinationOrdering.Sort(Destinations, config).Select(d => d.Designation));
        }

        [Fact]
        public void Merge_KeepsSecondaryNamesAfterTheirPredecessor()
        {
            var merged = DestinationOrdering.Merge(new[] { "C", "A" }, new[] { "A", "X", "B", "C", "Y" });
            Assert.Equal(new[] { "C", "Y", "A", "X", "B" }, merged);
        }

        [Fact]
        public void OrderToStore_TheDefaultOrderIsEmpty()
        {
            Assert.Empty(DestinationOrdering.OrderToStore(new[] { "Editor", "File" }, new[] { "Editor", "File" }, new[] { "File", "Box", "Editor" }));
        }

        [Fact]
        public void OrderToStore_KeepsNamesWhichAreNotThere()
        {
            // Box isn't loaded right now, it keeps its place after File
            var stored = DestinationOrdering.OrderToStore(new[] { "Editor", "File", "Printer" }, new[] { "Printer", "File", "Editor" }, new[] { "File", "Box", "Editor" });
            Assert.Equal(new[] { "Editor", "File", "Box", "Printer" }, stored);
        }
    }
}
