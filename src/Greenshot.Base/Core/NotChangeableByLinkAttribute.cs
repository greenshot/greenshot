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

namespace Greenshot.Base.Core;

/// <summary>
/// A setting, or every setting of a section, which a greenshot:config link can't change: what decides what Greenshot loads,
/// runs, trusts or where it sends captures and credentials, and the switch for the links itself. The user changes these only in
/// the settings or in greenshot.ini.
/// </summary>
[AttributeUsage(AttributeTargets.Property | AttributeTargets.Interface, Inherited = true)]
public sealed class NotChangeableByLinkAttribute : Attribute
{
}
