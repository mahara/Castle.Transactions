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

#if NET
using System.Runtime.Versioning;
#endif

using Castle.Services.Transaction.IO;

using NUnit.Framework;

namespace Castle.Services.Transaction.Tests
{
    [TestFixture]
    [Platform("Win")]
#if NET
    [SupportedOSPlatform("windows")]
#endif
    public class FileTransactions_Directory_Tests
    {
        private const string TestFixtureDirectoryName = nameof(FileTransactions_Directory_Tests);
        private const string TestDirectoryName = "testing";

        private static readonly object _lock = new();

        private readonly List<string> _pathsCreated = new();

        private bool _lockTaken;

        private string _testFixtureRootDirectoryPath;
        private string _testFixtureDirectoryPath;
        private string _testDirectoryPath;

        private static bool IsTxFSupported => Environment.OSVersion.Version.Major >= 6;

        [OneTimeSetUp]
        public void OneTimeSetUp()
        {
            _testFixtureRootDirectoryPath = TestContext.CurrentContext.TestDirectory;
            _testFixtureDirectoryPath = _testFixtureRootDirectoryPath.Combine(TestFixtureDirectoryName);
            _testDirectoryPath = _testFixtureDirectoryPath.Combine(TestDirectoryName);

            //  TODO:   Remove this workaround in future NUnit3TestAdapter version (4.x).
            Directory.SetCurrentDirectory(_testFixtureRootDirectoryPath);
        }

        [SetUp]
        public void SetUp()
        {
            Monitor.Enter(_lock, ref _lockTaken);

            if (Directory.Exists(_testFixtureDirectoryPath))
            {
                Directory.Delete(_testFixtureDirectoryPath, true);
            }

            _pathsCreated.Clear();
        }

        [TearDown]
        public void TearDown()
        {
            try
            {
                foreach (var path in _pathsCreated)
                {
                    if (File.Exists(path))
                    {
                        File.Delete(path);
                    }
                    else if (Directory.Exists(path))
                    {
                        Directory.Delete(path, true);
                    }
                }

                if (Directory.Exists(_testFixtureDirectoryPath))
                {
                    Directory.Delete(_testFixtureDirectoryPath, true);
                }
            }
            finally
            {
                if (_lockTaken)
                {
                    Monitor.Exit(_lock);

                    _lockTaken = false;
                }
            }
        }

        [Test]
        public void NoCommitMeansNoDirectory()
        {
            if (!IsTxFSupported)
            {
                Assert.Ignore("TxF not supported.");

                return;
            }

            var directoryPath = _testDirectoryPath;

            Assert.That(Directory.Exists(directoryPath), Is.False);

            using (var txF = new FileTransaction())
            {
                txF.Begin();

                ((IDirectoryAdapter) txF).Create(directoryPath);
            }

            Assert.That(Directory.Exists(directoryPath), Is.False);
        }

        [Test]
        public void NonExistentDirectory()
        {
            if (!IsTxFSupported)
            {
                Assert.Ignore("TxF not supported.");

                return;
            }

            var directoryPath = "existing";

            Assert.That(Directory.Exists(directoryPath), Is.False);

            using (var txF = new FileTransaction())
            {
                txF.Begin();

                var da = (IDirectoryAdapter) txF;

                Assert.That(da.Exists("/hahaha"), Is.False);
                Assert.That(da.Exists("another_non_existent"), Is.False);

                da.Create(directoryPath);

                Assert.That(da.Exists(directoryPath));
            }

            // No commit.
            Assert.That(Directory.Exists(directoryPath), Is.False);
        }

        [Test]
        [Description("We are not in a distributed transaction if there is no transaction scope.")]
        public void NotUsingTransactionScopeIsNotDistributedAboveNegated()
        {
            if (!IsTxFSupported)
            {
                Assert.Ignore("TxF not supported.");

                return;
            }

            using (var txF = new FileTransaction("not_distributed_transaction"))
            {
                txF.Begin();

                Assert.That(txF.IsAmbient, Is.False);

                txF.Commit();
            }
        }

        [Test]
        public void ExistingDirectoryWithTrailingBackslash()
        {
            if (!IsTxFSupported)
            {
                Assert.Ignore("TxF not supported.");

                return;
            }

            // https://learn.microsoft.com/en-us/windows/win32/api/fileapi/nf-fileapi-findfirstfileexw
            // https://learn.microsoft.com/en-us/windows/win32/api/fileapi/nf-fileapi-findfirstfileexa
            // An attempt to open a search with a trailing backslash always fails.
            // So I need to make it succeed.
            using (var txF = new FileTransaction())
            {
                txF.Begin();

                var da = (IDirectoryAdapter) txF;

                da.Create("something");

                Assert.That(da.Exists(@"something"));
                Assert.That(da.Exists(@"something\"));
            }
        }

        [Test]
        public void CreatingDirectoryInTransactionAndCommittingMeansExistsAfter()
        {
            if (!IsTxFSupported)
            {
                Assert.Ignore("TxF not supported.");

                return;
            }

            var directoryPath = _testDirectoryPath;

            Assert.That(Directory.Exists(directoryPath), Is.False);

            using (var txF = new FileTransaction())
            {
                txF.Begin();

                ((IDirectoryAdapter) txF).Create(directoryPath);

                txF.Commit();
            }

            Assert.That(Directory.Exists(directoryPath));

            Directory.Delete(directoryPath);
        }

        [Test]
        public void CanCreateAndFindDirectoryWithinTransaction()
        {
            if (!IsTxFSupported)
            {
                Assert.Ignore("TxF not supported.");

                return;
            }

            var directoryPath = "something";

            Assert.That(Directory.Exists(directoryPath), Is.False);

            using (var txF = new FileTransaction("can_create_and_find_directory"))
            {
                txF.Begin();

                Assert.That(((IDirectoryAdapter) txF).Exists(directoryPath), Is.False);

                ((IDirectoryAdapter) txF).Create(directoryPath);

                Assert.That(((IDirectoryAdapter) txF).Exists(directoryPath));

                txF.Rollback();
            }
        }

        [Test]
        public void CanCreateDirectoryNLengthsDownInNonExistentDirectory()
        {
            if (!IsTxFSupported)
            {
                Assert.Ignore("TxF not supported.");

                return;
            }

            var directoryPath = "testing/apa/apa2";

            Assert.That(Directory.Exists(directoryPath), Is.False);

            using (var txF = new FileTransaction())
            {
                txF.Begin();

                ((IDirectoryAdapter) txF).Create(directoryPath);

                txF.Commit();
            }

            _pathsCreated.Add("testing");

            Assert.That(Directory.Exists(directoryPath));

            Directory.Delete(directoryPath);
        }

        [Test]
        public void CanDeleteNonRecursivelyEmptyDirectory()
        {
            if (!IsTxFSupported)
            {
                Assert.Ignore("TxF not supported.");

                return;
            }

            // 1. Create a directory.
            var directoryPath = _testFixtureDirectoryPath.CombineAssert(TestDirectoryName);

            // 2. Test it.
            using (var txF = new FileTransaction("can_delete_empty_directory"))
            {
                IDirectoryAdapter da = txF;

                txF.Begin();

                Assert.That(da.Delete(directoryPath, false), "Successfully deleted.");

                txF.Commit();
            }
        }

        [Test]
        public void CanDeleteDirectoryRecursively()
        {
            if (!IsTxFSupported)
            {
                Assert.Ignore("TxF not supported.");

                return;
            }

            // 1. Create directories.
            var directoryPath = _testDirectoryPath;
            Directory.CreateDirectory(directoryPath);
            Directory.CreateDirectory(directoryPath.Combine("one"));
            Directory.CreateDirectory(directoryPath.Combine("two"));
            Directory.CreateDirectory(directoryPath.Combine("three"));

            // 2. Write contents.
            File.WriteAllLines(directoryPath.Combine("one").Combine("fileone"), new[] { "Hello world", "second line" });
            File.WriteAllLines(directoryPath.Combine("one").Combine("filetwo"), new[] { "two", "second line" });
            File.WriteAllLines(directoryPath.Combine("two").Combine("filethree"), new[] { "three", "second line" });

            // 3. Test them.
            using (var txF = new FileTransaction())
            {
                txF.Begin();

                Assert.That(((IDirectoryAdapter) txF).Delete(directoryPath, true));

                txF.Commit();
            }

            Assert.That(Directory.Exists(directoryPath), Is.False);
        }

        [Test]
        public void CanNotDeleteNonRecursivelyNonEmptyDirectory()
        {
            if (!IsTxFSupported)
            {
                Assert.Ignore("TxF not supported.");

                return;
            }

            // 1. Create a directory and a file.
            var directoryPath = _testFixtureDirectoryPath.CombineAssert(TestDirectoryName);
            var filePath = directoryPath.Combine("file");
            File.WriteAllText(filePath, "hello");

            // 2. Test them.
            using (var txF = new FileTransaction("can_not_delete_non_empty_directory"))
            {
                IDirectoryAdapter da = txF;

                txF.Begin();

                Assert.That(da.Delete(directoryPath, false), Is.False,
                            "Did not delete non-empty directory.");

                IFileAdapter fa = txF;

                fa.Delete(filePath);

                Assert.That(da.Delete(directoryPath, false),
                            "After deleting the file in the directory, the directory is also deleted.");

                txF.Commit();
            }
        }

        [Test]
        public void Exists_ReturnsFalseForExistingFile()
        {
            if (!IsTxFSupported)
            {
                Assert.Ignore("TxF not supported.");

                return;
            }

            var directoryPath = _testFixtureDirectoryPath.CombineAssert(TestDirectoryName);
            var filePath = directoryPath.Combine("file");
            File.WriteAllText(filePath, "hello");

            using (var txF = new FileTransaction("directory_exists_false_for_file"))
            {
                txF.Begin();

                Assert.That(((IDirectoryAdapter) txF).Exists(filePath), Is.False);

                txF.Rollback();
            }
        }

        [Test]
        public void Create_ThrowsWhenFileExistsAtPath()
        {
            if (!IsTxFSupported)
            {
                Assert.Ignore("TxF not supported.");

                return;
            }

            var directoryPath = _testFixtureDirectoryPath.CombineAssert(TestDirectoryName);
            var filePath = directoryPath.Combine("file");
            File.WriteAllText(filePath, "hello");

            using (var txF = new FileTransaction("directory_create_fails_for_existing_file"))
            {
                txF.Begin();

                var ex = Assert.Throws<TransactionException>(() => ((IDirectoryAdapter) txF).Create(filePath));

                Assert.That(ex?.InnerException?.HResult, Is.EqualTo(unchecked((int) 0x800700B7))); // ERROR_ALREADY_EXISTS
            }
        }

        [Test]
        public void Move_ThrowsDirectoryNotFoundForExistingFile()
        {
            if (!IsTxFSupported)
            {
                Assert.Ignore("TxF not supported.");

                return;
            }

            var directoryPath = _testFixtureDirectoryPath.CombineAssert(TestDirectoryName);
            var filePath = directoryPath.Combine("file");
            var newDirectoryPath = directoryPath.Combine("moved");
            File.WriteAllText(filePath, "hello");

            using (var txF = new FileTransaction("directory_move_fails_for_existing_file"))
            {
                txF.Begin();

                Assert.Throws<DirectoryNotFoundException>(() =>
                    ((IDirectoryAdapter) txF).Move(filePath, newDirectoryPath));

                Assert.That(File.Exists(filePath), Is.True);
                Assert.That(Directory.Exists(newDirectoryPath), Is.False);
            }
        }
    }
}
