using System.Net;
using System.Net.Sockets;
using MultiXIVLauncher.Core.Services;

namespace MultiXIVLauncher.Core.Tests;

public class OneTimeCodeTests
{
    private static readonly TimeSpan Second = TimeSpan.FromSeconds(1);

    [Fact]
    public void A_code_is_awaited_while_the_port_is_open()
    {
        var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        int port = ((IPEndPoint)listener.LocalEndpoint).Port;
        try
        {
            Assert.True(OneTimeCode.IsAwaited(port));
        }
        finally
        {
            listener.Stop();
        }
        Assert.False(OneTimeCode.IsAwaited(port));
    }

    [Fact]
    public void The_port_is_the_one_of_XIVLauncher()
    {
        Assert.Equal(4646, OneTimeCode.Port);
    }

    [Fact]
    public void The_launch_expires_after_the_timeout()
    {
        var clock = new LaunchClock(90 * Second);
        clock.Add(90 * Second, codeAwaited: false);
        Assert.False(clock.Expired);
        clock.Add(Second, codeAwaited: false);
        Assert.True(clock.Expired);
    }

    [Fact]
    public void Waiting_for_the_code_does_not_count()
    {
        var clock = new LaunchClock(90 * Second);
        clock.Add(60 * Second, codeAwaited: false);
        clock.Add(3600 * Second, codeAwaited: true);
        Assert.False(clock.Expired);
    }

    [Fact]
    public void The_timeout_resumes_where_it_was_once_the_code_is_received()
    {
        var clock = new LaunchClock(90 * Second);
        clock.Add(60 * Second, codeAwaited: false);
        clock.Add(3600 * Second, codeAwaited: true);
        clock.Add(30 * Second, codeAwaited: false);
        Assert.False(clock.Expired);
        clock.Add(Second, codeAwaited: false);
        Assert.True(clock.Expired);
    }
}
