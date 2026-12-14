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
using System.IO;
using System.IO.Pipes;
using Dapplo.Windows.Kernel32;

namespace Greenshot.Ipc
{
    /// <summary>
    /// Which program is connected to the named pipe: for the check of Greenshot's own programs (<see cref="IpcClientVerifier"/>)
    /// and of the AI tools.
    /// </summary>
    internal static class PipeClientProcess
    {
        /// <summary>
        /// The process id and executable of the client of a connected pipe.
        /// </summary>
        internal static bool TryGetClientProcess(NamedPipeServerStream pipe, out uint processId, out string exePath)
        {
            exePath = null;
            processId = 0;
            if (!Kernel32Api.GetNamedPipeClientProcessId(pipe.SafePipeHandle, out int clientProcessId))
            {
                return false;
            }
            processId = (uint)clientProcessId;
            exePath = GetProcessPath(processId);
            return exePath != null;
        }

        internal static string GetProcessPath(uint processId) => Kernel32Api.GetProcessPath((int)processId);

        internal static string NormalizeDirectory(string directory)
        {
            if (string.IsNullOrWhiteSpace(directory))
            {
                return string.Empty;
            }
            try
            {
                return Path.GetFullPath(directory).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            }
            catch (Exception)
            {
                return directory.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            }
        }
    }
}
