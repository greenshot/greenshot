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
using System.ComponentModel;
using System.Linq;
using System.Reflection;
using Dapplo.Ini.Configuration;
using Dapplo.Ini.Converters;
using Dapplo.Ini.Interfaces;
using Dapplo.Ini.WindowsPolicies;
using Dapplo.Ini;
using Greenshot.Base.Core;
using Greenshot.Base.Definitions;
using Greenshot.Base.Expressions;
using Greenshot.Base.Interfaces;
using Greenshot.Base.Wpf.Views;
using log4net;

namespace Greenshot.Settings
{
    /// <summary>
    /// A setting a greenshot:config link wants to change, e.g. greenshot:config?Core.ReadApplicationText=False
    /// </summary>
    public sealed class SettingsLinkChange
    {
        /// <summary>The setting as the link names it, Section.Key</summary>
        public string Name { get; internal set; }

        /// <summary>The section, null when the link names none Greenshot has</summary>
        public IIniSection Section { get; internal set; }

        /// <summary>The key as the section spells it</summary>
        public string Key { get; internal set; }

        /// <summary>What the setting does (English, from the code)</summary>
        public string Description { get; internal set; }

        /// <summary>The value now, as greenshot.ini writes it</summary>
        public string CurrentValue { get; internal set; }

        /// <summary>The user set no value, the default applies (<see cref="CurrentValue"/> is the default then)</summary>
        public bool CurrentIsDefault { get; internal set; }

        /// <summary>The default of the setting as greenshot.ini writes it, null when unknown</summary>
        public string DefaultValue { get; internal set; }

        /// <summary>The value of the link, as greenshot.ini writes it; null: back to the default</summary>
        public string NewValue { get; internal set; }

        /// <summary>Why the setting isn't changed, null when it can be</summary>
        public string Problem { get; internal set; }

        /// <summary>The link sets the value the setting already has</summary>
        public bool IsUnchanged { get; internal set; }

        /// <summary>Confirming changes this setting</summary>
        public bool WillChange => Problem == null && !IsUnchanged;
    }

    /// <summary>
    /// greenshot:config?Section.Key=value&amp;...: settings a link may change, after the user confirmed every one of them. Only when the
    /// user switched it on (<see cref="ICoreConfiguration.AllowSettingsLinks"/>). Never changed by a link: settings fixed by the
    /// administrator (greenshot-fixed.ini, policies), runtime state (<see cref="NotAdministrableAttribute"/>), credentials, tokens
    /// and proxy (as for ${config.*}) and what decides what Greenshot loads, runs, trusts or where it sends data
    /// (<see cref="NotChangeableByLinkAttribute"/>). An empty value sets the default.
    /// </summary>
    public static class SettingsLink
    {
        private static readonly ILog Log = LogManager.GetLogger(typeof(SettingsLink));

        /// <summary>A link changes at most this many settings</summary>
        public const int MaxSettings = 50;

        /// <summary>
        /// The buttons react only after this time: the user reads what the link changes, a quick Enter or click doesn't confirm
        /// </summary>
        public static readonly TimeSpan ArmDelay = TimeSpan.FromSeconds(3);

        /// <summary>
        /// Show every setting of the link with its description, current and new value, and change them when the user confirms
        /// (on the UI thread). The window is English only: the descriptions of the settings are.
        /// </summary>
        /// <param name="parameters">the query of the link</param>
        /// <param name="shell">opens the Expert settings when the links are off, can be null</param>
        public static void Ask(IEnumerable<KeyValuePair<string, string>> parameters, IGreenshotShell shell)
        {
            var config = IniConfigRegistry.Get();
            var coreConfiguration = IniConfigRegistry.GetSection<ICoreConfiguration>();
            var changes = Read(parameters, config.GetSections());
            bool allowed = coreConfiguration.AllowSettingsLinks;
            Log.Info($"A greenshot:config link asks to change {changes.Count} settings ({string.Join(", ", changes.Select(c => c.Name))}), links allowed: {allowed}");

            var approval = new DefinitionApproval
            {
                Title = "Change settings",
                Name = "Change Greenshot settings",
                Kind = "From a greenshot:config link"
            };
            foreach (var change in changes)
            {
                approval.With(change.Name, DescribeChange(change));
            }

            if (!allowed)
            {
                approval.Question = "Links can't change settings: this is switched off. To allow it, turn on \"Let greenshot:config links change settings\" in the Expert settings, then open the link again.";
                if (DefinitionApprovalWindow.Ask(null, approval, new[] { "Expert settings", "Close" }, TimeSpan.Zero) == 0)
                {
                    shell?.ShowSetting(null, "expert");
                }
                return;
            }

            int willChange = changes.Count(c => c.WillChange);
            if (willChange == 0)
            {
                approval.Question = "The link changes nothing: every setting below already has the value, or can't be changed by a link.";
                if (DefinitionApprovalWindow.Ask(null, approval, new[] { "Settings", "Close" }, TimeSpan.Zero) == 0)
                {
                    shell?.ShowSetting();
                }
                return;
            }

            approval.Question = willChange == 1
                ? "A link wants to change this setting. Only confirm when you trust where the link comes from."
                : $"A link wants to change these {willChange} settings. Only confirm when you trust where the link comes from.";
            approval.Notes.Add("You can change every setting back in the settings or in greenshot.ini.");
            if (DefinitionApprovalWindow.Ask(null, approval, new[] { "Change settings", "Cancel" }, ArmDelay) != 0)
            {
                Log.Info("The user didn't change the settings of the link");
                return;
            }

            int changed = Apply(changes);
            config.Save();
            Log.Info($"Changed {changed} settings from a greenshot:config link: {string.Join(", ", changes.Where(c => c.WillChange).Select(c => c.Name))}");
        }

        /// <summary>
        /// The text of a setting in the window: what it does, the value now and the new one, or why it doesn't change
        /// </summary>
        internal static string DescribeChange(SettingsLinkChange change)
        {
            var lines = new List<string>();
            if (!string.IsNullOrEmpty(change.Description))
            {
                lines.Add(change.Description);
            }
            if (change.Key != null)
            {
                lines.Add(change.CurrentIsDefault
                    ? $"Now: not set, so the default applies: {ShowValue(change.CurrentValue)}"
                    : $"Now: {ShowValue(change.CurrentValue)}");
            }
            if (change.Problem != null)
            {
                lines.Add($"Not changed: {change.Problem}");
            }
            else if (change.IsUnchanged)
            {
                lines.Add("Not changed: it already has this value");
            }
            else
            {
                lines.Add(change.NewValue != null
                    ? $"New: {ShowValue(change.NewValue)}"
                    : change.DefaultValue != null
                        ? $"New: not set, so the default applies: {ShowValue(change.DefaultValue)}"
                        : "New: not set, so the default applies");
            }
            return string.Join(Environment.NewLine, lines);
        }

        private static string ShowValue(string value) => string.IsNullOrEmpty(value) ? "(empty)" : value;

        /// <summary>
        /// Read what the link wants to change, nothing is changed yet
        /// </summary>
        /// <param name="parameters">the query of the link: Section.Key and value</param>
        /// <param name="sections">the sections of greenshot.ini</param>
        /// <returns>a change per parameter, in the order of the link</returns>
        public static IReadOnlyList<SettingsLinkChange> Read(IEnumerable<KeyValuePair<string, string>> parameters, IEnumerable<IIniSection> sections)
        {
            var sectionList = sections?.ToList() ?? new List<IIniSection>();
            var changes = new List<SettingsLinkChange>();
            foreach (var parameter in parameters ?? Enumerable.Empty<KeyValuePair<string, string>>())
            {
                if (changes.Count == MaxSettings)
                {
                    changes.Add(new SettingsLinkChange { Name = "…", Problem = $"A link changes at most {MaxSettings} settings, the others are left out" });
                    break;
                }
                changes.Add(ReadOne(parameter.Key?.Trim() ?? string.Empty, parameter.Value, sectionList));
            }
            return changes;
        }

        private static SettingsLinkChange ReadOne(string name, string value, IReadOnlyList<IIniSection> sections)
        {
            var change = new SettingsLinkChange { Name = name, NewValue = value };
            int dot = name.IndexOf('.');
            if (dot <= 0 || dot == name.Length - 1)
            {
                change.Problem = "Not a setting: a link names it as Section.Key, e.g. Core.ReadApplicationText";
                return change;
            }

            string sectionName = name.Substring(0, dot);
            string keyName = name.Substring(dot + 1);
            var section = sections.FirstOrDefault(s => string.Equals(s.SectionName, sectionName, StringComparison.OrdinalIgnoreCase));
            string key = section?.GetKeys().FirstOrDefault(k => string.Equals(k, keyName, StringComparison.OrdinalIgnoreCase));
            if (key == null)
            {
                change.Problem = "Greenshot has no such setting";
                return change;
            }

            change.Section = section;
            change.Key = key;
            change.Name = $"{section.SectionName}.{key}";
            change.Description = Describe(section, key);
            change.CurrentIsDefault = !section.IsUserValue(key);
            // Without a value of the user greenshot.ini has no raw value: show what applies instead of an empty value
            change.CurrentValue = change.CurrentIsDefault ? ValueAsIniWritesIt(section, key, section.GetValue(key)) ?? section.GetRawValue(key) : section.GetRawValue(key);
            change.DefaultValue = change.CurrentIsDefault ? change.CurrentValue : CompiledDefault(section, key);

            if (!IsChangeableByLink(section, key))
            {
                change.Problem = "A link can't change this setting, only the settings or greenshot.ini can";
                return change;
            }
            if (section.IsConstant(key))
            {
                change.Problem = "Fixed by the administrator";
                return change;
            }

            if (string.IsNullOrEmpty(value))
            {
                // Back to the default
                change.NewValue = null;
                change.IsUnchanged = !section.IsUserValue(key);
                return change;
            }

            var type = section.GetPropertyType(key);
            if (type != null && type != typeof(string))
            {
                var converter = ValueConverterRegistry.GetConverter(type);
                if (converter == null)
                {
                    change.Problem = "A link can't change this setting, only the settings or greenshot.ini can";
                    return change;
                }
                try
                {
                    // As greenshot.ini writes it, e.g. False instead of false
                    change.NewValue = converter.ConvertToString(converter.ConvertFromString(value)) ?? value;
                }
                catch (Exception ex) when (ex is FormatException or ArgumentException or OverflowException or InvalidCastException)
                {
                    change.Problem = $"Not a valid value: {ex.Message}";
                    return change;
                }
            }

            change.IsUnchanged = string.Equals(change.NewValue, change.CurrentValue, StringComparison.Ordinal);
            return change;
        }

        /// <summary>
        /// Change the settings the user confirmed; the caller saves greenshot.ini
        /// </summary>
        /// <param name="changes">what <see cref="Read"/> returned</param>
        /// <returns>how many settings were changed</returns>
        public static int Apply(IEnumerable<SettingsLinkChange> changes)
        {
            int changed = 0;
            foreach (var change in changes.Where(c => c.WillChange))
            {
                if (change.NewValue == null)
                {
                    change.Section.ResetKey(change.Key);
                }
                else
                {
                    change.Section.SetRawValue(change.Key, change.NewValue);
                }
                changed++;
            }
            return changed;
        }

        /// <summary>
        /// Can a link change the setting at all (not looking at the administrator)
        /// </summary>
        internal static bool IsChangeableByLink(IIniSection section, string key)
        {
            if (ConfigVariables.IsHidden(section.SectionName, key))
            {
                return false;
            }
            var sectionInterface = section.GetType().GetInterfaces().FirstOrDefault(i => i.GetProperty(key, BindingFlags.Public | BindingFlags.Instance) != null);
            var property = sectionInterface?.GetProperty(key, BindingFlags.Public | BindingFlags.Instance);
            if (property == null)
            {
                // Not a setting of the code (an unknown key in greenshot.ini)
                return false;
            }
            return !IsMarked(property) && !IsMarked(sectionInterface);
        }

        private static bool IsMarked(MemberInfo member) =>
            member.IsDefined(typeof(NotChangeableByLinkAttribute), true) || member.IsDefined(typeof(NotAdministrableAttribute), true);

        /// <summary>
        /// A value of the setting written as greenshot.ini writes it, null when it can't be written
        /// </summary>
        private static string ValueAsIniWritesIt(IIniSection section, string key, object value)
        {
            if (value == null)
            {
                return null;
            }
            if (value is string text)
            {
                return text;
            }
            var type = section.GetPropertyType(key);
            if (type == null || !type.IsInstanceOfType(value))
            {
                // e.g. a [DefaultValue] given as text for a list
                return Convert.ToString(value, System.Globalization.CultureInfo.InvariantCulture);
            }
            try
            {
                return ValueConverterRegistry.GetConverter(type)?.ConvertToString(value);
            }
            catch (Exception ex) when (ex is FormatException or ArgumentException or InvalidCastException or NotSupportedException)
            {
                return null;
            }
        }

        /// <summary>
        /// The default of the code ([DefaultValue] of the setting), what a link with an empty value goes back to; an administrator's
        /// defaults file or recommended policy can set another one
        /// </summary>
        private static string CompiledDefault(IIniSection section, string key)
        {
            var property = section.GetType().GetInterfaces().Select(i => i.GetProperty(key, BindingFlags.Public | BindingFlags.Instance)).FirstOrDefault(p => p != null);
            var attribute = property?.GetCustomAttribute<DefaultValueAttribute>();
            if (attribute == null)
            {
                // Without [DefaultValue] a list setting starts empty, other types aren't known here
                return property != null && typeof(System.Collections.IEnumerable).IsAssignableFrom(property.PropertyType) ? string.Empty : null;
            }
            return attribute.Value == null ? string.Empty : ValueAsIniWritesIt(section, key, attribute.Value) ?? attribute.Value.ToString();
        }

        private static string Describe(IIniSection section, string key)
        {
            if (section is IniSectionBase sectionBase && sectionBase.GetPropertyDescription(key) is { Length: > 0 } description)
            {
                return description;
            }
            var property = section.GetType().GetInterfaces().Select(i => i.GetProperty(key, BindingFlags.Public | BindingFlags.Instance)).FirstOrDefault(p => p != null);
            return property?.GetCustomAttribute<DescriptionAttribute>()?.Description ?? string.Empty;
        }
    }
}
