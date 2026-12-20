using System;
using System.Net.NetworkInformation;
using System.Threading;
using System.Threading.Tasks;

namespace LiquidWidget.Services;

/// <summary>
/// 网络延迟探针：对固定主机发 ICMP，超时按失败处理。
/// 只读一个数值，不扫端口、不发载荷。
/// </summary>
public sealed class NetworkProbe
{
    public async Task<int> PingAsync(string host, int timeoutMs = 1200, CancellationToken token = default)
    {
        if (string.IsNullOrWhiteSpace(host)) return -1;
        try
        {
            using var ping = new Ping();
            var reply = await ping.SendPingAsync(host.Trim(), timeoutMs).ConfigureAwait(false);
            if (token.IsCancellationRequested) return -1;
            return reply.Status == IPStatus.Success ? (int)reply.RoundtripTime : -1;
        }
        catch
        {
            return -1;
        }
    }

    public static string Describe(int latency)
    {
        if (latency < 0) return "超时";
        if (latency < 20) return "很好";
        if (latency < 60) return "正常";
        if (latency < 150) return "偏慢";
        return "很差";
    }
}