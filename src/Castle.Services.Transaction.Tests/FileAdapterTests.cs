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
    public class FileAdapterTests
    {
        [Test]
        public void ConstructorUseTransactions()
        {
            var fa = new FileAdapter();

            Assert.That(fa.UseTransactions);
        }

        [Test]
#pragma warning disable CS3016 // Arrays as attribute arguments is not CLS-compliant
        [TestCase(null)]
        [TestCase("")]
#pragma warning restore CS3016 // Arrays as attribute arguments is not CLS-compliant
        public void Exists_NullOrEmptyFilePath_ReturnsFalse(string? filePath)
        {
            var fa = new FileAdapter();

            Assert.That(fa.Exists(filePath), Is.False);
        }
    }
}
