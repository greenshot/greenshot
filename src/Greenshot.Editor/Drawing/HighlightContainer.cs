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
using System.Globalization;
using System.Runtime.Serialization;
using Greenshot.Base.Interfaces;
using Greenshot.Base.Interfaces.Drawing;
using Greenshot.Editor.Drawing.Fields;
using Greenshot.Editor.Drawing.Filters;

namespace Greenshot.Editor.Drawing
{
    /// <summary>
    /// Description of ObfuscateContainer.
    /// </summary>
    [Serializable]
    public class HighlightContainer : FilterContainer
    {
        public HighlightContainer(ISurface parent) : base(parent)
        {
            Init();
        }

        /// <summary>
        /// Use settings from base, extend with our own field
        /// </summary>
        protected override void InitializeFields()
        {
            base.InitializeFields();
            AddField(GetType(), FieldType.PREPARED_FILTER_HIGHLIGHT, PreparedFilter.TEXT_HIGHTLIGHT);
        }

        protected override void OnDeserialized(StreamingContext context)
        {
            Init();
        }

        private void Init()
        {
            FieldChanged += HighlightContainer_OnFieldChanged;
            // A loaded container already has its filters, with the values from the file
            if (Filters.Count == 0)
            {
                ConfigurePreparedFilters();
            }

            CreateDefaultAdorners();
        }

        protected void HighlightContainer_OnFieldChanged(object sender, FieldChangedEventArgs e)
        {
            if (!sender.Equals(this))
            {
                return;
            }

            if (Equals(e.Field.FieldType, FieldType.PREPARED_FILTER_HIGHLIGHT))
            {
                ConfigurePreparedFilters();
            }
        }

        private void ConfigurePreparedFilters()
        {
            object fieldValue = GetFieldValue(FieldType.PREPARED_FILTER_HIGHLIGHT);

            // Guard against null value which can occur after undo operations
            if (fieldValue != null)
            {
                if (!TryGetPreparedFilter(fieldValue, out PreparedFilter preset))
                {
                    // Last-used values are persisted as objects and can come back with an
                    // unexpected type (for example, from an older or malformed settings file).
                    // Repair the field so both this container and the toolbar use the default.
                    preset = PreparedFilter.TEXT_HIGHTLIGHT;
                    SetFieldValue(FieldType.PREPARED_FILTER_HIGHLIGHT, preset);
                }

                while (Filters.Count > 0)
                {
                    Remove(Filters[0]);
                }

                switch (preset)
                {
                    case PreparedFilter.TEXT_HIGHTLIGHT:
                        Add(new HighlightFilter(this));
                        break;
                    case PreparedFilter.AREA_HIGHLIGHT:
                        var brightnessFilter = new BrightnessFilter(this)
                        {
                            Invert = true
                        };
                        Add(brightnessFilter);
                        var blurFilter = new BlurFilter(this)
                        {
                            Invert = true
                        };
                        Add(blurFilter);
                        break;
                    case PreparedFilter.GRAYSCALE:
                        AbstractFilter f = new GrayscaleFilter(this)
                        {
                            Invert = true
                        };
                        Add(f);
                        break;
                    case PreparedFilter.MAGNIFICATION:
                        Add(new MagnifierFilter(this));
                        break;
                }
            }
        }

        private static bool TryGetPreparedFilter(object fieldValue, out PreparedFilter preset)
        {
            bool isValid;
            if (fieldValue is PreparedFilter preparedFilter && Enum.IsDefined(typeof(PreparedFilter), preparedFilter))
            {
                preset = preparedFilter;
                isValid = true;
            }
            else
            {
                string value = fieldValue switch
                {
                    string stringValue => stringValue,
                    Enum enumValue => enumValue.ToString(),
                    byte or sbyte or short or ushort or int or uint or long or ulong =>
                        Convert.ToString(fieldValue, CultureInfo.InvariantCulture),
                    _ => null
                };

                isValid = Enum.TryParse(value, true, out preset) && Enum.IsDefined(typeof(PreparedFilter), preset);
                if (!isValid)
                {
                    preset = default;
                }
            }

            return isValid;
        }
    }
}
