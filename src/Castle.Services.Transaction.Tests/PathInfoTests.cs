#region License
// Copyright (c) 2004-2024 Castle Project - https://www.castleproject.org/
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
                () => PathInfo.Parse(path));
        }

        [Test]
#pragma warning disable CS3016 // Arrays as attribute arguments is not CLS-compliant
        [TestCase(@"directory\sub\file.txt", PathType.Relative, "", "", @"directory\sub\file.txt")]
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
        [TestCase(@"C:\temp\report.txt", PathType.Drive, @"C:\", "C", @"temp\report.txt")]
#pragma warning restore CS3016 // Arrays as attribute arguments is not CLS-compliant
        [TestCase(@"\\server\share\file.txt", PathType.Server, @"\\server\", "server", @"share\file.txt")]
        [TestCase(@"\\192.168.50.10\share\file.txt", PathType.IPv4, @"\\192.168.50.10\", "192.168.50.10", @"share\file.txt")]
        [TestCase(@"\\[2001:db8::1]\share\file.txt", PathType.IPv6, @"\\[2001:db8::1]\", "2001:db8::1", @"share\file.txt")]
        [TestCase(@"\\.\PhysicalDrive0\partition1", PathType.Device, @"\\.\PhysicalDrive0\", "PhysicalDrive0", "partition1")]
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
        }

        [Test]
        [Platform("Win")]
        [TestCase(@"C:\Projects\App", @"C:\Projects\App\src\Program.cs", true)]
        [TestCase(@"c:\projects\app", @"C:\PROJECTS\APP\readme.md", true)]
        [TestCase(@"C:\Projects\App", @"C:\Projects\App", true)]
        [TestCase(@"C:\Projects\App", @"C:\Projects\App2\file.txt", false)]
        [TestCase(@"C:\Projects\App", @"D:\Projects\App\file.txt", false)]
        [TestCase(@"\\.\{11111111-2222-3333-4444-555555555555}\a", @"\\.\{22222222-2222-3333-4444-555555555555}\a\b.txt", false)]
        public void IsParentOf_EvaluatesBoundariesAndRoots(string parentPath, string childPath, bool expected)
        {
            var parentPathInfo = PathInfo.Parse(parentPath);
            var childPathInfo = PathInfo.Parse(childPath);

            Assert.That(parentPathInfo.IsParentOf(childPathInfo), Is.EqualTo(expected));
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
        [TestCase(@"C:\Projects\App\src\Program.cs", @"C:\Projects\App", @"src\Program.cs")]
        [TestCase(@"C:\Projects\App", @"c:\projects\app", "")]
        public void RemoveParameterFromRoot_ReturnsExpectedRemainder(string currentPath, string otherPath, string expected)
        {
            var currentPathInfo = PathInfo.Parse(currentPath);
            var otherPathInfo = PathInfo.Parse(otherPath);

            Assert.That(currentPathInfo.RemoveParameterFromRoot(otherPathInfo), Is.EqualTo(expected));
        }

        [Test]
        [Platform("Win")]
        [TestCase(@"C:\Projects\App\file.txt", @"D:\Projects\App")]
        [TestCase(@"C:\Projects\App", @"C:\Projects\App\sub\file.txt")]
        [TestCase(@"C:\Projects\App2\file.txt", @"C:\Projects\App")]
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

                case PathType.Server:
                    Assert.That(pathInfo.ServerName, Is.EqualTo(expectedIdentifier));

                    break;

                case PathType.IPv4:
                    Assert.That(pathInfo.IPv4, Is.EqualTo(expectedIdentifier));

                    break;

                case PathType.IPv6:
                    Assert.That(pathInfo.IPv6, Is.EqualTo(expectedIdentifier));

                    break;

                case PathType.Device:
                    Assert.That(pathInfo.DeviceName, Is.EqualTo(expectedIdentifier));

                    break;
            }
        }
    }
}
