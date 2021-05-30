#region License
// Copyright (c) 2004-2021 Castle Project - https://www.castleproject.org/
//
// Licensed under the Apache License, Version 2.0 (the "License");
// you may not use this file except in compliance with the License.
// You may obtain a copy of the License at
//
//     http://www.apache.org/licenses/LICENSE-2.0
//
// Unless required by applicable law or agreed to in writing, software
// distributed under the License is distributed on an "AS IS" BASIS,
// WITHOUT WARRANTIES OR CONDITIONS OF ANY KIND, either express or implied.
// See the License for the specific language governing permissions and
// limitations under the License.
#endregion

using System;
using System.Runtime.InteropServices;
using System.Security.Permissions;

using Microsoft.Win32.SafeHandles;

namespace Castle.Services.Transaction
{
    /// <summary>
    ///     Represents a wrapper for a Win32 file search handle returned by the <c>FindFirstFile</c> family of functions.
    /// </summary>
    [SecurityPermission(SecurityAction.LinkDemand, UnmanagedCode = true)]
    internal sealed class SafeFindHandle : SafeHandleZeroOrMinusOneIsInvalid
    {
        /// <summary>
        ///     Initializes a new instance of the <see cref="SafeFindHandle" /> class that owns its handle.
        /// </summary>
        public SafeFindHandle() :
            base(true)
        {
        }

        /// <summary>
        ///     Initializes a new instance of the <see cref="SafeFindHandle" /> class wrapping an existing search handle.
        /// </summary>
        /// <param name="findFileHandle">The existing file search handle.</param>
        /// <param name="ownsHandle">
        ///     <see langword="true" /> to reliably release the handle during the finalization phase;
        ///     <see langword="false" /> to prevent reliable release.
        /// </param>
        public SafeFindHandle(IntPtr findFileHandle, bool ownsHandle) :
            base(ownsHandle)
        {
            SetHandle(findFileHandle);
        }

        /// <inheritdoc />
        protected override void Dispose(bool disposing)
        {
            if (!(IsInvalid || IsClosed))
            {
                FindClose(handle);
            }

            base.Dispose(disposing);
        }

        /// <inheritdoc />
        protected override bool ReleaseHandle()
        {
            if (!(IsInvalid || IsClosed))
            {
                return FindClose(handle);
            }

            return IsInvalid || IsClosed;
        }

        /// <summary>
        ///     Closes a file search handle opened by the <c>FindFirstFile</c>, <c>FindFirstFileEx</c>,
        ///     <c>FindFirstFileNameW</c>, <c>FindFirstFileNameTransactedW</c>, <c>FindFirstFileTransacted</c>,
        ///     <c>FindFirstStreamTransactedW</c>, or <c>FindFirstStreamW</c> functions.
        /// </summary>
        /// <param name="hFindFile">The file search handle.</param>
        /// <returns>
        ///     <see langword="true" /> if the function succeeds; otherwise, <see langword="false" />.
        /// </returns>
        /// <remarks>
        ///     Native signature (<c>fileapi.h</c>):
        ///     <code>
        ///         BOOL WINAPI FindClose(
        ///             _Inout_ HANDLE hFindFile
        ///         );
        ///     </code>
        ///
        ///     <c>SetLastError</c> is intentionally omitted because <see cref="ReleaseHandle" /> does not inspect the error code.
        ///
        ///     REFERENCES:
        ///     -   <see href="https://learn.microsoft.com/en-us/windows/win32/api/fileapi/nf-fileapi-findclose" />
        /// </remarks>
        [DllImport("kernel32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool FindClose(IntPtr hFindFile);
    }
}
