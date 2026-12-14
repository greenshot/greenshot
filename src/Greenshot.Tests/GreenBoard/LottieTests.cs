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
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Text.Json.Nodes;
using System.Windows;
using Greenshot.Plugin.GreenBoard.Lottie;
using Xunit;

namespace Greenshot.Tests.GreenBoard
{
    /// <summary>
    /// The Lottie parts of GreenBoard which don't need Skia: quick animation settings, places, .lottie files and Greenshot's own animations
    /// </summary>
    public class LottieTests
    {
        [Fact]
        public void QuickAnimation_RoundTripsThroughTheIni()
        {
            var quick = new QuickAnimation("Party/confetti.lottie", QuickAnimationPlace.BottomRight, 30, true);

            var read = QuickAnimation.Parse(quick.ToString());

            Assert.Equal("Party/confetti.lottie", read.Animation);
            Assert.Equal(QuickAnimationPlace.BottomRight, read.Place);
            Assert.Equal(30, read.Size);
            Assert.True(read.Loop);
        }

        [Fact]
        public void QuickAnimation_FireworksAndCheerUntilChanged()
        {
            Assert.Equal(AnimationLibrary.OwnPrefix + "fireworks.json", QuickAnimation.Of(null, 1).Animation);
            Assert.False(QuickAnimation.Of(null, 1).Loop);
            Assert.Equal(AnimationLibrary.OwnPrefix + "cheer.json", QuickAnimation.Of(null, 2).Animation);
            Assert.Equal(QuickAnimationPlace.Whole, QuickAnimation.Of(null, 2).Place);
            Assert.Equal(string.Empty, QuickAnimation.Of(null, 3).Animation);
            // Cleared by the user: stays empty
            Assert.Equal(string.Empty, QuickAnimation.Of(new Dictionary<string, string> { ["1"] = "; Middle; 50; Once" }, 1).Animation);
        }

        [Theory]
        [InlineData("", 50)]
        [InlineData("x; Nowhere; 500", 100)]
        [InlineData("x; Top; 1", 5)]
        public void QuickAnimation_BadValues_FallBack(string value, int size)
        {
            var quick = QuickAnimation.Parse(value);
            Assert.Equal(size, quick.Size);
            Assert.False(quick.Loop);
        }

        [Fact]
        public void QuickAnimation_Places_StayOnTheMonitor()
        {
            var monitor = new Size(1920, 1080);
            var size = new Size(400, 300);
            Assert.Equal(new Point(760, 390), QuickAnimation.TopLeft(QuickAnimationPlace.Middle, monitor, size, default));
            Assert.Equal(new Point(1920 - 400 - 54, 54), QuickAnimation.TopLeft(QuickAnimationPlace.TopRight, monitor, size, default));
            // At the mouse, but not over the edge
            Assert.Equal(new Point(0, 1080 - 300), QuickAnimation.TopLeft(QuickAnimationPlace.Mouse, monitor, size, new Point(10, 1075)));
        }

        [Fact]
        public void QuickAnimation_WholeScreen_FitsTheMonitor()
        {
            var monitor = new Size(1920, 1200);
            var whole = new QuickAnimation("x.json", QuickAnimationPlace.Whole, 30, false);
            var size = QuickAnimation.SizeOn(whole, monitor, new Size(1920, 1080));
            Assert.Equal(new Size(1920, 1080), size);
            Assert.Equal(new Point(0, 60), QuickAnimation.TopLeft(QuickAnimationPlace.Whole, monitor, size, default));
            var corner = new QuickAnimation("x.json", QuickAnimationPlace.TopLeft, 50, false);
            Assert.Equal(new Size(800, 600), QuickAnimation.SizeOn(corner, monitor, new Size(800, 600)));
        }

        [Fact]
        public void DotLottie_PicturesBecomeDataUris()
        {
            var json = new JsonObject
            {
                ["v"] = "5.7.4",
                ["assets"] = new JsonArray(new JsonObject { ["id"] = "image_0", ["u"] = "/images/", ["p"] = "dot.png", ["e"] = 0 })
            };
            using var memory = new MemoryStream();
            using (var zip = new ZipArchive(memory, ZipArchiveMode.Create, true))
            {
                Write(zip, "manifest.json", "{\"animations\":[{\"id\":\"wave\"}]}");
                Write(zip, "animations/wave.json", json.ToJsonString());
                var picture = zip.CreateEntry("images/dot.png");
                using var stream = picture.Open();
                stream.Write(new byte[] { 1, 2, 3 }, 0, 3);
            }
            memory.Position = 0;
            using var read = new ZipArchive(memory, ZipArchiveMode.Read);

            var asset = JsonNode.Parse(LottieAnimation.FromDotLottie(read))!["assets"]![0]!;

            Assert.Equal("data:image/png;base64,AQID", asset["p"]!.GetValue<string>());
            Assert.Equal(1, asset["e"]!.GetValue<int>());
        }

        [Fact]
        public void DotLottie_WithoutAnimation_IsRefused()
        {
            using var memory = new MemoryStream();
            using (var zip = new ZipArchive(memory, ZipArchiveMode.Create, true))
            {
                Write(zip, "manifest.json", "{\"animations\":[]}");
            }
            memory.Position = 0;
            using var read = new ZipArchive(memory, ZipArchiveMode.Read);
            Assert.Throws<InvalidDataException>(() => LottieAnimation.FromDotLottie(read));
        }

        [Fact]
        public void OwnAnimations_AreEmbeddedLottieFiles()
        {
            var assembly = typeof(LottieAnimation).Assembly;
            var names = assembly.GetManifestResourceNames().Where(name => name.StartsWith("Greenshot.Plugin.GreenBoard.Animations.", StringComparison.Ordinal)).ToList();
            Assert.Contains("Greenshot.Plugin.GreenBoard.Animations.fireworks.json", names);
            foreach (string name in names)
            {
                using var stream = assembly.GetManifestResourceStream(name)!;
                using var reader = new StreamReader(stream, Encoding.UTF8);
                var root = JsonNode.Parse(reader.ReadToEnd())!;
                Assert.True(root["w"]!.GetValue<int>() > 0, name);
                Assert.True(root["op"]!.GetValue<double>() > root["ip"]!.GetValue<double>(), name);
                Assert.NotEmpty(root["layers"]!.AsArray());
            }
        }

        private static void Write(ZipArchive zip, string name, string text)
        {
            using var writer = new StreamWriter(zip.CreateEntry(name).Open(), new UTF8Encoding(false));
            writer.Write(text);
        }
    }
}
