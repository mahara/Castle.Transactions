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

using NUnit.Framework;

using CastleServicesTransactionIOPath = Castle.Services.Transaction.IO.Path;
using SystemIOPath = System.IO.Path;

namespace Castle.Services.Transaction.Tests
{
    [TestFixture]
    public class PathTests
    {
        [Test]
        [Platform("Win")]
        public void GetFullPath_HandlesUncPrefix_AndFileUri()
        {
            var uncFullPath = CastleServicesTransactionIOPath.GetFullPath(@"\\?\UNC\localhost\share\file.txt");
            var lowercaseUncFullPath = CastleServicesTransactionIOPath.GetFullPath(@"\\?\unc\localhost\share\file.txt");
            var extendedDriveFullPath = CastleServicesTransactionIOPath.GetFullPath(@"\\?\C:\temp\file.txt");
            var deviceFullPath = CastleServicesTransactionIOPath.GetFullPath(@"\\.\PhysicalDrive0\partition1");
            var fileUriPath = CastleServicesTransactionIOPath.GetFullPath(@"file:///C:/temp/file.txt");

            Assert.That(uncFullPath, Does.EndWith(@"localhost\share\file.txt"));
            Assert.That(lowercaseUncFullPath, Does.EndWith(@"localhost\share\file.txt"));
            Assert.That(extendedDriveFullPath, Is.EqualTo(@"C:\temp\file.txt"));
            Assert.That(deviceFullPath, Is.EqualTo(SystemIOPath.GetFullPath(@"PhysicalDrive0\partition1")));
            Assert.That(fileUriPath, Is.EqualTo(@"C:\temp\file.txt").IgnoreCase);
        }

        [Test]
        [Platform("Win")]
        public void GetFullPathExtended_NullPath_ThrowsArgumentNullException()
        {
            Assert.Throws<ArgumentNullException>(
                () => CastleServicesTransactionIOPath.GetFullPathExtended(null!));
        }

        [Test]
        [Platform("Win")]
        // Drive root branch (after GetFullPath strips \\?\ and converts file:///C:/).
        [TestCase(@"C:\", @"\\?\C:\")]
        [TestCase(@"C:/", @"\\?\C:\")]
        [TestCase(@"\\?\C:\", @"\\?\C:\")]
        [TestCase(@"file:///C:/", @"\\?\C:\")]
        // UNC branch (trimmedFullPath starts with \\).
        [TestCase(@"\\server\share\directory\", @"\\?\UNC\server\share\directory")]
        [TestCase(@"\\?\UNC\server\share\directory", @"\\?\UNC\server\share\directory")]
        [TestCase(@"\\?\UNC\server\share\directory\", @"\\?\UNC\server\share\directory")]
        [TestCase(@"\\?\unc\server\share\", @"\\?\UNC\server\share")]
        // Non-root drive fallback branch (\\?\ + trimmedFullPath).
        [TestCase(@"C:\temp\directory\", @"\\?\C:\temp\directory")]
        [TestCase(@"C:\temp\directory/", @"\\?\C:\temp\directory")]
        [TestCase(@"\\?\C:\temp\directory", @"\\?\C:\temp\directory")]
        [TestCase(@"\\?\C:\temp\directory\", @"\\?\C:\temp\directory")]
        public void GetFullPathExtended_HandlesDriveRoot_Paths_AndUncPrefixes(string path, string? expected)
        {
            var actual = CastleServicesTransactionIOPath.GetFullPathExtended(path);

            Assert.That(actual, Is.EqualTo(expected));
        }

        [Test]
        [Platform("Win")]
        public void GetFullPathExtended_HandlesSlashRoot_AndDevicePath()
        {
            Assert.That(CastleServicesTransactionIOPath.GetFullPathExtended("/"), Is.EqualTo(@"\\?\" + SystemIOPath.GetFullPath("/")));
            Assert.That(CastleServicesTransactionIOPath.GetFullPathExtended(@"\\.\PhysicalDrive0\partition1"), Is.EqualTo(@"\\?\" + SystemIOPath.GetFullPath(@"PhysicalDrive0\partition1")));
        }

        [Test]
        // Separator replacement.
        [TestCase("a/b\\c", "a/b/c")]
        // Space trimming (with and without separator replacement).
        [TestCase("  a/b/c  ", "a/b/c")]
        [TestCase(@"  \\server/share\directory/  ", "//server/share/directory/")]
        // Non-space whitespace preserved.
        [TestCase("\ta/b\t", "\ta/b\t")]
        public void NormalizeDirectorySeparatorChars_ReplacesSeparatorsAndTrimsSpaces(string path, string expected)
        {
            var normalized = CastleServicesTransactionIOPath.NormalizeDirectorySeparatorChars(path);
            var expectedNormalized = expected.Replace('\\', CastleServicesTransactionIOPath.DirectorySeparatorChar)
                                             .Replace('/', CastleServicesTransactionIOPath.DirectorySeparatorChar);

            Assert.That(normalized, Is.EqualTo(expectedNormalized));
        }

        [Test]
        [Platform("Win")]
        // Non-root path.
        [TestCase(@"C:\temp\directory\", @"C:\temp\directory")]
        // Root-only paths (trimmed, unlike System.IO.Path).
        [TestCase(@"C:\", "C:")]
        [TestCase(@"\\?\C:\", @"\\?\C:")]
        [TestCase(@"\\server\", @"\\server")]
        [TestCase(@"\", "")]
        public void TrimEndingDirectorySeparator_TrimsTrailingSeparators_IncludingRoot(string path, string expected)
        {
            var actual = CastleServicesTransactionIOPath.TrimEndingDirectorySeparator(path);

            Assert.That(actual, Is.EqualTo(expected));
        }

        [Test]
        [TestCase("/", "")]
        public void TrimEndingDirectorySeparator_TrimsSlashRoot_CrossPlatform(string path, string expected)
        {
            var actual = CastleServicesTransactionIOPath.TrimEndingDirectorySeparator(path);

            Assert.That(actual, Is.EqualTo(expected));
        }

#if NET
        [Test]
        [TestCase("directory/sub/")]
        [TestCase("directory/sub/file.bin")]
        public void TrimEndingDirectorySeparator_MatchesSystemIOPath_ForCrossPlatformPaths(string path)
        {
            var expected = SystemIOPath.TrimEndingDirectorySeparator(path);

            var actual = CastleServicesTransactionIOPath.TrimEndingDirectorySeparator(path);

            Assert.That(actual, Is.EqualTo(expected));
        }

        [Test]
        [Platform("Win")]
        [TestCase(@"C:\temp\directory\")]
        [TestCase(@"C:\temp\directory\sub\")]
        [TestCase(@"C:\temp\file.txt")]
        public void TrimEndingDirectorySeparator_MatchesSystemIOPath_ForWindowsPaths(string path)
        {
            var expected = SystemIOPath.TrimEndingDirectorySeparator(path);

            var actual = CastleServicesTransactionIOPath.TrimEndingDirectorySeparator(path);

            Assert.That(actual, Is.EqualTo(expected));
        }
#endif

        [Test]
        [Platform("Win")]
#pragma warning disable CS3016 // Arrays as attribute arguments is not CLS-compliant
        // Drive.
        [TestCase(@"C:\", true, @"C:\", "")]
        [TestCase(@"\\?\C:\temp\file.txt", true, @"\\?\C:\", @"temp\file.txt")]
        [TestCase(@"\\?\C:\", true, @"\\?\C:\", "")]
        [TestCase(@"\\?\UNC\C:\file.txt", true, @"\\?\UNC\C:\", "file.txt")]
        // IPv6.
        [TestCase(@"\\[2001:db8::1]\share\file.txt", true, @"\\[2001:db8::1]\", @"share\file.txt")]
        // Server.
        [TestCase(@"\\?\UNC\server\share\file.txt", true, @"\\?\UNC\server\", @"share\file.txt")]
        // Relative.
        [TestCase("/", true, "/", "")]
        [TestCase(@"\", true, @"\", "")]
        [TestCase(@"\\", false, "", @"\\")]
        [TestCase("C:/temp/file.txt", false, "", "C:/temp/file.txt")]
#pragma warning restore CS3016 // Arrays as attribute arguments is not CLS-compliant
        public void IsRooted_GetPathRoot_AndGetPathWithoutRoot_HandleUncIpv6AndRootOnlyPaths(
            string path,
            bool expectedIsRooted,
            string expectedRoot,
            string expectedRemainder)
        {
            Assert.That(CastleServicesTransactionIOPath.IsRooted(path), Is.EqualTo(expectedIsRooted));
            Assert.That(CastleServicesTransactionIOPath.GetPathRoot(path), Is.EqualTo(expectedRoot));
            Assert.That(CastleServicesTransactionIOPath.GetPathWithoutRoot(path), Is.EqualTo(expectedRemainder));
        }

        [Test]
        // Single separator (endsWithSlash && secondLastIndex < 0).
        [TestCase("a/", "/")]
        [TestCase("/", "/")]
        // Trailing separator (endsWithSlash).
        [TestCase("/a/b/c/", "/a/b")]
        // No trailing separator.
        [TestCase("/a/b/c", "/a/b")]
        public void GetPathWithoutLastSegment_HandlesSegmentsAndTrailingSlashes(string path, string? expected)
        {
            Assert.That(CastleServicesTransactionIOPath.GetPathWithoutLastSegment(path), Is.EqualTo(expected));
        }

        [Test]
        [Platform("Win")]
        // Single separator (endsWithSlash && secondLastIndex < 0).
        [TestCase(@"\", @"\")]
        [TestCase(@"C:\", @"\")]
        // Trailing separator (endsWithSlash).
        [TestCase(@"\\?\C:\", @"\\?")]
        [TestCase(@"\\server\", @"\")]
        [TestCase(@"a/b\c/", "a/b")]
        // No trailing separator.
        [TestCase(@"C:\a", "C:")]
        [TestCase(@"a\b/c", @"a\b")]
        public void GetPathWithoutLastSegment_HandlesWindowsRootsAndMixedSeparators(string path, string expected)
        {
            Assert.That(CastleServicesTransactionIOPath.GetPathWithoutLastSegment(path), Is.EqualTo(expected));
        }

        [Test]
        // Trailing separator early return.
        [TestCase("directory/sub/")]
        [TestCase("/")]
        // LastIndexOfAny >= 0.
        [TestCase("directory/sub/file.bin")]
        [TestCase("directory/sub/report.txt")]
        public void GetFileName_MatchesSystemIOPath_ForCrossPlatformPaths(string path)
        {
            var expected = SystemIOPath.GetFileName(path);

            var actual = CastleServicesTransactionIOPath.GetFileName(path);

            Assert.That(actual, Is.EqualTo(expected));
        }

        [Test]
        [Platform("Win")]
        // Trailing separator early return ('\' then '/').
        [TestCase(@"\")]
        [TestCase(@"C:\")]
        [TestCase(@"\\?\C:\")]
        [TestCase(@"C:\temp\directory\")]
        [TestCase(@"C:\temp\directory/")]
        // LastIndexOfAny >= 0.
        [TestCase(@"C:\temp\report.txt")]
        [TestCase(@"C:\a/b\c")]
        public void GetFileName_MatchesSystemIOPath_ForWindowsPaths(string path)
        {
            var expected = SystemIOPath.GetFileName(path);

            var actual = CastleServicesTransactionIOPath.GetFileName(path);

            Assert.That(actual, Is.EqualTo(expected));
        }

        [Test]
        // lastPeriodIndex >= 0.
        [TestCase("directory/sub/file.bin")]
        [TestCase("directory/sub/report.txt")]
        [TestCase("directory/sub/archive.tar.gz")]
        [TestCase("directory/sub/.gitignore")]
        // lastPeriodIndex < 0.
        [TestCase("/")]
        public void GetFileNameWithoutExtension_MatchesSystemIOPath_ForCrossPlatformPaths(string path)
        {
            var expected = SystemIOPath.GetFileNameWithoutExtension(path);

            var actual = CastleServicesTransactionIOPath.GetFileNameWithoutExtension(path);

            Assert.That(actual, Is.EqualTo(expected));
        }

        [Test]
        [Platform("Win")]
        // lastPeriodIndex >= 0.
        [TestCase(@"C:\temp\report.txt")]
        [TestCase(@"C:\temp\archive.tar.gz")]
        [TestCase(@"C:\temp\.gitignore")]
        // lastPeriodIndex < 0.
        [TestCase(@"\")]
        [TestCase(@"C:\")]
        [TestCase(@"\\?\C:\")]
        public void GetFileNameWithoutExtension_MatchesSystemIOPath_ForWindowsPaths(string path)
        {
            var expected = SystemIOPath.GetFileNameWithoutExtension(path);

            var actual = CastleServicesTransactionIOPath.GetFileNameWithoutExtension(path);

            Assert.That(actual, Is.EqualTo(expected));
        }

        [Test]
        // Has extension (true).
        [TestCase("directory/sub/report.txt", true)]
        [TestCase("directory/sub/archive.tar.gz", true)]
        // No extension (false).
        [TestCase("directory/sub/README", false)]
        [TestCase("directory/sub/", false)]
        [TestCase("/", false)]
        public void HasExtension_ReturnsExpectedResult_ForCrossPlatformPaths(string path, bool expected)
        {
            Assert.That(CastleServicesTransactionIOPath.HasExtension(path), Is.EqualTo(expected));
        }

        [Test]
        [Platform("Win")]
        // Has extension (true).
        [TestCase(@"C:\temp\report.txt", true)]
        [TestCase(@"C:\temp\archive.tar.gz", true)]
        // No extension (false).
        [TestCase(@"C:\temp\README", false)]
        [TestCase(@"C:\temp\directory\", false)]
        [TestCase(@"\", false)]
        [TestCase(@"C:\", false)]
        [TestCase(@"\\?\C:\", false)]
        public void HasExtension_ReturnsExpectedResult_ForWindowsPaths(string path, bool expected)
        {
            Assert.That(CastleServicesTransactionIOPath.HasExtension(path), Is.EqualTo(expected));
        }

        [Test]
        // lastPeriodIndex >= 0.
        [TestCase("directory/sub/file.bin")]
        [TestCase("directory/sub/report.txt")]
        [TestCase("directory/sub/archive.tar.gz")]
        [TestCase("directory/sub/.gitignore")]
        // lastPeriodIndex < 0.
        [TestCase("directory/sub/README")]
        [TestCase("/")]
        public void GetExtension_MatchesSystemIOPath_ForCrossPlatformPaths(string path)
        {
            var expected = SystemIOPath.GetExtension(path);

            var actual = CastleServicesTransactionIOPath.GetExtension(path);

            Assert.That(actual, Is.EqualTo(expected));
        }

        [Test]
        [Platform("Win")]
        // lastPeriodIndex >= 0.
        [TestCase(@"C:\temp\report.txt")]
        [TestCase(@"C:\temp\archive.tar.gz")]
        [TestCase(@"C:\temp\.gitignore")]
        // lastPeriodIndex < 0.
        [TestCase(@"C:\temp\README")]
        [TestCase(@"\")]
        [TestCase(@"C:\")]
        [TestCase(@"\\?\C:\")]
        public void GetExtension_MatchesSystemIOPath_ForWindowsPaths(string path)
        {
            var expected = SystemIOPath.GetExtension(path);

            var actual = CastleServicesTransactionIOPath.GetExtension(path);

            Assert.That(actual, Is.EqualTo(expected));
        }

        [Test]
#pragma warning disable CS3016 // Arrays as attribute arguments is not CLS-compliant
        [TestCase(null)]
        [TestCase("")]
#pragma warning restore CS3016 // Arrays as attribute arguments is not CLS-compliant
        public void GetExtension_ThrowsForNullOrEmpty_UnlikeSystemIOPath(string? path)
        {
            Assert.Throws<ArgumentException>(
                () => CastleServicesTransactionIOPath.GetExtension(path!));
        }

        [Test]
        public void GetRandomFileName_MatchesSystemIOPathFormat()
        {
            var randomFileName = CastleServicesTransactionIOPath.GetRandomFileName();

            Assert.That(randomFileName, Is.Not.Null.And.Not.Empty);
            Assert.That(randomFileName, Has.Length.EqualTo(SystemIOPath.GetRandomFileName().Length));
        }

        [Test]
        public void InvalidChars_MatchSystemIOPath()
        {
            Assert.That(CastleServicesTransactionIOPath.GetInvalidPathChars(), Is.EqualTo(SystemIOPath.GetInvalidPathChars()));
            Assert.That(CastleServicesTransactionIOPath.GetInvalidFileNameChars(), Is.EqualTo(SystemIOPath.GetInvalidFileNameChars()));
        }

        [Test]
#pragma warning disable CS3016 // Arrays as attribute arguments is not CLS-compliant
        [TestCase(null)]
        [TestCase("")]
#pragma warning restore CS3016 // Arrays as attribute arguments is not CLS-compliant
        public void PathQueryMethods_ThrowOnNullOrEmpty(string? path)
        {
            Assert.Throws<ArgumentException>(
                () => CastleServicesTransactionIOPath.NormalizeDirectorySeparatorChars(path!));
            Assert.Throws<ArgumentException>(
                () => CastleServicesTransactionIOPath.GetPathRoot(path!));
            Assert.Throws<ArgumentException>(
                () => CastleServicesTransactionIOPath.GetPathWithoutLastSegment(path!));
            Assert.Throws<ArgumentException>(
                () => CastleServicesTransactionIOPath.GetFileName(path!));
            Assert.Throws<ArgumentException>(
                () => CastleServicesTransactionIOPath.GetFileNameWithoutExtension(path!));
            Assert.Throws<ArgumentException>(
                () => CastleServicesTransactionIOPath.HasExtension(path!));
        }
    }
}
