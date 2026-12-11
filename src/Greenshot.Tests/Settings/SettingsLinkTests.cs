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
using Dapplo.Ini;
using Dapplo.Ini.Interfaces;
using Greenshot.Base.Core;
using Greenshot.Plugin.ExternalCommand;
using Greenshot.Settings;
using Xunit;

namespace Greenshot.Tests.Settings
{
    /// <summary>
    /// What a greenshot:config link may change, read without changing anything
    /// </summary>
    public class SettingsLinkTests
    {
        private static IReadOnlyList<IIniSection> Sections => new IIniSection[]
        {
            IniConfigRegistry.GetSection<ICoreConfiguration>(),
            IniConfigHelper.EnsureSection<IExternalCommandConfiguration>(() => new ExternalCommandConfigurationImpl())
        };

        private static SettingsLinkChange ReadOne(string name, string value) =>
            SettingsLink.Read(new[] { new KeyValuePair<string, string>(name, value) }, Sections).Single();

        [Fact]
        public void Read_Bool_IsWrittenAsTheIniWritesIt_AndNamedAsTheSection()
        {
            var change = ReadOne("core.readapplicationtext", "false");
            Assert.Null(change.Problem);
            Assert.Equal("Core.ReadApplicationText", change.Name);
            Assert.Equal("False", change.NewValue);
            Assert.False(string.IsNullOrEmpty(change.Description));
        }

        [Fact]
        public void Read_UiAutomationExcludedProcesses_CanBeSetByALink()
        {
            var change = ReadOne("Core.UiAutomationExcludedProcesses", "someprogram,otherprogram");
            Assert.Null(change.Problem);
            Assert.Equal("Core.UiAutomationExcludedProcesses", change.Name);
            Assert.Contains("someprogram", change.NewValue);
            Assert.Contains("otherprogram", change.NewValue);
        }

        [Fact]
        public void Read_InvalidValue_IsNotChanged()
        {
            var change = ReadOne("Core.ReadApplicationText", "maybe");
            Assert.NotNull(change.Problem);
            Assert.False(change.WillChange);
        }

        [Theory]
        [InlineData("Core.AllowSettingsLinks", "True")]
        [InlineData("Core.AiToolsEnabled", "True")]
        [InlineData("Core.PluginApprovedHashes", "abc")]
        [InlineData("Core.UseProxy", "False")]
        [InlineData("ExternalCommand.DisabledCommands", "Paint")]
        public void Read_SettingsALinkMustNotChange_AreRefused(string name, string value)
        {
            var change = ReadOne(name, value);
            Assert.NotNull(change.Key);
            Assert.NotNull(change.Problem);
            Assert.False(change.WillChange);
        }

        [Theory]
        [InlineData("ReadApplicationText")]
        [InlineData("Core.")]
        [InlineData("Core.NoSuchSetting")]
        [InlineData("NoSuchSection.ReadApplicationText")]
        public void Read_UnknownSettings_AreRefused(string name)
        {
            var change = ReadOne(name, "False");
            Assert.Null(change.Key);
            Assert.NotNull(change.Problem);
            Assert.False(change.WillChange);
        }

        [Fact]
        public void Read_EmptyValue_MeansTheDefault()
        {
            var change = ReadOne("Core.ReadApplicationText", "");
            Assert.Null(change.Problem);
            Assert.Null(change.NewValue);
        }

        [Fact]
        public void Read_TooManySettings_AreCut()
        {
            var parameters = Enumerable.Range(0, SettingsLink.MaxSettings + 5).Select(i => new KeyValuePair<string, string>($"Core.Setting{i}", "1"));
            var changes = SettingsLink.Read(parameters, Sections);
            Assert.Equal(SettingsLink.MaxSettings + 1, changes.Count);
            Assert.NotNull(changes.Last().Problem);
        }

        [Fact]
        public void Read_SettingWithoutUserValue_ShowsTheDefaultThatApplies()
        {
            var config = IniConfigRegistry.GetSection<ICoreConfiguration>();
            bool before = config.ReadApplicationText;
            bool wasUser = config.IsUserValue(nameof(ICoreConfiguration.ReadApplicationText));
            try
            {
                config.ResetKey(nameof(ICoreConfiguration.ReadApplicationText));
                var change = ReadOne("Core.ReadApplicationText", "False");
                Assert.True(change.CurrentIsDefault);
                Assert.Equal("True", change.CurrentValue);
                string text = SettingsLink.DescribeChange(change);
                Assert.Contains("Now: not set, so the default applies: True", text);
                Assert.Contains("New: False", text);
            }
            finally
            {
                if (wasUser)
                {
                    config.ReadApplicationText = before;
                }
            }
        }

        [Fact]
        public void DescribeChange_EmptyValueOfAUserSetting_ShowsTheDefault()
        {
            var config = IniConfigRegistry.GetSection<ICoreConfiguration>();
            bool before = config.ReadApplicationText;
            try
            {
                config.ReadApplicationText = false;
                var change = ReadOne("Core.ReadApplicationText", "");
                Assert.False(change.CurrentIsDefault);
                Assert.Equal("True", change.DefaultValue);
                Assert.Contains("New: not set, so the default applies: True", SettingsLink.DescribeChange(change));
            }
            finally
            {
                config.ReadApplicationText = before;
            }
        }

        [Fact]
        public void DescribeChange_ShowsDescriptionNowAndNew()
        {
            var change = ReadOne("Core.ReadApplicationText", "False");
            string text = SettingsLink.DescribeChange(change);
            Assert.Contains(change.Description, text);
            Assert.Contains("Now: ", text);
            Assert.True(change.IsUnchanged ? text.Contains("Not changed") : text.Contains("New: False"));
        }
    }
}
