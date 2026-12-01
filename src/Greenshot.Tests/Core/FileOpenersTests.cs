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
using Greenshot.Base.Core;
using Greenshot.Base.Core.FileFormat;
using Greenshot.Base.Interfaces;
using Greenshot.Editor.FileFormatHandlers;
using Xunit;

namespace Greenshot.Tests.Core
{
    [Collection(TestCollections.RecipeManager)]
    public class FileOpenersTests
    {
        private sealed class Opener : IFileOpener
        {
            public Opener(params string[] extensions)
            {
                FileFormats = new[] { new FileFormatDefinition("opener-test", extensions, extensions, extensions[0], "application/x-greenshot-test", null, "Test document") };
            }

            public IReadOnlyCollection<FileFormatDefinition> FileFormats { get; }

            public void Open(string path)
            {
            }
        }

        [Fact]
        public void AnImageExtension_StaysAnImage_EvenWhenAPluginClaimsIt()
        {
            var images = new IconFileFormatHandler();
            var opener = new Opener("gstestdoc", "ico");
            SimpleServiceProvider.Current.AddService<IFileFormatHandler>(images);
            SimpleServiceProvider.Current.AddService<IFileOpener>(opener);
            try
            {
                Assert.Same(opener, FileOpeners.For(".gstestdoc"));
                Assert.Same(opener, FileOpeners.For("GSTESTDOC"));
                Assert.Null(FileOpeners.For(".ico"));
                Assert.Null(FileOpeners.For(""));
                Assert.Contains(FileOpeners.AllFileFormats(), format => format.Id == "opener-test");
            }
            finally
            {
                SimpleServiceProvider.Current.RemoveService<IFileOpener>(opener);
                SimpleServiceProvider.Current.RemoveService<IFileFormatHandler>(images);
            }
        }
    }
}
