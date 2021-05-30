using System;

using NUnit.Framework;

using CastleServicesTransactionIOPath = Castle.Services.Transaction.IO.Path;
using SystemIOPath = System.IO.Path;

namespace Castle.Services.Transaction.Tests
{
    [TestFixture]
    public class PathTests
    {
        [Test]
        [TestCase(@"C:\temp\report.txt")]
        [TestCase(@"C:\temp\archive.tar.gz")]
        [TestCase(@"C:\temp\README")]
        [TestCase(@"C:\temp\.gitignore")]
        public void GetExtension_MatchesSystemIOPath_ForWindowsPaths(string path)
        {
            var expected = SystemIOPath.GetExtension(path);

            var actual = CastleServicesTransactionIOPath.GetExtension(path);

            Assert.That(actual, Is.EqualTo(expected));
        }

        [Test]
        [TestCase(@"C:\temp\report.txt")]
        [TestCase(@"C:\temp\folder\")]
        public void GetFileName_MatchesSystemIOPath_ForWindowsPaths(string path)
        {
            var expected = SystemIOPath.GetFileName(path);

            var actual = CastleServicesTransactionIOPath.GetFileName(path);

            Assert.That(actual, Is.EqualTo(expected));
        }

        [Test]
        [TestCase(@"C:\temp\report.txt")]
        [TestCase(@"C:\temp\archive.tar.gz")]
        [TestCase(@"C:\temp\.gitignore")]
        public void GetFileNameWithoutExtension_MatchesSystemIOPath_ForWindowsPaths(string path)
        {
            var expected = SystemIOPath.GetFileNameWithoutExtension(path);

            var actual = CastleServicesTransactionIOPath.GetFileNameWithoutExtension(path);

            Assert.That(actual, Is.EqualTo(expected));
        }

        [Test]
        public void InvalidChars_MatchSystemIOPath()
        {
            Assert.That(CastleServicesTransactionIOPath.GetInvalidPathChars(), Is.EqualTo(SystemIOPath.GetInvalidPathChars()));
            Assert.That(CastleServicesTransactionIOPath.GetInvalidFileNameChars(), Is.EqualTo(SystemIOPath.GetInvalidFileNameChars()));
        }

        [Test]
        public void GetRandomFileName_MatchesSystemIOPathFormat()
        {
            var randomFileName = CastleServicesTransactionIOPath.GetRandomFileName();

            Assert.That(randomFileName, Is.Not.Null.And.Not.Empty);
            Assert.That(randomFileName, Has.Length.EqualTo(SystemIOPath.GetRandomFileName().Length));
        }

#pragma warning disable CS3016 // Arrays as attribute arguments is not CLS-compliant
        [TestCase(null)]
#pragma warning restore CS3016 // Arrays as attribute arguments is not CLS-compliant
        [TestCase("")]
        public void GetExtension_ThrowsForNullOrEmpty_UnlikeSystemIOPath(string path)
        {
            Assert.Throws<ArgumentException>(
                () => CastleServicesTransactionIOPath.GetExtension(path));
        }

        [Test]
        public void GetFullPath_HandlesUncPrefix_AndFileUri()
        {
            var uncFullPath = CastleServicesTransactionIOPath.GetFullPath(@"\\?\UNC\localhost\share\file.txt");
            var fileUriPath = CastleServicesTransactionIOPath.GetFullPath(@"file:///C:/temp/file.txt");

            Assert.That(uncFullPath, Does.EndWith(@"localhost\share\file.txt"));
            Assert.That(fileUriPath, Is.EqualTo(@"C:\temp\file.txt").IgnoreCase);
        }

        [Test]
        [TestCase(@"C:\temp\report.txt", true)]
        [TestCase(@"C:\temp\archive.tar.gz", true)]
        [TestCase(@"C:\temp\README", false)]
        [TestCase(@"C:\temp\folder\", false)]
        public void HasExtension_ReturnsExpectedResult_ForWindowsPaths(string path, bool expected)
        {
            Assert.That(CastleServicesTransactionIOPath.HasExtension(path), Is.EqualTo(expected));
        }

        [TestCase("/a/b/c", "/a/b")]
        [TestCase("/a/b/c/", "/a/b")]
        [TestCase("a/", "/")]
        [TestCase("/", "/")]
        public void GetPathWithoutLastSegment_HandlesSegmentsAndTrailingSlashes(string path, string expected)
        {
            Assert.That(CastleServicesTransactionIOPath.GetPathWithoutLastSegment(path), Is.EqualTo(expected));
        }

        [TestCase("a/b\\c", "a/b/c")]
        [TestCase("  a/b/c  ", "a/b/c")]
        public void NormalizeDirectorySeparatorChars_ReplacesSeparatorsAndTrimsSpaces(string path, string expected)
        {
            var normalized = CastleServicesTransactionIOPath.NormalizeDirectorySeparatorChars(path);
            var expectedNormalized = expected.Replace('\\', CastleServicesTransactionIOPath.DirectorySeparatorChar)
                                             .Replace('/', CastleServicesTransactionIOPath.DirectorySeparatorChar);

            Assert.That(normalized, Is.EqualTo(expectedNormalized));
        }

#pragma warning disable CS3016
        [TestCase(null)]
#pragma warning restore CS3016
        [TestCase("")]
        public void PathQueryMethods_ThrowOnNullOrEmpty(string path)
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
