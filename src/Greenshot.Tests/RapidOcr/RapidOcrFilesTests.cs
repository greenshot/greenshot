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
using System.Net;
using System.Net.Http;
using System.Threading.Tasks;
using Greenshot.Base.Http;
using Greenshot.Plugin.RapidOcr;
using Greenshot.Plugin.RapidOcr.Files;
using Xunit;

namespace Greenshot.Tests.RapidOcr
{
    /// <summary>
    /// Which files the chosen models need, and what a download of them transfers
    /// </summary>
    public class RapidOcrFilesTests : IDisposable
    {
        private readonly string _directory = Path.Combine(Path.GetTempPath(), "greenshot-rapidocr-" + Guid.NewGuid().ToString("N"));

        [Theory]
        [InlineData(RapidOcrModels.Accurate, RapidOcrFiles.AccurateRecognitionFile, RapidOcrFiles.FastRecognitionFile)]
        [InlineData(RapidOcrModels.Fast, RapidOcrFiles.FastRecognitionFile, RapidOcrFiles.AccurateRecognitionFile)]
        public void Needed_FollowsTheChosenModels(RapidOcrModels models, string recognition, string other)
        {
            var files = new RapidOcrFiles(_directory, () => models);
            var names = files.Needed.Select(file => file.Name).ToList();

            Assert.Equal(recognition, files.RecognitionFile);
            Assert.Contains(recognition, names);
            Assert.DoesNotContain(other, names);
            Assert.Contains(RapidOcrFiles.DetectionFile, names);
            Assert.Contains(RapidOcrFiles.OnnxRuntimeFile, names);
        }

        [Fact]
        public void WithoutChoice_TheAccurateModelsAreNeeded()
        {
            Assert.Equal(RapidOcrFiles.AccurateRecognitionFile, new RapidOcrFiles(_directory).RecognitionFile);
        }

        [Fact]
        public void OtherModels_NeedOnlyTheirRecognitionFile()
        {
            var models = RapidOcrModels.Accurate;
            var files = new RapidOcrFiles(_directory, () => models);
            Directory.CreateDirectory(_directory);
            foreach (var file in files.Needed)
            {
                using var stream = File.Create(files.PathOf(file.Name));
                stream.SetLength(file.Size);
            }
            Assert.True(files.AreComplete);
            Assert.Equal(0, files.DownloadMegabytes);

            models = RapidOcrModels.Fast;
            var fast = files.Needed.Single(file => file.Name == RapidOcrFiles.FastRecognitionFile);

            Assert.False(files.AreComplete);
            Assert.Equal(fast.TransferSize / 1024.0 / 1024.0, files.DownloadMegabytes, 6);
        }

        /// <summary>
        /// The model files on Greenshot's release have the size and SHA-256 the plugin expects, only with GREENSHOT_RAPIDOCR_ONLINE
        /// set (it downloads about 29 MB)
        /// </summary>
        [Fact]
        public async Task Models_FromTheRelease_HaveTheExpectedHash()
        {
            Assert.SkipWhen(string.IsNullOrEmpty(Environment.GetEnvironmentVariable("GREENSHOT_RAPIDOCR_ONLINE")), "Set GREENSHOT_RAPIDOCR_ONLINE to download");
            // As Greenshot itself does at its start: .NET Framework may otherwise not offer TLS 1.2 to GitHub
            ServicePointManager.SecurityProtocol = SecurityProtocolType.Tls12 | SecurityProtocolType.Tls13;
            var files = new RapidOcrFiles(_directory);
            Directory.CreateDirectory(_directory);
            foreach (var file in RapidOcrFiles.All.Where(file => file.ZipEntry == null))
            {
                using (var stream = File.Create(files.PathOf(file.Name)))
                {
                    await HttpService.Current.CopyToAsync(new HttpRequestMessage(HttpMethod.Get, file.Url), stream, null, TestContext.Current.CancellationToken);
                }
                Assert.True(files.IsValid(file), file.Name);
            }
        }

        public void Dispose()
        {
            if (Directory.Exists(_directory)) Directory.Delete(_directory, true);
        }
    }
}
