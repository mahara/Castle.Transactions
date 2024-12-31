#region License
// Copyright (c) 2004-2025 Castle Project - https://www.castleproject.org/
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

#if NET7_0_OR_GREATER
using System.Transactions;
#endif

using NUnit.Framework;

namespace Castle.Services.Transaction.Tests
{
    [SetUpFixture]
    public class TransactionTestsSetUpFixture
    {
        [OneTimeSetUp]
        public void OneTimeSetUp()
        {
            //
            //  NOTE:   .NET 7.0 introduces Windows-only distributed transaction support.
            //          It still does not support cross-platform distributed transactions;
            //          otherwise, it throws System.PlatformNotSupportedException on non-Windows platforms:
            //              This platform does not support distributed transactions.
            //          -   https://github.com/dotnet/runtime/issues/715
            //              -   https://github.com/dotnet/runtime/pull/72051
            //          -   https://github.com/dotnet/runtime/issues/71769
            //          -   https://github.com/dotnet/runtime/issues/80777
            //

#if NET7_0_OR_GREATER
            //
            //  NOTE:   Enabled implicit distributed transactions by default on Windows for .NET 7.0 and later versions, restoring .NET Framework behavior.
            //
            if (OperatingSystem.IsWindows())
            {
                TransactionManager.ImplicitDistributedTransactions = true;
            }
#endif
        }
    }
}
