using System.Net.Sockets;
using ModbusTutorial.Client.Models;
using NModbus;

namespace ModbusTutorial.Client.Services;

/// <summary>
/// NModbus 기반 Modbus TCP Master(클라이언트) 통신 서비스입니다.
/// <para>
/// Modbus TCP의 핵심 <b>Function Code(FC)</b>와 <b>0-based 주소 체계</b>를 캡슐화합니다:
/// </para>
/// <list type="bullet">
///   <item><description><b>FC 01 (Read Coils)</b>: 0x 영역 출력 접점 읽기</description></item>
///   <item><description><b>FC 02 (Read Discrete Inputs)</b>: 1x 영역 입력 접점 읽기</description></item>
///   <item><description><b>FC 03 (Read Holding Registers)</b>: 4x 영역 16비트 설정/데이터 읽기</description></item>
///   <item><description><b>FC 04 (Read Input Registers)</b>: 3x 영역 16비트 센서 데이터 읽기</description></item>
///   <item><description><b>FC 05 (Write Single Coil)</b>: 0x 영역 단일 출력 접점 쓰기</description></item>
///   <item><description><b>FC 06 (Write Single Register)</b>: 4x 영역 단일 레지스터 쓰기</description></item>
///   <item><description><b>FC 16 (Write Multiple Registers)</b>: 4x 영역 다중 레지스터 연속 쓰기</description></item>
/// </list>
/// <para>
/// 각 메서드에서 TCP 연결을 확인하고 필요 시 자동으로 재연결하며,
/// <see cref="IDisposable"/> 구현을 통해 소켓 리소스 누수를 방지합니다.
/// </para>
/// </summary>
public sealed class ModbusClientService : IDisposable
{
    private readonly ModbusClientOptions _options;
    private readonly IModbusFactory _factory = new ModbusFactory();
    private TcpClient? _tcpClient;
    private IModbusMaster? _master;
    private bool _disposed;

    /// <summary>현재 서버와 TCP 소켓이 연결되어 있는지 여부</summary>
    public bool IsConnected => _tcpClient is { Connected: true } && _master is not null;

    /// <summary>클라이언트 접속 옵션</summary>
    public ModbusClientOptions Options => _options;

    /// <summary>
    /// <see cref="ModbusClientService"/>의 새 인스턴스를 초기화합니다.
    /// </summary>
    /// <param name="options">접속 및 타임아웃 설정</param>
    public ModbusClientService(ModbusClientOptions options)
    {
        _options = options ?? throw new ArgumentNullException(nameof(options));
    }

    /// <summary>
    /// Modbus TCP 서버에 비동기로 연결합니다. 이미 연결된 경우 아무 작업도 수행하지 않습니다.
    /// </summary>
    /// <param name="cancellationToken">연결 취소 토큰</param>
    public async Task EnsureConnectedAsync(CancellationToken cancellationToken = default)
    {
        if (IsConnected)
        {
            return;
        }

        Disconnect();

        using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeoutCts.CancelAfter(_options.ConnectTimeoutMs);

        var tcpClient = new TcpClient();
        try
        {
            await tcpClient.ConnectAsync(_options.ServerIp, _options.ServerPort, timeoutCts.Token)
                .ConfigureAwait(false);

            var master = _factory.CreateMaster(tcpClient);
            master.Transport.ReadTimeout = _options.ReadTimeoutMs;
            master.Transport.WriteTimeout = _options.WriteTimeoutMs;
            master.Transport.Retries = 1;

            _tcpClient = tcpClient;
            _master = master;
        }
        catch
        {
            tcpClient.Dispose();
            throw;
        }
    }

    /// <summary>
    /// FC 01 (Read Coils) - 0x 영역 출력 접점(1비트, 읽기/쓰기) 상태를 읽어옵니다.
    /// </summary>
    /// <param name="startAddress">0-based 시작 주소 (문서상 00001번 = 0)</param>
    /// <param name="numberOfPoints">읽을 접점 개수</param>
    public async Task<bool[]> ReadCoilsAsync(ushort startAddress, ushort numberOfPoints, CancellationToken cancellationToken = default)
    {
        await EnsureConnectedAsync(cancellationToken).ConfigureAwait(false);
        return await _master!.ReadCoilsAsync(_options.SlaveId, startAddress, numberOfPoints).ConfigureAwait(false);
    }

    /// <summary>
    /// FC 02 (Read Discrete Inputs) - 1x 영역 입력 접점(1비트, 읽기 전용) 상태를 읽어옵니다.
    /// </summary>
    /// <param name="startAddress">0-based 시작 주소 (문서상 10001번 = 0)</param>
    /// <param name="numberOfPoints">읽을 접점 개수</param>
    public async Task<bool[]> ReadDiscreteInputsAsync(ushort startAddress, ushort numberOfPoints, CancellationToken cancellationToken = default)
    {
        await EnsureConnectedAsync(cancellationToken).ConfigureAwait(false);
        return await _master!.ReadInputsAsync(_options.SlaveId, startAddress, numberOfPoints).ConfigureAwait(false);
    }

    /// <summary>
    /// FC 03 (Read Holding Registers) - 4x 영역 16비트 레지스터(읽기/쓰기) 값을 읽어옵니다.
    /// </summary>
    /// <param name="startAddress">0-based 시작 주소 (문서상 40001번 = 0)</param>
    /// <param name="numberOfPoints">읽을 레지스터 개수</param>
    public async Task<ushort[]> ReadHoldingRegistersAsync(ushort startAddress, ushort numberOfPoints, CancellationToken cancellationToken = default)
    {
        await EnsureConnectedAsync(cancellationToken).ConfigureAwait(false);
        return await _master!.ReadHoldingRegistersAsync(_options.SlaveId, startAddress, numberOfPoints).ConfigureAwait(false);
    }

    /// <summary>
    /// FC 04 (Read Input Registers) - 3x 영역 16비트 레지스터(읽기 전용 센서 값)를 읽어옵니다.
    /// </summary>
    /// <param name="startAddress">0-based 시작 주소 (문서상 30001번 = 0)</param>
    /// <param name="numberOfPoints">읽을 레지스터 개수</param>
    public async Task<ushort[]> ReadInputRegistersAsync(ushort startAddress, ushort numberOfPoints, CancellationToken cancellationToken = default)
    {
        await EnsureConnectedAsync(cancellationToken).ConfigureAwait(false);
        return await _master!.ReadInputRegistersAsync(_options.SlaveId, startAddress, numberOfPoints).ConfigureAwait(false);
    }

    /// <summary>
    /// FC 05 (Write Single Coil) - 0x 영역의 단일 출력 접점 상태를 ON/OFF로 설정합니다.
    /// </summary>
    /// <param name="coilAddress">0-based Coil 주소</param>
    /// <param name="value">true: ON(1), false: OFF(0)</param>
    public async Task WriteSingleCoilAsync(ushort coilAddress, bool value, CancellationToken cancellationToken = default)
    {
        await EnsureConnectedAsync(cancellationToken).ConfigureAwait(false);
        await _master!.WriteSingleCoilAsync(_options.SlaveId, coilAddress, value).ConfigureAwait(false);
    }

    /// <summary>
    /// FC 06 (Write Single Register) - 4x 영역의 단일 Holding Register에 16비트 정수 값을 씁니다.
    /// </summary>
    /// <param name="registerAddress">0-based Register 주소</param>
    /// <param name="value">기록할 ushort 값 (0 ~ 65535)</param>
    public async Task WriteSingleRegisterAsync(ushort registerAddress, ushort value, CancellationToken cancellationToken = default)
    {
        await EnsureConnectedAsync(cancellationToken).ConfigureAwait(false);
        await _master!.WriteSingleRegisterAsync(_options.SlaveId, registerAddress, value).ConfigureAwait(false);
    }

    /// <summary>
    /// FC 16 (Write Multiple Registers) - 4x 영역의 연속된 Holding Register에 여러 값을 한 번에 씁니다.
    /// </summary>
    /// <param name="startAddress">0-based 시작 주소</param>
    /// <param name="values">기록할 ushort 값 배열</param>
    public async Task WriteMultipleRegistersAsync(ushort startAddress, ushort[] values, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(values);
        if (values.Length == 0)
        {
            throw new ArgumentException("최소 1개 이상의 값을 입력해야 합니다.", nameof(values));
        }

        await EnsureConnectedAsync(cancellationToken).ConfigureAwait(false);
        await _master!.WriteMultipleRegistersAsync(_options.SlaveId, startAddress, values).ConfigureAwait(false);
    }

    /// <summary>
    /// 현재 TCP 연결을 안전하게 닫고 리소스를 해제합니다.
    /// </summary>
    public void Disconnect()
    {
        _master?.Dispose();
        _master = null;

        _tcpClient?.Dispose();
        _tcpClient = null;
    }

    /// <summary>
    /// Modbus <see cref="SlaveException"/> 예외 코드를 초~중급 개발자가 이해하기 쉬운 한글 설명으로 변환합니다.
    /// </summary>
    /// <param name="exceptionCode">Modbus 예외 코드</param>
    /// <returns>한글 안내 메시지</returns>
    public static string DescribeSlaveExceptionCode(byte exceptionCode) => exceptionCode switch
    {
        SlaveExceptionCodes.IllegalFunction => "0x01 (Illegal Function): 서버(PLC)가 지원하지 않는 Function Code입니다.",
        SlaveExceptionCodes.IllegalDataAddress => "0x02 (Illegal Data Address): 요청한 주소 또는 개수가 서버의 유효 메모리 범위를 벗어났습니다.",
        SlaveExceptionCodes.IllegalDataValue => "0x03 (Illegal Data Value): 요청 데이터 값이 허용 범위를 벗어났거나 형식이 잘못되었습니다.",
        SlaveExceptionCodes.SlaveDeviceFailure => "0x04 (Slave Device Failure): 서버(PLC) 내부에서 요청을 처리하던 중 오류가 발생했습니다.",
        SlaveExceptionCodes.Acknowledge => "0x05 (Acknowledge): 요청을 접수했으나 처리에 시간이 걸립니다.",
        SlaveExceptionCodes.SlaveDeviceBusy => "0x06 (Slave Device Busy): 서버(PLC)가 다른 작업 중입니다. 잠시 후 다시 시도하세요.",
        _ => $"0x{exceptionCode:X2}: 알 수 없는 Modbus 예외 코드입니다."
    };

    /// <summary>
    /// 소켓 및 Modbus Master 리소스를 해제합니다.
    /// </summary>
    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        Disconnect();
    }
}
