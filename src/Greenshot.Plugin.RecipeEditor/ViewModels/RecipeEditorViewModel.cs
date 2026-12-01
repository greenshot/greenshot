using System;
using System.Collections;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Input;
using Dapplo.Ini;
using Greenshot.Base.Languages;
using Greenshot.Base.Core;
using Greenshot.Base.Core.FileFormat;
using Greenshot.Base.Recipes;
using Greenshot.Base.Recipes.Expressions;
using Greenshot.Base.Recipes.Pipeline;
using Greenshot.Base.Recipes.Triggers;
using Greenshot.Base.Wpf;
using Greenshot.Plugin.RecipeEditor.Layout;
using Greenshot.Plugin.RecipeEditor.Views;
using log4net;
using Greenshot.Base.Controls;
using Greenshot.Base.Threading;

namespace Greenshot.Plugin.RecipeEditor.ViewModels
{
    public partial class RecipeEditorViewModel : ViewModelBase
    {
        private static readonly ILog Log = LogManager.GetLogger(typeof(RecipeEditorViewModel));
        private readonly IRecipeManager _recipeManager;
        private CaptureRecipe _activeRecipe;
        private StepNodeViewModel _selectedNode;
        private StepConnectionViewModel _selectedConnection;
        private string _statusMessage = Texts.Get<IRecipeEditorLanguage>().StatusReady;
        private bool _isDirty;
        private string _rawJsonText;
        private bool _isJsonViewVisible;

        public ObservableCollection<CaptureRecipe> AvailableRecipes { get; } = new ObservableCollection<CaptureRecipe>();
        public ObservableCollection<StepNodeViewModel> Nodes { get; } = new ObservableCollection<StepNodeViewModel>();
        public ObservableCollection<StepConnectionViewModel> Connections { get; } = new ObservableCollection<StepConnectionViewModel>();
        public ObservableCollection<TriggerItemViewModel> Triggers { get; } = new ObservableCollection<TriggerItemViewModel>();
        public PendingConnectionViewModel PendingConnection { get; } = new PendingConnectionViewModel();
        public ObservableCollection<FileFormatOption> OutputFormatOptions { get; } = new ObservableCollection<FileFormatOption>();

        public CaptureRecipe ActiveRecipe
        {
            get => _activeRecipe;
            set
            {
                var previous = _activeRecipe;
                if (!_isRestoring && previous != null && !ReferenceEquals(previous, value))
                {
                    KeepHistory(previous.Id);
                }
                // A recipe is opened: no automatic step is edited anymore
                bool wasExtension = _extension != null;
                if (!_openingExtension)
                {
                    _extension = null;
                }
                if (SetField(ref _activeRecipe, value))
                {
                    LoadRecipeIntoCanvas(value);
                    MarkAsSaved();
                    if (!_isRestoring)
                    {
                        ResetHistory();
                    }
                    OnPropertyChanged(nameof(SelectedRecipe));
                    OnPropertyChanged(nameof(RecipeId));
                    OnPropertyChanged(nameof(RecipeTitle));
                    OnPropertyChanged(nameof(RecipeDescription));
                    OnPropertyChanged(nameof(RecipeVersion));
                    OnPropertyChanged(nameof(IsActiveRecipeEnabled));
                    OnPropertyChanged(nameof(ActiveRecipeStatusText));
                    OnPropertyChanged(nameof(CanUnloadActiveRecipe));
                    OnPropertyChanged(nameof(UnloadActiveRecipeText));
                    OnPropertyChanged(nameof(UnloadActiveRecipeToolTip));
                    if (wasExtension && _extension == null)
                    {
                        OnPropertyChanged(nameof(IsExtensionMode));
                        OnPropertyChanged(nameof(IsRecipeMode));
                    }
                }
            }
        }

        public bool IsActiveRecipeEnabled
        {
            get => _activeRecipe?.IsEnabled ?? false;
            set
            {
                if (_activeRecipe != null && _activeRecipe.IsEnabled != value)
                {
                    // Takes effect right away, it isn't an unsaved change of the recipe
                    RefreshUnsavedState();
                    bool hadChanges = IsDirty;
                    _activeRecipe.IsEnabled = value;
                    _recipeManager?.SetRecipeEnabled(_activeRecipe.Id, value);
                    var registered = _recipeManager?.GetRecipeById(_activeRecipe.Id);
                    if (registered != null)
                    {
                        _openedFromContent = RecipeSerializer.Serialize(registered);
                    }
                    if (!hadChanges)
                    {
                        MarkAsSaved();
                    }
                    OnPropertyChanged();
                    OnPropertyChanged(nameof(ActiveRecipeStatusText));
                    RefreshAvailableRecipes();
                }
            }
        }

        public string ActiveRecipeStatusText => (_activeRecipe?.IsEnabled ?? false) ? Texts.Get<IRecipeEditorLanguage>().RecipeActive : Texts.Get<IRecipeEditorLanguage>().RecipeDeactivated;

        public bool CanUnloadActiveRecipe => _activeRecipe != null && (!_activeRecipe.IsBuiltIn || _activeRecipe.IsOverridden);

        public string UnloadActiveRecipeText => (_activeRecipe?.IsOverridden ?? false) ? Texts.Get<IRecipeEditorLanguage>().BtnResetDefault : Texts.Get<IRecipeEditorLanguage>().BtnUnload;

        public string UnloadActiveRecipeToolTip => (_activeRecipe?.IsOverridden ?? false)
            ? Texts.Get<IRecipeEditorLanguage>().TooltipResetActiveRecipe
            : Texts.Get<IRecipeEditorLanguage>().TooltipUnloadActiveRecipe;

        public string RecipeId
        {
            get => _activeRecipe?.Id ?? "";
            set
            {
                if (_activeRecipe != null && _activeRecipe.Id != value)
                {
                    _activeRecipe.Id = value;
                    IsDirty = true;
                    OnPropertyChanged();
                }
            }
        }

        public string RecipeTitle
        {
            get => _activeRecipe?.Name ?? Texts.Get<IRecipeEditorLanguage>().UntitledRecipe;
            set
            {
                if (_activeRecipe != null && _activeRecipe.Name != value)
                {
                    _activeRecipe.Name = value;
                    IsDirty = true;
                    OnPropertyChanged();
                }
            }
        }

        public string RecipeDescription
        {
            get => _activeRecipe?.Description ?? "";
            set
            {
                if (_activeRecipe != null && _activeRecipe.Description != value)
                {
                    _activeRecipe.Description = value;
                    IsDirty = true;
                    OnPropertyChanged();
                }
            }
        }

        public string RecipeVersion
        {
            get => _activeRecipe?.Version ?? "1.0";
            set
            {
                if (_activeRecipe != null && _activeRecipe.Version != value)
                {
                    _activeRecipe.Version = value;
                    IsDirty = true;
                    OnPropertyChanged();
                }
            }
        }

        private int _selectedInspectorTabIndex;

        public int SelectedInspectorTabIndex
        {
            get => _selectedInspectorTabIndex;
            set
            {
                if (SetField(ref _selectedInspectorTabIndex, value))
                {
                    // The texts to translate as the recipe has them now
                    LoadTranslationRows();
                }
            }
        }

        public StepNodeViewModel SelectedNode
        {
            get => _selectedNode;
            set
            {
                if (SetField(ref _selectedNode, value))
                {
                    AddCurrentFormatOption(value?.OutputFileFormat);
                    AddCurrentFormatOption(value?.ExternalCommandFormat);
                    AddCurrentFormatOption(value?.JiraFormat);
                    AddCurrentFormatOption(value?.ConfluenceFormat);
                    foreach (var n in Nodes) n.IsSelected = (n == value);
                    if (value != null)
                    {
                        if (_selectedConnection != null)
                        {
                            SelectedConnection = null;
                        }
                        SelectedInspectorTabIndex = 0; // Auto-focus Step Inspector tab
                    }
                    UpdateConnectionHighlighting();
                    OnPropertyChanged(nameof(HasSelectedNode));
                    OnPropertyChanged(nameof(HasSelection));
                    (DeleteSelectedCommand as RelayCommand)?.RaiseCanExecuteChanged();
                }
            }
        }

        public bool HasSelectedNode => SelectedNode != null;

        /// <summary>
        /// Asks the canvas to scroll to a step which was added, or with null to the steps of the recipe, when they are out of view
        /// </summary>
        public event Action<StepNodeViewModel> ShowStepsRequested;

        public StepConnectionViewModel SelectedConnection
        {
            get => _selectedConnection;
            set
            {
                if (_selectedConnection != null)
                {
                    _selectedConnection.IsSelected = false;
                }
                if (SetField(ref _selectedConnection, value))
                {
                    if (_selectedConnection != null)
                    {
                        _selectedConnection.IsSelected = true;
                        if (_selectedNode != null)
                        {
                            SelectedNode = null;
                        }
                    }
                    OnPropertyChanged(nameof(HasSelectedConnection));
                    OnPropertyChanged(nameof(HasSelection));
                    (DeleteSelectedCommand as RelayCommand)?.RaiseCanExecuteChanged();
                }
            }
        }

        public bool HasSelectedConnection => SelectedConnection != null;
        public bool HasSelection => HasSelectedNode || HasSelectedConnection;

        public string StatusMessage
        {
            get => _statusMessage;
            set => SetField(ref _statusMessage, value);
        }

        public bool IsDirty
        {
            get => _isDirty;
            set
            {
                if (SetField(ref _isDirty, value))
                {
                    OnPropertyChanged(nameof(WindowTitle));
                    OnPropertyChanged(nameof(TitleRecipeText));
                    OnPropertyChanged(nameof(CanReviewApproval));
                }
            }
        }

        /// <summary>
        /// The recipe as it was loaded or last saved (serialized), null for a recipe which was never saved. The editor works on a copy
        /// of the registered recipe: changes reach Greenshot only by saving, with the approval that needs.
        /// </summary>
        private string _savedContent;

        /// <summary>
        /// The registered recipe the working copy was made from (serialized), to see whether it changed elsewhere
        /// </summary>
        private string _openedFromContent;

        /// <summary>
        /// The content the approval notice was made for
        /// </summary>
        private string _noticeContent;

        private string _approvalNotice;

        /// <summary>
        /// What is pending for the current recipe: what saving it will ask, or that its file waits for approval. Null when nothing is pending.
        /// </summary>
        public string ApprovalNotice
        {
            get => _approvalNotice;
            private set
            {
                if (SetField(ref _approvalNotice, value))
                {
                    OnPropertyChanged(nameof(HasApprovalNotice));
                    OnPropertyChanged(nameof(CanReviewApproval));
                }
            }
        }

        public bool HasApprovalNotice => !string.IsNullOrEmpty(_approvalNotice);

        /// <summary>
        /// The notice is about the approval of the saved file (not about saving): it can be reviewed from the editor
        /// </summary>
        public bool CanReviewApproval => HasApprovalNotice && !IsDirty && !string.IsNullOrEmpty(_recipeManager?.GetRecipeById(_activeRecipe?.Id)?.FilePath);

        /// <summary>
        /// Shows the approval of the recipe's file again, to switch its triggers and permissions on or off
        /// </summary>
        public void ReviewApproval()
        {
            if (_recipeManager == null || _activeRecipe == null) return;
            if (!ConfirmDiscardChanges()) return;
            var result = _recipeManager.ReviewApproval(_activeRecipe.Id);
            if (result != null && !result.IsValid)
            {
                ThemedMessageBox.Show(string.Join("\n", result.Errors), Texts.Get<IRecipeEditorLanguage>().TitleRecipePermissions, MessageBoxButton.OK, MessageBoxImage.Warning);
            }
            RefreshAvailableRecipes();
            UpdateApprovalNotice(force: true);
        }

        public string WindowTitle => _activeRecipe == null ? Texts.Get<IRecipeEditorLanguage>().WindowTitle : (IsDirty ? "* " : "") + string.Format(Texts.Get<IRecipeEditorLanguage>().WindowTitleRecipe, _activeRecipe.Name);

        public string TitleRecipeText => _activeRecipe == null ? "" : $"  ·  {_activeRecipe.Name}" + (IsDirty ? "  " + Texts.Get<IRecipeEditorLanguage>().TitleUnsavedSuffix : "");

        /// <summary>
        /// The registered recipe selected in the recipe list; selecting another one asks what to do with unsaved changes
        /// </summary>
        public CaptureRecipe SelectedRecipe
        {
            get => _activeRecipe == null ? null : AvailableRecipes.FirstOrDefault(r => string.Equals(r.Id, _activeRecipe.Id, StringComparison.OrdinalIgnoreCase));
            set
            {
                if (value == null || ReferenceEquals(value, SelectedRecipe))
                {
                    return;
                }
                if (!ConfirmDiscardChanges())
                {
                    // Back to the recipe which is still open, after the list finished its selection change
                    _ = Application.Current?.Dispatcher.BeginInvoke(new Action(() => OnPropertyChanged(nameof(SelectedRecipe))));
                    return;
                }
                OpenWorkingCopy(value);
            }
        }

        /// <summary>
        /// Opens a copy of a registered recipe for editing
        /// </summary>
        private void OpenWorkingCopy(CaptureRecipe registered)
        {
            if (registered != null && _activeRecipe != null && ReferenceEquals(registered, _activeRecipe))
            {
                return;
            }
            var copy = registered?.Clone();
            _openedFromContent = registered == null ? null : RecipeSerializer.Serialize(registered);
            ActiveRecipe = copy;
            // Opening the same id again: the setter only reloads for another object, which a copy always is
        }

        /// <summary>
        /// The recipe as it would be saved now
        /// </summary>
        private string GetCurrentContent()
        {
            if (_activeRecipe == null)
            {
                return null;
            }
            if (_extension != null)
            {
                return RecipeSerializer.Serialize(BuildExtension());
            }
            SyncRecipeTransitions();
            _activeRecipe.Triggers = Triggers.Select(t => t.Config).ToList();
            return RecipeSerializer.Serialize(_activeRecipe);
        }

        /// <summary>
        /// The current state is the saved one
        /// </summary>
        private void MarkAsSaved()
        {
            _savedContent = GetCurrentContent();
            IsDirty = false;
            OnPropertyChanged(nameof(WindowTitle));
            OnPropertyChanged(nameof(TitleRecipeText));
            UpdateApprovalNotice(force: true);
        }

        /// <summary>
        /// Compares the recipe with the saved state, shows whether there are unsaved changes and what is pending for its approval.
        /// Called regularly by the editor window, as steps and triggers change their configuration directly.
        /// </summary>
        public void RefreshUnsavedState()
        {
            if (_activeRecipe == null)
            {
                IsDirty = false;
                ApprovalNotice = null;
                return;
            }
            string current = GetCurrentContent();
            IsDirty = _savedContent == null || !string.Equals(current, _savedContent, StringComparison.Ordinal);
            RecordHistory(current, force: false);
            UpdateApprovalNotice(force: false, current);
        }

        /// <summary>
        /// A state of the recipe for undo and redo (memento): its content and where its steps were on the canvas
        /// </summary>
        private sealed class RecipeMemento
        {
            public string Content { get; set; }
            public Dictionary<string, Point> Locations { get; set; }
        }

        private const int MaxHistory = 100;
        private readonly List<RecipeMemento> _undoHistory = new List<RecipeMemento>();
        private readonly Stack<RecipeMemento> _redoHistory = new Stack<RecipeMemento>();

        /// <summary>
        /// The state the history is at
        /// </summary>
        private RecipeMemento _currentMemento;

        /// <summary>
        /// A change seen at the last check, recorded once it stopped changing (typing and dragging become one step)
        /// </summary>
        private string _pendingContent;

        private bool _isRestoring;

        public bool CanUndo => _undoHistory.Count > 0 || (_currentMemento != null && _pendingContent != null);

        public bool CanRedo => _redoHistory.Count > 0;

        private RecipeMemento CreateMemento(string content) => new RecipeMemento
        {
            Content = content,
            Locations = Nodes.Where(n => !string.IsNullOrEmpty(n.Id)).GroupBy(n => n.Id, StringComparer.OrdinalIgnoreCase)
                .ToDictionary(g => g.Key, g => g.First().Location, StringComparer.OrdinalIgnoreCase)
        };

        /// <summary>
        /// The history of the other recipes opened while the editor is open, by id
        /// </summary>
        private readonly Dictionary<string, (List<RecipeMemento> Undo, List<RecipeMemento> Redo, RecipeMemento Current)> _keptHistories =
            new Dictionary<string, (List<RecipeMemento>, List<RecipeMemento>, RecipeMemento)>(StringComparer.OrdinalIgnoreCase);

        /// <summary>
        /// Keeps the history of the recipe which is closed in the editor, for when it is opened again
        /// </summary>
        private void KeepHistory(string recipeId)
        {
            if (string.IsNullOrEmpty(recipeId) || _currentMemento == null)
            {
                return;
            }
            // Redo order: the next state to redo first
            _keptHistories[recipeId] = (_undoHistory.ToList(), _redoHistory.ToList(), _currentMemento);
        }

        /// <summary>
        /// Starts the history of the recipe which was opened, with what was kept from earlier in this editor
        /// </summary>
        private void ResetHistory()
        {
            _undoHistory.Clear();
            _redoHistory.Clear();
            _pendingContent = null;
            _currentMemento = _activeRecipe == null ? null : CreateMemento(GetCurrentContent());
            if (_activeRecipe != null && _keptHistories.TryGetValue(_activeRecipe.Id ?? "", out var kept))
            {
                _keptHistories.Remove(_activeRecipe.Id);
                _undoHistory.AddRange(kept.Undo);
                if (string.Equals(kept.Current.Content, _currentMemento.Content, StringComparison.Ordinal))
                {
                    for (int i = kept.Redo.Count - 1; i >= 0; i--)
                    {
                        _redoHistory.Push(kept.Redo[i]);
                    }
                }
                else
                {
                    // It changed since (discarded changes, or saved elsewhere): undo goes back to how it was left
                    _undoHistory.Add(kept.Current);
                }
                while (_undoHistory.Count > MaxHistory)
                {
                    _undoHistory.RemoveAt(0);
                }
            }
            RaiseHistoryChanged();
        }

        /// <summary>
        /// Records a changed recipe as a step of the history, once it stopped changing or when forced (before undo and redo)
        /// </summary>
        private void RecordHistory(string current, bool force)
        {
            if (_isRestoring || _currentMemento == null || current == null || string.Equals(current, _currentMemento.Content, StringComparison.Ordinal))
            {
                if (_pendingContent != null)
                {
                    _pendingContent = null;
                    RaiseHistoryChanged();
                }
                return;
            }
            if (!force && !string.Equals(current, _pendingContent, StringComparison.Ordinal))
            {
                // Still changing: wait for the next check
                bool wasPending = _pendingContent != null;
                _pendingContent = current;
                if (!wasPending)
                {
                    RaiseHistoryChanged();
                }
                return;
            }
            _undoHistory.Add(_currentMemento);
            if (_undoHistory.Count > MaxHistory)
            {
                _undoHistory.RemoveAt(0);
            }
            _redoHistory.Clear();
            _currentMemento = CreateMemento(current);
            _pendingContent = null;
            RaiseHistoryChanged();
        }

        private void RaiseHistoryChanged()
        {
            OnPropertyChanged(nameof(CanUndo));
            OnPropertyChanged(nameof(CanRedo));
            (UndoCommand as RelayCommand)?.RaiseCanExecuteChanged();
            (RedoCommand as RelayCommand)?.RaiseCanExecuteChanged();
        }

        public void Undo()
        {
            if (_activeRecipe == null) return;
            RecordHistory(GetCurrentContent(), force: true);
            if (_undoHistory.Count == 0) return;
            var target = _undoHistory[_undoHistory.Count - 1];
            _undoHistory.RemoveAt(_undoHistory.Count - 1);
            _redoHistory.Push(CreateMemento(_currentMemento.Content));
            Restore(target);
            StatusMessage = Texts.Get<IRecipeEditorLanguage>().StatusUndone;
        }

        public void Redo()
        {
            if (_activeRecipe == null) return;
            RecordHistory(GetCurrentContent(), force: true);
            if (_redoHistory.Count == 0) return;
            var target = _redoHistory.Pop();
            _undoHistory.Add(CreateMemento(_currentMemento.Content));
            Restore(target);
            StatusMessage = Texts.Get<IRecipeEditorLanguage>().StatusRedone;
        }

        /// <summary>
        /// Puts a state of the history into the editor; the recipe keeps its file and what was saved
        /// </summary>
        private void Restore(RecipeMemento memento)
        {
            var previous = _activeRecipe;
            CaptureRecipe restored;
            if (_extension != null)
            {
                // An automatic step: its state is its JSON
                var restoredExtension = RecipeSerializer.DeserializeExtension(memento.Content, validate: false);
                restoredExtension.FilePath = previous.FilePath;
                restoredExtension.IsBuiltIn = _extension.IsBuiltIn;
                restoredExtension.IsOverridden = _extension.IsOverridden;
                restoredExtension.ProposedBy = _extension.ProposedBy;
                _extension = restoredExtension;
                restored = restoredExtension.AsRecipeView();
                _openingExtension = true;
            }
            else
            {
                restored = RecipeSerializer.Deserialize(memento.Content, validate: false);
                restored.FilePath = previous.FilePath;
                restored.IsBuiltIn = previous.IsBuiltIn;
                restored.IsOverridden = previous.IsOverridden;
                restored.IsEnabled = previous.IsEnabled;
                restored.ProposedBy = previous.ProposedBy;
            }
            string savedContent = _savedContent;
            _isRestoring = true;
            try
            {
                ActiveRecipe = restored;
                foreach (var node in Nodes)
                {
                    if (!string.IsNullOrEmpty(node.Id) && memento.Locations.TryGetValue(node.Id, out var location))
                    {
                        node.Location = location;
                    }
                }
            }
            finally
            {
                _isRestoring = false;
                _openingExtension = false;
            }
            _savedContent = savedContent;
            // The restored content as the editor writes it, so it isn't recorded as a new change
            _currentMemento = CreateMemento(GetCurrentContent());
            _pendingContent = null;
            RefreshUnsavedState();
            RaiseHistoryChanged();
        }

        private void UpdateApprovalNotice(bool force, string current = null)
        {
            if (_recipeManager == null || _activeRecipe == null || _extension != null)
            {
                // An automatic step: saving asks when its change needs a decision
                ApprovalNotice = null;
                return;
            }
            current ??= GetCurrentContent();
            // The notice is about saving for unsaved changes, about the file otherwise
            string noticeKey = (IsDirty ? "unsaved:" : "saved:") + current;
            if (!force && string.Equals(noticeKey, _noticeContent, StringComparison.Ordinal))
            {
                return;
            }
            _noticeContent = noticeKey;
            try
            {
                ApprovalNotice = IsDirty ? DescribeSaveDecision() : DescribePendingApproval();
            }
            catch (Exception ex)
            {
                Log.Warn("Could not check the approval of the recipe in the editor.", ex);
                ApprovalNotice = null;
            }
        }

        private string DescribeSaveDecision()
        {
            var reasons = _recipeManager.GetSaveDecisionReasons(_activeRecipe, _activeRecipe.FilePath);
            return reasons.Count == 0 ? null : Texts.Get<IRecipeEditorLanguage>().ApprovalSaveReasons + " " + string.Join(" ", reasons.Select(r => r.TrimEnd('.') + "."));
        }

        private string DescribePendingApproval()
        {
            var registered = _recipeManager.GetRecipeById(_activeRecipe.Id);
            if (registered == null)
            {
                return null;
            }
            if (!string.IsNullOrEmpty(registered.FilePath) && File.Exists(registered.FilePath))
            {
                var details = _recipeManager.GetRecipeDetails(registered.Id);
                if (details != null && !details.IsApprovalCurrent)
                {
                    return details.ApprovedHash == null
                        ? Texts.Get<IRecipeEditorLanguage>().ApprovalNotApproved
                        : Texts.Get<IRecipeEditorLanguage>().ApprovalChanged;
                }
            }
            int switchedOff = registered.Triggers?.Count(t => t != null && t.Enabled && !t.IsApproved) ?? 0;
            if (switchedOff > 0)
            {
                // Name them: "off" alone reads like a bug when the switch was simply left off in the approval
                const string offSuffix = " (off, not approved)";
                var names = _recipeManager.GetRecipeDetails(registered.Id)?.Triggers?
                    .Where(t => t.EndsWith(offSuffix, StringComparison.Ordinal))
                    .Select(t => "\"" + t.Substring(0, t.Length - offSuffix.Length) + "\"")
                    .ToList() ?? new List<string>();
                string which = names.Count > 0 ? ": " + string.Join(", ", names) : "";
                return switchedOff == 1
                    ? string.Format(Texts.Get<IRecipeEditorLanguage>().ApprovalTriggerOffOne, which)
                    : string.Format(Texts.Get<IRecipeEditorLanguage>().ApprovalTriggersOffMany, switchedOff, which);
            }
            return null;
        }

        /// <summary>
        /// Asks what to do with unsaved changes: save them, discard them, or cancel. True when the editor can go on (saved or discarded).
        /// </summary>
        public bool ConfirmDiscardChanges()
        {
            RefreshUnsavedState();
            if (!IsDirty || _activeRecipe == null)
            {
                return true;
            }
            int answer = ThemedMessageBox.ShowChoice(null, Texts.Get<IRecipeEditorLanguage>().TitleUnsavedChanges, string.Format(Texts.Get<IRecipeEditorLanguage>().ConfirmUnsavedChanges, _activeRecipe.Name),
                MessageBoxImage.Warning, new[] { Texts.Editor.Save, Texts.Get<IRecipeEditorLanguage>().BtnDontSave, Texts.Core.Cancel }, defaultIndex: 0, cancelIndex: 2);
            switch (answer)
            {
                case 0:
                    return TrySaveRecipe();
                case 1:
                    // The changes were only made on the copy, the registered recipe is unchanged
                    _savedContent = GetCurrentContent();
                    IsDirty = false;
                    return true;
                default:
                    return false;
            }
        }

        public string RawJsonText
        {
            get => _rawJsonText;
            set => SetField(ref _rawJsonText, value);
        }

        public bool IsJsonViewVisible
        {
            get => _isJsonViewVisible;
            set => SetField(ref _isJsonViewVisible, value);
        }

        private string _mermaidText = "";
        private bool _isMermaidViewVisible;

        public string MermaidText
        {
            get => _mermaidText;
            set => SetField(ref _mermaidText, value);
        }

        public bool IsMermaidViewVisible
        {
            get => _isMermaidViewVisible;
            set => SetField(ref _isMermaidViewVisible, value);
        }

        // Commands
        public ICommand NewRecipeCommand { get; }
        public ICommand OpenRecipeCommand { get; }
        public ICommand SaveRecipeCommand { get; }
        public ICommand SaveAsCommand { get; }
        public ICommand UndoCommand { get; }
        public ICommand ReviewApprovalCommand { get; }
        public ICommand RedoCommand { get; }
        public ICommand AutoLayoutCommand { get; }
        public ICommand TestRunCommand { get; }
        public ICommand DeleteSelectedCommand { get; }
        public ICommand DisconnectConnectorCommand { get; }
        public ICommand AddStepCommand { get; }
        public ICommand ToggleJsonViewCommand { get; }
        public ICommand ApplyJsonCommand { get; }
        public ICommand ToggleMermaidViewCommand { get; }
        public ICommand CopyMermaidCommand { get; }
        public ICommand ShowExpressionHelpCommand { get; }
        public ICommand CopyRecipeIdCommand { get; }
        public ICommand SetStartNodeCommand { get; }
        public ICommand ToggleStartNodeCommand { get; }
        public ICommand AddTriggerCommand { get; }
        public ICommand RemoveTriggerCommand { get; }
        public ICommand ToggleThemeCommand { get; }
        public ICommand OpenRecipeManagerCommand { get; }
        public ICommand ToggleActiveRecipeEnabledCommand { get; }
        public ICommand UnloadActiveRecipeCommand { get; }
        public ObservableCollection<ErrorTransitionItemViewModel> ErrorTransitions { get; } = new ObservableCollection<ErrorTransitionItemViewModel>();
        public ICommand AddErrorTransitionCommand { get; }
        public ICommand RemoveErrorTransitionCommand { get; }

        public RecipeEditorViewModel(IRecipeManager recipeManager = null)
        {
            _recipeManager = recipeManager ?? SimpleServiceProvider.Current.GetInstance<IRecipeManager>(isOptional: true);
            InitializeOutputFormatOptions();

            // A step's "On error" shows its error transition: keep it current when the list of error transitions changes
            ErrorTransitions.CollectionChanged += (sender, args) =>
            {
                foreach (var item in args.NewItems?.OfType<ErrorTransitionItemViewModel>() ?? Enumerable.Empty<ErrorTransitionItemViewModel>())
                {
                    item.PropertyChanged += (itemSender, itemArgs) => RefreshErrorRouting();
                }
                RefreshErrorRouting();
            };

            NewRecipeCommand = new RelayCommand(ChooseNewRecipe);
            OpenRecipeCommand = new RelayCommand(OpenRecipeDialog);
            SaveRecipeCommand = new RelayCommand(SaveRecipe);
            SaveAsCommand = new RelayCommand(SaveAsRecipe);
            UndoCommand = new RelayCommand(Undo, () => CanUndo);
            ReviewApprovalCommand = new RelayCommand(ReviewApproval);
            RedoCommand = new RelayCommand(Redo, () => CanRedo);
            AutoLayoutCommand = new RelayCommand(() =>
            {
                PerformAutoLayout();
                ShowStepsRequested?.Invoke(null);
            });
            TestRunCommand = new RelayCommand(() => AsyncCommand.Run(ExecuteTestRunAsync, "Recipe test run"));
            DeleteSelectedCommand = new RelayCommand(DeleteSelected, () => SelectedNode != null || SelectedConnection != null);
            AddStepCommand = new RelayCommand(p => AddStep(p as string));
            ToggleJsonViewCommand = new RelayCommand(ToggleJsonView);
            ApplyJsonCommand = new RelayCommand(ApplyJson);
            ToggleMermaidViewCommand = new RelayCommand(ToggleMermaidView);
            CopyMermaidCommand = new RelayCommand(CopyMermaidToClipboard);
            ShowExpressionHelpCommand = new RelayCommand(ShowExpressionHelp, () => ActiveRecipe != null);
            CopyRecipeIdCommand = new RelayCommand(() =>
            {
                if (!string.IsNullOrWhiteSpace(RecipeId))
                {
                    StatusMessage = ClipboardHelper.TrySetClipboardData(RecipeId, out var copyError)
                        ? string.Format(Texts.Get<IRecipeEditorLanguage>().StatusCopiedRecipeId, RecipeId)
                        : string.Format(Texts.Get<IRecipeEditorLanguage>().StatusCopyFailed, copyError);
                }
            });
            SetStartNodeCommand = new RelayCommand(p => SetStartNode(p as StepNodeViewModel ?? SelectedNode));
            ToggleStartNodeCommand = new RelayCommand(p => ToggleStartNode(p as StepNodeViewModel ?? SelectedNode));
            AddTriggerCommand = new RelayCommand(p => AddTrigger(p as string));
            RemoveTriggerCommand = new RelayCommand(p => RemoveTrigger(p as TriggerItemViewModel));
            AddErrorTransitionCommand = new RelayCommand(AddErrorTransition);
            RemoveErrorTransitionCommand = new RelayCommand(p => DeleteErrorTransition(p as ErrorTransitionItemViewModel));
            ToggleThemeCommand = new RelayCommand(ThemeManager.Instance.ToggleTheme);
            OpenRecipeManagerCommand = new RelayCommand(OpenRecipeManager);
            ToggleActiveRecipeEnabledCommand = new RelayCommand(() => IsActiveRecipeEnabled = !IsActiveRecipeEnabled, () => ActiveRecipe != null);
            UnloadActiveRecipeCommand = new RelayCommand(UnloadActiveRecipe, () => CanUnloadActiveRecipe);

            if (_recipeManager != null)
            {
                _recipeManager.RecipesChanged += OnRecipesChanged;
            }

            DisconnectConnectorCommand = new RelayCommand(p =>
            {
                if (p is StepPortViewModel port)
                {
                    var conns = Connections.Where(c => c.Source == port || c.Target == port).ToList();
                    foreach (var c in conns) RemoveConnection(c);
                }
            });

            PendingConnection.StartedCommand = new RelayCommand(p =>
            {
                if (p is StepPortViewModel port)
                {
                    PendingConnection.Source = port;
                    PendingConnection.IsVisible = true;
                    StatusMessage = string.Format(port.IsInput ? Texts.Get<IRecipeEditorLanguage>().StatusConnectingFromInput : Texts.Get<IRecipeEditorLanguage>().StatusConnectingFromOutput, port.Node?.DisplayName);
                }
            });

            PendingConnection.CompletedCommand = new RelayCommand(p =>
            {
                var sourcePort = PendingConnection.Source;
                var targetPort = p as StepPortViewModel ?? PendingConnection.Target;

                if (sourcePort != null)
                {
                    if (targetPort == null)
                    {
                        StatusMessage = Texts.Get<IRecipeEditorLanguage>().StatusConnectionCancelled;
                    }
                    else if (sourcePort == targetPort)
                    {
                        StatusMessage = Texts.Get<IRecipeEditorLanguage>().StatusConnectPinItself;
                    }
                    else
                    {
                        Connect(sourcePort, targetPort);
                    }
                }

                PendingConnection.Source = null;
                PendingConnection.Target = null;
                PendingConnection.IsVisible = false;
            });

            RefreshAvailableRecipes();
        }

        private void InitializeOutputFormatOptions()
        {
            OutputFormatOptions.Clear();
            OutputFormatOptions.Add(new FileFormatOption
            {
                Id = string.Empty,
                DisplayName = Texts.Get<IRecipeEditorLanguage>().OutputFormatFromConfiguration,
                DisplayNameWithPreferredExtension = Texts.Get<IRecipeEditorLanguage>().OutputFormatFromConfiguration
            });

            var registry = SimpleServiceProvider.Current.GetInstance<IFileFormatRegistry>(true);
            if (registry == null)
            {
                return;
            }

            foreach (var option in registry.GetSaveableFileFormatOptions())
            {
                OutputFormatOptions.Add(option);
            }
        }

        private void AddCurrentFormatOption(string formatId)
        {
            if (!string.IsNullOrWhiteSpace(formatId) &&
                !OutputFormatOptions.Any(option => string.Equals(option.Id, formatId, StringComparison.OrdinalIgnoreCase)))
            {
                OutputFormatOptions.Add(new FileFormatOption
                {
                    Id = formatId,
                    DisplayName = formatId,
                    DisplayNameWithPreferredExtension = formatId
                });
            }
        }

        private void OnRecipesChanged(object sender, EventArgs e)
        {
            UiDispatcher.Current.InvokeAsync(RefreshAvailableRecipes).FireAndLog("Refresh the available recipes");
        }

        /// <summary>
        /// The editor window closed: stop following the recipe manager
        /// </summary>
        public void Detach()
        {
            if (_recipeManager != null)
            {
                _recipeManager.RecipesChanged -= OnRecipesChanged;
            }
        }

        public void RefreshAvailableRecipes()
        {
            string currentId = ActiveRecipe?.Id;
            AvailableRecipes.Clear();
            var all = _recipeManager?.GetAllRecipes() ?? Array.Empty<CaptureRecipe>();
            foreach (var r in all)
            {
                AvailableRecipes.Add(r);
            }

            RefreshUnsavedState();
            if (!string.IsNullOrEmpty(currentId))
            {
                var match = AvailableRecipes.FirstOrDefault(r => string.Equals(r.Id, currentId, StringComparison.OrdinalIgnoreCase));
                if (IsDirty)
                {
                    // Unsaved changes stay in the editor, also when the recipe changed or was removed elsewhere
                }
                else if (match != null)
                {
                    // Show the registered recipe when it changed elsewhere (reset, approval, another save)
                    if (!string.Equals(RecipeSerializer.Serialize(match), _openedFromContent, StringComparison.Ordinal))
                    {
                        OpenWorkingCopy(match);
                    }
                }
                else if (_savedContent != null && AvailableRecipes.Count > 0)
                {
                    OpenWorkingCopy(AvailableRecipes[0]);
                }
            }
            else if (ActiveRecipe == null && AvailableRecipes.Count > 0)
            {
                OpenWorkingCopy(AvailableRecipes[0]);
            }

            OnPropertyChanged(nameof(SelectedRecipe));
            UpdateApprovalNotice(force: true);

            OnPropertyChanged(nameof(IsActiveRecipeEnabled));
            OnPropertyChanged(nameof(ActiveRecipeStatusText));
            OnPropertyChanged(nameof(CanUnloadActiveRecipe));
            OnPropertyChanged(nameof(UnloadActiveRecipeText));
            OnPropertyChanged(nameof(UnloadActiveRecipeToolTip));
        }

        public void SelectRecipeById(string recipeId)
        {
            if (string.IsNullOrWhiteSpace(recipeId)) return;
            if (string.Equals(ActiveRecipe?.Id, recipeId, StringComparison.OrdinalIgnoreCase))
            {
                // Already open, with its changes
                return;
            }
            var found = AvailableRecipes.FirstOrDefault(r => string.Equals(r.Id, recipeId, StringComparison.OrdinalIgnoreCase));
            if (found != null && ConfirmDiscardChanges())
            {
                OpenWorkingCopy(found);
            }
        }

        public void LoadRecipeIntoCanvas(CaptureRecipe recipe)
        {
            Nodes.Clear();
            Connections.Clear();
            SelectedNode = null;

            LoadOptions(recipe);
            LoadTranslations(recipe);
            if (recipe == null)
            {
                Triggers.Clear();
                return;
            }

            LoadTriggersFromRecipe(recipe);

            // Map Nodes
            var nodeMap = new Dictionary<string, StepNodeViewModel>(StringComparer.OrdinalIgnoreCase);
            double defaultX = 350;
            double defaultY = 80;

            bool hasExplicitStarts = recipe.Flow?.StartNodes != null && recipe.Flow.StartNodes.Count > 0;

            foreach (var nodeConfig in recipe.Nodes)
            {
                var vm = new StepNodeViewModel(nodeConfig, new Point(defaultX, defaultY), SetStartNode, DeleteNode, HandleNodeIdChanged, OnNodeStartToggled);
                vm.RecipeNameProvider = () => RecipeTitle;
                vm.SlotExtensionsProvider = GetSlotExtensions;
                vm.OtherNodesProvider = () => Nodes.Where(n => n != vm);
                vm.AvailableRecipesProvider = () => AvailableRecipes;
                vm.StepErrorTransitionProvider = FindStepErrorTransition;
                vm.StepErrorTransitionSetter = SetStepErrorTransition;
                vm.PortRemovedHandler = RemoveConnectionsFrom;
                if (hasExplicitStarts)
                {
                    vm.IsStartNode = recipe.Flow.StartNodes.Contains(nodeConfig.Id, StringComparer.OrdinalIgnoreCase);
                }
                Nodes.Add(vm);
                nodeMap[nodeConfig.Id] = vm;
                defaultY += 140;
            }

            // An automatic step: In and Out show where it starts and where the recipe goes on
            if (_extension != null)
            {
                AddBoundaryNodes(recipe, nodeMap);
                hasExplicitStarts = true;
            }

            // If no explicit start nodes were defined, infer start nodes from graph topology
            if (!hasExplicitStarts && Nodes.Count > 0)
            {
                var targetNodeIds = new HashSet<string>(
                    (recipe.Flow?.GetUnifiedTransitions() ?? new Dictionary<string, List<string>>()).Values.SelectMany(targets => targets),
                    StringComparer.OrdinalIgnoreCase);

                bool foundRoot = false;
                foreach (var node in Nodes)
                {
                    if (!targetNodeIds.Contains(node.Id))
                    {
                        node.IsStartNode = true;
                        foundRoot = true;
                    }
                }
                if (!foundRoot && Nodes.Count > 0)
                {
                    Nodes[0].IsStartNode = true;
                }

                if (recipe.Flow != null)
                {
                    recipe.Flow.StartNodes = Nodes.Where(n => n.IsStartNode).Select(n => n.Id).ToList();
                }
            }

            // Map Standard Connections
            foreach (var transition in (recipe.Flow?.Transitions ?? new List<RecipeTransition>()).Where(t => t != null && t.IsPlain))
            {
                if (transition.From != null && transition.To != null && nodeMap.TryGetValue(transition.From, out var sourceNode) && nodeMap.TryGetValue(transition.To, out var targetNode))
                {
                    var conn = new StepConnectionViewModel(sourceNode.OutputPort, targetNode.InputPort, RemoveConnection);
                    Connections.Add(conn);
                    sourceNode.OutputPort.IsConnected = true;
                    targetNode.InputPort.IsConnected = true;
                }
            }

            // Map Conditional Transitions (Branch-specific connections)
            if (recipe.Flow != null)
            {
                foreach (var ct in recipe.Flow.ConditionalTransitions)
                {
                    if (string.IsNullOrWhiteSpace(ct.From) || string.IsNullOrWhiteSpace(ct.To)) continue;
                    if (nodeMap.TryGetValue(ct.From, out var sourceNode) && nodeMap.TryGetValue(ct.To, out var targetNode))
                    {
                        var branch = sourceNode.ConditionBranches.FirstOrDefault(b => string.Equals(b.Key, ct.Branch, StringComparison.OrdinalIgnoreCase));
                        var promptChoice = sourceNode.PromptChoices.FirstOrDefault(p => string.Equals(p.Key, ct.Branch, StringComparison.OrdinalIgnoreCase));
                        StepPortViewModel outPort = branch?.Port ?? promptChoice?.Port ?? sourceNode.OutputPort;
                        var conn = new StepConnectionViewModel(outPort, targetNode.InputPort, RemoveConnection);
                        Connections.Add(conn);
                        outPort.IsConnected = true;
                        targetNode.InputPort.IsConnected = true;
                    }
                }
            }

            // Map Error Transitions
            ErrorTransitions.Clear();
            if (recipe.Flow != null)
            {
                foreach (var et in recipe.Flow.ErrorTransitions)
                {
                    ErrorTransitions.Add(new ErrorTransitionItemViewModel(et, DeleteErrorTransition, () => Nodes, () => AvailableRecipes));
                }
            }

            // An automatic step: its last steps lead to Out (they do so anyway, the arrow shows it)
            if (_extension != null)
            {
                ConnectEndsToOut();
            }

            // Apply DagAutoLayout, and again once the steps are drawn and their real height is known
            PerformAutoLayout();
            if (!_isRestoring)
            {
                ScheduleAutoLayout();
                // The canvas may still be scrolled to where the previous recipe was
                ShowStepsRequested?.Invoke(null);
            }
            ValidateGraphCycles();
            IsDirty = false;
            StatusMessage = string.Format(Texts.Get<IRecipeEditorLanguage>().StatusRecipeLoaded, recipe.Name, recipe.Nodes.Count, Triggers.Count);
        }

        private void OnNodeStartToggled(StepNodeViewModel node)
        {
            if (ActiveRecipe?.Flow != null)
            {
                ActiveRecipe.Flow.StartNodes = Nodes.Where(n => n.IsStartNode).Select(n => n.Id).ToList();
                IsDirty = true;
                StatusMessage = node.IsStartNode ? string.Format(Texts.Get<IRecipeEditorLanguage>().StatusStartStepAdded, node.DisplayName) : string.Format(Texts.Get<IRecipeEditorLanguage>().StatusStartStepRemoved, node.DisplayName);
            }
        }

        public void SetStartNode(StepNodeViewModel node)
        {
            if (node == null) return;
            node.IsStartNode = true;
            if (ActiveRecipe?.Flow != null)
            {
                ActiveRecipe.Flow.StartNodes = Nodes.Where(n => n.IsStartNode).Select(n => n.Id).ToList();
            }
            IsDirty = true;
            StatusMessage = string.Format(Texts.Get<IRecipeEditorLanguage>().StatusStartStepMarked, node.DisplayName);
        }

        public void ToggleStartNode(StepNodeViewModel node)
        {
            if (node == null) return;
            node.IsStartNode = !node.IsStartNode;
        }

        public void LoadTriggersFromRecipe(CaptureRecipe recipe)
        {
            Triggers.Clear();
            if (recipe?.Triggers != null)
            {
                foreach (var tc in recipe.Triggers)
                {
                    Triggers.Add(new TriggerItemViewModel(tc, SyncTriggersToRecipe, RemoveTrigger, () => ActiveRecipe));
                }
            }
        }

        public void SyncTriggersToRecipe()
        {
            if (ActiveRecipe != null)
            {
                ActiveRecipe.Triggers = Triggers.Select(t => t.Config).ToList();
                IsDirty = true;
                LoadTranslationRows();
            }
        }

        public void AddTrigger(string type = "Hotkey")
        {
            if (string.IsNullOrEmpty(type)) type = "Hotkey";
            var config = new TriggerConfig(type, string.Format(Texts.Get<IRecipeEditorLanguage>().TriggerDefaultName, type));
            if (string.Equals(type, "Hotkey", StringComparison.OrdinalIgnoreCase))
            {
                config.Parameters["Hotkey"] = "Ctrl + Alt + R";
            }
            else if (string.Equals(type, "ContextMenu", StringComparison.OrdinalIgnoreCase))
            {
                config.Parameters["MenuItemText"] = ActiveRecipe?.Name ?? Texts.Get<IRecipeEditorLanguage>().TriggerDefaultContextMenu;
                config.Parameters["Group"] = "Recipes";
            }
            else if (string.Equals(type, "Editor", StringComparison.OrdinalIgnoreCase))
            {
                config.Parameters["MenuItemText"] = ActiveRecipe?.Name ?? Texts.Get<IRecipeEditorLanguage>().TriggerDefaultEditor;
                config.Parameters["Group"] = "Recipes";
            }
            else if (string.Equals(type, "Clipboard", StringComparison.OrdinalIgnoreCase))
            {
                config.Parameters["FormatFilter"] = "";
            }
            else if (string.Equals(type, TriggerConfig.TypeCommandline, StringComparison.OrdinalIgnoreCase))
            {
                config.Parameters["Command"] = ActiveRecipe?.Id ?? "custom";
                config.Parameters["Description"] = ActiveRecipe?.Description ?? Texts.Get<IRecipeEditorLanguage>().TriggerDefaultCliDescription;
                config.Parameters["FireAndForget"] = false;
            }
            else if (string.Equals(type, TriggerConfig.TypeOpenFile, StringComparison.OrdinalIgnoreCase))
            {
                config.Parameters["Filter"] = "";
                config.Parameters["FireAndForget"] = false;
            }
            else if (string.Equals(type, TriggerConfig.TypeExtension, StringComparison.OrdinalIgnoreCase))
            {
                config.Parameters["Browser"] = "";
                config.Parameters["FireAndForget"] = false;
            }
            else if (string.Equals(type, TriggerConfig.TypeAiTool, StringComparison.OrdinalIgnoreCase))
            {
                config.Parameters["ToolName"] = new string((ActiveRecipe?.Id ?? "my_tool").Select(c => (c >= 'a' && c <= 'z') || (c >= 'A' && c <= 'Z') || (c >= '0' && c <= '9') || c == '-' ? c : '_').Take(64).ToArray());
                config.Parameters["Title"] = ActiveRecipe?.Name ?? Texts.Get<IRecipeEditorLanguage>().TriggerDefaultAiTitle;
                config.Parameters["Description"] = ActiveRecipe?.Description ?? "";
                config.Parameters["ReadOnly"] = true;
            }

            var item = new TriggerItemViewModel(config, SyncTriggersToRecipe, RemoveTrigger, () => ActiveRecipe);
            Triggers.Add(item);
            SyncTriggersToRecipe();
            StatusMessage = string.Format(Texts.Get<IRecipeEditorLanguage>().StatusTriggerAdded, type);
        }

        public void RemoveTrigger(TriggerItemViewModel item)
        {
            if (item != null && Triggers.Contains(item))
            {
                // The translations of the menu texts are by the trigger's place
                ActiveRecipe?.RemoveTriggerTranslations(Triggers.IndexOf(item));
                Triggers.Remove(item);
                SyncTriggersToRecipe();
                StatusMessage = Texts.Get<IRecipeEditorLanguage>().StatusTriggerRemoved;
            }
        }

        public void PerformAutoLayout()
        {
            var startIds = Nodes.Where(n => n.IsStartNode).Select(n => n.Id).ToList();
            if (startIds.Count == 0 && ActiveRecipe?.Flow?.StartNodes != null)
            {
                startIds = ActiveRecipe.Flow.StartNodes.ToList();
            }
            DagAutoLayout.ApplyLayout(Nodes, Connections, startIds);
        }

        public void Connect(StepPortViewModel source, StepPortViewModel target)
        {
            if (source == null || target == null) return;
            if (source.Node == target.Node)
            {
                StatusMessage = Texts.Get<IRecipeEditorLanguage>().StatusConnectStepItself;
                return;
            }

            // Ensure source is output and target is input
            StepPortViewModel fromPort;
            StepPortViewModel toPort;

            if (!source.IsInput && target.IsInput)
            {
                fromPort = source;
                toPort = target;
            }
            else if (source.IsInput && !target.IsInput)
            {
                fromPort = target;
                toPort = source;
            }
            else
            {
                StatusMessage = source.IsInput
                    ? Texts.Get<IRecipeEditorLanguage>().StatusConnectTwoInputs
                    : Texts.Get<IRecipeEditorLanguage>().StatusConnectTwoOutputs;
                return;
            }

            // Prevent duplicate connection from same source port to same target node
            bool exists = Connections.Any(c => c.Source == fromPort && c.TargetNode == toPort.Node);
            if (exists)
            {
                StatusMessage = string.Format(Texts.Get<IRecipeEditorLanguage>().StatusConnectionExists, fromPort.Node.DisplayName, toPort.Node.DisplayName);
                return;
            }

            var conn = new StepConnectionViewModel(fromPort, toPort, RemoveConnection);
            Connections.Add(conn);
            fromPort.IsConnected = true;
            toPort.IsConnected = true;
            SyncRecipeTransitions();
            ValidateGraphCycles();
            IsDirty = true;
            if (conn.IsCycle)
            {
                StatusMessage = string.Format(Texts.Get<IRecipeEditorLanguage>().StatusConnectedCycle, fromPort.Node.DisplayName, toPort.Node.DisplayName);
            }
            else
            {
                StatusMessage = string.Format(Texts.Get<IRecipeEditorLanguage>().StatusConnected, fromPort.Node.DisplayName, toPort.Node.DisplayName);
            }
        }

        /// <summary>
        /// Removes the connections from a removed branch or choice: kept, they would be saved as plain transitions of the step
        /// </summary>
        private void RemoveConnectionsFrom(StepPortViewModel port)
        {
            foreach (var conn in Connections.Where(c => c.Source == port).ToList())
            {
                RemoveConnection(conn);
            }
        }

        public void RemoveConnection(StepConnectionViewModel conn)
        {
            if (conn != null && Connections.Contains(conn))
            {
                Connections.Remove(conn);

                if (conn.Source != null)
                {
                    conn.Source.IsConnected = Connections.Any(c => c.Source == conn.Source);
                }
                if (conn.Target != null)
                {
                    conn.Target.IsConnected = Connections.Any(c => c.Target == conn.Target);
                }

                if (SelectedConnection == conn)
                {
                    SelectedConnection = null;
                }

                SyncRecipeTransitions();
                ValidateGraphCycles();
                IsDirty = true;
                StatusMessage = Texts.Get<IRecipeEditorLanguage>().StatusConnectionRemoved;
            }
        }

        /// <summary>
        /// Distance between two steps one under the other
        /// </summary>
        private const double StepSpacing = 140;

        /// <summary>
        /// Adds a step from the toolbox: into the selected connection, after the selected step (its next steps follow the
        /// new one), or on its own below the others.
        /// </summary>
        public void AddStep(string stepType)
        {
            if (string.IsNullOrEmpty(stepType)) return;

            if (SelectedConnection != null && Connections.Contains(SelectedConnection))
            {
                InsertStepIntoConnection(SelectedConnection, stepType);
                return;
            }
            if (SelectedNode != null && Nodes.Contains(SelectedNode) && !SelectedNode.HasDynamicOutputPorts && !SelectedNode.IsOutNode)
            {
                InsertStepAfter(SelectedNode, stepType);
                return;
            }

            // Position at center below existing nodes
            double y = Nodes.Count > 0 ? Nodes.Max(n => n.Location.Y) + StepSpacing : 100;
            var nodeVm = CreateStepNode(stepType, new Point(350, y), null, null);
            SelectedNode = nodeVm;
            StatusMessage = string.Format(Texts.Get<IRecipeEditorLanguage>().StatusStepAdded, stepType);
        }

        /// <summary>
        /// Puts a new step between the two steps of the connection: A -> B becomes A -> new -> B
        /// </summary>
        public void InsertStepIntoConnection(StepConnectionViewModel connection, string stepType)
        {
            if (connection == null || string.IsNullOrEmpty(stepType) || !Connections.Contains(connection)) return;
            var source = connection.Source;
            var target = connection.Target;
            var nodeVm = CreateStepNode(stepType, target.Node.Location, source.Node, target.Node);

            PutNodeIntoConnection(connection, nodeVm);
            StatusMessage = string.Format(Texts.Get<IRecipeEditorLanguage>().StatusStepInsertedBetween, stepType, source.Node.DisplayName, target.Node.DisplayName);
        }

        /// <summary>
        /// Puts a new step right after the step: its next steps follow the new one
        /// </summary>
        public void InsertStepAfter(StepNodeViewModel previous, string stepType)
        {
            if (previous == null || string.IsNullOrEmpty(stepType)) return;
            var outgoing = Connections.Where(c => c.Source == previous.OutputPort).ToList();
            var location = new Point(previous.Location.X, previous.Location.Y + StepSpacing);
            var nodeVm = CreateStepNode(stepType, location, previous, outgoing.Count == 1 ? outgoing[0].TargetNode : null);

            foreach (var connection in outgoing)
            {
                var target = connection.Target;
                RemoveConnection(connection);
                // A decision: each of its branches leads to the next step until it is changed
                foreach (var port in GetOutgoingPorts(nodeVm))
                {
                    Connect(port, target);
                }
            }
            Connect(previous.OutputPort, nodeVm.InputPort);
            SelectedNode = nodeVm;
            ScheduleAutoLayout();
            StatusMessage = string.Format(Texts.Get<IRecipeEditorLanguage>().StatusStepInsertedAfter, stepType, previous.DisplayName);
        }

        private StepNodeViewModel CreateStepNode(string stepType, Point location, StepNodeViewModel previous, StepNodeViewModel next)
        {
            string id = $"{stepType.ToLowerInvariant()}_{Guid.NewGuid().ToString("N").Substring(0, 4)}";
            var config = new RecipeNodeConfig(id, stepType, stepType);

            // Set defaults
            SetDefaultParametersForStep(config);
            if (string.Equals(stepType, WellKnownStepTypes.Slot, StringComparison.OrdinalIgnoreCase))
            {
                string slotName = GuessSlotName(previous, next);
                config.Set("Name", slotName);
                config.Name = slotName;
            }

            var nodeVm = new StepNodeViewModel(config, location, SetStartNode, DeleteNode, HandleNodeIdChanged, OnNodeStartToggled);
            nodeVm.RecipeNameProvider = () => RecipeTitle;
            nodeVm.SlotExtensionsProvider = GetSlotExtensions;
            nodeVm.OtherNodesProvider = () => Nodes.Where(n => n != nodeVm);
            nodeVm.AvailableRecipesProvider = () => AvailableRecipes;
            nodeVm.StepErrorTransitionProvider = FindStepErrorTransition;
            nodeVm.StepErrorTransitionSetter = SetStepErrorTransition;
            nodeVm.PortRemovedHandler = RemoveConnectionsFrom;
            if (Nodes.Count == 0)
            {
                nodeVm.IsStartNode = true;
                if (ActiveRecipe != null) ActiveRecipe.Flow.StartNodes = new List<string> { id };
            }

            Nodes.Add(nodeVm);
            if (ActiveRecipe != null)
            {
                ActiveRecipe.Nodes.Add(config);
            }
            IsDirty = true;
            ShowStepsRequested?.Invoke(nodeVm);
            return nodeVm;
        }

        /// <summary>
        /// The slot which fits where a slot is put: after an export AfterExport, before an export BeforeExport, otherwise AfterCapture
        /// </summary>
        private static string GuessSlotName(StepNodeViewModel previous, StepNodeViewModel next)
        {
            if (previous != null && WellKnownStepTypes.IsDestination(previous.StepType)) return RecipeSlots.AfterExport;
            if (next != null && WellKnownStepTypes.IsDestination(next.StepType)) return RecipeSlots.BeforeExport;
            return RecipeSlots.AfterCapture;
        }
        private void HandleNodeIdChanged(StepNodeViewModel node, string oldId, string newId)
        {
            if (node == null || string.IsNullOrWhiteSpace(newId) || string.Equals(oldId, newId, StringComparison.OrdinalIgnoreCase)) return;
            if (node.IsBoundary)
            {
                node.ResetId(oldId);
                StatusMessage = Texts.Get<IRecipeEditorLanguage>().StatusInOutNames;
                return;
            }

            // Check for collision with another node
            bool duplicate = Nodes.Any(n => n != node && string.Equals(n.Id, newId, StringComparison.OrdinalIgnoreCase));
            if (duplicate)
            {
                StatusMessage = string.Format(Texts.Get<IRecipeEditorLanguage>().StatusRenameExists, newId);
                node.ResetId(oldId);
                return;
            }

            // Update StartNodes
            if (ActiveRecipe?.Flow?.StartNodes != null)
            {
                for (int i = 0; i < ActiveRecipe.Flow.StartNodes.Count; i++)
                {
                    if (string.Equals(ActiveRecipe.Flow.StartNodes[i], oldId, StringComparison.OrdinalIgnoreCase))
                    {
                        ActiveRecipe.Flow.StartNodes[i] = newId;
                    }
                }
            }

            // Update the transitions
            foreach (var transition in ActiveRecipe?.Flow?.Transitions ?? new List<RecipeTransition>())
            {
                if (string.Equals(transition?.From, oldId, StringComparison.OrdinalIgnoreCase)) transition.From = newId;
                if (string.Equals(transition?.To, oldId, StringComparison.OrdinalIgnoreCase)) transition.To = newId;
            }
            // The error transitions are written from their list
            foreach (var errorTransition in ErrorTransitions)
            {
                if (string.Equals(errorTransition.FromNodeId, oldId, StringComparison.OrdinalIgnoreCase)) errorTransition.FromNodeId = newId;
                if (string.Equals(errorTransition.ToNodeId, oldId, StringComparison.OrdinalIgnoreCase)) errorTransition.ToNodeId = newId;
            }

            ActiveRecipe?.RenameNodeTranslations(oldId, newId);

            SyncRecipeTransitions();
            IsDirty = true;
            StatusMessage = string.Format(Texts.Get<IRecipeEditorLanguage>().StatusRenamedStep, oldId, newId);
        }

        public void DeleteNode(StepNodeViewModel nodeToDelete)
        {
            if (nodeToDelete == null) return;
            if (nodeToDelete.IsBoundary)
            {
                StatusMessage = Texts.Get<IRecipeEditorLanguage>().StatusInOutDelete;
                return;
            }
            var connsToRemove = Connections.Where(c => c.SourceNode == nodeToDelete || c.TargetNode == nodeToDelete).ToList();
            foreach (var c in connsToRemove)
            {
                Connections.Remove(c);
            }

            Nodes.Remove(nodeToDelete);
            ActiveRecipe?.Nodes.Remove(nodeToDelete.Config);

            // Update port IsConnected flags for all remaining nodes
            foreach (var n in Nodes)
            {
                n.InputPort.IsConnected = Connections.Any(c => c.Target == n.InputPort);
                n.OutputPort.IsConnected = Connections.Any(c => c.Source == n.OutputPort);
                foreach (var b in n.ConditionBranches)
                {
                    b.Port.IsConnected = Connections.Any(c => c.Source == b.Port);
                }
                foreach (var p in n.PromptChoices)
                {
                    p.Port.IsConnected = Connections.Any(c => c.Source == p.Port);
                }
            }

            SyncRecipeTransitions();
            ValidateGraphCycles();

            if (SelectedNode == nodeToDelete)
            {
                SelectedNode = Nodes.FirstOrDefault();
            }
            IsDirty = true;
            StatusMessage = string.Format(Texts.Get<IRecipeEditorLanguage>().StatusDeletedStep, nodeToDelete.DisplayName, nodeToDelete.Id);
        }

        public void DeleteSelected()
        {
            if (SelectedConnection != null)
            {
                RemoveConnection(SelectedConnection);
                return;
            }

            if (SelectedNode != null)
            {
                DeleteNode(SelectedNode);
            }
        }

        public void SyncRecipeTransitions()
        {
            if (ActiveRecipe?.Flow == null) return;
            var flow = new RecipeFlowConfig();
            var extensionStarts = new List<string>();

            foreach (var c in Connections)
            {
                if (c.SourceNode != null && c.TargetNode != null)
                {
                    // In: the start steps of an automatic step; connections to Out are transitions to "Out"
                    if (c.SourceNode.IsInNode)
                    {
                        if (!c.TargetNode.IsBoundary) extensionStarts.Add(c.TargetNode.Id);
                        continue;
                    }
                    if (c.SourceNode.IsOutNode || c.TargetNode.IsInNode)
                    {
                        continue;
                    }
                    var branch = c.SourceNode.ConditionBranches.FirstOrDefault(b => b.Port == c.Source);
                    var promptChoice = c.SourceNode.PromptChoices.FirstOrDefault(p => p.Port == c.Source);
                    if (branch != null)
                    {
                        flow.AddConditionalTransition(c.SourceNode.Id, branch.Key, c.TargetNode.Id);
                    }
                    else if (promptChoice != null)
                    {
                        flow.AddConditionalTransition(c.SourceNode.Id, promptChoice.Key, c.TargetNode.Id);
                    }
                    else
                    {
                        flow.AddTransition(c.SourceNode.Id, c.TargetNode.Id);
                    }
                }
            }

            ActiveRecipe.Flow.StartNodes = _extension != null
                ? extensionStarts.Distinct(StringComparer.OrdinalIgnoreCase).ToList()
                : Nodes.Where(n => n.IsStartNode).Select(n => n.Id).ToList();
            flow.Transitions.AddRange(ErrorTransitions.Select(e => e.ToConfig()));
            ActiveRecipe.Flow.Transitions = flow.Transitions;
        }

        private void ValidateGraphCycles()
        {
            var valResult = _extension != null ? RecipeValidator.Validate(BuildExtension(sync: false)) : RecipeValidator.Validate(ActiveRecipe);
            bool hasCycle = !valResult.IsValid && valResult.Errors.Any(e => e.IndexOf("cycle", StringComparison.OrdinalIgnoreCase) >= 0);

            foreach (var c in Connections) c.IsCycle = hasCycle;
            foreach (var n in Nodes) n.IsInCycle = hasCycle;

            if (!valResult.IsValid)
            {
                StatusMessage = string.Format(Texts.Get<IRecipeEditorLanguage>().StatusValidationWarning, valResult.Errors.FirstOrDefault());
            }
            else if (valResult.Warnings.Count > 0)
            {
                StatusMessage = string.Format(Texts.Get<IRecipeEditorLanguage>().StatusValidationWarning, valResult.Warnings[0]);
            }
            else
            {
                StatusMessage = Texts.Get<IRecipeEditorLanguage>().StatusDagValid;
            }
        }

        private void UpdateConnectionHighlighting()
        {
            foreach (var c in Connections)
            {
                c.IsActive = (SelectedNode != null && (c.SourceNode == SelectedNode || c.TargetNode == SelectedNode));
            }
        }

        public void AddErrorTransition()
        {
            string fallbackTarget = Nodes.FirstOrDefault(n => n.IsDynamicDestination)?.Id 
                                  ?? Nodes.FirstOrDefault(n => string.Equals(n.StepType, WellKnownStepTypes.Editor, StringComparison.OrdinalIgnoreCase))?.Id
                                  ?? Nodes.FirstOrDefault()?.Id;
            var defaultConfig = new RecipeTransition("*", fallbackTarget) { OnError = "*" };
            var item = new ErrorTransitionItemViewModel(defaultConfig, DeleteErrorTransition, () => Nodes, () => AvailableRecipes);
            ErrorTransitions.Add(item);
            SyncRecipeTransitions();
            IsDirty = true;
            StatusMessage = Texts.Get<IRecipeEditorLanguage>().StatusErrorRouteAdded;
        }

        public void DeleteErrorTransition(ErrorTransitionItemViewModel item)
        {
            if (item == null) return;
            ErrorTransitions.Remove(item);
            SyncRecipeTransitions();
            IsDirty = true;
            StatusMessage = Texts.Get<IRecipeEditorLanguage>().StatusErrorRouteRemoved;
        }

        private void RefreshErrorRouting()
        {
            foreach (var node in Nodes)
            {
                node.RefreshErrorRouting();
            }
        }

        /// <summary>
        /// The error transition from a step for any error: what the step's "On error" shows.
        /// </summary>
        private ErrorTransitionItemViewModel FindStepErrorTransition(string nodeId) =>
            ErrorTransitions.FirstOrDefault(e => string.Equals(e.FromNodeId, nodeId, StringComparison.OrdinalIgnoreCase) && e.ErrorType == "*");

        /// <summary>
        /// The step's "On error": sets its error transition for any error to a step or a recipe, or removes it.
        /// </summary>
        private void SetStepErrorTransition(string nodeId, string toNodeId, string recipeId)
        {
            if (string.IsNullOrEmpty(nodeId)) return;
            var existing = FindStepErrorTransition(nodeId);
            if (string.IsNullOrEmpty(toNodeId) && string.IsNullOrEmpty(recipeId))
            {
                if (existing == null) return;
                ErrorTransitions.Remove(existing);
            }
            else if (existing == null)
            {
                var config = new RecipeTransition(nodeId, toNodeId) { OnError = "*", Recipe = recipeId };
                ErrorTransitions.Add(new ErrorTransitionItemViewModel(config, DeleteErrorTransition, () => Nodes, () => AvailableRecipes));
            }
            else
            {
                existing.TargetType = string.IsNullOrEmpty(recipeId) ? "Step" : "Recipe";
                existing.ToNodeId = toNodeId;
                existing.TargetRecipeId = recipeId;
            }
            SyncRecipeTransitions();
            IsDirty = true;
        }

        /// <summary>
        /// The extensions which plug into a slot of the recipe, by order: they target the recipe and the slot accepts them.
        /// Shown greyed out on the slot; "(off)" when the user switched it off or not for this recipe.
        /// </summary>
        private IReadOnlyList<string> GetSlotExtensions(StepNodeViewModel node)
        {
            string slotName = RecipeSlots.GetSlotName(node?.Config);
            var recipe = _activeRecipe;
            if (slotName == null || recipe == null || _recipeManager == null) return Array.Empty<string>();
            try
            {
                return _recipeManager.GetAllExtensions()
                    .Where(e => e.SlotName == slotName && RecipeSlots.Accepts(node.Config, e.Id) && RecipeComposer.Targets(e, recipe))
                    .OrderBy(e => e.Extends.Order).ThenBy(e => e.Id, StringComparer.OrdinalIgnoreCase)
                    .Select(e =>
                    {
                        string name = RecipeText.Translate(e.Name ?? e.Id);
                        return RecipeExtensionSettings.FromStore(e).AllowsRecipe(recipe.Id) ? name : string.Format(Texts.Get<IRecipeEditorLanguage>().ExtensionOffSuffix, name);
                    })
                    .ToList();
            }
            catch (Exception ex)
            {
                Log.Debug("Couldn't find the extensions of a slot", ex);
                return Array.Empty<string>();
            }
        }

        /// <summary>
        /// Asks what the new recipe starts with (a template or a copy of a recipe) and opens it
        /// </summary>
        public void ChooseNewRecipe()
        {
            var dlg = new NewRecipeWindow(GetNewRecipeChoices(), GetRecipesToCopy())
            {
                Owner = Application.Current?.Windows.OfType<RecipeEditorWindow>().FirstOrDefault()
            };
            if (dlg.ShowDialog() != true || dlg.SelectedChoice == null) return;
            if (dlg.SelectedChoice.IsCopy)
            {
                NewRecipeFrom(dlg.SelectedRecipe);
            }
            else
            {
                NewRecipe(dlg.SelectedChoice.Template);
            }
        }

        /// <summary>
        /// The entries of the New recipe window: the templates and, when there is a recipe, a copy of one
        /// </summary>
        public IList<NewRecipeChoice> GetNewRecipeChoices()
        {
            var language = Texts.Get<IRecipeEditorLanguage>();
            var choices = new List<NewRecipeChoice>
            {
                new NewRecipeChoice(NewRecipeTemplate.Empty, language.TemplateEmptyName, language.TemplateEmptyDescription),
                new NewRecipeChoice(NewRecipeTemplate.HotkeyOpensWindow, language.TemplateHotkeyWindowName, language.TemplateHotkeyWindowDescription),
                new NewRecipeChoice(NewRecipeTemplate.CaptureRegionToFile, language.TemplateRegionToFileName, language.TemplateRegionToFileDescription)
            };
            // Capturing from a camera is still in beta
            if (IniConfigRegistry.TryGetSection<ICoreConfiguration>(out var coreConfiguration) && coreConfiguration.IsBetaTester)
            {
                choices.Add(new NewRecipeChoice(NewRecipeTemplate.CaptureDeviceWithoutPreview, language.TemplateCaptureDeviceName, language.TemplateCaptureDeviceDescription));
            }
            if (AvailableRecipes.Any(r => r != null))
            {
                choices.Add(new NewRecipeChoice(NewRecipeTemplate.CopyOfRecipe, language.TemplateCopyName, language.TemplateCopyDescription));
            }
            return choices;
        }

        /// <summary>
        /// The recipes a new one can be a copy of, by name
        /// </summary>
        public IList<CaptureRecipe> GetRecipesToCopy() =>
            AvailableRecipes.Where(r => r != null).OrderBy(r => r.DisplayName, StringComparer.CurrentCultureIgnoreCase).ToList();

        private static string NewRecipeId() => $"recipe_{Guid.NewGuid().ToString("N").Substring(0, 6)}";

        /// <summary>
        /// A Hotkey trigger without a key: the recipe does nothing on its own until one is recorded
        /// </summary>
        private static TriggerConfig CreateHotkeyTriggerWithoutKey() =>
            TriggerConfig.CreateHotkey(NoHotkey, string.Format(Texts.Get<IRecipeEditorLanguage>().TriggerDefaultName, TriggerConfig.TypeHotkey));

        /// <summary>
        /// The value of a Hotkey trigger without a key
        /// </summary>
        private const string NoHotkey = "None";

        /// <summary>
        /// An empty recipe, for the recipe manager and Ctrl+N callers which don't ask
        /// </summary>
        public void NewRecipe() => NewRecipe(NewRecipeTemplate.Empty);

        /// <summary>
        /// Opens a new recipe made from a template; for <see cref="NewRecipeTemplate.CopyOfRecipe"/> use <see cref="NewRecipeFrom"/>
        /// </summary>
        public void NewRecipe(NewRecipeTemplate template)
        {
            if (!ConfirmDiscardChanges()) return;
            var language = Texts.Get<IRecipeEditorLanguage>();
            CaptureRecipe recipe;
            switch (template)
            {
                case NewRecipeTemplate.HotkeyOpensWindow:
                    recipe = new CaptureRecipe(NewRecipeId(), language.TemplateHotkeyWindowName, language.TemplateHotkeyWindowDescription)
                        .AddNode(new RecipeNodeConfig("open_window", WellKnownStepTypes.OpenWindow, WellKnownStepTypes.OpenWindow).Set("Window", "QuickSettings"));
                    recipe.Flow = new RecipeFlowConfig("open_window");
                    recipe.ShowInContextMenu = false;
                    recipe.Triggers.Add(CreateHotkeyTriggerWithoutKey());
                    break;
                case NewRecipeTemplate.CaptureRegionToFile:
                    recipe = new CaptureRecipe(NewRecipeId(), language.TemplateRegionToFileName, language.TemplateRegionToFileDescription)
                        .AddNode(RecipeStepConfig.CreateSource("acquire", CaptureSourceType.Region))
                        .AddNode(RecipeStepConfig.CreateSelection("select"))
                        .AddNode(RecipeStepConfig.CreateSaveFile("save_file"));
                    recipe.Flow = new RecipeFlowConfig("acquire")
                        .AddTransition("acquire", "select")
                        .AddTransition("select", "save_file");
                    recipe.Triggers.Add(CreateHotkeyTriggerWithoutKey());
                    break;
                case NewRecipeTemplate.CaptureDeviceWithoutPreview:
                    // Without Preview: the device chosen last in the preview, the first picture after the warm-up
                    recipe = new CaptureRecipe(NewRecipeId(), language.TemplateCaptureDeviceName, language.TemplateCaptureDeviceDescription)
                        .AddNode(RecipeStepConfig.CreateSource("acquire", CaptureSourceType.CaptureDevice, captureMouse: false))
                        .AddNode(RecipeStepConfig.CreateDestinations("export"))
                        .AddNode(RecipeStepConfig.CreateNotification("notify"));
                    recipe.Flow = new RecipeFlowConfig("acquire")
                        .AddTransition("acquire", "export")
                        .AddTransition("export", "notify");
                    recipe.Triggers.Add(CreateHotkeyTriggerWithoutKey());
                    break;
                default:
                    recipe = new CaptureRecipe(NewRecipeId(), language.NewRecipeName, language.NewRecipeDescription)
                    {
                        Flow = new RecipeFlowConfig()
                    };
                    break;
            }
            OpenNewRecipe(recipe);
        }

        /// <summary>
        /// Opens a new recipe which is a copy of the recipe: its own id and name, and its hotkeys removed so they don't clash
        /// </summary>
        public void NewRecipeFrom(CaptureRecipe source)
        {
            if (source == null || !ConfirmDiscardChanges()) return;
            var copy = source.Clone();
            copy.Id = NewRecipeId();
            copy.Name = string.Format(Texts.Get<IRecipeEditorLanguage>().NewRecipeCopyName, source.DisplayName);
            copy.IsBuiltIn = false;
            copy.IsOverridden = false;
            copy.IsEnabled = true;
            copy.FilePath = null;
            copy.ProposedBy = null;
            // The translated names are those of the original
            if (copy.Translations != null)
            {
                foreach (var texts in copy.Translations.Values.Where(t => t != null))
                {
                    texts.Remove(FlowDefinition.TranslationName);
                }
            }
            foreach (var trigger in copy.Triggers.Where(t => string.Equals(t.TriggerType, TriggerConfig.TypeHotkey, StringComparison.OrdinalIgnoreCase)))
            {
                trigger.SetParameter(TriggerConfig.HotkeyParameter, NoHotkey);
            }
            OpenNewRecipe(copy);
        }

        private void OpenNewRecipe(CaptureRecipe recipe)
        {
            ErrorTransitions.Clear();
            _openedFromContent = null;
            ActiveRecipe = recipe;
            // Never saved: unsaved until it is
            _savedContent = null;
            IsDirty = true;
            StatusMessage = Texts.Get<IRecipeEditorLanguage>().StatusRecipeCreated;
        }

        public void OpenRecipeManager()
        {
            var vm = new RecipeManagerViewModel(
                _recipeManager,
                SimpleServiceProvider.Current?.GetInstance<ICapturePipeline>(isOptional: true),
                selected =>
                {
                    RefreshAvailableRecipes();
                    SelectRecipeById(selected.Id);
                },
                () =>
                {
                    // Once the recipe manager is closed: the New recipe window opens over the editor
                    _ = Application.Current?.Dispatcher.BeginInvoke(new Action(ChooseNewRecipe));
                },
                OpenExtension);

            var dlg = new RecipeManagerWindow(vm)
            {
                Owner = Application.Current?.Windows.OfType<RecipeEditorWindow>().FirstOrDefault()
            };
            dlg.ShowDialog();
            RefreshAvailableRecipes();
            if (ActiveRecipe != null)
            {
                SelectRecipeById(ActiveRecipe.Id);
            }
        }

        public void UnloadActiveRecipe()
        {
            if (!CanUnloadActiveRecipe || ActiveRecipe == null) return;
            RefreshUnsavedState();

            string title = ActiveRecipe.IsOverridden ? Texts.Get<IRecipeEditorLanguage>().TitleResetRecipe : Texts.Get<IRecipeEditorLanguage>().TitleUnloadRecipe;
            string msg = ActiveRecipe.IsOverridden
                ? string.Format(Texts.Get<IRecipeEditorLanguage>().ConfirmResetActiveRecipe, ActiveRecipe.Name)
                : string.Format(Texts.Get<IRecipeEditorLanguage>().ConfirmUnloadActiveRecipe, ActiveRecipe.Name);

            if (IsDirty)
            {
                msg += "\n\n" + Texts.Get<IRecipeEditorLanguage>().UnsavedChangesDiscarded;
            }
            if (ThemedMessageBox.Show(msg, title, MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes)
            {
                return;
            }
            // Discarded: what Greenshot has after this is shown
            _savedContent = GetCurrentContent();
            IsDirty = false;

            string recipeId = ActiveRecipe.Id;
            if (ActiveRecipe.IsOverridden)
            {
                _recipeManager?.ResetToDefault(recipeId);
            }
            else
            {
                _recipeManager?.UnregisterRecipe(recipeId);
            }

            // Shows the built-in recipe after a reset, or the first recipe after an unload
            _openedFromContent = null;
            RefreshAvailableRecipes();
            if (AvailableRecipes.Count == 0)
            {
                OpenWorkingCopy(null);
            }

            StatusMessage = string.Format(Texts.Get<IRecipeEditorLanguage>().StatusRecipeUnloaded, recipeId);
        }

        public void OpenRecipeDialog()
        {
            string recipeFile = FileDialogs.PickFileToOpen(IntPtr.Zero, RecipeSerializer.RecipeFileFilter, Texts.Get<IRecipeEditorLanguage>().TitleOpenRecipe);
            if (recipeFile != null && ConfirmDiscardChanges())
            {
                try
                {
                    if (_recipeManager != null)
                    {
                        var valResult = _recipeManager.LoadRecipeFromFile(recipeFile);
                        if (!valResult.IsValid)
                        {
                            string msg = Texts.Get<IRecipeEditorLanguage>().ErrorRecipeFailedValidation + "\n" + string.Join("\n", valResult.Errors);
                            ThemedMessageBox.Show(msg, Texts.Get<IRecipeEditorLanguage>().TitleValidationError, MessageBoxButton.OK, MessageBoxImage.Warning);
                            StatusMessage = string.Format(Texts.Get<IRecipeEditorLanguage>().StatusRecipeFailedValidation, Path.GetFileName(recipeFile));
                        }
                        else if (_recipeManager.GetAllExtensions().FirstOrDefault(e => string.Equals(e.FilePath, Path.GetFullPath(recipeFile), StringComparison.OrdinalIgnoreCase)) is RecipeExtension loadedExtension)
                        {
                            // An automatic step file
                            OpenExtensionCopy(loadedExtension, RecipeSerializer.Serialize(loadedExtension));
                            StatusMessage = string.Format(Texts.Get<IRecipeEditorLanguage>().StatusLoadedExtension, Path.GetFileName(recipeFile));
                        }
                        else
                        {
                            RefreshAvailableRecipes();
                            var newlyLoaded = AvailableRecipes.FirstOrDefault(r => string.Equals(r.FilePath, recipeFile, StringComparison.OrdinalIgnoreCase))
                                              ?? AvailableRecipes.LastOrDefault();
                            if (newlyLoaded != null)
                            {
                                OpenWorkingCopy(newlyLoaded);
                            }
                            StatusMessage = string.Format(Texts.Get<IRecipeEditorLanguage>().StatusLoadedRegisteredFile, Path.GetFileName(recipeFile));
                        }
                    }
                    else
                    {
                        var recipe = RecipeSerializer.LoadFromFile(recipeFile);
                        var valResult = RecipeValidator.Validate(recipe);
                        if (!valResult.IsValid)
                        {
                            string msg = Texts.Get<IRecipeEditorLanguage>().ErrorRecipeFailedValidation + "\n" + string.Join("\n", valResult.Errors);
                            ThemedMessageBox.Show(msg, Texts.Get<IRecipeEditorLanguage>().TitleValidationError, MessageBoxButton.OK, MessageBoxImage.Warning);
                            StatusMessage = string.Format(Texts.Get<IRecipeEditorLanguage>().StatusRecipeFailedValidation, Path.GetFileName(recipeFile));
                        }
                        else
                        {
                            recipe.FilePath = recipeFile;
                            ActiveRecipe = recipe;
                            StatusMessage = string.Format(Texts.Get<IRecipeEditorLanguage>().StatusLoadedFile, Path.GetFileName(recipeFile));
                        }
                    }
                }
                catch (Exception ex)
                {
                    ThemedMessageBox.Show(Texts.Recipe.ImportFailed + "\n" + ex.Message, Texts.Get<IRecipeEditorLanguage>().TitleErrorLoadingRecipe, MessageBoxButton.OK, MessageBoxImage.Error);
                }
            }
        }

        public void SaveRecipe() => TrySaveRecipe();

        /// <summary>
        /// Saves the recipe, to a new file when it has none. False when it wasn't saved.
        /// </summary>
        public bool TrySaveRecipe()
        {
            if (ActiveRecipe == null) return false;
            SyncRecipeTransitions();
            SyncTriggersToRecipe();

            if (string.IsNullOrEmpty(ActiveRecipe.FilePath))
            {
                return TrySaveAsRecipe();
            }

            try
            {
                if (!SaveActiveRecipeTo(ActiveRecipe.FilePath)) return false;
                StatusMessage = string.Format(Texts.Get<IRecipeEditorLanguage>().StatusSavedRecipe, Path.GetFileName(ActiveRecipe.FilePath));
                return true;
            }
            catch (Exception ex)
            {
                ThemedMessageBox.Show(Texts.Get<IRecipeEditorLanguage>().ErrorSaveRecipe + "\n" + ex.Message, Texts.Get<IRecipeEditorLanguage>().TitleErrorSavingRecipe, MessageBoxButton.OK, MessageBoxImage.Error);
                return false;
            }
        }

        /// <summary>
        /// Saves the recipe through the recipe manager, which renews its approval for exactly the saved content (and asks only when
        /// the change adds something that needs a decision). False when it wasn't saved.
        /// </summary>
        private bool SaveActiveRecipeTo(string filePath)
        {
            // A translation of a removed node or choice would make the file invalid
            ActiveRecipe.RemoveUnusedTranslations();
            if (_extension != null)
            {
                return SaveActiveExtensionTo(filePath);
            }
            if (_recipeManager == null)
            {
                RecipeSerializer.SaveToFile(ActiveRecipe, filePath);
                ActiveRecipe.FilePath = filePath;
                MarkAsSaved();
                return true;
            }
            // The manager registers what it saves: give it a copy, the editor keeps working on its own
            var saved = ActiveRecipe.Clone();
            var result = _recipeManager.SaveRecipeToFile(saved, filePath);
            if (!result.IsValid)
            {
                ThemedMessageBox.Show(string.Join("\n", result.Errors), Texts.Get<IRecipeEditorLanguage>().TitleRecipeNotSaved, MessageBoxButton.OK, MessageBoxImage.Warning);
                StatusMessage = Texts.Get<IRecipeEditorLanguage>().StatusRecipeNotSaved;
                return false;
            }
            ActiveRecipe.FilePath = saved.FilePath;
            ActiveRecipe.IsBuiltIn = saved.IsBuiltIn;
            ActiveRecipe.IsOverridden = saved.IsOverridden;
            ActiveRecipe.ProposedBy = saved.ProposedBy;
            _openedFromContent = RecipeSerializer.Serialize(saved);
            MarkAsSaved();
            OnPropertyChanged(nameof(CanUnloadActiveRecipe));
            OnPropertyChanged(nameof(UnloadActiveRecipeText));
            OnPropertyChanged(nameof(UnloadActiveRecipeToolTip));
            return true;
        }

        public void SaveAsRecipe() => TrySaveAsRecipe();

        /// <summary>
        /// Saves the recipe to a file the user picks. False when it wasn't saved.
        /// </summary>
        public bool TrySaveAsRecipe()
        {
            if (ActiveRecipe == null) return false;
            SyncRecipeTransitions();
            SyncTriggersToRecipe();

            string recipeFile = FileDialogs.PickFileToSave(IntPtr.Zero, RecipeSerializer.RecipeFileFilter, $"{ActiveRecipe.Id}.gsrecipe.json", Texts.Get<IRecipeEditorLanguage>().TitleSaveRecipeAs);
            if (recipeFile != null)
            {
                try
                {
                    if (!SaveActiveRecipeTo(recipeFile)) return false;
                    StatusMessage = string.Format(Texts.Get<IRecipeEditorLanguage>().StatusSavedRecipe, Path.GetFileName(recipeFile));
                    return true;
                }
                catch (Exception ex)
                {
                    ThemedMessageBox.Show(Texts.Get<IRecipeEditorLanguage>().ErrorSaveRecipe + "\n" + ex.Message, Texts.Get<IRecipeEditorLanguage>().TitleErrorSavingRecipe, MessageBoxButton.OK, MessageBoxImage.Error);
                }
            }
            return false;
        }

        public async Task ExecuteTestRunAsync()
        {
            if (ActiveRecipe == null) return;
            if (_extension != null)
            {
                ThemedMessageBox.Show(Texts.Get<IRecipeEditorLanguage>().TestRunExtensionInfo,
                    Texts.Get<IRecipeEditorLanguage>().TitleTestRun, MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }
            SyncRecipeTransitions();

            var valResult = RecipeValidator.Validate(ActiveRecipe);
            if (!valResult.IsValid)
            {
                ThemedMessageBox.Show(Texts.Get<IRecipeEditorLanguage>().ErrorTestRunValidation + "\n\n" + string.Join("\n", valResult.Errors), Texts.Get<IRecipeEditorLanguage>().TitleValidationError, MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            StatusMessage = string.Format(Texts.Get<IRecipeEditorLanguage>().StatusTestRunExecuting, ActiveRecipe.Name);
            try
            {
                var result = await TestRun.RunAsync(ActiveRecipe);
                string error = TestRun.ErrorOf(result);
                if (error != null)
                {
                    throw new InvalidOperationException(error, result.Error);
                }

                StatusMessage = string.Format(Texts.Get<IRecipeEditorLanguage>().StatusTestRunEnded, ActiveRecipe.Name, result.State);
            }
            catch (Exception ex)
            {
                StatusMessage = string.Format(Texts.Get<IRecipeEditorLanguage>().StatusTestRunError, ex.Message);
                ThemedMessageBox.Show(Texts.Get<IRecipeEditorLanguage>().ErrorExecution + "\n" + ex.Message, Texts.Get<IRecipeEditorLanguage>().TitleExecutionError, MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        public void ToggleJsonView()
        {
            if (!IsJsonViewVisible)
            {
                SyncRecipeTransitions();
                RawJsonText = _extension != null ? RecipeSerializer.Serialize(BuildExtension()) : RecipeSerializer.Serialize(ActiveRecipe);
                IsJsonViewVisible = true;
                IsMermaidViewVisible = false;
            }
            else
            {
                IsJsonViewVisible = false;
            }
        }

        public void ApplyJson()
        {
            try
            {
                if (_extension != null)
                {
                    ApplyExtensionJson();
                    return;
                }
                var parsed = RecipeSerializer.Deserialize(RawJsonText);
                // The same recipe, changed: it keeps its file and what was saved
                var previous = ActiveRecipe;
                if (previous != null)
                {
                    parsed.FilePath = previous.FilePath;
                    parsed.IsBuiltIn = previous.IsBuiltIn;
                    parsed.IsOverridden = previous.IsOverridden;
                    parsed.IsEnabled = previous.IsEnabled;
                    parsed.ProposedBy = previous.ProposedBy;
                }
                string savedContent = _savedContent;
                RecordHistory(GetCurrentContent(), force: true);
                var memento = _currentMemento;
                var undo = _undoHistory.ToList();
                _isRestoring = true;
                try
                {
                    ActiveRecipe = parsed;
                }
                finally
                {
                    _isRestoring = false;
                }
                _savedContent = savedContent;
                // Undo goes back to the recipe before the JSON was applied
                if (memento != null)
                {
                    _undoHistory.Clear();
                    _undoHistory.AddRange(undo);
                    _currentMemento = memento;
                }
                IsJsonViewVisible = false;
                RefreshUnsavedState();
                RecordHistory(GetCurrentContent(), force: true);
                StatusMessage = Texts.Get<IRecipeEditorLanguage>().StatusJsonApplied;
            }
            catch (Exception ex)
            {
                ThemedMessageBox.Show(Texts.Get<IRecipeEditorLanguage>().ErrorInvalidJson + "\n" + ex.Message, Texts.Get<IRecipeEditorLanguage>().TitleJsonError, MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        public void ToggleMermaidView()
        {
            if (!IsMermaidViewVisible)
            {
                SyncRecipeTransitions();
                MermaidText = GenerateMermaidDsl(ActiveRecipe);
                IsMermaidViewVisible = true;
                IsJsonViewVisible = false;
            }
            else
            {
                IsMermaidViewVisible = false;
            }
        }

        /// <summary>
        /// Opens the list of what a ${...} of the active recipe can use, built from the recipe as it is now
        /// </summary>
        public void ShowExpressionHelp()
        {
            if (ActiveRecipe == null)
            {
                return;
            }
            SyncRecipeTransitions();
            Base.Wpf.Views.ExpressionHelpWindow.ShowFor(RecipeExpressionHelp.For(ActiveRecipe), Application.Current?.Windows.OfType<RecipeEditorWindow>().FirstOrDefault());
        }

        public void CopyMermaidToClipboard()
        {
            try
            {
                if (!string.IsNullOrEmpty(MermaidText))
                {
                    ClipboardHelper.SetClipboardData(MermaidText);
                    StatusMessage = Texts.Get<IRecipeEditorLanguage>().StatusMermaidCopied;
                }
            }
            catch (Exception ex)
            {
                StatusMessage = string.Format(Texts.Get<IRecipeEditorLanguage>().StatusCopyFailed, ex.Message);
            }
        }

        public string GenerateMermaidDsl(CaptureRecipe recipe)
        {
            if (recipe == null) return "flowchart TD\n";

            var sb = new System.Text.StringBuilder();
            sb.AppendLine("flowchart TD");

            var startNodes = recipe.Flow?.StartNodes?.Where(sn => !string.IsNullOrWhiteSpace(sn)).ToList() 
                             ?? (recipe.Nodes.Count > 0 ? new List<string> { recipe.Nodes[0].Id } : new List<string>());

            var triggerNodeIds = new List<string>();

            // Triggers Subgraph
            if (recipe.Triggers != null && recipe.Triggers.Count > 0)
            {
                sb.AppendLine("    %% Triggers");
                sb.AppendLine("    subgraph Triggers [\"🚀 Triggers\"]");
                for (int i = 0; i < recipe.Triggers.Count; i++)
                {
                    var t = recipe.Triggers[i];
                    string tId = $"trigger_{i}";
                    triggerNodeIds.Add(tId);

                    string tLabel = t.TriggerType;
                    if (string.Equals(t.TriggerType, TriggerConfig.TypeHotkey, StringComparison.OrdinalIgnoreCase))
                    {
                        string hotkey = t.GetHotkey(recipe);
                        if (string.IsNullOrEmpty(hotkey)) hotkey = "Shortcut";
                        tLabel = $"⚡ Hotkey: {hotkey}";
                    }
                    else if (string.Equals(t.TriggerType, TriggerConfig.TypeContextMenu, StringComparison.OrdinalIgnoreCase))
                    {
                        string menuText = t.GetParameter<string>("MenuItemText", t.Name ?? "Context Menu");
                        tLabel = $"🖱️ Menu: {menuText}";
                    }
                    else if (string.Equals(t.TriggerType, TriggerConfig.TypeEditor, StringComparison.OrdinalIgnoreCase))
                    {
                        string menuText = t.GetParameter<string>("MenuItemText", t.Name ?? "Editor Menu");
                        tLabel = $"🎨 Editor: {menuText}";
                    }
                    else if (string.Equals(t.TriggerType, TriggerConfig.TypeClipboard, StringComparison.OrdinalIgnoreCase))
                    {
                        tLabel = "📋 Clipboard Monitor";
                    }
                    else if (string.Equals(t.TriggerType, TriggerConfig.TypeManual, StringComparison.OrdinalIgnoreCase))
                    {
                        tLabel = $"⚡ Manual: {t.Name ?? "User Action"}";
                    }
                    else if (string.Equals(t.TriggerType, TriggerConfig.TypeSchedule, StringComparison.OrdinalIgnoreCase))
                    {
                        string cron = t.GetParameter<string>("CronExpression", t.GetParameter<string>("IntervalSeconds", "Timer"));
                        tLabel = $"⏰ Schedule: {cron}";
                    }
                    else if (string.Equals(t.TriggerType, TriggerConfig.TypeCommandline, StringComparison.OrdinalIgnoreCase))
                    {
                        string cmd = t.GetParameter<string>("Command", t.Name ?? "command");
                        tLabel = $"💻 CLI: {cmd}";
                    }
                    else if (string.Equals(t.TriggerType, TriggerConfig.TypeOpenFile, StringComparison.OrdinalIgnoreCase))
                    {
                        tLabel = "📂 Open With File";
                    }
                    else if (string.Equals(t.TriggerType, TriggerConfig.TypeExtension, StringComparison.OrdinalIgnoreCase))
                    {
                        string browser = t.GetParameter<string>("Browser", "");
                        tLabel = string.IsNullOrEmpty(browser) ? "🌐 Browser Extension" : $"🌐 Browser Extension ({browser})";
                    }
                    else if (string.Equals(t.TriggerType, TriggerConfig.TypeNotification, StringComparison.OrdinalIgnoreCase))
                    {
                        tLabel = "🔔 Clicked notification";
                    }
                    else if (string.Equals(t.TriggerType, TriggerConfig.TypeAiTool, StringComparison.OrdinalIgnoreCase))
                    {
                        tLabel = $"🤖 AI tool: {t.GetParameter<string>("ToolName", t.Name ?? "tool")}";
                    }
                    else
                    {
                        tLabel = $"⚡ {t.Name ?? t.TriggerType}";
                    }

                    if (!t.Enabled)
                    {
                        tLabel += " (Disabled)";
                    }

                    tLabel = tLabel.Replace("\"", "'");
                    sb.AppendLine($"        {tId}([\"{tLabel}\"])");
                }
                sb.AppendLine("    end");
                sb.AppendLine();
            }

            sb.AppendLine("    %% Node Definitions");

            var nodeMap = new Dictionary<string, RecipeNodeConfig>(StringComparer.OrdinalIgnoreCase);
            foreach (var n in recipe.Nodes)
            {
                nodeMap[n.Id] = n;
                string label = string.IsNullOrWhiteSpace(n.Name) ? n.StepType : $"{n.Name} ({n.StepType})";
                label = label.Replace("\"", "'");

                if (string.Equals(n.StepType, WellKnownStepTypes.Conditional, StringComparison.OrdinalIgnoreCase))
                {
                    sb.AppendLine($"    {n.Id}{{\"{label} [{n.Id}]\"}}");
                }
                else
                {
                    sb.AppendLine($"    {n.Id}[\"{label} [{n.Id}]\"]");
                }
            }

            // Trigger Invocations to Start Nodes
            if (triggerNodeIds.Count > 0 && startNodes.Count > 0)
            {
                sb.AppendLine();
                sb.AppendLine("    %% Trigger Invocations");
                foreach (var tId in triggerNodeIds)
                {
                    foreach (var sn in startNodes)
                    {
                        sb.AppendLine($"    {tId} -.-> {sn}");
                    }
                }
            }

            sb.AppendLine();
            sb.AppendLine("    %% Unconditional Transitions");
            foreach (var transition in (recipe.Flow?.Transitions ?? new List<RecipeTransition>()).Where(t => t != null && t.IsPlain))
            {
                sb.AppendLine($"    {transition.From} --> {transition.To}");
            }

            if (recipe.Flow != null && recipe.Flow.ConditionalTransitions.Any())
            {
                sb.AppendLine();
                sb.AppendLine("    %% Conditional Branch Transitions");
                foreach (var ct in recipe.Flow.ConditionalTransitions)
                {
                    if (string.IsNullOrWhiteSpace(ct.From) || string.IsNullOrWhiteSpace(ct.To)) continue;

                    string expr = "";
                    if (nodeMap.TryGetValue(ct.From, out var srcNode))
                    {
                        var match = srcNode.GetParameter<List<ConditionalBranch>>("Branches")?
                            .FirstOrDefault(b => string.Equals(b?.Key, ct.Branch, StringComparison.OrdinalIgnoreCase));
                        if (match != null) expr = match.Expression;
                    }

                    string edgeLabel = string.IsNullOrEmpty(expr) ? ct.Branch : $"{ct.Branch}: {expr}";
                    edgeLabel = edgeLabel.Replace("\"", "'");
                    sb.AppendLine($"    {ct.From} -- \"{edgeLabel}\" --> {ct.To}");
                }
            }

            if (recipe.Flow != null && recipe.Flow.ErrorTransitions.Any())
            {
                sb.AppendLine();
                sb.AppendLine("    %% Error Handling Fallbacks");
                foreach (var et in recipe.Flow.ErrorTransitions)
                {
                    if (string.IsNullOrWhiteSpace(et.From)) continue;
                    string target = !string.IsNullOrEmpty(et.To) ? et.To : $"Recipe_{et.Recipe}";
                    sb.AppendLine($"    {et.From} -. \"Error: {et.OnError}\" .-> {target}");
                }
            }

            if (startNodes.Count > 0)
            {
                sb.AppendLine();
                sb.AppendLine("    %% Start Nodes Styling");
                sb.AppendLine("    classDef startNode fill:#238636,stroke:#2ea043,stroke-width:2px,color:#ffffff;");
                foreach (var sn in startNodes)
                {
                    if (!string.IsNullOrWhiteSpace(sn))
                    {
                        sb.AppendLine($"    class {sn} startNode;");
                    }
                }
            }

            if (triggerNodeIds.Count > 0)
            {
                sb.AppendLine();
                sb.AppendLine("    %% Triggers Styling");
                sb.AppendLine("    classDef triggerNode fill:#d97706,stroke:#f59e0b,stroke-width:2px,color:#ffffff;");
                sb.AppendLine($"    class {string.Join(",", triggerNodeIds)} triggerNode;");
            }

            return sb.ToString();
        }

        private static void SetDefaultParametersForStep(RecipeNodeConfig node)
        {
            var dict = new Dictionary<string, object>(StringComparer.OrdinalIgnoreCase);
            switch (node.StepType)
            {
                case WellKnownStepTypes.Source:
                    dict["SourceType"] = "Region";
                    dict["CaptureMouseCursor"] = null;
                    dict["DelayMs"] = 0;
                    break;
                case WellKnownStepTypes.RecordVideo:
                    dict["SourceType"] = "ActiveWindow";
                    dict["UntilWindowCloses"] = true;
                    dict["OutputDirectory"] = @"%USERPROFILE%\Videos\Greenshot";
                    dict["FilenamePattern"] = "Recording_{yyyyMMdd_HHmmss}.mp4";
                    dict["Preset"] = "Balanced";
                    dict["Format"] = "Mp4_H264";
                    dict["FrameRate"] = 30;
                    dict["Bitrate"] = 2500000;
                    dict["CaptureMouseCursor"] = true;
                    dict["ShowCaptureBorder"] = false;
                    dict["WindowResizeBehavior"] = "LetterboxFixedCanvas";
                    dict["AudioSource"] = "None";
                    dict["PreventSleepWhileRecording"] = true;
                    dict["AutoPauseOnSessionLock"] = true;
                    dict["DelayMs"] = 0;
                    break;
                case WellKnownStepTypes.InteractiveSelection:
                    dict["SelectionMode"] = "Region";
                    dict["AllowWindowSnapping"] = true;
                    break;
                case WellKnownStepTypes.Effect:
                    dict["Effect"] = "DropShadow";
                    dict["ShadowSize"] = 10;
                    dict["Darkness"] = 0.6;
                    break;
                case WellKnownStepTypes.TextEffect:
                    dict["Effect"] = "Redact";
                    dict["FillColor"] = "#000000";
                    dict["Patterns"] = new List<string> { @"\b\d{4}-\d{4}-\d{4}-\d{4}\b" };
                    break;
                case WellKnownStepTypes.Annotation:
                    dict["Annotations"] = new List<Dictionary<string, object>>
                    {
                        new Dictionary<string, object>
                        {
                            ["Type"] = "Text",
                            ["Text"] = "Captured: ${time.now:yyyy-MM-dd}",
                            ["HorizontalAnchor"] = "Right",
                            ["VerticalAnchor"] = "Bottom",
                            ["OffsetX"] = -15,
                            ["OffsetY"] = -10,
                            ["FillColor"] = "rgba(0,0,0,160)",
                            ["LineColor"] = "#0078D7",
                            ["Width"] = 220,
                            ["Height"] = 32
                        }
                    };
                    break;
                case WellKnownStepTypes.SetVariable:
                    dict["Variables"] = new Dictionary<string, object>
                    {
                        { "captured_by", "${user.name}" },
                        { "timestamp", "${time.now:yyyy-MM-dd_HH-mm-ss}" }
                    };
                    break;
                case WellKnownStepTypes.ImmediateFeedback:
                    dict["PlaySound"] = true;
                    break;
                case WellKnownStepTypes.Destinations:
                    dict["DestinationDesignations"] = new List<string> { "Editor" };
                    break;
                case WellKnownStepTypes.DynamicDestination:
                    dict["Title"] = "Export Capture";
                    dict["ShowPreview"] = true;
                    dict["TimeoutSeconds"] = 0;
                    dict["Destinations"] = new List<string>();
                    break;
                case WellKnownStepTypes.SaveFile:
                    dict["SaveDirectory"] = "";
                    dict["FilenamePattern"] = "greenshot ${payload.time:yyyy-MM-dd HH-mm-ss}";
                    dict["Format"] = "png";
                    break;
                case WellKnownStepTypes.Clipboard:
                    dict["ClipboardMode"] = "ImageOnly";
                    dict["ClipboardFormatPNG"] = true;
                    dict["ClipboardFormatDIB"] = true;
                    dict["ClipboardFormatDIBV5"] = false;
                    dict["ClipboardFormatBitmap"] = false;
                    dict["ClipboardFormatHTML"] = true;
                    dict["ClipboardFormatHTMLDataUrl"] = false;
                    dict["ClipboardFormatText"] = false;
                    dict["ClipboardCustomText"] = "${payload.ocr.text}";
                    break;
                case WellKnownStepTypes.Printer:
                    dict["ShowPrintOptions"] = true;
                    break;
                case WellKnownStepTypes.CustomDestination:
                    dict["CustomDestinationId"] = "Clipboard";
                    break;
                case WellKnownStepTypes.Notification:
                    dict["ShowNotification"] = true;
                    break;
                case WellKnownStepTypes.Conditional:
                    dict["Branches"] = new List<ConditionalBranch>
                    {
                        new ConditionalBranch("A", "${payload.width > 800}"),
                        new ConditionalBranch("B", "else")
                    };
                    break;
                case WellKnownStepTypes.UserPrompt:
                    dict["Title"] = "Greenshot decision";
                    dict["Message"] = "Please confirm the next step for this capture:";
                    dict["ShowPreview"] = true;
                    dict["TimeoutSeconds"] = 0;
                    dict["Choices"] = new List<PromptChoice>
                    {
                        new PromptChoice("Yes", "Yes, Proceed", "Primary", isDefault: true),
                        new PromptChoice("No", "No, Cancel", "Secondary", isCancel: true)
                    };
                    break;
                case WellKnownStepTypes.Stdout:
                    dict["Text"] = "${payload.ocr.text}";
                    break;
                case WellKnownStepTypes.Stderr:
                    dict["Text"] = "The recipe failed.";
                    dict["ExitCode"] = 1;
                    dict["Abort"] = true;
                    break;
                case WellKnownStepTypes.Slot:
                    dict["Name"] = RecipeSlots.BeforeExport;
                    break;
                case WellKnownStepTypes.OpenWindow:
                    dict["Window"] = "Settings";
                    break;
                case WellKnownStepTypes.Delay:
                    dict["Seconds"] = 5;
                    break;
                case "ExternalCommand":
                    dict["Program"] = "cmd.exe";
                    dict["Arguments"] = "/c echo Processing \"${export.file}\"";
                    dict["Format"] = "png";
                    break;
                case "Jira":
                    dict["IssueKey"] = "PROJECT-123";
                    dict["Format"] = "png";
                    dict["JpegQuality"] = 80;
                    break;
                case "Confluence":
                    dict["PageId"] = "123456";
                    dict["Format"] = "png";
                    dict["JpegQuality"] = 80;
                    break;
                case "Office":
                    dict["Application"] = "Word";
                    break;
                case "Pdf":
                    dict["PageSize"] = "Image";
                    dict["PageWidthMm"] = 210.0;
                    dict["PageHeightMm"] = 297.0;
                    dict["MarginTopMm"] = 0.0;
                    dict["MarginBottomMm"] = 0.0;
                    dict["MarginLeftMm"] = 0.0;
                    dict["MarginRightMm"] = 0.0;
                    dict["ScalingMode"] = "OnlyShrinkToFit";
                    dict["ShowSaveDialog"] = true;
                    break;
                case "BarcodeScan":
                    dict["OutputVariable"] = "barcode_text";
                    dict["CopyToClipboard"] = true;
                    break;
            }
            node.Parameters = dict;
        }
    }
}
