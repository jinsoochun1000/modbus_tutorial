using NModbus;

namespace ModbusTutorial.Server.Models;

/// <summary>
/// 유효 주소 범위 검사, 스레드 안전 동기화, 쓰기 감지 기능을 제공하는 Modbus 메모리 영역 저장소입니다.
/// <para>
/// Modbus 프로토콜은 실제 패킷(PDU)에서 항상 <b>0-based 주소</b>를 사용합니다.
/// 예를 들어 문서상 Holding Register 40001번(1-based 표기)은 실제 요청 시 주소 0으로 접근합니다.
/// 설정된 <see cref="Size"/> 범위를 벗어나는 주소를 요청하면 표준 Modbus 예외 코드
/// <c>0x02 (IllegalDataAddress)</c>를 반환하여 Client가 <see cref="SlaveException"/>을 실습할 수 있습니다.
/// </para>
/// </summary>
/// <typeparam name="T">저장할 데이터 타입 (bool: Coil/Discrete Input, ushort: Register)</typeparam>
public sealed class ObservablePointSource<T> : IPointSource<T>
{
    private readonly T[] _points;
    private readonly object _syncRoot = new();
    private readonly string _areaName;
    private readonly Action<string, ushort, T[]>? _onExternalWrite;

    /// <summary>메모리 영역의 전체 포인트 개수</summary>
    public ushort Size => (ushort)_points.Length;

    /// <summary>
    /// <see cref="ObservablePointSource{T}"/>의 새 인스턴스를 초기화합니다.
    /// </summary>
    /// <param name="areaName">로그에 표시할 메모리 영역 이름</param>
    /// <param name="size">메모리 영역 크기 (0부터 size-1까지 유효)</param>
    /// <param name="onExternalWrite">외부 Client 쓰기 요청이 발생했을 때 호출할 콜백</param>
    public ObservablePointSource(string areaName, ushort size, Action<string, ushort, T[]>? onExternalWrite = null)
    {
        if (size == 0)
        {
            throw new ArgumentOutOfRangeException(nameof(size), "메모리 크기는 1 이상이어야 합니다.");
        }

        _areaName = areaName;
        _points = new T[size];
        _onExternalWrite = onExternalWrite;
    }

    /// <summary>
    /// 지정한 시작 주소부터 요청된 개수만큼 포인트 값을 읽습니다.
    /// </summary>
    /// <param name="startAddress">0-based 시작 주소</param>
    /// <param name="numberOfPoints">읽을 개수</param>
    /// <returns>읽어온 데이터 배열</returns>
    /// <exception cref="InvalidModbusRequestException">주소 범위를 벗어났을 때 예외 코드 0x02 발생</exception>
    public T[] ReadPoints(ushort startAddress, ushort numberOfPoints)
    {
        ValidateRange(startAddress, numberOfPoints);

        lock (_syncRoot)
        {
            var result = new T[numberOfPoints];
            Array.Copy(_points, startAddress, result, 0, numberOfPoints);
            return result;
        }
    }

    /// <summary>
    /// 외부 Modbus Client의 쓰기 요청(FC 05, 06, 15, 16)에 의해 값을 기록하고 변경 로그 콜백을 호출합니다.
    /// </summary>
    /// <param name="startAddress">0-based 시작 주소</param>
    /// <param name="points">기록할 값 배열</param>
    /// <exception cref="InvalidModbusRequestException">주소 범위를 벗어났을 때 예외 코드 0x02 발생</exception>
    public void WritePoints(ushort startAddress, T[] points)
    {
        ArgumentNullException.ThrowIfNull(points);
        ValidateRange(startAddress, (ushort)points.Length);

        lock (_syncRoot)
        {
            Array.Copy(points, 0, _points, startAddress, points.Length);
        }

        _onExternalWrite?.Invoke(_areaName, startAddress, points);
    }

    /// <summary>
    /// 서버 내부(초기화 또는 센서 시뮬레이터)에서 외부 쓰기 로그 콜백 없이 값을 갱신합니다.
    /// </summary>
    /// <param name="address">0-based 주소</param>
    /// <param name="value">설정할 값</param>
    public void SetInternalValue(ushort address, T value)
    {
        ValidateRange(address, 1);

        lock (_syncRoot)
        {
            _points[address] = value;
        }
    }

    /// <summary>
    /// 서버 내부에서 특정 주소의 현재 값을 조회합니다.
    /// </summary>
    /// <param name="address">0-based 주소</param>
    /// <returns>현재 저장된 값</returns>
    public T GetInternalValue(ushort address)
    {
        ValidateRange(address, 1);

        lock (_syncRoot)
        {
            return _points[address];
        }
    }

    private void ValidateRange(ushort startAddress, ushort count)
    {
        if (count == 0 || startAddress + count > _points.Length)
        {
            throw new InvalidModbusRequestException(
                $"요청 주소 범위가 유효하지 않습니다. 영역: {_areaName}, 요청: {startAddress}~{startAddress + Math.Max(0, count - 1)}, 허용: 0~{_points.Length - 1}",
                SlaveExceptionCodes.IllegalDataAddress);
        }
    }
}

/// <summary>
/// 가상 PLC의 4대 Modbus 메모리 영역과 초기 맵을 정의하는 클래스입니다.
/// <para>
/// Modbus 표준 4개 메모리 영역 (1-based 문서 표기 vs 0-based 프로토콜 주소):
/// </para>
/// <list type="bullet">
///   <item><description><b>Coils (0x / 00001~)</b>: 1비트, 읽기/쓰기 (FC 01 읽기, FC 05/15 쓰기) - 모터, 램프, 밸브 등 출력 접점</description></item>
///   <item><description><b>Discrete Inputs (1x / 10001~)</b>: 1비트, 읽기 전용 (FC 02 읽기) - 비상정지, 리미트 스위치 등 입력 접점</description></item>
///   <item><description><b>Input Registers (3x / 30001~)</b>: 16비트, 읽기 전용 (FC 04 읽기) - 온도, 압력, 습도 등 아날로그 센서</description></item>
///   <item><description><b>Holding Registers (4x / 40001~)</b>: 16비트, 읽기/쓰기 (FC 03 읽기, FC 06/16 쓰기) - 설정값(SV), 운전 파라미터</description></item>
/// </list>
/// </summary>
public sealed class PlcMemoryMap : ISlaveDataStore
{
    // --- Input Registers (3x, 0-based 주소) ---
    /// <summary>온도 센서 (단위: 0.1℃, 예: 253 = 25.3℃)</summary>
    public const ushort AddrTemperature = 0;

    /// <summary>압력 센서 (단위: 0.01 bar, 예: 1013 = 10.13 bar)</summary>
    public const ushort AddrPressure = 1;

    /// <summary>습도 센서 (단위: 0.1%, 예: 455 = 45.5%)</summary>
    public const ushort AddrHumidity = 2;

    /// <summary>유량 센서 (단위: L/min)</summary>
    public const ushort AddrFlowRate = 3;

    // --- Holding Registers (4x, 0-based 주소) ---
    /// <summary>목표 온도 설정값(SV, 단위: 0.1℃)</summary>
    public const ushort AddrTargetTemperature = 0;

    /// <summary>목표 압력 설정값(SV, 단위: 0.01 bar)</summary>
    public const ushort AddrTargetPressure = 1;

    /// <summary>설비 운전 모드 (0: 정지, 1: 수동, 2: 자동)</summary>
    public const ushort AddrOperationMode = 2;

    /// <summary>생산 카운트</summary>
    public const ushort AddrProductionCount = 3;

    /// <summary>Coils (0x) - 읽기/쓰기 1비트 출력 접점</summary>
    public ObservablePointSource<bool> Coils { get; }

    /// <summary>Discrete Inputs (1x) - 읽기 전용 1비트 입력 접점</summary>
    public ObservablePointSource<bool> DiscreteInputs { get; }

    /// <summary>Holding Registers (4x) - 읽기/쓰기 16비트 레지스터</summary>
    public ObservablePointSource<ushort> HoldingRegisters { get; }

    /// <summary>Input Registers (3x) - 읽기 전용 16비트 레지스터</summary>
    public ObservablePointSource<ushort> InputRegisters { get; }

    // NModbus ISlaveDataStore 인터페이스 명시적/암시적 구현 매핑
    IPointSource<bool> ISlaveDataStore.CoilDiscretes => Coils;
    IPointSource<bool> ISlaveDataStore.CoilInputs => DiscreteInputs;
    IPointSource<ushort> ISlaveDataStore.HoldingRegisters => HoldingRegisters;
    IPointSource<ushort> ISlaveDataStore.InputRegisters => InputRegisters;

    /// <summary>
    /// 지정된 크기로 4개 메모리 영역을 생성하고 가상 PLC 초기 값을 설정합니다.
    /// </summary>
    /// <param name="size">각 메모리 영역의 포인트 개수</param>
    /// <param name="onCoilWrite">Client가 Coil에 쓸 때 호출할 콜백</param>
    /// <param name="onHoldingRegisterWrite">Client가 Holding Register에 쓸 때 호출할 콜백</param>
    public PlcMemoryMap(
        ushort size,
        Action<string, ushort, bool[]>? onCoilWrite = null,
        Action<string, ushort, ushort[]>? onHoldingRegisterWrite = null)
    {
        Coils = new ObservablePointSource<bool>("Coils (0x)", size, onCoilWrite);
        DiscreteInputs = new ObservablePointSource<bool>("Discrete Inputs (1x)", size);
        HoldingRegisters = new ObservablePointSource<ushort>("Holding Registers (4x)", size, onHoldingRegisterWrite);
        InputRegisters = new ObservablePointSource<ushort>("Input Registers (3x)", size);

        InitializeDefaultValues();
    }

    /// <summary>
    /// 실습 시 바로 의미 있는 데이터를 확인할 수 있도록 초기 메모리 맵 값을 채웁니다.
    /// </summary>
    public void InitializeDefaultValues()
    {
        // 1) Coils (0x, 출력 접점): 0=메인펌프(ON), 1=냉각팬(OFF), 2=경광등(OFF), 3=히터(ON)
        Coils.SetInternalValue(0, true);
        Coils.SetInternalValue(1, false);
        Coils.SetInternalValue(2, false);
        Coils.SetInternalValue(3, true);

        // 2) Discrete Inputs (1x, 입력 접점): 0=비상정지 해제(false), 1=원점센서 감지(true), 2=도어닫힘(true)
        DiscreteInputs.SetInternalValue(0, false);
        DiscreteInputs.SetInternalValue(1, true);
        DiscreteInputs.SetInternalValue(2, true);

        // 3) Input Registers (3x, 가상 센서 값)
        InputRegisters.SetInternalValue(AddrTemperature, 250); // 25.0℃
        InputRegisters.SetInternalValue(AddrPressure, 1013);   // 10.13 bar
        InputRegisters.SetInternalValue(AddrHumidity, 450);    // 45.0%
        InputRegisters.SetInternalValue(AddrFlowRate, 120);    // 120 L/min

        // 4) Holding Registers (4x, 운전 파라미터)
        HoldingRegisters.SetInternalValue(AddrTargetTemperature, 300); // 목표 온도 30.0℃
        HoldingRegisters.SetInternalValue(AddrTargetPressure, 1200);   // 목표 압력 12.00 bar
        HoldingRegisters.SetInternalValue(AddrOperationMode, 2);       // 2: 자동 운전
        HoldingRegisters.SetInternalValue(AddrProductionCount, 100);   // 생산 수량 100개
    }
}
