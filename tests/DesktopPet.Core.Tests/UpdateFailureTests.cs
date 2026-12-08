using DesktopPet.Core.Update;
using Shouldly;
using Xunit;

namespace DesktopPet.Core.Tests
{
    public sealed class UpdateFailureTests
    {
        [Fact] public void NotInstalled() =>
            UpdateFailure.Classify(new Fake.NotInstalledException()).ShouldBe(UpdateFailureKind.NotInstalled);
        [Fact] public void Checksum() =>
            UpdateFailure.Classify(new Fake.ChecksumFailedException()).ShouldBe(UpdateFailureKind.VerificationFailed);
        [Fact] public void Lock() =>
            UpdateFailure.Classify(new Fake.AcquireLockFailedException()).ShouldBe(UpdateFailureKind.Locked);
        [Fact] public void Http() =>
            UpdateFailure.Classify(new HttpRequestException("x")).ShouldBe(UpdateFailureKind.Offline);
        [Fact] public void Wrapped_http_is_offline() =>
            UpdateFailure.Classify(new InvalidOperationException("w", new HttpRequestException("x"))).ShouldBe(UpdateFailureKind.Offline);
        [Fact] public void Wrapped_checksum_is_verification() =>
            UpdateFailure.Classify(new InvalidOperationException("w", new Fake.ChecksumFailedException())).ShouldBe(UpdateFailureKind.VerificationFailed);
        [Fact] public void Timeout_is_offline() =>
            UpdateFailure.Classify(new TaskCanceledException()).ShouldBe(UpdateFailureKind.Offline);
        [Fact] public void Socket_is_offline() =>
            UpdateFailure.Classify(new System.Net.Sockets.SocketException()).ShouldBe(UpdateFailureKind.Offline);
        [Fact] public void Unknown_is_other() =>
            UpdateFailure.Classify(new InvalidOperationException("boom")).ShouldBe(UpdateFailureKind.Other);

        // Real Velopack 1.2.161 exception FullNames recorded in 08-VELOPACK-API.md (stand-ins with identical names).
        [Fact] public void Real_velopack_names_classify()
        {
            UpdateFailure.Classify(new Velopack.Exceptions.NotInstalledException()).ShouldBe(UpdateFailureKind.NotInstalled);
            UpdateFailure.Classify(new Velopack.Exceptions.ChecksumFailedException()).ShouldBe(UpdateFailureKind.VerificationFailed);
            UpdateFailure.Classify(new Velopack.Exceptions.AcquireLockFailedException()).ShouldBe(UpdateFailureKind.Locked);
        }
    }
}

namespace Velopack.Exceptions
{
    // Test-only stand-ins; Core.Tests does not reference the Velopack package.
    public sealed class NotInstalledException : Exception { }
    public sealed class ChecksumFailedException : Exception { }
    public sealed class AcquireLockFailedException : Exception { }
}

namespace DesktopPet.Core.Tests.Fake
{
    public sealed class NotInstalledException : Exception { }
    public sealed class ChecksumFailedException : Exception { }
    public sealed class AcquireLockFailedException : Exception { }
}
