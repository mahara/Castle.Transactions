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

using Castle.Services.Transaction.IO;

using NUnit.Framework;

namespace Castle.Services.Transaction.Tests
{
    [TestFixture]
    public sealed class PathInfoTests
    {
        [Test]
#pragma warning disable CS3016 // Arrays as attribute arguments is not CLS-compliant
        [TestCase(null)]
#pragma warning restore CS3016 // Arrays as attribute arguments is not CLS-compliant
        public void Parse_NullPath_ThrowsArgumentNullException(string? path)
        {
            Assert.Throws<ArgumentNullException>(
                () => PathInfo.Parse(path!));
        }

        [Test]
#pragma warning disable CS3016 // Arrays as attribute arguments is not CLS-compliant
        // Slash root.
        [TestCase("/", PathType.Relative, "/", "", "")]
        // Plain relative.
        [TestCase(@"directory\sub\file.txt", PathType.Relative, "", "", @"directory\sub\file.txt")]
        // Drive-relative.
        [TestCase("C:/temp/file.txt", PathType.Relative, "", "", "/temp/file.txt")]
#pragma warning restore CS3016 // Arrays as attribute arguments is not CLS-compliant
        public void Parse_AndType_ClassifyCrossPlatformPaths(
            string path,
            PathType expectedType,
            string expectedRoot,
            string expectedIdentifier,
            string expectedDirectoryAndFile)
        {
            AssertPathClassification(path, expectedType, expectedRoot, expectedIdentifier, expectedDirectoryAndFile);
        }

        [Test]
        [Platform("Win")]
#pragma warning disable CS3016 // Arrays as attribute arguments is not CLS-compliant
        // Drive.
        [TestCase(@"C:\temp\report.txt", PathType.Drive, @"C:\", "C", @"temp\report.txt")]
        [TestCase(@"C:\", PathType.Drive, @"C:\", "C", "")]
        [TestCase(@"\\?\C:\directory\file.txt", PathType.Drive, @"\\?\C:\", "C", @"directory\file.txt")]
        [TestCase(@"\\?\C:\", PathType.Drive, @"\\?\C:\", "C", "")]
        [TestCase(@"\\?\UNC\C:\file.txt", PathType.Drive, @"\\?\UNC\C:\", "C", "file.txt")]
        // IPv4.
        [TestCase(@"\\192.168.50.10\share\file.txt", PathType.IPv4, @"\\192.168.50.10\", "192.168.50.10", @"share\file.txt")]
        [TestCase(@"\\?\unc\192.168.50.10\share\file.txt", PathType.IPv4, @"\\?\unc\192.168.50.10\", "192.168.50.10", @"share\file.txt")]
        // IPv6.
        [TestCase(@"\\[2001:db8::1]\share\file.txt", PathType.IPv6, @"\\[2001:db8::1]\", "2001:db8::1", @"share\file.txt")]
        [TestCase(@"\\[::1]\share\file.txt", PathType.IPv6, @"\\[::1]\", "::1", @"share\file.txt")]
        [TestCase(@"\\[2001:0db8:0000:0000:0000:0000:0000:0001]\share\file.txt", PathType.IPv6, @"\\[2001:0db8:0000:0000:0000:0000:0000:0001]\", "2001:0db8:0000:0000:0000:0000:0000:0001", @"share\file.txt")]
        [TestCase(@"\\?\UNC\[2001:db8::1]\share\file.txt", PathType.IPv6, @"\\?\UNC\[2001:db8::1]\", "2001:db8::1", @"share\file.txt")]
        // Server.
        [TestCase(@"\\server\share\file.txt", PathType.Server, @"\\server\", "server", @"share\file.txt")]
        [TestCase(@"\\server\", PathType.Server, @"\\server\", "server", "")]
        [TestCase(@"\\?\server\share\file.txt", PathType.Server, @"\\?\server\", "server", @"share\file.txt")]
        [TestCase(@"\\?\UNC\server\share\file.txt", PathType.Server, @"\\?\UNC\server\", "server", @"share\file.txt")]
        [TestCase(@"\\?\UNC\server\", PathType.Server, @"\\?\UNC\server\", "server", "")]
        [TestCase(@"\\?\UNC\UNC\share\file.txt", PathType.Server, @"\\?\UNC\UNC\", "UNC", @"share\file.txt")]
        // Device.
        [TestCase(@"\\.\PhysicalDrive0\partition1", PathType.Device, @"\\.\PhysicalDrive0\", "PhysicalDrive0", "partition1")]
        [TestCase(@"\\.\PhysicalDrive0\", PathType.Device, @"\\.\PhysicalDrive0\", "PhysicalDrive0", "")]
        // Relative: root-only backslash.
        [TestCase(@"\", PathType.Relative, @"\", "", "")]
        // Relative: truncated prefixes.
        [TestCase(@"\\", PathType.Relative, "", "", @"\\")]
        [TestCase(@"\\?\", PathType.Relative, "", "", @"\\?\")]
        [TestCase(@"\\?\UNC\", PathType.Relative, "", "", @"\\?\UNC\")]
        // Relative: unmatched server, domain, and forward-slash variants.
        [TestCase(@"\\?\UNC\server", PathType.Relative, "", "", @"\\?\UNC\server")]
        [TestCase(@"\\server.domain.local\share\file.txt", PathType.Relative, "", "", @"\\server.domain.local\share\file.txt")]
        [TestCase(@"\\?\UNC\server.domain.local\share\file.txt", PathType.Relative, "", "", @"\\?\UNC\server.domain.local\share\file.txt")]
        [TestCase(@"\\server/share/file.txt", PathType.Relative, "", "", @"\\server/share/file.txt")]
        [TestCase(@"\\?\UNC\server/share/file.txt", PathType.Relative, "", "", @"\\?\UNC\server/share/file.txt")]
        [TestCase(@"\\?\C:/temp/file.txt", PathType.Relative, "", "", @"\\?\C:/temp/file.txt")]
        // Relative: unsupported IPv6 forms.
        [TestCase(@"\\[::]\share\file.txt", PathType.Relative, "", "", @"\\[::]\share\file.txt")]
        [TestCase(@"\\[::ffff:192.0.2.1]\share\file.txt", PathType.Relative, "", "", @"\\[::ffff:192.0.2.1]\share\file.txt")]
        [TestCase(@"\\[fe80::1%eth0]\share\file.txt", PathType.Relative, "", "", @"\\[fe80::1%eth0]\share\file.txt")]
#pragma warning restore CS3016 // Arrays as attribute arguments is not CLS-compliant
        public void Parse_AndType_ClassifyWindowsPaths(
            string path,
            PathType expectedType,
            string expectedRoot,
            string expectedIdentifier,
            string expectedDirectoryAndFile)
        {
            AssertPathClassification(path, expectedType, expectedRoot, expectedIdentifier, expectedDirectoryAndFile);
        }

        [Test]
        [Platform("Win")]
        // Extended prefix without UNC literal (Drive, Server).
        [TestCase(@"\\?\C:\directory\file.txt", @"\\?\", "")]
        [TestCase(@"\\?\server\share\file.txt", @"\\?\", "")]
        // Extended prefix with UNC literal (Drive, IPv4, Server).
        [TestCase(@"\\?\UNC\C:\file.txt", @"\\?\UNC\", @"UNC\")]
        [TestCase(@"\\?\unc\192.168.50.10\share\file.txt", @"\\?\unc\", @"unc\")]
        [TestCase(@"\\?\UNC\server\share\file.txt", @"\\?\UNC\", @"UNC\")]
        public void Parse_UncPrefixes_PopulateExpectedFields(string path, string expectedUncPrefix, string expectedUncLiteral)
        {
            var pathInfo = PathInfo.Parse(path);

            Assert.That(pathInfo.UNCPrefix, Is.EqualTo(expectedUncPrefix));
            Assert.That(pathInfo.UNCLiteral, Is.EqualTo(expectedUncLiteral));
        }

        [Test]
        [Platform("Win")]
        public void Parse_DeviceGuidAndRelativeDrive_PopulateExpectedFields()
        {
            var guidPath = @"\\.\{11111111-2222-3333-4444-555555555555}\volume\data.bin";
            var guidPathInfo = PathInfo.Parse(guidPath);

            Assert.That(guidPathInfo.Type, Is.EqualTo(PathType.Device));
            Assert.That(guidPathInfo.DeviceGuid, Is.EqualTo("{11111111-2222-3333-4444-555555555555}"));
            Assert.That(guidPathInfo.DirectoryAndFile, Is.EqualTo(@"volume\data.bin"));

            var relativeDriveInfo = PathInfo.Parse(@"C:../parent/a.txt");
            Assert.That(relativeDriveInfo.Type, Is.EqualTo(PathType.Relative));
            Assert.That(relativeDriveInfo.RelativeDrive, Is.EqualTo("C:"));
            Assert.That(relativeDriveInfo.NonRootPath, Is.EqualTo(@"C:../parent/a.txt"));
            Assert.That(relativeDriveInfo.DirectoryAndFile, Is.EqualTo("../parent/a.txt"));

            var forwardSlashDriveInfo = PathInfo.Parse("C:/temp/file.txt");
            Assert.That(forwardSlashDriveInfo.RelativeDrive, Is.EqualTo("C:"));
            Assert.That(forwardSlashDriveInfo.NonRootPath, Is.EqualTo("C:/temp/file.txt"));
            Assert.That(forwardSlashDriveInfo.DirectoryAndFile, Is.EqualTo("/temp/file.txt"));
        }

        [Test]
        [Platform("Win")]
        // Drive: standard, casing, and segment boundaries.
        [TestCase(@"C:\Projects\App", @"C:\Projects\App\src\Program.cs", true)]
        [TestCase(@"c:\projects\app", @"C:\PROJECTS\APP\readme.md", true)]
        [TestCase(@"C:\Projects\App", @"C:\Projects\App", true)]
        [TestCase(@"C:\Projects\App", @"C:\Projects\App2\file.txt", false)]
        [TestCase(@"C:\Projects\App", @"D:\Projects\App\file.txt", false)]
        // Drive: extended prefix and mixed separators.
        [TestCase(@"\\?\C:\Projects\App", @"C:\Projects\App\file.txt", true)]
        [TestCase(@"C:\Projects\App/", @"C:\Projects\App\src/Program.cs", true)]
        [TestCase(@"C:\Projects\App", @"C:\Projects/App/src/Program.cs", false)]
        // Drive: root-only paths.
        [TestCase(@"C:\", @"C:\temp\a.txt", true)]
        [TestCase(@"C:\", @"C:\", true)]
        [TestCase(@"C:\", @"D:\temp\a.txt", false)]
        [TestCase(@"\\?\C:\", @"C:\temp\a.txt", true)]
        // IPv4 (cross-type mismatch vs Drive).
        [TestCase(@"\\192.168.50.10\share", @"C:\share\file.txt", false)]
        // IPv6.
        [TestCase(@"\\[2001:DB8::A]\share", @"\\[2001:db8::a]\share\file.txt", true)]
        [TestCase(@"\\[2001:0db8:0000:0000:0000:0000:0000:0001]\share", @"\\[2001:db8::1]\share\file.txt", true)]
        [TestCase(@"\\[2001:db8::1]\share", @"\\[2001:db8::2]\share\file.txt", false)]
        [TestCase(@"\\?\UNC\[2001:db8::1]\share", @"\\[2001:db8::1]\share\file.txt", true)]
        [TestCase(@"\\[2001:db8::1::2]\other", @"\\[2001:db8::1::2]\share\file.txt", false)]
        [TestCase(@"\\[2001:db8::1]\share", @"C:\share\file.txt", false)]
        // Server.
        [TestCase(@"\\server\", @"\\server\share\file.txt", true)]
        // Device.
        [TestCase(@"\\.\PhysicalDrive0\", @"\\.\PhysicalDrive0\partition1", true)]
        [TestCase(@"\\.\{11111111-2222-3333-4444-555555555555}\a", @"\\.\{22222222-2222-3333-4444-555555555555}\a\b.txt", false)]
        public void IsParentOf_EvaluatesBoundariesAndRoots(string parentPath, string childPath, bool expected)
        {
            var parentPathInfo = PathInfo.Parse(parentPath);
            var childPathInfo = PathInfo.Parse(childPath);

            Assert.That(parentPathInfo.IsParentOf(childPathInfo), Is.EqualTo(expected));
        }

        [Test]
        // Forward-slash roots.
        [TestCase("/", "/", true)]
        [TestCase("/", "/a", true)]
        [TestCase("/a", "/a/b", true)]
        // Backslash root.
        [TestCase(@"\", @"\a", true)]
        // Mismatched roots.
        [TestCase("/", @"\a", false)]
        [TestCase(@"\", @"C:\a", false)]
        public void IsParentOf_SlashRoots_EvaluateBoundaries(string parentPath, string childPath, bool expected)
        {
            var parentPathInfo = PathInfo.Parse(parentPath);
            var childPathInfo = PathInfo.Parse(childPath);

            Assert.That(parentPathInfo.IsParentOf(childPathInfo), Is.EqualTo(expected));
        }

        [Test]
        [Platform("Win")]
        [TestCase(@"\\[2001:db8::1::2]\share", @"\\[2001:db8::1::2]\share\file.txt")]
        [TestCase(@"\\[:::]\share", @"\\[:::]\share\file.txt")]
        public void IsParentOf_MalformedIpv6_ThrowsFormatException(string parentPath, string childPath)
        {
            var parentPathInfo = PathInfo.Parse(parentPath);
            var childPathInfo = PathInfo.Parse(childPath);

            Assert.Throws<FormatException>(
                () => parentPathInfo.IsParentOf(childPathInfo));
        }

        [Test]
        [Platform("Win")]
        [TestCase(@"sub\directory", @"C:\Projects\App\file.txt")]
        [TestCase(@"C:\Projects\App", @"sub\directory\file.txt")]
        public void IsParentOf_UnrootedPath_ThrowsNotSupportedException(string firstPath, string secondPath)
        {
            var firstPathInfo = PathInfo.Parse(firstPath);
            var secondPathInfo = PathInfo.Parse(secondPath);

            Assert.Throws<NotSupportedException>(
                () => firstPathInfo.IsParentOf(secondPathInfo));
        }

        [Test]
        [Platform("Win")]
        // Drive.
        [TestCase(@"C:\Projects\App\src\Program.cs", @"C:\Projects\App", @"src\Program.cs")]
        [TestCase(@"C:\Projects\App", @"c:\projects\app", "")]
        [TestCase(@"C:\Projects\App\src/Program.cs", @"C:\Projects\App/", "src/Program.cs")]
        [TestCase(@"C:\temp\a.txt", @"C:\", @"temp\a.txt")]
        [TestCase(@"\\?\C:\temp\a.txt", @"\\?\C:\", @"temp\a.txt")]
        // IPv6.
        [TestCase(@"\\[2001:db8::a]\share\file.txt", @"\\[2001:DB8::A]\share", "file.txt")]
        // Slash root.
        [TestCase("/a", "/", "a")]
        public void RemoveParameterFromRoot_ReturnsExpectedRemainder(string currentPath, string otherPath, string expected)
        {
            var currentPathInfo = PathInfo.Parse(currentPath);
            var otherPathInfo = PathInfo.Parse(otherPath);

            Assert.That(currentPathInfo.RemoveParameterFromRoot(otherPathInfo), Is.EqualTo(expected));
        }

        [Test]
        [Platform("Win")]
        // Drive mismatches.
        [TestCase(@"C:\Projects\App\file.txt", @"D:\Projects\App")]
        [TestCase(@"C:\Projects\App", @"C:\Projects\App\sub\file.txt")]
        [TestCase(@"C:\Projects\App2\file.txt", @"C:\Projects\App")]
        [TestCase(@"C:\Projects\App", @"C:\Projects\App\")]
        [TestCase(@"C:\Projects/App/src/Program.cs", @"C:\Projects\App")]
        [TestCase(@"\\?\C:\Projects\App\file.txt", @"C:\Projects\App")]
        // IPv6 canonicalization mismatch.
        [TestCase(@"\\[2001:db8::1]\share\file.txt", @"\\[2001:0db8:0000:0000:0000:0000:0000:0001]\share")]
        public void RemoveParameterFromRoot_InvalidInputs_ThrowInvalidOperationException(string currentPath, string otherPath)
        {
            var currentPathInfo = PathInfo.Parse(currentPath);
            var otherPathInfo = PathInfo.Parse(otherPath);

            Assert.Throws<InvalidOperationException>(
                () => currentPathInfo.RemoveParameterFromRoot(otherPathInfo));
        }

        private static void AssertPathClassification(
            string path,
            PathType expectedType,
            string expectedRoot,
            string expectedIdentifier,
            string expectedDirectoryAndFile)
        {
            var pathInfo = PathInfo.Parse(path);

            Assert.That(pathInfo.Type, Is.EqualTo(expectedType));
            Assert.That(pathInfo.Root, Is.EqualTo(expectedRoot));
            Assert.That(pathInfo.DirectoryAndFile, Is.EqualTo(expectedDirectoryAndFile));
            Assert.That(pathInfo.IsRooted, Is.EqualTo(expectedRoot.Length > 0));

            // Verify the non-null invariant across public string properties.
            Assert.That(pathInfo.Root, Is.Not.Null);
            Assert.That(pathInfo.UNCPrefix, Is.Not.Null);
            Assert.That(pathInfo.UNCLiteral, Is.Not.Null);
            Assert.That(pathInfo.Options, Is.Not.Null);
            Assert.That(pathInfo.Drive, Is.Not.Null);
            Assert.That(pathInfo.DriveLetter, Is.Not.Null);
            Assert.That(pathInfo.Server, Is.Not.Null);
            Assert.That(pathInfo.IPv4, Is.Not.Null);
            Assert.That(pathInfo.IPv6, Is.Not.Null);
            Assert.That(pathInfo.ServerName, Is.Not.Null);
            Assert.That(pathInfo.Device, Is.Not.Null);
            Assert.That(pathInfo.DevicePrefix, Is.Not.Null);
            Assert.That(pathInfo.DeviceName, Is.Not.Null);
            Assert.That(pathInfo.DeviceGuid, Is.Not.Null);
            Assert.That(pathInfo.NonRootPath, Is.Not.Null);
            Assert.That(pathInfo.RelativeDrive, Is.Not.Null);
            Assert.That(pathInfo.DirectoryAndFile, Is.Not.Null);

            switch (expectedType)
            {
                case PathType.Drive:
                    Assert.That(pathInfo.DriveLetter, Is.EqualTo(expectedIdentifier));

                    break;

                case PathType.IPv4:
                    Assert.That(pathInfo.IPv4, Is.EqualTo(expectedIdentifier));

                    break;

                case PathType.IPv6:
                    Assert.That(pathInfo.IPv6, Is.EqualTo(expectedIdentifier));

                    break;

                case PathType.Server:
                    Assert.That(pathInfo.ServerName, Is.EqualTo(expectedIdentifier));

                    break;

                case PathType.Device:
                    Assert.That(pathInfo.DeviceName, Is.EqualTo(expectedIdentifier));

                    break;
            }
        }
    }
}
