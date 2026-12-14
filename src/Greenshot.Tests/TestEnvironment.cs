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
using Greenshot.Base.Core;
using Greenshot.Base.Core.FileFormat;
using Greenshot.Base.Interfaces;
using Greenshot.Base.Recipes.Pipeline;
using Greenshot.Base.Threading;
using Greenshot.Editor;
using Greenshot.Editor.Configuration;
using Greenshot.Editor.Drawing;
using Greenshot.Base.Languages;

namespace Greenshot.Tests
{
    public static class TestEnvironment
    {
        private static readonly object SyncLock = new object();
        private static bool _initialized;

        public static void EnsureInitialized()
        {
            if (_initialized) return;

            lock (SyncLock)
            {
                if (_initialized) return;

                IniConfigHelper.EnsureInitialized();
                IniConfigHelper.EnsureSection<IEditorConfiguration>(() => new EditorConfigurationImpl());
                IniConfigHelper.EnsureSection<Greenshot.Plugin.ExternalCommand.IExternalCommandConfiguration>(() => new Greenshot.Plugin.ExternalCommand.ExternalCommandConfigurationImpl());

                var supportedFileFormatRegistry = SimpleServiceProvider.Current.GetInstance<IFileFormatRegistry>(true);
                if (supportedFileFormatRegistry == null)
                {
                    supportedFileFormatRegistry = new FileFormatRegistry();
                    SimpleServiceProvider.Current.AddService<IFileFormatRegistry>(supportedFileFormatRegistry);
                }
                CoreFileFormats.RegisterCoreFileFormats(supportedFileFormatRegistry);

                // Like CapturePipeline: a Surface created on a pool thread must not install the WinForms SynchronizationContext there,
                // an await in the test would continue on a message loop which never runs (xunit.v3 runs the tests without a context)
                CapturePayload.DefaultSurfaceFactory = capture => WinFormsContextGuard.CreateWithoutContext<ISurface>(() => new Surface(capture) { Modified = true });

                if (SimpleServiceProvider.Current.GetInstance<Func<ISurface>>(isOptional: true) == null)
                {
                    SimpleServiceProvider.Current.AddService<Func<ISurface>>(() => WinFormsContextGuard.CreateWithoutContext<ISurface>(() => new Surface()));
                }

                EditorInitialize.Initialize();
                // The tests check English texts, whatever the language of Windows is
                Texts.SystemLanguage = "en-US";
                Texts.SetLanguage("en-US");
                // The plugins register their texts when they start, the tests need them without starting the plugins
                Texts.Register<Greenshot.Plugin.Box.IBoxLanguage>(new Greenshot.Plugin.Box.BoxLanguageImpl());
                Texts.Register<Greenshot.Plugin.Collage.ICollageLanguage>(new Greenshot.Plugin.Collage.CollageLanguageImpl());
                Texts.Register<Greenshot.Plugin.Atlassian.Confluence.IConfluenceLanguage>(new Greenshot.Plugin.Atlassian.Confluence.ConfluenceLanguageImpl());
                Texts.Register<Greenshot.Plugin.CustomUploader.ICustomUploaderLanguage>(new Greenshot.Plugin.CustomUploader.CustomUploaderLanguageImpl());
                Texts.Register<Greenshot.Plugin.Dropbox.IDropboxLanguage>(new Greenshot.Plugin.Dropbox.DropboxLanguageImpl());
                Texts.Register<Greenshot.Plugin.ExternalCommand.IExternalCommandLanguage>(new Greenshot.Plugin.ExternalCommand.ExternalCommandLanguageImpl());
                Texts.Register<Greenshot.Plugin.Atlassian.Jira.IJiraLanguage>(new Greenshot.Plugin.Atlassian.Jira.JiraLanguageImpl());
                Texts.Register<Greenshot.Plugin.Office.IOfficeLanguage>(new Greenshot.Plugin.Office.OfficeLanguageImpl());
                Texts.Register<Greenshot.Plugin.Pdf.IPdfLanguage>(new Greenshot.Plugin.Pdf.PdfLanguageImpl());
                Texts.Register<Greenshot.Plugin.RecipeEditor.IRecipeEditorLanguage>(new Greenshot.Plugin.RecipeEditor.RecipeEditorLanguageImpl());
                Texts.Register<Greenshot.Plugin.Stamps.IStampsLanguage>(new Greenshot.Plugin.Stamps.StampsLanguageImpl());
                Texts.Register<Greenshot.Plugin.SmartText.ISmartTextLanguage>(new Greenshot.Plugin.SmartText.SmartTextLanguageImpl());
                Texts.Register<Greenshot.Plugin.RapidOcr.IRapidOcrLanguage>(new Greenshot.Plugin.RapidOcr.RapidOcrLanguageImpl());
                Texts.Register<Greenshot.Plugin.Zxing.IZxingLanguage>(new Greenshot.Plugin.Zxing.ZxingLanguageImpl());

                _initialized = true;
            }
        }
    }
}
