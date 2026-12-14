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
using System.Security.Cryptography;
using System.Text;
using Greenshot.Base.Http;
using Xunit;

namespace Greenshot.Tests.Http
{
    /// <summary>
    /// A downloaded file is used only as checked: held open against changes while it is loaded
    /// </summary>
    public class DownloadFolderTests : IDisposable
    {
        private readonly string _directory = Path.Combine(Path.GetTempPath(), "greenshot-download-" + Guid.NewGuid().ToString("N"));

        private DownloadFile Write(string name, string content)
        {
            Directory.CreateDirectory(_directory);
            byte[] bytes = Encoding.UTF8.GetBytes(content);
            File.WriteAllBytes(Path.Combine(_directory, name), bytes);
            using var sha = SHA256.Create();
            string hash = string.Concat(sha.ComputeHash(bytes).Select(b => b.ToString("x2")));
            return new DownloadFile(name, "https://example.invalid/" + name, null, bytes.Length, bytes.Length, hash);
        }

        [Fact]
        public void OpenChecked_TheExpectedFile_IsHeldAgainstChanges()
        {
            var file = Write("native.dll", "the expected content");
            var folder = new DownloadFolder(_directory, () => new[] { file });
            using (var held = folder.OpenChecked(file))
            {
                Assert.NotNull(held);
                // Others can read it (the loader), but not replace it
                using (File.OpenRead(folder.PathOf(file.Name)))
                {
                }
                Assert.ThrowsAny<IOException>(() => File.WriteAllText(folder.PathOf(file.Name), "something else"));
            }
            File.WriteAllText(folder.PathOf(file.Name), "free again");
        }

        [Fact]
        public void OpenChecked_AChangedOrMissingFile_IsNotUsed()
        {
            var file = Write("native.dll", "the expected content");
            var folder = new DownloadFolder(_directory, () => new[] { file });
            File.WriteAllText(folder.PathOf(file.Name), "the expected contenT");
            Assert.Null(folder.OpenChecked(file));
            File.Delete(folder.PathOf(file.Name));
            Assert.Null(folder.OpenChecked(file));
        }

        public void Dispose()
        {
            if (Directory.Exists(_directory)) Directory.Delete(_directory, true);
        }
    }
}
