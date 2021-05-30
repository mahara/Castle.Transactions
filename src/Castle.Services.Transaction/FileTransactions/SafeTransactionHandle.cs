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
using System.Runtime.ConstrainedExecution;
using System.Runtime.InteropServices;
using System.Security.Permissions;

using Microsoft.Win32.SafeHandles;

namespace Castle.Services.Transaction
{
    /// <summary>
    ///     Represents a wrapper for a Kernel Transaction Manager (KTM) transaction handle.
    /// </summary>
    [SecurityPermission(SecurityAction.InheritanceDemand, UnmanagedCode = true)]
    [SecurityPermission(SecurityAction.Demand, UnmanagedCode = true)]
    public sealed class SafeTransactionHandle : SafeHandleZeroOrMinusOneIsInvalid
    {
        /// <summary>
        ///     Initializes a new instance of the <see cref="SafeTransactionHandle" /> class that owns its handle.
        /// </summary>
        public SafeTransactionHandle() :
            base(true)
        {
        }

        /// <summary>
        ///     Initializes a new instance of the <see cref="SafeTransactionHandle" /> class wrapping an existing transaction handle.
        /// </summary>
        /// <param name="transactionHandle">The existing KTM transaction handle.</param>
        [ReliabilityContract(Consistency.WillNotCorruptState, Cer.MayFail)]
        public SafeTransactionHandle(IntPtr transactionHandle) :
            base(true)
        {
            handle = transactionHandle;
        }

        /// <inheritdoc />
        protected override bool ReleaseHandle()
        {
            if (!(IsInvalid || IsClosed))
            {
                return CloseHandle(handle);
            }

            return IsInvalid || IsClosed;
        }

        /// <summary>
        ///     Closes an open object handle.
        /// </summary>
        /// <param name="hObject">A valid handle to an open object.</param>
        /// <returns>
        ///     <see langword="true" /> if the function succeeds; otherwise, <see langword="false" />.
        /// </returns>
        /// <remarks>
        ///     Native signature (<c>handleapi.h</c>):
        ///     <code>
        ///         BOOL WINAPI CloseHandle(
        ///             _In_ _Post_ptr_invalid_ HANDLE hObject
        ///         );
        ///     </code>
        ///
        ///     <c>SetLastError</c> is intentionally omitted because <see cref="ReleaseHandle" /> does not inspect the error code.
        ///
        ///     REFERENCES:
        ///     -   <see href="https://learn.microsoft.com/en-us/windows/win32/api/handleapi/nf-handleapi-closehandle" />
        /// </remarks>
        [DllImport("kernel32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool CloseHandle(IntPtr hObject);
    }
}
