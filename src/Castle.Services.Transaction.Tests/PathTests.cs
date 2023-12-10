#region License
// Copyright (c) 2004-2023 Castle Project - https://www.castleproject.org/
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
            var fileUriPath = CastleServicesTransactionIOPath.GetFullPath(@"file:///C:/temp/file.txt");

            Assert.That(uncFullPath, Does.EndWith(@"localhost\share\file.txt"));
            Assert.That(fileUriPath, Is.EqualTo(@"C:\temp\file.txt").IgnoreCase);
        }

        [Test]
        [Platform("Win")]
        public void GetFullPathExtended_NullPath_ThrowsArgumentNullException()
        {
            Assert.Throws<ArgumentNullException>(
                () => CastleServicesTransactionIOPath.GetFullPathExtended(null));
        }

        [Test]
        [Platform("Win")]
        [TestCase(@"C:\", @"\\?\C:\")]
        [TestCase(@"C:\temp\dir\", @"\\?\C:\temp\dir")]
        [TestCase(@"\\server\share\dir\", @"\\?\UNC\server\share\dir")]
        [TestCase(@"\\?\UNC\server\share\dir", @"\\?\UNC\server\share\dir")]
        [TestCase(@"\\?\C:\temp\dir", @"\\?\C:\temp\dir")]
        public void GetFullPathExtended_HandlesDriveRoot_Paths_AndUncPrefixes(string? path, string? expected)
        {
            var actual = CastleServicesTransactionIOPath.GetFullPathExtended(path);

            Assert.That(actual, Is.EqualTo(expected));
        }

        [Test]
        [TestCase("/a/b/c", "/a/b")]
        [TestCase("/a/b/c/", "/a/b")]
        [TestCase("a/", "/")]
        [TestCase("/", "/")]
        public void GetPathWithoutLastSegment_HandlesSegmentsAndTrailingSlashes(string? path, string? expected)
        {
            Assert.That(CastleServicesTransactionIOPath.GetPathWithoutLastSegment(path), Is.EqualTo(expected));
        }

        [Test]
        [TestCase("directory/sub/file.bin")]
        [TestCase("directory/sub/report.txt")]
        [TestCase("directory/sub/")]
        public void GetFileName_MatchesSystemIOPath_ForCrossPlatformPaths(string? path)
        {
            var expected = SystemIOPath.GetFileName(path);

            var actual = CastleServicesTransactionIOPath.GetFileName(path);

            Assert.That(actual, Is.EqualTo(expected));
        }

        [Test]
        [Platform("Win")]
        [TestCase(@"C:\temp\report.txt")]
        [TestCase(@"C:\temp\directory\")]
        public void GetFileName_MatchesSystemIOPath_ForWindowsPaths(string? path)
        {
            var expected = SystemIOPath.GetFileName(path);

            var actual = CastleServicesTransactionIOPath.GetFileName(path);

            Assert.That(actual, Is.EqualTo(expected));
        }

        [Test]
        [TestCase("directory/sub/file.bin")]
        [TestCase("directory/sub/report.txt")]
        [TestCase("directory/sub/archive.tar.gz")]
        [TestCase("directory/sub/.gitignore")]
        public void GetFileNameWithoutExtension_MatchesSystemIOPath_ForCrossPlatformPaths(string? path)
        {
            var expected = SystemIOPath.GetFileNameWithoutExtension(path);

            var actual = CastleServicesTransactionIOPath.GetFileNameWithoutExtension(path);

            Assert.That(actual, Is.EqualTo(expected));
        }

        [Test]
        [Platform("Win")]
        [TestCase(@"C:\temp\report.txt")]
        [TestCase(@"C:\temp\archive.tar.gz")]
        [TestCase(@"C:\temp\.gitignore")]
        public void GetFileNameWithoutExtension_MatchesSystemIOPath_ForWindowsPaths(string? path)
        {
            var expected = SystemIOPath.GetFileNameWithoutExtension(path);

            var actual = CastleServicesTransactionIOPath.GetFileNameWithoutExtension(path);

            Assert.That(actual, Is.EqualTo(expected));
        }

        [Test]
        [TestCase("directory/sub/report.txt", true)]
        [TestCase("directory/sub/archive.tar.gz", true)]
        [TestCase("directory/sub/README", false)]
        [TestCase("directory/sub/", false)]
        public void HasExtension_ReturnsExpectedResult_ForCrossPlatformPaths(string? path, bool expected)
        {
            Assert.That(CastleServicesTransactionIOPath.HasExtension(path), Is.EqualTo(expected));
        }

        [Test]
        [Platform("Win")]
        [TestCase(@"C:\temp\report.txt", true)]
        [TestCase(@"C:\temp\archive.tar.gz", true)]
        [TestCase(@"C:\temp\README", false)]
        [TestCase(@"C:\temp\directory\", false)]
        public void HasExtension_ReturnsExpectedResult_ForWindowsPaths(string? path, bool expected)
        {
            Assert.That(CastleServicesTransactionIOPath.HasExtension(path), Is.EqualTo(expected));
        }

        [Test]
        [TestCase("directory/sub/report.txt")]
        [TestCase("directory/sub/archive.tar.gz")]
        [TestCase("directory/sub/README")]
        [TestCase("directory/sub/.gitignore")]
        [TestCase("directory/sub/file.bin")]
        public void GetExtension_MatchesSystemIOPath_ForCrossPlatformPaths(string? path)
        {
            var expected = SystemIOPath.GetExtension(path);

            var actual = CastleServicesTransactionIOPath.GetExtension(path);

            Assert.That(actual, Is.EqualTo(expected));
        }

        [Test]
        [Platform("Win")]
        [TestCase(@"C:\temp\report.txt")]
        [TestCase(@"C:\temp\archive.tar.gz")]
        [TestCase(@"C:\temp\README")]
        [TestCase(@"C:\temp\.gitignore")]
        public void GetExtension_MatchesSystemIOPath_ForWindowsPaths(string? path)
        {
            var expected = SystemIOPath.GetExtension(path);

            var actual = CastleServicesTransactionIOPath.GetExtension(path);

            Assert.That(actual, Is.EqualTo(expected));
        }

        [Test]
#pragma warning disable CS3016 // Arrays as attribute arguments is not CLS-compliant
        [TestCase(null)]
#pragma warning restore CS3016 // Arrays as attribute arguments is not CLS-compliant
        [TestCase("")]
        public void GetExtension_ThrowsForNullOrEmpty_UnlikeSystemIOPath(string? path)
        {
            Assert.Throws<ArgumentException>(
                () => CastleServicesTransactionIOPath.GetExtension(path));
        }

        [Test]
        [TestCase("a/b\\c", "a/b/c")]
        [TestCase("  a/b/c  ", "a/b/c")]
        public void NormalizeDirectorySeparatorChars_ReplacesSeparatorsAndTrimsSpaces(string? path, string expected)
        {
            var normalized = CastleServicesTransactionIOPath.NormalizeDirectorySeparatorChars(path);
            var expectedNormalized = expected.Replace('\\', CastleServicesTransactionIOPath.DirectorySeparatorChar)
                                             .Replace('/', CastleServicesTransactionIOPath.DirectorySeparatorChar);

            Assert.That(normalized, Is.EqualTo(expectedNormalized));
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
        [Platform("Win")]
        [TestCase(@"C:\temp\directory\", @"C:\temp\directory")]
        [TestCase(@"C:\", "C:")]
        public void TrimEndingDirectorySeparator_TrimsTrailingSeparators_IncludingRoot(string path, string expected)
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
#pragma warning disable CS3016
        [TestCase(null)]
#pragma warning restore CS3016
        [TestCase("")]
        public void PathQueryMethods_ThrowOnNullOrEmpty(string? path)
        {
            Assert.Throws<ArgumentException>(
                () => CastleServicesTransactionIOPath.GetFileName(path));
            Assert.Throws<ArgumentException>(
                () => CastleServicesTransactionIOPath.GetFileNameWithoutExtension(path));
            Assert.Throws<ArgumentException>(
                () => CastleServicesTransactionIOPath.HasExtension(path));
            Assert.Throws<ArgumentException>(
                () => CastleServicesTransactionIOPath.GetPathRoot(path));
            Assert.Throws<ArgumentException>(
                () => CastleServicesTransactionIOPath.GetPathWithoutLastSegment(path));
            Assert.Throws<ArgumentException>(
                () => CastleServicesTransactionIOPath.NormalizeDirectorySeparatorChars(path));
        }
    }
}
