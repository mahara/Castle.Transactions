#region License
// Copyright (c) 2004-2026 Castle Project - https://www.castleproject.org/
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
using System.Text;

using Castle.Services.Transaction.Utilities;

namespace Castle.Services.Transaction.IO
{
    /// <summary>
    ///     Path helper built on top of <see cref="System.IO.Path" /> and <see cref="PathInfo" />.
    ///     This class handles these types of paths:
    ///     <list>
    ///         <item>UNC network paths: \\server\directory</item>
    ///         <item>UNC-specified network paths: \\?\UNC\server\directory</item>
    ///         <item>IPv4 network paths: \\192.168.3.22\directory</item>
    ///         <item>Rooted paths: /dev/cdrom0</item>
    ///         <item>Rooted paths: C:\directory</item>
    ///         <item>UNC-rooted paths: \\?\C:\directory\file</item>
    ///         <item>Fully expanded IPv6 paths</item>
    ///     </list>
    /// </summary>
    public static class Path
    {
        // Can of worms shut!

        //  TODO:   2001:0db8::1428:57ab and 2001:0db8:0:0::1428:57ab are not matched!
        //          IPv6: Thanks to
        //          https://learn.microsoft.com/en-us/archive/blogs/mpoulson/regular-expressions-and-ip-addresses-ipv4-and-ipv6
        //          http://blogs.msdn.com/mpoulson/archive/2005/01/10/350037.aspx

        public static readonly char DirectorySeparatorChar = System.IO.Path.DirectorySeparatorChar;
        public static readonly char AltDirectorySeparatorChar = System.IO.Path.AltDirectorySeparatorChar;
        public static readonly char[] DirectorySeparatorChars = [DirectorySeparatorChar, AltDirectorySeparatorChar];
        public static readonly char[] WhitespaceChars = [' '];

        private static readonly List<char> _invalidPathChars = [.. GetInvalidPathChars()];

        static Path()
        {
            //_reserved = new List<string>("CON|PRN|AUX|NUL|COM1|COM2|COM3|COM4|COM5|COM6|COM7|COM8|COM9|LPT1|LPT2|LPT3|LPT4|LPT5|LPT6|LPT7|LPT8|LPT9".Split('|'));
        }

        /// <summary>
        ///     Gets the full path for a given path, normalizing <c>\\?\UNC\</c>, <c>\\?\</c>, <c>\\.\</c>, and <c>file:///</c> inputs.
        /// </summary>
        /// <param name="path">The path or <c>file:///</c> URI to resolve.</param>
        /// <returns>The full path of the given path.</returns>
        /// <exception cref="ArgumentNullException">If <paramref name="path" /> is <see langword="null" />.</exception>
        public static string GetFullPath(string path)
        {
#if NET8_0_OR_GREATER
            ArgumentNullException.ThrowIfNull(path);
#else
            if (path is null)
            {
                throw new ArgumentNullException(nameof(path));
            }
#endif

            if (path.StartsWith(@"\\?\UNC\", StringComparison.OrdinalIgnoreCase))
            {
                return System.IO.Path.GetFullPath(@"\\" + path[8..]);
            }

            if (path.StartsWith(@"\\?\", StringComparison.Ordinal) ||
                path.StartsWith(@"\\.\", StringComparison.Ordinal))
            {
                return System.IO.Path.GetFullPath(path[4..]);
            }

            if (path.StartsWith(@"file:///", StringComparison.OrdinalIgnoreCase))
            {
                return new Uri(path).LocalPath;
            }

            return System.IO.Path.GetFullPath(path);
        }

        /// <summary>
        ///     Gets a full path formatted with Windows extended-length prefixing (<c>\\?\</c> or <c>\\?\UNC\</c>).
        /// </summary>
        /// <param name="path">The path to normalize and resolve.</param>
        /// <returns>The normalized path with extended-length prefixing applied.</returns>
        /// <exception cref="ArgumentNullException">If <paramref name="path" /> is <see langword="null" />.</exception>
        /// <remarks>
        ///     Preserves existing <c>\\?\UNC\</c> and <c>\\?\</c> prefixes, keeps a trailing backslash on drive roots
        ///     such as <c>C:\</c> (<c>\\?\C:\</c>), trims trailing slashes on non-root paths, and converts UNC paths
        ///     (<c>\\server\share</c>) to <c>\\?\UNC\server\share</c>.
        /// </remarks>
        public static string GetFullPathExtended(string path)
        {
#if NET8_0_OR_GREATER
            ArgumentNullException.ThrowIfNull(path);
#else
            if (path is null)
            {
                throw new ArgumentNullException(nameof(path));
            }
#endif

            var fullPath = GetFullPath(path);

            if (fullPath.StartsWith(@"\\?\UNC\", StringComparison.OrdinalIgnoreCase) ||
                fullPath.StartsWith(@"\\?\", StringComparison.Ordinal))
            {
                return fullPath;
            }

            // Drive root (e.g. "C:\"): keep trailing slash so "\\?\C:\" stays a valid drive root.
            if (fullPath.Length == 3 &&
                char.IsLetter(fullPath[0]) &&
                fullPath[1] == ':' &&
                (fullPath[2] == '\\' || fullPath[2] == '/'))
            {
                return @"\\?\" + fullPath[..2] + "\\";
            }

            var trimmedFullPath = fullPath.TrimEnd('\\', '/');

            if (trimmedFullPath.StartsWith(@"\\", StringComparison.Ordinal))
            {
                return @"\\?\UNC\" + trimmedFullPath[2..];
            }

            return @"\\?\" + trimmedFullPath;
        }

        /// <summary>
        ///     Normalize all the directory separator chars.
        ///     Also removes empty spaces at the beginning and the end of the path.
        /// </summary>
        /// <param name="pathWithAlternatingChars">The path string with mixed separators or leading/trailing spaces.</param>
        /// <returns>
        ///     The directory path with all occurrences of the alternating chars
        ///     replaced with <see cref="DirectorySeparatorChar" />.
        /// </returns>
        /// <exception cref="ArgumentException">If <paramref name="pathWithAlternatingChars" /> is <see langword="null" /> or empty.</exception>
        public static string NormalizeDirectorySeparatorChars(string pathWithAlternatingChars)
        {
            if (pathWithAlternatingChars.IsNullOrEmpty())
            {
                throw new ArgumentException($"'{nameof(pathWithAlternatingChars)}' cannot be null or empty.", nameof(pathWithAlternatingChars));
            }

            var sb = new StringBuilder();

            for (var i = 0; i < pathWithAlternatingChars.Length; i++)
            {
                if (pathWithAlternatingChars[i] is '\\' or '/')
                {
                    sb.Append(DirectorySeparatorChar);
                }
                else
                {
                    sb.Append(pathWithAlternatingChars[i]);
                }
            }

            return sb.ToString().Trim(WhitespaceChars);
        }

        /// <summary>
        ///     Trims trailing characters in <see cref="DirectorySeparatorChars" /> from <paramref name="path" />.
        /// </summary>
        /// <param name="path">The path to trim.</param>
        /// <returns>The trimmed path string.</returns>
        /// <exception cref="ArgumentNullException">If <paramref name="path" /> is <see langword="null" />.</exception>
        /// <remarks>
        ///     Delegates directly to <see cref="string.TrimEnd(char[])" /> with <see cref="DirectorySeparatorChars" />,
        ///     which also trims trailing separators on root paths rather than preserving root separators
        ///     like modern <c>System.IO.Path.TrimEndingDirectorySeparator</c>.
        /// </remarks>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static string TrimEndingDirectorySeparator(string path)
        {
#if NET8_0_OR_GREATER
            ArgumentNullException.ThrowIfNull(path);
#else
            if (path is null)
            {
                throw new ArgumentNullException(nameof(path));
            }
#endif

            return path.TrimEnd(DirectorySeparatorChars);
        }

        /// <summary>
        ///     Gets path info (drive and non-root path).
        /// </summary>
        /// <param name="path">The path to get the path info from.</param>
        /// <returns>The path info.</returns>
        /// <exception cref="ArgumentNullException">If <paramref name="path" /> is <see langword="null" />.</exception>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static PathInfo GetPathInfo(string path)
        {
            return PathInfo.Parse(path);
        }

        /// <summary>
        ///     Returns whether the path is rooted.
        /// </summary>
        /// <param name="path">Gets whether the path is rooted or relative.</param>
        /// <returns>Whether the path is rooted or not.</returns>
        /// <exception cref="ArgumentNullException">If <paramref name="path" /> is <see langword="null" />.</exception>
        public static bool IsRooted(string path)
        {
#if NET8_0_OR_GREATER
            ArgumentNullException.ThrowIfNull(path);
#else
            if (path is null)
            {
                throw new ArgumentNullException(nameof(path));
            }
#endif

            if (path == string.Empty)
            {
                return false;
            }

            return PathInfo.Parse(path).IsRooted;
        }

        /// <summary>
        ///     Gets the path root, i.e. <c>\\?\C:\</c> if the passed argument is <c>\\?\C:\a\b\c.abc</c>.
        /// </summary>
        /// <param name="path">The path to get the root for.</param>
        /// <returns>The root of the path.</returns>
        /// <exception cref="ArgumentException">
        ///     If <paramref name="path" /> is <see langword="null" />, empty, or contains invalid path characters.
        /// </exception>
        public static string GetPathRoot(string path)
        {
            if (path.IsNullOrEmpty())
            {
                throw new ArgumentException($"'{nameof(path)}' cannot be null or empty.", nameof(path));
            }

            if (ContainsInvalidPathChars(path))
            {
                throw new ArgumentException("Path contains invalid characters.", nameof(path));
            }

            return PathInfo.Parse(path).Root;
        }

        /// <summary>
        ///     Gets a path without root.
        /// </summary>
        /// <param name="path">The path to strip the root from.</param>
        /// <returns>The path without root, or <see cref="string.Empty" /> if <paramref name="path" /> is empty.</returns>
        /// <exception cref="ArgumentNullException">If <paramref name="path" /> is <see langword="null" />.</exception>
        /// <exception cref="ArgumentException">If <paramref name="path" /> contains invalid path characters.</exception>
        public static string GetPathWithoutRoot(string path)
        {
#if NET8_0_OR_GREATER
            ArgumentNullException.ThrowIfNull(path);
#else
            if (path is null)
            {
                throw new ArgumentNullException(nameof(path));
            }
#endif

            if (path == string.Empty)
            {
                return string.Empty;
            }

            return path[GetPathRoot(path).Length..];
        }

        /// <summary>
        ///     Removes the last segment, whether a directory/file, off the path.
        /// </summary>
        /// <param name="path">The path to trim the last segment from.</param>
        /// <returns>The path with the final segment removed.</returns>
        /// <exception cref="ArgumentException">
        ///     If <paramref name="path" /> is <see langword="null" />, empty, or contains no path separator character.
        /// </exception>
        /// <remarks>
        ///     For a path "/a/b/c" would return "/a/b" or
        ///     for "\\?\C:\directoryA\directory\B\C\d.txt" would return "\\?\C:\directoryA\directory\B\C".
        /// </remarks>
        public static string GetPathWithoutLastSegment(string path)
        {
            if (path.IsNullOrEmpty())
            {
                throw new ArgumentException($"'{nameof(path)}' cannot be null or empty.", nameof(path));
            }

            var separatorChars = new List<char>(DirectorySeparatorChars);

            var endsWithSlash = false;
            var secondLastIndex = -1;
            var lastIndex = -1;
            var lastSeparatorChar = separatorChars[0];

            for (var i = 0; i < path.Length; i++)
            {
                if (i == path.Length - 1 && separatorChars.Contains(path[i]))
                {
                    endsWithSlash = true;
                }

                if (!separatorChars.Contains(path[i]))
                {
                    continue;
                }

                secondLastIndex = lastIndex;
                lastIndex = i;
                lastSeparatorChar = path[i];
            }

            if (lastIndex < 0)
            {
                throw new ArgumentException($"Unable to find a path separator character in the path '{path}'.", nameof(path));
            }

            if (endsWithSlash && secondLastIndex < 0)
            {
                return new string(lastSeparatorChar, 1);
            }

            var result = path[..(endsWithSlash ? secondLastIndex : lastIndex)];
            return result != string.Empty ? result : new string(lastSeparatorChar, 1);
        }

        /// <summary>
        ///     Gets the file name and extension of the specified path.
        /// </summary>
        /// <param name="path">The path to extract the file name from.</param>
        /// <returns>The file name portion of <paramref name="path" />, or <see cref="string.Empty" /> if ending in a slash.</returns>
        /// <exception cref="ArgumentException">If <paramref name="path" /> is <see langword="null" /> or empty.</exception>
        public static string GetFileName(string path)
        {
            if (path.IsNullOrEmpty())
            {
                throw new ArgumentException($"'{nameof(path)}' cannot be null or empty.", nameof(path));
            }

            if (path.EndsWith('\\', StringComparison.Ordinal) ||
                path.EndsWith('/', StringComparison.Ordinal))
            {
                return string.Empty;
            }

            var result = PathInfo.Parse(path).DirectoryAndFile;

            int separatorCharIndex;
            if ((separatorCharIndex = result.LastIndexOfAny(DirectorySeparatorChars)) >= 0)
            {
                return result[(separatorCharIndex + 1)..];
            }

            return result;
        }

        /// <summary>
        ///     Gets the file name without its extension for the specified path.
        /// </summary>
        /// <param name="path">The path to inspect.</param>
        /// <returns>The file name without the trailing extension, or <see cref="string.Empty" /> if none.</returns>
        /// <exception cref="ArgumentException">If <paramref name="path" /> is <see langword="null" /> or empty.</exception>
        public static string GetFileNameWithoutExtension(string path)
        {
            if (path.IsNullOrEmpty())
            {
                throw new ArgumentException($"'{nameof(path)}' cannot be null or empty.", nameof(path));
            }

            var fileName = GetFileName(path);
            var lastPeriodIndex = fileName.LastIndexOf('.', StringComparison.Ordinal);
            return lastPeriodIndex >= 0 ? fileName[..lastPeriodIndex] : fileName;
        }

        /// <summary>
        ///     Determines whether the file name in <paramref name="path" /> includes an extension.
        /// </summary>
        /// <param name="path">The path to inspect.</param>
        /// <returns><see langword="true" /> if a file name extension is present; otherwise, <see langword="false" />.</returns>
        /// <exception cref="ArgumentException">If <paramref name="path" /> is <see langword="null" /> or empty.</exception>
        public static bool HasExtension(string path)
        {
            if (path.IsNullOrEmpty())
            {
                throw new ArgumentException($"'{nameof(path)}' cannot be null or empty.", nameof(path));
            }

            return GetFileName(path).Length != GetFileNameWithoutExtension(path).Length;
        }

        /// <summary>
        ///     Gets the extension (including the leading period) of the file name in <paramref name="path" />.
        /// </summary>
        /// <param name="path">The path to inspect.</param>
        /// <returns>The extension including <c>'.'</c>, or <see cref="string.Empty" /> if none.</returns>
        /// <exception cref="ArgumentException">If <paramref name="path" /> is <see langword="null" /> or empty.</exception>
        public static string GetExtension(string path)
        {
            if (path.IsNullOrEmpty())
            {
                throw new ArgumentException($"'{nameof(path)}' cannot be null or empty.", nameof(path));
            }

            var fileName = GetFileName(path);
            var lastPeriodIndex = fileName.LastIndexOf('.', StringComparison.Ordinal);
            return lastPeriodIndex >= 0 ? fileName[lastPeriodIndex..] : string.Empty;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static string GetRandomFileName()
        {
            return System.IO.Path.GetRandomFileName();
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static char[] GetInvalidPathChars()
        {
            return System.IO.Path.GetInvalidPathChars();
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static char[] GetInvalidFileNameChars()
        {
            return System.IO.Path.GetInvalidFileNameChars();
        }

        private static bool ContainsInvalidPathChars(string path)
        {
            var length = path.Length;
            var count = _invalidPathChars.Count;

            for (var i = 0; i < length; i++)
            {
                for (var j = 0; j < count; j++)
                {
                    if (path[i] == _invalidPathChars[j])
                    {
                        return true;
                    }
                }
            }

            return false;
        }
    }
}
