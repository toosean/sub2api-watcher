using Sub2ApiWatcher.Core.Accounts;
using Sub2ApiWatcher.Core.Providers;

namespace Sub2ApiWatcher.Core.Tests;

public sealed class MockUsageProviderTests
{
    [Fact]
    public async Task GetUsageAsync_ReturnsStableValuesForSameAccount()
    {
        var provider = new MockUsageProvider();
        var account = new ApiAccount("mock-primary", "Mock Primary", "mock", new AccountSecret("dev-key"));

        var first = await provider.GetUsageAsync(account, CancellationToken.None);
        var second = await provider.GetUsageAsync(account, CancellationToken.None);

        Assert.Equal(first.Cost, second.Cost);
        Assert.Equal(first.Tokens, second.Tokens);
        Assert.Equal(first.Requests, second.Requests);
        Assert.Equal(first.Progress?.Limit, second.Progress?.Limit);
        Assert.Equal("mock-primary", first.Account.Id);
    }
}
