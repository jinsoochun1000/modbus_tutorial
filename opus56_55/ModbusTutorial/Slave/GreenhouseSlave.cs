using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using NModbus;

namespace ModbusTutorial.Slave;

/// <summary>가상 온실 제어기. TCP 요청에 응답하면서 1초마다 온도를 바꾼다.</summary>
public sealed class GreenhouseSlave : IAsyncDisposable
{
    private readonly CancellationTokenSource _stop = new();
    private readonly TcpListener _listener;
    private readonly IModbusSlaveNetwork _network;
    private readonly GreenhouseDataStore _dataStore = new();
    private readonly Task _listenTask;
    private readonly Task _simulationTask;

    private GreenhouseSlave(TcpListener listener)
    {
        _listener = listener;

        var factory = new ModbusFactory();
        _network = factory.CreateSlaveNetwork(listener);
        _network.AddSlave(factory.CreateSlave(ModbusSettings.UnitId, _dataStore));

        _listenTask = ListenAsync(_stop.Token);
        _simulationTask = SimulateAsync(_stop.Token);
    }

    /// <summary>수신이나 시뮬레이션이 멈추면 완료된다. server 모드에서 이상 종료를 알아채는 데 쓴다.</summary>
    public Task Completion => Task.WhenAny(_listenTask, _simulationTask).Unwrap();

    /// <summary>Slave를 시작한다. 포트를 열 수 없으면 SocketException이 발생한다.</summary>
    public static GreenhouseSlave Start()
    {
        // Windows에서는 다른 프로그램이 0.0.0.0:5020을 쓰고 있어도 127.0.0.1:5020이 오류 없이 열린다.
        // 그러면 어느 Slave가 응답하는지 알기 어려우므로, 같은 포트를 듣는 프로그램이 있는지 먼저 확인한다.
        bool portInUse = IPGlobalProperties.GetIPGlobalProperties().GetActiveTcpListeners()
            .Any(endPoint => endPoint.Port == ModbusSettings.Port);
        if (portInUse)
        {
            throw new SocketException((int)SocketError.AddressAlreadyInUse);
        }

        var listener = new TcpListener(IPAddress.Parse(ModbusSettings.IpAddress), ModbusSettings.Port);
        try
        {
            // NModbus도 ListenAsync 안에서 Start를 호출하지만 이미 시작했다면 아무 일도 하지 않는다.
            // 여기서 먼저 호출해야 포트 충돌을 백그라운드 작업이 아닌 시작 시점에 알 수 있다.
            listener.Start();
            return new GreenhouseSlave(listener);
        }
        catch
        {
            listener.Dispose();
            throw;
        }
    }

    public async ValueTask DisposeAsync()
    {
        // 순서가 중요하다. 새 연결과 타이머를 먼저 멈추고, 끝난 것을 확인한 뒤 남은 연결을 닫는다.
        await _stop.CancelAsync();
        try
        {
            await Task.WhenAll(_listenTask, _simulationTask);
        }
        finally
        {
            _network.Dispose();
            _listener.Dispose();
            _stop.Dispose();
        }
    }

    private async Task ListenAsync(CancellationToken cancellationToken)
    {
        try
        {
            await _network.ListenAsync(cancellationToken);
        }
        catch (Exception exception) when (cancellationToken.IsCancellationRequested
            && exception is (SocketException or ObjectDisposedException or OperationCanceledException))
        {
            // NModbus는 취소되면 TcpListener를 닫아서 대기를 푼다. 이때 나는 예외는
            // 오류가 아니라 정상 종료의 신호다. 취소하지 않았는데 난 예외는 그대로 올려 보낸다.
            return;
        }
    }

    private async Task SimulateAsync(CancellationToken cancellationToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(1));
        try
        {
            while (await timer.WaitForNextTickAsync(cancellationToken))
            {
                _dataStore.StepTemperature();
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            // DisposeAsync가 타이머를 멈춘 것이므로 정상 종료다.
            return;
        }
    }
}
