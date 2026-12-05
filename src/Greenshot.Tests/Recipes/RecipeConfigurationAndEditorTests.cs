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

using Greenshot.Base.Core;
using Greenshot.Base.Recipes;
using Greenshot.Base.Recipes.Contracts;
using Greenshot.Base.Recipes.Pipeline;
using Greenshot.Plugin.RecipeEditor;
using Greenshot.Recipes;
using Xunit;
using System.Linq;
using System.Collections.Generic;

namespace Greenshot.Tests.Recipes
{
    public class RecipeConfigurationAndEditorTests
    {
        private class TestStepProvider : IRecipeStepProvider
        {
            public bool RegisterStepsCalled { get; private set; }

            public void RegisterSteps(IStepRegistry registry)
            {
                RegisterStepsCalled = true;
            }
        }

        private class TestDrawableProvider : IRecipeDrawableProvider
        {
            public bool RegisterDrawablesCalled { get; private set; }

            public void RegisterDrawables(IRecipeDrawableRegistry registry)
            {
                RegisterDrawablesCalled = true;
            }
        }

        private class StepTypeProvider : IRecipeStepProvider
        {
            private readonly string _stepType;

            public StepTypeProvider(string stepType)
            {
                _stepType = stepType;
            }

            public void RegisterSteps(IStepRegistry registry)
            {
                registry.Register(new StepContract(_stepType), config => null);
            }
        }

        private class CountingStepProvider : IRecipeStepProvider
        {
            public int Calls { get; private set; }

            public void RegisterSteps(IStepRegistry registry)
            {
                Calls++;
            }
        }

        private class DrawableTypeProvider : IRecipeDrawableProvider
        {
            private readonly string _drawableType;

            public DrawableTypeProvider(string drawableType)
            {
                _drawableType = drawableType;
            }

            public void RegisterDrawables(IRecipeDrawableRegistry registry)
            {
                registry.RegisterDrawableFactory(_drawableType, (surface, parameters, context) => null);
                registry.RegisterDrawableConfigurator(_drawableType, (parameters, owner) => true);
            }
        }

        public RecipeConfigurationAndEditorTests()
        {
            TestEnvironment.EnsureInitialized();
        }

        /// <summary>
        /// Opens a capture recipe acquire -> select -> feedback -> export in the editor
        /// </summary>
        private static void OpenCaptureRecipe(Greenshot.Plugin.RecipeEditor.ViewModels.RecipeEditorViewModel editorVm)
        {
            var recipe = new CaptureRecipe("recipe_editor_test", "Editor test")
                .AddNode(RecipeStepConfig.CreateSource("acquire", CaptureSourceType.Region))
                .AddNode(RecipeStepConfig.CreateSelection("select"))
                .AddNode(RecipeStepConfig.CreateFeedback("feedback"))
                .AddNode(RecipeStepConfig.CreateDestinations("export"));
            recipe.Flow = new RecipeFlowConfig("acquire")
                .AddTransition("acquire", "select")
                .AddTransition("select", "feedback")
                .AddTransition("feedback", "export");
            editorVm.ActiveRecipe = recipe;
        }

        [Fact]
        public void RecipeConfigHelper_ReflectsConfigurationState()
        {
            var config = new RecipeConfigurationImpl
            {
                Enabled = false
            };
            Assert.False(RecipeConfigHelper.IsRecipeFeatureEnabled(config));

            config.Enabled = true;
            Assert.True(RecipeConfigHelper.IsRecipeFeatureEnabled(config));

            Assert.False(RecipeConfigHelper.IsRecipeFeatureEnabled((IRecipeConfiguration)null));
        }

        [Fact]
        public void StepRegistry_SkipsProviderRegistration_WhenRecipeFeatureDisabled()
        {
            var recipeConfig = IniConfigHelper.EnsureSection<IRecipeConfiguration>(() => new RecipeConfigurationImpl());
            recipeConfig.Enabled = false;

            var provider = new TestStepProvider();
            StepRegistry.Instance.RegisterProvider(provider);

            Assert.False(provider.RegisterStepsCalled, "Step provider registration should be skipped when recipe feature is disabled");

            recipeConfig.Enabled = true;
            StepRegistry.Instance.RegisterProvider(provider);
            Assert.True(provider.RegisterStepsCalled, "Step provider registration should execute when recipe feature is enabled");
        }

        [Fact]
        public void RecipeDrawableRegistry_SkipsProviderRegistration_WhenRecipeFeatureDisabled()
        {
            var recipeConfig = IniConfigHelper.EnsureSection<IRecipeConfiguration>(() => new RecipeConfigurationImpl());
            recipeConfig.Enabled = false;

            var provider = new TestDrawableProvider();
            RecipeDrawableRegistry.Instance.RegisterProvider(provider);

            Assert.False(provider.RegisterDrawablesCalled, "Drawable provider registration should be skipped when recipe feature is disabled");

            recipeConfig.Enabled = true;
            RecipeDrawableRegistry.Instance.RegisterProvider(provider);
            Assert.True(provider.RegisterDrawablesCalled, "Drawable provider registration should execute when recipe feature is enabled");
        }

        [Fact]
        public void StepRegistry_UnregisterProvider_RemovesOnlyItsStepTypes()
        {
            IniConfigHelper.EnsureSection<IRecipeConfiguration>(() => new RecipeConfigurationImpl()).Enabled = true;
            var registry = new StepRegistry();
            var disabledProvider = new StepTypeProvider("DisabledPluginStep");
            registry.RegisterProvider(disabledProvider);
            registry.RegisterProvider(new StepTypeProvider("OtherPluginStep"));
            registry.Register(new StepContract("CoreStep"), config => null);

            registry.UnregisterProvider(disabledProvider);

            Assert.False(registry.IsRegistered("DisabledPluginStep"));
            Assert.True(registry.IsRegistered("OtherPluginStep"));
            Assert.True(registry.IsRegistered("CoreStep"));
        }

        [Fact]
        public void StepRegistry_RegistersAProviderOnce_UntilItIsUnregistered()
        {
            IniConfigHelper.EnsureSection<IRecipeConfiguration>(() => new RecipeConfigurationImpl()).Enabled = true;
            var registry = new StepRegistry();
            var provider = new CountingStepProvider();

            registry.RegisterProvider(provider);
            registry.RegisterProvider(provider);
            Assert.Equal(1, provider.Calls);

            registry.UnregisterProvider(provider);
            registry.RegisterProvider(provider);
            Assert.Equal(2, provider.Calls);
        }

        [Fact]
        public void RecipeDrawableRegistry_UnregisterProvider_RemovesOnlyItsDrawableTypes()
        {
            IniConfigHelper.EnsureSection<IRecipeConfiguration>(() => new RecipeConfigurationImpl()).Enabled = true;
            var registry = new RecipeDrawableRegistry();
            var disabledProvider = new DrawableTypeProvider("DisabledPluginDrawable");
            registry.RegisterProvider(disabledProvider);
            registry.RegisterProvider(new DrawableTypeProvider("OtherPluginDrawable"));

            registry.UnregisterProvider(disabledProvider);

            Assert.False(registry.IsRegistered("DisabledPluginDrawable"));
            Assert.False(registry.CanConfigureDrawable("DisabledPluginDrawable"));
            Assert.True(registry.IsRegistered("OtherPluginDrawable"));
            Assert.True(registry.CanConfigureDrawable("OtherPluginDrawable"));
        }

        [Fact]
        public void BuiltInRecipes_CanExecuteWithoutRecipeEditorPlugin()
        {
            var manager = new RecipeManager();
            var regionRecipe = manager.GetRecipeById(RecipeManager.RecipeIdRegion);

            Assert.NotNull(regionRecipe);
            Assert.Equal(RecipeManager.RecipeIdRegion, regionRecipe.Id);
            Assert.NotEmpty(regionRecipe.Nodes);
            Assert.NotNull(regionRecipe.Flow);
        }

        [Fact]
        public void RecipeEditorPlugin_RegistersEditorService()
        {
            var plugin = new RecipeEditorPlugin();
            var services = new Greenshot.Tests.Plugins.TestPluginServices();
            plugin.ConfigureServices(services);

            var editorService = services.GetServices<IRecipeEditorService>().SingleOrDefault();
            Assert.NotNull(editorService);
        }

        [Fact]
        public void DynamicDestinationStep_ConfiguresCorrectlyInStepNodeViewModel()
        {
            var config = RecipeStepConfig.CreateDynamicDestination("dyn_dest", "Select Destination", true, new[] { "Clipboard", "Editor" }, 15);
            var vm = new Greenshot.Plugin.RecipeEditor.ViewModels.StepNodeViewModel(config, new System.Windows.Point(0, 0));

            Assert.True(vm.IsDynamicDestination);
            Assert.Equal("Select Destination", vm.DynamicDestinationTitle);
            Assert.Equal("true", vm.DynamicDestinationShowPreviewMode);
            Assert.Equal("15", vm.DynamicDestinationTimeoutSeconds);
            Assert.Contains("Clipboard", vm.DynamicDestinationSpecificDestinations);
            Assert.Contains("Editor", vm.DynamicDestinationSpecificDestinations);
            Assert.Contains("15s", vm.Summary);
        }

        [Fact]
        public void DynamicDestinationStep_ShowPreview_FollowsTheSettingUntilTheStepChoosesOne()
        {
            var vm = new Greenshot.Plugin.RecipeEditor.ViewModels.StepNodeViewModel(RecipeStepConfig.CreateDynamicDestination("dyn_dest"), new System.Windows.Point(0, 0));
            Assert.Equal("", vm.DynamicDestinationShowPreviewMode);
            Assert.False(vm.Config.Parameters.ContainsKey("ShowPreview"));

            vm.DynamicDestinationShowPreviewMode = "false";
            Assert.Equal("false", vm.DynamicDestinationShowPreviewMode);
            Assert.False(vm.Config.GetParameter<bool>("ShowPreview"));

            vm.DynamicDestinationShowPreviewMode = "";
            Assert.False(vm.Config.Parameters.ContainsKey("ShowPreview"));
        }

        [Fact]
        public void DynamicDestinationStep_WindowOptions_FollowTheSettingsUntilTheStepChoosesThem()
        {
            var vm = new Greenshot.Plugin.RecipeEditor.ViewModels.StepNodeViewModel(RecipeStepConfig.CreateDynamicDestination("dyn_dest"), new System.Windows.Point(0, 0));
            Assert.Equal("Default", vm.DynamicDestinationPreviewPosition);
            Assert.Equal("", vm.DynamicDestinationShowMetadataMode);
            Assert.Equal("", vm.DynamicDestinationCloseOnDeactivateMode);
            Assert.Equal("", vm.DynamicDestinationAutoSizeMode);

            vm.DynamicDestinationPreviewPosition = "Left";
            vm.DynamicDestinationShowMetadataMode = "true";
            vm.DynamicDestinationCloseOnDeactivateMode = "false";
            vm.DynamicDestinationAutoSizeMode = "true";

            Assert.Equal("Left", vm.Config.GetParameter<string>("PreviewPosition"));
            Assert.True(vm.Config.GetParameter<bool>("ShowMetadata"));
            Assert.False(vm.Config.GetParameter<bool>("CloseOnDeactivate"));
            Assert.True(vm.Config.GetParameter<bool>("AutoSize"));

            vm.DynamicDestinationAutoSizeMode = "";
            Assert.False(vm.Config.Parameters.ContainsKey("AutoSize"));

            Assert.Equal("", vm.DynamicDestinationShowRecipesMode);
            vm.DynamicDestinationShowRecipesMode = "false";
            Assert.False(vm.Config.GetParameter<bool>("ShowRecipes"));
        }

        [Fact]
        public void StepNodeViewModel_NumberFields_KeepExpressions()
        {
            var config = new RecipeNodeConfig("border", WellKnownStepTypes.Effect).Set("Effect", "Border").Set("Width", "${option.border_thickness}");
            var vm = new Greenshot.Plugin.RecipeEditor.ViewModels.StepNodeViewModel(config, new System.Windows.Point(0, 0));

            // The field shows the expression instead of the default
            Assert.Equal("${option.border_thickness}", vm.EffectBorderWidth);

            // A number is a number, an expression stays text, empty removes the value
            vm.EffectBorderWidth = "5";
            Assert.Equal(5, config.GetParameter<int>("Width"));
            vm.EffectBorderWidth = "${option.max_width - 4}";
            Assert.Equal("${option.max_width - 4}", config.GetParameter<string>("Width"));
            vm.EffectBorderWidth = "";
            Assert.False(config.Parameters.ContainsKey("Width"));
            Assert.Equal("2", vm.EffectBorderWidth);
        }

        [Fact]
        public void StepNodeViewModel_ChangingTheEffect_DropsTheValuesOfTheEffectBefore()
        {
            var config = new RecipeNodeConfig("effect", WellKnownStepTypes.Effect).Set("Effect", "Border").Set("Width", 3).Set("Color", "#FF0000");
            var vm = new Greenshot.Plugin.RecipeEditor.ViewModels.StepNodeViewModel(config, new System.Windows.Point(0, 0));

            // Border's Color is no canvas color, its Width no new width
            vm.EffectType = "Resize";
            Assert.False(config.Parameters.ContainsKey("Color"));
            Assert.False(config.Parameters.ContainsKey("Width"));

            vm.ResizeWidth = "800";
            vm.EffectType = "ResizeCanvas";
            Assert.False(config.Parameters.ContainsKey("Width"));
            Assert.Equal("ResizeCanvas", config.GetParameter<string>("Effect"));
        }

        [Fact]
        public void StepNodeViewModel_AddBranch_TakesAFreeKey()
        {
            var config = new RecipeNodeConfig("check", WellKnownStepTypes.Conditional)
                .Set("Branches", new List<ConditionalBranch> { new ConditionalBranch("A", "${true}"), new ConditionalBranch("B", "${false}"), new ConditionalBranch("C", "else") });
            var vm = new Greenshot.Plugin.RecipeEditor.ViewModels.StepNodeViewModel(config, new System.Windows.Point(0, 0));

            vm.RemoveConditionBranch(vm.ConditionBranches[1]);
            vm.AddConditionBranchCommand.Execute(null);

            Assert.Equal(new[] { "A", "C", "B" }, vm.ConditionBranches.Select(b => b.Key));
        }

        [Fact]
        public void RecipeEditorViewModel_RemovingABranch_RemovesItsTransitions()
        {
            var editorVm = new Greenshot.Plugin.RecipeEditor.ViewModels.RecipeEditorViewModel(RecipeManager.Instance);
            try
            {
                OpenCaptureRecipe(editorVm);
                editorVm.AddStep(WellKnownStepTypes.Conditional);
                var condition = editorVm.Nodes.First(n => n.IsConditional);
                var export = editorVm.Nodes.First(n => n.Id == "export");
                var branch = condition.ConditionBranches[0];
                if (!editorVm.Connections.Any(c => c.Source == branch.Port))
                {
                    editorVm.Connect(branch.Port, export.InputPort);
                }
                editorVm.SyncRecipeTransitions();
                Assert.Contains(editorVm.ActiveRecipe.Flow.Transitions, t => t.From == condition.Id && t.Branch == branch.Key);

                condition.RemoveConditionBranch(branch);
                editorVm.SyncRecipeTransitions();

                // Neither the branch nor a plain transition of the condition is left
                Assert.DoesNotContain(editorVm.Connections, c => c.Source == branch.Port);
                Assert.DoesNotContain(editorVm.ActiveRecipe.Flow.Transitions, t => t.From == condition.Id && (t.Branch == branch.Key || t.IsPlain));
            }
            finally
            {
                editorVm.Detach();
            }
        }

        [Fact]
        public void RecipeEditorViewModel_AskTheCanvasToShowNewAndLaidOutSteps()
        {
            var editorVm = new Greenshot.Plugin.RecipeEditor.ViewModels.RecipeEditorViewModel(RecipeManager.Instance);
            var requests = new List<Greenshot.Plugin.RecipeEditor.ViewModels.StepNodeViewModel>();
            editorVm.ShowStepsRequested += node => requests.Add(node);
            try
            {
                // A recipe is opened: all its steps
                editorVm.NewRecipe();
                Assert.NotEmpty(requests);
                Assert.All(requests, r => Assert.Null(r));

                // A step is added: that step, also as the only one
                Assert.Empty(editorVm.Nodes);
                requests.Clear();
                editorVm.AddStep(WellKnownStepTypes.OpenWindow);
                var added = Assert.Single(editorVm.Nodes);
                Assert.Same(added, Assert.Single(requests));

                // Auto layout: all steps
                requests.Clear();
                editorVm.AutoLayoutCommand.Execute(null);
                Assert.Null(Assert.Single(requests));
            }
            finally
            {
                editorVm.Detach();
            }
        }

        [Fact]
        public void RecipeEditorViewModel_NewRecipeTemplates_AreSmallAndHaveNoHotkeyYet()
        {
            // One editor per template: a new recipe is unsaved until it is saved, a second New in the same editor asks about it
            WithNewRecipe(Greenshot.Plugin.RecipeEditor.ViewModels.NewRecipeTemplate.Empty, editorVm =>
            {
                Assert.Empty(editorVm.ActiveRecipe.Nodes);
                Assert.Empty(editorVm.ActiveRecipe.Triggers);
            });

            WithNewRecipe(Greenshot.Plugin.RecipeEditor.ViewModels.NewRecipeTemplate.HotkeyOpensWindow, editorVm =>
            {
                var openWindow = Assert.Single(editorVm.Nodes);
                Assert.Equal(WellKnownStepTypes.OpenWindow, openWindow.StepType);
                Assert.True(openWindow.IsStartNode);
                var hotkey = Assert.Single(editorVm.ActiveRecipe.Triggers);
                Assert.Equal(Greenshot.Base.Recipes.Triggers.TriggerConfig.TypeHotkey, hotkey.TriggerType);
                Assert.Equal(string.Empty, hotkey.GetHotkey(editorVm.ActiveRecipe));
            });

            WithNewRecipe(Greenshot.Plugin.RecipeEditor.ViewModels.NewRecipeTemplate.CaptureRegionToFile, editorVm =>
            {
                Assert.Equal(new[] { "acquire", "select", "save_file" }, editorVm.Nodes.Select(n => n.Id));
                Assert.Equal(2, editorVm.Connections.Count);
                Assert.Equal(string.Empty, Assert.Single(editorVm.ActiveRecipe.Triggers).GetHotkey(editorVm.ActiveRecipe));
            });

            WithNewRecipe(Greenshot.Plugin.RecipeEditor.ViewModels.NewRecipeTemplate.CaptureDeviceWithoutPreview, editorVm =>
            {
                Assert.Equal(new[] { "acquire", "export", "notify" }, editorVm.Nodes.Select(n => n.Id));
                var source = editorVm.ActiveRecipe.Nodes.First(n => n.Id == "acquire");
                Assert.Equal(CaptureSourceType.CaptureDevice, source.GetParameter("SourceType", CaptureSourceType.Region));
                Assert.False(source.GetParameter("Preview", false));
                Assert.Equal(string.Empty, Assert.Single(editorVm.ActiveRecipe.Triggers).GetHotkey(editorVm.ActiveRecipe));
            });
        }

        private static void WithNewRecipe(Greenshot.Plugin.RecipeEditor.ViewModels.NewRecipeTemplate template, System.Action<Greenshot.Plugin.RecipeEditor.ViewModels.RecipeEditorViewModel> check)
        {
            var editorVm = new Greenshot.Plugin.RecipeEditor.ViewModels.RecipeEditorViewModel(RecipeManager.Instance);
            try
            {
                editorVm.NewRecipe(template);
                check(editorVm);
            }
            finally
            {
                editorVm.Detach();
            }
        }

        [Fact]
        public void RecipeEditorViewModel_NewRecipeFrom_CopiesWithOwnIdAndWithoutHotkeys()
        {
            var source = new CaptureRecipe("recipe_copy_source", "Copy source", "The original")
                .AddNode(RecipeStepConfig.CreateSource("acquire", CaptureSourceType.Region))
                .AddNode(RecipeStepConfig.CreateSaveFile("save_file"));
            source.Flow = new RecipeFlowConfig("acquire").AddTransition("acquire", "save_file");
            source.Triggers.Add(Greenshot.Base.Recipes.Triggers.TriggerConfig.CreateHotkey("${config.Core.RegionHotkey}"));
            source.Translations = new Dictionary<string, Dictionary<string, string>>
            {
                ["de-DE"] = new Dictionary<string, string> { ["name"] = "Kopierquelle", ["description"] = "Das Original" }
            };
            source.IsBuiltIn = true;
            source.FilePath = "built-in.gsrecipe.json";

            var editorVm = new Greenshot.Plugin.RecipeEditor.ViewModels.RecipeEditorViewModel(RecipeManager.Instance);
            try
            {
                editorVm.NewRecipeFrom(source);
                var copy = editorVm.ActiveRecipe;

                Assert.NotSame(source, copy);
                Assert.NotEqual(source.Id, copy.Id);
                Assert.False(copy.IsBuiltIn);
                Assert.Null(copy.FilePath);
                Assert.Equal(new[] { "acquire", "save_file" }, editorVm.Nodes.Select(n => n.Id));
                Assert.Single(editorVm.Connections);
                // Its hotkey would clash with the original's
                Assert.Equal("None", Assert.Single(copy.Triggers).GetParameter<string>(Greenshot.Base.Recipes.Triggers.TriggerConfig.HotkeyParameter));
                Assert.False(copy.Translations["de-DE"].ContainsKey("name"));
                Assert.Equal("Das Original", copy.Translations["de-DE"]["description"]);

                // The original is unchanged
                Assert.Equal("${config.Core.RegionHotkey}", source.Triggers[0].GetParameter<string>(Greenshot.Base.Recipes.Triggers.TriggerConfig.HotkeyParameter));
                Assert.True(source.Translations["de-DE"].ContainsKey("name"));
            }
            finally
            {
                editorVm.Detach();
            }
        }

        [Fact]
        public void RecipeEditorViewModel_NewRecipeChoices_AreTheTemplatesAndOneCopyEntry()
        {
            var editorVm = new Greenshot.Plugin.RecipeEditor.ViewModels.RecipeEditorViewModel(RecipeManager.Instance);
            try
            {
                // However many recipes there are: the recipe to copy is picked separately
                var choices = editorVm.GetNewRecipeChoices();
                // The camera template is in beta
                bool betaTester = Dapplo.Ini.IniConfigRegistry.TryGetSection<ICoreConfiguration>(out var coreConfiguration) && coreConfiguration.IsBetaTester;
                Assert.Equal((editorVm.AvailableRecipes.Count > 0 ? 4 : 3) + (betaTester ? 1 : 0), choices.Count);
                Assert.True(choices.Count(c => c.IsCopy) <= 1);
                Assert.Equal(editorVm.AvailableRecipes.Count, editorVm.GetRecipesToCopy().Count);
            }
            finally
            {
                editorVm.Detach();
            }
        }

        [Fact]
        public void StepNodeViewModel_EnabledAndWhen_EditTheNode()
        {
            var config = new RecipeNodeConfig("border", WellKnownStepTypes.Effect);
            var vm = new Greenshot.Plugin.RecipeEditor.ViewModels.StepNodeViewModel(config, new System.Windows.Point(0, 0));

            vm.StepEnabled = false;
            vm.StepWhen = "  ${option.add_border} ";
            Assert.False(config.Enabled);
            Assert.Equal("${option.add_border}", config.When);

            vm.StepWhen = " ";
            Assert.Null(config.When);
        }

        [Fact]
        public void TriggerItemViewModel_HotkeyOption_MakesTheTriggerUseTheOption()
        {
            var recipe = new CaptureRecipe
            {
                Options = new List<RecipeOption>
                {
                    new RecipeOption { Key = "hotkey", Type = ContractDataType.Hotkey, DefaultValue = "Ctrl + Alt + F", Label = "Hotkey" },
                    new RecipeOption { Key = "add_border", Type = ContractDataType.Boolean, DefaultValue = true }
                }
            };
            var trigger = new Greenshot.Plugin.RecipeEditor.ViewModels.TriggerItemViewModel(new Greenshot.Base.Recipes.Triggers.TriggerConfig("Hotkey"), getRecipe: () => recipe);

            Assert.Equal(new[] { "hotkey" }, trigger.HotkeyOptions.Select(o => o.Key));
            Assert.Null(trigger.HotkeyOptionKey);

            trigger.HotkeyOptionKey = "hotkey";
            Assert.Equal("${option.hotkey}", trigger.Hotkey);
            Assert.True(trigger.IsHotkeyReference);
            Assert.Equal("hotkey", trigger.HotkeyOptionKey);
        }

        [Fact]
        public void StepNodeViewModel_OnError_IsTheErrorTransitionOfTheStep()
        {
            var editorVm = new Greenshot.Plugin.RecipeEditor.ViewModels.RecipeEditorViewModel(RecipeManager.Instance);
            try
            {
                OpenCaptureRecipe(editorVm);
                var vm = editorVm.Nodes.First(n => n.Id == "export");
                Assert.Equal("Default", vm.OnErrorAction);
                Assert.Empty(editorVm.ActiveRecipe.Flow.ErrorTransitions);

                // A step: one error transition for any error
                vm.OnErrorAction = "Step";
                vm.OnErrorNodeId = "feedback";
                var transition = Assert.Single(editorVm.ActiveRecipe.Flow.ErrorTransitions);
                Assert.Equal(("export", "feedback", (string)null, "*"), (transition.From, transition.To, transition.Recipe, transition.OnError));
                Assert.True(vm.IsOnErrorStep);
                Assert.Single(editorVm.ErrorTransitions);

                // A recipe: the same transition, now to the recipe
                vm.OnErrorAction = "Recipe";
                vm.OnErrorRecipeId = "rec_recovery";
                transition = Assert.Single(editorVm.ActiveRecipe.Flow.ErrorTransitions);
                Assert.Equal(("export", (string)null, "rec_recovery"), (transition.From, transition.To, transition.Recipe));
                Assert.True(vm.IsOnErrorRecipe);
                Assert.Null(vm.OnErrorNodeId);

                // Changed in the list of error transitions: the step shows it
                editorVm.ErrorTransitions[0].TargetType = "Step";
                editorVm.ErrorTransitions[0].ToNodeId = "acquire";
                Assert.Equal("acquire", vm.OnErrorNodeId);

                // Default removes it
                vm.OnErrorAction = "Default";
                Assert.Empty(editorVm.ActiveRecipe.Flow.ErrorTransitions);
                Assert.Empty(editorVm.ErrorTransitions);
            }
            finally
            {
                editorVm.Detach();
            }
        }

        [Fact]
        public void RecipeEditorViewModel_UndoAndRedo_RestoreTheChangeAndItsApprovalNotice()
        {
            var editorVm = new Greenshot.Plugin.RecipeEditor.ViewModels.RecipeEditorViewModel(RecipeManager.Instance);
            try
            {
                // A recipe which is valid: saving an invalid one (the empty new recipe, or one with a hotkey trigger without a key)
                // is work in progress and asks nothing
                editorVm.NewRecipe(Greenshot.Plugin.RecipeEditor.ViewModels.NewRecipeTemplate.CaptureRegionToFile);
                editorVm.RefreshUnsavedState();
                Assert.False(editorVm.CanUndo);
                editorVm.RemoveTrigger(Assert.Single(editorVm.Triggers));
                editorVm.RefreshUnsavedState();
                editorVm.RefreshUnsavedState();
                Assert.DoesNotContain("clipboard", editorVm.ApprovalNotice ?? "");

                // A trigger which starts the recipe on its own: saving will ask
                editorVm.AddTrigger("Clipboard");
                editorVm.RefreshUnsavedState();
                editorVm.RefreshUnsavedState();
                Assert.True(editorVm.CanUndo);
                Assert.Contains("clipboard", editorVm.ApprovalNotice);

                editorVm.Undo();
                Assert.Empty(editorVm.ActiveRecipe.Triggers);
                Assert.DoesNotContain("clipboard", editorVm.ApprovalNotice ?? "");
                Assert.True(editorVm.CanRedo);

                editorVm.Redo();
                Assert.Single(editorVm.ActiveRecipe.Triggers);
                Assert.Contains("clipboard", editorVm.ApprovalNotice);
                Assert.True(editorVm.IsDirty);
            }
            finally
            {
                editorVm.Detach();
            }
        }

        [Fact]
        public void RecipeEditorViewModel_ManagesErrorTransitionsAndDynamicDestination()
        {
            var editorVm = new Greenshot.Plugin.RecipeEditor.ViewModels.RecipeEditorViewModel();
            OpenCaptureRecipe(editorVm);

            // Add DynamicDestination step
            editorVm.AddStep(WellKnownStepTypes.DynamicDestination);
            var dynStep = System.Linq.Enumerable.FirstOrDefault(editorVm.Nodes, n => n.IsDynamicDestination);
            Assert.NotNull(dynStep);
            Assert.Equal("Export Capture", dynStep.DynamicDestinationTitle);

            // Add error transition
            editorVm.AddErrorTransition();
            Assert.Single(editorVm.ErrorTransitions);

            var errItem = editorVm.ErrorTransitions[0];
            errItem.FromNodeId = "acquire";
            errItem.TargetType = "Step";
            errItem.ToNodeId = dynStep.Id;
            errItem.ErrorType = "ClipboardException";

            editorVm.SyncRecipeTransitions();

            Assert.NotNull(editorVm.ActiveRecipe.Flow.ErrorTransitions);
            Assert.Single(editorVm.ActiveRecipe.Flow.ErrorTransitions);
            var savedTransition = editorVm.ActiveRecipe.Flow.ErrorTransitions.First();
            Assert.Equal("acquire", savedTransition.From);
            Assert.Equal(dynStep.Id, savedTransition.To);
            Assert.Equal("ClipboardException", savedTransition.OnError);
        }
    }
}
