/*
 * Greenshot - a free and open source screenshot tool
 * Copyright (C) 2007-2021 Thomas Braun, Jens Klingen, Robin Krom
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
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Dapplo.Ini;
using Dapplo.Windows.Common.Structs;
using Greenshot.Base;
using Greenshot.Base.Core;
using Greenshot.Plugin.Win10;
using Greenshot.Base.Interfaces.Ocr;
using Greenshot.Base.Interfaces;
using Greenshot.Base.Wpf;
using Greenshot.Capturing.Tools;
using Greenshot.Base.Controls;
using Greenshot.Helpers;
using Greenshot.Base.Languages;
using Greenshot.Recipes;
using Greenshot.Recipes.Triggers;
using Greenshot.Recipes.Views;
using Greenshot.Settings.ViewModels;
using Greenshot.Views;
#if !GREENSHOT_LIGHT
using Greenshot.Ai.Views;
using Greenshot.Plugins.Views;
#endif

namespace Greenshot.Settings.Views
{
    /// <summary>
    /// Interaction logic for SettingsWindow.xaml
    /// Modern WPF replacement for the Windows Forms SettingsForm
    /// </summary>
    public partial class SettingsWindow : Window
    {
        private static readonly log4net.ILog Log = log4net.LogManager.GetLogger(typeof(SettingsWindow));
        private readonly SettingsViewModel _viewModel;
        private bool _applied;

        public SettingsWindow(string initialPluginName = null, string initialTabName = null)
        {
            InitializeComponent();
            
            _viewModel = new SettingsViewModel();
            DataContext = _viewModel;
            Icon = _viewModel.WindowIcon;
            // The shared styles (GreenshotStyles.xaml, merged in the XAML) bind to the theme, a theme change needs nothing here

#if GREENSHOT_LIGHT
            // Greenshot Light has no plugins and no AI tools
            SettingsTabControl.Items.Remove(PluginsTabItem);
            SettingsTabControl.Items.Remove(AiToolsTabItem);
#else
            PluginsTabItem.Content = new PluginsSettingsPage();
            AiToolsTabItem.Content = new AiToolsSettingsPage();

            // Lazy plugin configuration: only select/load first plugin if the user navigates to the Plugins tab
            SettingsTabControl.SelectionChanged += (s, e) =>
            {
                if (SettingsTabControl.SelectedItem == PluginsTabItem && _viewModel.SelectedPlugin == null && _viewModel.Plugins?.Count > 0)
                {
                    _viewModel.SelectedPlugin = _viewModel.Plugins[0];
                }
            };
#endif

            if (!string.IsNullOrEmpty(initialTabName))
            {
                SelectTab(initialTabName);
            }
            if (!string.IsNullOrEmpty(initialPluginName))
            {
                SelectPlugin(initialPluginName);
            }
        }

        public void SelectTab(string tabName)
        {
            if (string.IsNullOrWhiteSpace(tabName)) return;

            string normalized = tabName.Trim().ToLowerInvariant();
            switch (normalized)
            {
                case "general":
                    SettingsTabControl.SelectedIndex = 0;
                    break;
                case "capture":
                    SettingsTabControl.SelectedIndex = 1;
                    break;
                case "output":
                    SettingsTabControl.SelectedIndex = 2;
                    break;
                case "destination":
                case "destinations":
                    SettingsTabControl.SelectedIndex = 3;
                    break;
                case "editor":
                    SettingsTabControl.SelectedIndex = 4;
                    break;
                case "printer":
                case "print":
                    SettingsTabControl.SelectedIndex = 5;
                    break;
                case "viewer":
                    SettingsTabControl.SelectedItem = ViewerTabItem;
                    break;
                case "plugin":
                case "plugins":
                    SettingsTabControl.SelectedItem = PluginsTabItem;
                    break;
                case "recipes":
                    // By name: the tabs before it are not always there
                    SettingsTabControl.SelectedItem = RecipesTabItem;
                    break;
                case "expert":
                case "expertsettings":
                    // By name: the AI tools and plugins tabs before it are not always there
                    if (_viewModel.IsExpertTabVisible)
                    {
                        SettingsTabControl.SelectedItem = ExpertTabItem;
                    }
                    break;
                default:
                    SelectPlugin(tabName);
                    break;
            }
        }

        public void SelectPlugin(string pluginName)
        {
#if !GREENSHOT_LIGHT
            if (string.IsNullOrWhiteSpace(pluginName)) return;
            SettingsTabControl.SelectedItem = PluginsTabItem;
            _viewModel.SelectPluginByName(pluginName);
#endif
        }

        protected override void OnSourceInitialized(EventArgs e)
        {
            base.OnSourceInitialized(e);
            ClampToWorkingArea();
        }

        private void ClampToWorkingArea()
        {
            try
            {
                // Get the working area of the screen the window is currently on
                var hwnd = new System.Windows.Interop.WindowInteropHelper(this).Handle;
                var screen = System.Windows.Forms.Screen.FromHandle(hwnd);
                var workArea = screen.WorkingArea;

                // Account for DPI scaling (WPF uses device-independent units at 96 DPI,
                // but Screen.WorkingArea returns physical pixels)
                var source = PresentationSource.FromVisual(this);
                double dpiScaleX = source?.CompositionTarget?.TransformFromDevice.M11 ?? 1.0;
                double dpiScaleY = source?.CompositionTarget?.TransformFromDevice.M22 ?? 1.0;

                double availableW = workArea.Width * dpiScaleX;
                double availableH = workArea.Height * dpiScaleY;

                // Clamp window size to available working area
                if (Width > availableW) Width = availableW;
                if (Height > availableH) Height = availableH;

                // Re-center within the working area
                Left = (workArea.Left * dpiScaleX) + (availableW - Width) / 2;
                Top = (workArea.Top * dpiScaleY) + (availableH - Height) / 2;
            }
            catch (Exception ex)
            {
                Log.Warn("Failed to clamp window to working area", ex);
            }
        }

        private void OkButton_Click(object sender, RoutedEventArgs e)
        {
            // A box with a value that can't be stored (red frame) keeps the window open: show that box instead
            if (FindInvalidInput(SettingsTabControl) is { } invalidInput)
            {
                ShowInput(invalidInput);
                return;
            }
            // "Send it to:" with nothing ticked: a capture would go nowhere, the tab says so in red
            if (_viewModel.IsSendToEmpty)
            {
                ShowInput(SendToRadioButton);
                return;
            }
            // A changed setting (a hotkey, a trigger's condition or the language): only the triggers which differ now are registered again
            if (SaveSettings())
            {
                TriggerManager.Instance.SyncRecipeTriggers(RecipeManager.Instance.GetAllRecipes());
            }

            var shell = SimpleServiceProvider.Current.GetInstance<IGreenshotShell>(isOptional: true);
            shell?.UpdateUi();

            DialogResult = true;
            Close();
        }

        /// <summary>
        /// The first element with a validation error, also on the tabs which aren't shown:
        /// their content is in the logical tree, the items of templates only in the visual tree
        /// </summary>
        private static FrameworkElement FindInvalidInput(DependencyObject root)
        {
            var visited = new HashSet<DependencyObject>();
            var pending = new Stack<DependencyObject>();
            pending.Push(root);
            while (pending.Count > 0)
            {
                var current = pending.Pop();
                if (!visited.Add(current))
                {
                    continue;
                }
                if (current is FrameworkElement element && Validation.GetHasError(element))
                {
                    return element;
                }
                foreach (var child in LogicalTreeHelper.GetChildren(current).OfType<DependencyObject>())
                {
                    pending.Push(child);
                }
                if (current is Visual or System.Windows.Media.Media3D.Visual3D)
                {
                    int count = VisualTreeHelper.GetChildrenCount(current);
                    for (int i = 0; i < count; i++)
                    {
                        pending.Push(VisualTreeHelper.GetChild(current, i));
                    }
                }
            }
            return null;
        }

        /// <summary>
        /// Selects the tab of the element and moves the focus to it
        /// </summary>
        private void ShowInput(FrameworkElement input)
        {
            DependencyObject current = input;
            while (current != null)
            {
                if (current is TabItem tabItem && SettingsTabControl.Items.Contains(tabItem))
                {
                    SettingsTabControl.SelectedItem = tabItem;
                    break;
                }
                current = LogicalTreeHelper.GetParent(current) ?? (current is Visual ? VisualTreeHelper.GetParent(current) : null);
            }
            // The tab content is laid out after the selection, focus then
            _ = Dispatcher.BeginInvoke(new Action(() =>
            {
                input.BringIntoView();
                input.Focus();
            }), System.Windows.Threading.DispatcherPriority.Input);
        }

        private void RemoveUiAutomationExcludedProcess_Click(object sender, RoutedEventArgs e)
        {
            if ((sender as FrameworkElement)?.DataContext is string processName)
            {
                _viewModel.UiAutomationExcludedProcesses.Remove(processName);
            }
        }

        private void AddUiAutomationExcludedProcess_Click(object sender, RoutedEventArgs e) => AddUiAutomationExcludedProcess();

        private void NewUiAutomationExcludedProcess_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Enter)
            {
                AddUiAutomationExcludedProcess();
                e.Handled = true;
            }
        }

        private void AddUiAutomationExcludedProcess()
        {
            // Several pasted at once are added one by one, like the AI tools exclusions
            foreach (string name in (_viewModel.NewUiAutomationExcludedProcess ?? string.Empty).Split(new[] { ',', ';' }, StringSplitOptions.RemoveEmptyEntries))
            {
                _viewModel.AddUiAutomationExcludedProcess(name);
            }
            _viewModel.NewUiAutomationExcludedProcess = string.Empty;
        }

        private void CheckForUpdatesNow_Click(object sender, RoutedEventArgs e) =>
            Base.Threading.AsyncCommand.Run(() => _viewModel.CheckForUpdatesNowAsync(), "Check for updates from the settings");

        private void UpdateDownload_Click(object sender, RoutedEventArgs e) => _viewModel.OpenUpdateDownloads();

        private void CancelButton_Click(object sender, RoutedEventArgs e)
        {
            // Don't save settings
            DialogResult = false;
            Close();
        }

        private void BrowseStorageLocation_Click(object sender, RoutedEventArgs e)
        {
            string selectedPath = FileDialogs.PickFolder(
                this,
                Texts.Settings.Storagelocation,
                Base.Expressions.OutputTemplates.RenderFolder(_viewModel.CoreConfiguration.OutputDirectory, Base.Expressions.VariableScope.Empty, out _));

            if (!string.IsNullOrEmpty(selectedPath))
            {
                // A folder in Pictures, Documents, ... is kept as ${user.pictures}\..., so it moves with that folder
                _viewModel.CoreConfiguration.OutputDirectory = Base.Expressions.OutputTemplates.FolderTemplateOf(selectedPath);
            }
        }

        private void ShowPatternHelp_Click(object sender, RoutedEventArgs e)
        {
            Base.Wpf.Views.ExpressionHelpWindow.ShowFor(Base.Expressions.ExpressionHelp.For(Base.Expressions.TemplatePurpose.FileName), this);
        }

        // The buttons change the size in steps of 4 pixels, the configuration keeps the value on a step
        private void IconSizeUp_Click(object sender, RoutedEventArgs e)
        {
            if (_viewModel.IconSize + CoreConfigurationImpl.IconSizeStep <= 256)
            {
                _viewModel.IconSize += CoreConfigurationImpl.IconSizeStep;
            }
        }

        private void IconSizeDown_Click(object sender, RoutedEventArgs e)
        {
            if (_viewModel.IconSize - CoreConfigurationImpl.IconSizeStep >= 16)
            {
                _viewModel.IconSize -= CoreConfigurationImpl.IconSizeStep;
            }
        }

        /// <summary>
        /// The lines for greenshot-fixed.ini with the check boxes of the destinations and plugins, also before OK
        /// </summary>
        internal void AdministratorSettings_Click(object sender, RoutedEventArgs e)
        {
            new AdministratorSettingsWindow(_viewModel) { Owner = this }.ShowDialog();
        }

        // The order of the destinations: the tiles of "Destinations Greenshot offers" are dragged, or moved with Alt+arrow keys
        private Point _destinationDragStart;
        private DestinationViewModel _destinationDragItem;

        private DestinationViewModel DestinationAt(DependencyObject element) =>
            element == null ? null : (ItemsControl.ContainerFromElement(OfferedDestinationsList, element) as FrameworkElement)?.DataContext as DestinationViewModel;

        private static T FindChild<T>(DependencyObject parent) where T : DependencyObject
        {
            for (int i = 0; parent != null && i < VisualTreeHelper.GetChildrenCount(parent); i++)
            {
                var child = VisualTreeHelper.GetChild(parent, i);
                if (child is T found)
                {
                    return found;
                }

                var inner = FindChild<T>(child);
                if (inner != null)
                {
                    return inner;
                }
            }
            return null;
        }

        /// <summary>
        /// The keyboard stays on the check box of the moved tile, its container is new after the move
        /// </summary>
        private void FocusDestinationTile(DestinationViewModel item)
        {
            _ = Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Input, new Action(() =>
            {
                var container = OfferedDestinationsList.ItemContainerGenerator.ContainerFromItem(item) as FrameworkElement;
                container?.BringIntoView();
                FindChild<CheckBox>(container)?.Focus();
            }));
        }

        /// <summary>
        /// Alt+Left / Alt+Up one place earlier, Alt+Right / Alt+Down one place later
        /// </summary>
        private void OfferedDestinations_PreviewKeyDown(object sender, KeyEventArgs e)
        {
            // With Alt the key comes as a system key
            var key = e.Key == Key.System ? e.SystemKey : e.Key;
            if ((Keyboard.Modifiers & ModifierKeys.Alt) == 0 || (key != Key.Up && key != Key.Down && key != Key.Left && key != Key.Right))
            {
                return;
            }

            e.Handled = true;
            var item = DestinationAt(e.OriginalSource as DependencyObject);
            if (item != null && _viewModel.MoveDestination(item, key == Key.Up || key == Key.Left ? -1 : 1))
            {
                FocusDestinationTile(item);
            }
        }

        private void DestinationOrderReset_Click(object sender, RoutedEventArgs e) => _viewModel.ResetDestinationOrder();

        private void DestinationTileMoveUp_Click(object sender, RoutedEventArgs e) => MoveDestinationTile(sender, -1);

        private void DestinationTileMoveDown_Click(object sender, RoutedEventArgs e) => MoveDestinationTile(sender, 1);

        /// <summary>
        /// The mini buttons of a tile, the keyboard goes to the check box of the moved tile
        /// </summary>
        private void MoveDestinationTile(object sender, int offset)
        {
            if ((sender as FrameworkElement)?.DataContext is DestinationViewModel item && _viewModel.MoveDestination(item, offset))
            {
                FocusDestinationTile(item);
            }
        }

        private void OfferedDestinations_PreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            _destinationDragStart = e.GetPosition(OfferedDestinationsList);
            // The mini buttons click, they don't drag
            var source = e.OriginalSource as DependencyObject;
            for (var element = source; element != null; element = element is Visual ? VisualTreeHelper.GetParent(element) : LogicalTreeHelper.GetParent(element))
            {
                if (element is System.Windows.Controls.Primitives.ButtonBase and not CheckBox)
                {
                    _destinationDragItem = null;
                    return;
                }
            }
            _destinationDragItem = DestinationAt(source);
        }

        private void OfferedDestinations_PreviewMouseMove(object sender, MouseEventArgs e)
        {
            if (e.LeftButton != MouseButtonState.Pressed || _destinationDragItem?.Destination == null)
            {
                return;
            }

            var moved = e.GetPosition(OfferedDestinationsList) - _destinationDragStart;
            if (Math.Abs(moved.X) < SystemParameters.MinimumHorizontalDragDistance && Math.Abs(moved.Y) < SystemParameters.MinimumVerticalDragDistance)
            {
                return;
            }

            var item = _destinationDragItem;
            _destinationDragItem = null;
            // The check box which got the mouse down must not toggle when the drag ends
            Mouse.Capture(null);
            DragDrop.DoDragDrop(OfferedDestinationsList, new DataObject(typeof(DestinationViewModel), item), DragDropEffects.Move);
        }

        /// <summary>
        /// The dragged tile moves along while it is dragged, so the tiles show where it goes
        /// </summary>
        private void OfferedDestinations_DragOver(object sender, DragEventArgs e)
        {
            e.Handled = true;
            if (e.Data.GetData(typeof(DestinationViewModel)) is not DestinationViewModel dragged)
            {
                e.Effects = DragDropEffects.None;
                return;
            }

            e.Effects = DragDropEffects.Move;
            _viewModel.MoveDestination(dragged, DestinationAt(e.OriginalSource as DependencyObject));
        }

        private void OfferedDestinations_Drop(object sender, DragEventArgs e)
        {
            e.Handled = true;
            if (e.Data.GetData(typeof(DestinationViewModel)) is DestinationViewModel dropped)
            {
                FocusDestinationTile(dropped);
            }
        }

        private void RemoveFixedCaptureSize_Click(object sender, RoutedEventArgs e)
        {
            if ((sender as FrameworkElement)?.DataContext is FixedCaptureSizeItem item)
            {
                _viewModel.FixedCaptureSizes.Remove(item);
            }
        }

        // A recent capture becomes one of your own sizes
        private void KeepFixedCaptureSize_Click(object sender, RoutedEventArgs e)
        {
            if ((sender as FrameworkElement)?.DataContext is FixedCaptureSizeItem item)
            {
                _viewModel.KeepRecentFixedCaptureSize(item);
            }
        }

        // The fixed capture size which the popup changes, null when it adds one
        private FixedCaptureSizeItem _changedFixedCaptureSize;

        private void AddFixedCaptureSize_Click(object sender, RoutedEventArgs e)
        {
            OpenFixedCaptureSizePopup(null, AddFixedCaptureSizeButton);
        }

        // A click on a size opens the popup with its values below it
        private void ChangeFixedCaptureSize_Click(object sender, RoutedEventArgs e)
        {
            if (sender is FrameworkElement element && element.DataContext is FixedCaptureSizeItem item)
            {
                OpenFixedCaptureSizePopup(item, element);
            }
        }

        /// <summary>
        /// The popup to add a size (empty) or to change one (with its values)
        /// </summary>
        private void OpenFixedCaptureSizePopup(FixedCaptureSizeItem item, UIElement target)
        {
            _changedFixedCaptureSize = item;
            var area = item?.Area ?? default;
            string Number(int value) => value.ToString(CultureInfo.CurrentCulture);
            FixedCaptureSizeWidth.Text = item == null ? string.Empty : Number(area.Size.Width);
            FixedCaptureSizeHeight.Text = item == null ? string.Empty : Number(area.Size.Height);
            FixedCaptureSizeX.Text = area.Offset is { } offsetX ? Number(offsetX.X) : string.Empty;
            FixedCaptureSizeY.Text = area.Offset is { } offsetY ? Number(offsetY.Y) : string.Empty;
            FixedCaptureSizeProgram.ItemsSource = SettingsViewModel.GetProgramsOfOpenWindows();
            FixedCaptureSizeProgram.Text = area.Program ?? string.Empty;
            // The screens connected now, and that of the entry
            var choices = SettingsViewModel.GetFixedCapturePlaceChoices(area.Monitor);
            FixedCaptureSizeRelativeTo.ItemsSource = choices;
            FixedCaptureSizeRelativeTo.SelectedItem = area.Program != null
                ? choices.First(choice => choice.IsProgram)
                : choices.FirstOrDefault(choice => !choice.IsProgram && choice.Monitor == area.Monitor) ?? choices[0];
            string confirmText = item == null ? Texts.Settings.FixedCaptureSizesAdd : Texts.Settings.FixedCaptureSizesChange;
            FixedCaptureSizeConfirm.Content = item == null ? "+" : "✓";
            FixedCaptureSizeConfirm.ToolTip = confirmText;
            AutomationProperties.SetName(FixedCaptureSizeConfirm, confirmText);
            AddFixedCaptureSizePopup.PlacementTarget = target;
            AddFixedCaptureSizePopup.IsOpen = true;
        }

        // The cursor in the width
        private void AddFixedCaptureSizePopup_Opened(object sender, EventArgs e)
        {
            _ = Dispatcher.BeginInvoke(new Action(() =>
            {
                FixedCaptureSizeWidth.Focus();
                FixedCaptureSizeWidth.SelectAll();
            }), System.Windows.Threading.DispatcherPriority.Input);
        }

        // Enter adds the size, Esc closes the popup
        private void AddFixedCaptureSizePopup_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Enter)
            {
                AddFixedCaptureSize();
                e.Handled = true;
            }
            else if (e.Key == Key.Escape)
            {
                AddFixedCaptureSizePopup.IsOpen = false;
                e.Handled = true;
            }
        }

        private void AddFixedCaptureSizeConfirm_Click(object sender, RoutedEventArgs e)
        {
            AddFixedCaptureSize();
        }

        /// <summary>
        /// Choose the color of the viewer border
        /// </summary>
        private void ViewerBorderColor_Click(object sender, RoutedEventArgs e)
        {
            var colorPicker = new Greenshot.Editor.Views.ColorPickerWindow
            {
                SelectedColor = _viewModel.ViewerBorderColor,
                Owner = this
            };
            if (colorPicker.ShowDialog() == true)
            {
                _viewModel.ViewerBorderColor = colorPicker.SelectedColor;
            }
        }

        /// <summary>
        /// Choose the color of a new image in the editor
        /// </summary>
        private void NewImageColor_Click(object sender, RoutedEventArgs e)
        {
            var colorPicker = new Greenshot.Editor.Views.ColorPickerWindow
            {
                SelectedColor = _viewModel.NewImageColor,
                Owner = this
            };
            if (colorPicker.ShowDialog() == true)
            {
                _viewModel.NewImageColor = colorPicker.SelectedColor;
            }
        }

        /// <summary>
        /// Adds the size of the popup and closes it, a value which isn't a positive number keeps it open with that box focused.
        /// X and Y are optional, both or none; with them the place is relative to the chosen screen or to a window of the program.
        /// Without them a program or another screen than the main one means its top left corner.
        /// </summary>
        private void AddFixedCaptureSize()
        {
            if (!int.TryParse(FixedCaptureSizeWidth.Text.Trim(), out int width) || width <= 0)
            {
                FixedCaptureSizeWidth.Focus();
                FixedCaptureSizeWidth.SelectAll();
                return;
            }
            if (!int.TryParse(FixedCaptureSizeHeight.Text.Trim(), out int height) || height <= 0)
            {
                FixedCaptureSizeHeight.Focus();
                FixedCaptureSizeHeight.SelectAll();
                return;
            }
            var area = new FixedCaptureArea(new NativeSize(width, height));
            var relativeTo = FixedCaptureSizeRelativeTo.SelectedItem as FixedCapturePlaceChoice;
            // A program or another screen without X and Y is its top left corner, only the main screen without them is "no place"
            bool hasPlace = relativeTo?.IsProgram == true || relativeTo?.Monitor != null;
            bool hasX = !string.IsNullOrWhiteSpace(FixedCaptureSizeX.Text), hasY = !string.IsNullOrWhiteSpace(FixedCaptureSizeY.Text);
            if (hasX || hasY || hasPlace)
            {
                int x = 0, y = 0;
                if ((hasX || hasY) && !int.TryParse(FixedCaptureSizeX.Text.Trim(), out x))
                {
                    FixedCaptureSizeX.Focus();
                    FixedCaptureSizeX.SelectAll();
                    return;
                }
                if ((hasX || hasY) && !int.TryParse(FixedCaptureSizeY.Text.Trim(), out y))
                {
                    FixedCaptureSizeY.Focus();
                    FixedCaptureSizeY.SelectAll();
                    return;
                }
                string program = relativeTo?.IsProgram == true ? FixedCaptureSizeProgram.Text.Trim() : null;
                area = new FixedCaptureArea(area.Size, new NativePoint(x, y), relativeTo?.Monitor, program);
                // A program needs a name which can be stored, e.g. notepad.exe
                if (relativeTo?.IsProgram == true && (area.Program == null || FixedCaptureArea.Parse(area.ToString()) != area))
                {
                    FixedCaptureSizeProgram.Focus();
                    return;
                }
            }
            AddFixedCaptureSizePopup.IsOpen = false;
            if (_changedFixedCaptureSize != null)
            {
                _viewModel.ChangeFixedCaptureSize(_changedFixedCaptureSize, area);
                _changedFixedCaptureSize = null;
            }
            else
            {
                _viewModel.AddFixedCaptureSize(area);
            }
            AddFixedCaptureSizeButton.Focus();
        }

        /// <returns>true when a setting of the drafts or the language changed</returns>
        private bool SaveSettings()
        {
            // Save destinations
            var destinations = new List<string>();
            
            if (_viewModel.PickerSelected)
            {
                destinations.Add(nameof(WellKnownDestinations.Picker));
            }
            else
            {
                foreach (var destItem in _viewModel.Destinations.Where(d => d.IsSelected))
                {
                    destinations.Add(destItem.Designation);
                }

                // Keep the destinations which aren't there right now, e.g. of a plugin which isn't loaded
                destinations.AddRange(_viewModel.KeptOutputDestinations());
            }
            
            _viewModel.CoreConfiguration.OutputDestinations = destinations;
            _viewModel.SaveRestrictions();
            _viewModel.SaveDestinationOrder();

            _viewModel.SaveRecipeOptions();
            _viewModel.SaveHotkeys();
            _viewModel.SaveFixedCaptureSizes();

#if !GREENSHOT_LIGHT
            _viewModel.SaveAiToolSettings();
#endif

            _viewModel.SaveExportMetadata();
            _viewModel.SaveUiAutomationExclusions();

            // Save clipboard formats
            if (_viewModel.ClipboardFormats != null)
            {
                _viewModel.CoreConfiguration.ClipboardFormats = _viewModel.ClipboardFormats
                    .Where(cf => cf.IsSelected)
                    .Select(cf => cf.Format)
                    .ToList();
            }

            // Only when the checkbox was changed: saving other settings leaves the entries alone, e.g. the one of another Greenshot
            if (_viewModel.AutoStartEnabled != StartupHelper.IsAutostartEnabled())
            {
                if (_viewModel.AutoStartEnabled)
                {
                    StartupHelper.EnableAutostart();
                }
                else
                {
                    StartupHelper.DisableAutostart();
                }
            }
            
            // The drafts the window changed: their changed keys go to the live sections at once, saved once
            bool applied = false;
            try
            {
                applied = _viewModel.Drafts.Apply();
            }
            catch (AccessViolationException ex)
            {
                // An administrator locked a key while the window was open: Dapplo.Ini checks all locks first, nothing was written
                Log.Warn("The settings couldn't be applied, a setting was locked meanwhile", ex);
            }
            _applied = true;
            // E.g. another RapidOCR model was chosen: its file is downloaded now (after asking), not during the next capture
            (SimpleServiceProvider.Current.GetInstance<IOcrProvider>(isOptional: true) as OcrEngineSelector)?.AskWhenNotReady();

            // The recipe options, the theme and the language are written live: saved now, but only when one of them changed
            var config = IniConfigRegistry.Get();
            if (config != null && config.HasPendingChanges())
            {
                config.Save();
            }

            return applied || _viewModel.LanguageChanged;
        }

        /// <summary>
        /// Closed without OK (Cancel, X, Esc): the drafts are dropped with the view model, only theme and language were shown live
        /// </summary>
        protected override void OnClosed(EventArgs e)
        {
            if (!_applied)
            {
                _viewModel.RevertPreviews();
            }
            base.OnClosed(e);
            // The memory of the settings pages is collected once Greenshot is idle
            PooledMemory.ReleaseWhenIdle(this);
        }

        /// <summary>
        /// The swatch of a color option of a recipe: pick the color with the editor's color picker
        /// </summary>
        /// <summary>
        /// "Change…" of an extension: where it is used, the captures and the destinations
        /// </summary>
        private void RecipesGetMore_Click(object sender, RoutedEventArgs e)
        {
#if !GREENSHOT_LIGHT
            // Greenshot Light hides the button (no recipe catalog)
            string url = Greenshot.Recipes.Catalog.RecipeCatalogInstaller.GetCatalogUrl();
            try
            {
                System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(url) { UseShellExecute = true });
            }
            catch (Exception ex)
            {
                Log.Warn($"Couldn't open {url}", ex);
            }
#endif
        }

        private void RecipeExtensionScope_Click(object sender, RoutedEventArgs e)
        {
            if (!((sender as FrameworkElement)?.DataContext is RecipeOptionGroupViewModel group) || group.UseIn == null)
            {
                return;
            }

            var scopeWindow = new RecipeExtensionScopeWindow(group.Name, group.UseIn, group.OnlyDestinations)
            {
                Owner = this
            };
            scopeWindow.ShowDialog();
        }

        private void HotkeyDisplayControl_EditRequested(object sender, EventArgs e)
        {
            if (sender is Greenshot.Base.Wpf.Views.HotkeyDisplayView displayControl)
            {
                HotkeyModal.Open(displayControl.HeaderText, displayControl.HotkeyString, newHotkey =>
                {
                    displayControl.HotkeyString = newHotkey;
                });
            }
        }
    }
}
