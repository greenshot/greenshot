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
using System.IO;
using System.Linq;
using Greenshot.Plugin.Stamps.Library;
using Xunit;

namespace Greenshot.Tests.Stamps
{
    /// <summary>
    /// The stamps for other parts than the editor (IStampProvider), on the library of the Stamps plugin
    /// </summary>
    public sealed class StampProviderTests : IDisposable
    {
        private readonly string _directory = Path.Combine(Path.GetTempPath(), $"greenshot_stamp_provider_test_{Guid.NewGuid():N}");

        public StampProviderTests()
        {
            Directory.CreateDirectory(Path.Combine(_directory, "Arrows"));
            File.WriteAllBytes(Path.Combine(_directory, "Check.png"), new byte[] { 1, 2, 3 });
            File.WriteAllBytes(Path.Combine(_directory, "Arrows", "Left.svg"), new byte[] { 1, 2, 3 });
        }

        public void Dispose()
        {
            if (Directory.Exists(_directory))
            {
                Directory.Delete(_directory, true);
            }
        }

        private StampProvider CreateProvider()
        {
            var library = new StampLibrary(_directory, new[] { ".png", ".svg" });
            library.Load();
            return new StampProvider(() => library);
        }

        [Fact]
        public void GetStamps_GivesKeyNameAndCategory()
        {
            var stamps = CreateProvider().GetStamps();

            Assert.Equal(new[] { "Check", "Left" }, stamps.Select(stamp => stamp.Name));
            Assert.Equal(new[] { string.Empty, "Arrows" }, stamps.Select(stamp => stamp.Category));
            Assert.Equal("Arrows/Left.svg", stamps[1].Key);
        }

        [Fact]
        public void ViewModel_WithoutEditor_CantInsert()
        {
            var library = new StampLibrary(_directory, new[] { ".png", ".svg" });
            library.Load();
            using var viewModel = new Greenshot.Plugin.Stamps.ViewModels.StampsViewModel(library, null);

            Assert.False(viewModel.IsInEditor);
            Assert.False(viewModel.CanInsert);
        }

        [Fact]
        public void CreateImage_UnknownStamp_IsNull()
        {
            Assert.Null(CreateProvider().CreateImage("Gone.png", 64));
        }
    }
}
