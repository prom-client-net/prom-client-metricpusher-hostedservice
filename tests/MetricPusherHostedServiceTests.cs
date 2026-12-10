using System.Threading;
using System.Threading.Tasks;

namespace Prometheus.Client.MetricPusher.HostedService.Tests;

public class MetricPusherHostedServiceTests
{
    [Fact]
    public async Task WithDefaultInterval_PushMetricPeriodically()
    {
        var pusher = new CountingPusher();
        var hostedService = new MetricPusherHostedService(pusher);

        await hostedService.StartAsync(CancellationToken.None);
        await WaitForPeriodicPushAsync(pusher);
        await hostedService.StopAsync(CancellationToken.None);

        Assert.Equal(3, pusher.PushCount);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(5)]
    public async Task WithGivenInterval_PushMetricPeriodically(int seconds)
    {
        var pusher = new CountingPusher();
        var hostedService = new MetricPusherHostedService(pusher, TimeSpan.FromSeconds(seconds));

        await hostedService.StartAsync(CancellationToken.None);
        await WaitForPeriodicPushAsync(pusher);
        await hostedService.StopAsync(CancellationToken.None);

        Assert.Equal(3, pusher.PushCount);
    }

    [Fact]
    public async Task OnPushError_HandlesException()
    {
        var pusher = Substitute.For<IMetricPusher>();
        pusher.PushAsync().Returns(Task.FromException(new Exception("Simulated Push Exception")));

        var hostedService = new TestableMetricPusherHostedService(pusher);

        await hostedService.StartAsync(CancellationToken.None);
        await Task.Delay(100);
        await hostedService.StopAsync(CancellationToken.None);

        Assert.True(hostedService.ErrorHandled);
    }

    private static async Task WaitForPeriodicPushAsync(CountingPusher pusher)
    {
        var timeout = Task.Delay(TimeSpan.FromSeconds(10));
        if (await Task.WhenAny(pusher.PushedTwice, timeout) != pusher.PushedTwice)
            throw new TimeoutException("Timed out waiting for the periodic push.");
    }

    private sealed class CountingPusher : IMetricPusher
    {
        private readonly TaskCompletionSource<bool> _pushedTwice = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private int _pushCount;

        public int PushCount => _pushCount;

        public Task PushedTwice => _pushedTwice.Task;

        public Task PushAsync()
        {
            if (Interlocked.Increment(ref _pushCount) == 2)
                _pushedTwice.TrySetResult(true);

            return Task.CompletedTask;
        }
    }
}
