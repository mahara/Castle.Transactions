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

using System.Net;
using System.Text.RegularExpressions;

namespace Castle.Services.Transaction.IO
{
    /// <summary>
    ///     Parses Windows, UNC, device, and relative path components independently of host-OS path rules.
    ///     Invariant: no public string property is <see langword="null" /> after <see cref="Parse(string)" />.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         Parses Windows drive, UNC, IPv4, IPv6, device, and relative path syntax using a compiled regular expression,
    ///         which differs from <see cref="System.IO.Path" />, <see cref="Path" />, and host-OS path rules across
    ///         .NET Framework and .NET (including non-Windows hosts).
    ///     </para>
    ///     <para>
    ///         Treats both <c>'\\'</c> and <c>'/'</c> as path separators when evaluating parent/child relationships and
    ///         stripping segments, rather than using <see cref="Path.DirectorySeparatorChars" />.
    ///     </para>
    /// </remarks>
    public record struct PathInfo
    {
        private const string RegexPattern = @"
            \A
            (?<root>
                (?<UNC_prefix>\\\\\?\\(?>(?<UNC_literal>UNC\\)?))?
                (?<options>
                    (?:
                        (?<drive>(?<drive_letter>[A-Z]{1,3}):)\\
                    )
                    |
                    (?<server>(?(UNC_prefix)|\\\\) # Optional only when UNC_prefix is matched.
                        (?:
                            (?<ipv4>(25[0-5]|2[0-4]\d|[0-1]?\d?\d)(\.(25[0-5]|2[0-4]\d|[0-1]?\d?\d)){3})
                            |
                            (?:\[(?<ipv6>[A-Fa-f0-9:]{3,39})\])
                            |
                            (?<server_name>[\w\-]+) # Allow dashes in server names.
                        )\\
                    )
                    |
                    (?<device>
                        (?<device_prefix>\\\\\.\\)
                        (
                            (?<device_name>[\w\-]+)
                            |
                            (?<device_guid>\{[0-9A-F]{8}-[0-9A-F]{4}-[0-9A-F]{4}-[0-9A-F]{4}-[0-9A-F]{12}\})
                        )\\
                    )
                    |
                    /
                    |
                    \\(?!\\) # Current drive alone.
                )
            )?
            (?<nonrootpath>
                (?(root)(?!\\))
                (?<relative_drive>\w{1,3}:)?
                (?<directory_file>.+)
            )?
            \z";

#if NET7_0_OR_GREATER
#pragma warning disable SYSLIB1045 // Convert to 'GeneratedRegexAttribute'.
#endif
        private static readonly Regex _regex =
            new(RegexPattern,
                RegexOptions.Compiled |
                RegexOptions.IgnoreCase |
                RegexOptions.IgnorePatternWhitespace);
#if NET7_0_OR_GREATER
#pragma warning restore SYSLIB1045 // Convert to 'GeneratedRegexAttribute'.
#endif

        /// <summary>
        ///     Parses <paramref name="path" /> into its structural root, server/device/drive, and non-root components.
        /// </summary>
        /// <param name="path">The path string to parse.</param>
        /// <returns>A parsed <see cref="PathInfo" /> instance with non-null string properties.</returns>
        /// <exception cref="ArgumentNullException">If <paramref name="path" /> is <see langword="null" />.</exception>
        public static PathInfo Parse(string path)
        {
#if NET8_0_OR_GREATER
            ArgumentNullException.ThrowIfNull(path);
#else
            if (path is null)
            {
                throw new ArgumentNullException(nameof(path));
            }
#endif

            var match = _regex.Match(path);

            string Match(string groupName)
            {
                var matchGroup = match.Groups[groupName];
                return matchGroup.Success ? matchGroup.Value : string.Empty;
            }

            // This might be possible to improve using raw indices (integers) instead.
            return new PathInfo(
                Match("root"),
                Match("UNC_prefix"),
                Match("UNC_literal"),
                Match("options"),
                Match("drive"),
                Match("drive_letter"),
                Match("server"),
                Match("ipv4"),
                Match("ipv6"),
                Match("server_name"),
                Match("device"),
                Match("device_prefix"),
                Match("device_name"),
                Match("device_guid"),
                Match("nonrootpath"),
                Match("relative_drive"),
                Match("directory_file"));
        }

        private PathInfo(string root,
                         string uncPrefix,
                         string uncLiteral,
                         string options,
                         string drive,
                         string driveLetter,
                         string server,
                         string ipv4,
                         string ipv6,
                         string serverName,
                         string device,
                         string devicePrefix,
                         string deviceName,
                         string deviceGuid,
                         string nonRootPath,
                         string relativeDrive,
                         string directoryAndFile)
        {
            Root = root;
            UNCPrefix = uncPrefix;
            UNCLiteral = uncLiteral;
            Options = options;
            Drive = drive;
            DriveLetter = driveLetter;
            Server = server;
            IPv4 = ipv4;
            IPv6 = ipv6;
            ServerName = serverName;
            Device = device;
            DevicePrefix = devicePrefix;
            DeviceName = deviceName;
            DeviceGuid = deviceGuid;
            NonRootPath = nonRootPath;
            RelativeDrive = relativeDrive;
            DirectoryAndFile = directoryAndFile;
        }

        /// <summary>
        ///     Returns part of the string that is in itself uniquely from the currently executing CLR.
        ///     Examples of return values:
        ///     <list>
        ///         <item>\\?\UNC\C:\</item>
        ///         <item>\\?\UNC\servername\</item>
        ///         <item>\\192.168.0.2\</item>
        ///         <item>C:\</item>
        ///     </list>
        /// </summary>
        public string Root { get; }

        /// <summary>
        ///     Gets the <c>\\?\</c> (or <c>\\?\UNC\</c>) extended path prefix if present;
        ///     otherwise, <see cref="string.Empty" />.
        /// </summary>
        public string UNCPrefix { get; }

        /// <summary>
        ///     Gets the <c>UNC\</c> segment following <see cref="UNCPrefix" /> if present;
        ///     otherwise, <see cref="string.Empty" />.
        /// </summary>
        public string UNCLiteral { get; }

        /// <summary>
        ///     Gets the matched root option segment (drive, server, device, or leading slash);
        ///     otherwise, <see cref="string.Empty" />.
        /// </summary>
        public string Options { get; }

        /// <summary>
        ///     Gets the matched drive root segment (such as <c>C:\</c>);
        ///     otherwise, <see cref="string.Empty" />.
        /// </summary>
        public string Drive { get; }

        /// <summary>
        ///     Gets the drive identifier (such as <c>C</c> in <c>C:\</c>);
        ///     otherwise, <see cref="string.Empty" />.
        /// </summary>
        public string DriveLetter { get; }

        /// <summary>
        ///     Gets the matched server/host root segment;
        ///     otherwise, <see cref="string.Empty" />.
        /// </summary>
        public string Server { get; }

        /// <summary>
        ///     Gets the 0.0.0.0-based IP-address if any;
        ///     otherwise, <see cref="string.Empty" />.
        /// </summary>
        public string IPv4 { get; }

        /// <summary>
        ///     Gets the IPv6 host address (without surrounding brackets) if any;
        ///     otherwise, <see cref="string.Empty" />.
        /// </summary>
        public string IPv6 { get; }

        /// <summary>
        ///     Gets the non-IP server host name if any;
        ///     otherwise, <see cref="string.Empty" />.
        /// </summary>
        public string ServerName { get; }

        /// <summary>
        ///     Gets the matched device root segment (such as <c>\\.\PhysicalDrive0\</c>);
        ///     otherwise, <see cref="string.Empty" />.
        /// </summary>
        public string Device { get; }

        /// <summary>
        ///     Gets the <c>\\.\</c> device prefix if present;
        ///     otherwise, <see cref="string.Empty" />.
        /// </summary>
        public string DevicePrefix { get; }

        /// <summary>
        ///     Gets the device name if present;
        ///     otherwise, <see cref="string.Empty" />.
        /// </summary>
        public string DeviceName { get; }

        /// <summary>
        ///     Gets the device GUID in the form of <code>{xxxxxxxx-xxxx-xxxx-xxxx-xxxxxxxxxxxx}</code>
        ///     i.e. 8-4-4-4-12 hex digits with curly brackets;
        ///     otherwise, <see cref="string.Empty" />.
        /// </summary>
        public string DeviceGuid { get; }

        /// <summary>
        ///     Gets the part of the path that starts when the root ends.
        ///     The root in turn is any UNC-prefix plus device, drive, server or IP-prefix.
        ///     When <see cref="Root" /> is non-empty, this string does not start with <c>'\\'</c>,
        ///     though it may start with <c>'/'</c> (for example, <c>//a</c>).
        ///     When <see cref="Root" /> is empty, it may start with <c>'\\'</c> for unmatched paths
        ///     (for example, <c>\\server.domain.local\share\file.txt</c>).
        /// </summary>
        public string NonRootPath { get; }

        /// <summary>
        ///     Gets the drive-relative prefix (such as <c>C:</c> in <c>C:../parent/a.txt</c>) if present;
        ///     otherwise, <see cref="string.Empty" />.
        /// </summary>
        public string RelativeDrive { get; }

        /// <summary>
        ///     The only time when this differs from <see cref="NonRootPath" />
        ///     is when a path like this is used:
        ///     <code>C:../parent/a.txt</code>
        ///     Otherwise, for all paths, this property equals <see cref="NonRootPath" />.
        /// </summary>
        public string DirectoryAndFile { get; }

        /// <summary>
        ///     Gets the classified <see cref="PathType" /> based on which root component was matched.
        /// </summary>
        public readonly PathType Type
        {
            get
            {
                if (Drive != string.Empty)
                {
                    return PathType.Drive;
                }

                if (IPv4 != string.Empty)
                {
                    return PathType.IPv4;
                }

                if (IPv6 != string.Empty)
                {
                    return PathType.IPv6;
                }

                if (ServerName != string.Empty)
                {
                    return PathType.Server;
                }

                if (Device != string.Empty)
                {
                    return PathType.Device;
                }

                return PathType.Relative;
            }
        }

        /// <summary>
        ///     Returns whether <see cref="Root" /> is not an empty string.
        /// </summary>
        public readonly bool IsRooted => Root != string.Empty;

        /// <summary>
        ///     Returns whether the current <see cref="PathInfo" /> is a valid parent of the child path info passed as argument.
        /// </summary>
        /// <param name="child">The path info to verify.</param>
        /// <returns>Whether it is true that the current path info is a parent of child.</returns>
        /// <exception cref="NotSupportedException">If this instance of path info and child aren't rooted.</exception>
        /// <exception cref="InvalidOperationException">If <see cref="Type" /> evaluates to <see cref="PathType.Relative" /> for a non-empty <see cref="Root" /> that is not a slash-only option (<c>'/'</c> or <c>'\\'</c>).</exception>
        /// <remarks>
        ///     Evaluates parent/child boundaries using both <c>'\\'</c> and <c>'/'</c> with ordinal case-insensitive comparison,
        ///     differing from host-OS <see cref="System.IO.Path" /> rules.
        /// </remarks>
        public readonly bool IsParentOf(PathInfo child)
        {
            if (Root == string.Empty || child.Root == string.Empty)
            {
                throw new NotSupportedException("Non-rooted paths are not supported.");
            }

            var parentDirectory = DirectoryAndFile.TrimEnd('\\', '/');
            var childDirectory = child.DirectoryAndFile.TrimEnd('\\', '/');

            var isParentMatch = parentDirectory.Length == 0 ||
                                childDirectory.Equals(parentDirectory, StringComparison.OrdinalIgnoreCase) ||
                                childDirectory.StartsWith(parentDirectory + "\\", StringComparison.OrdinalIgnoreCase) ||
                                childDirectory.StartsWith(parentDirectory + "/", StringComparison.OrdinalIgnoreCase);

            switch (Type)
            {
                case PathType.Drive:
                    isParentMatch &= string.Equals(child.DriveLetter, DriveLetter, StringComparison.OrdinalIgnoreCase);

                    break;

                case PathType.IPv4:
                    isParentMatch = isParentMatch &&
                                    child.IPv4 != string.Empty &&
                                    IPAddress.Parse(child.IPv4).Equals(IPAddress.Parse(IPv4));

                    break;

                case PathType.IPv6:
                    isParentMatch = isParentMatch &&
                                    child.IPv6 != string.Empty &&
                                    IPAddress.Parse(child.IPv6).Equals(IPAddress.Parse(IPv6));

                    break;

                case PathType.Server:
                    isParentMatch &= string.Equals(child.ServerName, ServerName, StringComparison.OrdinalIgnoreCase);

                    break;

                case PathType.Device:
                    isParentMatch &= string.Equals(child.DeviceName, DeviceName, StringComparison.OrdinalIgnoreCase);
                    isParentMatch &= string.Equals(child.DeviceGuid, DeviceGuid, StringComparison.OrdinalIgnoreCase);

                    break;

                case PathType.Relative:
                    if (Options is "/" or "\\")
                    {
                        isParentMatch = isParentMatch &&
                                        child.Type == PathType.Relative &&
                                        child.Options == Options;

                        break;
                    }

                    throw new InvalidOperationException("Since root isn't empty, we should never get relative paths.");
            }

            return isParentMatch;
        }

        /// <summary>
        ///     Removes the path info passed as a parameter from the current root.
        /// </summary>
        /// <param name="other">The base <see cref="PathInfo" /> to subtract from this instance.</param>
        /// <returns>The relative remainder without leading <c>'\\'</c> or <c>'/'</c> characters.</returns>
        /// <exception cref="InvalidOperationException">
        ///     If <see cref="Root" /> does not match <paramref name="other" />, if <paramref name="other" />'s
        ///     <see cref="DirectoryAndFile" /> is longer than this instance's, or if it is not a valid path-segment prefix.
        /// </exception>
        /// <remarks>
        ///     <para>
        ///         Compares <see cref="Root" /> and directory prefixes case-insensitively and checks segment boundaries
        ///         using both <c>'\\'</c> and <c>'/'</c>, intentionally differing from <see cref="System.IO.Path" />,
        ///         <see cref="Path" />, and host-OS path behavior across .NET Framework and .NET.
        ///     </para>
        ///     <para>
        ///         Trims leading <c>'\\'</c> and <c>'/'</c> characters explicitly rather than
        ///         using <see cref="Path.DirectorySeparatorChars" />,
        ///         because <see cref="Path.DirectorySeparatorChars" /> follows runtime/OS separator definitions
        ///         rather than both slash variants on all platforms.
        ///     </para>
        /// </remarks>
        public readonly string RemoveParameterFromRoot(PathInfo other)
        {
            if (!string.Equals(Root, other.Root, StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidOperationException("Roots of this and other don't match.");
            }

            if (other.DirectoryAndFile.Length > DirectoryAndFile.Length)
            {
                throw new InvalidOperationException("The directory and file part of the second parameter must be shorter than that path you wish to subtract from.");
            }

            if (string.Equals(other.DirectoryAndFile, DirectoryAndFile, StringComparison.OrdinalIgnoreCase))
            {
                return string.Empty;
            }

            var normalizedOtherDirectoryAndFile = other.DirectoryAndFile.TrimEnd('\\', '/');
            var hasSegmentBoundary =
                normalizedOtherDirectoryAndFile.Length == 0 ||
                DirectoryAndFile.Length == normalizedOtherDirectoryAndFile.Length ||
                DirectoryAndFile[normalizedOtherDirectoryAndFile.Length] is '\\' or '/';

            if (normalizedOtherDirectoryAndFile.Length > 0 &&
                (!DirectoryAndFile.StartsWith(normalizedOtherDirectoryAndFile, StringComparison.OrdinalIgnoreCase) ||
                 !hasSegmentBoundary))
            {
                throw new InvalidOperationException("The second parameter is not a prefix of the current directory and file path.");
            }

            var sliceStartIndex =
                DirectoryAndFile.StartsWith(other.DirectoryAndFile, StringComparison.OrdinalIgnoreCase) ?
                other.DirectoryAndFile.Length :
                normalizedOtherDirectoryAndFile.Length;

            return DirectoryAndFile[sliceStartIndex..].TrimStart('\\', '/');
        }
    }
}
