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
using Dapplo.Ini;
using Greenshot.Base.Capturing;
using Greenshot.Base.Core;
using Xunit;

namespace Greenshot.Tests.Capturing
{
    /// <summary>
    /// The list of programs Greenshot never asks through UI Automation (UiAutomationExcludedProcesses)
    /// </summary>
    public class UiAutomationExclusionsTests
    {
        [Theory]
        [InlineData("notepad", "notepad")]
        [InlineData("notepad.exe", "notepad")]
        [InlineData("  \"Notepad.EXE\" ", "Notepad")]
        [InlineData("", "")]
        [InlineData(null, "")]
        public void Normalize_RemovesQuotesSpacesAndExe(string input, string expected)
        {
            Assert.Equal(expected, UiAutomationExclusions.Normalize(input));
        }

        [Fact]
        public void IsExcluded_MatchesTheProcessNameWithOrWithoutExeIgnoringCase()
        {
            var config = IniConfigRegistry.GetSection<ICoreConfiguration>();
            var before = config.UiAutomationExcludedProcesses;
            try
            {
                config.UiAutomationExcludedProcesses = new List<string> { "SomeDictionary.exe" };
                Assert.True(UiAutomationExclusions.IsExcluded("somedictionary"));
                Assert.True(UiAutomationExclusions.IsExcluded("SOMEDICTIONARY.EXE"));
                Assert.False(UiAutomationExclusions.IsExcluded("SomeDictionaryHelper"));
                Assert.False(UiAutomationExclusions.IsExcluded(""));
            }
            finally
            {
                config.UiAutomationExcludedProcesses = before;
            }
        }

        [Fact]
        public void IsExcluded_EmptyListExcludesNothing()
        {
            var config = IniConfigRegistry.GetSection<ICoreConfiguration>();
            var before = config.UiAutomationExcludedProcesses;
            try
            {
                config.UiAutomationExcludedProcesses = new List<string>();
                Assert.False(UiAutomationExclusions.IsExcluded("notepad"));
            }
            finally
            {
                config.UiAutomationExcludedProcesses = before;
            }
        }
    }
}
