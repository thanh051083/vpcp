using Microsoft.Extensions.Localization;
using Moq;

namespace VPCP.Tests.Helpers;

/// <summary>
/// Provides a reusable mock IStringLocalizer that returns the key as the localized value.
/// Used in controller unit tests where the exact localized string is irrelevant —
/// only the behavior (e.g. redirect, model state) is being tested.
/// </summary>
public static class LocalizerHelper
{
    /// <summary>
    /// Creates a Mock&lt;IStringLocalizer&lt;T&gt;&gt; that returns the resource key as its value
    /// for any key lookup (with or without format arguments).
    /// </summary>
    public static IStringLocalizer<T> CreateMock<T>()
    {
        var mock = new Mock<IStringLocalizer<T>>();

        // Match any key (with no args)
        mock.Setup(l => l[It.IsAny<string>()])
            .Returns((string key) => new LocalizedString(key, key));

        // Match any key with args (format string indexer)
        mock.Setup(l => l[It.IsAny<string>(), It.IsAny<object[]>()])
            .Returns((string key, object[] args) => new LocalizedString(key, key));

        return mock.Object;
    }
}
