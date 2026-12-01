using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Dapplo.Ini;
using Greenshot.Base;
using Greenshot.Base.Core;
using Greenshot.Base.Core.Enums;
using Greenshot.Base.Core.FileFormat;
using Greenshot.Base.Interfaces;
using Greenshot.Base.Interfaces.Forms;
using Greenshot.Base.Interfaces.Plugin;

using Greenshot.Base.Recipes;
using Greenshot.Base.Recipes.Contracts;
using Greenshot.Base.Recipes.Pipeline;
using Greenshot.Destinations;
using Greenshot.Editor.Destinations;
using Greenshot.Helpers;
using Greenshot.Recipes.Pipeline;
using Greenshot.Base.Expressions;
using Greenshot.Base.Recipes.Expressions;
using log4net;
using Greenshot.Base.Threading;

namespace Greenshot.Recipes.Steps
{
    /// <summary>
    /// Pipeline step that resolves and dispatches captures to destinations.
    /// Supports individual destination steps (File, Clipboard, Editor, Printer, Email, Custom)
    /// as well as custom storage directories, filename patterns, and clipboard format selections.
    /// </summary>
    [StepInfo(WellKnownStepTypes.Destinations, "Export Destinations", "Exports the capture to one or more destinations (file, clipboard, editor, printer, email, plugins).", "Export")]
    [StepPayload(RawCapture = PayloadRequirement.Required, Surface = PayloadRequirement.Required, ExtractedText = PayloadRequirement.Optional)]
    [StepParameter("DestinationDesignations", ContractDataType.Object, ValueType = typeof(List<string>), Description = "List of destination designations (default: settings)")]
    [StepParameter("SaveDirectory", ContractDataType.DirectoryPath, Description = "Directory to save to (default: settings)")]
    [StepParameter("FilenamePattern", ContractDataType.String, Purpose = TemplatePurpose.FileName, RenderedByStep = true, Description = "File name template, e.g. ${payload.time:yyyy-MM-dd} ${payload.title} (default: settings)")]
    [StepParameter("Format", ContractDataType.Enum, Description = "Image format (default: settings)", AllowedValuesProvider = typeof(SaveableFileFormatIds))]
    [StepParameter(HdrOutput.ParameterName, ContractDataType.Enum, DefaultValue = HdrOutput.None, SupportsExpressions = false, Description = "Save an HDR file of a capture on an HDR display (SaveFile): Auto or Jxr (JPEG XR, lossless). Needs a capture with HDR content (Hdr of Source, or the setting) whose image wasn't changed, otherwise the normal Format is saved (Auto quietly).", AllowedValues = new[] { HdrOutput.None, HdrOutput.Auto, HdrOutput.Jxr })]
    [StepParameter("JpegQuality", ContractDataType.Integer, Description = "JPEG quality (1-100)")]
    [StepParameter("ReduceColors", ContractDataType.Boolean, Description = "Reduce the image to 256 colors")]
    [StepParameter("PromptQuality", ContractDataType.Boolean, Description = "Ask for the JPEG quality")]
    [StepParameter("IfFileExists", ContractDataType.Enum, Description = "When the file exists: Overwrite, Ask (the save dialog; unattended the name gets a number) or AddNumber (\"name (2).png\"); default: settings", AllowedValues = new[] { nameof(FileExistsAction.Overwrite), nameof(FileExistsAction.Ask), nameof(FileExistsAction.AddNumber) })]
    [StepParameter("CopyPathToClipboard", ContractDataType.Boolean, Description = "Copy the saved file's path to the clipboard")]
    [StepParameter("AskForFilename", ContractDataType.Boolean, Description = "Ask for the file with the save dialog instead of saving directly (SaveFile); with HdrFormat the dialog suggests the HDR format")]
    [StepParameter("TargetEditor", ContractDataType.Enum, Description = "Editor to use (Editor)", AllowedValues = new[] { "NewEditor", "AvailableEditor", "CurrentEditor" })]
    [StepParameter("ImportMode", ContractDataType.Enum, DefaultValue = "OpenAsCapture", Description = "OpenAsCapture: the capture becomes the surface (CurrentEditor replaces it, AvailableEditor opens a tab); AddAsImage: the capture is added as image (Editor)", AllowedValues = new[] { "OpenAsCapture", "AddAsImage" })]
    [StepParameter("MatchSizeToCapture", ContractDataType.Boolean, Description = "Size the editor to the capture (Editor)")]
    [StepParameter("PrinterName", ContractDataType.String, Description = "Printer to use (Printer)")]
    [StepParameter("ShowPrintOptions", ContractDataType.Boolean, Description = "Show Greenshot print options (empty uses configuration)")]
    [StepParameter("ShowPrinterDialog", ContractDataType.Boolean, Description = "Show the system printer dialog")]
    [StepParameter("AllowRotate", ContractDataType.Boolean, Description = "Rotate to fit the page (Printer)")]
    [StepParameter("AllowEnlarge", ContractDataType.Boolean, Description = "Enlarge to fit the page (Printer)")]
    [StepParameter("AllowShrink", ContractDataType.Boolean, Description = "Shrink to fit the page (Printer)")]
    [StepParameter("Center", ContractDataType.Boolean, Description = "Center on the page (Printer)")]
    [StepParameter("ColorMode", ContractDataType.Enum, Description = "Print colors (Printer)", AllowedValues = new[] { "Color", "Grayscale", "Monochrome" })]
    [StepParameter("PrintFooter", ContractDataType.Boolean, Description = "Print a footer (Printer)")]
    [StepParameter("FooterPattern", ContractDataType.String, Purpose = TemplatePurpose.Text, Description = "Footer text, e.g. ${payload.time:D} - ${payload.title} (Printer)")]
    [StepParameter("ClipboardMode", ContractDataType.Enum, DefaultValue = "ImageOnly", Description = "What to copy (Clipboard); TextOnly copies the extracted or OCR text", AllowedValues = new[] { "ImageOnly", "TextOnly", "ImageAndText" })]
    [StepParameter("ClipboardCustomText", ContractDataType.String, Purpose = TemplatePurpose.Text, RenderedByStep = true, Description = "Text to copy instead of the OCR text; ${payload.ocr.text} is the OCR text (Clipboard)")]
    [StepParameter("ClipboardFormatPNG", ContractDataType.Boolean, DefaultValue = true, Description = "Copy as PNG (Clipboard)")]
    [StepParameter("ClipboardFormatDIB", ContractDataType.Boolean, DefaultValue = true, Description = "Copy as DIB (Clipboard)")]
    [StepParameter("ClipboardFormatDIBV5", ContractDataType.Boolean, Description = "Copy as DIBV5 (Clipboard)")]
    [StepParameter("ClipboardFormatBitmap", ContractDataType.Boolean, Description = "Copy as bitmap (Clipboard)")]
    [StepParameter("ClipboardFormatHTML", ContractDataType.Boolean, Description = "Copy as HTML (Clipboard)")]
    [StepParameter("ClipboardFormatHTMLDataUrl", ContractDataType.Boolean, Description = "Copy as HTML with a data URL (Clipboard)")]
    [StepParameter("ClipboardFormatText", ContractDataType.Boolean, Description = "Also copy the text (Clipboard)")]
    [StepParameter("CustomDestinationId", ContractDataType.String, Description = "Destination designation (CustomDestination)")]
    [StepInputVariable("OverrideDestinations", ContractDataType.Object, Description = "Destinations to use instead of the configured ones (set by the caller)")]
    [StepInputVariable("EditorForm", ContractDataType.Object, Description = "The editor for TargetEditor CurrentEditor (set by the editor trigger)")]
    [StepOutputVariable("Destination.Filename", ContractDataType.FilePath, "Path of the file to save (with SaveDirectory, FilenamePattern or Format)", Conditional = true)]
    [StepOutputVariable("Destination.SaveDirectory", ContractDataType.DirectoryPath, "The folder of Destination.Filename: the expanded SaveDirectory, else the one of the settings", Conditional = true)]
    [StepOutputVariable("Destination.SurfaceOutputSettings", ContractDataType.Object, "Output settings for the destinations (with JpegQuality or ReduceColors)", Conditional = true)]
    [StepOutputVariable("Destination.PromptQuality", ContractDataType.Boolean, "The PromptQuality parameter, for the destinations", Conditional = true, WhenParameter = "PromptQuality")]
    [StepOutputVariable("Destination.IfFileExists", ContractDataType.Enum, "The IfFileExists parameter, for the destinations", Conditional = true, WhenParameter = "IfFileExists")]
    [StepOutputVariable("Destination.CopyPathToClipboard", ContractDataType.Boolean, "The CopyPathToClipboard parameter, for the destinations", Conditional = true, WhenParameter = "CopyPathToClipboard")]
    [StepOutputVariable("Destination.HdrFormat", ContractDataType.String, "The HdrFormat parameter, for the file destination", Conditional = true, WhenParameter = HdrOutput.ParameterName)]
    [StepOutputVariable("Destination.AskForFilename", ContractDataType.Boolean, "The AskForFilename parameter, for the file destination", Conditional = true, WhenParameter = "AskForFilename")]
    [StepOutputVariable("DestinationExportErrors", ContractDataType.String, "Errors of destinations that failed", Conditional = true)]
    public class DestinationExportStep : ICaptureStep, IRequiresRecipeAuthorization
    {
        private static readonly ILog Log = LogManager.GetLogger(typeof(DestinationExportStep));
        private static readonly ICoreConfiguration CoreConfig = IniConfigRegistry.GetSection<ICoreConfiguration>();

        private readonly IDestinationDispatcher _dispatcher;
        private RenderedFileName _renderedFileName;

        public string Name { get; }
        public RecipeNodeConfig Config { get; }

        public DestinationExportStep(RecipeNodeConfig config, IDestinationDispatcher dispatcher = null)
        {
            Config = config ?? throw new ArgumentNullException(nameof(config));
            Name = config.Name ?? "DestinationExportStep";
            _dispatcher = dispatcher;
        }

        public IEnumerable<RecipeGatedAction> GetGatedActions()
        {
            string saveDirectory = Config.GetParameter<string>("SaveDirectory");
            if (!string.IsNullOrWhiteSpace(saveDirectory))
            {
                yield return new RecipeGatedAction(RecipeGateType.FileSystemAccess, $"Writes files to {saveDirectory}");
            }

            var designations = GetDestinationDesignations(null, out _);
            if (designations != null)
            {
                foreach (var des in designations)
                {
                    if (string.IsNullOrWhiteSpace(des)) continue;

                    IDestination dest = DestinationHelper.GetDestination(des)
                        ?? SimpleServiceProvider.Current.GetAllInstances<IDestination>()
                            .FirstOrDefault(d => string.Equals(d.Designation, des, StringComparison.OrdinalIgnoreCase));

                    if (dest is IRequiresRecipeAuthorization authDest)
                    {
                        foreach (var action in authDest.GetGatedActions())
                        {
                            yield return action;
                        }
                    }
                }
            }
        }

        public async Task ExecuteAsync(CaptureFlowContext context, CancellationToken cancellationToken = default)
        {
            context.State = CaptureFlowState.Exporting;

            // Handle dedicated Clipboard step with format and OCR text customization
            if (string.Equals(Config.StepType, WellKnownStepTypes.Clipboard, StringComparison.OrdinalIgnoreCase))
            {
                await ExecuteClipboardExportAsync(context, cancellationToken).ConfigureAwait(false);
                return;
            }

            // Handle custom SaveDirectory & Filename overrides
            ApplyCustomFileSettings(context);

            var designations = GetDestinationDesignations(context, out bool usesSettingsDestinations).ToList();
            List<IDestination> destinations = new List<IDestination>();

            foreach (var designation in designations)
            {
                if (string.IsNullOrWhiteSpace(designation)) continue;

                IDestination dest = null;

                if (string.Equals(designation, EditorDestination.DESIGNATION, StringComparison.OrdinalIgnoreCase))
                {
                    dest = CreateEditorDestination(context);
                }
                else if (string.Equals(designation, nameof(WellKnownDestinations.Printer), StringComparison.OrdinalIgnoreCase))
                {
                    string printerName = Config.GetParameter<string>("PrinterName");
                    bool? promptOptions = Config.GetParameter<bool?>("ShowPrintOptions");
                    bool showPrinterDialog = Config.GetParameter<bool?>("ShowPrinterDialog") ?? false;
                    bool? allowRotate = Config.GetParameter<bool?>("AllowRotate");
                    bool? allowEnlarge = Config.GetParameter<bool?>("AllowEnlarge");
                    bool? allowShrink = Config.GetParameter<bool?>("AllowShrink");
                    bool? center = Config.GetParameter<bool?>("Center");
                    string colorMode = Config.GetParameter<string>("ColorMode");
                    bool? printFooter = Config.GetParameter<bool?>("PrintFooter");
                    string footerPattern = Config.GetParameter<string>("FooterPattern");

                    var printOptions = new PrintOptions
                    {
                        AllowRotate = allowRotate,
                        AllowEnlarge = allowEnlarge,
                        AllowShrink = allowShrink,
                        Center = center,
                        PromptOptions = promptOptions,
                        Footer = printFooter,
                        FooterText = footerPattern,
                        Grayscale = string.Equals(colorMode, "Grayscale", StringComparison.OrdinalIgnoreCase) ? true : (string.Equals(colorMode, "Color", StringComparison.OrdinalIgnoreCase) ? false : (bool?)null),
                        Monochrome = string.Equals(colorMode, "Monochrome", StringComparison.OrdinalIgnoreCase) ? true : (string.Equals(colorMode, "Color", StringComparison.OrdinalIgnoreCase) ? false : (bool?)null),
                    };
                    dest = new PrinterDestination(printerName, printOptions, showPrinterDialog);
                }
                else
                {
                    // Case-insensitive destination matching
                    dest = DestinationHelper.GetAllDestinations()
                        .FirstOrDefault(d => string.Equals(d.Designation, designation, StringComparison.OrdinalIgnoreCase));

                    if (dest == null)
                    {
                        dest = SimpleServiceProvider.Current.GetAllInstances<IDestination>()
                            .FirstOrDefault(d => string.Equals(d.Designation, designation, StringComparison.OrdinalIgnoreCase));
                    }
                }

                if (dest != null && dest.IsAvailableFor(context.Payload?.RawCapture?.CaptureDetails))
                {
                    destinations.Add(dest);
                }
                else if (dest != null)
                {
                    Log.WarnFormat("Destination '{0}' was resolved but is marked inactive in configuration.", dest.Designation);
                }
            }

            // The settings keep destinations which aren't there right now, e.g. of a plugin which isn't loaded: without any other the capture opens in the editor
            if (destinations.Count == 0 && usesSettingsDestinations)
            {
                var editor = new EditorDestination();
                if (editor.IsAvailableFor(context.Payload?.RawCapture?.CaptureDetails))
                {
                    destinations.Add(editor);
                }
            }

            if (destinations.Count > 0)
            {
                Log.InfoFormat("DestinationExportStep: Resolved {0} destination(s): [{1}]",
                    destinations.Count, string.Join(", ", destinations.Select(d => d.Designation)));
                context.LogStep($"Exporting capture to {destinations.Count} destination(s): {string.Join(", ", destinations.Select(d => d.Designation))}");
            }
            else
            {
                Log.WarnFormat("DestinationExportStep: No active destinations resolved for designations: [{0}]", string.Join(", ", designations));
                context.LogStep($"Warning: No active destinations resolved for designations: {string.Join(", ", designations)}");
            }

            var dispatcher = _dispatcher ?? new DestinationDispatcher();
            await dispatcher.DispatchAsync(context, destinations, cancellationToken).ConfigureAwait(false);

            // The counters of the file name count only when the file was written
            if (_renderedFileName?.FullPath != null && File.Exists(_renderedFileName.FullPath))
            {
                _renderedFileName.Commit();
            }
        }

        /// <summary>
        /// The editor destination for TargetEditor and ImportMode of this step
        /// </summary>
        private IDestination CreateEditorDestination(CaptureFlowContext context)
        {
            TargetEditor? targetEditor = Config.GetParameter<TargetEditor?>("TargetEditor");
            ImportMode importMode = Config.GetParameter<ImportMode?>("ImportMode") ?? ImportMode.OpenAsCapture;
            context.Properties.TryGetValue("EditorForm", out var editorObject);
            var currentEditor = editorObject as IImageEditor;
            bool isCurrent = targetEditor == TargetEditor.CurrentEditor;
            bool isAvailable = targetEditor == TargetEditor.AvailableEditor;

            if (isCurrent && currentEditor == null)
            {
                Log.Warn("Property 'EditorForm' contains no valid editor instance. Falling back to another editor.");
            }

            // AvailableEditor opens a tab, NewEditor a new editor; without TargetEditor the settings decide
            bool? reuseAvailable = targetEditor.HasValue ? isAvailable : (bool?)null;

            if (importMode == ImportMode.AddAsImage)
            {
                // The current editor, else the shown tab of the last active editor (AvailableEditor, or the setting) or a new editor (NewEditor)
                return EditorDestination.NewDestinationToAddImageContainer(isCurrent ? currentEditor : null, useOpenEditor: reuseAvailable);
            }

            if (isCurrent && currentEditor != null)
            {
                return EditorDestination.NewDestinationToReplaceSurface(currentEditor);
            }

            bool? matchSize = Config.GetParameter<bool?>("MatchSizeToCapture");
            return EditorDestination.NewDestinationToOpenSurface(reuseAvailable, matchSize);
        }

        private void ApplyCustomFileSettings(CaptureFlowContext context)
        {
            _renderedFileName = null;
            string customDir = Config.GetParameter<string>("SaveDirectory");
            bool? promptQuality = Config.GetParameter<bool?>("PromptQuality");
            if (promptQuality.HasValue) context.Properties["Destination.PromptQuality"] = promptQuality.Value;

            FileExistsAction? ifFileExists = Config.GetParameter<FileExistsAction?>("IfFileExists");
            if (ifFileExists.HasValue) context.Properties["Destination.IfFileExists"] = ifFileExists.Value;

            bool? copyPath = Config.GetParameter<bool?>("CopyPathToClipboard");
            if (copyPath.HasValue) context.Properties["Destination.CopyPathToClipboard"] = copyPath.Value;

            bool? askForFilename = Config.GetParameter<bool?>("AskForFilename");
            if (askForFilename.HasValue) context.Properties["Destination.AskForFilename"] = askForFilename.Value;

            // The file destination decides when it saves: it knows if the capture has an HDR image and was edited
            string hdrFormat = Config.GetParameter<string>(HdrOutput.ParameterName);
            // Also None: it overrides an earlier SaveFile of the recipe
            if (!string.IsNullOrWhiteSpace(hdrFormat)) context.Properties["Destination.HdrFormat"] = hdrFormat;

            int? jpegQuality = Config.GetParameter<int?>("JpegQuality");
            bool? reduceColors = Config.GetParameter<bool?>("ReduceColors");
            if (jpegQuality.HasValue || reduceColors.HasValue)
            {
                string formatId = CoreConfig.OutputFileFormat;
                string fmtStr = Config.GetParameter<string>("Format");
                formatId = ResolveFormatId(fmtStr, formatId);
                var sos = new SurfaceOutputSettings(formatId, jpegQuality ?? CoreConfig.OutputFileJpegQuality, reduceColors ?? CoreConfig.OutputFileReduceColors);
                context.Properties["Destination.SurfaceOutputSettings"] = sos;
            }

            string customPattern = Config.GetParameter<string>("FilenamePattern");
            string customFormat = Config.GetParameter<string>("Format");
            var captureDetails = context.Payload?.RawCapture?.CaptureDetails;
            if (captureDetails == null || (string.IsNullOrWhiteSpace(customDir) && string.IsNullOrWhiteSpace(customPattern) && string.IsNullOrWhiteSpace(customFormat)))
            {
                // The file of the settings
                return;
            }

            string directory;
            if (!string.IsNullOrWhiteSpace(customDir))
            {
                // The engine rendered the folder already (a DirectoryPath parameter)
                directory = customDir;
                if (!Directory.Exists(directory))
                {
                    try
                    {
                        Directory.CreateDirectory(directory);
                    }
                    catch (Exception ex)
                    {
                        Log.WarnFormat("Could not create directory '{0}': {1}", directory, ex.Message);
                    }
                }
            }
            else
            {
                directory = CoreConfig.GetOutputDirectory(RecipeExpressions.ScopeOf(context), out string folderProblem);
                if (folderProblem != null)
                {
                    context.LogStep($"The screenshot folder {CoreConfig.OutputDirectory} can't be used ({folderProblem}), saving to {directory}");
                }
            }

            // Rendered here, not by the engine: the counters of the name need the folder. Empty: the template of the settings
            string outputFormat = ResolveFormatId(customFormat, CoreConfig.OutputFileFormat);
            var scope = RecipeExpressions.ScopeOf(context);
            scope.TargetFolder = directory;
            var rendered = OutputTemplates.RenderFileName(string.IsNullOrWhiteSpace(customPattern) ? null : customPattern,
                FileFormatRegistry.GetPreferredExtensionWithDot(outputFormat), scope);
            string fullPath = rendered.FullPath ?? Path.Combine(directory, rendered.Name);
            captureDetails.Filename = fullPath;
            context.Properties["Destination.SaveDirectory"] = directory;
            context.Properties["Destination.Filename"] = fullPath;
            _renderedFileName = rendered;
            Log.InfoFormat("Custom save location configured: '{0}'", fullPath);
        }

        private static string ResolveFormatId(string requestedFormat, string fallbackFormat)
        {
            var registry = SimpleServiceProvider.Current.GetInstance<IFileFormatRegistry>(true);
            if (registry == null)
            {
                return string.IsNullOrWhiteSpace(requestedFormat) ? fallbackFormat : requestedFormat;
            }

            if (!string.IsNullOrWhiteSpace(requestedFormat) && registry.TryGet(requestedFormat, out _))
            {
                return requestedFormat;
            }

            if (!string.IsNullOrWhiteSpace(requestedFormat))
            {
                string resolvedFallback = registry.TryGet(fallbackFormat, out _) ? fallbackFormat : WellKnownFileFormats.Png;
                Log.WarnFormat("Unknown output file format '{0}' in recipe; using '{1}'.", requestedFormat, resolvedFallback);
                return resolvedFallback;
            }

            return registry.TryGet(fallbackFormat, out _) ? fallbackFormat : WellKnownFileFormats.Png;
        }

        /// <summary>
        /// The designations of the destinations this step exports to, from the first of these which gives any:
        /// 1. the step type (SaveFile, Clipboard, Editor, Printer, Email, CustomDestination have their own destination),
        /// 2. the context property OverrideDestinations (set by a trigger or caller),
        /// 3. the step parameter DestinationDesignations (chosen by the recipe author),
        /// 4. the destinations of the settings (OutputDestinations).
        /// </summary>
        /// <param name="context">CaptureFlowContext, null to skip the context property</param>
        /// <param name="usesSettingsDestinations">true for 4: the recipe doesn't say where the capture goes, the settings decide</param>
        private IEnumerable<string> GetDestinationDesignations(CaptureFlowContext context, out bool usesSettingsDestinations)
        {
            usesSettingsDestinations = false;
            // Priority 1: StepType direct mapping
            if (string.Equals(Config.StepType, WellKnownStepTypes.SaveFile, StringComparison.OrdinalIgnoreCase))
            {
                return new[] { nameof(WellKnownDestinations.FileNoDialog) };
            }
            if (string.Equals(Config.StepType, WellKnownStepTypes.Clipboard, StringComparison.OrdinalIgnoreCase))
            {
                return new[] { nameof(WellKnownDestinations.Clipboard) };
            }
            if (string.Equals(Config.StepType, WellKnownStepTypes.Editor, StringComparison.OrdinalIgnoreCase))
            {
                return new[] { EditorDestination.DESIGNATION };
            }
            if (string.Equals(Config.StepType, WellKnownStepTypes.Printer, StringComparison.OrdinalIgnoreCase))
            {
                return new[] { nameof(WellKnownDestinations.Printer) };
            }
            if (string.Equals(Config.StepType, WellKnownStepTypes.Email, StringComparison.OrdinalIgnoreCase))
            {
                return new[] { nameof(WellKnownDestinations.EMail) };
            }
            if (string.Equals(Config.StepType, WellKnownStepTypes.CustomDestination, StringComparison.OrdinalIgnoreCase))
            {
                string customDest = Config.GetParameter<string>("CustomDestinationId");
                if (!string.IsNullOrWhiteSpace(customDest))
                {
                    return new[] { customDest.Trim() };
                }
            }

            // Priority 2: Context property override (e.g. from trigger or caller)
            if (context != null && context.Properties.TryGetValue("OverrideDestinations", out var ctxVal) && ctxVal != null)
            {
                if (ctxVal is IEnumerable<string> ctxDests) return ctxDests;
                if (ctxVal is string ctxStr && !string.IsNullOrWhiteSpace(ctxStr)) return new[] { ctxStr };
            }

            // Priority 3: Explicit step parameter configuration
            var stepDests = Config.GetParameter<List<string>>("DestinationDesignations");
            if (stepDests != null && stepDests.Count > 0)
            {
                return stepDests;
            }

            // Priority 4: Dynamic user configuration evaluation
            usesSettingsDestinations = true;
            return (IEnumerable<string>)CoreConfig?.OutputDestinations ?? Array.Empty<string>();
        }

        private async Task ExecuteClipboardExportAsync(CaptureFlowContext context, CancellationToken cancellationToken)
        {
            string mode = Config.GetParameter<string>("ClipboardMode") ?? "ImageOnly";
            bool formatText = Config.GetParameter<bool?>("ClipboardFormatText") ?? false;
            bool isTextOnly = string.Equals(mode, "TextOnly", StringComparison.OrdinalIgnoreCase);
            bool isImageAndText = string.Equals(mode, "ImageAndText", StringComparison.OrdinalIgnoreCase) || formatText;
            var clipboard = ClipboardService.For(context.Ui);

            string textToCopy = null;
            if (isTextOnly || isImageAndText)
            {
                textToCopy = await ExtractOrGetOcrTextAsync(context, cancellationToken).ConfigureAwait(false);
                string customPattern = Config.GetParameter<string>("ClipboardCustomText");
                if (!string.IsNullOrWhiteSpace(customPattern))
                {
                    // Rendered here: ${payload.ocr.text} is the text just extracted or recognized
                    var values = new Dictionary<string, object> { ["payload.ocr.text"] = textToCopy ?? string.Empty };
                    textToCopy = RecipeExpressions.Evaluate(customPattern, context, TemplatePurpose.Text, values)?.ToString();
                }
            }

            if (isTextOnly)
            {
                if (!string.IsNullOrWhiteSpace(textToCopy))
                {
                    await clipboard.SetTextAsync(textToCopy, cancellationToken).ConfigureAwait(false);
                    context.LogStep($"Copied {textToCopy.Length} character(s) of OCR text to clipboard.");
                }
                else
                {
                    await clipboard.SetTextAsync("", cancellationToken).ConfigureAwait(false);
                    context.LogStep("Warning: No OCR text detected to place on clipboard.");
                }
                return;
            }

            // Image formats list
            var formats = new List<ClipboardFormat>();
            if (Config.GetParameter<bool?>("ClipboardFormatPNG") ?? true) formats.Add(ClipboardFormat.PNG);
            if (Config.GetParameter<bool?>("ClipboardFormatDIB") ?? true) formats.Add(ClipboardFormat.DIB);
            if (Config.GetParameter<bool?>("ClipboardFormatDIBV5") ?? false) formats.Add(ClipboardFormat.DIBV5);
            if (Config.GetParameter<bool?>("ClipboardFormatBitmap") ?? false) formats.Add(ClipboardFormat.BITMAP);
            if (Config.GetParameter<bool?>("ClipboardFormatHTML") ?? true) formats.Add(ClipboardFormat.HTML);
            if (Config.GetParameter<bool?>("ClipboardFormatHTMLDataUrl") ?? false) formats.Add(ClipboardFormat.HTMLDATAURL);

            if (context.Payload?.EnsureSurface() != null)
            {
                // Extensions on the BeforeDestination slot (border, ...) change a copy for the clipboard
                var payload = context.Payload;
                var chains = DestinationDispatcher.ChainsFor(context, nameof(WellKnownDestinations.Clipboard));
                if (chains.Count > 0)
                {
                    var copyContext = await DestinationDispatcher.RunChainsOnCopyAsync(context, chains, "the clipboard", cancellationToken).ConfigureAwait(false);
                    payload = copyContext?.Payload ?? payload;
                }

                // The export source renders the surface on the UI thread once, the lease is our own copy
                var source = await payload.GetExportSourceAsync(context.Ui, cancellationToken).ConfigureAwait(false);
                using (var lease = await source.RenderAsync(new SurfaceOutputSettings(WellKnownFileFormats.Png, 100, false), cancellationToken).ConfigureAwait(false))
                {
                    await clipboard.SetImageAsync(lease.Image, formats, isImageAndText ? textToCopy : null, cancellationToken: cancellationToken).ConfigureAwait(false);
                }

                context.LogStep($"Copied capture to clipboard with {formats.Count} format(s)" + (string.IsNullOrEmpty(textToCopy) ? "." : " (including OCR text)."));
            }
        }

        /// <summary>
        /// The text of the capture: the extracted text (e.g. of a text selection), otherwise its OCR text
        /// </summary>
        private static async Task<string> ExtractOrGetOcrTextAsync(CaptureFlowContext context, CancellationToken cancellationToken)
        {
            if (!string.IsNullOrWhiteSpace(context.Payload?.ExtractedText))
            {
                return context.Payload.ExtractedText;
            }
            return await OcrStep.ExtractTextAsync(context, cancellationToken).ConfigureAwait(false);
        }
    }
}
