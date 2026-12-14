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


using System.Windows;
using Greenshot.Base.Languages;
using Greenshot.Plugin.Stamps.Library;
using Greenshot.Plugin.Stamps.ViewModels;

namespace Greenshot.Plugin.Stamps.Views;

/// <summary>
/// The stamps in a window of their own, to manage them without the editor (e.g. from GreenBoard): the same view as the editor
/// panel, without inserting
/// </summary>
internal sealed class StampsWindow : Window
{
    private static StampsWindow _current;
    private readonly StampsViewModel _viewModel;

    private StampsWindow(StampLibrary library)
    {
        _viewModel = new StampsViewModel(library, null);
        var view = new StampsView { DataContext = _viewModel };
        // Esc closes the window
        view.CloseRequested += (_, _) => Close();
        Title = Texts.Get<IStampsLanguage>().Title;
        Content = view;
        Width = 460;
        Height = 640;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
    }

    /// <summary>
    /// Show the window, or bring the open one to the front. On the UI thread.
    /// </summary>
    /// <param name="library">the stamps folder</param>
    /// <param name="owner">the window it belongs to, null for none</param>
    public static void Show(StampLibrary library, Window owner)
    {
        if (_current == null)
        {
            _current = new StampsWindow(library);
            if (owner == null)
            {
                _current.WindowStartupLocation = WindowStartupLocation.CenterScreen;
            }
            else
            {
                _current.Owner = owner;
            }
            _current.Show();
        }
        _current.Activate();
    }

    protected override void OnClosed(System.EventArgs e)
    {
        base.OnClosed(e);
        _viewModel.Dispose();
        if (_current == this)
        {
            _current = null;
        }
    }
}
