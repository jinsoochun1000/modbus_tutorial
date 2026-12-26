using System.Net;
using System.Net.Sockets;
using ModbusTutorial.Server.Models;
using NModbus;

namespace ModbusTutorial.Server.Services;

/// <summary>
/// NModbus 기반의 Modbus TCP Slave(서버 / 가상 PLC)를 호스팅하고 관리하는 서비스입니다.
/// <para>
/// Modbus TCP 프레임 구조: <b>MBAP Header (7 bytes) + PDU (Function Code + Data)</b>.
/// TCP가 오류 검출(체크섬)과 재전송을 보장하므로 Modbus RTU와 달리 CRC-16이 붙지 않습니다.
/// </para>
/// </summary>
public sealed class ModbusSlaveServerService : IDisposable
{
    private readonly ModbusServerOptions _options;
    private readonly TcpListener _tcpListener;
    private readonly IModbusSlaveNetwork _slaveNetwork;
    private readonly SensorSimulatorService _sensorSimulator;
    private bool _disposed;

    /// <summary>가상 PLC의 4대 메모리 맵</summary>
    public PlcMemoryMap MemoryMap { get; }

    /// <summary>
    /// 설정값을 기반으로 Modbus TCP 서버 및 가상 PLC 메모리 맵을 초기화합니다.
    /// </summary>
    /// <param name="options">서버 실행 옵션</param>
    public ModbusSlaveServerService(ModbusServerOptions options)
    {
        _options = options ?? throw new ArgumentNullException(nameof(options));

        var ipAddress = IPAddress.Parse(_options.IpAddress);
        _tcpListener = new TcpListener(ipAddress, _options.Port);

        var factory = new ModbusFactory();
        _slaveNetwork = factory.CreateSlaveNetwork(_tcpListener);

        MemoryMap = new PlcMemoryMap(
            _options.RegisterCount,
            onCoilWrite: LogCoilWrite,
            onHoldingRegisterWrite: LogHoldingRegisterWrite);

        // Slave ID(Unit ID)에 메모리 맵을 연결하여 네트워크에 등록
        IModbusSlave slave = factory.CreateSlave(_options.SlaveId, MemoryMap);
        _slaveNetwork.AddSlave(slave);

        _sensorSimulator = new SensorSimulatorService(MemoryMap, _options.SensorUpdateIntervalMs);
    }

    /// <summary>
    /// Modbus TCP 리스너와 백그라운드 센서 시뮬레이터를 시작합니다.
    /// </summary>
    /// <param name="cancellationToken">서버 종료 신호 토큰</param>
    public async Task StartAsync(CancellationToken cancellationToken)
    {
        _tcpListener.Start();
        PrintStartupBanner();

        // 종료 신호가 오면 TcpListener를 닫아 대기 중인 ListenAsync가 즉시 종료되도록 처리
        await using var registration = cancellationToken.Register(() =>
        {
            try
            {
                _tcpListener.Stop();
            }
            catch (ObjectDisposedException)
            {
                // 이미 해제된 경우 무시
            }
        });

        var sensorTask = _sensorSimulator.RunAsync(cancellationToken);
        var listenTask = _slaveNetwork.ListenAsync(cancellationToken);

        try
        {
            await Task.WhenAll(listenTask, sensorTask).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            // Ctrl+C 정상 종료
        }
        catch (SocketException) when (cancellationToken.IsCancellationRequested)
        {
            // 종료 중 TcpListener.Stop()에 의한 소켓 중단 예외 무시
        }
        catch (ObjectDisposedException) when (cancellationToken.IsCancellationRequested)
        {
            // 정상 종료
        }
    }

    /// <summary>
    /// 소켓 및 리스너 리소스를 안전하게 해제합니다.
    /// </summary>
    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _slaveNetwork.Dispose();
        _tcpListener.Stop();
    }

    private void PrintStartupBanner()
    {
        Console.WriteLine("=================================================================");
        Console.WriteLine("  Modbus TCP 튜토리얼 서버 (가상 PLC / Slave 시뮬레이터)");
        Console.WriteLine("=================================================================");
        Console.WriteLine($"  수신 주소 : {_options.IpAddress}:{_options.Port}");
        Console.WriteLine($"  Slave ID  : {_options.SlaveId} (TCP Unit ID)");
        Console.WriteLine($"  주소 범위 : 각 영역 0 ~ {_options.RegisterCount - 1} (0-based 프로토콜 주소)");
        Console.WriteLine("-----------------------------------------------------------------");
        Console.WriteLine("  [초기 메모리 맵 안내]");
        Console.WriteLine("  - Coils (0x, FC01/FC05)            : [0]=ON, [1]=OFF, [2]=OFF, [3]=ON");
        Console.WriteLine("  - Discrete Inputs (1x, FC02)       : [0]=OFF, [1]=ON, [2]=ON");
        Console.WriteLine("  - Input Registers (3x, FC04)       : [0]=온도(0.1℃), [1]=압력(0.01bar), [2]=습도(0.1%), [3]=유량(L/min)");
        Console.WriteLine("  - Holding Registers (4x, FC03/06/16): [0]=목표온도(300), [1]=목표압력(1200), [2]=운전모드(2), [3]=생산수량(100)");
        Console.WriteLine("-----------------------------------------------------------------");
        Console.WriteLine("  종료하려면 Ctrl+C를 누르세요.");
        Console.WriteLine("=================================================================");
        Console.WriteLine();
    }

    private static void LogCoilWrite(string areaName, ushort startAddress, bool[] values)
    {
        var detail = string.Join(", ", values.Select((v, i) => $"[{startAddress + i}]={(v ? "ON(1)" : "OFF(0)")}"));
        WriteColoredLog($"[{DateTime.Now:HH:mm:ss}] [쓰기 요청] {areaName} -> {detail}", ConsoleColor.Cyan);
    }

    private static void LogHoldingRegisterWrite(string areaName, ushort startAddress, ushort[] values)
    {
        var detail = string.Join(", ", values.Select((v, i) => $"[{startAddress + i}]={v} (0x{v:X4})"));
        WriteColoredLog($"[{DateTime.Now:HH:mm:ss}] [쓰기 요청] {areaName} -> {detail}", ConsoleColor.Yellow);
    }

    private static void WriteColoredLog(string message, ConsoleColor color)
    {
        var prev = Console.ForegroundColor;
        Console.ForegroundColor = color;
        Console.WriteLine(message);
        Console.ForegroundColor = prev;
    }
}
