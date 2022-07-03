#region License
// Copyright (c) 2004-2022 Castle Project - https://www.castleproject.org/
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

using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
#if NET
using System.Runtime.Versioning;
#endif
#if NETFRAMEWORK
using System.Security.Permissions;
#endif
using System.Text;
using System.Transactions;

using Castle.Services.Transaction.IO;

using Microsoft.Win32.SafeHandles;

using FILETIME = System.Runtime.InteropServices.ComTypes.FILETIME;
using Path = Castle.Services.Transaction.IO.Path;

namespace Castle.Services.Transaction
{
    /// <summary>
    ///     Represents a transaction on transactional kernels
    ///     like the Vista kernel or Server 2008 kernel and newer.
    /// </summary>
    /// <remarks>
    ///     Good information for dealing with the peculiarities of the runtime:
    ///
    ///     REFERENCES:
    ///     -   <see href="https://learn.microsoft.com/en-us/dotnet/api/system.runtime.interopservices.safehandle" />
    /// </remarks>
#if NET
    [SupportedOSPlatform("windows")]
#endif
    public sealed class FileTransaction : TransactionBase, IFileTransaction
    {
        private SafeTransactionHandle _transactionHandle;

        #region Constructors

        /// <summary>
        ///     Constructor without transaction name.
        /// </summary>
        public FileTransaction() :
            this(null)
        {
        }

        /// <summary>
        ///     Constructor with transaction name.
        /// </summary>
        /// <param name="name">The name of the transaction.</param>
        public FileTransaction(string name) :
            base(name, TransactionMode.Unspecified, IsolationLevel.ReadCommitted)
        {
        }

        #endregion

        #region IDisposable Members

        /// <summary>
        ///     Allows an <see cref="T:System.Object" /> to attempt to free resources and perform other cleanup operations
        ///     before the <see cref="T:System.Object" /> is reclaimed by garbage collection.
        /// </summary>
        ~FileTransaction()
        {
            Dispose(false);
        }

        public override void Dispose()
        {
            Dispose(true);

            // The base transaction disposes all active resources,
            // so we must be careful and call our own resources first,
            // thereby having to call this afterwards.
            base.Dispose();

            GC.SuppressFinalize(this);
        }

#if NETFRAMEWORK
        [SecurityPermission(SecurityAction.Demand, UnmanagedCode = true)]
#endif
        private void Dispose(bool disposing)
        {
            if (!disposing)
            {
                return;
            }

            if (IsDisposed)
            {
                return;
            }

            // Called via the Dispose() method on IDisposable,
            // can use private object references.

            if (Status == TransactionStatus.Active)
            {
                Rollback();
            }

            if (_transactionHandle != null && !_transactionHandle.IsInvalid)
            {
                _transactionHandle.Dispose();
            }

            IsDisposed = true;
        }

        /// <summary>
        ///     Gets whether the transaction is disposed.
        /// </summary>
        public bool IsDisposed { get; private set; }

        #endregion

        #region ITransaction Members

        public override string Name =>
            !string.IsNullOrEmpty(InnerName) ?
            InnerName :
            $"{nameof(FileTransaction)} #{GetHashCode()}";

        /// <summary>
        ///     Gets whether the transaction is a distributed transaction.
        /// </summary>
        /// <remarks>
        ///     This isn't really relevant with the current architecture.
        /// </remarks>
        public override bool IsAmbient { get; protected set; }

        /// <summary>
        ///     Gets whether the transaction was started as read-only.
        ///     Currently what this means for the file transactions is utterly undefined and needs fixing.
        ///     Also, don't set this property, or you will get an <see cref="InvalidOperationException" />.
        /// </summary>
        public override bool IsReadOnly
        {
            get => false;
            protected set => throw new InvalidOperationException("You cannot set read-only flags on file transactions.");
        }

        protected override void InnerBegin()
        {
            var currentTransaction = System.Transactions.Transaction.Current;

            // We have a ongoing current transaction, join it!
            if (currentTransaction != null)
            {
                var kTx = (IKernelTransaction) TransactionInterop.GetDtcTransaction(currentTransaction);

                kTx.GetHandle(out var handle);

                // Even though _transactionHandle can already contain a handle
                // if this thread had been yielded just before setting this reference,
                // the "safe"-ness of the wrapper should not dispose the other handle which is now removed.
                _transactionHandle = handle;

                IsAmbient = true;
            }
            else
            {
                _transactionHandle = CreateTransaction($"Transaction '{Name}'");
            }

            if (_transactionHandle != null && !_transactionHandle.IsInvalid)
            {
                return;
            }

            throw new TransactionException(
                $"Unable to begin transaction (Transaction '{Name}'). " +
                $"'{nameof(CreateTransaction)}' failed and there's no ambient transaction.",
                GetLastException());
        }

        protected override void InnerCommit()
        {
            if (_transactionHandle != null && CommitTransaction(_transactionHandle))
            {
                return;
            }

            throw new TransactionException(
                "Commit failed.",
                GetLastException());
        }

        protected override void InnerRollback()
        {
            if (_transactionHandle != null && RollbackTransaction(_transactionHandle))
            {
                return;
            }

            throw new TransactionException(
                "Rollback failed.",
                GetLastException());
        }

        #endregion

        #region IDirectoryAdapter & IFileAdapter Members

        bool IDirectoryAdapter.Create(string path)
        {
            if (string.IsNullOrEmpty(path))
            {
                throw new ArgumentException($"'{nameof(path)}' cannot be null or empty.", nameof(path));
            }

            AssertState(TransactionStatus.Active);

            path = Path.NormalizeDirectorySeparatorChars(Path.TrimEndingDirectorySeparator(path));

            var da = (IDirectoryAdapter) this;

            // We don't need to re-create existing directories.
            if (da.Exists(path))
            {
                return true;
            }

            var nonExistentDirectoryPaths = new Stack<string>();

            nonExistentDirectoryPaths.Push(path);

            var currentDirectoryPath = path;

            while (!da.Exists(currentDirectoryPath) &&
                   (currentDirectoryPath.Contains(Path.DirectorySeparatorChar) ||
                    currentDirectoryPath.Contains(Path.AltDirectorySeparatorChar)))
            {
                currentDirectoryPath = Path.GetPathWithoutLastSegment(currentDirectoryPath);

                if (!da.Exists(currentDirectoryPath))
                {
                    nonExistentDirectoryPaths.Push(currentDirectoryPath);
                }
            }

            while (nonExistentDirectoryPaths.Count > 0)
            {
                var directoryPath = nonExistentDirectoryPaths.Pop();

                if (!CreateDirectoryTransacted(directoryPath))
                {
                    throw new TransactionException(
                        $"Unable to create directory '{directoryPath}' at path '{path}' (Transaction '{Name}'). " +
                        "See inner exception for more details.",
                        GetLastException());
                }
            }

            return false;
        }

        FileStream IFileAdapter.Create(string filePath)
        {
            if (string.IsNullOrEmpty(filePath))
            {
                throw new ArgumentException($"'{nameof(filePath)}' cannot be null or empty.", nameof(filePath));
            }

            AssertState(TransactionStatus.Active);

            return Open(filePath, FileMode.Create, FileAccess.ReadWrite, FileShare.None);
        }

        void IDirectoryAdapter.Delete(string path)
        {
            if (string.IsNullOrEmpty(path))
            {
                throw new ArgumentException($"'{nameof(path)}' cannot be null or empty.", nameof(path));
            }

            AssertState(TransactionStatus.Active);

            if (!RemoveDirectoryTransactedW(path, _transactionHandle))
            {
                throw new TransactionException(
                    $"Unable to delete directory: '{path}' (Transaction '{Name}'). " +
                    $"See inner exception for details.",
                    GetLastException());
            }
        }

        void IFileAdapter.Delete(string filePath)
        {
            if (string.IsNullOrEmpty(filePath))
            {
                throw new ArgumentException($"'{nameof(filePath)}' cannot be null or empty.", nameof(filePath));
            }

            AssertState(TransactionStatus.Active);

            if (!DeleteFileTransactedW(filePath, _transactionHandle))
            {
                throw new TransactionException(
                    $"Unable to delete file: '{filePath}' (Transaction '{Name}'). " +
                    $"See inner exception for details.",
                    GetLastException());
            }
        }

        void IDirectoryAdapter.Move(string path, string newPath)
        {
            if (string.IsNullOrEmpty(path))
            {
                throw new ArgumentException($"'{nameof(path)}' cannot be null or empty.", nameof(path));
            }

            if (string.IsNullOrEmpty(newPath))
            {
                throw new ArgumentException($"'{nameof(newPath)}' cannot be null or empty.", nameof(newPath));
            }

            AssertState(TransactionStatus.Active);

            if (!((IDirectoryAdapter) this).Exists(path))
            {
                throw new DirectoryNotFoundException($"Path '{path}' could not be found. The source directory needs to exist.");
            }

            if (!MoveFileTransacted(path,
                                    newPath,
                                    IntPtr.Zero,
                                    IntPtr.Zero,
                                    MoveFileFlags.CopyAllowed,
                                    _transactionHandle))
            {
                var errorCode = Marshal.GetLastWin32Error();
                var baseMessage = $"Failed to move directory from '{path}' to '{newPath}' (Transaction '{Name}'). ";

                if (errorCode == ERROR_TRANSACTIONAL_CONFLICT)
                {
                    throw new TransactionalConflictException(
                        baseMessage +
                        "You will get this error if you are accessing the transacted directory from a non-transacted API before the transaction has committed.");
                }

                throw new TransactionException(
                    baseMessage + "See inner exception for details.",
                    GetLastException(errorCode));
            }
        }

        void IFileAdapter.Move(string filePath, string newFilePath)
        {
            if (string.IsNullOrEmpty(filePath))
            {
                throw new ArgumentException($"'{nameof(filePath)}' cannot be null or empty.", nameof(filePath));
            }

            if (string.IsNullOrEmpty(newFilePath))
            {
                throw new ArgumentException($"'{nameof(newFilePath)}' cannot be null or empty.", nameof(newFilePath));
            }

            AssertState(TransactionStatus.Active);

            // Case 1: The new file path is a directory.
            if (((IDirectoryAdapter) this).Exists(newFilePath))
            {
                var newFilePathResolved = newFilePath.Combine(Path.GetFileName(filePath));

                if (!MoveFileTransacted(filePath,
                                        newFilePathResolved,
                                        IntPtr.Zero,
                                        IntPtr.Zero,
                                        MoveFileFlags.CopyAllowed,
                                        _transactionHandle))
                {
                    var errorCode = Marshal.GetLastWin32Error();
                    var baseMessage = $"Failed to move file from '{filePath}' to '{newFilePathResolved}' (Transaction '{Name}'). ";

                    if (errorCode == ERROR_TRANSACTIONAL_CONFLICT)
                    {
                        throw new TransactionalConflictException(
                            baseMessage +
                            "You will get this error if you are accessing the transacted file from a non-transacted API before the transaction has committed.");
                    }

                    throw new TransactionException(
                        baseMessage + "See inner exception for details.",
                        GetLastException(errorCode));
                }

                return;
            }

            // Case 2: It's not a directory, so assume it's a file.
            if (!MoveFileTransacted(filePath,
                                    newFilePath,
                                    IntPtr.Zero,
                                    IntPtr.Zero,
                                    MoveFileFlags.CopyAllowed,
                                    _transactionHandle))
            {
                var errorCode = Marshal.GetLastWin32Error();
                var baseMessage = $"Failed to move file from '{filePath}' to '{newFilePath}' (Transaction '{Name}'). ";

                if (errorCode == ERROR_TRANSACTIONAL_CONFLICT)
                {
                    throw new TransactionalConflictException(
                        baseMessage +
                        "You will get this error if you are accessing the transacted file from a non-transacted API before the transaction has committed.");
                }

                throw new TransactionException(
                    baseMessage + "See inner exception for details.",
                    GetLastException(errorCode));
            }
        }

        bool IDirectoryAdapter.Exists(string path)
        {
            if (string.IsNullOrEmpty(path))
            {
                throw new ArgumentException($"'{nameof(path)}' cannot be null or empty.", nameof(path));
            }

            AssertState(TransactionStatus.Active);

            path = Path.TrimEndingDirectorySeparator(path);

            using (var handle = FindFirstFileTransacted(path, out var findData))
            {
                return !handle.IsInvalid && (findData.dwFileAttributes & (uint) FileAttributes.Directory) != 0;
            }
        }

        bool IFileAdapter.Exists(string filePath)
        {
            if (string.IsNullOrEmpty(filePath))
            {
                throw new ArgumentException($"'{nameof(filePath)}' cannot be null or empty.", nameof(filePath));
            }

            AssertState(TransactionStatus.Active);

            using (var handle = FindFirstFileTransacted(filePath, out var findData))
            {
                return !handle.IsInvalid && (findData.dwFileAttributes & (uint) FileAttributes.Directory) == 0;
            }
        }

        string IDirectoryAdapter.GetFullPath(string path)
        {
            if (string.IsNullOrEmpty(path))
            {
                throw new ArgumentException($"'{nameof(path)}' cannot be null or empty.", nameof(path));
            }

            AssertState(TransactionStatus.Active);

            return GetFullPathNameTransacted(path);
        }

        string IDirectoryAdapter.MapPath(string path)
        {
            throw new NotSupportedException($"Use the '{nameof(DirectoryAdapter)}.{nameof(DirectoryAdapter.MapPath)}' instead.");
        }

        #endregion

        #region IDirectoryAdapter Members

        bool IDirectoryAdapter.Delete(string path, bool recursively)
        {
            if (string.IsNullOrEmpty(path))
            {
                throw new ArgumentException($"'{nameof(path)}' cannot be null or empty.", nameof(path));
            }

            AssertState(TransactionStatus.Active);

            return recursively ?
                   DeleteRecursive(path) :
                   RemoveDirectoryTransactedW(path, _transactionHandle);
        }

        #endregion

        #region IFileAdapter Members

        public FileStream Open(string filePath, FileMode fileMode)
        {
            if (string.IsNullOrEmpty(filePath))
            {
                throw new ArgumentException($"'{nameof(filePath)}' cannot be null or empty.", nameof(filePath));
            }

            return Open(filePath, fileMode, FileAccess.ReadWrite, FileShare.None);
        }

        /// <summary>
        ///     DO NOT USE: Implemented in the file adapter: <see cref="FileAdapter" />.
        /// </summary>
        int IFileAdapter.WriteStream(string toFilePath, Stream fromStream)
        {
            throw new NotSupportedException($"Use the '{nameof(FileAdapter)}.{nameof(FileAdapter.WriteStream)}' instead.");
        }

        public string ReadAllText(string filePath)
        {
            if (string.IsNullOrEmpty(filePath))
            {
                throw new ArgumentException($"'{nameof(filePath)}' cannot be null or empty.", nameof(filePath));
            }

            AssertState(TransactionStatus.Active);

            using (var reader = new StreamReader(Open(filePath, FileMode.Open, FileAccess.Read, FileShare.Read)))
            {
                return reader.ReadToEnd();
            }
        }

        public string ReadAllText(string filePath, Encoding encoding)
        {
            if (string.IsNullOrEmpty(filePath))
            {
                throw new ArgumentException($"'{nameof(filePath)}' cannot be null or empty.", nameof(filePath));
            }

            if (encoding == null)
            {
                throw new ArgumentNullException(nameof(encoding));
            }

            AssertState(TransactionStatus.Active);

            using (var reader = new StreamReader(Open(filePath, FileMode.Open, FileAccess.Read, FileShare.Read), encoding))
            {
                return reader.ReadToEnd();
            }
        }

        /// <summary>
        ///     Writes text to a file as part of a transaction.
        ///     If the file already contains data, first truncates the file
        ///     and then writes all contents in the string to the file.
        /// </summary>
        /// <param name="filePath">The path to write to.</param>
        /// <param name="contents">The contents of the file after writing to it.</param>
        public void WriteAllText(string filePath, string contents)
        {
            if (string.IsNullOrEmpty(filePath))
            {
                throw new ArgumentException($"'{nameof(filePath)}' cannot be null or empty.", nameof(filePath));
            }

            if (contents == null)
            {
                throw new ArgumentNullException(nameof(contents));
            }

            AssertState(TransactionStatus.Active);

            var exists = ((IFileAdapter) this).Exists(filePath);

            using (var writer = new StreamWriter(Open(filePath,
                                                      exists ? FileMode.Truncate : FileMode.OpenOrCreate,
                                                      FileAccess.Write,
                                                      FileShare.None)))
            {
                writer.Write(contents);
            }
        }

        #endregion

        #region C++ Interop

        // Overview:
        // https://learn.microsoft.com/en-us/windows/win32/fileio/programming-considerations-for-transacted-fileio-
        // Helper:
        // http://www.improve.dk/blog/2009/02/14/utilizing-transactional-ntfs-through-dotnet

        #region Helper Methods

        private const int ERROR_TRANSACTIONAL_CONFLICT = 0x1A90;

        /// <summary>
        ///     Creates a <see cref="SafeTransactionHandle" /> wrapping a new KTM transaction with the given description.
        /// </summary>
        /// <param name="description">A user-readable description of the transaction.</param>
        /// <returns>A <see cref="SafeTransactionHandle" /> wrapping the created transaction handle.</returns>
        private static SafeTransactionHandle CreateTransaction(string description)
        {
            return new SafeTransactionHandle(
                CreateTransaction(IntPtr.Zero, IntPtr.Zero, 0, 0, 0, 0, description));
        }

        /// <summary>
        ///     Retrieves the full path for a file or directory within the active transaction.
        /// </summary>
        /// <param name="path">The relative or partial file or directory path.</param>
        /// <returns>The resolved full path string.</returns>
        /// <exception cref="TransactionException">If <c>GetFullPathNameTransactedW</c> fails.</exception>
        /// <remarks>
        ///     Might need to use:
        ///     <code>
        ///         DWORD WINAPI GetLongPathNameTransacted(
        ///             __in        LPCTSTR lpszShortPath,
        ///             __out       LPTSTR lpszLongPath,
        ///             __in        DWORD cchBuffer,
        ///             __in        HANDLE hTransaction
        ///         );
        ///     </code>
        ///
        ///     REFERENCES:
        ///     -   <see href="https://learn.microsoft.com/en-us/windows/win32/api/fileapi/nf-fileapi-getfullpathnamew" />
        ///     -   <see href="https://learn.microsoft.com/en-us/windows/win32/api/fileapi/nf-fileapi-getfullpathnamea" />
        ///     -   <see href="https://learn.microsoft.com/en-us/previous-versions/dotnet/netframework-4.0/x3txb6xc(v=vs.100)" />
        /// </remarks>
        private string GetFullPathNameTransacted(string path)
        {
            const int BufferSize = 512;

            var buffer = new char[BufferSize];

        retry:
            var pointer = IntPtr.Zero;
            var handle = GetFullPathNameTransactedW(
                path,
                buffer.Length,
                buffer,
                ref pointer, // Here we can check if it's a file or not.
                _transactionHandle);

            if (handle == 0) // Failure.
            {
                throw new TransactionException(
                    $"Unable to get full path for '{path}' (Transaction '{Name}'). " +
                    $"See inner exception for details.",
                    GetLastException());
            }

            if (handle > buffer.Length)
            {
                buffer = new char[handle]; // Update capacity.

                goto retry; // Handle edge case if the path.Length is greater than BufferSize.
            }

            return new string(buffer, 0, handle);
        }

        /// <summary>
        ///     Creates a directory as a transacted operation without a template directory.
        /// </summary>
        /// <param name="directoryPath">The path of the directory to create.</param>
        /// <returns><see langword="true" /> if the directory was created; otherwise, <see langword="false" />.</returns>
        private bool CreateDirectoryTransacted(string directoryPath)
        {
            return CreateDirectoryTransacted(null, directoryPath);
        }

        /// <summary>
        ///     Creates a directory as a transacted operation using an optional template directory.
        /// </summary>
        /// <param name="templateDirectoryPath">The path of a template directory, or <see langword="null" />.</param>
        /// <param name="directoryPath">The path of the directory to create.</param>
        /// <returns><see langword="true" /> if the directory was created; otherwise, <see langword="false" />.</returns>
        private bool CreateDirectoryTransacted(string templateDirectoryPath, string directoryPath)
        {
            return CreateDirectoryTransactedW(templateDirectoryPath,
                                              directoryPath,
                                              IntPtr.Zero,
                                              _transactionHandle);
        }

        /// <summary>
        ///     Opens or creates a <see cref="FileStream" /> within the active transaction.
        /// </summary>
        /// <param name="filePath">The path of the file.</param>
        /// <param name="fileMode">The file mode, i.e. what is going to be done if it exists etc.</param>
        /// <param name="fileAccess">The access rights this handle has.</param>
        /// <param name="fileShare">What other handles may be opened; sharing settings.</param>
        /// <returns>A <see cref="FileStream" /> opened under the active transaction.</returns>
        /// <exception cref="TransactionalConflictException">
        ///     If <c>CreateFileTransactedW</c> fails with <c>ERROR_TRANSACTIONAL_CONFLICT</c>.
        /// </exception>
        /// <exception cref="TransactionException">
        ///     If <c>CreateFileTransactedW</c> fails with any other Win32 error code.
        /// </exception>
        private FileStream Open(string filePath, FileMode fileMode, FileAccess fileAccess, FileShare fileShare)
        {
            //  TODO:   Support System.IO.FileOptions which is the dwFlagsAndAttributes parameter.
            var fileHandle = CreateFileTransactedW(filePath,
                                                   TranslateFileAccess(fileAccess),
                                                   TranslateFileShare(fileShare),
                                                   IntPtr.Zero,
                                                   TranslateFileMode(fileMode),
                                                   0,
                                                   IntPtr.Zero,
                                                   _transactionHandle,
                                                   IntPtr.Zero,
                                                   IntPtr.Zero);

            if (fileHandle.IsInvalid)
            {
                var errorCode = Marshal.GetLastWin32Error();
                var baseMessage = $"Unable to open a file descriptor to '{filePath}' (Transaction '{Name}'). ";

                if (errorCode == ERROR_TRANSACTIONAL_CONFLICT)
                {
                    throw new TransactionalConflictException(
                        baseMessage +
                        "You will get this error if you are accessing the transacted file from a non-transacted API before the transaction has committed. " +
                        "See https://learn.microsoft.com/en-us/windows/win32/api/winbase/nf-winbase-setfileattributestransactedw for details.");
                }

                throw new TransactionException(
                    baseMessage +
                    $"See inner exception for details.",
                    GetLastException(errorCode));
            }

            var fileStream = new FileStream(fileHandle, fileAccess);

            if (fileMode == FileMode.Append)
            {
                fileStream.Seek(0, SeekOrigin.End);
            }

            return fileStream;
        }

        /// <summary>
        ///     Maps a managed <see cref="FileMode" /> value to its corresponding <see cref="NativeFileMode" /> value.
        /// </summary>
        /// <param name="fileMode">The managed file mode to translate.</param>
        /// <returns>The equivalent <see cref="NativeFileMode" /> value.</returns>
        /// <remarks>
        ///     <see cref="FileMode.Append" /> maps to <see cref="NativeFileMode.OPEN_ALWAYS" />;
        ///     callers must seek to the end of the stream.
        /// </remarks>
        private static NativeFileMode TranslateFileMode(FileMode fileMode)
        {
            if (fileMode != FileMode.Append)
            {
                return (NativeFileMode) (uint) fileMode;
            }

            return (NativeFileMode) (uint) FileMode.OpenOrCreate;
        }

        /// <summary>
        ///     Maps a managed <see cref="FileAccess" /> value to its corresponding <see cref="NativeFileAccess" /> flags.
        /// </summary>
        /// <param name="fileAccess">The managed file access flags to translate.</param>
        /// <returns>The equivalent <see cref="NativeFileAccess" /> flags.</returns>
        /// <exception cref="ArgumentOutOfRangeException">If <paramref name="fileAccess" /> is not a supported value.</exception>
        private static NativeFileAccess TranslateFileAccess(FileAccess fileAccess)
        {
            switch (fileAccess)
            {
                case FileAccess.Read:
                    return NativeFileAccess.GenericRead;

                case FileAccess.Write:
                    return NativeFileAccess.GenericWrite;

                case FileAccess.ReadWrite:
                    return NativeFileAccess.GenericRead |
                           NativeFileAccess.GenericWrite;

                default:
                    throw new ArgumentOutOfRangeException(nameof(fileAccess));
            }
        }

        /// <summary>
        ///     Maps a managed <see cref="FileShare" /> value to its corresponding <see cref="NativeFileShare" /> flags.
        /// </summary>
        /// <param name="fileShare">The managed file sharing flags to translate.</param>
        /// <returns>The equivalent <see cref="NativeFileShare" /> flags.</returns>
        private static NativeFileShare TranslateFileShare(FileShare fileShare)
        {
            return (NativeFileShare) (uint) fileShare;
        }

        /// <summary>
        ///     Recursively deletes all files and subdirectories under <paramref name="directoryPath" />
        ///     within the active transaction.
        /// </summary>
        /// <param name="directoryPath">The root directory path to delete recursively.</param>
        /// <returns><see langword="true" /> if the directory tree was deleted; otherwise, <see langword="false" />.</returns>
        /// <exception cref="ArgumentException">If <paramref name="directoryPath" /> is <see langword="null" /> or empty.</exception>
        /// <exception cref="TransactionalConflictException">If a transacted enumeration or delete operation hits a transactional conflict.</exception>
        /// <exception cref="TransactionException">If the transaction is not active or a transacted file or directory operation fails.</exception>
        private bool DeleteRecursive(string directoryPath)
        {
            if (string.IsNullOrEmpty(directoryPath))
            {
                throw new ArgumentException($"'{nameof(directoryPath)}' cannot be null or empty.", nameof(directoryPath));
            }

            AssertState(TransactionStatus.Active);

            return RecurseFiles(directoryPath,
                                filePath =>
                                {
                                    if (!DeleteFileTransactedW(filePath, _transactionHandle))
                                    {
                                        ThrowOnDeleteFailure("file", filePath);
                                    }

                                    return true;
                                },
                                directoryPath =>
                                {
                                    if (!RemoveDirectoryTransactedW(directoryPath, _transactionHandle))
                                    {
                                        ThrowOnDeleteFailure("directory", directoryPath);
                                    }

                                    return true;
                                });
        }

        /// <summary>
        ///     Recursively enumerates file system entries under <paramref name="directoryPath" />
        ///     within the active transaction and applies file and directory operations.
        /// </summary>
        /// <param name="directoryPath">The root directory path to traverse.</param>
        /// <param name="operationOnFiles">The transacted operation invoked for each non-directory file path.</param>
        /// <param name="operationOnDirectories">The transacted operation invoked on each directory path after its children are processed.</param>
        /// <returns><see langword="true" /> if all operations succeeded; otherwise, <see langword="false" />.</returns>
        /// <exception cref="ArgumentNullException">
        ///     If <paramref name="operationOnFiles" /> or <paramref name="operationOnDirectories" /> is <see langword="null" />.
        /// </exception>
        /// <exception cref="ArgumentException">If <paramref name="directoryPath" /> is <see langword="null" /> or empty.</exception>
        /// <exception cref="TransactionalConflictException">If <c>FindFirstFileTransacted</c> fails with <c>ERROR_TRANSACTIONAL_CONFLICT</c>.</exception>
        /// <exception cref="TransactionException">If the transaction is not active or enumerating file system entries fails with a Win32 error.</exception>
        private bool RecurseFiles(
            string directoryPath,
            Func<string, bool> operationOnFiles,
            Func<string, bool> operationOnDirectories)
        {
            if (string.IsNullOrEmpty(directoryPath))
            {
                throw new ArgumentException($"'{nameof(directoryPath)}' cannot be null or empty.", nameof(directoryPath));
            }

            if (operationOnFiles == null)
            {
                throw new ArgumentNullException(nameof(operationOnFiles));
            }

            if (operationOnDirectories == null)
            {
                throw new ArgumentNullException(nameof(operationOnDirectories));
            }

            AssertState(TransactionStatus.Active);

            var directoryPathWithoutSuffix = Path.GetFullPathExtended(directoryPath);
            var searchPattern = directoryPathWithoutSuffix.EndsWith("\\", StringComparison.Ordinal) ?
                                $"{directoryPathWithoutSuffix}*" :
                                $"{directoryPathWithoutSuffix}\\*";

            using (var findHandle = FindFirstFileTransacted(searchPattern, out var findData))
            {
                if (findHandle.IsInvalid)
                {
                    var errorCode = Marshal.GetLastWin32Error();

                    if (errorCode == ERROR_TRANSACTIONAL_CONFLICT)
                    {
                        throw new TransactionalConflictException(
                            $"Unable to enumerate '{directoryPath}' (Transaction '{Name}'). " +
                            "You will get this error if you are accessing the transacted path from a non-transacted API before the transaction has committed.");
                    }

                    throw new TransactionException(
                        $"Unable to enumerate '{directoryPath}' (Transaction '{Name}'). See inner exception for details.",
                        GetLastException(errorCode));
                }

                bool hasNextFileSystemEntry;

                do
                {
                    var fileSystemEntryName = findData.cFileName;

                    var fileSystemEntryPath = directoryPathWithoutSuffix.EndsWith("\\", StringComparison.Ordinal) ?
                                              $"{directoryPathWithoutSuffix}{fileSystemEntryName}" :
                                              $"{directoryPathWithoutSuffix}\\{fileSystemEntryName}";

                    if ((findData.dwFileAttributes & (uint) FileAttributes.Directory) != 0)
                    {
                        if (fileSystemEntryName != "." && fileSystemEntryName != "..")
                        {
                            if (!RecurseFiles(fileSystemEntryPath, operationOnFiles, operationOnDirectories))
                            {
                                return false;
                            }
                        }
                    }
                    else
                    {
                        if (!operationOnFiles(fileSystemEntryPath))
                        {
                            return false;
                        }
                    }
                } while (hasNextFileSystemEntry = FindNextFile(findHandle, out findData));

                if (!hasNextFileSystemEntry)
                {
                    var errorCode = Marshal.GetLastWin32Error();

                    if (errorCode != 0 && errorCode != 18) // ERROR_NO_MORE_FILES = 18
                    {
                        throw new TransactionException(
                            $"Error while enumerating '{directoryPath}' (Transaction '{Name}'). See inner exception for details.",
                            GetLastException(errorCode));
                    }
                }
            }

            return operationOnDirectories(directoryPathWithoutSuffix);
        }

        /// <summary>
        ///     Throws a transaction exception for a failed transacted delete operation based on the last Win32 error code.
        /// </summary>
        /// <param name="fileSystemEntryKind">The kind of file system entry being deleted (for example, <c>"file"</c> or <c>"directory"</c>).</param>
        /// <param name="fileSystemEntryPath">The path of the file system entry that failed to delete.</param>
        /// <exception cref="TransactionalConflictException">If the last Win32 error code is <c>ERROR_TRANSACTIONAL_CONFLICT</c>.</exception>
        /// <exception cref="TransactionException">For all other Win32 error codes.</exception>
        private void ThrowOnDeleteFailure(string fileSystemEntryKind, string fileSystemEntryPath)
        {
            var errorCode = Marshal.GetLastWin32Error();
            var baseMessage = $"Unable to delete {fileSystemEntryKind} '{fileSystemEntryPath}' (Transaction '{Name}'). ";

            if (errorCode == ERROR_TRANSACTIONAL_CONFLICT)
            {
                throw new TransactionalConflictException(
                    baseMessage +
                    "You will get this error if you are accessing the transacted path from a non-transacted API before the transaction has committed.");
            }

            throw new TransactionException(
                baseMessage + "See inner exception for details.",
                GetLastException(errorCode));
        }

        /// <summary>
        ///     Creates an <see cref="Exception" /> from the last Win32 error code on the current thread.
        /// </summary>
        /// <returns>The exception corresponding to <see cref="Marshal.GetLastWin32Error" />.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static Exception GetLastException()
        {
            return GetLastException(Marshal.GetLastWin32Error());
        }

        /// <summary>
        ///     Creates an <see cref="Exception" /> for the specified Win32 error code.
        /// </summary>
        /// <param name="win32ErrorCode">The Win32 error code.</param>
        /// <returns>The exception corresponding to <paramref name="win32ErrorCode" />.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static Exception GetLastException(int win32ErrorCode)
        {
            return Marshal.GetExceptionForHR(HResultFromWin32(win32ErrorCode));
        }

        /// <summary>
        ///     Converts a Win32 error code into an <c>HRESULT</c> value.
        /// </summary>
        /// <param name="win32ErrorCode">The Win32 error code to convert.</param>
        /// <returns>The resulting <c>HRESULT</c> integer.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static int HResultFromWin32(int win32ErrorCode)
        {
            return (win32ErrorCode & unchecked((int) 0x80000000)) != 0 ?
                   win32ErrorCode :
                   unchecked((int) 0x80070000) | (win32ErrorCode & 0xFFFF);
        }

        #endregion

        #region Native Structures, Callbacks, and Enums

        /// <summary>
        ///     Attributes for security interop.
        /// </summary>
        /// <remarks>
        ///     REFERENCES:
        ///     -   <see href="https://learn.microsoft.com/en-us/windows/win32/api/wtypesbase/ns-wtypesbase-security_attributes" />
        /// </remarks>
        [StructLayout(LayoutKind.Sequential)]
        private struct SECURITY_ATTRIBUTES
        {
            public int nLength;
            public IntPtr lpSecurityDescriptor;
            public int bInheritHandle;
        }

        /// <summary>
        ///     Contains information about a file or directory found by <c>FindFirstFile</c>,
        ///     <c>FindFirstFileEx</c>, <c>FindNextFile</c>, or their transacted equivalents.
        /// </summary>
        /// <remarks>
        ///     The <see cref="StructLayoutAttribute.CharSet" /> must match the <see cref="CharSet" /> of the corresponding PInvoke signature.
        ///
        ///     REFERENCES:
        ///     -   <see href="https://learn.microsoft.com/en-us/windows/win32/api/minwinbase/ns-minwinbase-win32_find_dataw" />
        ///     -   <see href="https://learn.microsoft.com/en-us/windows/win32/api/minwinbase/ns-minwinbase-win32_find_dataa" />
        /// </remarks>
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Auto)]
        private readonly struct WIN32_FIND_DATA
        {
            public readonly uint dwFileAttributes;
            public readonly FILETIME ftCreationTime;
            public readonly FILETIME ftLastAccessTime;
            public readonly FILETIME ftLastWriteTime;
            public readonly uint nFileSizeHigh;
            public readonly uint nFileSizeLow;
            public readonly uint dwReserved0;
            public readonly uint dwReserved1;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)]
            public readonly string cFileName;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 14)]
            public readonly string cAlternateFileName;
        }

        [Serializable]
        private enum FINDEX_INFO_LEVELS
        {
            FindExInfoStandard = 0,
            FindExInfoBasic = 1,
            FindExInfoMaxInfoLevel = 2
        }

        [Serializable]
        private enum FINDEX_SEARCH_OPS
        {
            FindExSearchNameMatch = 0,
            FindExSearchLimitToDirectories = 1,
            FindExSearchLimitToDevices = 2,
            FindExSearchMaxSearchOp = 3
        }

        [Serializable]
        private enum NativeFileMode : uint
        {
            CREATE_NEW = 1,
            CREATE_ALWAYS = 2,
            OPEN_EXISTING = 3,
            OPEN_ALWAYS = 4,
            TRUNCATE_EXISTING = 5
        }

        [Flags]
        [Serializable]
        private enum NativeFileAccess : uint
        {
            GenericRead = 0x80000000,
            GenericWrite = 0x40000000
        }

        /// <summary>
        ///     The sharing mode of an object, which can be read, write, both, delete, all of these,
        ///     or none (refer to the following table).
        ///     If this parameter is zero and CreateFileTransacted succeeds,
        ///     the object cannot be shared and cannot be opened again until the handle is closed.
        ///     For more information, see the Remarks section of this topic.
        ///     You cannot request a sharing mode that conflicts with the access mode
        ///     that is specified in an open request that has an open handle,
        ///     because that would result in the following sharing violation: ERROR_SHARING_VIOLATION.
        ///     For more information, see Creating and Opening Files.
        /// </summary>
        [Flags]
        [Serializable]
        private enum NativeFileShare : uint
        {
            /// <summary>
            ///     Disables subsequent open operations on an object to request any type of access to that object.
            /// </summary>
            None = 0x00,

            /// <summary>
            ///     Enables subsequent open operations on an object to request read access.
            ///     Otherwise, other processes cannot open the object if they request read access.
            ///     If this flag is not specified, but the object has been opened for read access, the function fails.
            /// </summary>
            Read = 0x01,

            /// <summary>
            ///     Enables subsequent open operations on an object to request write access.
            ///     Otherwise, other processes cannot open the object if they request write access.
            ///     If this flag is not specified, but the object has been opened for write access or has a file mapping with write access, the function fails.
            /// </summary>
            Write = 0x02,

            /// <summary>
            ///     Enables subsequent open operations on an object to request delete access.
            ///     Otherwise, other processes cannot open the object if they request delete access.
            ///     If this flag is not specified, but the object has been opened for delete access, the function fails.
            /// </summary>
            Delete = 0x04
        }

        /// <summary>
        ///     This enumeration states options for moving a file.
        /// </summary>
        /// <remarks>
        ///     REFERENCES:
        ///     -   <see href="https://learn.microsoft.com/en-us/windows/win32/api/winbase/nf-winbase-movefiletransactedw" />
        ///     -   <see href="https://learn.microsoft.com/en-us/windows/win32/api/winbase/nf-winbase-movefiletransacteda" />
        /// </remarks>
        [Flags]
        [Serializable]
        private enum MoveFileFlags : uint
        {
            /// <summary>
            ///     If the file is to be moved to a different volume,
            ///     the function simulates the move by using the CopyFile and DeleteFile functions.
            ///     This value cannot be used with MOVEFILE_DELAY_UNTIL_REBOOT.
            /// </summary>
            CopyAllowed = 0x2,

            /// <summary>
            ///     Reserved for future use.
            /// </summary>
            CreateHardlink = 0x10,

            /// <summary>
            ///     The system does not move the file until the operating system is restarted.
            ///     The system moves the file immediately after AUTOCHK is executed, but before creating any paging files.
            ///     Consequently, this parameter enables the function to delete paging files from previous startups.
            ///     This value can only be used if the process is in the context of a user
            ///     who belongs to the administrators group or the LocalSystem account.
            ///     This value cannot be used with MOVEFILE_COPY_ALLOWED.
            ///     The write operation to the registry value as detailed in the Remarks section is what is transacted.
            ///     The file move is finished when the computer restarts, after the transaction is complete.
            /// </summary>
            DelayUntilReboot = 0x4,

            /// <summary>
            ///     If a file named lpNewFileName exists, the function replaces its contents with the contents of the lpExistingFileName file.
            ///     This value cannot be used if lpNewFileName or lpExistingFileName names a directory.
            /// </summary>
            ReplaceExisting = 0x1,

            /// <summary>
            ///     A call to MoveFileTransacted means that the move file operation is complete when the commit operation is completed.
            ///     This flag is unnecessary; there are no negative effects if this flag is specified, other than an operation slowdown.
            ///     The function does not return until the file has actually been moved on the disk.
            ///     Setting this value guarantees that a move performed as a copy and delete operation is flushed to disk before the function returns.
            ///     The flush occurs at the end of the copy operation.
            ///     This value has no effect if MOVEFILE_DELAY_UNTIL_REBOOT is set.
            /// </summary>
            WriteThrough = 0x8
        }

        private enum CopyProgressResult : uint
        {
            PROGRESS_CONTINUE = 0,
            PROGRESS_CANCEL = 1,
            PROGRESS_STOP = 2,
            PROGRESS_QUIET = 3
        }

        private enum CopyProgressCallbackReason : uint
        {
            CALLBACK_CHUNK_FINISHED = 0x00000000,
            CALLBACK_STREAM_SWITCH = 0x00000001
        }

        private delegate CopyProgressResult CopyProgressRoutine(
            long TotalFileSize,
            long TotalBytesTransferred,
            long StreamSize,
            long StreamBytesTransferred,
            uint dwStreamNumber,
            CopyProgressCallbackReason dwCallbackReason,
            SafeFileHandle hSourceFile,
            SafeFileHandle hDestinationFile,
            IntPtr lpData);

        #endregion

        #region Kernel Transaction Manager

        /// <summary>
        ///     Creates a new transaction object. Passing too long a description will cause problems. This behaviour is indeterminate right now.
        /// </summary>
        /// <param name="lpTransactionAttributes">
        ///     A pointer to a SECURITY_ATTRIBUTES structure that determines whether the returned handle
        ///     can be inherited by child processes. If this parameter is <c>NULL</c>, the handle cannot be inherited.
        ///     The lpSecurityDescriptor member of the structure specifies a security descriptor
        ///     for the new transaction. If lpTransactionAttributes is <c>NULL</c>, the object gets
        ///     a default security descriptor. The access control lists (ACL) in the default security descriptor
        ///     for a transaction come from the primary or impersonation token of the creator.
        /// </param>
        /// <param name="uow">Reserved. Must be <c>NULL</c> (<see cref="IntPtr.Zero" />).</param>
        /// <param name="createOptions">
        ///     Any optional transaction instructions.
        ///         TRANSACTION_DO_NOT_PROMOTE
        ///         →   The transaction cannot be distributed.
        /// </param>
        /// <param name="isolationLevel">Reserved; specify zero (0).</param>
        /// <param name="isolationFlags">Reserved; specify zero (0).</param>
        /// <param name="timeout">
        ///     The time, in milliseconds, when the transaction will be aborted if it has not already reached the prepared state.
        ///     Specify <c>0</c> (<c>NULL</c> in C headers) to provide an infinite timeout.
        /// </param>
        /// <param name="description">A user-readable description of the transaction.</param>
        /// <returns>
        ///     If the function succeeds, the return value is a handle to the transaction.
        ///     If the function fails, the return value is INVALID_HANDLE_VALUE.
        /// </returns>
        /// <remarks>
        ///     <c>ktmw32.h</c> defines only a single Unicode (<c>LPWSTR</c>) entry point with no ANSI (<c>A</c>) variant.
        ///
        ///     <code>
        ///         HANDLE WINAPI CreateTransaction(
        ///             __in_opt    LPSECURITY_ATTRIBUTES lpTransactionAttributes,
        ///             __in_opt    LPGUID UOW,
        ///             __in_opt    DWORD CreateOptions,
        ///             __reserved  DWORD IsolationLevel,
        ///             __reserved  DWORD IsolationFlags,
        ///             __in_opt    DWORD Timeout,
        ///             __in_opt    LPWSTR Description
        ///         );
        ///     </code>
        ///
        ///     REFERENCES:
        ///     -   <see href="https://learn.microsoft.com/en-us/windows/win32/api/ktmw32/nf-ktmw32-createtransaction" />
        /// </remarks>
        [DllImport("ktmw32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern IntPtr CreateTransaction(
            IntPtr lpTransactionAttributes,
            IntPtr uow,
            uint createOptions,
            uint isolationLevel,
            uint isolationFlags,
            uint timeout,
            string description);

        /// <summary>
        ///     Requests that the specified transaction be committed.
        /// </summary>
        /// <param name="transaction">
        ///     This handle must have been opened with the TRANSACTION_COMMIT access right.
        ///     For more information, see KTM Security and Access Rights.
        /// </param>
        /// <returns><see langword="true" /> if the function succeeds; otherwise, <see langword="false" />.</returns>
        /// <remarks>
        ///     You can commit any transaction handle that has been opened or created
        ///     using the TRANSACTION_COMMIT permission;
        ///     any application can commit a transaction, not just the creator.
        ///     This function can only be called if the transaction is still active,
        ///     not prepared, pre-prepared, or rolled back.
        ///
        ///     <code>
        ///         BOOL WINAPI CommitTransaction(
        ///             __in        HANDLE TransactionHandle
        ///         );
        ///     </code>
        ///
        ///     REFERENCES:
        ///     -   <see href="https://learn.microsoft.com/en-us/windows/win32/api/ktmw32/nf-ktmw32-committransaction" />
        /// </remarks>
        [DllImport("ktmw32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool CommitTransaction(SafeTransactionHandle transaction);

        /// <summary>
        ///     Requests that the specified transaction be rolled back. This function is synchronous.
        /// </summary>
        /// <param name="transaction">A handle to the transaction.</param>
        /// <returns><see langword="true" /> if the function succeeds; otherwise, <see langword="false" />.</returns>
        /// <remarks>
        ///     <code>
        ///         BOOL WINAPI RollbackTransaction(
        ///             __in        HANDLE TransactionHandle
        ///         );
        ///     </code>
        ///
        ///     REFERENCES:
        ///     -   <see href="https://learn.microsoft.com/en-us/windows/win32/api/ktmw32/nf-ktmw32-rollbacktransaction" />
        /// </remarks>
        [DllImport("ktmw32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool RollbackTransaction(SafeTransactionHandle transaction);

        #endregion

        #region *DirectoryTransacted[W]

        /// <summary>
        ///     Retrieves the full path and file name of the specified file as a transacted operation.
        /// </summary>
        /// <param name="lpFileName">
        ///     The name of the file. The file must reside on the local computer;
        ///     otherwise, the function fails and the last error code is set to
        ///     ERROR_TRANSACTIONS_UNSUPPORTED_REMOTE.
        /// </param>
        /// <param name="nBufferLength">The size of the buffer to receive the null-terminated string for the drive and path, in TCHARs.</param>
        /// <param name="lpBuffer">A pointer to a buffer that receives the null-terminated string for the drive and path.</param>
        /// <param name="lpFilePart">
        ///     A pointer to a buffer that receives the address (in lpBuffer) of the final file name component in the path.
        ///     Specify NULL if you do not need to receive this information.
        ///     If lpBuffer points to a directory and not a file, lpFilePart receives 0 (zero).
        /// </param>
        /// <param name="hTransaction">A handle to the transaction.</param>
        /// <returns>
        ///     If the function succeeds, the return value is the length, in <c>TCHAR</c>s,
        ///     of the string copied to <paramref name="lpBuffer" />, not including the terminating null character.
        ///     If <paramref name="lpBuffer" /> is too small, the return value is the required buffer size
        ///     including the terminating null character; otherwise, <c>0</c> on failure.
        /// </returns>
        /// <remarks>
        ///     GetFullPathNameTransacted merges the name of the current drive and directory
        ///     with a specified file name to determine the full path and file name of a specified file.
        ///     It also calculates the address of the file name portion of the full path and file name.
        ///     This function does not verify that the resulting path and file name are valid,
        ///     or that they refer to an existing file on the associated volume.
        ///
        ///     <code>
        ///         DWORD WINAPI GetFullPathNameTransactedW(
        ///             __in        LPCWSTR lpFileName,
        ///             __in        DWORD nBufferLength,
        ///             __out       LPWSTR lpBuffer,
        ///             __out_opt   LPWSTR *lpFilePart,
        ///             __in        HANDLE hTransaction
        ///         );
        ///
        ///         DWORD WINAPI GetFullPathNameTransacted(
        ///             __in        LPCTSTR lpFileName,
        ///             __in        DWORD nBufferLength,
        ///             __out       LPTSTR lpBuffer,
        ///             __out_opt   LPTSTR *lpFilePart,
        ///             __in        HANDLE hTransaction
        ///         );
        ///     </code>
        ///
        ///     REFERENCES:
        ///     -   <see href="https://learn.microsoft.com/en-us/windows/win32/api/winbase/nf-winbase-getfullpathnametransactedw" />
        ///     -   <see href="https://learn.microsoft.com/en-us/windows/win32/api/winbase/nf-winbase-getfullpathnametransacteda" />
        /// </remarks>
        [DllImport("kernel32.dll", EntryPoint = "GetFullPathNameTransactedW", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern int GetFullPathNameTransactedW(
            [In, MarshalAs(UnmanagedType.LPWStr)] string lpFileName,
            [In] int nBufferLength,
            [Out] char[] lpBuffer,
            [In, Out] ref IntPtr lpFilePart,
            [In] SafeTransactionHandle hTransaction);

        /// <summary>
        ///     Creates a new directory as a transacted operation, with the attributes of a specified template directory.
        ///     If the underlying file system supports security on files and directories,
        ///     the function applies a specified security descriptor to the new directory.
        ///     The new directory retains the other attributes of the specified template directory.
        /// </summary>
        /// <param name="lpTemplateDirectory">
        ///     The path of the directory to use as a template when creating the new directory.
        ///     This parameter can be NULL.
        /// </param>
        /// <param name="lpNewDirectory">The path of the directory to be created.</param>
        /// <param name="lpSecurityAttributes">A pointer to a SECURITY_ATTRIBUTES structure. The lpSecurityDescriptor member of the structure specifies a security descriptor for the new directory.</param>
        /// <param name="hTransaction">A handle to the transaction. This handle is returned by the CreateTransaction function.</param>
        /// <returns>
        ///     <see langword="true" /> if the call succeeds; otherwise, <see langword="false" />.
        ///     Call <see cref="GetLastException()" /> for error details.
        /// </returns>
        /// <remarks>
        ///     <code>
        ///         BOOL WINAPI CreateDirectoryTransactedW(
        ///             __in_opt    LPCWSTR lpTemplateDirectory,
        ///             __in        LPCWSTR lpNewDirectory,
        ///             __in_opt    LPSECURITY_ATTRIBUTES lpSecurityAttributes,
        ///             __in        HANDLE hTransaction
        ///         );
        ///
        ///         BOOL WINAPI CreateDirectoryTransacted(
        ///             __in_opt    LPCTSTR lpTemplateDirectory,
        ///             __in        LPCTSTR lpNewDirectory,
        ///             __in_opt    LPSECURITY_ATTRIBUTES lpSecurityAttributes,
        ///             __in        HANDLE hTransaction
        ///         );
        ///     </code>
        ///
        ///     REFERENCES:
        ///     -   <see href="https://learn.microsoft.com/en-us/windows/win32/api/winbase/nf-winbase-createdirectorytransactedw" />
        ///     -   <see href="https://learn.microsoft.com/en-us/windows/win32/api/winbase/nf-winbase-createdirectorytransacteda" />
        /// </remarks>
        [DllImport("kernel32.dll", EntryPoint = "CreateDirectoryTransactedW", CharSet = CharSet.Unicode, SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool CreateDirectoryTransactedW(
            [In, MarshalAs(UnmanagedType.LPWStr)] string lpTemplateDirectory,
            [In, MarshalAs(UnmanagedType.LPWStr)] string lpNewDirectory,
            [In] IntPtr lpSecurityAttributes,
            [In] SafeTransactionHandle hTransaction);

        /// <summary>
        ///     Deletes an existing empty directory as a transacted operation.
        /// </summary>
        /// <param name="lpPathName">
        ///     The path of the directory to be removed.
        ///     The path must specify an empty directory,
        ///     and the calling process must have delete access to the directory.
        /// </param>
        /// <param name="hTransaction">A handle to the transaction. This handle is returned by the CreateTransaction function.</param>
        /// <returns>
        ///     <see langword="true" /> if the call succeeds; otherwise, <see langword="false" />.
        ///     Call <see cref="GetLastException()" /> for error details.
        /// </returns>
        /// <remarks>
        ///     <code>
        ///         BOOL WINAPI RemoveDirectoryTransactedW(
        ///             __in        LPCWSTR lpPathName,
        ///             __in        HANDLE hTransaction
        ///         );
        ///
        ///         BOOL WINAPI RemoveDirectoryTransacted(
        ///             __in        LPCTSTR lpPathName,
        ///             __in        HANDLE hTransaction
        ///         );
        ///     </code>
        ///
        ///     REFERENCES:
        ///     -   <see href="https://learn.microsoft.com/en-us/windows/win32/api/winbase/nf-winbase-removedirectorytransactedw" />
        ///     -   <see href="https://learn.microsoft.com/en-us/windows/win32/api/winbase/nf-winbase-removedirectorytransacteda" />
        /// </remarks>
        [DllImport("kernel32.dll", EntryPoint = "RemoveDirectoryTransactedW", CharSet = CharSet.Unicode, SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool RemoveDirectoryTransactedW(
            [In, MarshalAs(UnmanagedType.LPWStr)] string lpPathName,
            [In] SafeTransactionHandle hTransaction);

        #endregion

        #region *FileTransacted[W]

        /// <summary>
        ///     Begins a transacted search matching <paramref name="path" /> for files or directories.
        /// </summary>
        /// <param name="path">The file or directory path, or wildcard pattern, to search for.</param>
        /// <param name="directory">
        ///     <see langword="true" /> to limit search results to directories; <see langword="false" /> for standard name matching (files and directories).
        /// </param>
        /// <returns>A <see cref="SafeFindHandle" /> for the search operation.</returns>
        /// <remarks>
        ///     Obsolete: on Win32, <see cref="FINDEX_SEARCH_OPS.FindExSearchLimitToDirectories" /> is advisory
        ///     rather than strictly enforced on all file systems,
        ///     and discarding <see cref="WIN32_FIND_DATA" /> prevents distinguishing files from directories.
        ///     Use <see cref="FindFirstFileTransacted(string, out WIN32_FIND_DATA)" />
        ///     and inspect <see cref="WIN32_FIND_DATA.dwFileAttributes" /> for <see cref="FileAttributes.Directory" /> instead.
        /// </remarks>
        [Obsolete("Use FindFirstFileTransacted(string, out WIN32_FIND_DATA) and inspect WIN32_FIND_DATA.dwFileAttributes for FileAttributes.Directory instead.")]
        private SafeFindHandle FindFirstFileTransacted(string path, bool directory)
        {
            return FindFirstFileTransactedW(path,
                                            FINDEX_INFO_LEVELS.FindExInfoStandard,
                                            out _,
                                            directory ? FINDEX_SEARCH_OPS.FindExSearchLimitToDirectories :
                                                        FINDEX_SEARCH_OPS.FindExSearchNameMatch,
                                            IntPtr.Zero,
                                            0,
                                            _transactionHandle);
        }

        /// <summary>
        ///     Begins a transacted search matching <paramref name="lpFileName" /> for files or directories and retrieves metadata for the first match.
        /// </summary>
        /// <param name="lpFileName">The file or directory path, or wildcard pattern, to search for.</param>
        /// <param name="lpFindFileData">Receives <see cref="WIN32_FIND_DATA" /> for the first matching file system entry.</param>
        /// <returns>A <see cref="SafeFindHandle" /> for the search operation.</returns>
        private SafeFindHandle FindFirstFileTransacted(
            string lpFileName,
            out WIN32_FIND_DATA lpFindFileData)
        {
            return FindFirstFileTransactedW(lpFileName,
                                            FINDEX_INFO_LEVELS.FindExInfoStandard,
                                            out lpFindFileData,
                                            FINDEX_SEARCH_OPS.FindExSearchNameMatch,
                                            IntPtr.Zero,
                                            0,
                                            _transactionHandle);
        }

        /// <summary>
        ///     Searches a directory for a file or subdirectory with a name that matches a specific name as a transacted operation.
        ///     This function is the transacted form of the FindFirstFileEx function.
        /// </summary>
        /// <param name="lpFileName">The directory or path, and the file name (which can include wildcard characters).</param>
        /// <param name="fInfoLevelId">The information level of the returned data, specified via <see cref="FINDEX_INFO_LEVELS" />.</param>
        /// <param name="lpFindFileData">A <see cref="WIN32_FIND_DATA" /> structure that receives information about the found file or directory.</param>
        /// <param name="fSearchOp">The type of filtering to perform that is different from wildcard matching.</param>
        /// <param name="lpSearchFilter">
        ///     A pointer to the search criteria if the specified fSearchOp needs structured search information.
        ///     At this time, none of the supported fSearchOp values require extended search information. Therefore, this pointer must be NULL.
        /// </param>
        /// <param name="dwAdditionalFlags">
        ///     Specifies additional flags that control the search.
        ///         FIND_FIRST_EX_CASE_SENSITIVE = 0x1
        ///         →   Searches are case-sensitive.
        /// </param>
        /// <param name="hTransaction">A handle to the transaction.</param>
        /// <returns>
        ///     If the function succeeds, a search handle used in subsequent calls to <c>FindNextFileW</c> or <c>FindClose</c>;
        ///     otherwise, <c>INVALID_HANDLE_VALUE</c>.
        /// </returns>
        /// <remarks>
        ///     <code>
        ///         HANDLE WINAPI FindFirstFileTransactedW(
        ///             __in        LPCWSTR lpFileName,
        ///             __in        FINDEX_INFO_LEVELS fInfoLevelId,
        ///             __out       LPVOID lpFindFileData,
        ///             __in        FINDEX_SEARCH_OPS fSearchOp,
        ///             __reserved  LPVOID lpSearchFilter,
        ///             __in        DWORD dwAdditionalFlags,
        ///             __in        HANDLE hTransaction
        ///         );
        ///
        ///         HANDLE WINAPI FindFirstFileTransacted(
        ///             __in        LPCTSTR lpFileName,
        ///             __in        FINDEX_INFO_LEVELS fInfoLevelId,
        ///             __out       LPVOID lpFindFileData,
        ///             __in        FINDEX_SEARCH_OPS fSearchOp,
        ///             __reserved  LPVOID lpSearchFilter,
        ///             __in        DWORD dwAdditionalFlags,
        ///             __in        HANDLE hTransaction
        ///         );
        ///     </code>
        ///
        ///     REFERENCES:
        ///     -   <see href="https://learn.microsoft.com/en-us/windows/win32/api/winbase/nf-winbase-findfirstfiletransactedw" />
        ///     -   <see href="https://learn.microsoft.com/en-us/windows/win32/api/winbase/nf-winbase-findfirstfiletransacteda" />
        /// </remarks>
        [DllImport("kernel32.dll", EntryPoint = "FindFirstFileTransactedW", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern SafeFindHandle FindFirstFileTransactedW(
            [In, MarshalAs(UnmanagedType.LPWStr)] string lpFileName,
            [In] FINDEX_INFO_LEVELS fInfoLevelId,
            [Out] out WIN32_FIND_DATA lpFindFileData,
            [In] FINDEX_SEARCH_OPS fSearchOp,
            [In] IntPtr lpSearchFilter,
            [In] uint dwAdditionalFlags,
            [In] SafeTransactionHandle hTransaction);

        /// <summary>
        ///     Continues a file search started by <c>FindFirstFileTransactedW</c>, <c>FindFirstFileW</c>, or <c>FindFirstFileExW</c>.
        /// </summary>
        /// <param name="hFindFile">The search handle returned by a previous call to <c>FindFirstFileTransactedW</c> or <c>FindFirstFileExW</c>.</param>
        /// <param name="lpFindFileData">
        ///     A <see cref="WIN32_FIND_DATA" /> structure that receives information about the found file or directory.
        /// </param>
        /// <returns><see langword="true" /> if a matching file or directory is found; otherwise, <see langword="false" />.</returns>
        /// <remarks>
        ///     <code>
        ///         BOOL WINAPI FindNextFileW(
        ///             __in        HANDLE hFindFile,
        ///             __out       LPWIN32_FIND_DATAW lpFindFileData
        ///         );
        ///
        ///         BOOL WINAPI FindNextFile(
        ///             __in        HANDLE hFindFile,
        ///             __out       LPWIN32_FIND_DATA lpFindFileData
        ///         );
        ///     </code>
        ///
        ///     REFERENCES:
        ///     -   <see href="https://learn.microsoft.com/en-us/windows/win32/api/fileapi/nf-fileapi-findnextfilew" />
        ///     -   <see href="https://learn.microsoft.com/en-us/windows/win32/api/fileapi/nf-fileapi-findnextfilea" />
        /// </remarks>
        [DllImport("kernel32.dll", EntryPoint = "FindNextFile", CharSet = CharSet.Auto, SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool FindNextFile(
            [In] SafeFindHandle hFindFile,
            [Out] out WIN32_FIND_DATA lpFindFileData);

        /// <summary>
        ///     Establishes a hard link between an existing file and a new file as a transacted operation.
        /// </summary>
        /// <param name="lpFileName">The name of the new file to create as a hard link.</param>
        /// <param name="lpExistingFileName">The name of the existing file.</param>
        /// <param name="lpSecurityAttributes">
        ///     A pointer to a <see cref="SECURITY_ATTRIBUTES" /> structure, or <see cref="IntPtr.Zero" /> for default security attributes.
        /// </param>
        /// <param name="hTransaction">A handle to the transaction.</param>
        /// <returns><see langword="true" /> if the function succeeds; otherwise, <see langword="false" />.</returns>
        /// <remarks>
        ///     <code>
        ///         BOOL WINAPI CreateHardLinkTransactedW(
        ///             __in        LPCWSTR lpFileName,
        ///             __in        LPCWSTR lpExistingFileName,
        ///             __reserved  LPSECURITY_ATTRIBUTES lpSecurityAttributes,
        ///             __in        HANDLE hTransaction
        ///         );
        ///
        ///         BOOL WINAPI CreateHardLinkTransacted(
        ///             __in        LPCTSTR lpFileName,
        ///             __in        LPCTSTR lpExistingFileName,
        ///             __reserved  LPSECURITY_ATTRIBUTES lpSecurityAttributes,
        ///             __in        HANDLE hTransaction
        ///         );
        ///     </code>
        ///
        ///     REFERENCES:
        ///     -   <see href="https://learn.microsoft.com/en-us/windows/win32/api/winbase/nf-winbase-createhardlinktransactedw" />
        ///     -   <see href="https://learn.microsoft.com/en-us/windows/win32/api/winbase/nf-winbase-createhardlinktransacteda" />
        /// </remarks>
        [DllImport("kernel32.dll", EntryPoint = "CreateHardLinkTransacted", CharSet = CharSet.Unicode, SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool CreateHardLinkTransacted(
            [In, MarshalAs(UnmanagedType.LPWStr)] string lpFileName,
            [In, MarshalAs(UnmanagedType.LPWStr)] string lpExistingFileName,
            [In] IntPtr lpSecurityAttributes,
            [In] SafeTransactionHandle hTransaction);

        /// <summary>
        ///     Creates or opens a file, directory, or other file system object as a transacted operation.
        /// </summary>
        /// <param name="lpFileName">The name of the file or device to be created or opened.</param>
        /// <param name="dwDesiredAccess">The requested access to the file or device.</param>
        /// <param name="dwShareMode">The requested sharing mode of the file or device.</param>
        /// <param name="lpSecurityAttributes">
        ///     A pointer to a <see cref="SECURITY_ATTRIBUTES" /> structure, or <see cref="IntPtr.Zero" /> for default attributes.
        /// </param>
        /// <param name="dwCreationDisposition">An action to take on a file or device that exists or does not exist.</param>
        /// <param name="dwFlagsAndAttributes">The file or device attributes and flags.</param>
        /// <param name="hTemplateFile">A valid handle to a template file with <c>GENERIC_READ</c> access, or <see cref="IntPtr.Zero" />.</param>
        /// <param name="hTransaction">A handle to the transaction.</param>
        /// <param name="pusMiniVersion">The miniversion to open, or <see cref="IntPtr.Zero" />.</param>
        /// <param name="pExtendedParameter">Reserved; set to <see cref="IntPtr.Zero" />.</param>
        /// <returns>
        ///     If the function succeeds, a handle for the opened or created object;
        ///     otherwise, <c>INVALID_HANDLE_VALUE</c>.
        /// </returns>
        /// <remarks>
        ///     <code>
        ///         HANDLE WINAPI CreateFileTransactedW(
        ///             __in        LPCWSTR lpFileName,
        ///             __in        DWORD dwDesiredAccess,
        ///             __in        DWORD dwShareMode,
        ///             __in_opt    LPSECURITY_ATTRIBUTES lpSecurityAttributes,
        ///             __in        DWORD dwCreationDisposition,
        ///             __in        DWORD dwFlagsAndAttributes,
        ///             __in_opt    HANDLE hTemplateFile,
        ///             __in        HANDLE hTransaction,
        ///             __in_opt    PUSHORT pusMiniVersion,
        ///             __reserved  PVOID pExtendedParameter
        ///         );
        ///
        ///         HANDLE WINAPI CreateFileTransacted(
        ///             __in        LPCTSTR lpFileName,
        ///             __in        DWORD dwDesiredAccess,
        ///             __in        DWORD dwShareMode,
        ///             __in_opt    LPSECURITY_ATTRIBUTES lpSecurityAttributes,
        ///             __in        DWORD dwCreationDisposition,
        ///             __in        DWORD dwFlagsAndAttributes,
        ///             __in_opt    HANDLE hTemplateFile,
        ///             __in        HANDLE hTransaction,
        ///             __in_opt    PUSHORT pusMiniVersion,
        ///             __reserved  PVOID pExtendedParameter
        ///         );
        ///     </code>
        ///
        ///     REFERENCES:
        ///     -   <see href="https://learn.microsoft.com/en-us/windows/win32/api/winbase/nf-winbase-createfiletransactedw" />
        ///     -   <see href="https://learn.microsoft.com/en-us/windows/win32/api/winbase/nf-winbase-createfiletransacteda" />
        /// </remarks>
        [DllImport("kernel32.dll", EntryPoint = "CreateFileTransactedW", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern SafeFileHandle CreateFileTransactedW(
            [In, MarshalAs(UnmanagedType.LPWStr)] string lpFileName,
            [In] NativeFileAccess dwDesiredAccess,
            [In] NativeFileShare dwShareMode,
            [In] IntPtr lpSecurityAttributes,
            [In] NativeFileMode dwCreationDisposition,
            [In] uint dwFlagsAndAttributes,
            [In] IntPtr hTemplateFile,
            [In] SafeTransactionHandle hTransaction,
            [In] IntPtr pusMiniVersion,
            [In] IntPtr pExtendedParameter);

        /// <summary>
        ///     Moves an existing file or directory (including its children) as a transacted operation.
        /// </summary>
        /// <param name="lpExistingFileName">The current name of the file or directory on the local computer.</param>
        /// <param name="lpNewFileName">
        ///     The new name for the file or directory. When moving a file, this can be on a different file system or volume.
        /// </param>
        /// <param name="lpProgressRoutine">
        ///     A pointer to a <see cref="CopyProgressRoutine" /> callback function, or <see cref="IntPtr.Zero" />.
        /// </param>
        /// <param name="lpData">An application-specific argument passed to <paramref name="lpProgressRoutine" />, or <see cref="IntPtr.Zero" />.</param>
        /// <param name="dwFlags">Options that control how the move is performed, specified via <see cref="MoveFileFlags" />.</param>
        /// <param name="hTransaction">A handle to the transaction.</param>
        /// <returns><see langword="true" /> if the function succeeds; otherwise, <see langword="false" />.</returns>
        /// <remarks>
        ///     <code>
        ///         BOOL WINAPI MoveFileTransactedW(
        ///             __in        LPCWSTR lpExistingFileName,
        ///             __in_opt    LPCWSTR lpNewFileName,
        ///             __in_opt    LPPROGRESS_ROUTINE lpProgressRoutine,
        ///             __in_opt    LPVOID lpData,
        ///             __in        DWORD dwFlags,
        ///             __in        HANDLE hTransaction
        ///         );
        ///
        ///         BOOL WINAPI MoveFileTransacted(
        ///             __in        LPCTSTR lpExistingFileName,
        ///             __in_opt    LPCTSTR lpNewFileName,
        ///             __in_opt    LPPROGRESS_ROUTINE lpProgressRoutine,
        ///             __in_opt    LPVOID lpData,
        ///             __in        DWORD dwFlags,
        ///             __in        HANDLE hTransaction
        ///         );
        ///     </code>
        ///
        ///     REFERENCES:
        ///     -   <see href="https://learn.microsoft.com/en-us/windows/win32/api/winbase/nf-winbase-movefiletransactedw" />
        ///     -   <see href="https://learn.microsoft.com/en-us/windows/win32/api/winbase/nf-winbase-movefiletransacteda" />
        /// </remarks>
        [DllImport("kernel32.dll", EntryPoint = "MoveFileTransacted", CharSet = CharSet.Auto, SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool MoveFileTransacted(
            [In, MarshalAs(UnmanagedType.LPWStr)] string lpExistingFileName,
            [In, MarshalAs(UnmanagedType.LPWStr)] string lpNewFileName,
            [In] IntPtr lpProgressRoutine,
            [In] IntPtr lpData,
            [In] MoveFileFlags dwFlags,
            [In] SafeTransactionHandle hTransaction);

        /// <summary>
        ///     Deletes an existing file as a transacted operation.
        /// </summary>
        /// <param name="lpFileName">The name of the file to be deleted.</param>
        /// <param name="hTransaction">A handle to the transaction.</param>
        /// <returns><see langword="true" /> if the function succeeds; otherwise, <see langword="false" />.</returns>
        /// <remarks>
        ///     <code>
        ///         BOOL WINAPI DeleteFileTransactedW(
        ///             __in        LPCWSTR lpFileName,
        ///             __in        HANDLE hTransaction
        ///         );
        ///
        ///         BOOL WINAPI DeleteFileTransacted(
        ///             __in        LPCTSTR lpFileName,
        ///             __in        HANDLE hTransaction
        ///         );
        ///     </code>
        ///
        ///     REFERENCES:
        ///     -   <see href="https://learn.microsoft.com/en-us/windows/win32/api/winbase/nf-winbase-deletefiletransactedw" />
        ///     -   <see href="https://learn.microsoft.com/en-us/windows/win32/api/winbase/nf-winbase-deletefiletransacteda" />
        /// </remarks>
        [DllImport("kernel32.dll", EntryPoint = "DeleteFileTransactedW", CharSet = CharSet.Unicode, SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool DeleteFileTransactedW(
            [In, MarshalAs(UnmanagedType.LPWStr)] string lpFileName,
            [In] SafeTransactionHandle hTransaction);

        #endregion

        #endregion
    }
}
